using FactoryEscape.Items;
using FactoryEscape.Player;
using UnityEngine;

namespace FactoryEscape.Trailer
{
    // 연출 카메라가 든 손전등. 게임 손전등 모델(FlashlightModel)을 그대로 써서 빛과 거리 밖 어둠 처리가 게임과 같다.
    // Timeline 활성화 트랙으로 이 오브젝트를 켜고 끄면 손전등도 켜지고 꺼진다. 모델은 꺼져 있을 때도 남아 있어야 한다.
    public sealed class TrailerFlashlight : MonoBehaviour
    {
        [SerializeField]
        private FlashlightModel _model;

        // 게임 세기에 곱하는 배율. 괴물이 렌즈 코앞까지 오는 컷에서 밝은 몸이 하얗게 타지 않게 낮춘다.
        // 잔량을 낮추는 방식은 게임의 배터리 부족 깜빡임이 섞여서 세기만 따로 줄인다.
        [SerializeField, Range(0f, 1f)]
        private float _brightness = 1f;

        private Light _beam;

        private void LateUpdate()
        {
            _model.Apply(true, 1f, 0f);
            if (_beam == null)
            {
                _beam = _model.GetComponentInChildren<Light>(true);
                // 점프스케어 괴물은 렌즈 코앞이라 손전등이 비추면 하얗게 탄다. 점프스케어가 자체 조명으로 비추므로 빼 둔다.
                _beam.cullingMask &= ~(1 << DeathJumpscarePresenter.ModelLayer);
            }

            _beam.intensity *= _brightness;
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
