using FactoryEscape.Monster;
using UnityEngine;

namespace FactoryEscape.Telephone
{
    [RequireComponent(typeof(AudioSource), typeof(AudioLowPassFilter))]
    public sealed class TelephoneBellAcoustics : MonoBehaviour
    {
        [SerializeField]
        private MonsterSettings _monsterSettings;

        [SerializeField, Range(10f, 22000f)]
        private float _adjacentFloorCutoff = 700f;

        private AudioSource _bell;
        private AudioLowPassFilter _lowPass;
        private AudioListener _listener;
        private float _nextListenerSearch;

        private void Awake()
        {
            _bell = GetComponent<AudioSource>();
            _lowPass = GetComponent<AudioLowPassFilter>();
            _lowPass.enabled = false;
        }

        private void LateUpdate()
        {
            if (_listener == null || !_listener.isActiveAndEnabled)
            {
                _bell.mute = true;
                if (Time.unscaledTime < _nextListenerSearch)
                {
                    return;
                }

                _nextListenerSearch = Time.unscaledTime + 1f;
                _listener = null;
                foreach (var listener in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
                {
                    if (listener.isActiveAndEnabled)
                    {
                        _listener = listener;
                        break;
                    }
                }

                if (_listener == null)
                {
                    return;
                }
            }

            int floorGap = Mathf.Abs(
                _monsterSettings.FloorOf(transform.position)
                    - _monsterSettings.FloorOf(_listener.transform.position)
            );
            _bell.mute = floorGap >= 2;
            _lowPass.cutoffFrequency = _adjacentFloorCutoff;
            _lowPass.enabled = floorGap == 1;
        }

        private void OnDisable()
        {
            if (_bell != null)
            {
                _bell.mute = false;
            }
            if (_lowPass != null)
            {
                _lowPass.enabled = false;
            }
        }
    }
}
