using System.Collections.Generic;
using FactoryEscape.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;

namespace FactoryEscape.UI
{
    // 새 키 행동의 입력·거리 판정·안내가 같은 Action을 사용한다. 실제 행동은 기능 담당자가 연결한다.
    [DisallowMultipleComponent]
    public sealed class KeyInteraction : MonoBehaviour
    {
        [SerializeField]
        private GameKeyAction _action;

        [SerializeField]
        private Transform _anchor;

        [SerializeField]
        private Collider _target;

        [SerializeField]
        private bool _requiresAim = true;

        [SerializeField, Tooltip("내 플레이어에 달린 장비용. 물체 접근 거리·차폐 판정을 생략한다.")]
        private bool _localEquipment;

        [
            SerializeField,
            Tooltip(
                "다른 플레이어 몸에 붙은 행동(팀원 밀기 등). 그 플레이어를 대상으로 고를 수 있다."
            )
        ]
        private bool _targetsOtherPlayer;

        [SerializeField]
        private bool _available = true;

        [SerializeField]
        private bool _showHint = true;

        [SerializeField]
        private UnityEvent _onPressed = new UnityEvent();

        [SerializeField, Tooltip("Hold 동안 매 프레임 실행. 게이지 증가 등 지속 동작을 연결한다.")]
        private UnityEvent _onHeld = new UnityEvent();

        [SerializeField, Tooltip("Hold를 떼거나 거리·시야·사용 조건을 벗어나면 한 번 실행한다.")]
        private UnityEvent _onReleased = new UnityEvent();

        private bool _holding;
        private int _lastHeldFrame = -1;

        private static readonly List<KeyInteraction> _active = new List<KeyInteraction>();
        private static readonly HashSet<GameKeyAction> _handled = new HashSet<GameKeyAction>();
        private static int _handledFrame = -1;

        public static IReadOnlyList<KeyInteraction> Active => _active;
        public GameKeyAction Action => _action;
        public bool ShowHint => _showHint;
        public Vector3 WorldPosition
        {
            get
            {
                if (_anchor != null)
                {
                    return _anchor.position;
                }

                return _target != null ? _target.bounds.center : transform.position;
            }
        }

        private void OnEnable()
        {
            if (_target == null)
            {
                _target = GetComponent<Collider>();
            }

            _active.Add(this);
        }

        private void OnDisable()
        {
            _active.Remove(this);
            EndHold();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            _active.Clear();
            _handled.Clear();
            _handledFrame = -1;
        }

        private void Update()
        {
            var key = GameSettings.GetKey(_action);
            // 기본 상호작용 키를 공유하면 플레이어가 월드 동작 뒤에 한 번만 전달한다.
            if (!_holding && key == GameSettings.GetKey(GameControlAction.Interact))
            {
                return;
            }

            if (_action == null || (!_holding && !Input.GetKeyDown(key)))
            {
                return;
            }

            var network = NetworkManager.Singleton;
            var playerObject = network != null ? network.LocalClient?.PlayerObject : null;
            var player =
                playerObject != null
                    ? playerObject.GetComponent<FirstPersonPlayerController>()
                    : null;
            var view = player != null ? player.GetComponentInChildren<Camera>() : null;
            if (_holding)
            {
                UpdateHold(Input.GetKey(key), player, view);
                return;
            }

            TryExecute(_action, key, player, view);
        }

        private void UpdateHold(bool held, FirstPersonPlayerController player, Camera view)
        {
            if (!held || FindTarget(_action, player, view) != this)
            {
                EndHold();
                return;
            }

            ContinueHold();
        }

        public static bool TryExecuteInteractionKey(FirstPersonPlayerController player, Camera view)
        {
            var key = GameSettings.GetKey(GameControlAction.Interact);
            foreach (var interaction in _active)
            {
                if (TryExecute(interaction.Action, key, player, view))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool TryExecute(
            GameKeyAction action,
            KeyCode key,
            FirstPersonPlayerController player,
            Camera view
        )
        {
            if (action == null || key != GameSettings.GetKey(action))
            {
                return false;
            }

            if (_handledFrame != Time.frameCount)
            {
                _handledFrame = Time.frameCount;
                _handled.Clear();
            }

            if (_handled.Contains(action))
            {
                return false;
            }

            var target = FindTarget(action, player, view);
            if (target == null)
            {
                return false;
            }

            _handled.Add(action);
            target._holding = action.Instruction.InputMode == InteractionInputMode.Hold;
            target._onPressed.Invoke();
            if (target != null && target._holding)
            {
                target.ContinueHold();
            }

            return true;
        }

        private void ContinueHold()
        {
            if (_lastHeldFrame == Time.frameCount)
            {
                return;
            }

            _lastHeldFrame = Time.frameCount;
            _onHeld.Invoke();
        }

        private void EndHold()
        {
            if (!_holding)
            {
                return;
            }

            _holding = false;
            _onReleased.Invoke();
        }

        public void SetAvailable(bool available)
        {
            _available = available;
            if (!available)
            {
                EndHold();
            }
        }

        // 첫 안내를 마친 뒤 숨겨도 행동 자체는 계속 쓸 수 있다.
        public void SetHintVisible(bool visible)
        {
            _showHint = visible;
        }

        public static KeyInteraction FindTarget(
            GameKeyAction action,
            FirstPersonPlayerController player,
            Camera view
        )
        {
            if (
                action == null
                || !action.Instruction.IsValid
                || player == null
                || player.IsDead
                || view == null
                || !view.isActiveAndEnabled
                || FirstPersonPlayerController.InputBlocked
                || Cursor.lockState != CursorLockMode.Locked
            )
            {
                return null;
            }

            var aimed = InteractionTargeting.FindAimedCollider(player, view);
            if (
                GameSettings.GetKey(action) == GameSettings.GetKey(GameControlAction.Interact)
                && player.HasInteractionTarget()
            )
            {
                return null;
            }

            KeyInteraction nearest = null;
            float bestScore = float.PositiveInfinity;
            foreach (var interaction in _active)
            {
                if (
                    interaction._action != action
                    || !interaction._available
                    || !interaction.isActiveAndEnabled
                )
                {
                    continue;
                }

                if (interaction._localEquipment)
                {
                    if (interaction.transform.IsChildOf(player.transform))
                    {
                        return interaction;
                    }

                    continue;
                }

                var collider = interaction._target;
                if (collider == null)
                {
                    continue;
                }

                var owner = interaction.GetComponentInParent<NetworkObject>();
                if (
                    owner != null
                    && (
                        !owner.IsSpawned
                        || (
                            owner.IsPlayerObject
                            && !owner.IsOwner
                            && !interaction._targetsOtherPlayer
                        )
                    )
                )
                {
                    continue;
                }

                if (
                    !InteractionTargeting.TryScore(
                        player,
                        view,
                        collider,
                        interaction.WorldPosition,
                        interaction._requiresAim ? InteractionTargeting.FocusAngle : 90f,
                        out float score
                    )
                )
                {
                    continue;
                }

                if (collider == aimed)
                {
                    return interaction;
                }

                if (score < bestScore)
                {
                    nearest = interaction;
                    bestScore = score;
                }
            }

            return nearest;
        }
    }
}
