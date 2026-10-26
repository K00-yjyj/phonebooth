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

        public int HitsToDie => _hitsToDie;
        public AudioClip HitSound => _hitSound;
    }
}
