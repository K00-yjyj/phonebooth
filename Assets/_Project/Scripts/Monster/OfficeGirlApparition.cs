using FactoryEscape.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace FactoryEscape.Monster
{
    // 오피스녀가 있는 판에서 내 화면 앞쪽 떨어진 곳에 가짜 오피스녀가 갑자기 나타나 내 주위를 비스듬히 돌며 다가오다가,
    // 잠깐(_lookSeconds) 쳐다보면 사라진다. 끝까지 안 보면 _maxShowSeconds 뒤 사라진다.
    // 발소리는 내지 않는다. 진짜 오피스녀의 하이힐 소리는 위험을 판단하는 단서라 가짜가 흉내 내지 않는다.
    // 피어마다 자기 플레이어에게만 보이는 환각이라 네트워크로 보내지 않는다.
    // 진짜 오피스녀가 가까이 있으면 헷갈리지 않게 나오지 않는다.
    [RequireComponent(typeof(Animator), typeof(MonsterBrain))]
    public sealed class OfficeGirlApparition : MonoBehaviour
    {
        private const int SpotTries = 8;
        private const float RetrySeconds = 2f;
        private const float SameFloorHeight = 1.5f;
        private const float ChestHeight = 1.3f;

        // 이 거리 안으로는 더 다가오지 않고 옆으로만 돈다.
        private const float StopDistance = 2.5f;

        // 걷는 방향이 천천히 흔들리는 폭(도)과 빠르기, 몸을 돌리는 빠르기.
        private const float WanderAngle = 15f;
        private const float WanderRate = 0.6f;
        private const float TurnRate = 4f;
        private static readonly int _speedId = Animator.StringToHash("Speed");

        // 외형만 있는 오피스녀 모델(점프스케어용). 재질·애니메이터는 이 괴물 것으로 바꿔 입힌다.
        [SerializeField]
        private GameObject _model;

        [SerializeField, Min(1f)]
        private float _minInterval = 60f;

        [SerializeField, Min(1f)]
        private float _maxInterval = 90f;

        [SerializeField, Min(1f)]
        private float _minDistance = 8f;

        [SerializeField, Min(1f)]
        private float _maxDistance = 15f;

        // 정면에서 좌우로 이 각도 사이(화면 가장자리 쪽)에 나타난다. 쳐다보는 범위(_lookAngle)보다 바깥이어야
        // 나오자마자 사라지지 않는다.
        [SerializeField]
        private Vector2 _appearAngle = new Vector2(25f, 38f);

        // 화면 중앙에서 이 각도 안에 들어온 채로 _lookSeconds가 지나면 쳐다본 것으로 본다.
        [SerializeField, Range(1f, 40f)]
        private float _lookAngle = 20f;

        [SerializeField, Min(0f)]
        private float _lookSeconds = 0.35f;

        [SerializeField, Min(0.5f)]
        private float _maxShowSeconds = 4f;

        // 나를 향한 방향에서 옆으로 꺾어 걷는 각도 범위. 클수록 다가오지 않고 주위를 돈다.
        [SerializeField]
        private Vector2 _circleAngle = new Vector2(50f, 75f);

        // 진짜 오피스녀가 내 플레이어에게서 이 거리 안이면 나오지 않는다.
        [SerializeField, Min(0f)]
        private float _realMonsterClearance = 15f;

        private GameObject _fake;
        private Animator _fakeAnimator;
        private float _walkSpeed;
        private float _circleSide;
        private float _circleTurn;
        private float _wanderSeed;
        private float _nextAppearAt;
        private float _shownAt;
        private float _lookedFor;

        private void Start()
        {
            // 진짜 오피스녀가 순찰할 때와 같은 속도로 걷는다.
            _walkSpeed = GetComponent<MonsterBrain>().Settings.PatrolSpeed;
            ScheduleNext();
        }

        private void OnDestroy()
        {
            if (_fake != null)
            {
                Destroy(_fake);
            }
        }

        private void Update()
        {
            FirstPersonPlayerController player = LocalPlayer();
            Camera view = player != null ? player.PlayerCamera : null;
            if (view == null || player.IsDead)
            {
                Hide();
                return;
            }

            if (_fake != null && _fake.activeSelf)
            {
                WalkTowards(player.transform.position);
                UpdateShown(view);
                return;
            }

            if (Time.time < _nextAppearAt)
            {
                return;
            }

            if (
                Vector3.Distance(transform.position, player.transform.position)
                    < _realMonsterClearance
                || !TryFindSpot(player, view, out Vector3 spot)
            )
            {
                _nextAppearAt = Time.time + RetrySeconds;
                return;
            }

            Show(spot, player.transform.position);
        }

        // 나를 향한 방향에서 옆으로 꺾어 비스듬히 돌며 조금씩 다가온다. 걷는 쪽을 보고, 방향은 천천히 흔들린다.
        // 길찾기는 하지 않는다. 앞이 내비 메시 밖이면 반대쪽으로 돌고, 그래도 막히면 그 자리에 선다.
        private void WalkTowards(Vector3 playerFeet)
        {
            Transform body = _fake.transform;
            Vector3 toPlayer = Vector3.ProjectOnPlane(playerFeet - body.position, Vector3.up);
            if (toPlayer.sqrMagnitude < 0.01f)
            {
                return;
            }

            // 흔들림을 더해도 85°를 넘지 않게 해 돌면서도 조금씩은 다가온다. 가까우면 옆으로만 돈다.
            float wander = (Mathf.PerlinNoise(_wanderSeed, Time.time * WanderRate) - 0.5f) * 2f;
            float turn =
                toPlayer.magnitude > StopDistance
                    ? Mathf.Clamp(_circleTurn + wander * WanderAngle, 30f, 85f)
                    : 90f;
            float speed = 0f;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                Vector3 heading =
                    Quaternion.AngleAxis(_circleSide * turn, Vector3.up) * toPlayer.normalized;
                Vector3 next = body.position + heading * (_walkSpeed * Time.deltaTime);
                if (NavMesh.SamplePosition(next, out NavMeshHit hit, 0.3f, NavMesh.AllAreas))
                {
                    body.SetPositionAndRotation(
                        hit.position,
                        Quaternion.Slerp(
                            body.rotation,
                            Quaternion.LookRotation(heading),
                            1f - Mathf.Exp(-TurnRate * Time.deltaTime)
                        )
                    );
                    speed = _walkSpeed;
                    break;
                }

                _circleSide = -_circleSide;
            }

            if (_fakeAnimator != null)
            {
                _fakeAnimator.SetFloat(_speedId, speed);
            }
        }

        private void UpdateShown(Camera view)
        {
            Vector3 chest = _fake.transform.position + Vector3.up * ChestHeight;
            bool looking =
                Vector3.Angle(view.transform.forward, chest - view.transform.position)
                <= _lookAngle;
            _lookedFor = looking ? _lookedFor + Time.deltaTime : 0f;
            if (_lookedFor >= _lookSeconds || Time.time - _shownAt >= _maxShowSeconds)
            {
                Hide();
            }
        }

        // 화면 가장자리 쪽, 같은 층 내비 메시 위, 카메라에서 벽에 가리지 않는 자리를 찾는다.
        private bool TryFindSpot(FirstPersonPlayerController player, Camera view, out Vector3 spot)
        {
            Vector3 forward = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized;
            Vector3 feet = player.transform.position;
            for (int i = 0; i < SpotTries; i++)
            {
                float side = Random.value < 0.5f ? -1f : 1f;
                Vector3 direction =
                    Quaternion.AngleAxis(
                        side * Random.Range(_appearAngle.x, _appearAngle.y),
                        Vector3.up
                    ) * forward;
                Vector3 guess = feet + direction * Random.Range(_minDistance, _maxDistance);
                if (
                    !NavMesh.SamplePosition(guess, out NavMeshHit hit, 1.5f, NavMesh.AllAreas)
                    || Mathf.Abs(hit.position.y - feet.y) > SameFloorHeight
                )
                {
                    continue;
                }

                Vector3 viewport = view.WorldToViewportPoint(
                    hit.position + Vector3.up * ChestHeight
                );
                if (viewport.z <= 0f || viewport.x < 0.04f || viewport.x > 0.96f)
                {
                    continue;
                }

                if (
                    IsBlocked(
                        player,
                        view.transform.position,
                        hit.position + Vector3.up * ChestHeight
                    )
                )
                {
                    continue;
                }

                spot = hit.position;
                return true;
            }

            spot = default;
            return false;
        }

        // 내 플레이어 몸과 트리거는 무시하고, 그 밖에 막는 것이 있으면 가린 것으로 본다.
        private static bool IsBlocked(FirstPersonPlayerController player, Vector3 from, Vector3 to)
        {
            foreach (
                RaycastHit hit in Physics.RaycastAll(
                    from,
                    to - from,
                    Vector3.Distance(from, to),
                    ~0,
                    QueryTriggerInteraction.Ignore
                )
            )
            {
                if (!hit.collider.transform.IsChildOf(player.transform))
                {
                    return true;
                }
            }

            return false;
        }

        private void Show(Vector3 spot, Vector3 playerFeet)
        {
            if (_fake == null)
            {
                _fake = BuildFake();
                if (_fake == null)
                {
                    enabled = false;
                    return;
                }
            }

            Vector3 toPlayer = Vector3.ProjectOnPlane(playerFeet - spot, Vector3.up);
            _fake.transform.SetPositionAndRotation(spot, Quaternion.LookRotation(toPlayer));
            _fake.SetActive(true);
            _shownAt = Time.time;
            _lookedFor = 0f;
            _circleSide = Random.value < 0.5f ? -1f : 1f;
            _circleTurn = Random.Range(_circleAngle.x, _circleAngle.y);
            _wanderSeed = Random.Range(0f, 100f);
        }

        private void Hide()
        {
            if (_fake == null || !_fake.activeSelf)
            {
                return;
            }

            _fake.SetActive(false);
            ScheduleNext();
        }

        private void ScheduleNext()
        {
            _nextAppearAt = Time.time + Random.Range(_minInterval, _maxInterval);
        }

        // 꺼 둔 부모 아래에 복제해 점프스케어 연출 컴포넌트가 깨어나기 전에 지우고, 이 괴물의 외형으로 맞춘다.
        private GameObject BuildFake()
        {
            if (_model == null)
            {
                Debug.LogWarning("[OfficeGirlApparition] 모델이 없어 환영을 끕니다.", this);
                return null;
            }

            var holder = new GameObject("OfficeGirlApparitionHolder");
            holder.SetActive(false);
            GameObject fake = Instantiate(_model, holder.transform);
            fake.name = "OfficeGirlApparition";
            // 같은 프레임에 켜므로 즉시 지운다. Destroy는 프레임 끝이라 그 전에 깨어난다.
            DestroyImmediate(fake.GetComponent<JumpscareHairTendrils>());

            var source = GetComponent<Animator>();
            if (fake.TryGetComponent(out _fakeAnimator))
            {
                _fakeAnimator.runtimeAnimatorController = source.runtimeAnimatorController;
                _fakeAnimator.avatar = source.avatar;
                _fakeAnimator.applyRootMotion = false;
            }

            var sourceRenderer = GetComponentInChildren<SkinnedMeshRenderer>(true);
            foreach (
                SkinnedMeshRenderer part in fake.GetComponentsInChildren<SkinnedMeshRenderer>(true)
            )
            {
                part.sharedMaterials = sourceRenderer.sharedMaterials;
            }

            fake.SetActive(false);
            fake.transform.SetParent(null, false);
            Destroy(holder);
            return fake;
        }

        private static FirstPersonPlayerController LocalPlayer()
        {
            NetworkManager network = NetworkManager.Singleton;
            NetworkObject self =
                network != null && network.IsListening ? network.LocalClient?.PlayerObject : null;
            return self != null ? self.GetComponent<FirstPersonPlayerController>() : null;
        }
    }
}
