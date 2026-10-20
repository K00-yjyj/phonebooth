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

        // 마지막으로 맞은 뒤 이 시간 동안 더 맞지 않으면 다친 상태가 풀린다.
        [SerializeField]
        private float _recoverDelay = 30f;

        public int HitsToDie => _hitsToDie;
        public float RecoverDelay => _recoverDelay;
    }
}
