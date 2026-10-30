using FactoryEscape.Missions;
using Unity.Netcode;
using UnityEngine;

namespace FactoryEscape.Telephone
{
    public sealed class TelephoneRepairVisual : MonoBehaviour
    {
        [SerializeField]
        private TelephoneBooth _booth;

        [SerializeField]
        private Transform _signPivot;

        [SerializeField]
        private Renderer[] _signSurfaces;

        [SerializeField]
        private Light[] _signLights;

        [SerializeField]
        private Renderer _screen;

        private MaterialPropertyBlock _block;
        private Color[] _baseColors;
        private Color[] _emissions;
        private int[] _colorProperties;
        private int[] _emissionProperties;
        private Color _screenColor;
        private Color _screenEmission;
        private Quaternion _restRotation;
        private float _damage;
        private bool _initialized;

        private void Awake()
        {
            _block = new MaterialPropertyBlock();
            _restRotation = _signPivot.localRotation;
            _baseColors = new Color[_signSurfaces.Length];
            _emissions = new Color[_signSurfaces.Length];
            _colorProperties = new int[_signSurfaces.Length];
            _emissionProperties = new int[_signSurfaces.Length];
            for (int i = 0; i < _signSurfaces.Length; i++)
            {
                var material = _signSurfaces[i].sharedMaterial;
                _colorProperties[i] = Shader.PropertyToID(
                    material.HasProperty("baseColorFactor") ? "baseColorFactor" : "_BaseColor"
                );
                _emissionProperties[i] = Shader.PropertyToID(
                    material.HasProperty("emissiveFactor") ? "emissiveFactor" : "_EmissionColor"
                );
                _baseColors[i] = material.GetColor(_colorProperties[i]);
                _emissions[i] = material.GetColor(_emissionProperties[i]);
            }
            _screenColor = _screen.sharedMaterial.GetColor("_BaseColor");
            _screenEmission = _screen.sharedMaterial.GetColor("_EmissionColor");
        }

        private void Update()
        {
            var mission = TelephoneLineMission.ForBooth(_booth);
            bool broken = mission != null && !mission.IsCompleted;
            if (!_initialized && mission != null)
            {
                _damage = broken ? 1f : 0f;
                _initialized = true;
            }
            _damage = Mathf.MoveTowards(_damage, broken ? 1f : 0f, Time.deltaTime / 0.85f);
            double time =
                NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening
                    ? NetworkManager.Singleton.ServerTime.Time
                    : Time.timeAsDouble;
            float sway =
                Mathf.Sin((float)time * 3.1f) * 1.2f + Mathf.Sin((float)time * 5.3f) * 0.3f;
            _signPivot.localRotation =
                _restRotation * Quaternion.Euler(4f * _damage, 0f, (-11f + sway) * _damage);
            for (int i = 0; i < _signSurfaces.Length; i++)
            {
                _signSurfaces[i].GetPropertyBlock(_block);
                _block.SetColor(
                    _colorProperties[i],
                    Color.Lerp(_baseColors[i], _baseColors[i] * 0.42f, _damage)
                );
                _block.SetColor(_emissionProperties[i], _emissions[i] * (1f - _damage));
                _signSurfaces[i].SetPropertyBlock(_block);
            }
            foreach (var light in _signLights)
            {
                light.enabled = _damage < 0.05f;
            }
            float flicker = broken && Mathf.Sin((float)time * 7.13f) > 0.88f ? 0.35f : 1f;
            _screen.GetPropertyBlock(_block);
            _block.SetColor("_BaseColor", _screenColor * flicker);
            _block.SetColor("_EmissionColor", _screenEmission * flicker);
            _screen.SetPropertyBlock(_block);
        }
    }
}
