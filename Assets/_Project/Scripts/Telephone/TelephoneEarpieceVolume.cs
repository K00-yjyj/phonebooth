using FactoryEscape.UI;
using UnityEngine;

namespace FactoryEscape.Telephone
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class TelephoneEarpieceVolume : MonoBehaviour
    {
        [SerializeField, Min(0f)]
        private float _gain = 1.6f;

        private AudioSource _source;

        private void Awake()
        {
            _source = GetComponent<AudioSource>();
        }

        private void OnEnable()
        {
            GameSettings.Changed += ApplyVolume;
            ApplyVolume();
        }

        private void OnDisable()
        {
            GameSettings.Changed -= ApplyVolume;
        }

        private void ApplyVolume()
        {
            _source.volume = Mathf.Clamp01(GameSettings.Current.EffectsVolume * _gain);
        }
    }
}
