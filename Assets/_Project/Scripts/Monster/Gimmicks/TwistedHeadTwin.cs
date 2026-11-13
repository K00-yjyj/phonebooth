using FactoryEscape.Hiding;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace FactoryEscape.Monster
{
    // TwistedHead에서 갈라져 나온 정찰 쌍둥이(S15P31E107-590). 공격하지 않는다.
    // 본체와 떨어진 방으로 가서 살피다가, 앞에 사람이 보이면 소리를 질러 본체를 그 자리로 부른다.
    // 정해진 시간이 지나거나 본체가 추격을 시작하면 본체에게 돌아가 합쳐진다(합치기는 본체 TwistedHeadSplit이 한다).
    // 괴물 AI(MonsterBrain)를 쓰지 않는 작은 전용 AI다. 그래서 "괴물은 한 마리"를 전제로 괴물을 찾는 기능
    // (매치 로그·관전·추격 음악 등)에는 잡히지 않는다. 판정·이동은 서버, 소리·크기는 모든 피어.
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class TwistedHeadTwin : NetworkBehaviour
    {
        private static readonly int _speedId = Animator.StringToHash("Speed");

        [SerializeField]
        private float _scale = 0.8f;

        [SerializeField]
        private float _moveSpeed = 3.2f;

        // 살필 방을 고르는 본체와의 거리(m) 범위.
        [SerializeField]
        private Vector2 _scoutDistance = new Vector2(15f, 30f);

        [SerializeField]
        private float _viewDistance = 12f;

        [SerializeField]
        private float _viewHalfAngle = 60f;

        // 같은 사람을 계속 외치지 않게 한 번 외친 뒤 쉬는 시간(초).
        [SerializeField]
        private float _shriekCooldown = 4f;

        // 본체에 이만큼 가까워지면 합쳐진다. 길이 막혀 못 오면 이 시간 뒤 그 자리에서 합쳐진다.
        [SerializeField]
        private float _mergeDistance = 1.6f;

        [SerializeField]
        private float _returnTimeout = 8f;

        [SerializeField]
        private AudioClip _shriekClip;

        // 긴 원본 소리에서 외칠 때 쓰는 구간(시작 초, 길이 초).
        [SerializeField]
        private Vector2 _shriekSegment = new Vector2(0f, 2.2f);

        [SerializeField]
        private float _shriekVolume = 1f;

        private NavMeshAgent _agent;
        private Animator _animator;
        private AudioSource _source;
        private float _stopSoundTime = -1f;

        // 서버 전용.
        private MonsterBrain _owner;
        private TwistedHeadSplit _split;
        private float _scoutEnd;
        private float _returnStart = -1f;
        private float _nextShriek;
        private float _nextLookAround;
        private bool _merged;

        public bool IsReturning => _returnStart >= 0f;

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _animator = GetComponentInChildren<Animator>();
            _source = CreateSource();
            transform.localScale = Vector3.one * _scale;
        }

        public override void OnNetworkSpawn()
        {
            transform.localScale = Vector3.one * _scale;
            // 클라이언트는 서버가 보낸 위치를 그대로 쓴다.
            _agent.enabled = IsServer;
        }

        // 서버가 소환 직후 부른다.
        public void Begin(MonsterBrain owner, TwistedHeadSplit split, float scoutSeconds)
        {
            _owner = owner;
            _split = split;
            _scoutEnd = Time.time + scoutSeconds;
            _agent.speed = _moveSpeed;
            GoTo(PickScoutPoint());
        }

        // 서버. 본체가 추격을 시작하면 바로 돌아오게 한다.
        public void Recall()
        {
            if (!IsReturning)
            {
                _returnStart = Time.time;
            }
        }

        private void Update()
        {
            if (_stopSoundTime >= 0f && Time.time >= _stopSoundTime)
            {
                _stopSoundTime = -1f;
                _source.Stop();
            }

            if (!IsServer || _owner == null || _merged)
            {
                return;
            }

            if (_animator != null)
            {
                _animator.SetFloat(_speedId, _agent.velocity.magnitude);
            }
            if (!IsReturning)
            {
                Scout();
                return;
            }

            ReturnToOwner();
        }

        private void Scout()
        {
            if (Time.time >= _scoutEnd)
            {
                Recall();
                return;
            }

            // 도착하면 제자리에서 둘러본다.
            if (
                !_agent.pathPending
                && _agent.remainingDistance <= 0.5f
                && Time.time >= _nextLookAround
            )
            {
                _nextLookAround = Time.time + 1.5f;
                transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            }

            if (Time.time < _nextShriek)
            {
                return;
            }

            MonsterTarget seen = FindVisibleTarget();
            if (seen == null)
            {
                return;
            }

            _nextShriek = Time.time + _shriekCooldown;
            Debug.Log(
                $"[TwistedHeadTwin] 정찰 쌍둥이가 사람을 발견해 본체를 부름: 거리 "
                    + $"{Vector3.Distance(transform.position, seen.Position):0.0}m",
                this
            );
            ShriekRpc();
            _owner.HearNoise(seen.Position);
        }

        private void ReturnToOwner()
        {
            Vector3 home = _owner.transform.position;
            Vector3 offset = home - transform.position;
            offset.y = 0f;
            bool arrived = offset.magnitude <= _mergeDistance;
            if (arrived || Time.time - _returnStart >= _returnTimeout)
            {
                _merged = true;
                _split.MergeTwin(this);
                return;
            }

            if (!_agent.pathPending && (_agent.destination - home).sqrMagnitude > 1f)
            {
                GoTo(home);
            }
        }

        private void GoTo(Vector3 destination)
        {
            if (_agent.isOnNavMesh)
            {
                _agent.SetDestination(destination);
            }
        }

        // 본체와 15~30 m 떨어진 같은 층 순찰 지점 중 길이 이어진 곳. 없으면 본체에서 먼 쪽 아무 걸을 수 있는 곳.
        private Vector3 PickScoutPoint()
        {
            Vector3 from = _owner.transform.position;
            int floor = _owner.Settings.FloorOf(from);
            var path = new NavMeshPath();
            int seen = 0;
            Vector3 chosen = from;
            foreach (MonsterWaypoint waypoint in MonsterWaypoint.Active)
            {
                float distance = Vector3.Distance(from, waypoint.Position);
                if (
                    distance < _scoutDistance.x
                    || distance > _scoutDistance.y
                    || _owner.Settings.FloorOf(waypoint.Position) != floor
                    || !NavMesh.CalculatePath(
                        transform.position,
                        waypoint.Position,
                        NavMesh.AllAreas,
                        path
                    )
                    || path.status != NavMeshPathStatus.PathComplete
                )
                {
                    continue;
                }

                // 후보 중 하나를 고르게 뽑는다(저수지 표본).
                seen++;
                if (Random.Range(0, seen) == 0)
                {
                    chosen = waypoint.Position;
                }
            }

            if (seen > 0)
            {
                return chosen;
            }

            Vector3 away = from + Random.insideUnitSphere * _scoutDistance.x;
            return NavMesh.SamplePosition(away, out NavMeshHit hit, 5f, NavMesh.AllAreas)
                ? hit.position
                : from;
        }

        // 앞쪽에서 벽에 가리지 않고 보이는 산 사람. 문 닫힌 숨는 곳 안은 보지 않는다.
        private MonsterTarget FindVisibleTarget()
        {
            Vector3 eye = transform.position + Vector3.up * (_owner.Settings.EyeHeight * _scale);
            foreach (MonsterTarget target in MonsterTarget.Active)
            {
                if (!target.IsAlive)
                {
                    continue;
                }

                IHidingSpot spot = HidingSpots.Holding(target.Position);
                if (spot != null && !spot.IsOpen)
                {
                    continue;
                }

                Vector3 point = target.Position + Vector3.up * _owner.Settings.TargetHeight;
                Vector3 toTarget = point - eye;
                if (
                    toTarget.magnitude > _viewDistance
                    || Vector3.Angle(transform.forward, toTarget) > _viewHalfAngle
                )
                {
                    continue;
                }

                bool blocked =
                    Physics.Linecast(
                        eye,
                        point,
                        out RaycastHit hit,
                        Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore
                    )
                    && !hit.transform.IsChildOf(target.transform)
                    && !hit.transform.IsChildOf(transform);
                if (!blocked)
                {
                    return target;
                }
            }

            return null;
        }

        [Rpc(SendTo.Everyone)]
        private void ShriekRpc()
        {
            if (_shriekClip == null)
            {
                return;
            }

            _source.clip = _shriekClip;
            _source.volume = _shriekVolume;
            _source.pitch = Random.Range(1.05f, 1.2f);
            _source.time = Mathf.Min(_shriekSegment.x, _shriekClip.length - 0.01f);
            _source.Play();
            _stopSoundTime = Time.time + _shriekSegment.y;
        }

        private AudioSource CreateSource()
        {
            var sourceObject = new GameObject("TwistedHeadTwinVoice");
            sourceObject.transform.SetParent(transform, false);
            sourceObject.transform.localPosition = Vector3.up * 1.6f;

            var source = sourceObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.spatialize = true;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 3f;
            source.maxDistance = 45f;
            source.dopplerLevel = 0f;
            sourceObject.AddComponent<FactoryEscape.Audio.AudioVolumeBinding>();
            return source;
        }
    }
}
