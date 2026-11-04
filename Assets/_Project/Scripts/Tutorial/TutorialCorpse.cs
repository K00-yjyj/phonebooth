using FactoryEscape.Items;
using FactoryEscape.Player;
using FactoryEscape.UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace FactoryEscape.Tutorial
{
    // 소생 연습용으로 쓰러져 있는 동료. 재세동기 칸을 고른 채 E를 길게 누르면 재세동기를 쓰고 일어난다.
    // 게임의 시체(PlayerHealth)와 같은 문구·시간·소리를 쓴다. 튜토리얼은 이 PC 혼자 호스트이므로 판정을 여기서 바로 한다.
    public sealed class TutorialCorpse : MonoBehaviour, IInteractable
    {
        private const float ReviveHoldSeconds = 2f;
        private const float MaxReviveDistance = 2.5f;

        [SerializeField]
        private Animator _animator;

        // 첫 프레임이 누운 자세인 기상 동작. 멈춰 두었다가 살아나면 재생한다.
        [SerializeField]
        private AnimationClip _standUp;

        [SerializeField]
        private BoxCollider _body;

        [SerializeField]
        private PlayerHealthSettings _sounds;

        [SerializeField]
        private AudioSource _audio;

        private PlayableGraph _graph;
        private AnimationClipPlayable _pose;
        private float? _heldSince;
        private FirstPersonPlayerController _reviver;

        public bool Revived { get; private set; }

        public InteractionInstruction Instruction =>
            new(
                "interactionRevive",
                InteractionInputMode.Hold,
                unavailableEntry: Revived ? null : "tutorialCorpseNeedsDefibrillator"
            );

        private void Awake()
        {
            _graph = PlayableGraph.Create(name);
            _pose = AnimationClipPlayable.Create(_graph, _standUp);
            _pose.SetSpeed(0d);
            _pose.SetDuration(_standUp.length);
            AnimationPlayableOutput.Create(_graph, "Pose", _animator).SetSourcePlayable(_pose);
            _graph.Play();
        }

        private void OnDestroy()
        {
            if (_graph.IsValid())
            {
                _graph.Destroy();
            }
        }

        public bool CanInteract(FirstPersonPlayerController player)
        {
            return !Revived
                && player != null
                && !player.IsDead
                && DefibrillatorSlot() >= 0
                && Vector3.Distance(
                    _body.ClosestPoint(player.transform.position),
                    player.transform.position
                ) <= MaxReviveDistance;
        }

        public void Interact(FirstPersonPlayerController player)
        {
            if (!CanInteract(player))
            {
                return;
            }

            _heldSince = Time.time;
            _reviver = player;
            _audio.clip = _sounds.DefibrillatorUseSound;
            _audio.volume = GameSettings.Current.EffectsVolume;
            _audio.Play();
        }

        private void Update()
        {
            if (!_heldSince.HasValue)
            {
                return;
            }

            if (
                FirstPersonPlayerController.InputBlocked
                || !Instruction.IsHeld
                || !CanInteract(_reviver)
            )
            {
                _heldSince = null;
                _audio.Stop();
                return;
            }

            if (Time.time - _heldSince.Value < ReviveHoldSeconds)
            {
                return;
            }

            _heldSince = null;
            Inventories.Instance.TryTake(
                NetworkManager.Singleton.LocalClientId,
                DefibrillatorSlot(),
                out _
            );
            Revived = true;
            AudioSource.PlayClipAtPoint(
                _sounds.ReviveSound,
                _body.bounds.center,
                GameSettings.Current.EffectsVolume
            );
            _pose.SetSpeed(1d);
        }

        // 내가 고른 칸이 재세동기면 그 칸 번호, 아니면 -1.
        private static int DefibrillatorSlot()
        {
            var inventories = Inventories.Instance;
            int slot = HotbarView.SelectedSlot;
            return
                inventories != null
                && inventories.IsSpawned
                && inventories.TryGetSlot(
                    NetworkManager.Singleton.LocalClientId,
                    slot,
                    out var kind
                )
                && kind == ItemKind.Defibrillator
                ? slot
                : -1;
        }
    }
}
