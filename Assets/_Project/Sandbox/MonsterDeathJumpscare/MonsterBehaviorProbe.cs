using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using FactoryEscape.Monster;
using FactoryEscape.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace FactoryEscape.Testing
{
    // 7종 괴물 Gameplay 행동 검증 전용(서버에서 실행). 실제 Gameplay 씬에 고른 괴물을 강제로 스폰해
    // 순찰 → 플레이어 감지 → 추격(일반·특수) → 공격·데미지 → 공격 후 복귀를 실제 AI로 돌리고 기록·캡처한다.
    // 모션 강제는 이 인스턴스의 선택 확률만 바꾼다(에셋·AI·판정·데미지·속도 코드는 그대로).
    public sealed class MonsterBehaviorProbe : MonoBehaviour
    {
        private const int ThumbWidth = 480;
        private const int ThumbHeight = 270;
        private const float PatrolSeconds = 6f;
        private const float DetectTimeout = 8f;
        private const float AttackTimeout = 20f;

        private static readonly string[] _stateNames =
        {
            "Locomotion",
            "SpecialChase",
            "Attack",
            "SpecialAttack",
            "OpenDoor",
            "Creepy",
            "Snap",
            "Empty",
        };

        public static string Status = "idle";

        private readonly List<(string Label, Texture2D Image)> _shots = new();
        private readonly StringBuilder _log = new();
        private readonly List<string> _errors = new();

        // chase: Worker는 ChaseMotion 번호(0 Run, 1 Creepy, 2 FastCreepy, 3 HandCrawl), 신규 6종은 0 일반·1 특수. -1이면 원래 확률.
        // attack: 신규 6종 0 일반·1 특수, -1이면 원래 확률. Worker는 일반 공격뿐이다.
        public static void Run(
            string monsterName,
            int stage,
            int chase,
            int attack,
            string label,
            string folder
        )
        {
            var probe = new GameObject("MonsterBehaviorProbe").AddComponent<MonsterBehaviorProbe>();
            DontDestroyOnLoad(probe.gameObject);
            Status = $"{label}: running";
            probe.StartCoroutine(probe.Execute(monsterName, stage, chase, attack, label, folder));
        }

        // 이 피어에서 보이는 괴물 상태 한 줄(Host·Client 동기화 비교용). 양쪽에서 같은 형식으로 부른다.
        public static string Snapshot()
        {
            var line = new StringBuilder($"t={Time.time:F2}");
            foreach (var brain in FindObjectsByType<MonsterBrain>(FindObjectsSortMode.None))
            {
                var animator = brain.GetComponent<Animator>();
                var network = brain.GetComponent<NetworkObject>();
                string chaseKind = HasParameter(animator, "ChaseKind")
                    ? animator.GetInteger("ChaseKind").ToString()
                    : "-";
                string attackKind = HasParameter(animator, "AttackKind")
                    ? animator.GetInteger("AttackKind").ToString()
                    : "-";
                bool visible = false;
                foreach (var renderer in brain.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    visible |= renderer.enabled && !renderer.forceRenderingOff;
                }

                line.Append(
                    $" | {brain.name} id {network.NetworkObjectId} pos {brain.transform.position:F2} yaw {brain.transform.eulerAngles.y:F0} anim {StateName(animator)}/{Clip(animator)} chase {chaseKind} attack {attackKind} visible {visible}"
                );
            }

            var presenter = FindFirstObjectByType<DeathJumpscarePresenter>();
            line.Append(
                $" | jumpscare {(presenter != null && presenter.IsPlaying ? "PLAYING" : "none")}"
            );
            return line.ToString();
        }

        private void OnEnable()
        {
            Application.logMessageReceived += OnLog;
        }

        private void OnDisable()
        {
            Application.logMessageReceived -= OnLog;
        }

        private void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                _errors.Add($"{type}: {message.Split('\n')[0]} @ {stack.Split('\n')[0]}");
            }
        }

        private IEnumerator Execute(
            string monsterName,
            int stage,
            int chase,
            int attack,
            string label,
            string folder
        )
        {
            Directory.CreateDirectory(folder);
            var network = NetworkManager.Singleton;
            var player = network.ConnectedClients[0].PlayerObject;
            var health = player.GetComponent<PlayerHealth>();
            var target = player.GetComponent<MonsterTarget>();
            if (health.IsDead)
            {
                JumpscareGameplayProbe.ReviveForTest(0);
                yield return new WaitForSeconds(3f);
            }

            SetHits(health, 0);
            JumpscareGameplayProbe.ReviveForTest(0);
            SetHits(health, 0);
            var prefab = FindPrefab(monsterName);
            // 감지는 괴물이 플레이어를 실제로 볼 수 있어야 의미가 있다. 지금 자리에서 시야가 트인 지점을 못 찾으면
            // 플레이어를 열린 곳으로 옮긴다(테스트 배치만 바꾸고 AI·시야 판정은 그대로다).
            if (!TryViewSpot(player.transform.position, out var viewSpot))
            {
                if (TryOpenArena(player.transform.position, out var arena, out viewSpot))
                {
                    MovePlayer(player.transform, arena);
                    yield return new WaitForSeconds(0.5f);
                }
                else
                {
                    _log.AppendLine("view spot: none found (test setup limitation)");
                }
            }

            _log.AppendLine(
                $"view spot {viewSpot:F1} distance {Vector3.Distance(viewSpot, player.transform.position):F1} m (line of sight clear, reachable)"
            );
            var spawn = FarPoint(player.transform.position);
            foreach (var old in FindObjectsByType<MonsterBrain>(FindObjectsSortMode.None))
            {
                if (old.TryGetComponent(out NetworkObject existing) && existing.IsSpawned)
                {
                    existing.Despawn(true);
                }
            }

            HoldRound(true);
            var monster = Instantiate(
                prefab,
                spawn,
                Quaternion.LookRotation(Flat(spawn - player.transform.position))
            );
            Force(monster.gameObject, chase, attack);
            monster.Spawn(destroyWithScene: true);
            var brain = monster.GetComponent<MonsterBrain>();
            var agent = monster.GetComponent<NavMeshAgent>();
            var animator = monster.GetComponent<Animator>();
            brain.SetStage(stage);
            _log.AppendLine($"monster {monster.name} stage {stage} chase {chase} attack {attack}");
            _log.AppendLine(
                $"spawn {spawn:F1} player {player.transform.position:F1} distance {Vector3.Distance(spawn, player.transform.position):F1}"
            );
            DescribeVisual(monster.gameObject);
            yield return null;

            // 1) 순찰: 플레이어와 떨어진 자리에서 스스로 움직이는지.
            var start = monster.transform.position;
            float moved = 0f;
            var last = start;
            var seen = new SortedSet<string>();
            float startedAt = Time.time;
            bool patrolShot = false;
            while (Time.time - startedAt < PatrolSeconds && brain.State != MonsterState.Chase)
            {
                moved += Vector3.Distance(monster.transform.position, last);
                last = monster.transform.position;
                seen.Add($"{brain.State}/{StateName(animator)}/{Clip(animator)}");
                if (!patrolShot && Time.time - startedAt > 3f)
                {
                    patrolShot = true;
                    yield return new WaitForEndOfFrame();
                    _shots.Add(("순찰", ThirdPerson(monster.transform)));
                    continue;
                }

                yield return new WaitForSeconds(0.2f);
            }

            _log.AppendLine(
                $"patrol: moved {moved:F2} m in {Time.time - startedAt:F1}s, agent speed {agent.speed:F2}, states {string.Join(" | ", seen)}"
            );

            // 2) 감지: 시야가 트이고 걸어서 닿는 6~8m 지점에서 플레이어를 보게 두고 시야로 알아채는지 본다(강제 추격 없이).
            var front = viewSpot;
            agent.Warp(front);
            monster.transform.rotation = Quaternion.LookRotation(
                Flat(player.transform.position - front)
            );
            float detectStart = Time.time;
            while (brain.State != MonsterState.Chase && Time.time - detectStart < DetectTimeout)
            {
                yield return null;
            }

            bool detected = brain.State == MonsterState.Chase;
            _log.AppendLine(
                $"detect: {(detected ? $"chase after {Time.time - detectStart:F2}s by vision" : "NOT detected by vision, forced ReportTargetVisible")}"
            );
            if (!detected)
            {
                brain.ReportTargetVisible(target);
            }

            // 3) 추격·공격·데미지.
            int attacks = 0;
            float attackAt = -1f;
            float hitAt = -1f;
            float attackDistance = -1f;
            brain.AttackStarted += () =>
            {
                attacks++;
                if (attackAt < 0f)
                {
                    attackAt = Time.time;
                    attackDistance = Vector3.Distance(
                        monster.transform.position,
                        player.transform.position
                    );
                }
            };
            brain.TargetHit += () =>
            {
                if (hitAt < 0f)
                {
                    hitAt = Time.time;
                }
            };
            int hitsBefore = health.Hits;
            float chaseStart = Time.time;
            float maxSpeed = 0f;
            seen.Clear();
            bool chaseShot = false;
            bool attackShot = false;
            int chaseKind = -1;
            while (hitAt < 0f && Time.time - chaseStart < AttackTimeout)
            {
                maxSpeed = Mathf.Max(maxSpeed, agent.velocity.magnitude);
                seen.Add($"{brain.State}/{StateName(animator)}/{Clip(animator)}");
                if (chaseKind < 0 && HasParameter(animator, "ChaseKind"))
                {
                    chaseKind = animator.GetInteger("ChaseKind");
                }

                if (!chaseShot && Time.time - chaseStart > 0.7f && attackAt < 0f)
                {
                    chaseShot = true;
                    yield return new WaitForEndOfFrame();
                    _shots.Add(("추격", ThirdPerson(monster.transform)));
                    continue;
                }

                if (!attackShot && attackAt > 0f && Time.time - attackAt > 0.12f)
                {
                    attackShot = true;
                    yield return new WaitForEndOfFrame();
                    _shots.Add(("공격", ThirdPerson(monster.transform)));
                    continue;
                }

                yield return null;
            }

            string picker = monster.TryGetComponent(out MonsterChasePicker chasePicker)
                ? chasePicker.LastChoice.ToString()
                : "-";
            string attackKind = HasParameter(animator, "AttackKind")
                ? animator.GetInteger("AttackKind").ToString()
                : "-";
            _log.AppendLine(
                $"chase: max speed {maxSpeed:F2} m/s (settings chase {brain.Settings.ChaseSpeedAt(stage):F2}), ChaseKind {chaseKind}, Worker motion {picker}"
            );
            _log.AppendLine($"chase states: {string.Join(" | ", seen)}");
            _log.AppendLine(
                $"attack: started {attacks} at distance {attackDistance:F2} (range {brain.Settings.AttackRange}), hit after {(hitAt > 0f && attackAt > 0f ? hitAt - attackAt : -1f):F2}s (windup {brain.Settings.AttackWindup}), AttackKind now {attackKind}"
            );
            _log.AppendLine(
                $"damage: hits {hitsBefore} -> {health.Hits} (max {health.MaxHits}), dead {health.IsDead}"
            );

            // 4) 공격 후 멈춤(AttackRecovery) 뒤 다시 움직이는지.
            float recoverStart = Time.time;
            float resumedAt = -1f;
            var stopPos = monster.transform.position;
            seen.Clear();
            while (Time.time - recoverStart < 4f)
            {
                seen.Add($"{brain.State}/{StateName(animator)}/{Clip(animator)}");
                if (resumedAt < 0f && Vector3.Distance(monster.transform.position, stopPos) > 0.3f)
                {
                    resumedAt = Time.time - recoverStart;
                }

                yield return null;
            }

            _log.AppendLine(
                $"after attack: resumed moving after {resumedAt:F2}s (recovery {brain.Settings.AttackRecovery}), states {string.Join(" | ", seen)}"
            );
            _log.AppendLine($"console errors during run: {_errors.Count}");
            foreach (var error in _errors)
            {
                _log.AppendLine("  " + error);
            }

            monster.Despawn(true);
            SetHits(health, 0);
            SaveSheet(folder, label);
            File.WriteAllText(Path.Combine(folder, $"{label}.txt"), _log.ToString());
            Status = $"{label}: done";
            Destroy(gameObject);
        }

        private void DescribeVisual(GameObject monster)
        {
            var animator = monster.GetComponent<Animator>();
            _log.AppendLine(
                $"animator {animator.runtimeAnimatorController?.name} avatar {animator.avatar?.name} human {animator.isHuman} valid {animator.avatar != null && animator.avatar.isValid}"
            );
            foreach (var renderer in monster.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is not SkinnedMeshRenderer && renderer is not MeshRenderer)
                {
                    continue;
                }

                var material = renderer.sharedMaterial;
                var texture =
                    material != null && material.HasProperty("_BaseMap")
                        ? material.GetTexture("_BaseMap")
                        : null;
                _log.AppendLine(
                    $"renderer {renderer.name} enabled {renderer.enabled} material {material?.name} shader {material?.shader.name} texture {texture?.name}"
                );
            }
        }

        // 선택 확률만 이 인스턴스에서 바꿔 원하는 모션이 나오게 한다. Spawn 전(Start 전)에 부른다.
        private static void Force(GameObject monster, int chase, int attack)
        {
            const BindingFlags Flags = BindingFlags.NonPublic | BindingFlags.Instance;
            if (monster.TryGetComponent(out MonsterChasePicker picker) && chase >= 0)
            {
                string[] weights =
                {
                    "_runWeight",
                    "_creepyCrawlWeight",
                    "_fastCreepyCrawlWeight",
                    "_handCrawlWeight",
                };
                for (int i = 0; i < weights.Length; i++)
                {
                    typeof(MonsterChasePicker)
                        .GetField(weights[i], Flags)
                        .SetValue(picker, i == chase ? 1f : 0f);
                }
            }

            if (monster.TryGetComponent(out MonsterVariantMotion motion))
            {
                if (chase >= 0)
                {
                    typeof(MonsterVariantMotion)
                        .GetField("_specialChaseChance", Flags)
                        .SetValue(motion, chase > 0 ? 1f : 0f);
                }

                if (attack >= 0)
                {
                    typeof(MonsterVariantMotion)
                        .GetField("_specialAttackChance", Flags)
                        .SetValue(motion, attack > 0 ? 1f : 0f);
                }
            }
        }

        // origin에서 6~8m, 같은 층, 눈높이 시야를 가리는 것이 없고 NavMesh로 직선 거리의 1.4배 안에 닿는 지점.
        private static bool TryViewSpot(Vector3 origin, out Vector3 spot)
        {
            var path = new NavMeshPath();
            var eye = origin + (Vector3.up * 1.5f);
            foreach (float distance in new[] { 7f, 6f, 8f })
            {
                for (int i = 0; i < 24; i++)
                {
                    var direction = Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward;
                    if (
                        !NavMesh.SamplePosition(
                            origin + (direction * distance),
                            out var hit,
                            1f,
                            NavMesh.AllAreas
                        )
                        || Mathf.Abs(hit.position.y - origin.y) > 0.5f
                        || !NavMesh.CalculatePath(hit.position, origin, NavMesh.AllAreas, path)
                        || path.status != NavMeshPathStatus.PathComplete
                        || PathLength(path) > distance * 1.4f
                        || Blocked(eye, hit.position + (Vector3.up * 1.5f))
                    )
                    {
                        continue;
                    }

                    spot = hit.position;
                    return true;
                }
            }

            spot = origin;
            return false;
        }

        // 근처 NavMesh에서 시야가 트인 지점이 있는 자리를 찾는다.
        private static bool TryOpenArena(Vector3 origin, out Vector3 arena, out Vector3 spot)
        {
            for (int i = 0; i < 80; i++)
            {
                var candidate =
                    origin
                    + (Quaternion.Euler(0f, i * 47f, 0f) * Vector3.forward * (4f + (i % 8) * 4f));
                if (
                    NavMesh.SamplePosition(candidate, out var hit, 2f, NavMesh.AllAreas)
                    && Mathf.Abs(hit.position.y - origin.y) < 0.5f
                    && TryViewSpot(hit.position, out spot)
                )
                {
                    arena = hit.position;
                    return true;
                }
            }

            arena = origin;
            spot = origin;
            return false;
        }

        private static float PathLength(NavMeshPath path)
        {
            float length = 0f;
            for (int i = 1; i < path.corners.Length; i++)
            {
                length += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            }

            return length;
        }

        // 트리거·플레이어·괴물을 빼고 벽·문 같은 막힘만 본다.
        private static bool Blocked(Vector3 from, Vector3 to)
        {
            foreach (
                var hit in Physics.RaycastAll(
                    from,
                    to - from,
                    Vector3.Distance(from, to),
                    ~0,
                    QueryTriggerInteraction.Ignore
                )
            )
            {
                if (
                    hit.collider.GetComponentInParent<MonsterTarget>() == null
                    && hit.collider.GetComponentInParent<MonsterBrain>() == null
                )
                {
                    return true;
                }
            }

            return false;
        }

        // 호스트 플레이어(이 피어 소유)를 옮긴다. CharacterController가 위치를 되돌리지 않게 잠깐 끈다.
        private static void MovePlayer(Transform player, Vector3 position)
        {
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.position = position;
            controller.enabled = true;
        }

        private static Vector3 FarPoint(Vector3 origin)
        {
            var path = new NavMeshPath();
            for (int i = 0; i < 40; i++)
            {
                var direction = Quaternion.Euler(0f, i * 37f, 0f) * Vector3.forward;
                if (
                    NavMesh.SamplePosition(
                        origin + (direction * 13f),
                        out var hit,
                        3f,
                        NavMesh.AllAreas
                    )
                    && Mathf.Abs(hit.position.y - origin.y) < 1f
                    && NavMesh.CalculatePath(origin, hit.position, NavMesh.AllAreas, path)
                    && path.status == NavMeshPathStatus.PathComplete
                )
                {
                    return hit.position;
                }
            }

            return origin + (Vector3.forward * 5f);
        }

        private static string StateName(Animator animator)
        {
            var info = animator.GetCurrentAnimatorStateInfo(0);
            foreach (var name in _stateNames)
            {
                if (info.IsName(name))
                {
                    return name;
                }
            }

            return info.shortNameHash.ToString();
        }

        private static string Clip(Animator animator)
        {
            var clips = animator.GetCurrentAnimatorClipInfo(0);
            return clips.Length > 0 ? clips[0].clip.name : "-";
        }

        private static bool HasParameter(Animator animator, string name)
        {
            foreach (var parameter in animator.parameters)
            {
                if (parameter.name == name)
                {
                    return true;
                }
            }

            return false;
        }

        private static void SetHits(PlayerHealth health, int hits)
        {
            var field =
                (NetworkVariable<int>)
                    typeof(PlayerHealth)
                        .GetField("_hits", BindingFlags.NonPublic | BindingFlags.Instance)
                        .GetValue(health);
            field.Value = hits;
        }

        private static void HoldRound(bool hold)
        {
            var elevator = FindFirstObjectByType<Networking.ElevatorSync>();
            if (elevator != null)
            {
                typeof(Networking.ElevatorSync)
                    .GetField("_nextAllDeadCheck", BindingFlags.NonPublic | BindingFlags.Instance)
                    .SetValue(elevator, hold ? float.MaxValue : 0f);
            }
        }

        private static NetworkObject FindPrefab(string monsterName)
        {
            var roster = MonsterRoster.Load();
            for (int i = 0; i < roster.Count; i++)
            {
                var prefab = roster[i].Prefab;
                bool worker = monsterName == "Worker" && prefab.name == "Monster";
                if (worker || prefab.name.EndsWith("_" + monsterName))
                {
                    return prefab;
                }
            }

            return null;
        }

        private static Vector3 Flat(Vector3 vector)
        {
            vector.y = 0f;
            return vector.sqrMagnitude > 1e-6f ? vector.normalized : Vector3.forward;
        }

        // 괴물을 옆 3m에서 본 3인칭 화면. 모델·텍스처·자세 확인용.
        private static Texture2D ThirdPerson(Transform monster)
        {
            var center = monster.position + (Vector3.up * 1f);
            var direction = monster.right;
            float best = -1f;
            foreach (
                var candidate in new[]
                {
                    monster.right,
                    -monster.right,
                    monster.forward,
                    -monster.forward,
                }
            )
            {
                float clear = Physics.Raycast(center, candidate, out var hit, 3.5f)
                    ? hit.distance
                    : 3.5f;
                if (clear > best)
                {
                    best = clear;
                    direction = candidate;
                }
            }

            var cameraObject = new GameObject("ProbeThirdPerson");
            var camera = cameraObject.AddComponent<Camera>();
            camera.transform.position =
                center + (direction * Mathf.Clamp(best - 0.2f, 1.2f, 3.2f)) + (Vector3.up * 0.3f);
            camera.transform.LookAt(center);
            camera.fieldOfView = 60f;
            camera.nearClipPlane = 0.05f;
            var target = RenderTexture.GetTemporary(ThumbWidth, ThumbHeight, 24);
            camera.targetTexture = target;
            camera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var image = new Texture2D(ThumbWidth, ThumbHeight, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, ThumbWidth, ThumbHeight), 0, 0);
            image.Apply();
            RenderTexture.active = previous;
            camera.targetTexture = null;
            RenderTexture.ReleaseTemporary(target);
            Destroy(cameraObject);
            return image;
        }

        private void SaveSheet(string folder, string label)
        {
            var sheet = new Texture2D(ThumbWidth * 3, ThumbHeight, TextureFormat.RGB24, false);
            sheet.SetPixels32(new Color32[sheet.width * sheet.height]);
            var labels = new StringBuilder();
            for (int i = 0; i < _shots.Count && i < 3; i++)
            {
                sheet.SetPixels(
                    i * ThumbWidth,
                    0,
                    ThumbWidth,
                    ThumbHeight,
                    _shots[i].Image.GetPixels()
                );
                labels.AppendLine($"[{i + 1}] {_shots[i].Label}");
            }

            _log.Insert(0, labels.ToString());

            sheet.Apply();
            File.WriteAllBytes(Path.Combine(folder, $"{label}.png"), sheet.EncodeToPNG());
            Destroy(sheet);
            foreach (var shot in _shots)
            {
                Destroy(shot.Image);
            }
        }
    }
}
