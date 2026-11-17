#if UNITY_EDITOR
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using FactoryEscape.Monster;
using FactoryEscape.Networking;
using FactoryEscape.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace FactoryEscape.Testing
{
    // SpiderCrab 직접 확인용 단축키·상태 표시(S15P31E107-582, 에디터 전용). SpiderCrabPlayTestLauncher로 시작한 Gameplay에만 붙는다.
    // 게임 코드·프리팹·씬은 바꾸지 않는다. 테스트 조작은 이 판의 실행 중 인스턴스에만 적용되고 Play를 멈추면 사라진다.
    // 괴물·거미줄 조작은 서버(호스트)에서만 한다. 클라이언트는 상태 표시와 자기 플레이어 순간이동만 쓴다.
    public sealed class SpiderCrabPlayTestTool : MonoBehaviour
    {
        private const string PrefabPath =
            "Assets/_Project/Prefabs/Monsters/Variants/Monster_SpiderCrab.prefab";
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        private const int VerifiedSeed = 495089796;
        private const float FollowSpeed = 3f;
        private const float FollowGap = 2.5f;
        private const int LogLines = 8;

        private static readonly (string Name, Vector3 Position)[] _verifiedSpots =
        {
            ("door78 문 옆 복도(벽 반대편)", new Vector3(78.7f, 0.08f, 22.2f)),
            ("door78 방 안", new Vector3(76.6f, 0.08f, 28.3f)),
            ("door51 엘리베이터 문 앞", new Vector3(51.0f, 0.08f, 24.4f)),
        };

        private readonly List<string> _log = new List<string>();
        private readonly HashSet<int> _knownWebs = new HashSet<int>();
        private readonly StringBuilder _text = new StringBuilder();

        private NetworkManager _network;
        private MonsterBrain _brain;
        private SpiderCrabSurfaceCrawl _crawl;
        private SpiderCrabWebLayer _webs;
        private NavMeshAgent _agent;
        private FirstPersonPlayerController _player;
        private PlayerHealth _health;
        private bool _show = true;
        private bool _replaced;
        private bool _climbForced;
        private float _climbChanceOriginal;
        private bool _playersHidden;
        private bool _following;
        private float _nextFollow;
        private int _spotIndex;
        private float _lastStamina = -1f;
        private int _lastHits;
        private GUIStyle _style;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!SpiderCrabPlayTestLauncher.Armed || scene.name != NetworkSession.GameSceneName)
            {
                return;
            }

            var host = new GameObject("[SpiderCrabPlayTest]");
            SceneManager.MoveGameObjectToScene(host, scene);
            host.AddComponent<SpiderCrabPlayTestTool>();
        }

        private void Start()
        {
            _network = NetworkManager.Singleton;
            Log("테스트 도구 켜짐. F1로 안내를 접고 펼친다.");
        }

        private void OnDestroy()
        {
            // 다음 일반 Play에 고정 맵이 남지 않게 한다(도메인 리로드를 끈 설정 대비).
            if (SpiderCrabPlayTestLauncher.MapSeed != 0)
            {
                MapSeedSync.SeedOverride = 0;
            }
        }

        private void Update()
        {
            if (_network == null || !_network.IsListening)
            {
                return;
            }

            FindParts();
            if (_network.IsServer && !_replaced && _brain != null)
            {
                ReplaceRoundMonster();
            }

            TrackEvents();
            HandleKeys();
            if (_following)
            {
                Follow();
            }
        }

        private void FindParts()
        {
            if (_brain == null)
            {
                _brain = FindFirstObjectByType<MonsterBrain>();
                _crawl = _brain != null ? _brain.GetComponent<SpiderCrabSurfaceCrawl>() : null;
                _webs = _brain != null ? _brain.GetComponent<SpiderCrabWebLayer>() : null;
                _agent = _brain != null ? _brain.GetComponent<NavMeshAgent>() : null;
                _knownWebs.Clear();
            }

            NetworkObject local = _network.LocalClient?.PlayerObject;
            if (local != null && (_player == null || _player.gameObject != local.gameObject))
            {
                _player = local.GetComponent<FirstPersonPlayerController>();
                _health = local.GetComponent<PlayerHealth>();
            }
        }

        // 서버: 라운드 괴물이 SpiderCrab이 아니면 같은 자리에서 SpiderCrab으로 바꾼다(테스트 판 한정).
        private void ReplaceRoundMonster()
        {
            _replaced = true;
            if (_crawl != null)
            {
                Log("이번 판 괴물이 이미 SpiderCrab이다.");
                return;
            }

            Vector3 position = _brain.transform.position;
            Spawn(position);
            Log("라운드 괴물을 SpiderCrab으로 바꿨다.");
        }

        private void Spawn(Vector3 position)
        {
            foreach (
                MonsterBrain brain in FindObjectsByType<MonsterBrain>(FindObjectsSortMode.None)
            )
            {
                brain.GetComponent<NetworkObject>().Despawn(true);
            }

            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            GameObject monster = Instantiate(prefab, position, Quaternion.identity);
            monster.GetComponent<NetworkObject>().Spawn(true);
            _brain = monster.GetComponent<MonsterBrain>();
            _crawl = monster.GetComponent<SpiderCrabSurfaceCrawl>();
            _webs = monster.GetComponent<SpiderCrabWebLayer>();
            _agent = monster.GetComponent<NavMeshAgent>();
            _knownWebs.Clear();
            _climbForced = false;
            _following = false;
        }

        private void HandleKeys()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            if (keyboard.f1Key.wasPressedThisFrame)
            {
                _show = !_show;
            }

            if (keyboard.f9Key.wasPressedThisFrame)
            {
                TeleportToNextSpot();
            }

            bool server = _network.IsServer;
            if (
                !server
                && (
                    keyboard.f2Key.wasPressedThisFrame
                    || keyboard.f3Key.wasPressedThisFrame
                    || keyboard.f4Key.wasPressedThisFrame
                    || keyboard.f5Key.wasPressedThisFrame
                    || keyboard.f6Key.wasPressedThisFrame
                    || keyboard.f7Key.wasPressedThisFrame
                    || keyboard.f8Key.wasPressedThisFrame
                    || keyboard.f10Key.wasPressedThisFrame
                )
            )
            {
                Log("이 키는 호스트(메인 에디터)에서만 동작한다.");
                return;
            }

            if (!server || _player == null)
            {
                return;
            }

            if (keyboard.f2Key.wasPressedThisFrame)
            {
                SpawnFromPlayer(8f, "내 앞 8 m");
            }

            if (keyboard.f3Key.wasPressedThisFrame)
            {
                SpawnFar();
            }

            if (keyboard.f4Key.wasPressedThisFrame)
            {
                TogglePlayersHidden();
            }

            if (_crawl == null)
            {
                return;
            }

            if (keyboard.f5Key.wasPressedThisFrame)
            {
                ToggleClimb();
            }

            if (keyboard.f6Key.wasPressedThisFrame)
            {
                PlaceWebInFront();
            }

            if (keyboard.f7Key.wasPressedThisFrame)
            {
                PlaceWebNaturallyNow();
            }

            if (keyboard.f8Key.wasPressedThisFrame)
            {
                ClearWebs();
            }

            if (keyboard.f10Key.wasPressedThisFrame)
            {
                ToggleFollow();
            }
        }

        // 뒤·왼쪽·오른쪽·앞 순서로 20 m 떨어진, 길로 이어진 바닥에 소환한다.
        private void SpawnFar()
        {
            Transform player = _player.transform;
            Vector3[] directions = { -player.forward, -player.right, player.right, player.forward };
            string[] labels = { "뒤", "왼쪽", "오른쪽", "앞" };
            for (int i = 0; i < directions.Length; i++)
            {
                Vector3 flat = directions[i];
                flat.y = 0f;
                if (
                    TryGround(
                        player.position,
                        player.position + flat.normalized * 20f,
                        out Vector3 ground
                    )
                )
                {
                    Spawn(ground);
                    Log($"SpiderCrab 소환: 내 {labels[i]} 20 m {ground:F1}");
                    return;
                }
            }

            Log(
                "20 m 떨어진, 길로 이어진 바닥이 없어 소환하지 않았다(시작 엘리베이터 안이면 밖으로 나온 뒤 다시)."
            );
        }

        private void SpawnFromPlayer(float distance, string label)
        {
            Transform player = _player.transform;
            Vector3 flat = player.forward;
            flat.y = 0f;
            Vector3 wanted = player.position + flat.normalized * distance;
            if (!TryGround(player.position, wanted, out Vector3 ground))
            {
                Log(
                    $"{label}에 길로 이어진 바닥이 없어 소환하지 않았다(시작 엘리베이터 안이면 밖으로 나온 뒤 다시)."
                );
                return;
            }

            Spawn(ground);
            Log($"SpiderCrab 소환: {label} {ground:F1}");
        }

        // 플레이어 위치에서 NavMesh 길로 이어진 가장 가까운 바닥(같은 층)을 찾는다.
        private static bool TryGround(Vector3 from, Vector3 wanted, out Vector3 ground)
        {
            ground = wanted;
            if (!NavMesh.SamplePosition(from, out NavMeshHit start, 2f, NavMesh.AllAreas))
            {
                return false;
            }

            from = start.position;
            for (float radius = 1f; radius <= 8f; radius += 1f)
            {
                if (!NavMesh.SamplePosition(wanted, out NavMeshHit hit, radius, NavMesh.AllAreas))
                {
                    continue;
                }

                if (Mathf.Abs(hit.position.y - from.y) > 1.5f)
                {
                    continue;
                }

                var path = new NavMeshPath();
                if (
                    NavMesh.CalculatePath(from, hit.position, NavMesh.AllAreas, path)
                    && path.status == NavMeshPathStatus.PathComplete
                )
                {
                    ground = hit.position;
                    return true;
                }
            }

            return false;
        }

        // 서버: 모든 플레이어의 MonsterTarget을 꺼서 괴물이 보지도 공격하지도 못하게 한다(다시 누르면 켠다).
        private void TogglePlayersHidden()
        {
            _playersHidden = !_playersHidden;
            int count = 0;
            foreach (
                MonsterTarget target in FindObjectsByType<MonsterTarget>(FindObjectsSortMode.None)
            )
            {
                target.enabled = !_playersHidden;
                count++;
            }

            Log(
                _playersHidden
                    ? $"플레이어 {count}명을 괴물에게서 숨김(추격·공격·거미줄 발동 없음)"
                    : $"플레이어 {count}명 다시 보임"
            );
        }

        // 서버: 이 판 SpiderCrab의 벽 오르기 확률(_climbChancePerCheck)을 1로 올리거나 원래 값으로 되돌린다. 프리팹 값은 그대로다.
        private void ToggleClimb()
        {
            FieldInfo field = typeof(SpiderCrabSurfaceCrawl).GetField(
                "_climbChancePerCheck",
                Private
            );
            if (!_climbForced)
            {
                _climbChanceOriginal = (float)field.GetValue(_crawl);
                field.SetValue(_crawl, 1f);
            }
            else
            {
                field.SetValue(_crawl, _climbChanceOriginal);
            }

            _climbForced = !_climbForced;
            Log(
                _climbForced
                    ? $"벽 오르기 강제 켬(확률 {_climbChanceOriginal:F2} -> 1)"
                    : $"벽 오르기 원래 값 {_climbChanceOriginal:F2}"
            );
        }

        // 서버: 내 앞 2.5 m 바닥에 거미줄 하나를 바로 넣는다. 설치 조건(지난 길·폭·금지 거리)은 건너뛰고 목록·표시·밟기 판정은 실제 경로를 쓴다.
        private void PlaceWebInFront()
        {
            var list =
                (NetworkList<SpiderCrabWebLayer.Web>)
                    typeof(SpiderCrabWebLayer).GetField("_webs", Private).GetValue(_webs);
            Transform player = _player.transform;
            Vector3 flat = player.forward;
            flat.y = 0f;
            Vector3 wanted = player.position + flat.normalized * 2.5f;
            if (!NavMesh.SamplePosition(wanted, out NavMeshHit hit, 1.5f, NavMesh.AllAreas))
            {
                Log("앞에 바닥이 없어 거미줄을 넣지 않았다.");
                return;
            }

            int id = 9000;
            foreach (SpiderCrabWebLayer.Web web in list)
            {
                id = Mathf.Max(id, web.Id + 1);
            }

            list.Add(
                new SpiderCrabWebLayer.Web
                {
                    Id = id,
                    Position = hit.position,
                    Yaw = Random.Range(0f, 360f),
                    PlacedAt = _network.ServerTime.Time,
                }
            );
            Log($"거미줄 {id}번을 내 앞 {hit.position:F1}에 넣음(테스트 삽입)");
        }

        // 서버: 다음 자연 설치 시각을 지금으로 당긴다. 실제 설치 규칙(괴물이 4초 넘게 전에 지난 자리 등)을 그대로 쓴다.
        private void PlaceWebNaturallyNow()
        {
            typeof(SpiderCrabWebLayer)
                .GetField("_nextPlaceAt", Private)
                .SetValue(_webs, _network.ServerTime.Time);
            Log(
                $"자연 설치를 지금 시도(설치 {_webs.PlacedCount} / 꽉참 {_webs.SkippedFullCount} / 자리없음 {_webs.SkippedNoSpotCount})"
            );
        }

        private void ClearWebs()
        {
            var list =
                (NetworkList<SpiderCrabWebLayer.Web>)
                    typeof(SpiderCrabWebLayer).GetField("_webs", Private).GetValue(_webs);
            int count = list.Count;
            list.Clear();
            Log($"거미줄 {count}개 모두 지움");
        }

        // 서버: MonsterBrain을 잠시 멈추고 에이전트를 내 위치로 걷게 한다(3 m/s). 공격·거미줄 발동·설치는 멈춘다. 다시 누르면 원래대로.
        private void ToggleFollow()
        {
            if (!_following && _crawl.IsOffFloor)
            {
                Log("벽·천장에 있는 동안은 따라오기를 켜지 않는다. 바닥에 내려온 뒤 다시 누른다.");
                return;
            }

            _following = !_following;
            _brain.enabled = !_following;
            if (_following)
            {
                _agent.isStopped = false;
                _agent.speed = FollowSpeed;
                _nextFollow = 0f;
            }

            Log(
                _following
                    ? "따라오기 켬(MonsterBrain 멈춤, 공격 없음)"
                    : "따라오기 끔(MonsterBrain 다시 켬)"
            );
        }

        private void Follow()
        {
            if (_brain == null || _agent == null || !_agent.isOnNavMesh || Time.time < _nextFollow)
            {
                return;
            }

            _nextFollow = Time.time + 0.5f;
            _agent.speed = FollowSpeed;
            // 플레이어 자리까지 들어가 몸이 겹치지 않게 2.5 m 앞에서 멈춘다(테스트 모드 전용 목적지).
            Vector3 target = _player.transform.position;
            Vector3 toward = target - _agent.transform.position;
            toward.y = 0f;
            if (toward.magnitude > FollowGap)
            {
                target -= toward.normalized * FollowGap;
            }
            else
            {
                target = _agent.transform.position;
            }

            _agent.SetDestination(target);
        }

        // 자기 플레이어를 검증 지점으로 순간이동한다(고정 맵에서만 좌표가 맞음). 마지막은 가장 가까운 RepairStation 앞.
        private void TeleportToNextSpot()
        {
            if (_player == null)
            {
                return;
            }

            int count = _verifiedSpots.Length + 1;
            int index = _spotIndex % count;
            _spotIndex++;
            string name;
            Vector3 wanted;
            if (index < _verifiedSpots.Length)
            {
                if (
                    MapSeedSync.SeedOverride != VerifiedSeed
                    && SpiderCrabPlayTestLauncher.MapSeed != VerifiedSeed
                )
                {
                    Log(
                        "검증 지점 좌표는 고정 맵(시드 495089796)에서만 맞다. RepairStation으로 건너뜀."
                    );
                    index = _verifiedSpots.Length;
                    _spotIndex = 0;
                }
            }

            if (index < _verifiedSpots.Length)
            {
                name = _verifiedSpots[index].Name;
                wanted = _verifiedSpots[index].Position;
            }
            else
            {
                Transform station = NearestRepairStation();
                if (station == null)
                {
                    Log("RepairStation이 없다.");
                    return;
                }

                name = "가장 가까운 RepairStation 앞";
                wanted = station.position + station.forward * 1.5f;
            }

            // 닫힌 방 안처럼 NavMesh가 없는 바닥도 서 있을 수 있으니, NavMesh가 없으면 바로 아래 바닥을 쓴다.
            Vector3 ground;
            if (NavMesh.SamplePosition(wanted, out NavMeshHit hit, 2f, NavMesh.AllAreas))
            {
                ground = hit.position;
            }
            else if (
                Physics.Raycast(
                    wanted + Vector3.up * 1.5f,
                    Vector3.down,
                    out RaycastHit floor,
                    3f,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore
                )
            )
            {
                ground = floor.point;
            }
            else
            {
                Log($"{name} 근처에 바닥이 없다.");
                return;
            }

            var controller = _player.GetComponent<CharacterController>();
            controller.enabled = false;
            _player.transform.position = ground + Vector3.up * 0.05f;
            controller.enabled = true;
            Log($"순간이동: {name} {ground:F1}");
        }

        private Transform NearestRepairStation()
        {
            Transform best = null;
            float bestDistance = float.MaxValue;
            foreach (Transform root in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (!root.name.StartsWith("RepairStation") || root.parent != null)
                {
                    continue;
                }

                // 같은 층을 먼저 고르도록 높이 차이를 크게 친다.
                Vector3 offset = root.position - _player.transform.position;
                float distance =
                    new Vector2(offset.x, offset.z).magnitude + Mathf.Abs(offset.y) * 10f;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = root;
                }
            }

            return best;
        }

        // 거미줄 생김·사라짐, 스태미나 급감, 피격을 기록한다(호스트·클라이언트 각자 자기 화면 기준).
        private void TrackEvents()
        {
            if (_webs != null)
            {
                var current = new HashSet<int>();
                for (int i = 0; i < _webs.WebCount; i++)
                {
                    SpiderCrabWebLayer.Web web = _webs.WebAt(i);
                    current.Add(web.Id);
                    if (_knownWebs.Add(web.Id))
                    {
                        Log($"거미줄 {web.Id}번 생김 {web.Position:F1}");
                    }
                }

                _knownWebs.RemoveWhere(id =>
                {
                    if (current.Contains(id))
                    {
                        return false;
                    }

                    Log($"거미줄 {id}번 사라짐");
                    return true;
                });
            }

            if (_player != null)
            {
                float stamina = _player.CurrentStamina;
                if (_lastStamina >= 0f && _lastStamina - stamina > 15f)
                {
                    Log($"스태미나 급감 {_lastStamina:F0} -> {stamina:F0}");
                }

                _lastStamina = stamina;
            }

            if (_health != null)
            {
                if (_health.Hits != _lastHits)
                {
                    Log($"피격 횟수 {_lastHits} -> {_health.Hits}/{_health.MaxHits}");
                }

                _lastHits = _health.Hits;
            }
        }

        private void Log(string line)
        {
            _log.Add($"{Time.time:F1}s {line}");
            if (_log.Count > LogLines)
            {
                _log.RemoveAt(0);
            }

            Debug.Log($"[SpiderCrabPlayTest] {line}");
        }

        private void OnGUI()
        {
            _style ??= new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.UpperLeft,
                fontSize = 13,
                wordWrap = true,
                richText = false,
            };

            if (!_show)
            {
                GUI.Box(new Rect(10f, 10f, 240f, 26f), "SpiderCrab 테스트: F1 펼치기", _style);
                return;
            }

            _text.Clear();
            bool server = _network != null && _network.IsServer;
            _text.AppendLine($"[SpiderCrab 582 테스트] {(server ? "Host" : "Client")}  F1 접기");
            AppendMonster(server);
            AppendPlayer();
            _text.AppendLine();
            _text.AppendLine("F2 내 앞 8 m 소환/교체   F3 20 m 떨어진 곳 소환/교체");
            _text.AppendLine(
                $"F4 플레이어 숨기기 [{(_playersHidden ? "켬" : "끔")}]   F5 벽 오르기 강제 [{(_climbForced ? "켬" : "끔")}]"
            );
            _text.AppendLine("F6 내 앞 거미줄 넣기   F7 자연 설치 지금   F8 거미줄 전부 지우기");
            _text.AppendLine(
                $"F9 검증 지점 순간이동   F10 내 위치로 걸어오기 [{(_following ? "켬" : "끔")}]"
            );
            _text.AppendLine(server ? "" : "(클라이언트는 F1·F9만 동작)");
            foreach (string line in _log)
            {
                _text.AppendLine(line);
            }

            var content = new GUIContent(_text.ToString());
            GUI.Box(
                new Rect(10f, 10f, 560f, _style.CalcHeight(content, 560f) + 8f),
                content,
                _style
            );
        }

        private void AppendMonster(bool server)
        {
            if (_crawl == null)
            {
                _text.AppendLine("SpiderCrab 없음 (호스트에서 F2로 소환)");
                return;
            }

            float distance =
                _player != null
                    ? Vector3.Distance(_player.transform.position, _crawl.transform.position)
                    : 0f;
            _text.AppendLine(
                $"괴물 위치 {_crawl.transform.position:F1}  거리 {distance:F1} m  표면 {_crawl.CurrentMode}"
            );
            if (server)
            {
                _text.AppendLine(
                    $"상태 {_brain.State}  속도 {(_agent != null ? _agent.velocity.magnitude : 0f):F1} m/s  오르기 확률 {typeof(SpiderCrabSurfaceCrawl).GetField("_climbChancePerCheck", Private).GetValue(_crawl)}"
                );
                _text.AppendLine(
                    $"몸통 보정 회전 {_crawl.BodyGuardTurnFrames} 밀기 {_crawl.BodyGuardPushFrames} 못밀음 {_crawl.BodyGuardStuckFrames} 최장 {_crawl.MaxBodyGuardStreak}프레임  우회 {_crawl.DetourFrames}"
                );
            }

            if (_webs == null)
            {
                return;
            }

            float nearest = float.MaxValue;
            bool onWeb = false;
            float radius = (float)
                typeof(SpiderCrabWebLayer).GetField("_triggerRadius", Private).GetValue(_webs);
            float height = (float)
                typeof(SpiderCrabWebLayer).GetField("_triggerHeight", Private).GetValue(_webs);
            for (int i = 0; i < _webs.WebCount && _player != null; i++)
            {
                Vector3 offset = _player.transform.position - _webs.WebAt(i).Position;
                bool level = Mathf.Abs(offset.y) <= height;
                offset.y = 0f;
                nearest = Mathf.Min(nearest, offset.magnitude);
                onWeb |= level && offset.magnitude <= radius;
            }

            _text.AppendLine(
                $"거미줄 {_webs.WebCount}개  가장 가까움 {(nearest < float.MaxValue ? nearest.ToString("F2") + " m" : "-")}  접촉 {(onWeb ? "예" : "아니오")} (반경 {radius} m, 높이 {height} m)"
            );
            if (server)
            {
                _text.AppendLine(
                    $"설치 {_webs.PlacedCount}  밟힘 {_webs.TriggeredCount}  자동 소멸 {_webs.ExpiredCount}  꽉참 {_webs.SkippedFullCount}  자리없음 {_webs.SkippedNoSpotCount}"
                );
            }
        }

        private void AppendPlayer()
        {
            if (_player == null)
            {
                _text.AppendLine("내 플레이어 없음");
                return;
            }

            bool exhausted = (bool)
                typeof(FirstPersonPlayerController)
                    .GetField("_sprintExhausted", Private)
                    .GetValue(_player);
            _text.AppendLine(
                $"스태미나 {_player.CurrentStamina:F1} / {_player.MaximumStamina:F1}  달리기 {(_player.IsSprinting ? "예" : "아니오")}  탈진 {(exhausted ? "예" : "아니오")}"
            );
            if (_health != null)
            {
                _text.AppendLine(
                    $"피격 {_health.Hits}/{_health.MaxHits}  사망 {(_health.IsDead ? "예" : "아니오")}"
                );
            }
        }
    }
}
#endif
