using UnityEngine;

namespace FactoryEscape.Missions
{
    public sealed class RestartDeviceMotion : MonoBehaviour
    {
        [SerializeField]
        private RestartDevice _device;

        [SerializeField]
        private bool _pressure;

        [SerializeField]
        private Transform _firstControl;

        [SerializeField]
        private Transform _secondControl;

        [SerializeField]
        private Transform _needle;

        [SerializeField]
        private Transform _coolant;

        [SerializeField]
        private Transform _button;

        [SerializeField]
        private AudioSource _speaker;

        [SerializeField]
        private AudioClip _click;

        [SerializeField]
        private AudioClip _release;
        private Vector3 _fuseRest;
        private Vector3 _buttonRest;
        private float _first;
        private float _second;
        private int _previousSteps;
        private bool _initialized;

        private void Awake()
        {
            _fuseRest = _secondControl.localPosition;
            _buttonRest = _button.localPosition;
        }

        private void Update()
        {
            var mission = _device.Mission;
            if (!_device.IsSpawned || mission == null)
            {
                _initialized = false;
                return;
            }
            int steps = (mission.Preparations >> (_device.Side * 2)) & 3;
            float first = (steps & 1) != 0 ? 1f : 0f;
            float second = (steps & 2) != 0 ? 1f : 0f;
            if (_initialized && steps != _previousSteps)
            {
                var clip = _pressure && (_previousSteps & 1) == 0 && first > 0f ? _release : _click;
                if (clip != null)
                {
                    _speaker.PlayOneShot(clip);
                }
            }
            _first = _initialized ? Mathf.MoveTowards(_first, first, Time.deltaTime * .9f) : first;
            _second = _initialized
                ? Mathf.MoveTowards(_second, second, Time.deltaTime * .9f)
                : second;
            _initialized = true;
            _previousSteps = steps;
            _firstControl.localRotation = Quaternion.Euler(0, 0, (_pressure ? 540f : 90f) * _first);
            if (_pressure)
            {
                _secondControl.localRotation = Quaternion.Euler(0, 0, 540f * _second);
                _needle.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(-125f, 125f, _first));
                _coolant.localScale = new Vector3(1f, Mathf.Max(.001f, _second), 1f);
            }
            else
            {
                _secondControl.localPosition = _fuseRest + Vector3.back * (.08f * _second);
            }
            float travel = mission.FirstSide == _device.Side || mission.IsCompleted ? .025f : 0f;
            _button.localPosition = Vector3.MoveTowards(
                _button.localPosition,
                _buttonRest + Vector3.back * travel,
                Time.deltaTime * .3f
            );
        }
    }
}
