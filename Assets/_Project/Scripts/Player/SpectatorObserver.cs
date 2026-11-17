using System.Collections.Generic;
using FactoryEscape.Escape;
using FactoryEscape.Monster;
using FactoryEscape.Networking;
using FactoryEscape.UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace FactoryEscape.Player
{
    // 외부 관전자(S15P31E107-617)의 로컬 카메라. 캐릭터 없이 게임 씬에 하나 생기고 씬과 함께 사라진다.
    // 플레이어·괴물은 읽기만 하고, 보이는 모습(렌더러 forceRenderingOff, 괴물 Animator 컬링)만 관전 중에 잠깐 바꿨다가 되돌린다.
    // 사망한 작업자의 관전(FirstPersonPlayerController.IsSpectating)과 상태·입력을 공유하지 않는다.
    public sealed class SpectatorObserver : MonoBehaviour
    {
        public enum ViewMode
        {
            FirstPerson,
            ThirdPerson,
            Monster,
            Free,
        }

        private const string PlayerStartName = "PlayerStart";
        private const float ThirdPersonDistance = 3f;
        private const float ThirdPersonMinDistance = 0.35f;
        private const float ThirdPersonPitch = 15f;
        private const float ThirdPersonRadius = 0.25f;
        private const float HideTargetDistance = 0.9f;
        private const float MonsterEyeRadius = 0.1f;
        private const float MonsterEyeForward = 0.08f;
        private const float MonsterLookYawLimit = 50f;
        private const float MonsterLookPitchLimit = 40f;
        private const float FreeSpeed = 6f;
        private const float FreeFastMultiplier = 3f;
        private const float FreeStartBackOff = 1.5f;
        private const float EyeHeight = 1.6f;
        private const float HearingGroundSearch = 2.5f;
        private const float NoticeSeconds = 2.5f;

        // 1~4번 키는 작업자 자리 1~4번(계약서 도장 칸 순서)이다.
        public static readonly string[] SeatKeys =
        {
            "observer.player1",
            "observer.player2",
            "observer.player3",
            "observer.player4",
        };

        public static SpectatorObserver Current { get; private set; }

        public ViewMode Mode { get; private set; } = ViewMode.Free;
        public int TargetSeat { get; private set; } = SpectatorSlot.NoSeat;
        public FirstPersonPlayerController Target { get; private set; }
        public string Notice => Time.unscaledTime < _noticeUntil ? _notice : null;

        // 관전자가 "서 있다"고 보는 자리. 근거리 음성·괴물 흉내·전화부스 방송 층 판정이 작업자 발 위치를 쓰므로
        // 관전 카메라 바로 아래 바닥(없으면 눈높이만큼 아래)을 쓴다. 3D 효과음은 카메라의 AudioListener가 듣는다.
        public Vector3 HearingPosition
        {
            get
            {
                var eye = _camera.transform.position;
                return Physics.Raycast(
                    eye,
                    Vector3.down,
                    out var ground,
                    HearingGroundSearch,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore
                )
                    ? ground.point
                    : eye - Vector3.up * EyeHeight;
            }
        }
        public bool ShowsTargetList { get; private set; }
        public Camera Camera => _camera;

        private readonly List<Renderer> _hiddenRenderers = new List<Renderer>();
        private readonly List<bool> _hiddenWasOff = new List<bool>();
        private readonly RaycastHit[] _hits = new RaycastHit[16];
        private Camera _camera;
        private UniversalAdditionalCameraData _cameraData;
        private bool _renderSettingsCopied;
        private ViewMode _playerMode = ViewMode.FirstPerson;
        private bool _hidingTarget;
        private float _orbitYaw;
        private float _orbitPitch = ThirdPersonPitch;
        private float _thirdPersonDistance = ThirdPersonDistance;
        private float _smoothedPitch;
        private Vector3 _freePosition;
        private float _freeYaw;
        private float _freePitch;
        private bool _freePoseSaved;
        private MonsterVentSync _monster;
        private Transform _monsterHead;
        private Vector3 _monsterEyeLocal;
        private Vector3 _monsterFaceLocal = Vector3.forward;
        private Transform _lungeHead;
        private Animator _monsterAnimator;
        private AnimatorCullingMode _monsterCulling;
        private Vector3 _monsterEyeVelocity;
        private string _notice;
        private float _noticeUntil;
        private bool _poseInitialized;

        // 1인칭으로 보던 작업자가 죽은 뒤 그 사람의 점프스케어를 기다리거나 보여 주는 동안 시점을 붙잡아 둔다(S15P31E107-622).
        private bool _deathHoldStarted;
        private float _deathHoldStartedAt;
        private bool _deathJumpscareShown;

        // PlayerSpawner가 이 화면이 외부 관전자일 때만 부른다. 게임 씬 오브젝트라 다음 판·로비에서 겹쳐 생기지 않는다.
        public static void Create(Scene scene)
        {
            if (Current != null)
            {
                return;
            }

            var observer = new GameObject("SpectatorObserver");
            SceneManager.MoveGameObjectToScene(observer, scene);
            observer.AddComponent<SpectatorObserver>();
        }

        private void Awake()
        {
            Current = this;
            var cameraObject = new GameObject("SpectatorObserverCamera");
            cameraObject.transform.SetParent(transform, false);
            cameraObject.tag = "MainCamera";
            _camera = cameraObject.AddComponent<Camera>();
            _camera.fieldOfView = 60f;
            _camera.nearClipPlane = 0.05f;
            _cameraData = cameraObject.AddComponent<UniversalAdditionalCameraData>();
            cameraObject.AddComponent<AudioListener>();
            gameObject.AddComponent<SpectatorObserverHud>();

            var start = GameObject.Find(PlayerStartName);
            _freePosition =
                start != null ? start.transform.position + Vector3.up * 1.6f : Vector3.up * 1.6f;
            _freeYaw = start != null ? start.transform.eulerAngles.y : 0f;
            ApplyFreePose();
        }

        private void OnDestroy()
        {
            RestoreHiddenRenderers();
            ReleaseMonster();
            if (Current == this)
            {
                Current = null;
            }
        }

        private void Update()
        {
            // 연결이 끊기거나 관전 자리가 비면 이 화면은 더 이상 관전자가 아니다. 같은 씬에서 다시 접속해 작업자 카메라가
            // 생겨도 카메라·AudioListener가 겹치지 않게 스스로 지운다.
            if (!SpectatorSlot.IsLocalSpectator)
            {
                Destroy(gameObject);
                return;
            }

            CopyRenderSettingsOnce();
            bool canControl = CanControl();
            UpdateCursor(canControl);
            ShowsTargetList = canControl && Input.GetKey(GameSettings.GetKey("observer.list"));
            // 점프스케어가 끝나기 전에는 키로도 시점을 옮기지 않는다.
            if (canControl && !_deathHoldStarted)
            {
                ReadModeKeys();
            }

            // 처음 들어오면 1번 자리부터 살아 있는 작업자를 1인칭으로 본다. 아직 아무도 없으면 시작 엘리베이터를 자유 카메라로 본다.
            if (!_poseInitialized && Mode == ViewMode.Free && TrySelectFirstPlayer())
            {
                _poseInitialized = true;
            }
        }

        private void LateUpdate()
        {
            bool canControl = CanControl();
            switch (Mode)
            {
                case ViewMode.FirstPerson:
                case ViewMode.ThirdPerson:
                    UpdatePlayerView(canControl);
                    break;
                case ViewMode.Monster:
                    UpdateMonsterView();
                    break;
                default:
                    UpdateFreeView(canControl);
                    break;
            }
        }

        // ESC 메뉴·설정·결과 화면이 열렸거나 창이 포커스를 잃으면 카메라 조작과 키를 받지 않는다.
        private static bool CanControl()
        {
            return Application.isFocused
                && !FirstPersonPlayerController.InputBlocked
                && !EscapeResultScreen.IsShowing;
        }

        private static void UpdateCursor(bool canControl)
        {
            if (canControl && Cursor.lockState != CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void ReadModeKeys()
        {
            for (int seat = 0; seat < SeatKeys.Length; seat++)
            {
                if (Input.GetKeyDown(GameSettings.GetKey(SeatKeys[seat])))
                {
                    SelectSeat(seat);
                }
            }

            if (Input.GetKeyDown(GameSettings.GetKey("observer.view")))
            {
                TogglePerspective();
            }

            if (Input.GetKeyDown(GameSettings.GetKey("observer.monster")))
            {
                EnterMonsterView();
            }

            if (Input.GetKeyDown(GameSettings.GetKey("observer.freeCamera")))
            {
                EnterFreeView();
            }
        }

        // PlayerDeathJumpscare가 이 관전 화면에서 점프스케어를 재생할지 묻는다. 1인칭으로 보던 대상일 때만 재생한다.
        public bool WatchesFirstPerson(FirstPersonPlayerController player)
        {
            return Mode == ViewMode.FirstPerson && Target == player;
        }

        public void SelectSeat(int seat)
        {
            _poseInitialized = true;
            var player = FindPlayerAtSeat(seat, out var state);
            if (player == null)
            {
                ShowNotice(
                    state == SeatState.Disconnected ? "observerSeatLeft" : "observerSeatEmpty"
                );
                return;
            }

            SetTarget(player, seat);
            var mode = _playerMode;
            if (player.IsDead && mode == ViewMode.FirstPerson)
            {
                // 사망자는 시선을 보내지 않고 몸이 쓰러져 있어 3인칭으로만 본다.
                mode = ViewMode.ThirdPerson;
                ShowNotice("observerTargetDead");
            }

            SetMode(mode);
        }

        private bool TrySelectFirstPlayer()
        {
            for (int seat = 0; seat < NetworkSession.MaxPlayers; seat++)
            {
                var player = FindPlayerAtSeat(seat, out _);
                if (player != null && !player.IsDead)
                {
                    SetTarget(player, seat);
                    SetMode(ViewMode.FirstPerson);
                    // 시작 자리는 사용자가 둔 자유 카메라 자리가 아니므로, 처음 F를 누르면 지금 보던 곳에서 시작한다.
                    _freePoseSaved = false;
                    return true;
                }
            }

            return false;
        }

        private void TogglePerspective()
        {
            _poseInitialized = true;
            if (Target == null || !Target.IsSpawned)
            {
                ShowNotice("observerNoTarget");
                return;
            }

            var next = Mode == ViewMode.FirstPerson ? ViewMode.ThirdPerson : ViewMode.FirstPerson;
            if (Mode != ViewMode.FirstPerson && Mode != ViewMode.ThirdPerson)
            {
                next = _playerMode;
            }

            if (next == ViewMode.FirstPerson && Target.IsDead)
            {
                ShowNotice("observerTargetDead");
                next = ViewMode.ThirdPerson;
            }

            _playerMode = next;
            SetMode(next);
        }

        private void EnterMonsterView()
        {
            _poseInitialized = true;
            var monster = FindActiveMonster();
            if (monster == null)
            {
                ShowNotice("observerNoMonster");
                return;
            }

            if (monster != _monster)
            {
                ReleaseMonster();
                BindMonster(monster);
            }

            SetMode(ViewMode.Monster);
        }

        private void EnterFreeView()
        {
            _poseInitialized = true;
            if (Mode == ViewMode.Free)
            {
                return;
            }

            // 처음에는 지금 보던 자리에서 시작하고, 다시 돌아오면 마지막으로 두고 나간 자유 카메라 자리로 돌아간다.
            if (!_freePoseSaved)
            {
                var pose = _camera.transform;
                _freePosition = pose.position;
                if (Mode == ViewMode.FirstPerson || Mode == ViewMode.Monster)
                {
                    // 작업자·괴물 머리 안에서 시작하면 다시 보이게 된 몸 안쪽이 화면을 가린다. 뒤쪽 빈 곳으로 물러난다.
                    var back = -pose.forward;
                    _freePosition += back * ClearDistance(pose.position, back, FreeStartBackOff);
                }

                var euler = pose.rotation.eulerAngles;
                _freeYaw = euler.y;
                _freePitch = Mathf.DeltaAngle(0f, euler.x);
                _freePoseSaved = true;
            }

            SetMode(ViewMode.Free);
        }

        private void SetMode(ViewMode mode)
        {
            if (Mode == ViewMode.Monster && mode != ViewMode.Monster)
            {
                ReleaseMonster();
            }

            if (Mode == ViewMode.Free && mode != ViewMode.Free)
            {
                _freePoseSaved = true;
            }

            bool playerView = mode == ViewMode.FirstPerson || mode == ViewMode.ThirdPerson;
            if (!playerView && _hidingTarget)
            {
                RestoreHiddenRenderers();
                _hidingTarget = false;
            }

            Mode = mode;
            if (mode == ViewMode.FirstPerson || mode == ViewMode.ThirdPerson)
            {
                _playerMode = mode;
                _orbitYaw = 0f;
                _orbitPitch = ThirdPersonPitch;
                _thirdPersonDistance = ThirdPersonDistance;
                _smoothedPitch = Target != null ? Target.AimPitch : 0f;
            }

            // 새 모드의 자세를 바로 계산해 이전 화면에서 미끄러져 오며 벽을 지나는 모습을 만들지 않는다.
            _monsterEyeVelocity = Vector3.zero;
            LateUpdate();
        }

        private void SetTarget(FirstPersonPlayerController player, int seat)
        {
            if (Target != player)
            {
                RestoreHiddenRenderers();
                _hidingTarget = false;
            }

            Target = player;
            TargetSeat = seat;
            ClearDeathHold();
        }

        private void UpdatePlayerView(bool canControl)
        {
            if (Target == null || !Target.IsSpawned)
            {
                // 보던 사람이 나가면 화면을 그 자리에 둔 채 자유 카메라로 넘긴다.
                RestoreHiddenRenderers();
                _hidingTarget = false;
                Target = null;
                ClearDeathHold();
                ShowNotice("observerSeatLeft");
                _freePoseSaved = false;
                EnterFreeView();
                return;
            }

            if (Mode == ViewMode.FirstPerson && Target.IsDead)
            {
                if (HoldForTargetJumpscare())
                {
                    // 마지막 1인칭 화면에 멈춘다. 점프스케어 화면이 그 위를 덮는다.
                    return;
                }

                bool jumpscareShown = _deathJumpscareShown;
                ClearDeathHold();
                if (jumpscareShown && TrySelectNextSurvivor())
                {
                    return;
                }

                ShowNotice("observerTargetDead");
                _playerMode = ViewMode.ThirdPerson;
                SetMode(ViewMode.ThirdPerson);
                return;
            }

            if (!Target.IsDead)
            {
                ClearDeathHold();
            }

            var pivot = Target.FlashlightAimTransform;
            Vector3 eye =
                pivot != null ? pivot.position : Target.transform.position + Vector3.up * 1.6f;
            float yaw = Target.transform.eulerAngles.y;
            if (Mode == ViewMode.FirstPerson)
            {
                // 원격 pitch는 20Hz 계단 값이라 부드럽게 따라가고, yaw는 NetworkTransform 보간 값을 그대로 쓴다.
                _smoothedPitch = Mathf.LerpAngle(
                    _smoothedPitch,
                    Target.AimPitch,
                    1f - Mathf.Exp(-18f * Time.unscaledDeltaTime)
                );
                _camera.transform.SetPositionAndRotation(
                    eye,
                    Quaternion.Euler(_smoothedPitch, yaw, 0f)
                );
                SetTargetHidden(true);
                return;
            }

            if (canControl)
            {
                float sensitivity = GameSettings.Current.MouseSensitivity;
                _orbitYaw += Input.GetAxisRaw("Mouse X") * sensitivity;
                _orbitPitch = Mathf.Clamp(
                    _orbitPitch - Input.GetAxisRaw("Mouse Y") * sensitivity,
                    -30f,
                    70f
                );
            }

            var rotation = Quaternion.Euler(_orbitPitch, yaw + _orbitYaw, 0f);
            float allowed = ClearDistance(eye, -(rotation * Vector3.forward), ThirdPersonDistance);
            // 막히면 바로 당기고(벽·천장 관통 방지), 풀리면 천천히 물러난다.
            _thirdPersonDistance =
                allowed < _thirdPersonDistance
                    ? allowed
                    : Mathf.MoveTowards(_thirdPersonDistance, allowed, 4f * Time.unscaledDeltaTime);
            _camera.transform.SetPositionAndRotation(
                eye - rotation * Vector3.forward * _thirdPersonDistance,
                rotation
            );
            SetTargetHidden(_thirdPersonDistance < HideTargetDistance);
        }

        // 사망 동기화와 서버의 점프스케어 알림은 어느 쪽이 먼저 올지 모른다. 알림을 기다리는 동안과 재생 중에 true.
        private bool HoldForTargetJumpscare()
        {
            if (!Target.TryGetComponent(out PlayerDeathJumpscare jumpscare))
            {
                return false;
            }

            if (!_deathHoldStarted)
            {
                _deathHoldStarted = true;
                _deathHoldStartedAt = Time.unscaledTime;
            }

            if (jumpscare.IsPlaying)
            {
                _deathJumpscareShown = true;
                return true;
            }

            return !_deathJumpscareShown
                && Time.unscaledTime - _deathHoldStartedAt <= jumpscare.SignalWaitSeconds;
        }

        private void ClearDeathHold()
        {
            _deathHoldStarted = false;
            _deathJumpscareShown = false;
        }

        // 점프스케어가 끝나면 보던 자리 다음 번호부터 살아 있는 작업자를 1인칭으로 본다. 없으면 false.
        private bool TrySelectNextSurvivor()
        {
            for (int step = 1; step <= NetworkSession.MaxPlayers; step++)
            {
                int seat = (TargetSeat + step) % NetworkSession.MaxPlayers;
                if (seat < 0)
                {
                    continue;
                }

                var player = FindPlayerAtSeat(seat, out _);
                if (player != null && !player.IsDead)
                {
                    SetTarget(player, seat);
                    SetMode(ViewMode.FirstPerson);
                    return true;
                }
            }

            return false;
        }

        // 대상 몸(충돌체)은 무시하고 벽·천장·문만 막는다. 트리거는 무시한다.
        private float ClearDistance(Vector3 from, Vector3 direction, float distance)
        {
            int count = Physics.SphereCastNonAlloc(
                from,
                ThirdPersonRadius,
                direction,
                _hits,
                distance,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore
            );
            float nearest = distance;
            for (int i = 0; i < count; i++)
            {
                var hit = _hits[i];
                if (Target != null && hit.collider.transform.IsChildOf(Target.transform))
                {
                    continue;
                }

                if (hit.distance > 0f)
                {
                    nearest = Mathf.Min(nearest, hit.distance);
                }
                else
                {
                    // 시작 구가 이미 벽에 걸쳤다. 대상 머리 바로 뒤까지 당긴다.
                    nearest = ThirdPersonMinDistance;
                }
            }

            return Mathf.Max(ThirdPersonMinDistance, nearest);
        }

        private void SetTargetHidden(bool hidden)
        {
            if (hidden == _hidingTarget || Target == null)
            {
                return;
            }

            _hidingTarget = hidden;
            if (hidden)
            {
                HideRenderers(Target.gameObject);
            }
            else
            {
                RestoreHiddenRenderers();
            }
        }

        private void UpdateMonsterView()
        {
            if (_monster == null || !_monster.IsSpawned || !_monster.isActiveAndEnabled)
            {
                // 괴물이 사라지거나 꺼지면 보던 작업자로, 없으면 지금 자리의 자유 카메라로 돌아간다.
                ReleaseMonster();
                ShowNotice("observerNoMonster");
                if (Target != null && Target.IsSpawned)
                {
                    SetMode(Target.IsDead ? ViewMode.ThirdPerson : _playerMode);
                }
                else
                {
                    _freePoseSaved = false;
                    EnterFreeView();
                }

                return;
            }

            if (_monster.IsInVent)
            {
                // 환풍구 안에서는 괴물 몸이 숨겨지고 순간 이동하므로 마지막 화면에 멈춘다.
                ShowNotice("observerMonsterInVent");
                return;
            }

            Vector3 eye;
            Vector3 forward;
            if (_lungeHead != null && _lungeHead.gameObject.activeInHierarchy)
            {
                // LongNeck 목 뻗기 중에는 따로 움직이는 머리 조각을 따라간다.
                eye = _lungeHead.position + _lungeHead.forward * MonsterEyeForward;
                forward = _lungeHead.forward;
            }
            else
            {
                eye = _monsterHead.TransformPoint(_monsterEyeLocal);
                forward = _monsterHead.TransformDirection(_monsterFaceLocal);
            }

            var body = _monster.transform;
            forward = LimitToBody(body.rotation, forward);
            eye = KeepEyeOutOfWalls(body.position + body.up * 1f, eye);

            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, forward);
            if (up.sqrMagnitude < 0.04f)
            {
                up = Vector3.ProjectOnPlane(body.up, forward);
            }

            var cameraTransform = _camera.transform;
            var desired = Quaternion.LookRotation(forward, up);
            float blend = 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime);
            cameraTransform.SetPositionAndRotation(
                Vector3.SmoothDamp(
                    cameraTransform.position,
                    eye,
                    ref _monsterEyeVelocity,
                    0.05f,
                    Mathf.Infinity,
                    Time.unscaledDeltaTime
                ),
                Quaternion.Slerp(cameraTransform.rotation, desired, blend)
            );
        }

        // 머리 뼈가 크게 돌아가도(TwistedHead 머리 돌리기·비명, 공격 모션) 몸 앞쪽 범위 안으로만 본다.
        private static Vector3 LimitToBody(Quaternion body, Vector3 worldForward)
        {
            var local = Quaternion.Inverse(body) * worldForward;
            if (local.sqrMagnitude < 0.0001f)
            {
                return body * Vector3.forward;
            }

            local.Normalize();
            float yaw = Mathf.Clamp(
                Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg,
                -MonsterLookYawLimit,
                MonsterLookYawLimit
            );
            float pitch = Mathf.Clamp(
                -Mathf.Asin(Mathf.Clamp(local.y, -1f, 1f)) * Mathf.Rad2Deg,
                -MonsterLookPitchLimit,
                MonsterLookPitchLimit
            );
            return body * (Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward);
        }

        // 눈이 벽·천장 속으로 들어가면(벽에 붙은 SpiderCrab, 문틀에 머리를 들이민 괴물) 몸 쪽으로 당긴다.
        private Vector3 KeepEyeOutOfWalls(Vector3 bodyCenter, Vector3 eye)
        {
            var offset = eye - bodyCenter;
            float distance = offset.magnitude;
            if (distance < 0.01f)
            {
                return eye;
            }

            if (
                Physics.SphereCast(
                    bodyCenter,
                    MonsterEyeRadius,
                    offset / distance,
                    out var hit,
                    distance,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore
                )
            )
            {
                return bodyCenter + offset / distance * Mathf.Max(0f, hit.distance - 0.02f);
            }

            return eye;
        }

        private static MonsterVentSync FindActiveMonster()
        {
            var network = NetworkManager.Singleton;
            if (network == null || network.SpawnManager == null)
            {
                return null;
            }

            // TwistedHead 쌍둥이는 MonsterVentSync가 없어 고르지 않는다(TwistedHeadTwin 머리말 참고).
            foreach (var spawned in network.SpawnManager.SpawnedObjectsList)
            {
                if (
                    spawned != null
                    && spawned.isActiveAndEnabled
                    && spawned.TryGetComponent(out MonsterVentSync monster)
                )
                {
                    return monster;
                }
            }

            return null;
        }

        // 괴물마다 키와 머리 높이가 달라 고정 높이를 쓰지 않는다. 점프스케어 프로필의 머리 뼈·얼굴 위치를 기준점으로 쓴다.
        private void BindMonster(MonsterVentSync monster)
        {
            _monster = monster;
            var root = monster.transform;
            _monsterAnimator = monster.GetComponentInChildren<Animator>();
            var profile = monster.TryGetComponent(out MonsterJumpscareSource source)
                ? source.Profile
                : null;
            _monsterHead = FindHead(
                root,
                _monsterAnimator,
                profile != null ? profile.HeadBone : null
            );
            bool hasFace = profile != null && profile.HasFaceAnchor && _monsterHead != root;
            _monsterFaceLocal = hasFace
                ? profile.FaceNormal.normalized
                : _monsterHead.InverseTransformDirection(root.forward);
            _monsterEyeLocal = hasFace
                ? profile.FaceAnchor + profile.FaceNormal.normalized * MonsterEyeForward
                : _monsterHead.InverseTransformPoint(
                    _monsterHead.position + root.forward * MonsterEyeForward
                );
            if (_monsterHead == root)
            {
                // 머리를 못 찾은 모델: 시야 판정과 같은 높이로 대신한다.
                _monsterEyeLocal = Vector3.up * 2.1f;
            }

            _lungeHead = root.Find("LungeHead");

            // 몸을 숨기면 CullUpdateTransforms가 뼈 갱신을 멈춰 머리가 얼어붙는다. 보는 동안만 계속 움직이게 한다.
            if (_monsterAnimator != null)
            {
                _monsterCulling = _monsterAnimator.cullingMode;
                _monsterAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            RestoreHiddenRenderers();
            _hidingTarget = false;
            HideRenderers(monster.gameObject);
            _camera.transform.position = _monsterHead.TransformPoint(_monsterEyeLocal);
        }

        private void ReleaseMonster()
        {
            if (_monster == null && _monsterAnimator == null)
            {
                return;
            }

            if (_monsterAnimator != null)
            {
                _monsterAnimator.cullingMode = _monsterCulling;
            }

            RestoreHiddenRenderers();
            _monster = null;
            _monsterAnimator = null;
            _monsterHead = null;
            _lungeHead = null;
        }

        private static Transform FindHead(Transform root, Animator animator, string headBone)
        {
            if (!string.IsNullOrEmpty(headBone))
            {
                foreach (var bone in root.GetComponentsInChildren<Transform>(true))
                {
                    if (bone.name == headBone)
                    {
                        return bone;
                    }
                }
            }

            if (animator != null && animator.isHuman)
            {
                var head = animator.GetBoneTransform(HumanBodyBones.Head);
                if (head != null)
                {
                    return head;
                }
            }

            return root;
        }

        private void UpdateFreeView(bool canControl)
        {
            if (canControl)
            {
                float sensitivity = GameSettings.Current.MouseSensitivity;
                _freeYaw += Input.GetAxisRaw("Mouse X") * sensitivity;
                _freePitch = Mathf.Clamp(
                    _freePitch - Input.GetAxisRaw("Mouse Y") * sensitivity,
                    -89f,
                    89f
                );

                var move = Vector3.zero;
                if (Input.GetKey(GameSettings.GetKey(GameControlAction.MoveForward)))
                {
                    move += Vector3.forward;
                }

                if (Input.GetKey(GameSettings.GetKey(GameControlAction.MoveBackward)))
                {
                    move += Vector3.back;
                }

                if (Input.GetKey(GameSettings.GetKey(GameControlAction.MoveLeft)))
                {
                    move += Vector3.left;
                }

                if (Input.GetKey(GameSettings.GetKey(GameControlAction.MoveRight)))
                {
                    move += Vector3.right;
                }

                float vertical = 0f;
                if (Input.GetKey(GameSettings.GetKey("observer.ascend")))
                {
                    vertical += 1f;
                }

                if (Input.GetKey(GameSettings.GetKey(GameControlAction.Crouch)))
                {
                    vertical -= 1f;
                }

                float speed = FreeSpeed;
                if (Input.GetKey(GameSettings.GetKey(GameControlAction.Sprint)))
                {
                    speed *= FreeFastMultiplier;
                }

                // 충돌 검사 없이 카메라만 옮긴다. 서버로 아무것도 보내지 않아 게임 상태가 바뀌지 않는다.
                var look = Quaternion.Euler(_freePitch, _freeYaw, 0f);
                var step = look * Vector3.ClampMagnitude(move, 1f) + Vector3.up * vertical;
                _freePosition +=
                    Vector3.ClampMagnitude(step, 1f) * (speed * Time.unscaledDeltaTime);
            }

            ApplyFreePose();
        }

        private void ApplyFreePose()
        {
            _camera.transform.SetPositionAndRotation(
                _freePosition,
                Quaternion.Euler(_freePitch, _freeYaw, 0f)
            );
        }

        private void HideRenderers(GameObject root)
        {
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                _hiddenRenderers.Add(renderer);
                _hiddenWasOff.Add(renderer.forceRenderingOff);
                renderer.forceRenderingOff = true;
            }
        }

        private void RestoreHiddenRenderers()
        {
            for (int i = 0; i < _hiddenRenderers.Count; i++)
            {
                if (_hiddenRenderers[i] != null)
                {
                    _hiddenRenderers[i].forceRenderingOff = _hiddenWasOff[i];
                }
            }

            _hiddenRenderers.Clear();
            _hiddenWasOff.Clear();
        }

        // 작업자 화면의 카메라와 같은 후처리·안티앨리어싱을 쓴다(Camera.CopyFrom은 URP 설정을 복사하지 않는다).
        private void CopyRenderSettingsOnce()
        {
            if (_renderSettingsCopied)
            {
                return;
            }

            foreach (
                var player in FindObjectsByType<FirstPersonPlayerController>(
                    FindObjectsSortMode.None
                )
            )
            {
                var reference = player.PlayerCamera;
                if (reference == null)
                {
                    continue;
                }

                _camera.fieldOfView = reference.fieldOfView;
                _camera.farClipPlane = reference.farClipPlane;
                _camera.cullingMask = reference.cullingMask;
                if (reference.TryGetComponent(out UniversalAdditionalCameraData source))
                {
                    _cameraData.renderPostProcessing = source.renderPostProcessing;
                    _cameraData.antialiasing = source.antialiasing;
                    _cameraData.antialiasingQuality = source.antialiasingQuality;
                    _cameraData.volumeLayerMask = source.volumeLayerMask;
                    _cameraData.volumeTrigger = _camera.transform;
                    _cameraData.stopNaN = source.stopNaN;
                    _cameraData.dithering = source.dithering;
                    _cameraData.renderShadows = source.renderShadows;
                }

                _renderSettingsCopied = true;
                return;
            }
        }

        public enum SeatState
        {
            Empty,
            Alive,
            Dead,
            Disconnected,
        }

        // 자리 번호(0부터)의 작업자. 빈 자리·나간 사람이면 null과 그 이유를 돌려준다.
        public static FirstPersonPlayerController FindPlayerAtSeat(int seat, out SeatState state)
        {
            state = SeatState.Empty;
            if (!PlayerSpawner.TryGetMemberAtSeat(seat, out var member))
            {
                return null;
            }

            var network = NetworkManager.Singleton;
            if (network != null && network.SpawnManager != null)
            {
                foreach (var spawned in network.SpawnManager.SpawnedObjectsList)
                {
                    if (
                        spawned.IsPlayerObject
                        && spawned.OwnerClientId == member.ClientId
                        && spawned.TryGetComponent(out FirstPersonPlayerController player)
                    )
                    {
                        state = player.IsDead ? SeatState.Dead : SeatState.Alive;
                        return player;
                    }
                }
            }

            state = SeatState.Disconnected;
            return null;
        }

        private void ShowNotice(string entry)
        {
            _notice = entry;
            _noticeUntil = Time.unscaledTime + NoticeSeconds;
        }
    }
}
