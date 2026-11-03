using UnityEngine;

namespace FactoryEscape.Player
{
    // 괴물에게 맞았을 때의 규칙. 조정은 에셋에서 한다.
    [CreateAssetMenu(
        menuName = "FactoryEscape/Player Health Settings",
        fileName = "PlayerHealthSettings"
    )]
    public sealed class PlayerHealthSettings : ScriptableObject
    {
        [SerializeField]
        private int _hitsToDie = 2;

        // 괴물에게 맞는 순간 플레이어 위치에서 나는 소리. 피격 횟수를 동기화받는 모든 피어에서 난다.
        [SerializeField]
        private AudioClip _hitSound;

        // 재세동기를 시체에 대고 누르는 동안 누르는 사람에게 나는 소리(S15P31E107-432).
        [SerializeField]
        private AudioClip _defibrillatorUseSound;

        // 재세동기로 부활하는 순간 일어난 자리에서 모든 피어에 나는 소리.
        [SerializeField]
        private AudioClip _reviveSound;

        public int HitsToDie => _hitsToDie;
        public AudioClip HitSound => _hitSound;
        public AudioClip DefibrillatorUseSound => _defibrillatorUseSound;
        public AudioClip ReviveSound => _reviveSound;
    }
}
