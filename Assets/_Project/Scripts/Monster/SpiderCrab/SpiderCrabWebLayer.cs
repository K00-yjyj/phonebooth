using System.Collections.Generic;
using FactoryEscape.Escape;
using FactoryEscape.Hiding;
using FactoryEscape.Player;
using FactoryEscape.Telephone;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace FactoryEscape.Monster
{
    // SpiderCrab이 주기적으로 바닥에 거미줄을 친다(S15P31E107-582).
    // 설치·발동·자동 소멸은 모두 서버가 정하고, 거미줄 목록(NetworkList)만 클라이언트에 보낸다. 각 피어는 목록대로 거미줄을 그린다.
    // 밟은 사람은 스태미나가 즉시 0이 된다(FirstPersonPlayerController.DepleteStamina, 소유자에서 실행). 그 밖의 둔화는 없다.
    // 거미줄은 괴물이 몸을 바닥에 둔 채 실제로 지나간 자리 중, 스폰·숨는 곳·문 근처가 아니고 옆으로 비켜 갈 폭이 남는 곳에만 친다.
    // 괴물이 사라지면(라운드 종료로 씬이 내려가면) 목록과 그려진 거미줄도 함께 사라진다.
    [RequireComponent(typeof(MonsterBrain), typeof(SpiderCrabSurfaceCrawl))]
    public sealed class SpiderCrabWebLayer : NetworkBehaviour
    {
        public struct Web : INetworkSerializable, System.IEquatable<Web>
        {
            public int Id;
            public Vector3 Position;
            public float Yaw;
            public double PlacedAt;

            public void NetworkSerialize<T>(BufferSerializer<T> serializer)
                where T : IReaderWriter
            {
                serializer.SerializeValue(ref Id);
                serializer.SerializeValue(ref Position);
                serializer.SerializeValue(ref Yaw);
                serializer.SerializeValue(ref PlacedAt);
            }

            public bool Equals(Web other)
            {
                return Id == other.Id;
            }
        }

        private const string PlayerStartName = "PlayerStart";
        private const float HistoryInterval = 0.5f;
        private const float HistorySeconds = 90f;

        // 바로 발밑(방금 지난 곳)이 아닌, 조금 전에 지난 자리를 고른다.
        private const float MinPathAge = 4f;

        [Header("설치 주기·개수·수명")]
        [SerializeField, Min(1f)]
        private float _placeInterval = 60f;

        [SerializeField, Min(1)]
        private int _maxWebs = 2;

        [SerializeField, Min(1f)]
        private float _lifetime = 120f;

        [Header("크기·밟기 판정")]
        [SerializeField, Min(0.2f)]
        private float _webRadius = 0.5f;

        // 플레이어 발밑(루트)이 거미줄 중심에서 이 거리 안이면 밟은 것이다.
        [SerializeField, Min(0.1f)]
        private float _triggerRadius = 0.5f;

        [SerializeField, Min(0.1f)]
        private float _triggerHeight = 0.6f;

        [Header("설치 금지 거리")]
        [SerializeField, Min(0f)]
        private float _playerStartClearance = 10f;

        [SerializeField, Min(0f)]
        private float _hidingSpotClearance = 2f;

        [SerializeField, Min(0f)]
        private float _boothClearance = 2.5f;

        [SerializeField, Min(0f)]
        private float _elevatorClearance = 4f;

        [SerializeField, Min(0f)]
        private float _ventClearance = 1.5f;

        [SerializeField, Min(0f)]
        private float _otherWebClearance = 5f;

        [SerializeField, Min(0f)]
        private float _playerClearance = 2.5f;

        // 거미줄을 놓고도 옆으로 이만큼(NavMesh 폭)이 남아야 친다. 통로를 완전히 막지 않게 한다.
        [SerializeField, Min(0f)]
        private float _passWidth = 1.2f;

        [Header("모습·소리")]
        [SerializeField]
        private Material _webMaterial;

        [SerializeField]
        private AudioClip _placeClip;

        [SerializeField]
        private AudioClip _triggerClip;

        [SerializeField, Range(0f, 1f)]
        private float _placeVolume = 0.8f;

        [SerializeField, Range(0f, 1f)]
        private float _triggerVolume = 1f;

        private readonly NetworkList<Web> _webs = new NetworkList<Web>();
        private readonly List<(Vector3 Position, Vector3 Direction, float Time)> _history =
            new List<(Vector3, Vector3, float)>();
        private readonly Dictionary<int, SpiderWebVisual> _visuals =
            new Dictionary<int, SpiderWebVisual>();
        private readonly List<int> _candidateOrder = new List<int>();

        private MonsterBrain _brain;
        private SpiderCrabSurfaceCrawl _crawl;
        private float _nextHistory;
        private double _nextPlaceAt;
        private int _nextId = 1;

        public int WebCount => _webs.Count;

        // 확인용(서버): 이번 판에서 설치·밟힘·자동 소멸·건너뜀 횟수.
        public int PlacedCount { get; private set; }
        public int TriggeredCount { get; private set; }
        public int ExpiredCount { get; private set; }
        public int SkippedFullCount { get; private set; }
        public int SkippedNoSpotCount { get; private set; }

        public Web WebAt(int index) => _webs[index];

        private void Awake()
        {
            _brain = GetComponent<MonsterBrain>();
            _crawl = GetComponent<SpiderCrabSurfaceCrawl>();
        }

        public override void OnNetworkSpawn()
        {
            _webs.OnListChanged += OnWebsChanged;
            foreach (Web web in _webs)
            {
                ShowWeb(web, false);
            }

            if (IsServer)
            {
                _nextPlaceAt = NetworkManager.ServerTime.Time + _placeInterval;
            }
        }

        public override void OnNetworkDespawn()
        {
            _webs.OnListChanged -= OnWebsChanged;
            ClearVisuals();
        }

        public override void OnDestroy()
        {
            ClearVisuals();
            base.OnDestroy();
        }

        private void Update()
        {
            if (!IsSpawned || !IsServer || !_brain.enabled)
            {
                return;
            }

            double now = NetworkManager.ServerTime.Time;
            RecordPath();
            CheckTriggers();
            ExpireWebs(now);
            if (now >= _nextPlaceAt)
            {
                _nextPlaceAt += _placeInterval;
                TryPlace(now);
            }
        }

        // 몸이 바닥에 있고 보이는 동안 루트가 지난 자리를 남긴다. 벽·천장으로 지난 곳 아래 바닥은 실제로 지난 곳이 아니다.
        private void RecordPath()
        {
            if (Time.time < _nextHistory)
            {
                return;
            }

            _nextHistory = Time.time + HistoryInterval;
            if (_crawl.IsOffFloor || !_brain.IsVisible || _brain.IsInVent)
            {
                return;
            }

            Vector3 direction = transform.forward;
            if (_history.Count > 0)
            {
                Vector3 moved = transform.position - _history[_history.Count - 1].Position;
                moved.y = 0f;
                if (moved.sqrMagnitude < 0.04f)
                {
                    return;
                }

                direction = moved.normalized;
            }

            _history.Add((transform.position, direction, Time.time));
            while (_history.Count > 0 && Time.time - _history[0].Time > HistorySeconds)
            {
                _history.RemoveAt(0);
            }
        }

        // 서버에서 산 플레이어 발밑이 거미줄 위인지 본다. 목록에서 먼저 빼므로 같은 거미줄이 두 번 발동하지 않는다.
        private void CheckTriggers()
        {
            for (int i = _webs.Count - 1; i >= 0; i--)
            {
                Web web = _webs[i];
                foreach (MonsterTarget target in MonsterTarget.Active)
                {
                    if (!target.IsAlive || !IsOnWeb(target.Position, web.Position))
                    {
                        continue;
                    }

                    var player = target.GetComponent<FirstPersonPlayerController>();
                    var network = target.GetComponent<NetworkObject>();
                    if (player == null || network == null || !network.IsSpawned)
                    {
                        continue;
                    }

                    _webs.RemoveAt(i);
                    TriggeredCount++;
                    Debug.Log(
                        $"[SpiderCrabWeb] {web.Id}번 거미줄을 {network.OwnerClientId}번 플레이어가 밟음 (남은 {_webs.Count}개)"
                    );
                    DepleteStaminaRpc(
                        network.NetworkObjectId,
                        RpcTarget.Single(network.OwnerClientId, RpcTargetUse.Temp)
                    );
                    WebTriggeredRpc(web.Position);
                    break;
                }
            }
        }

        private bool IsOnWeb(Vector3 feet, Vector3 web)
        {
            Vector3 offset = feet - web;
            if (Mathf.Abs(offset.y) > _triggerHeight)
            {
                return false;
            }

            offset.y = 0f;
            return offset.sqrMagnitude <= _triggerRadius * _triggerRadius;
        }

        private void ExpireWebs(double now)
        {
            for (int i = _webs.Count - 1; i >= 0; i--)
            {
                if (now - _webs[i].PlacedAt >= _lifetime)
                {
                    Debug.Log(
                        $"[SpiderCrabWeb] {_webs[i].Id}번 거미줄 자동 소멸({_lifetime:F0}초)"
                    );
                    _webs.RemoveAt(i);
                    ExpiredCount++;
                }
            }
        }

        private void TryPlace(double now)
        {
            if (_webs.Count >= _maxWebs)
            {
                SkippedFullCount++;
                Debug.Log($"[SpiderCrabWeb] 거미줄 {_webs.Count}개가 이미 있어 이번 설치를 건너뜀");
                return;
            }

            if (!TryFindSpot(out Vector3 position, out float yaw))
            {
                SkippedNoSpotCount++;
                Debug.Log("[SpiderCrabWeb] 지나온 길에 설치할 자리가 없어 이번 설치를 건너뜀");
                return;
            }

            var web = new Web
            {
                Id = _nextId++,
                Position = position,
                Yaw = yaw,
                PlacedAt = now,
            };
            _webs.Add(web);
            PlacedCount++;
            Debug.Log($"[SpiderCrabWeb] {web.Id}번 거미줄 설치 {position} (총 {_webs.Count}개)");
        }

        // 지나온 길을 무작위 순서로 보며 처음 맞는 자리를 고른다.
        private bool TryFindSpot(out Vector3 position, out float yaw)
        {
            position = Vector3.zero;
            yaw = 0f;
            _candidateOrder.Clear();
            for (int i = 0; i < _history.Count; i++)
            {
                if (Time.time - _history[i].Time >= MinPathAge)
                {
                    _candidateOrder.Add(i);
                }
            }

            for (int i = _candidateOrder.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (_candidateOrder[i], _candidateOrder[j]) = (_candidateOrder[j], _candidateOrder[i]);
            }

            Transform playerStart = FindPlayerStart();
            TelephoneBoothDoor[] booths = FindObjectsByType<TelephoneBoothDoor>(
                FindObjectsSortMode.None
            );
            ElevatorDoor[] elevators = FindObjectsByType<ElevatorDoor>(FindObjectsSortMode.None);
            foreach (int index in _candidateOrder)
            {
                (Vector3 point, Vector3 direction, _) = _history[index];
                if (
                    TryFitSpot(point, direction, out position)
                    && IsClearOf(position, playerStart, booths, elevators)
                )
                {
                    yaw = Random.Range(0f, 360f);
                    return true;
                }
            }

            return false;
        }

        // 지나간 방향에 수직으로 NavMesh 폭을 재서, 거미줄을 한쪽 가장자리로 붙이고도 반대쪽에 지나갈 폭이 남으면 그 자리를 쓴다.
        private bool TryFitSpot(Vector3 point, Vector3 direction, out Vector3 spot)
        {
            spot = point;
            if (!NavMesh.SamplePosition(point, out NavMeshHit onMesh, 0.3f, NavMesh.AllAreas))
            {
                return false;
            }

            Vector3 center = onMesh.position;
            Vector3 side = Vector3.Cross(Vector3.up, direction).normalized;
            float right = EdgeDistance(center, side);
            float left = EdgeDistance(center, -side);
            float width = left + right;
            float diameter = _webRadius * 2f;
            if (width < diameter + _passWidth)
            {
                return false;
            }

            // 가까운 가장자리 쪽으로 붙인다. 가장자리에서 반지름만큼 떨어뜨려 벽에 겹치지 않게 한다.
            bool towardRight = right <= left;
            float edge = towardRight ? right : left;
            float shift = Mathf.Max(0f, edge - _webRadius);
            Vector3 candidate = center + (towardRight ? side : -side) * shift;
            if (!NavMesh.SamplePosition(candidate, out NavMeshHit placed, 0.2f, NavMesh.AllAreas))
            {
                return false;
            }

            spot = placed.position;
            return IsFlatFloor(spot);
        }

        private static float EdgeDistance(Vector3 from, Vector3 direction)
        {
            const float MaxProbe = 6f;
            return NavMesh.Raycast(
                from,
                from + direction * MaxProbe,
                out NavMeshHit hit,
                NavMesh.AllAreas
            )
                ? hit.distance
                : MaxProbe;
        }

        // 계단·경사·턱 위가 아닌 평평한 바닥이어야 한다. 거미줄 둘레 네 곳의 바닥 높이가 같아야 한다.
        private bool IsFlatFloor(Vector3 spot)
        {
            if (
                !Physics.Raycast(
                    spot + Vector3.up * 0.5f,
                    Vector3.down,
                    out RaycastHit hit,
                    1.2f,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore
                )
                || hit.normal.y < 0.97f
            )
            {
                return false;
            }

            for (int i = 0; i < 4; i++)
            {
                Vector3 offset = Quaternion.Euler(0f, 90f * i, 0f) * Vector3.forward * _webRadius;
                if (
                    !Physics.Raycast(
                        spot + offset + Vector3.up * 0.5f,
                        Vector3.down,
                        out RaycastHit ring,
                        1.2f,
                        Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore
                    )
                    || Mathf.Abs(ring.point.y - hit.point.y) > 0.05f
                )
                {
                    return false;
                }
            }

            return true;
        }

        private bool IsClearOf(
            Vector3 spot,
            Transform playerStart,
            TelephoneBoothDoor[] booths,
            ElevatorDoor[] elevators
        )
        {
            if (playerStart != null && IsWithin(spot, playerStart.position, _playerStartClearance))
            {
                return false;
            }

            foreach (IHidingSpot hiding in HidingSpots.All)
            {
                if (
                    hiding.Root != null
                    && IsWithin(spot, hiding.Root.position, _hidingSpotClearance)
                )
                {
                    return false;
                }
            }

            foreach (TelephoneBoothDoor booth in booths)
            {
                if (IsWithin(spot, booth.transform.position, _boothClearance))
                {
                    return false;
                }
            }

            foreach (ElevatorDoor elevator in elevators)
            {
                if (IsWithin(spot, elevator.transform.position, _elevatorClearance))
                {
                    return false;
                }
            }

            foreach (MonsterVent vent in MonsterVent.Active)
            {
                if (IsWithin(spot, vent.Position, _ventClearance))
                {
                    return false;
                }
            }

            foreach (Web web in _webs)
            {
                if (IsWithin(spot, web.Position, _otherWebClearance))
                {
                    return false;
                }
            }

            foreach (MonsterTarget target in MonsterTarget.Active)
            {
                if (target.IsAlive && IsWithin(spot, target.Position, _playerClearance))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsWithin(Vector3 a, Vector3 b, float distance)
        {
            return (a - b).sqrMagnitude <= distance * distance;
        }

        private static Transform FindPlayerStart()
        {
            GameObject playerStart = GameObject.Find(PlayerStartName);
            return playerStart != null ? playerStart.transform : null;
        }

        // 밟은 사람의 소유자에서 스태미나를 비운다. 스태미나는 소유자가 계산하는 값이라 서버가 직접 바꾸지 않는다.
        [Rpc(SendTo.SpecifiedInParams)]
        private void DepleteStaminaRpc(ulong playerObjectId, RpcParams rpcParams)
        {
            if (
                !NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(
                    playerObjectId,
                    out NetworkObject playerObject
                )
            )
            {
                return;
            }

            var player = playerObject.GetComponent<FirstPersonPlayerController>();
            if (player != null)
            {
                player.DepleteStamina();
                Debug.Log("[SpiderCrabWeb] 거미줄을 밟아 스태미나가 0이 됨");
            }
        }

        [Rpc(SendTo.Everyone)]
        private void WebTriggeredRpc(Vector3 position)
        {
            PlayAt(_triggerClip, position, _triggerVolume);
        }

        private void OnWebsChanged(NetworkListEvent<Web> change)
        {
            switch (change.Type)
            {
                case NetworkListEvent<Web>.EventType.Add:
                    ShowWeb(change.Value, true);
                    break;
                case NetworkListEvent<Web>.EventType.Remove:
                case NetworkListEvent<Web>.EventType.RemoveAt:
                    HideWeb(change.Value.Id);
                    break;
                case NetworkListEvent<Web>.EventType.Clear:
                    ClearVisuals();
                    break;
            }
        }

        private void ShowWeb(Web web, bool playSound)
        {
            if (_visuals.ContainsKey(web.Id))
            {
                return;
            }

            _visuals[web.Id] = SpiderWebVisual.Create(
                web.Id,
                web.Position,
                web.Yaw,
                _webRadius,
                _webMaterial
            );
            if (playSound)
            {
                PlayAt(_placeClip, web.Position, _placeVolume);
            }
        }

        private void HideWeb(int id)
        {
            if (_visuals.TryGetValue(id, out SpiderWebVisual visual))
            {
                if (visual != null)
                {
                    Destroy(visual.gameObject);
                }

                _visuals.Remove(id);
            }
        }

        private void ClearVisuals()
        {
            foreach (SpiderWebVisual visual in _visuals.Values)
            {
                if (visual != null)
                {
                    Destroy(visual.gameObject);
                }
            }

            _visuals.Clear();
        }

        private void PlayAt(AudioClip clip, Vector3 position, float volume)
        {
            if (clip != null)
            {
                SpiderWebVisual.PlaySound(clip, position, volume, _brain.Settings);
            }
        }
    }
}
