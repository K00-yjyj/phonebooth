using System.Collections.Generic;
using FactoryEscape.Hiding;
using FactoryEscape.Telephone;
using UnityEngine;

namespace FactoryEscape.Monster
{
    // 눈앞의 플레이어를 찾아 추격을 알린다. 벽·장애물 뒤는 보지 못한다.
    // 바로 쫓지 않고 시야 안에 머문 시간만큼 게이지를 채운다. 멀리서 잠깐 스친 플레이어는 놓친다.
    [RequireComponent(typeof(MonsterBrain))]
    public sealed class MonsterVision : MonoBehaviour
    {
        // 부스는 유리 두 겹(문·뒤)이면 충분하다. 넉넉히 잡되 끝없이 돌지 않게 막는다.
        private const int MaxSeeThroughHits = 4;
        private const float SeeThroughStep = 0.01f;
        private const float BodyHeightRatio = 0.6f;
        private const float BigEyesViewAngle = 135f;
        private const float BigEyesPeripheralNoticeMultiplier = 1.4f;
        private const float HideoutSightMultiplier = 1.5f;
        private const float EyeContactRange = 6f;
        private const float PlayerEyeContactAngle = 18f;
        private const float MonsterEyeContactAngle = 35f;

        // 충돌체마다 머티리얼을 매번 보지 않게 결과를 기억한다. 맵이 바뀌면 사라진 충돌체 키는 그냥 남는다.
        private static readonly Dictionary<Collider, bool> _seeThrough = new();

        [SerializeField]
        private MonsterSettings _settings;

        private MonsterBrain _brain;
        private bool _isBigEyes;

        // 0이면 모름, 1이면 알아챔.
        private float _awareness;

        public float Awareness => _awareness;

        // 서버 전용. 이번 프레임 시야에 보인 가장 가까운 플레이어와 거리(m). 매치 로그가 읽는다.
        public MonsterTarget Visible { get; private set; }
        public float VisibleDistance { get; private set; }

        public Vector3 EyePosition => transform.position + Vector3.up * _settings.EyeHeight;

        private void Awake()
        {
            _brain = GetComponent<MonsterBrain>();
        }

        private void OnEnable()
        {
            _isBigEyes = TryGetComponent<BigEyesHideoutPeek>(out _);
            if (_isBigEyes)
            {
                HidingSpots.HidingStarted += OnHidingStarted;
            }
        }

        private void OnDisable()
        {
            HidingSpots.HidingStarted -= OnHidingStarted;
        }

        private void OnHidingStarted(MonsterTarget target, IHidingSpot spot)
        {
            if (!_brain.isActiveAndEnabled || _brain.IsInVent)
            {
                return;
            }

            GetSightPoints(target, out Vector3 head, out Vector3 body);
            Vector3 eye = EyePosition;
            float reach = Mathf.Max(
                _settings.ViewDistanceAt(_brain.Stage) * HideoutSightMultiplier,
                target.IsFlashlightOn ? _settings.LitViewDistance : 0f
            );
            if (!IsInView(head - eye, reach) || !HasClearSight(eye, head, body, target, null))
            {
                return;
            }

            _awareness = 1f;
            _brain.ReportTargetVisible(target, spot.Root.position);
        }

        private void Update()
        {
            // 클라이언트에서는 MonsterBrain이 꺼지므로 시야 판정도 서버에서만 한다.
            if (!_brain.enabled || _brain.IsInVent)
            {
                Visible = null;
                return;
            }

            MonsterTarget seen = FindVisibleTarget(out float distance, out bool isPeripheral);
            Visible = seen;
            VisibleDistance = distance;
            if (seen == null)
            {
                _awareness = Mathf.MoveTowards(
                    _awareness,
                    0f,
                    _settings.AwarenessDecay * Time.deltaTime
                );
                return;
            }

            // 쫓는 중이면 게이지 없이 바로 반응한다. 놓친 뒤 찾는 중이면 더 빨리 알아챈다.
            // 목을 뻗는 괴물(LongNeck)은 목이 닿는 거리 안에서 보면 바로 반응한다.
            if (_brain.State == MonsterState.Chase || _brain.LungesOnSight(seen))
            {
                _awareness = 1f;
                _brain.ReportTargetVisible(seen);
                TryReportEyeContact(seen, distance);
                return;
            }

            float noticeTime = Mathf.Lerp(
                _settings.NoticeTimeNear,
                _settings.NoticeTimeFarAt(_brain.Stage),
                distance / _settings.ViewDistanceAt(_brain.Stage)
            );
            if (_brain.State == MonsterState.Search)
            {
                noticeTime *= _settings.SearchNoticeScale;
            }
            if (isPeripheral)
            {
                noticeTime *= BigEyesPeripheralNoticeMultiplier;
            }

            _awareness = Mathf.MoveTowards(_awareness, 1f, Time.deltaTime / noticeTime);
            if (_awareness >= 1f)
            {
                _brain.ReportTargetVisible(seen);
                TryReportEyeContact(seen, distance);
            }
            else if (!isPeripheral)
            {
                // Turning toward a peripheral target early would move it into the faster central view.
                _brain.ReportSuspicion(seen.Position);
            }
        }

        private void TryReportEyeContact(MonsterTarget target, float distance)
        {
            if (!_isBigEyes || distance > EyeContactRange || !_brain.CanReactToEyeContact(target))
            {
                return;
            }

            GetSightPoints(target, out Vector3 head, out _);
            Vector3 eye = EyePosition;
            Vector3 toPlayer = head - eye;
            if (
                Vector3.Angle(transform.forward, toPlayer) <= MonsterEyeContactAngle
                && Vector3.Angle(target.FlashlightForward, -toPlayer) <= PlayerEyeContactAngle
                && !IsBlocked(eye, head, target, null)
            )
            {
                _brain.ReactToEyeContact(target);
            }
        }

        public MonsterTarget FindVisibleTarget(out float nearestDistance) =>
            FindVisibleTarget(out nearestDistance, out _);

        private MonsterTarget FindVisibleTarget(out float nearestDistance, out bool isPeripheral)
        {
            Vector3 eye = EyePosition;
            MonsterTarget nearest = null;
            nearestDistance = float.MaxValue;
            isPeripheral = false;

            foreach (MonsterTarget target in MonsterTarget.Active)
            {
                if (!target.IsAlive)
                {
                    continue;
                }

                GetSightPoints(target, out Vector3 point, out Vector3 body);
                Vector3 toTarget = point - eye;
                float distance = toTarget.magnitude;
                bool lit = IsLitBy(target, toTarget, distance);
                // 캐비닛 안에서 손전등을 괴물 쪽으로 켜면 문 살 틈으로 빛이 새어 나가므로 그 캐비닛 문은 가린 것으로 치지 않는다.
                Transform leaking = lit ? CabinetHolding(target) : null;
                if (
                    distance >= nearestDistance
                    || !(IsInView(target, toTarget) || lit)
                    || !HasClearSight(eye, point, body, target, leaking)
                )
                {
                    continue;
                }

                nearest = target;
                nearestDistance = distance;
                isPeripheral =
                    _isBigEyes
                    && !lit
                    && Vector3.Angle(transform.forward, toTarget) > _settings.ViewAngle * 0.5f;
            }

            return nearest;
        }

        private void GetSightPoints(MonsterTarget target, out Vector3 head, out Vector3 body)
        {
            float height = target.IsCrouching
                ? _settings.CrouchTargetHeight
                : _settings.TargetHeight;
            head = target.Position + Vector3.up * height;
            body = target.Position + Vector3.up * (height * BodyHeightRatio);
        }

        private static bool HasClearSight(
            Vector3 eye,
            Vector3 head,
            Vector3 body,
            MonsterTarget target,
            Transform leaking
        ) => !IsBlocked(eye, head, target, leaking) || !IsBlocked(eye, body, target, leaking);

        // 손전등을 켠 플레이어는 더 멀리서도 보인다.
        private bool IsInView(MonsterTarget target, Vector3 toTarget) =>
            IsInView(
                toTarget,
                target.IsFlashlightOn
                    ? _settings.LitViewDistance
                    : _settings.ViewDistanceAt(_brain.Stage)
            );

        private bool IsInView(Vector3 toTarget, float range) =>
            toTarget.sqrMagnitude <= range * range
            && Vector3.Angle(transform.forward, toTarget)
                <= (_isBigEyes ? BigEyesViewAngle : _settings.ViewAngle) * 0.5f;

        // 플레이어의 손전등 불빛이 괴물에 닿으면 괴물 시야 밖이어도 알아챈다.
        private bool IsLitBy(MonsterTarget target, Vector3 toTarget, float distance)
        {
            return target.IsFlashlightOn
                && distance <= _settings.FlashlightReach
                && Vector3.Angle(target.FlashlightForward, -toTarget)
                    <= _settings.FlashlightAngle * 0.5f;
        }

        private static Transform CabinetHolding(MonsterTarget target)
        {
            IHidingSpot spot = HidingSpots.Holding(target);
            return spot != null ? spot.Root : null;
        }

        // 플레이어 자신의 충돌체에 맞은 것은 가린 것으로 보지 않는다.
        // 유리처럼 비쳐 보이는 충돌체는 지나서 계속 본다. 안 그러면 문 닫은 전화부스 안이 어디서도 안 보인다.
        // leaking은 손전등 빛이 새어 나가는 캐비닛으로, 그 충돌체도 지나서 본다.
        private static bool IsBlocked(
            Vector3 eye,
            Vector3 point,
            MonsterTarget target,
            Transform leaking
        )
        {
            Vector3 from = eye;
            for (int i = 0; i < MaxSeeThroughHits; i++)
            {
                if (
                    !Physics.Linecast(
                        from,
                        point,
                        out RaycastHit hit,
                        Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore
                    )
                )
                {
                    return false;
                }

                if (hit.transform.IsChildOf(target.transform))
                {
                    return false;
                }

                bool leaks = leaking != null && hit.transform.IsChildOf(leaking);
                if (!leaks && !IsSeeThrough(hit.collider))
                {
                    return true;
                }

                // 유리 안쪽에서 시작하면 그 유리에는 다시 맞지 않으므로 살짝만 넘어간다.
                from = hit.point + (point - eye).normalized * SeeThroughStep;
            }

            return true;
        }

        // 투명 머티리얼(유리)이 그려진 충돌체와, 렌더러 없이 유리 문 전체를 덮는 전화부스 문 충돌체.
        private static bool IsSeeThrough(Collider collider)
        {
            if (_seeThrough.TryGetValue(collider, out bool cached))
            {
                return cached;
            }

            bool seeThrough;
            if (collider.TryGetComponent(out Renderer renderer))
            {
                Material material = renderer.sharedMaterial;
                seeThrough =
                    material != null
                    && material.renderQueue >= (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            else
            {
                seeThrough = collider.GetComponentInParent<TelephoneBoothDoor>() != null;
            }

            _seeThrough[collider] = seeThrough;
            return seeThrough;
        }
    }
}
