using FactoryEscape.Items;
using UnityEngine;

namespace FactoryEscape.Trailer
{
    // 연출 카메라가 든 손전등. 게임 손전등 모델(FlashlightModel)을 그대로 써서 빛과 거리 밖 어둠 처리가 게임과 같다.
    // Timeline 활성화 트랙으로 이 오브젝트를 켜고 끄면 손전등도 켜지고 꺼진다. 모델은 꺼져 있을 때도 남아 있어야 한다.
    public sealed class TrailerFlashlight : MonoBehaviour
    {
        [SerializeField]
        private FlashlightModel _model;

        private void LateUpdate()
        {
            _model.Apply(true, 1f, 0f);
        }

        private void OnDisable()
        {
            if (_model != null)
            {
                _model.Apply(false, 1f, 0f);
            }
        }
    }
}
