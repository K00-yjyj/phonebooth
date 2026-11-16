using UnityEngine;

namespace FactoryEscape.Trailer
{
    // 손전등 깜빡임과 마지막 암전. 시각은 컷이 켜진 순간부터 잰 초다.
    // 손전등(TrailerFlashlight)은 꺼진 구간에서 끄고, 암전 시각부터는 검은 화면을 덮는다.
    // 점프스케어 컷은 암전 시각을 점프스케어 시작 직후로 둔다(점프스케어 Canvas가 암전보다 위다).
    public sealed class TrailerBlink : MonoBehaviour
    {
        // 비우면 손전등 없는 컷(캐비닛 안 등)이다.
        [SerializeField]
        private GameObject _flashlight;

        // x~y초 동안 손전등을 끈다.
        [SerializeField]
        private Vector2[] _flashlightOff;

        // 0이면 암전하지 않는다.
        [SerializeField, Min(0f)]
        private float _blackoutAt;

        // 켜면 암전 뒤에도 손전등을 끄지 않는다. 점프스케어 동안에도 손전등 빛이 복도를 비춘다.
        [SerializeField]
        private bool _flashlightThroughBlackout;

        [SerializeField]
        private GameObject _blackout;

        private float _enabledAt;

        private void OnEnable()
        {
            _enabledAt = Time.time;
            _blackout.SetActive(false);
        }

        private void Update()
        {
            float elapsed = Time.time - _enabledAt;
            bool lit = true;
            foreach (var off in _flashlightOff)
            {
                if (elapsed >= off.x && elapsed < off.y)
                {
                    lit = false;
                }
            }

            bool blackout = _blackoutAt > 0f && elapsed >= _blackoutAt;
            // 점프스케어(DeathJumpscarePresenter)가 맨 위에서 화면을 덮는 동안 암전을 그 아래에 깔아 두면,
            // 점프스케어가 끝나고 걷힐 때 복도 대신 검은 화면이 나온다. 손전등은 같이 끈다.
            // 렌즈 코앞까지 오는 점프스케어 괴물을 비추면 하얗게 타고, 점프스케어는 자체 조명을 쓴다.
            if (_flashlight != null)
            {
                _flashlight.SetActive(lit && (!blackout || _flashlightThroughBlackout));
            }

            _blackout.SetActive(blackout);
        }

        private void OnDisable()
        {
            _blackout.SetActive(false);
        }
    }
}
