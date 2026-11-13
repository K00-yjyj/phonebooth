using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Monster
{
    // TwistedHead 괴물의 순찰 중 머리 돌리기(S15P31E107-588).
    // 순찰하다 가끔 멈춰 서서 고개를 푹 꺼뜨리고, 목을 뚝뚝 끊기며 뒤로 돌려(사람이 못 도는 200°까지 넘겼다 180°)
    // 잠깐 뒤를 살핀 뒤 다시 끊기며 돌아온다. 끊길 때마다 목 꺾이는 소리가 난다.
    // 뒤를 보는 동안 등 뒤 가까이에서 보이는 사람은 알아챈다. 몸은 돌리지 않고 목·머리 뼈만 돌린다.
    // 판정은 서버가 하고, 연출은 서버 시각을 받아 모든 피어가 같은 타임라인으로 돌린다.
    // 괴물 AI는 고치지 않는다. 멈춤은 기존 응시(ReportSuspicion)를 정면에 걸어 몸이 돌지 않게 하고,
    // 알아채기는 ReportTargetVisible로 넘긴다.
    [RequireComponent(typeof(MonsterBrain))]
    public sealed class TwistedHeadLookBack : NetworkBehaviour
    {
        // 순찰 중 다음 머리 돌리기까지의 간격(초) 범위.
        [SerializeField]
        private Vector2 _intervalSeconds = new Vector2(10f, 20f);

        [SerializeField]
        private float _sinkSeconds = 0.3f;

        // 목·머리가 몸 쪽으로 꺼지는 깊이(m).
        [SerializeField]
        private float _sinkDepth = 0.12f;

        // 뒤로 돌 때 끊기는 각도들. 마지막 값이 넘긴 각도이고, 그 뒤 _lookAngle로 덜컥 돌아온다.
        [SerializeField]
        private float[] _turnSnaps = { 70f, 140f, 200f };

        [SerializeField]
        private float _lookAngle = 180f;

        // 한 번 끊길 때 실제로 도는 시간과 다음 끊김까지 멈춰 있는 시간.
        [SerializeField]
        private float _snapSeconds = 0.06f;

        [SerializeField]
        private float _snapPauseSeconds = 0.16f;

        [SerializeField]
        private float _holdSeconds = 1.5f;

        // 뒤를 보는 동안 알아채는 범위. 등 뒤 방향 기준 반각(°)과 거리(m).
        [SerializeField]
        private float _lookHalfAngle = 60f;

        [SerializeField]
        private float _lookDistance = 10f;

        [SerializeField]
        private AudioClip _crackClip;

        [SerializeField]
        private Vector2 _crackPitch = new Vector2(0.85f, 1.15f);

        [SerializeField]
        private float _crackVolume = 1f;

        private MonsterBrain _brain;
        private TwistedHeadScream _scream;
        private Animator _animator;
        private Transform _neck;
        private Transform _head;
        private AudioSource _source;

        // 서버 전용.
        private float _nextLookTime;

        // 모든 피어. 이 피어의 Time.time 기준 시작 시각. 음수면 진행 중이 아니다.
        private float _startTime = -1f;
        private int _playedCracks;

        private bool IsActive => _startTime >= 0f;

        // 갈라지기(TwistedHeadSplit)가 머리 돌리기와 겹치지 않게 본다.
        public bool IsLooking => IsActive;

        private bool IsServerSide => IsServer || !IsSpawned;

        private float SnapStep => _snapSeconds + _snapPauseSeconds;

        // 끊기며 도는 데 걸리는 시간. 마지막 넘긴 각도에서 _lookAngle로 돌아오는 한 번을 더한다.
        private float TurnSeconds => SnapStep * (_turnSnaps.Length + 1);

        private float TurnOutEnd => _startTime + _sinkSeconds + TurnSeconds;
        private float HoldEnd => TurnOutEnd + _holdSeconds;
        private float TurnBackEnd => HoldEnd + TurnSeconds;
        private float End => TurnBackEnd + _sinkSeconds;

        private void Awake()
        {
            _brain = GetComponent<MonsterBrain>();
            _scream = GetComponent<TwistedHeadScream>();
            _animator = GetComponentInChildren<Animator>();
            if (_animator != null && _animator.isHuman)
            {
                _neck = _animator.GetBoneTransform(HumanBodyBones.Neck);
                _head = _animator.GetBoneTransform(HumanBodyBones.Head);
            }

            _source = CreateSource();
            ScheduleNext();
        }

        private void OnDisable()
        {
            _startTime = -1f;
        }

        private void Update()
        {
            if (IsServerSide && _brain.enabled)
            {
                UpdateServer();
            }

            if (IsActive && Time.time >= End)
            {
                _startTime = -1f;
            }
        }

        private void LateUpdate()
        {
            if (IsActive)
            {
                TwistHead();
            }
        }

        private void UpdateServer()
        {
            if (IsActive)
            {
                // 몸은 정면을 보고 서 있게 응시점을 앞에 둔다.
                _brain.ReportSuspicion(transform.position + transform.forward * 2f);
                if (Time.time >= TurnOutEnd && Time.time < HoldEnd)
                {
                    WatchBehind();
                }

                return;
            }

            bool screaming = _scream != null && _scream.IsScreaming;
            if (_brain.State != MonsterState.Patrol || _brain.IsInVent || screaming)
            {
                // 순찰로 돌아오자마자 돌지 않게 다시 센다.
                if (Time.time > _nextLookTime - _intervalSeconds.x)
                {
                    ScheduleNext();
                }

                return;
            }

            if (Time.time < _nextLookTime)
            {
                return;
            }

            ScheduleNext();
            if (IsSpawned)
            {
                LookBackRpc(NetworkManager.ServerTime.Time);
            }
            else
            {
                StartTimeline(0f);
            }
        }

        // 테스트용: 플레이 중 Inspector에서 컴포넌트 우클릭으로 바로 머리를 돌리게 한다. 서버(호스트)에서만 동작한다.
        [ContextMenu("Test Look Back")]
        private void TestLookBack()
        {
            if (!Application.isPlaying || !IsServerSide || IsActive)
            {
                return;
            }

            _nextLookTime = Time.time;
            if (IsSpawned)
            {
                LookBackRpc(NetworkManager.ServerTime.Time);
            }
            else
            {
                StartTimeline(0f);
            }
        }

        private void ScheduleNext()
        {
            _nextLookTime = Time.time + Random.Range(_intervalSeconds.x, _intervalSeconds.y);
        }

        [Rpc(SendTo.Everyone)]
        private void LookBackRpc(double serverStartTime)
        {
            StartTimeline(Mathf.Max(0f, (float)(NetworkManager.ServerTime.Time - serverStartTime)));
        }

        private void StartTimeline(float elapsed)
        {
            _startTime = Time.time - elapsed;
            _playedCracks = 0;
        }

        // 등 뒤 가까이 보이는 산 사람을 알아챈다. 숨는 곳 안은 MonsterVision처럼 문에 가려진다.
        private void WatchBehind()
        {
            Vector3 eye = transform.position + Vector3.up * _brain.Settings.EyeHeight;
            Vector3 back = -transform.forward;
            foreach (MonsterTarget target in MonsterTarget.Active)
            {
                if (!target.IsAlive)
                {
                    continue;
                }

                float height = target.IsCrouching
                    ? _brain.Settings.CrouchTargetHeight
                    : _brain.Settings.TargetHeight;
                Vector3 point = target.Position + Vector3.up * height;
                Vector3 toTarget = point - eye;
                if (
                    toTarget.magnitude > _lookDistance
                    || Vector3.Angle(back, toTarget) > _lookHalfAngle
                    || IsBlocked(eye, point, target)
                )
                {
                    continue;
                }

                Debug.Log(
                    $"[TwistedHeadLookBack] 뒤를 돌아보다 발견: 거리 {toTarget.magnitude:0.0}m",
                    this
                );
                _brain.ReportTargetVisible(target);
                return;
            }
        }

        private bool IsBlocked(Vector3 eye, Vector3 point, MonsterTarget target)
        {
            return Physics.Linecast(
                    eye,
                    point,
                    out RaycastHit hit,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore
                )
                && !hit.transform.IsChildOf(target.transform)
                && !hit.transform.IsChildOf(transform);
        }

        // 애니메이터가 자세를 정한 뒤 목·머리를 꺼뜨리고 몸 위쪽 축으로 돌린다.
        private void TwistHead()
        {
            if (_head == null)
            {
                return;
            }

            float now = Time.time;
            float sink;
            float yaw;
            if (now < _startTime + _sinkSeconds)
            {
                sink = (now - _startTime) / _sinkSeconds;
                yaw = 0f;
            }
            else if (now < TurnOutEnd)
            {
                sink = 1f;
                yaw = SnappedYaw(now - _startTime - _sinkSeconds, false);
            }
            else if (now < HoldEnd)
            {
                sink = 1f;
                yaw = _lookAngle + Mathf.Sin(now * 47f) * 3f;
            }
            else if (now < TurnBackEnd)
            {
                sink = 1f;
                yaw = SnappedYaw(now - HoldEnd, true);
            }
            else
            {
                sink = Mathf.Clamp01((End - now) / _sinkSeconds);
                yaw = 0f;
            }

            Vector3 up = transform.up;
            Vector3 down = -up * (_sinkDepth * Mathf.SmoothStep(0f, 1f, sink));
            if (_neck != null)
            {
                _neck.position += down;
                _neck.rotation = Quaternion.AngleAxis(yaw * 0.35f, up) * _neck.rotation;
            }
            else
            {
                _head.position += down;
            }

            _head.rotation = Quaternion.AngleAxis(yaw * 0.65f, up) * _head.rotation;
        }

        // 끊김마다 짧게 돌고 멈춘다. 돌아갈 때는 같은 각도들을 거꾸로 밟는다. 끊김이 시작될 때 소리를 낸다.
        private float SnappedYaw(float time, bool back)
        {
            int count = _turnSnaps.Length + 1;
            int step = Mathf.Min(Mathf.FloorToInt(time / SnapStep), count - 1);
            float within = Mathf.Clamp01((time - step * SnapStep) / _snapSeconds);
            float from = AngleAt(step, back);
            float to = AngleAt(step + 1, back);

            // 돌아올 때는 끊김이 하나 적어 마지막 칸은 움직이지 않는다. 움직이는 칸에서만 소리를 낸다.
            int crackIndex = (back ? count : 0) + step;
            if (crackIndex >= _playedCracks && !Mathf.Approximately(from, to))
            {
                _playedCracks = crackIndex + 1;
                PlayCrack();
            }

            return Mathf.Lerp(from, to, within);
        }

        // 나갈 때 0 → 70 → 140 → 200 → 180, 돌아올 때 180 → 140 → 70 → 0 순서의 i번째 각도.
        private float AngleAt(int index, bool back)
        {
            if (!back)
            {
                if (index <= 0)
                {
                    return 0f;
                }

                return index <= _turnSnaps.Length ? _turnSnaps[index - 1] : _lookAngle;
            }

            if (index <= 0)
            {
                return _lookAngle;
            }

            int snap = _turnSnaps.Length - 1 - index;
            return snap >= 0 ? _turnSnaps[snap] : 0f;
        }

        private void PlayCrack()
        {
            if (_crackClip == null)
            {
                return;
            }

            _source.pitch = Random.Range(_crackPitch.x, _crackPitch.y);
            _source.PlayOneShot(_crackClip, _crackVolume);
        }

        private AudioSource CreateSource()
        {
            var sourceObject = new GameObject("TwistedHeadNeck");
            sourceObject.transform.SetParent(transform, false);
            sourceObject.transform.localPosition = Vector3.up * 1.9f;

            var source = sourceObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.spatialize = true;
            source.rolloffMode = AudioRolloffMode.Linear;
            // 가까이 있을 때만 섬뜩하게 들리도록 짧게 둔다(벽을 막지 않으므로 넓으면 옆방까지 들린다).
            source.minDistance = 2f;
            source.maxDistance = 12f;
            source.dopplerLevel = 0f;
            sourceObject.AddComponent<FactoryEscape.Audio.AudioVolumeBinding>();
            return source;
        }
    }
}
