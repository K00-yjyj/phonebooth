using UnityEngine;

namespace FactoryEscape.Monster
{
    // 눈앞의 플레이어를 찾아 추격을 알린다. 벽·장애물 뒤는 보지 못한다.
    [RequireComponent(typeof(MonsterBrain))]
    public sealed class MonsterVision : MonoBehaviour
    {
        [SerializeField]
        private MonsterSettings _settings;

        private MonsterBrain _brain;

        private void Awake()
        {
            _brain = GetComponent<MonsterBrain>();
        }

        private void Update()
        {
            // 클라이언트에서는 MonsterBrain이 꺼지므로 시야 판정도 서버에서만 한다.
            if (!_brain.enabled || _brain.IsInVent)
            {
                return;
            }

            MonsterTarget seen = FindVisibleTarget();
            if (seen != null)
            {
                _brain.ReportTargetVisible(seen);
            }
        }

        public MonsterTarget FindVisibleTarget()
        {
            Vector3 eye = transform.position + Vector3.up * _settings.EyeHeight;
            MonsterTarget nearest = null;
            float nearestDistance = float.MaxValue;

            foreach (MonsterTarget target in MonsterTarget.Active)
            {
                if (!target.IsAlive)
                {
                    continue;
                }

                Vector3 point = target.Position + Vector3.up * _settings.TargetHeight;
                Vector3 toTarget = point - eye;
                float distance = toTarget.magnitude;
                if (
                    distance > _settings.ViewDistance
                    || distance >= nearestDistance
                    || Vector3.Angle(transform.forward, toTarget) > _settings.ViewAngle * 0.5f
                    || IsBlocked(eye, point, target)
                )
                {
                    continue;
                }

                nearest = target;
                nearestDistance = distance;
            }

            return nearest;
        }

        // 플레이어 자신의 충돌체에 맞은 것은 가린 것으로 보지 않는다.
        private static bool IsBlocked(Vector3 eye, Vector3 point, MonsterTarget target)
        {
            return Physics.Linecast(
                    eye,
                    point,
                    out RaycastHit hit,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore
                ) && !hit.transform.IsChildOf(target.transform);
        }
    }
}
