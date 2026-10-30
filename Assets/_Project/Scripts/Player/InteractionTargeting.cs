using FactoryEscape.Escape;
using FactoryEscape.Telephone;
using FactoryEscape.UI;
using UnityEngine;

namespace FactoryEscape.Player
{
    // 입력과 안내가 같은 거리·시야·가림 판정으로 한 대상을 고른다.
    public static class InteractionTargeting
    {
        public const float ReachAllowance = 0.25f;
        public const float FocusAngle = 18f;
        private const float PickupAngle = 32f;
        private const float FloorHeight = 9f;
        private const float SurfaceTolerance = 0.02f;

        private static Collider[] _nearby = new Collider[32];
        private static RaycastHit[] _hits = new RaycastHit[32];

        public static Collider FindTarget(FirstPersonPlayerController player, Camera view)
        {
            var aimed = FindAimedCollider(player, view);
            var aimedButton = aimed != null ? aimed.GetComponentInParent<ElevatorButton>() : null;
            if (IsCurrentFloorButton(aimedButton, player))
            {
                return null;
            }

            int count;
            while (
                (
                    count = Physics.OverlapSphereNonAlloc(
                        view.transform.position,
                        player.InteractionDistance,
                        _nearby,
                        ~0,
                        QueryTriggerInteraction.Collide
                    )
                ) == _nearby.Length
            )
            {
                System.Array.Resize(ref _nearby, _nearby.Length * 2);
            }

            Collider selected = null;
            float bestScore = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var target = _nearby[i];
                var interactable = target.GetComponentInParent<IInteractable>();
                if (
                    interactable == null
                    || !interactable.Instruction.IsValid
                    || (interactable is Behaviour behaviour && !behaviour.isActiveAndEnabled)
                    || (
                        !interactable.CanInteract(player)
                        && string.IsNullOrWhiteSpace(interactable.Instruction.UnavailableEntry)
                    )
                    || IsCurrentFloorButton(interactable as ElevatorButton, player)
                )
                {
                    continue;
                }

                // 부스 벽과 지붕은 전화기 본체의 안내 후보로 쓰지 않는다.
                if (interactable is TelephoneBooth booth && target.gameObject != booth.gameObject)
                {
                    continue;
                }

                var hint = (interactable as Component)?.GetComponent<InteractionHint>();
                float angle = PickupAngle;
                if (interactable is TelephoneBooth || (hint != null && !hint.RequiresAim))
                {
                    angle = 90f;
                }

                if (interactable is ElevatorButton button)
                {
                    angle = button.name == "CallButton" ? 90f : FocusAngle;
                }
                else if (hint != null && hint.RequiresAim)
                {
                    angle = FocusAngle;
                }

                Vector3 anchor =
                    hint != null ? hint.GetWorldPosition(target) : target.bounds.center;
                if (!TryScore(player, view, target, anchor, angle, out float score))
                {
                    continue;
                }

                if (target == aimed)
                {
                    return target;
                }

                if (
                    score < bestScore
                    || (score == bestScore && target.GetInstanceID() < selected.GetInstanceID())
                )
                {
                    selected = target;
                    bestScore = score;
                }
            }

            return selected;
        }

        private static bool IsCurrentFloorButton(
            ElevatorButton button,
            FirstPersonPlayerController player
        ) =>
            button != null
            && button.name != "CallButton"
            && button.Floor == Mathf.FloorToInt((player.transform.position.y + 0.5f) / FloorHeight);

        public static Collider FindAimedCollider(FirstPersonPlayerController player, Camera view)
        {
            int count = Cast(
                view.transform.position,
                view.transform.forward,
                player.InteractionDistance,
                QueryTriggerInteraction.Collide
            );
            Collider nearest = null;
            float distance = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = _hits[i];
                var collider = hit.collider;
                if (
                    collider.transform.IsChildOf(player.transform)
                    || (
                        collider.isTrigger
                        && collider.GetComponentInParent<IInteractable>() == null
                        && collider.GetComponentInParent<KeyInteraction>() == null
                    )
                )
                {
                    continue;
                }

                if (hit.distance < distance)
                {
                    nearest = collider;
                    distance = hit.distance;
                }
            }

            return nearest;
        }

        public static bool TryScore(
            FirstPersonPlayerController player,
            Camera view,
            Collider target,
            Vector3 anchor,
            float aimAngle,
            out float score
        )
        {
            score = float.PositiveInfinity;
            if (!CanReach(player, view.transform.position, target, out float distance))
            {
                return false;
            }
            Vector3 viewport = view.WorldToViewportPoint(anchor);
            float angle = Vector3.Angle(
                view.transform.forward,
                target.bounds.center - view.transform.position
            );
            if (
                viewport.z <= 0f
                || viewport.x < 0f
                || viewport.x > 1f
                || viewport.y < 0f
                || viewport.y > 1f
                || angle > aimAngle
            )
            {
                return false;
            }
            score = angle / 90f + distance * 0.02f;
            return true;
        }

        // Server checks cannot depend on a client's local phone-focus camera rotation.
        public static bool CanReach(
            FirstPersonPlayerController player,
            Vector3 eye,
            Collider target,
            out float distance
        )
        {
            distance = float.PositiveInfinity;
            if (
                target == null
                || !target.enabled
                || !target.gameObject.activeInHierarchy
                || target.transform.IsChildOf(player.transform)
            )
            {
                return false;
            }

            Vector3 surface = target.ClosestPoint(eye);
            distance = Vector3.Distance(eye, surface);
            if (distance > player.InteractionDistance)
            {
                return false;
            }

            // 가장 가까운 표면까지만 검사한다. 아이템 트리거나 내 몸은 시야를 막지 않는다.
            int count = Cast(eye, surface - eye, distance, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = _hits[i];
                if (
                    hit.collider != target
                    && !hit.collider.transform.IsChildOf(player.transform)
                    && hit.distance < distance - SurfaceTolerance
                )
                {
                    return false;
                }
            }

            return true;
        }

        private static int Cast(
            Vector3 origin,
            Vector3 direction,
            float distance,
            QueryTriggerInteraction triggers
        )
        {
            int count;
            while (
                (count = Physics.RaycastNonAlloc(origin, direction, _hits, distance, ~0, triggers))
                == _hits.Length
            )
            {
                System.Array.Resize(ref _hits, _hits.Length * 2);
            }

            return count;
        }
    }
}
