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

        public int HitsToDie => _hitsToDie;
    }
}
