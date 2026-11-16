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

        // 게임 세기에 곱하는 배율. 괴물이 렌즈 코앞까지 오는 컷에서 밝은 몸이 하얗게 타지 않게 낮춘다.
        // 잔량을 낮추는 방식은 게임의 배터리 부족 깜빡임이 섞여서 세기만 따로 줄인다.
        [SerializeField, Range(0f, 1f)]
        private float _brightness = 1f;

        // 0보다 크면 이 세기로 고정한다(Brightness 무시). 게임 손전등은 비친 곳이 가까우면 세기를 낮춰서,
        // 괴물이 다가오는 컷에서는 괴물이 가까워질수록 복도 전체가 어두워진다.
        [SerializeField, Min(0f)]
        private float _fixedIntensity;

        private Light _beam;

        private void LateUpdate()
        {
            _model.Apply(true, 1f, 0f);
            if (_beam == null)
            {
                _beam = _model.GetComponentInChildren<Light>(true);
            }

            _beam.intensity =
                _fixedIntensity > 0f ? _fixedIntensity : _beam.intensity * _brightness;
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
