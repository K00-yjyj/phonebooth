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
    // 사망 점프스케어 Gameplay 검증 전용. 실제 Gameplay 씬에서 고른 괴물이 고른 방향(정면·측면·후면)에서
    // 실제 AI 추격·공격으로 플레이어를 죽이게 하고, 사망자 화면을 연속 캡처하며 첫 프레임 일치를 수치로 잰다.
    // 에디터에서 eval로 부른다. 괴물 AI·판정·데미지 코드는 바꾸지 않고 배치·체력만 테스트용으로 정한다.
    public sealed class JumpscareGameplayProbe : MonoBehaviour
    {
        private const float SpawnDistance = 3.2f;
        private const int SheetColumns = 4;
        private const int ThumbWidth = 480;
        private const int ThumbHeight = 270;
        private const float WatchTimeoutSeconds = 25f;

        // 연출 시작 뒤 캡처할 시각(초).
        private static readonly float[] _shotTimes =
        {
            0.06f,
            0.12f,
            0.18f,
            0.24f,
            0.3f,
            0.38f,
            0.48f,
            0.65f,
            0.9f,
            1.3f,
            1.7f,
        };

        // 측면 관찰 카메라로 찍을 시각(초). 사망자 화면에서는 보이지 않는 몸·목 위치를 옆에서 본다.
        private static readonly float[] _sideTimes = { 0f, 0.6f, 1f, 1.5f };

        public static string Status = "idle";

        private readonly List<(string Label, Texture2D Image)> _shots = new();
        private readonly List<(string Label, Texture2D Image)> _sideShots = new();
        private readonly StringBuilder _log = new();
        private string _folder;
        private string _label;

        // 서버: 이 플레이어(clientId)가 바라보는 방향 기준으로 괴물이 relative 쪽에서 오도록 둔다.
        // relative는 front·right·left·back. 플레이어 회전은 소유 피어에서 FaceForTest로 먼저 맞춘다.
        public static string ArrangeAttack(string monsterName, ulong clientId, string relative)
        {
            var network = NetworkManager.Singleton;
            if (network == null || !network.IsServer)
            {
                return "서버가 아님";
            }

            if (!network.ConnectedClients.TryGetValue(clientId, out var client))
            {
                return $"클라이언트 {clientId} 없음";
            }

            var player = client.PlayerObject;
            var prefab = FindPrefab(monsterName);
            if (prefab == null)
            {
                return $"괴물 프리팹 {monsterName} 없음";
            }

            DespawnMonsters();
            var forward = Flat(player.transform.forward);
            var right = Vector3.Cross(Vector3.up, forward);
            var direction = relative switch
            {
                "right" => right,
                "left" => -right,
                "back" => -forward,
                _ => forward,
            };
            var origin = player.transform.position;
            var spot = origin + (direction * SpawnDistance);
            if (NavMesh.SamplePosition(spot, out var hit, 1.5f, NavMesh.AllAreas))
            {
                spot = hit.position;
            }

            var rotation = Quaternion.LookRotation(Flat(origin - spot), Vector3.up);
            var monster = Instantiate(prefab, spot, rotation);
            monster.Spawn(destroyWithScene: true);

            var health = player.GetComponent<PlayerHealth>();
            var hits =
                (NetworkVariable<int>)
                    typeof(PlayerHealth)
                        .GetField("_hits", BindingFlags.NonPublic | BindingFlags.Instance)
                        .GetValue(health);
            hits.Value = health.MaxHits - 1;

            // 혼자 테스트하면 사망 3초 뒤 판이 끝나 다음 방향을 이어 볼 수 없다. 부활할 때까지 전원 사망 판정만 멈춘다.
            HoldRound(true);
            // 스폰한 프레임에 추격을 걸면 다음 프레임 MonsterBrain.Start가 초기 상태로 되돌린다.
            // 초기화가 끝난 뒤 추격이 시작될 때까지 대상을 알려 준다(공격 위치·판정은 AI 그대로).
            var helper = new GameObject(
                "JumpscareArrangeHelper"
            ).AddComponent<JumpscareGameplayProbe>();
            helper.StartCoroutine(
                helper.ReportUntilChasing(
                    monster.GetComponent<MonsterBrain>(),
                    player.GetComponent<MonsterTarget>()
                )
            );
            return $"{prefab.name} {relative} {Vector3.Distance(origin, spot):F2}m";
        }

        private IEnumerator ReportUntilChasing(MonsterBrain brain, MonsterTarget target)
        {
            yield return null;
            yield return null;
            float until = Time.time + 2f;
            while (brain != null && brain.State != MonsterState.Chase && Time.time < until)
            {
                brain.ReportTargetVisible(target);
                yield return null;
            }

            Destroy(gameObject);
        }

        // 서버: 실제 부활 경로(PlayerHealth.Revive)로 되살린다. 다음 방향 테스트와 부활 확인에 쓴다.
        public static string ReviveForTest(ulong clientId)
        {
            var player = NetworkManager.Singleton.ConnectedClients[clientId].PlayerObject;
            var health = player.GetComponent<PlayerHealth>();
            // 옆에 남은 괴물이 부활하자마자 다시 죽이지 않게 먼저 치운다. 다음 테스트가 새 괴물을 둔다.
            DespawnMonsters();
            typeof(PlayerHealth)
                .GetMethod("Revive", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(health, null);
            HoldRound(false);
            return $"dead {health.IsDead} hits {health.Hits}";
        }

        private static void DespawnMonsters()
        {
            foreach (var brain in FindObjectsByType<MonsterBrain>(FindObjectsSortMode.None))
            {
                if (brain.TryGetComponent(out NetworkObject existing) && existing.IsSpawned)
                {
                    existing.Despawn(true);
                }
            }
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

        // 소유 피어: 자기 플레이어가 열린 쪽(NavMesh로 3.2m 이상 막힘 없는 방향)을 기준으로 relative 쪽에 괴물 자리가 오게 돌린다.
        public static string FaceForTest(string relative)
        {
            var player = NetworkManager.Singleton.LocalClient.PlayerObject;
            var origin = player.transform.position;
            float bestYaw = 0f;
            float bestClear = -1f;
            for (int i = 0; i < 16; i++)
            {
                float yaw = i * 22.5f;
                var direction = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                float clear = SpawnDistance + 1f;
                if (
                    NavMesh.Raycast(
                        origin,
                        origin + (direction * clear),
                        out var hit,
                        NavMesh.AllAreas
                    )
                )
                {
                    clear = hit.distance;
                }

                if (clear > bestClear)
                {
                    bestClear = clear;
                    bestYaw = yaw;
                }
            }

            float offset = relative switch
            {
                "right" => -90f,
                "left" => 90f,
                "back" => 180f,
                _ => 0f,
            };
            player.transform.rotation = Quaternion.Euler(0f, bestYaw + offset, 0f);
            return $"yaw {bestYaw + offset:F0} clear {bestClear:F1}m";
        }

        // 사망자 피어: 이 피어의 점프스케어를 기다렸다가 연속 캡처·측정해 folder에 남긴다.
        public static void Watch(string label, string folder)
        {
            var probe = new GameObject(
                "JumpscareGameplayProbe"
            ).AddComponent<JumpscareGameplayProbe>();
            DontDestroyOnLoad(probe.gameObject);
            probe._label = label;
            probe._folder = folder;
            Status = $"{label}: waiting";
            probe.StartCoroutine(probe.Run());
        }

        private static NetworkObject FindPrefab(string monsterName)
        {
            var roster = MonsterRoster.Load();
            for (int i = 0; roster != null && i < roster.Count; i++)
            {
                var prefab = roster[i].Prefab;
                bool worker = monsterName == "Worker" && prefab != null && prefab.name == "Monster";
                if (prefab != null && (worker || prefab.name.EndsWith("_" + monsterName)))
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

        // 미리보기 씬: index번 프로필을 재생하고 같은 방식으로 캡처한다. 실제 게임과 비교하는 기준 화면이다.
        public static void WatchPreview(int index, string label, string folder)
        {
            var preview = FindFirstObjectByType<MonsterDeathJumpscarePreview>();
            Watch(label, folder);
            preview.PlayForValidation(index);
        }

        private IEnumerator Run()
        {
            Directory.CreateDirectory(_folder);
            var network = NetworkManager.Singleton;
            var player =
                network != null && network.IsListening ? network.LocalClient.PlayerObject : null;
            var jumpscare = player != null ? player.GetComponent<PlayerDeathJumpscare>() : null;
            float startedAt = Time.unscaledTime;
            Texture2D previous = null;
            bool savedApproach = false;
            while (
                jumpscare != null
                    ? !jumpscare.IsPlaying
                    : FindFirstObjectByType<DeathJumpscarePresenter>() == null
            )
            {
                yield return new WaitForEndOfFrame();
                if (Time.unscaledTime - startedAt > WatchTimeoutSeconds)
                {
                    Status = $"{_label}: timeout";
                    yield break;
                }

                var monster = FindFirstObjectByType<MonsterBrain>();
                if (
                    !savedApproach
                    && monster != null
                    && player != null
                    && Vector3.Distance(monster.transform.position, player.transform.position)
                        < 2.2f
                )
                {
                    savedApproach = true;
                    _shots.Add(("공격 직전", Grab()));
                }

                if (previous != null)
                {
                    Destroy(previous);
                }

                previous = Grab();
            }

            // IsPlaying이 켜진 프레임의 화면은 이미 점프스케어 첫 프레임이다. 바로 전 프레임이 공격 순간의 마지막 게임 화면이다.
            var presenter = FindFirstObjectByType<DeathJumpscarePresenter>();
            _shots.Add(("공격 순간(마지막 게임 화면)", previous));
            var killer = Field<Transform>(presenter, "_killer");
            MeasureFirstFrame(presenter, killer);
            yield return new WaitForEndOfFrame();
            _shots.Add(("점프스케어 첫 프레임", Grab()));
            float shownAt = Time.unscaledTime;
            int shownFrame = Time.frameCount;
            int next = 0;
            Vector3 lastHead = Vector3.zero;
            Quaternion lastLook = Quaternion.identity;
            float maxHeadStep = 0f;
            float maxLookStep = 0f;
            float maxScaleError = 0f;
            float nearest = float.MaxValue;
            bool savedFace = false;
            int sideNext = 0;
            var startModel = Field<Transform>(presenter, "_model");
            var hips =
                startModel != null
                    ? startModel.GetComponentInChildren<SkinnedMeshRenderer>(true)?.rootBone
                    : null;
            var rootStart = startModel != null ? startModel.position : Vector3.zero;
            var hipsStart = hips != null ? hips.position : Vector3.zero;
            float lastFaceAngle = -1f;
            float lastViewAngle = -1f;
            float nearFaceAngle = -1f;
            float maxRootMove = 0f;
            float maxHipsMove = 0f;
            bool diagnosed = false;
            Texture2D lastClose = null;
            string lastDiagnosis = "(측정 못 함)";
            while (presenter != null && presenter.IsPlaying)
            {
                var head = Field<Transform>(presenter, "_head");
                var model = Field<Transform>(presenter, "_model");
                var camera = Field<Camera>(presenter, "_worldCamera");
                if (model != null)
                {
                    maxRootMove = Mathf.Max(
                        maxRootMove,
                        Vector3.Distance(model.position, rootStart)
                    );
                }

                if (hips != null)
                {
                    maxHipsMove = Mathf.Max(
                        maxHipsMove,
                        Vector3.Distance(hips.position, hipsStart)
                    );
                }

                if (
                    sideNext < _sideTimes.Length
                    && Time.unscaledTime - shownAt >= _sideTimes[sideNext]
                )
                {
                    float at = _sideTimes[sideNext];
                    sideNext++;
                    yield return new WaitForEndOfFrame();
                    _sideShots.Add(($"측면 관찰 +{at:F2}s", SideShot(presenter, killer)));
                    _sideShots.Add(($"얼굴 축 관찰 +{at:F2}s", AxisShot(presenter)));
                    continue;
                }
                if (head != null && camera != null && camera.enabled)
                {
                    float step = Vector3.Distance(head.position, lastHead);
                    float turn = Quaternion.Angle(camera.transform.rotation, lastLook);
                    if (lastHead != Vector3.zero)
                    {
                        maxHeadStep = Mathf.Max(
                            maxHeadStep,
                            step / Mathf.Max(Time.unscaledDeltaTime, 1e-3f)
                        );
                        maxLookStep = Mathf.Max(
                            maxLookStep,
                            turn / Mathf.Max(Time.unscaledDeltaTime, 1e-3f)
                        );
                    }

                    lastHead = head.position;
                    lastLook = camera.transform.rotation;
                    // 얼굴 정면(프로필 얼굴 방향을 머리 뼈 기준으로 바꾼 축)과 카메라 쪽 사이 각도. 작을수록 얼굴이 정면으로 보인다.
                    var face = head.TransformDirection(
                        Field<Vector3>(presenter, "_headForwardLocal")
                    );
                    lastFaceAngle = Vector3.Angle(face, camera.transform.position - head.position);
                    lastViewAngle = Vector3.Angle(
                        camera.transform.forward,
                        head.position - camera.transform.position
                    );
                    float distance = Vector3.Distance(head.position, camera.transform.position);
                    nearest = Mathf.Min(nearest, distance);
                    if (killer != null && model != null)
                    {
                        maxScaleError = Mathf.Max(
                            maxScaleError,
                            Mathf.Abs(model.lossyScale.x - killer.lossyScale.x)
                        );
                    }

                    // 공격 자세의 머리가 처음부터 가까울 수 있어 덮치는 구간 이후만 본다.
                    if (!savedFace && distance < 0.6f && Time.unscaledTime - shownAt > 0.3f)
                    {
                        savedFace = true;
                        nearFaceAngle = lastFaceAngle;
                        yield return new WaitForEndOfFrame();
                        _shots.Add(($"얼굴 근접 {distance:F2}m", Grab()));
                        continue;
                    }
                }

                if (next < _shotTimes.Length && Time.unscaledTime - shownAt >= _shotTimes[next])
                {
                    float at = _shotTimes[next];
                    next++;
                    yield return new WaitForEndOfFrame();
                    _shots.Add(($"+{at:F2}s", Grab()));
                    continue;
                }

                // 검게 덮이기 시작하기 직전이 마지막 근접 프레임이다. 그 화면을 찍고 카메라·얼굴 메시 관계를 잰다.
                var black = Field<UnityEngine.UI.Image>(presenter, "_black");
                if (
                    !diagnosed
                    && black != null
                    && black.color.a > 0.2f
                    && camera != null
                    && camera.enabled
                )
                {
                    // 덮이기 시작한 프레임도 자세는 마지막 근접 프레임과 같다(멈춘 구간 끝). 화면은 바로 전 프레임을 쓴다.
                    diagnosed = true;
                    lastDiagnosis = Diagnose(presenter);
                    _shots.Add(("마지막 근접 프레임", lastClose));
                    continue;
                }

                if (
                    !diagnosed
                    && camera != null
                    && camera.enabled
                    && Time.unscaledTime - shownAt > 0.5f
                )
                {
                    yield return new WaitForEndOfFrame();
                    if (lastClose != null)
                    {
                        Destroy(lastClose);
                    }

                    lastClose = Grab();
                    continue;
                }

                yield return null;
            }

            float playedSeconds = Time.unscaledTime - shownAt;
            int playedFrames = Time.frameCount - shownFrame;
            yield return new WaitForEndOfFrame();
            _shots.Add(("종료 직후(관전 전환)", Grab()));
            _log.AppendLine(
                $"played {playedSeconds:F2}s in {playedFrames} frames ({playedFrames / Mathf.Max(playedSeconds, 0.01f):F0} fps)"
            );
            _shots.AddRange(_sideShots);
            _log.AppendLine("== 마지막 근접 프레임 진단 ==");
            _log.Append(lastDiagnosis);
            _log.AppendLine($"face angle at near shot deg: {nearFaceAngle:F0}");
            _log.AppendLine(
                $"final face angle deg: {lastFaceAngle:F0} (head off screen center {lastViewAngle:F0})"
            );
            _log.AppendLine($"max root move m: {maxRootMove:F3}");
            _log.AppendLine(
                $"max hips move m: {maxHipsMove:F3} ({(hips != null ? hips.name : "-")})"
            );
            _log.AppendLine($"max head speed m/s: {maxHeadStep:F2}");
            _log.AppendLine($"max camera turn deg/s: {maxLookStep:F1}");
            _log.AppendLine($"max scale error: {maxScaleError:F4}");
            _log.AppendLine($"nearest head distance: {nearest:F2}");
            SaveSheet();
            File.WriteAllText(Path.Combine(_folder, $"{_label}.txt"), _log.ToString());
            Status = $"{_label}: done";
            Destroy(gameObject);
        }

        // 첫 프레임에 복제본이 실제 괴물과 같은 자리·방향·크기·뼈 자세인지 잰다.
        private void MeasureFirstFrame(DeathJumpscarePresenter presenter, Transform killer)
        {
            var model = Field<Transform>(presenter, "_model");
            var head = Field<Transform>(presenter, "_head");
            if (killer == null || model == null)
            {
                _log.AppendLine("killer or model missing");
                return;
            }

            _log.AppendLine($"killer: {killer.name}");
            _log.AppendLine(
                $"root position error m: {Vector3.Distance(model.position, killer.position):F4}"
            );
            _log.AppendLine(
                $"root rotation error deg: {Quaternion.Angle(model.rotation, killer.rotation):F2}"
            );
            _log.AppendLine($"scale clone {model.lossyScale.x:F3} killer {killer.lossyScale.x:F3}");
            var real = new Dictionary<string, Transform>();
            foreach (var bone in killer.GetComponentsInChildren<Transform>(true))
            {
                real.TryAdd(bone.name, bone);
            }

            float worstPosition = 0f;
            string worstBone = string.Empty;
            int matched = 0;
            foreach (var bone in model.GetComponentsInChildren<Transform>(true))
            {
                if (bone == model || !real.TryGetValue(bone.name, out var source))
                {
                    continue;
                }

                matched++;
                float error = Vector3.Distance(bone.position, source.position);
                if (error > worstPosition)
                {
                    worstPosition = error;
                    worstBone = bone.name;
                }
            }

            _log.AppendLine($"matched bones: {matched}");
            _log.AppendLine($"worst bone position error m: {worstPosition:F4} ({worstBone})");
            if (head != null && real.TryGetValue(head.name, out var realHead))
            {
                _log.AppendLine(
                    $"head position error m: {Vector3.Distance(head.position, realHead.position):F4}"
                );
            }

            var eye = Field<Vector3>(presenter, "_eye");
            var startLook = Field<Quaternion>(presenter, "_startLook");
            var view = Field<Quaternion>(presenter, "_view");
            var toKiller = killer.position - eye;
            toKiller.y = 0f;
            float relative = Vector3.SignedAngle(
                Flat(startLook * Vector3.forward),
                toKiller,
                Vector3.up
            );
            _log.AppendLine($"killer angle from view deg: {relative:F0}");
            _log.AppendLine(
                $"turn deg: {Quaternion.Angle(startLook, view):F0} seconds: {Field<float>(presenter, "_turnSeconds"):F2}"
            );
        }

        private static T Field<T>(object owner, string name)
        {
            if (owner == null)
            {
                return default;
            }

            var field = owner
                .GetType()
                .GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            return field != null ? (T)field.GetValue(owner) : default;
        }

        // 사망자 카메라와 죽인 괴물 사이를 옆에서 본다. 실제 괴물은 가리고 복제본(레이어 31)과 배경만 그린다.
        private static Texture2D SideShot(DeathJumpscarePresenter presenter, Transform killer)
        {
            var eye = Field<Vector3>(presenter, "_eye");
            var model = Field<Transform>(presenter, "_model");
            var head = Field<Transform>(presenter, "_head");
            var far = eye;
            if (killer != null)
            {
                far = killer.position;
            }
            else if (model != null)
            {
                far = model.position;
            }

            var center =
                head != null
                    ? Vector3.Lerp(eye, head.position, 0.5f)
                    : (eye + far + Vector3.up) * 0.5f;
            var across = eye - far;
            across.y = 0f;
            var side = Vector3.Cross(
                Vector3.up,
                across.sqrMagnitude > 1e-4f ? across.normalized : Vector3.forward
            );
            float best = -1f;
            var direction = side;
            foreach (var candidate in new[] { side, -side })
            {
                float clear = Physics.Raycast(center, candidate, out var hit, 3f)
                    ? hit.distance
                    : 3f;
                if (clear > best)
                {
                    best = clear;
                    direction = candidate;
                }
            }

            var cameraObject = new GameObject("ProbeSideCamera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.transform.position =
                center + (direction * Mathf.Clamp(best - 0.15f, 0.6f, 1.1f)) + (Vector3.up * 0.2f);
            camera.transform.LookAt(center);
            camera.fieldOfView = 60f;
            camera.nearClipPlane = 0.05f;
            var target = RenderTexture.GetTemporary(ThumbWidth, ThumbHeight, 24);
            camera.targetTexture = target;
            var hidden =
                killer != null ? killer.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
            var wasOff = new bool[hidden.Length];
            for (int i = 0; i < hidden.Length; i++)
            {
                wasOff[i] = hidden[i].forceRenderingOff;
                hidden[i].forceRenderingOff = true;
            }

            camera.Render();
            for (int i = 0; i < hidden.Length; i++)
            {
                hidden[i].forceRenderingOff = wasOff[i];
            }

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

        // 카메라와 실제로 그려진 얼굴 메시의 관계를 잰다(에디터 전용, 메시 가중치를 읽는다).
        // 얼굴 정면은 뼈 방향이 아니라 메시로 정한다: 머리 뼈와 그 자식에 반 이상 묶인 정점(머리) 중
        // 기본 자세에서 모델 정면(+Z, JumpscareFaceAxisCheck로 확인)으로 가장 앞쪽 15%(얼굴)의 지금 위치 중심을 얼굴점,
        // 머리 정점 전체 중심을 머리 중심으로 보고 그 방향을 얼굴 정면으로 쓴다.
        private static string Diagnose(DeathJumpscarePresenter presenter)
        {
            var sb = new StringBuilder();
            var camera = Field<Camera>(presenter, "_worldCamera");
            var faceCamera = Field<Camera>(presenter, "_faceCamera");
            var head = Field<Transform>(presenter, "_head");
            var model = Field<Transform>(presenter, "_model");
            if (camera == null || head == null || model == null)
            {
                return "missing camera/head/model\n";
            }

            var eye = camera.transform.position;
            sb.AppendLine(
                $"camera pos {eye:F3} rot {camera.transform.eulerAngles:F1} fov {camera.fieldOfView:F1} near world {camera.nearClipPlane:F3} face {faceCamera.nearClipPlane:F3}"
            );
            sb.AppendLine(
                $"head bone {head.name} pos {head.position:F3} rot {head.eulerAngles:F1} dist {Vector3.Distance(eye, head.position):F3}"
            );
            var headGroup = new HashSet<Transform>(head.GetComponentsInChildren<Transform>(true));
            var colliders =
                new List<(GameObject Holder, SkinnedMeshRenderer Renderer, Mesh Baked)>();
            foreach (var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var source = renderer.sharedMesh;
                if (source == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy)
                {
                    continue;
                }

                var baked = new Mesh();
                renderer.BakeMesh(baked, true);
                var toWorld = Matrix4x4.TRS(
                    renderer.transform.position,
                    renderer.transform.rotation,
                    Vector3.one
                );
                var bones = renderer.bones;
                var perVertex = source.GetBonesPerVertex();
                var weights = source.GetAllBoneWeights();
                var bind = source.vertices;
                var now = baked.vertices;
                var meshFront =
                    Quaternion.Inverse(
                        Quaternion.Inverse(model.rotation) * renderer.transform.rotation
                    ) * Vector3.forward;
                var headIndices = new List<int>();
                int read = 0;
                for (int v = 0; v < now.Length; v++)
                {
                    float onHead = 0f;
                    for (int k = 0; k < perVertex[v]; k++, read++)
                    {
                        var bone =
                            weights[read].boneIndex < bones.Length
                                ? bones[weights[read].boneIndex]
                                : null;
                        if (bone != null && headGroup.Contains(bone))
                        {
                            onHead += weights[read].weight;
                        }
                    }

                    if (onHead >= 0.5f)
                    {
                        headIndices.Add(v);
                    }
                }

                if (headIndices.Count > 0)
                {
                    headIndices.Sort(
                        (a, b) =>
                            Vector3
                                .Dot(bind[b], meshFront)
                                .CompareTo(Vector3.Dot(bind[a], meshFront))
                    );
                    int faceCount = Mathf.Max(1, headIndices.Count * 15 / 100);
                    var headCenter = Vector3.zero;
                    var faceCenter = Vector3.zero;
                    for (int i = 0; i < headIndices.Count; i++)
                    {
                        var point = toWorld.MultiplyPoint3x4(now[headIndices[i]]);
                        headCenter += point;
                        if (i < faceCount)
                        {
                            faceCenter += point;
                        }
                    }

                    headCenter /= headIndices.Count;
                    faceCenter /= faceCount;
                    var faceNormal = (faceCenter - headCenter).normalized;
                    var viewport = camera.WorldToViewportPoint(faceCenter);
                    sb.AppendLine(
                        $"[{renderer.name}] head verts {headIndices.Count} face verts {faceCount}"
                    );
                    sb.AppendLine(
                        $"  mesh face point {faceCenter:F3} normal {faceNormal:F2} angle to camera {Vector3.Angle(faceNormal, eye - faceCenter):F0} deg"
                    );
                    sb.AppendLine(
                        $"  camera to face point {Vector3.Distance(eye, faceCenter):F3} m, on screen {viewport.x:F2},{viewport.y:F2} depth {viewport.z:F3}"
                    );
                    sb.AppendLine(
                        $"  bone face axis vs mesh face {Vector3.Angle(head.TransformDirection(Field<Vector3>(presenter, "_headForwardLocal")), faceNormal):F0} deg"
                    );
                }

                weights.Dispose();
                perVertex.Dispose();
                var holder = new GameObject("ProbeMeshCollider");
                holder.transform.SetPositionAndRotation(
                    renderer.transform.position,
                    renderer.transform.rotation
                );
                holder.AddComponent<MeshCollider>().sharedMesh = baked;
                colliders.Add((holder, renderer, baked));
            }

            Physics.SyncTransforms();
            bool backfaces = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;
            var ray = new Ray(eye, camera.transform.forward);
            RaycastHit best = default;
            (GameObject Holder, SkinnedMeshRenderer Renderer, Mesh Baked) bestTarget = default;
            float bestDistance = float.MaxValue;
            foreach (var target in colliders)
            {
                if (
                    target.Holder.GetComponent<MeshCollider>().Raycast(ray, out var hit, 10f)
                    && hit.distance < bestDistance
                )
                {
                    bestDistance = hit.distance;
                    best = hit;
                    bestTarget = target;
                }
            }

            Physics.queriesHitBackfaces = backfaces;
            if (bestTarget.Renderer != null)
            {
                var renderer = bestTarget.Renderer;
                var source = renderer.sharedMesh;
                int submesh = 0;
                int index = best.triangleIndex * 3;
                for (int s = 0; s < source.subMeshCount; s++)
                {
                    var descriptor = source.GetSubMesh(s);
                    if (
                        index >= descriptor.indexStart
                        && index < descriptor.indexStart + descriptor.indexCount
                    )
                    {
                        submesh = s;
                    }
                }

                int vertex = source.triangles[index];
                var weights = source.boneWeights;
                var dominant = renderer.bones[weights[vertex].boneIndex0];
                bool inside = Vector3.Dot(best.normal, ray.direction) > 0f;
                var materials = renderer.sharedMaterials;
                sb.AppendLine(
                    $"screen center hit: renderer {renderer.name} mesh {source.name} material {(submesh < materials.Length && materials[submesh] != null ? materials[submesh].name : "-")} bone {dominant.name} distance {best.distance:F3} m {(inside ? "BACKFACE: camera inside mesh" : "front face")}"
                );
                var local = head.InverseTransformPoint(best.point);
                sb.AppendLine($"  hit point in head-bone space {local:F3}");
            }
            else
            {
                sb.AppendLine("screen center hit: none (background visible)");
            }

            foreach (var target in colliders)
            {
                Destroy(target.Holder);
                Destroy(target.Baked);
            }

            return sb.ToString();
        }

        // 복제본의 얼굴 기준점을 얼굴 정면 방향 0.5m 앞에서 본다(복제본만). 얼굴 정면이 보여야 축이 맞다.
        private static Texture2D AxisShot(DeathJumpscarePresenter presenter)
        {
            var head = Field<Transform>(presenter, "_head");
            if (head == null)
            {
                return null;
            }

            var face = head.TransformDirection(
                Field<Vector3>(presenter, "_headForwardLocal")
            ).normalized;
            var cameraObject = new GameObject("ProbeAxisCamera");
            var camera = cameraObject.AddComponent<Camera>();
            var anchor = head.TransformPoint(Field<Vector3>(presenter, "_faceAnchorLocal"));
            camera.transform.position = anchor + (face * 0.5f);
            camera.transform.LookAt(anchor);
            camera.fieldOfView = 50f;
            camera.nearClipPlane = 0.02f;
            camera.cullingMask = 1 << DeathJumpscarePresenter.ModelLayer;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.gray;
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

        // 화면 전체(Overlay Canvas 포함)를 줄여 담는다. 끝 프레임에서만 부른다.
        private static Texture2D Grab()
        {
            var previous = RenderTexture.active;
            var full = RenderTexture.GetTemporary(Screen.width, Screen.height, 0);
            ScreenCapture.CaptureScreenshotIntoRenderTexture(full);
            var target = RenderTexture.GetTemporary(ThumbWidth, ThumbHeight, 0);
            if (SystemInfo.graphicsUVStartsAtTop)
            {
                Graphics.Blit(full, target, new Vector2(1f, -1f), new Vector2(0f, 1f));
            }
            else
            {
                Graphics.Blit(full, target);
            }

            RenderTexture.active = target;
            var thumb = new Texture2D(ThumbWidth, ThumbHeight, TextureFormat.RGB24, false);
            thumb.ReadPixels(new Rect(0, 0, ThumbWidth, ThumbHeight), 0, 0);
            thumb.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            RenderTexture.ReleaseTemporary(full);
            return thumb;
        }

        // 보고용 핵심 장면(공격 직전·공격 순간·첫 프레임·회전 중간·접근 중간·마지막 근접) 한 줄.
        private void SaveKeyStrip()
        {
            string[] keys =
            {
                "공격 직전",
                "공격 순간(마지막 게임 화면)",
                "점프스케어 첫 프레임",
                "+0.30s",
                "+0.65s",
                "마지막 근접 프레임",
            };
            var strip = new Texture2D(
                ThumbWidth * keys.Length,
                ThumbHeight,
                TextureFormat.RGB24,
                false
            );
            strip.SetPixels32(new Color32[strip.width * strip.height]);
            for (int k = 0; k < keys.Length; k++)
            {
                var shot = _shots.Find(item => item.Label == keys[k]);
                if (shot.Image != null)
                {
                    strip.SetPixels(
                        k * ThumbWidth,
                        0,
                        ThumbWidth,
                        ThumbHeight,
                        shot.Image.GetPixels()
                    );
                }
            }

            strip.Apply();
            File.WriteAllBytes(Path.Combine(_folder, $"{_label}_key.png"), strip.EncodeToPNG());
            Destroy(strip);
        }

        // 캡처를 순서대로 한 장에 모은다. 라벨은 같은 이름의 txt에 순번과 함께 적는다.
        private void SaveSheet()
        {
            int rows = Mathf.CeilToInt(_shots.Count / (float)SheetColumns);
            var sheet = new Texture2D(
                ThumbWidth * SheetColumns,
                ThumbHeight * rows,
                TextureFormat.RGB24,
                false
            );
            var clear = new Color32[sheet.width * sheet.height];
            sheet.SetPixels32(clear);
            var labels = new StringBuilder();
            for (int i = 0; i < _shots.Count; i++)
            {
                labels.AppendLine($"[{i + 1}] {_shots[i].Label}");
                var image = _shots[i].Image;
                if (image == null)
                {
                    continue;
                }

                int x = (i % SheetColumns) * ThumbWidth;
                int y = (rows - 1 - (i / SheetColumns)) * ThumbHeight;
                sheet.SetPixels(x, y, ThumbWidth, ThumbHeight, image.GetPixels());
            }

            _log.Insert(0, labels.ToString());

            sheet.Apply();
            File.WriteAllBytes(Path.Combine(_folder, $"{_label}.png"), sheet.EncodeToPNG());
            SaveKeyStrip();
            Destroy(sheet);
            foreach (var shot in _shots)
            {
                Destroy(shot.Image);
            }
        }
    }
}
