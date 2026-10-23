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

        [SerializeField]
        private bool _available = true;

        [SerializeField]
        private bool _showHint = true;

        [SerializeField]
        private UnityEvent _onPressed = new UnityEvent();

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
            if (_action == null || !Input.GetKeyDown(key))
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
            TryExecute(_action, key, player, view);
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
            target._onPressed.Invoke();
            return true;
        }

        public void SetAvailable(bool available)
        {
            _available = available;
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
                if (owner != null && (!owner.IsSpawned || (owner.IsPlayerObject && !owner.IsOwner)))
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
