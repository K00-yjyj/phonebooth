using UnityEngine;

namespace FactoryEscape.Sandbox
{
    // 괴물 기어오기 3번(Creepy Crawl)·4번(Fast Creepy Crawl) 모션 확인 전용. MonsterCreepyCrawlTest 씬에서만 쓰고 실제 게임 코드와 연결하지 않는다.
    // 원본 PoC의 1~8번 중 비교용 1·2번과 3·4번만 남겼다. 5~8번(시퀀스·역방향·혼합 추격·HandCrawl)은 이 씬에 없다.
    public sealed class MonsterCreepyCrawlTest : MonoBehaviour
    {
        private enum Mode
        {
            Walk,
            Run,
            CreepyCrawl,
            FastCreepyCrawl,
        }

        private enum View
        {
            Front,
            Side,
            Back,
        }

        private static readonly int _walkState = Animator.StringToHash("Walk");
        private static readonly int _runState = Animator.StringToHash("Run");
        private static readonly int _crawlState = Animator.StringToHash("Creepy Crawl");
        private static readonly int _snapState = Animator.StringToHash("Snap");
        private const int HeadLayer = 1;
        private const float CameraPitch = 15f;

        [SerializeField]
        private Animator _animator;

        [SerializeField]
        private Camera _camera;

        [SerializeField]
        private float _pathHalfLength = 6f;

        [SerializeField]
        private float _walkSpeed = 1.4f;

        [SerializeField]
        private float _runSpeed = 3.6f;

        [SerializeField]
        private float _crawlSpeed = 0.8f;

        [SerializeField]
        private float _fastCrawlSpeed = 3.2f;

        [SerializeField]
        private float _groundClearance = 0.03f;

        // 이동 속도와 따로 두는 팔다리 재생 배율. 실제로는 느리게 다가와도 허둥대듯 빠르게 기어 보이게 한다.
        [SerializeField]
        private float _limbSpeed = 2.2f;

        private Transform _root;
        private Transform _head;
        private Transform _neck;
        private Transform _leftUpperArm;
        private Transform _rightLowerArm;
        private Transform[] _contactBones;
        private Mode _mode = Mode.Walk;
        private View _view = View.Side;
        private float _turnRemaining;
        private float _modeTime;
        private float _pauseUntil;
        private float _nextPauseAt;
        private float _burstUntil;
        private float _heightOffset;
        private float _lowestContact;
        private Vector3 _faceLocal;
        private float _nextSnapAt;
        private SkinnedMeshRenderer[] _meshes;
        private Vector3 _cameraFocus;
        private float _cameraYaw;
        private bool _cameraPlaced;
        private bool _movementPaused;
        private string _lastKey = "-";

        private void Start()
        {
            _root = _animator.transform;
            _animator.applyRootMotion = false;
            _head = _animator.GetBoneTransform(HumanBodyBones.Head);
            _neck = _animator.GetBoneTransform(HumanBodyBones.Neck);
            _leftUpperArm = _animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            _rightLowerArm = _animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            // 믹사모 머리 뼈의 forward는 얼굴 방향이 아니라서, 서 있는 시작 자세의 얼굴 방향을 뼈 기준으로 저장한다.
            _faceLocal = Quaternion.Inverse(_head.rotation) * _root.forward;
            _contactBones = new[]
            {
                _animator.GetBoneTransform(HumanBodyBones.LeftHand),
                _animator.GetBoneTransform(HumanBodyBones.RightHand),
                _animator.GetBoneTransform(HumanBodyBones.LeftFoot),
                _animator.GetBoneTransform(HumanBodyBones.RightFoot),
                _animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg),
                _animator.GetBoneTransform(HumanBodyBones.RightLowerLeg),
                _animator.GetBoneTransform(HumanBodyBones.Hips),
                _animator.GetBoneTransform(HumanBodyBones.Head),
            };
            // 화면 밖에 있을 때도 Bounds가 갱신되어야 카메라가 실제 메시 위치를 따라갈 수 있다.
            _meshes = _root.GetComponentsInChildren<SkinnedMeshRenderer>();
            foreach (SkinnedMeshRenderer mesh in _meshes)
            {
                mesh.updateWhenOffscreen = true;
            }

            SetMode(Mode.Walk);
        }

        private void Update()
        {
            ReadKeys();
            _modeTime += Time.deltaTime;
            if (IsCrawl())
            {
                UpdateHeadSnap();
            }

            float speed = UpdateTempo();
            if (!_movementPaused)
            {
                MoveAlongPath(speed);
            }
        }

        // 애니메이터가 뼈를 쓴 뒤 덧씌워야 고개 흔들림·비대칭이 매 프레임 유지된다.
        private void LateUpdate()
        {
            if (IsCrawl())
            {
                AddCreepyDetail();
            }

            KeepAboveGround();
            // 포즈가 확정된 뒤의 메시 위치로 카메라를 맞춰야 한 프레임 늦게 따라가지 않는다.
            PlaceCamera();
        }

        private void ReadKeys()
        {
            if (Input.GetKeyDown(KeyCode.Alpha1))
            {
                SetMode(Mode.Walk);
            }
            else if (Input.GetKeyDown(KeyCode.Alpha2))
            {
                SetMode(Mode.Run);
            }
            else if (Input.GetKeyDown(KeyCode.Alpha3))
            {
                SetMode(Mode.CreepyCrawl);
            }
            else if (Input.GetKeyDown(KeyCode.Alpha4))
            {
                SetMode(Mode.FastCreepyCrawl);
            }

            if (Input.GetKeyDown(KeyCode.F))
            {
                _view = View.Front;
            }
            else if (Input.GetKeyDown(KeyCode.S))
            {
                _view = View.Side;
            }
            else if (Input.GetKeyDown(KeyCode.B))
            {
                _view = View.Back;
            }

            if (Input.GetKeyDown(KeyCode.Space))
            {
                _movementPaused = !_movementPaused;
            }

            if (Input.anyKeyDown && !string.IsNullOrEmpty(Input.inputString))
            {
                // 한 프레임에 여러 글자가 들어올 수 있어 마지막 키만 보여 준다.
                char key = Input.inputString[Input.inputString.Length - 1];
                _lastKey = key == ' ' ? "Space" : char.ToUpperInvariant(key).ToString();
            }
        }

        private void SetMode(Mode mode)
        {
            _mode = mode;
            _modeTime = 0f;
            _pauseUntil = 0f;
            _burstUntil = 0f;
            _nextPauseAt = Random.Range(1.2f, 2.5f);
            _nextSnapAt = Random.Range(0.8f, 1.8f);
            int state = mode switch
            {
                Mode.Walk => _walkState,
                Mode.Run => _runState,
                _ => _crawlState,
            };
            _animator.CrossFade(state, 0.2f);
        }

        // 반환값은 이동 속도(m/s). 애니메이션 재생 속도도 같이 바꿔 손발이 바닥에서 미끄러지는 느낌을 줄인다.
        private float UpdateTempo()
        {
            switch (_mode)
            {
                case Mode.Walk:
                    _animator.speed = 1f;
                    return _walkSpeed;
                case Mode.Run:
                    _animator.speed = 1f;
                    return _runSpeed;
                case Mode.CreepyCrawl:
                    return CreepyTempo(_crawlSpeed, _limbSpeed);
                default:
                    // 처음 1.5초는 천천히 기다가 갑자기 달려든다.
                    if (_modeTime < 1.5f)
                    {
                        return CreepyTempo(_crawlSpeed, _limbSpeed);
                    }

                    float jitter = 1f + (Mathf.PerlinNoise(Time.time * 3f, 7.3f) - 0.5f) * 0.5f;
                    _animator.speed = _limbSpeed * 1.3f * jitter;
                    return _fastCrawlSpeed * jitter;
            }
        }

        // 불규칙한 박자로 멈칫했다가, 멈춘 뒤에는 짧게 몰아서 기어 나온다.
        private float CreepyTempo(float baseSpeed, float baseAnimationSpeed)
        {
            float time = Time.time;
            if (_modeTime >= _nextPauseAt && time >= _pauseUntil && time >= _burstUntil)
            {
                _pauseUntil = time + Random.Range(0.25f, 0.7f);
                _burstUntil = _pauseUntil + Random.Range(0.35f, 0.8f);
                _nextPauseAt = _modeTime + Random.Range(1.8f, 3.5f);
            }

            if (time < _pauseUntil)
            {
                _animator.speed = 0.04f;
                return 0f;
            }

            float wobble = 1f + (Mathf.PerlinNoise(time * 1.7f, 2.1f) - 0.5f) * 0.6f;
            float burst = time < _burstUntil ? 1.9f : 1f;
            _animator.speed = baseAnimationSpeed * wobble * burst;
            return baseSpeed * wobble * burst;
        }

        // 기는 동안 불규칙한 간격으로 고개만 옆으로 확 꺾인다(머리 전용 레이어).
        private void UpdateHeadSnap()
        {
            if (_modeTime < _nextSnapAt)
            {
                return;
            }

            _animator.Play(_snapState, HeadLayer, 0.12f);
            _nextSnapAt = _modeTime + Random.Range(1.4f, 3.2f);
        }

        private void MoveAlongPath(float speed)
        {
            if (_turnRemaining > 0f)
            {
                float step = Mathf.Min(_turnRemaining, 240f * Time.deltaTime);
                _root.Rotate(0f, step, 0f, Space.World);
                _turnRemaining -= step;
                return;
            }

            Vector3 position = _root.position + _root.forward * (speed * Time.deltaTime);
            // 저장한 방향 대신 지금 바라보는 방향으로 경로 끝을 판정한다.
            float facing = Mathf.Sign(_root.forward.z);
            if (Mathf.Abs(position.z) > _pathHalfLength && Mathf.Sign(position.z) == facing)
            {
                _turnRemaining = 180f;
            }

            _root.position = position;
        }

        private void AddCreepyDetail()
        {
            float time = Time.time;
            if (_neck != null && _head != null && _camera != null)
            {
                // 카메라(플레이어 자리)를 향해 고개를 들되 최대 60°까지만 돌린다.
                Vector3 toCamera = _camera.transform.position - _head.position;
                Vector3 face = _head.rotation * _faceLocal;
                Quaternion look = Quaternion.FromToRotation(face, toCamera.normalized);
                look = Quaternion.RotateTowards(Quaternion.identity, look, 60f);
                _neck.rotation = Quaternion.Slerp(Quaternion.identity, look, 0.5f) * _neck.rotation;
                _head.rotation = Quaternion.Slerp(Quaternion.identity, look, 0.4f) * _head.rotation;
            }

            if (_head != null)
            {
                float twitch = Mathf.PerlinNoise(time * 9f, 0.4f) - 0.5f;
                float roll = Mathf.PerlinNoise(time * 2.3f, 5.1f) - 0.5f;
                _head.localRotation *= Quaternion.Euler(twitch * 16f, twitch * 10f, roll * 30f);
            }

            if (_leftUpperArm != null)
            {
                float lag = Mathf.PerlinNoise(time * 1.3f, 9.7f) - 0.5f;
                _leftUpperArm.localRotation *= Quaternion.Euler(0f, lag * 16f, lag * 12f);
            }

            if (_rightLowerArm != null)
            {
                float bend = Mathf.PerlinNoise(time * 4.1f, 3.3f) - 0.5f;
                _rightLowerArm.localRotation *= Quaternion.Euler(0f, bend * 14f, 0f);
            }
        }

        // 기는 자세에서 손·무릎·발이 바닥(y=0) 아래로 내려가면 몸 전체를 그만큼 올린다.
        private void KeepAboveGround()
        {
            _lowestContact = float.PositiveInfinity;
            foreach (Transform bone in _contactBones)
            {
                if (bone != null)
                {
                    _lowestContact = Mathf.Min(_lowestContact, bone.position.y);
                }
            }

            float target = 0f;
            if (IsCrawl())
            {
                target = Mathf.Max(0f, _groundClearance - (_lowestContact - _heightOffset));
            }

            _heightOffset = Mathf.Lerp(_heightOffset, target, 10f * Time.deltaTime);
            Vector3 position = _root.position;
            position.y = _heightOffset;
            _root.position = position;
        }

        private void PlaceCamera()
        {
            if (_camera == null)
            {
                return;
            }

            Bounds bounds = GetMeshBounds();
            // 진행 방향 기준 정면·측면·후면. 메시 Bounds 중심을 둘러 각도로 돌아서 방향이 바뀌어도 캐릭터를 관통하지 않는다.
            Vector3 heading = Vector3.ProjectOnPlane(_root.forward, Vector3.up).normalized;
            float yaw = Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg;
            yaw += _view switch
            {
                View.Front => 0f,
                View.Back => 180f,
                _ => 90f,
            };

            float smoothing = 1f - Mathf.Exp(-8f * Time.deltaTime);
            if (!_cameraPlaced)
            {
                _cameraFocus = bounds.center;
                _cameraYaw = yaw;
                _cameraPlaced = true;
            }

            _cameraFocus = Vector3.Lerp(_cameraFocus, bounds.center, smoothing);
            _cameraYaw = Mathf.LerpAngle(_cameraYaw, yaw, smoothing);

            // Bounds를 감싸는 구가 시야각 안에 다 들어오는 거리로 두어 머리부터 발끝까지 화면에 담는다.
            float radius = Mathf.Max(bounds.extents.magnitude, 0.6f);
            float horizontalFov = Camera.VerticalToHorizontalFieldOfView(
                _camera.fieldOfView,
                _camera.aspect
            );
            float halfFov = Mathf.Min(_camera.fieldOfView, horizontalFov) * 0.5f;
            float distance = radius / Mathf.Sin(halfFov * Mathf.Deg2Rad);
            Vector3 offset = Quaternion.Euler(-CameraPitch, _cameraYaw, 0f) * Vector3.forward;
            _camera.transform.position = _cameraFocus + offset * distance;
            _camera.transform.LookAt(_cameraFocus);
        }

        private Bounds GetMeshBounds()
        {
            Bounds bounds = new Bounds(_root.position + Vector3.up, Vector3.one);
            bool found = false;
            foreach (SkinnedMeshRenderer mesh in _meshes)
            {
                if (mesh == null || !mesh.enabled || !mesh.gameObject.activeInHierarchy)
                {
                    continue;
                }

                if (found)
                {
                    bounds.Encapsulate(mesh.bounds);
                }
                else
                {
                    bounds = mesh.bounds;
                    found = true;
                }
            }

            return bounds;
        }

        private bool IsCrawl()
        {
            return _mode == Mode.CreepyCrawl || _mode == Mode.FastCreepyCrawl;
        }

        private void OnGUI()
        {
            GUI.Label(
                new Rect(12f, 12f, 760f, 110f),
                "1 Walk  2 Run  3 Creepy Crawl  4 Fast Creepy Crawl\n"
                    + "F 정면  S 측면  B 후면  Space 이동 정지/재개  (키가 안 먹으면 Game 창을 한 번 클릭)\n"
                    + $"모드: {_mode}   카메라: {_view}   이동: {(_movementPaused ? "정지" : "진행")}   마지막 키: {_lastKey}\n"
                    + $"재생 속도 {_animator.speed:F2}  최저 접촉점 {_lowestContact:F3}m"
            );
        }
    }
}
