using System.Collections.Generic;
using FactoryEscape.Escape;
using FactoryEscape.Telephone;
using FactoryEscape.UI;
using UnityEngine;

namespace FactoryEscape.Player
{
    // 입력과 안내가 같은 거리·시야·가림 판정으로 한 대상을 고른다.
    public sealed class InteractionTargeting
    {
        public const float ReachAllowance = 0.25f;
        public const float FocusAngle = 18f;
        private const float PickupAngle = 32f;
        private const float FloorHeight = 9f;
        private const float SurfaceTolerance = 0.02f;
        private const float CandidateScanInterval = 0.05f;
        private const float CandidateScanPadding = 0.5f;

        private static Collider[] _nearby = new Collider[32];
        private static RaycastHit[] _hits = new RaycastHit[32];
        private readonly List<(
            Collider Collider,
            Component Interactable,
            InteractionHint Hint
        )> _candidates = new();
        private Camera _candidateView;
        private Vector3 _candidateOrigin;
        private float _nextCandidateScan;

        internal Collider FindTarget(FirstPersonPlayerController player, Camera view)
        {
            var aimed = FindAimedCollider(player, view);
            var aimedButton = aimed != null ? aimed.GetComponentInParent<ElevatorButton>() : null;
            if (IsCurrentFloorButton(aimedButton, player))
            {
                return null;
            }

            // 정확히 조준한 대상과 벽 가림은 현재 프레임에서 판정한다.
            var direct =
                aimed != null ? aimed.GetComponentInParent<IInteractable>() as Component : null;
            if (
                direct != null
                && TryScoreCandidate(
                    player,
                    view,
                    aimed,
                    direct,
                    direct.GetComponent<InteractionHint>(),
                    out _
                )
            )
            {
                return aimed;
            }

            RefreshCandidates(player, view);
            Collider selected = null;
            float bestScore = float.PositiveInfinity;
            foreach (var candidate in _candidates)
            {
                var target = candidate.Collider;
                if (
                    target == null
                    || target == aimed
                    || !TryScoreCandidate(
                        player,
                        view,
                        target,
                        candidate.Interactable,
                        candidate.Hint,
                        out float score
                    )
                )
                {
                    continue;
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

        private void RefreshCandidates(FirstPersonPlayerController player, Camera view)
        {
            Vector3 origin = view.transform.position;
            float now = Time.unscaledTime;
            if (
                _candidateView == view
                && now < _nextCandidateScan
                && (origin - _candidateOrigin).sqrMagnitude
                    < CandidateScanPadding * CandidateScanPadding
            )
            {
                return;
            }

            _candidateView = view;
            _candidateOrigin = origin;
            _nextCandidateScan = now + CandidateScanInterval;
            _candidates.Clear();
            int count;
            while (
                (
                    count = Physics.OverlapSphereNonAlloc(
                        origin,
                        player.InteractionDistance + CandidateScanPadding,
                        _nearby,
                        ~0,
                        QueryTriggerInteraction.Collide
                    )
                ) == _nearby.Length
            )
            {
                System.Array.Resize(ref _nearby, _nearby.Length * 2);
            }

            for (int i = 0; i < count; i++)
            {
                var target = _nearby[i];
                if (target.transform.IsChildOf(player.transform))
                {
                    continue;
                }
                if (target.GetComponentInParent<IInteractable>() is Component interactable)
                {
                    _candidates.Add(
                        (target, interactable, interactable.GetComponent<InteractionHint>())
                    );
                }
            }
        }

        private static bool TryScoreCandidate(
            FirstPersonPlayerController player,
            Camera view,
            Collider target,
            Component component,
            InteractionHint hint,
            out float score
        )
        {
            score = float.PositiveInfinity;
            if (
                component == null
                || (component is Behaviour behaviour && !behaviour.isActiveAndEnabled)
            )
            {
                return false;
            }

            var interactable = (IInteractable)component;
            var instruction = interactable.Instruction;
            if (
                !instruction.IsValid
                || (
                    !interactable.CanInteract(player)
                    && string.IsNullOrWhiteSpace(instruction.UnavailableEntry)
                )
                || IsCurrentFloorButton(interactable as ElevatorButton, player)
            )
            {
                return false;
            }

            // 부스 벽과 지붕은 전화기 본체의 안내 후보로 쓰지 않는다.
            if (interactable is TelephoneBooth booth && target.gameObject != booth.gameObject)
            {
                return false;
            }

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

            Vector3 anchor = hint != null ? hint.GetWorldPosition(target) : target.bounds.center;
            return TryScore(player, view, target, anchor, angle, out score);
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
