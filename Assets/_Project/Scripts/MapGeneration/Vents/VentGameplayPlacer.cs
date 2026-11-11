using System.Collections.Generic;
using System.Linq;
using System.Text;
using FactoryEscape.Networking;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace FactoryEscape.MapGeneration.Vents
{
    // 실제 Gameplay 에서 절차적 맵 위에 환풍구를 배치한다.
    // VentProcGenHarness 는 #if UNITY_EDITOR + ProcGenTest 전용 + AssetDatabase 라서 빌드에 못 쓴다.
    // 이 컴포넌트는 그 자리를 대신하며, 배치 엔진은 VentMapAdapter 를 그대로 재사용한다.
    //
    // 공용 파일은 건드리지 않는다.
    //   TempMapGenerator / MapSeedSync / RoomCatalog / Gameplay.unity 를 수정하지 않고,
    //   "GeneratedMap" 오브젝트가 나타나는 것만 지켜보다가 그 위에 환풍구를 올린다.
    //
    // 멀티플레이 결정성
    //   MapSeedSync 는 모든 피어가 같은 시드로 Generate 를 부르지만 NavMesh 는 서버만 굽는다
    //   (Generate(seed, IsServer)). VentPlacementGenerator 는 NavMesh 가 있을 때만 후보를
    //   걸러내므로, 그대로 두면 서버와 클라이언트의 환풍구 위치가 갈린다.
    //   그래서 Deterministic 모드에서는 선택 단계에서 NavMesh 를 보지 않고,
    //   서버가 배치 뒤에 따로 감사(AuditNavAccess)해서 못 쓰는 환풍구를 보고한다.
    //   검사를 없앤 것이 아니라 "선택 기준"에서 "서버 감사"로 옮긴 것이다.
    [DisallowMultipleComponent]
    public sealed class VentGameplayPlacer : MonoBehaviour
    {
        public enum SelectionMode
        {
            // 모든 피어가 같은 후보 집합을 쓴다. 멀티플레이는 반드시 이 모드여야 한다.
            Deterministic = 0,

            // NavMesh 가 있는 쪽에서만 후보를 거른다. 싱글 또는 Sandbox 검증 전용.
            ServerFiltered = 1,
        }

        private const string MapRootName = "GeneratedMap";
        private const string CandidatesName = "VentCandidates";
        private const string GeneratedVentsName = "GeneratedVents";
        private const string GeneratorName = "VentPlacementGenerator";
        private const float PollInterval = 0.25f;
        private const float AuditRadius = 0.3f;
        private const float DoorWallOffset = 3f;
        private const float DoorWallToleranceSqr = 0.04f;
        private const float SurfaceProbeDistance = 1.2f;
        private const float SurfaceProbeHeight = 1f;
        private const float CandidateMatchSqr = 1f;
        private const int MaxAuditLines = 12;
        private const string WallDoorPrefix = "Wall Door";
        private const string LogPrefix = "[VentGameplay]";

        [SerializeField]
        private GameObject _ventPrefab;

        [SerializeField]
        private int _ventsPerFloor = 4;

        // TempMapGenerator 와 MonsterSettings 가 모두 9 m 를 쓴다. 한쪽이 바뀌면 여기도 바꾼다.
        [SerializeField]
        private float _floorHeight = 9f;

        [SerializeField]
        private SelectionMode _mode = SelectionMode.Deterministic;

        [SerializeField]
        private float _readyTimeout = 20f;

        // 서버에서 배치 뒤 괴물 진입 지점이 NavMesh 위인지 확인한다. 실패해도 지우지 않고 보고만 한다.
        [SerializeField]
        private bool _auditNavAccess = true;

        // 괴물이 방 바닥 밖(아래층 방 지붕 등)에 서 있으면 경고를 남기는 진단(S15P31E107-556). 서버·샌드박스만.
        private const float MonsterWatchInterval = 2f;
        private const float MonsterWatchRepeat = 10f;
        private const float MonsterGroundProbe = 2f;

        private Monster.MonsterBrain _watchedMonster;
        private float _nextMonsterWatch;
        private float _nextMonsterWarning;
        private bool _monsterOutside;

        private Transform _placedInto;
        private bool _placedOnce;
        private float _nextPoll;
        private float _deadline;
        private bool _timedOut;

        // 멀티플레이: 서버가 NavMesh로 확인해 고른 목록을 클라이언트가 받아 그대로 놓는다.
        // 클라이언트는 맵이 준비되면 요청하고, 서버는 요청이 오거나 배치를 마치면 보낸다.
        private const string PicksMessage = "FactoryEscape.Vents.Picks";
        private const string RequestMessage = "FactoryEscape.Vents.Request";
        private const float RequestInterval = 1f;
        private const int MaxPicks = 256;

        private CustomMessagingManager _messaging;
        private bool _messagingAsServer;
        private List<VentPick> _hostPicks;
        private int _hostSeed;
        private List<VentPick> _receivedPicks;
        private int _receivedSeed;
        private float _nextRequest;
        private bool _waitingAsClient;
        private int _requestCount;

        public bool HasPlaced => _placedInto != null;
        public int PlacedCount { get; private set; }
        public string LastReport { get; private set; } = string.Empty;
        public string LastSignature { get; private set; } = string.Empty;
        public string LastSeedSource { get; private set; } = string.Empty;
        public int LastSeed { get; private set; }
        public string LastAudit { get; private set; } = string.Empty;
        public string LastCensus { get; private set; } = string.Empty;
        public string LastDoorAudit { get; private set; } = string.Empty;
        public string LastForeignColliders { get; private set; } = string.Empty;
        public bool LastAuditPassed { get; private set; }

        private void Awake()
        {
            _deadline = Time.realtimeSinceStartup + _readyTimeout;
        }

        // 테스트 도구가 같은 컴포넌트로 조건을 바꿔 가며 돌릴 수 있게 열어 둔다.
        public void Configure(SelectionMode mode, int ventsPerFloor, float floorHeight)
        {
            _mode = mode;
            _ventsPerFloor = Mathf.Max(1, ventsPerFloor);
            _floorHeight = floorHeight;
        }

        private void Update()
        {
            WatchMonster();

            // 첫 배치 전에는 매 프레임 확인한다.
            // MapSeedSync.OnNetworkSpawn 이 맵을 만든 직후부터
            // SceneManager.OnLoadEventCompleted 로 플레이어·괴물이 스폰되기까지가 기회 창이고,
            // 0.25초를 쉬면 그 창을 통째로 놓칠 수 있다.
            // 다만 이 순서는 Netcode 내부 사정이라 보장되지 않는다. 실제 안전장치는
            // VentPlacementPoint 가 맵 소속 콜라이더만 보도록 한 쪽(B)이다.
            if (_placedOnce && Time.realtimeSinceStartup < _nextPoll)
            {
                return;
            }

            _nextPoll = Time.realtimeSinceStartup + PollInterval;

            GameObject map = GameObject.Find(MapRootName);
            Transform root = map == null ? null : map.transform;

            // 맵이 사라졌거나 새 맵으로 바뀌면 다시 배치할 수 있게 상태를 되돌린다.
            // Destroy된 옛 맵은 Unity의 == 비교에서 null로 보여 되돌리기를 건너뛰므로 참조로 비교한다.
            if (!ReferenceEquals(_placedInto, null) && !ReferenceEquals(_placedInto, root))
            {
                // 맵이 새로 만들어졌다. 다시 매 프레임 확인 모드로 돌아간다.
                _placedInto = null;
                _placedOnce = false;
                _timedOut = false;
                _requestCount = 0;
                _deadline = Time.realtimeSinceStartup + _readyTimeout;
            }

            if (_placedInto != null || _timedOut)
            {
                return;
            }

            if (root == null || !IsMapReady(root))
            {
                CheckTimeout("맵(GeneratedMap)이 준비되지 않았습니다.");
                return;
            }

            // 백룸 모드는 1층뿐이라 괴물이 옮겨 갈 층이 없다. 모든 피어가 같은 맵을 만들므로 각자 건너뛴다.
            if (root.GetComponent<BackroomsMap>() != null)
            {
                _placedInto = root;
                _placedOnce = true;
                return;
            }

            if (!TryGetSeed(root, out int seed, out string source))
            {
                CheckTimeout("시드를 구하지 못했습니다.");
                return;
            }

            NetworkManager network = NetworkManager.Singleton;
            bool networked = network != null && network.IsListening;
            UpdateMessaging(network, networked);

            // 클라이언트로 목록을 기다리다 연결이 끊긴 것이다(Play 종료·퇴장). 혼자 하는 판으로 보고
            // 따로 놓으면 서버와 다른 자리에 환풍구가 생기므로 이 맵에는 놓지 않는다.
            if (!networked && _waitingAsClient)
            {
                return;
            }

            // 클라이언트는 NavMesh가 없어 스스로 고르지 않는다. 서버 목록이 올 때까지 기다린다.
            if (networked && !network.IsServer)
            {
                if (_receivedPicks == null || _receivedSeed != seed)
                {
                    _waitingAsClient = true;
                    RequestPicks(network, seed);
                    CheckTimeout("서버가 고른 환풍구 목록을 받지 못했습니다.");
                    return;
                }

                _waitingAsClient = false;

                _placedInto = root;
                _placedOnce = true;
                Place(root, seed, source, _receivedPicks, false);
                return;
            }

            // 성공이든 실패든 같은 맵에 두 번 시도하지 않는다.
            _placedInto = root;
            _placedOnce = true;
            Place(root, seed, source, null, networked);
        }

        // 괴물이 걸어 다니는 동안 2초마다 발밑이 그 층의 방 바닥인지 본다. 아니면(맵 밖 지붕 등) 위치·상태를
        // 경고로 남기고, 계속 밖에 있으면 10초마다 다시 남긴다. 환풍구 안에 있을 때는 보지 않는다.
        // NavMesh와 괴물 판단은 서버에만 있으므로 클라이언트는 하지 않는다.
        private void WatchMonster()
        {
            if (_placedInto == null || Time.realtimeSinceStartup < _nextMonsterWatch)
            {
                return;
            }

            _nextMonsterWatch = Time.realtimeSinceStartup + MonsterWatchInterval;
            NetworkManager network = NetworkManager.Singleton;
            if (network != null && network.IsListening && !network.IsServer)
            {
                return;
            }

            if (_watchedMonster == null)
            {
                _watchedMonster = FindFirstObjectByType<Monster.MonsterBrain>();
                if (_watchedMonster == null)
                {
                    return;
                }
            }

            if (_watchedMonster.IsInVent)
            {
                return;
            }

            Vector3 position = _watchedMonster.transform.position;
            bool outside = !VentPlacementPoint.IsOnRoomFloor(
                position + Vector3.up * 0.5f,
                _placedInto,
                MonsterGroundProbe
            );
            if (!outside)
            {
                _monsterOutside = false;
                return;
            }

            if (_monsterOutside && Time.realtimeSinceStartup < _nextMonsterWarning)
            {
                return;
            }

            _monsterOutside = true;
            _nextMonsterWarning = Time.realtimeSinceStartup + MonsterWatchRepeat;
            Debug.LogWarning(
                $"{LogPrefix} 괴물이 방 밖에 있습니다: 위치 ({position.x:F1}, {position.y:F1}, {position.z:F1}), "
                    + $"상태 {_watchedMonster.State}",
                this
            );
        }

        private void OnDestroy()
        {
            UnregisterMessaging();
        }

        // 네트워크가 켜지거나 꺼질 때, 역할(서버/클라이언트)이 바뀔 때 핸들러를 다시 단다.
        private void UpdateMessaging(NetworkManager network, bool networked)
        {
            CustomMessagingManager messaging = networked ? network.CustomMessagingManager : null;
            bool asServer = networked && network.IsServer;
            if (ReferenceEquals(messaging, _messaging) && asServer == _messagingAsServer)
            {
                return;
            }

            UnregisterMessaging();
            if (messaging == null)
            {
                return;
            }

            _messaging = messaging;
            _messagingAsServer = asServer;
            if (asServer)
            {
                messaging.RegisterNamedMessageHandler(RequestMessage, OnPicksRequested);
            }
            else
            {
                messaging.RegisterNamedMessageHandler(PicksMessage, OnPicksReceived);
            }
        }

        private void UnregisterMessaging()
        {
            if (_messaging == null)
            {
                return;
            }

            _messaging.UnregisterNamedMessageHandler(
                _messagingAsServer ? RequestMessage : PicksMessage
            );
            _messaging = null;
        }

        private void RequestPicks(NetworkManager network, int seed)
        {
            if (_messaging == null || Time.realtimeSinceStartup < _nextRequest)
            {
                return;
            }

            _nextRequest = Time.realtimeSinceStartup + RequestInterval;
            using var writer = new FastBufferWriter(sizeof(int), Allocator.Temp);
            writer.WriteValueSafe(seed);
            _messaging.SendNamedMessage(RequestMessage, NetworkManager.ServerClientId, writer);

            // 매초 보내므로 처음과 5번마다만 남긴다.
            _requestCount++;
            if (_requestCount == 1 || _requestCount % 5 == 0)
            {
                Debug.Log(
                    $"{LogPrefix} 서버에 환풍구 목록 요청 {_requestCount}회째 (시드 {seed}).",
                    this
                );
            }
        }

        // 같은 맵(시드)의 목록이 있을 때만 답한다. 아직 배치 전이면 클라이언트가 다시 요청한다.
        private void OnPicksRequested(ulong sender, FastBufferReader reader)
        {
            reader.ReadValueSafe(out int seed);
            if (_hostPicks != null && _hostSeed == seed)
            {
                SendPicks(new[] { sender });
                return;
            }

            Debug.Log(
                $"{LogPrefix} 클라이언트 {sender} 목록 요청(시드 {seed})에 아직 답할 수 없습니다 "
                    + $"(이 서버 {(_hostPicks == null ? "배치 전" : $"시드 {_hostSeed}")}).",
                this
            );
        }

        private void SendPicks(IReadOnlyList<ulong> clients)
        {
            if (_messaging == null || _hostPicks == null || clients.Count == 0)
            {
                return;
            }

            using var writer = new FastBufferWriter(256, Allocator.Temp, 64 * 1024);
            writer.WriteValueSafe(_hostSeed);
            writer.WriteValueSafe(_hostPicks.Count);
            foreach (VentPick pick in _hostPicks)
            {
                writer.WriteValueSafe(pick.CandidateId);
                writer.WriteValueSafe(pick.FloorIndex);
                writer.WriteValueSafe(pick.Slot);
                writer.WriteValueSafe(pick.Position);
            }

            _messaging.SendNamedMessage(
                PicksMessage,
                clients,
                writer,
                NetworkDelivery.ReliableFragmentedSequenced
            );
            Debug.Log(
                $"{LogPrefix} 환풍구 목록 {_hostPicks.Count}개를 클라이언트 "
                    + $"{string.Join(", ", clients)} 에 보냈습니다 (시드 {_hostSeed}).",
                this
            );
        }

        private void OnPicksReceived(ulong sender, FastBufferReader reader)
        {
            reader.ReadValueSafe(out int seed);
            reader.ReadValueSafe(out int count);
            if (count < 0 || count > MaxPicks)
            {
                Debug.LogError(
                    $"{LogPrefix} 서버가 보낸 환풍구 목록 크기가 이상합니다 ({count}).",
                    this
                );
                return;
            }

            var picks = new List<VentPick>(count);
            for (int index = 0; index < count; index++)
            {
                reader.ReadValueSafe(out string candidateId);
                reader.ReadValueSafe(out int floorIndex);
                reader.ReadValueSafe(out int slot);
                reader.ReadValueSafe(out Vector3 position);
                picks.Add(new VentPick(candidateId, floorIndex, slot, position));
            }

            _receivedSeed = seed;
            _receivedPicks = picks;
            Debug.Log(
                $"{LogPrefix} 서버에서 환풍구 목록 {count}개를 받았습니다 (시드 {seed}).",
                this
            );
        }

        private void CheckTimeout(string what)
        {
            if (Time.realtimeSinceStartup <= _deadline)
            {
                return;
            }

            _timedOut = true;
            Debug.LogError(
                $"{LogPrefix} {_readyTimeout:0}초 안에 배치하지 못했습니다. {what}",
                this
            );
        }

        private static bool IsMapReady(Transform root)
        {
            foreach (Transform child in root)
            {
                if (child.Find("Points") != null && child.Find("Structure") != null)
                {
                    return true;
                }
            }

            return false;
        }

        // 시드는 MapSeedSync 가 정한 값을 그대로 쓴다. 모든 피어가 같은 값을 받기 때문이다.
        // MapSeedSync 가 없는 Sandbox 에서는 맵 모양에서 시드를 만든다(같은 맵이면 같은 값).
        private bool TryGetSeed(Transform root, out int seed, out string source)
        {
            MapSeedSync sync = FindFirstObjectByType<MapSeedSync>();
            if (sync != null)
            {
                seed = sync.Seed;
                source = "MapSeedSync";
                return true;
            }

            seed = LayoutSeed(root);
            source = "맵 모양 해시 (MapSeedSync 없음)";
            return true;
        }

        private static int LayoutSeed(Transform mapRoot)
        {
            unchecked
            {
                int hash = 17;
                foreach (Transform child in mapRoot)
                {
                    Vector3 position = child.position;
                    hash = (hash * 31) + Mathf.RoundToInt(position.x);
                    hash = (hash * 31) + Mathf.RoundToInt(position.y);
                    hash = (hash * 31) + Mathf.RoundToInt(position.z);
                }

                return hash & 0x7fffffff;
            }
        }

        public void Place(Transform root, int seed, string seedSource)
        {
            Place(root, seed, seedSource, null, false);
        }

        // 마지막 배치에서 실제로 놓은 목록. 멀티플레이 서버라면 클라이언트에 보낸 것과 같다.
        public IReadOnlyList<VentPick> LastPicks { get; private set; } = new List<VentPick>();

        // 검증 도구용. 네트워크 없이 멀티플레이 서버·클라이언트와 같은 경로로 놓는다.
        public void PlaceAsHost(Transform root, int seed, string seedSource)
        {
            Place(root, seed, seedSource, null, true);
        }

        public void PlaceFromPicks(
            Transform root,
            int seed,
            string seedSource,
            IReadOnlyList<VentPick> picks
        )
        {
            Place(root, seed, seedSource, picks, false);
        }

        // picks: 서버가 보낸 목록(클라이언트). asHost: 멀티플레이 서버라 NavMesh로 골라 목록을 보낸다.
        private void Place(
            Transform root,
            int seed,
            string seedSource,
            IReadOnlyList<VentPick> picks,
            bool asHost
        )
        {
            LastSeed = seed;
            LastSeedSource = seedSource;
            PlacedCount = 0;
            LastPicks = new List<VentPick>();
            LastSignature = string.Empty;
            LastAudit = string.Empty;
            LastAuditPassed = false;

            if (_ventPrefab == null)
            {
                LastReport =
                    "VentModule 프리팹이 비어 있습니다. Inspector 의 Vent Prefab 을 채우세요.";
                Debug.LogError($"{LogPrefix} {LastReport}", this);
                return;
            }

            ClearPrevious(root);

            // 멀티플레이 서버는 NavMesh로 확인해 고르고 그 결과를 클라이언트에 보내므로 피어마다 갈리지 않는다.
            bool requireNavAccess = asHost || _mode == SelectionMode.ServerFiltered;
            bool hasNavMesh = NavMesh.CalculateTriangulation().indices.Length > 0;
            string how;
            if (picks != null)
            {
                how = $"서버 목록 {picks.Count}개를 따름";
            }
            else if (asHost)
            {
                how = "서버가 NavMesh로 골라 클라이언트에 보냄";
            }
            else
            {
                how = $"모드 {_mode}";
            }
            Debug.Log(
                $"{LogPrefix} 배치 시작. 시드 {seed} ({seedSource}), 층 높이 {_floorHeight:0.#}m, "
                    + $"층당 {_ventsPerFloor}개, {how}, 이 피어 NavMesh {(hasNavMesh ? "있음" : "없음")}",
                this
            );

            if (!asHost && picks == null && _mode == SelectionMode.ServerFiltered)
            {
                Debug.LogWarning(
                    $"{LogPrefix} ServerFiltered 는 NavMesh 유무에 따라 후보가 달라집니다. "
                        + "멀티플레이에서는 Deterministic 을 쓰세요.",
                    this
                );
            }

            // 진입 공간 검사(OverlapBox)는 씬의 모든 콜라이더를 본다.
            // 배치 시점에 맵 밖 콜라이더(플레이어·괴물)가 있으면 피어마다 후보가 갈릴 수 있다.
            // 읽기만 하고 배치는 바꾸지 않는다.
            LastForeignColliders = ForeignColliderReport(root);
            if (!string.IsNullOrEmpty(LastForeignColliders))
            {
                Debug.LogWarning(
                    $"{LogPrefix} 배치 시점에 맵 밖 콜라이더가 있습니다. "
                        + $"피어마다 후보가 달라질 수 있습니다.\n    {LastForeignColliders}",
                    this
                );
            }

            bool placed = VentMapAdapter.TryPlaceVents(
                root,
                _ventPrefab,
                seed,
                _ventsPerFloor,
                _floorHeight,
                requireNavAccess,
                picks,
                out string report,
                out List<VentPick> placedPicks
            );

            LastPicks = placedPicks;

            // 실패해도 빈 목록을 보내야 클라이언트가 서버 목록을 기다리다 시간 초과로 끝나지 않는다.
            if (asHost)
            {
                _hostSeed = seed;
                _hostPicks = placedPicks;
                NetworkManager network = NetworkManager.Singleton;
                if (network != null)
                {
                    SendPicks(
                        network
                            .ConnectedClientsIds.Where(id => id != NetworkManager.ServerClientId)
                            .ToList()
                    );
                }
            }

            LastReport = report;
            LastCensus = BuildCensus(root, !placed);
            if (!placed)
            {
                LastDoorAudit = BuildDoorAudit(root);
                Debug.LogError(
                    $"{LogPrefix} 환풍구 배치 실패. {report}\n  후보 집계\n{LastCensus}\n"
                        + $"  문 전수 조사\n{LastDoorAudit}",
                    this
                );
                return;
            }

            var modules = CollectModules(root);
            PlacedCount = modules.Count;
            int floors = CountFloors(root, _floorHeight);
            int full = modules
                .GroupBy(module => module.FloorIndex)
                .Count(group => group.Count() >= _ventsPerFloor);
            if (full < floors)
            {
                LastDoorAudit = BuildDoorAudit(root);
                Debug.LogWarning(
                    $"{LogPrefix} 환풍구가 모든 층에 들어가지 못했습니다 "
                        + $"({full}/{floors}층).\n{LastDoorAudit}",
                    this
                );
            }
            LastSignature = BuildSignature(root, modules);

            Debug.Log(
                $"{LogPrefix} {report}\n  층별 {FloorBreakdown(modules)}\n  배치 서명 {LastSignature}",
                this
            );

            if (_auditNavAccess)
            {
                RunAudit(root);
            }
        }

        // 맵에 속하지 않은 물리 콜라이더를 모은다. 플레이어·괴물·기타 스폰물이 여기 걸린다.
        // OverlapBox 는 QueryTriggerInteraction.Ignore 를 쓰므로 트리거는 세지 않는다.
        private static string ForeignColliderReport(Transform root)
        {
            var names = new List<string>();
            foreach (
                Collider collider in Object.FindObjectsByType<Collider>(FindObjectsSortMode.None)
            )
            {
                if (collider == null || collider.isTrigger || !collider.enabled)
                {
                    continue;
                }

                if (collider.transform.IsChildOf(root))
                {
                    continue;
                }

                names.Add($"{collider.transform.root.name}/{collider.name}");
            }

            if (names.Count == 0)
            {
                return string.Empty;
            }

            return $"{names.Count}개: " + string.Join(", ", names.Distinct().Take(MaxAuditLines));
        }

        // VentMapAdapter 는 "막힌 문이 아닌 것"을 전부 열린 통로로 묶어 세기 때문에,
        // Build 가 문 벽을 못 찾은 경우와 진짜 열린 문이 구분되지 않는다.
        // 여기서는 맵의 DoorPoint 를 하나도 빠뜨리지 않고 직접 분류하고,
        // 후보가 안 생긴 막힌 문은 TryFindWallSurface 와 같은 레이캐스트를 다시 쏴서
        // 무엇에 맞았는지(또는 못 맞혔는지)까지 적는다.
        private string BuildDoorAudit(Transform root)
        {
            var rooms = new List<Transform>();
            foreach (Transform room in root)
            {
                if (room.Find("Points") != null && room.Find("Structure") != null)
                {
                    rooms.Add(room);
                }
            }

            var candidatePoints = new List<Vector3>();
            Transform candidateRoot = root.Find(CandidatesName);
            if (candidateRoot != null)
            {
                foreach (Transform candidate in candidateRoot)
                {
                    candidatePoints.Add(candidate.position);
                }
            }

            var stats = new Dictionary<int, int[]>();
            var misses = new Dictionary<int, List<string>>();
            foreach (Transform room in rooms)
            {
                foreach (Transform door in room.Find("Points"))
                {
                    if (!door.name.StartsWith("DoorPoint"))
                    {
                        continue;
                    }

                    int floor = Mathf.RoundToInt(door.position.y / _floorHeight);
                    if (!stats.ContainsKey(floor))
                    {
                        stats[floor] = new int[5];
                        misses[floor] = new List<string>();
                    }

                    stats[floor][0]++;
                    if (FindPartner(door, room, rooms) != null)
                    {
                        stats[floor][1]++;
                        continue;
                    }

                    WallState state = InspectWall(room.Find("Structure"), door);
                    if (state == WallState.Missing)
                    {
                        stats[floor][3]++;
                        misses[floor].Add($"{room.name}/{door.name}: 문 벽을 찾지 못함");
                        continue;
                    }

                    if (state == WallState.Open)
                    {
                        stats[floor][1]++;
                        continue;
                    }

                    stats[floor][2]++;
                    if (HasCandidateNear(candidatePoints, door.position))
                    {
                        stats[floor][4]++;
                        continue;
                    }

                    misses[floor].Add($"{room.name}/{door.name}: {ProbeWall(door)}");
                }
            }

            var text = new StringBuilder();
            foreach (var floor in stats.OrderBy(entry => entry.Key))
            {
                int[] row = floor.Value;
                text.AppendLine(
                    $"    {floor.Key + 1}층 DoorPoint {row[0]}개 = 열린 문 {row[1]}, "
                        + $"막힌 문 {row[2]}, 문 벽 없음 {row[3]} / 막힌 문 중 후보 {row[4]}개"
                );
                foreach (string miss in misses[floor.Key].Take(MaxAuditLines))
                {
                    text.AppendLine($"      누락 {miss}");
                }
            }

            return text.ToString().TrimEnd();
        }

        private enum WallState
        {
            Missing = 0,
            Open = 1,
            Closed = 2,
        }

        // IsClosedDoor 와 같은 기준. 다만 "없음"과 "열림"을 나눠서 돌려준다.
        private static WallState InspectWall(Transform structure, Transform door)
        {
            var state = WallState.Missing;
            foreach (Transform wall in structure)
            {
                if (!wall.name.StartsWith(WallDoorPrefix))
                {
                    continue;
                }

                Vector3 center =
                    wall.position + (wall.rotation * new Vector3(0f, 0f, DoorWallOffset));
                if ((center - door.position).sqrMagnitude >= DoorWallToleranceSqr)
                {
                    continue;
                }

                if (!wall.gameObject.activeSelf)
                {
                    return WallState.Closed;
                }

                state = WallState.Open;
            }

            return state;
        }

        private static bool HasCandidateNear(List<Vector3> candidates, Vector3 doorPosition)
        {
            foreach (Vector3 candidate in candidates)
            {
                if ((candidate - doorPosition).sqrMagnitude < CandidateMatchSqr)
                {
                    return true;
                }
            }

            return false;
        }

        // TryFindWallSurface 와 같은 레이캐스트를 다시 쏴서 무엇에 맞았는지 본다.
        private static string ProbeWall(Transform door)
        {
            Vector3 inward = -door.forward;
            inward.y = 0f;
            if (inward.sqrMagnitude < 0.0001f)
            {
                return "문 방향을 정할 수 없음";
            }

            inward = inward.normalized;
            Vector3 origin =
                door.position + (inward * SurfaceProbeDistance) + (Vector3.up * SurfaceProbeHeight);
            if (
                Physics.Raycast(
                    origin,
                    -inward,
                    out RaycastHit hit,
                    SurfaceProbeDistance + 0.5f,
                    Physics.AllLayers,
                    QueryTriggerInteraction.Ignore
                )
            )
            {
                return $"레이캐스트가 '{hit.collider.name}' 에 맞음 (거리 {hit.distance:F2}m)";
            }

            return $"레이캐스트가 아무것도 맞히지 못함 (원점 {origin:F2}, 방향 {-inward:F2})";
        }

        // 왜 후보가 모자랐는지 숫자로 남긴다.
        // VentMapAdapter 는 막힌 문을 찾아 VentCandidates 아래에 후보를 만들어 두므로,
        // 실패한 뒤에도 그 자리에 남아 있는 후보를 그대로 훑어 층별로 센다.
        private static string BuildCensus(Transform root, bool withReasons)
        {
            Transform candidateRoot = root.Find(CandidatesName);
            if (candidateRoot == null)
            {
                return "    VentCandidates 루트가 없습니다 (막힌 문을 하나도 찾지 못함).";
            }

            var points = candidateRoot.GetComponentsInChildren<VentPlacementPoint>();
            if (points.Length == 0)
            {
                return "    후보가 하나도 만들어지지 않았습니다.";
            }

            var text = new StringBuilder();
            foreach (var floor in points.GroupBy(p => p.FloorIndex).OrderBy(g => g.Key))
            {
                var rejected = new List<string>();
                int valid = 0;
                foreach (VentPlacementPoint point in floor)
                {
                    if (point.IsValid(out string reason))
                    {
                        valid++;
                    }
                    else
                    {
                        rejected.Add($"{point.StableId}: {reason}");
                    }
                }

                text.AppendLine(
                    $"    {floor.Key + 1}층 후보 {floor.Count()}개 중 기하 검사 통과 {valid}개"
                );
                if (!withReasons)
                {
                    continue;
                }

                foreach (string reason in rejected)
                {
                    text.AppendLine($"      탈락 {reason}");
                }
            }

            return text.ToString().TrimEnd();
        }

        // 서버(= NavMesh 를 구운 피어)에서만 의미가 있다. 결과를 남기되 배치는 바꾸지 않는다.
        // 배치를 바꾸면 클라이언트와 좌표가 어긋나기 때문이다.
        public bool RunAudit(Transform root)
        {
            if (NavMesh.CalculateTriangulation().indices.Length == 0)
            {
                LastAudit = "이 피어에는 NavMesh 가 없어 감사를 건너뜁니다 (클라이언트는 정상).";
                LastAuditPassed = true;
                Debug.Log($"{LogPrefix} {LastAudit}", this);
                return true;
            }

            var modules = CollectModules(root);
            var failures = new List<string>();
            foreach (VentModule module in modules)
            {
                if (module.MonsterVent == null)
                {
                    failures.Add($"{module.VentId}: MonsterVent 참조 없음");
                    continue;
                }

                Vector3 access = module.MonsterAccessPosition;
                if (!NavMesh.SamplePosition(access, out _, AuditRadius, NavMesh.AllAreas))
                {
                    failures.Add($"{module.VentId}: 진입 지점 {access:F2} 이 NavMesh 밖");
                }
            }

            LastAuditPassed = failures.Count == 0;
            if (LastAuditPassed)
            {
                LastAudit =
                    $"환풍구 {modules.Count}개 모두 괴물 진입 지점이 NavMesh 위에 있습니다.";
                Debug.Log($"{LogPrefix} 감사 통과. {LastAudit}", this);
                return true;
            }

            LastAudit =
                $"환풍구 {failures.Count}/{modules.Count}개의 진입 지점을 괴물이 쓸 수 없습니다. "
                + string.Join(" | ", failures);
            Debug.LogError(
                $"{LogPrefix} 감사 실패. {LastAudit}\n"
                    + "  배치는 그대로 둡니다. 지우면 클라이언트와 좌표가 어긋납니다.",
                this
            );
            return false;
        }

        public void ClearPrevious(Transform root)
        {
            if (root == null)
            {
                return;
            }

            // Play Mode 의 Destroy 는 프레임 끝까지 미뤄지는데 Transform.Find 는 그 사이에도
            // 같은 자식을 계속 돌려준다. 그래서 Find 로 다시 찾는 반복문을 쓰면 빠져나오지 못한다.
            // 한 번만 훑어 모으고, 부모에서 먼저 떼어낸 뒤 지운다.
            var stale = new List<Transform>();
            foreach (Transform child in root)
            {
                if (
                    child.name == CandidatesName
                    || child.name == GeneratedVentsName
                    || child.name == GeneratorName
                )
                {
                    stale.Add(child);
                }
            }

            foreach (Transform child in stale)
            {
                child.SetParent(null, false);
                if (Application.isPlaying)
                {
                    child.gameObject.SetActive(false);
                    Destroy(child.gameObject);
                }
                else
                {
                    DestroyImmediate(child.gameObject);
                }
            }
        }

        private static int CountFloors(Transform mapRoot, float floorHeight)
        {
            int top = -1;
            foreach (Transform room in mapRoot)
            {
                if (room.Find("Points") != null)
                {
                    top = Mathf.Max(top, Mathf.RoundToInt(room.position.y / floorHeight));
                }
            }

            return top + 1;
        }

        private static Transform FindPartner(Transform door, Transform owner, List<Transform> rooms)
        {
            foreach (Transform room in rooms)
            {
                if (room == owner)
                {
                    continue;
                }

                foreach (Transform other in room.Find("Points"))
                {
                    if (!other.name.StartsWith("DoorPoint"))
                    {
                        continue;
                    }

                    if ((other.position - door.position).sqrMagnitude >= 0.01f)
                    {
                        continue;
                    }

                    if (Vector3.Dot(other.forward, door.forward) < -0.99f)
                    {
                        return other;
                    }
                }
            }

            return null;
        }

        private static List<VentModule> CollectModules(Transform root)
        {
            Transform generated = root.Find(GeneratedVentsName);
            if (generated == null)
            {
                return new List<VentModule>();
            }

            return generated
                .GetComponentsInChildren<VentModule>()
                .OrderBy(module => module.VentId, System.StringComparer.Ordinal)
                .ToList();
        }

        // 피어끼리 비교할 수 있는 한 줄 서명. VentPlacementGenerator 의 것을 우선 쓴다.
        private static string BuildSignature(Transform root, List<VentModule> modules)
        {
            Transform generator = root.Find(GeneratorName);
            VentPlacementGenerator component =
                generator == null ? null : generator.GetComponent<VentPlacementGenerator>();
            if (component != null)
            {
                return component.CurrentLayoutSignature();
            }

            var text = new StringBuilder();
            foreach (VentModule module in modules)
            {
                if (text.Length > 0)
                {
                    text.Append('|');
                }

                text.Append(
                    $"{module.VentId}:{module.transform.position:F3}"
                        + $":{module.transform.eulerAngles.y:F1}"
                );
            }

            return text.ToString();
        }

        private static string FloorBreakdown(List<VentModule> modules)
        {
            return string.Join(
                ", ",
                modules
                    .GroupBy(module => module.FloorIndex)
                    .OrderBy(group => group.Key)
                    .Select(group => $"{group.Key + 1}층 {group.Count()}개")
            );
        }
    }
}
