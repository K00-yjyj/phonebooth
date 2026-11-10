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

        // 충돌체마다 머티리얼을 매번 보지 않게 결과를 기억한다. 맵이 바뀌면 사라진 충돌체 키는 그냥 남는다.
        private static readonly Dictionary<Collider, bool> _seeThrough = new();

        [SerializeField]
        private MonsterSettings _settings;

        private MonsterBrain _brain;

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

        private void Update()
        {
            // 클라이언트에서는 MonsterBrain이 꺼지므로 시야 판정도 서버에서만 한다.
            if (!_brain.enabled || _brain.IsInVent)
            {
                Visible = null;
                return;
            }

            MonsterTarget seen = FindVisibleTarget(out float distance);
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
            if (_brain.State == MonsterState.Chase)
            {
                _awareness = 1f;
                _brain.ReportTargetVisible(seen);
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
            _awareness = Mathf.MoveTowards(_awareness, 1f, Time.deltaTime / noticeTime);
            if (_awareness >= 1f)
            {
                _brain.ReportTargetVisible(seen);
            }
            else
            {
                _brain.ReportSuspicion(seen.Position);
            }
        }

        public MonsterTarget FindVisibleTarget(out float nearestDistance)
        {
            // 몸 쪽 지점은 머리 쪽 높이의 이 비율(서면 0.9 m, 웅크리면 0.54 m).
            const float BodyHeightRatio = 0.6f;

            Vector3 eye = transform.position + Vector3.up * _settings.EyeHeight;
            MonsterTarget nearest = null;
            nearestDistance = float.MaxValue;

            foreach (MonsterTarget target in MonsterTarget.Active)
            {
                if (!target.IsAlive)
                {
                    continue;
                }

                // 머리 쪽과 몸 쪽 중 하나라도 보이면 본 것이다. 웅크리면 둘 다 낮아져 낮은 엄폐물 뒤에 숨을 수 있다.
                float headHeight = target.IsCrouching
                    ? _settings.CrouchTargetHeight
                    : _settings.TargetHeight;
                Vector3 point = target.Position + Vector3.up * headHeight;
                Vector3 body = target.Position + Vector3.up * (headHeight * BodyHeightRatio);
                Vector3 toTarget = point - eye;
                float distance = toTarget.magnitude;
                bool lit = IsLitBy(target, toTarget, distance);
                // 캐비닛 안에서 손전등을 괴물 쪽으로 켜면 문 살 틈으로 빛이 새어 나가므로 그 캐비닛 문은 가린 것으로 치지 않는다.
                Transform leaking = lit ? CabinetHolding(target) : null;
                if (
                    distance >= nearestDistance
                    || !(IsInView(target, toTarget, distance) || lit)
                    || (
                        IsBlocked(eye, point, target, leaking)
                        && IsBlocked(eye, body, target, leaking)
                    )
                )
                {
                    continue;
                }

                nearest = target;
                nearestDistance = distance;
            }

            return nearest;
        }

        // 손전등을 켠 플레이어는 더 멀리서도 보인다.
        private bool IsInView(MonsterTarget target, Vector3 toTarget, float distance)
        {
            float viewDistance = target.IsFlashlightOn
                ? _settings.LitViewDistance
                : _settings.ViewDistanceAt(_brain.Stage);
            return distance <= viewDistance
                && Vector3.Angle(transform.forward, toTarget) <= _settings.ViewAngle * 0.5f;
        }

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
            foreach (HidingCabinet cabinet in HidingCabinet.All)
            {
                if (cabinet.IsInside(target.Position))
                {
                    return cabinet.transform;
                }
            }

            return null;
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
