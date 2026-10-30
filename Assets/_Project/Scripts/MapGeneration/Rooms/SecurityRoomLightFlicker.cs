using UnityEngine;

namespace FactoryEscape.MapGeneration.Rooms
{
    /// <summary>
    /// 보안 통제실의 비상등을 시각적으로만 불규칙 점멸시킵니다.
    /// 게임플레이 상태나 네트워크 로직에는 관여하지 않습니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SecurityRoomLightFlicker : MonoBehaviour
    {
        [SerializeField]
        private Light _targetLight;

        [SerializeField, Min(0.02f)]
        private float _minimumInterval = 0.08f;

        [SerializeField, Min(0.02f)]
        private float _maximumInterval = 0.45f;

        [SerializeField, Range(0f, 1f)]
        private float _offChance = 0.3f;

        [SerializeField, Min(0f)]
        private float _dimIntensity = 0.3f;

        [SerializeField, Min(0f)]
        private float _brightIntensity = 2.4f;

        private float _nextChangeTime;

        private void Awake()
        {
            if (_targetLight == null)
            {
                _targetLight = GetComponent<Light>();
            }
        }

        private void OnEnable()
        {
            ScheduleNextChange();
        }

        private void Update()
        {
            if (_targetLight == null || Time.time < _nextChangeTime)
            {
                return;
            }

            _targetLight.intensity =
                Random.value < _offChance
                    ? _dimIntensity
                    : Random.Range(_brightIntensity * 0.65f, _brightIntensity);

            ScheduleNextChange();
        }

        private void ScheduleNextChange()
        {
            _nextChangeTime = Time.time + Random.Range(_minimumInterval, _maximumInterval);
        }
    }
}
