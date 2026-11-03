using UnityEngine;

namespace FactoryEscape.Telephone
{
    public sealed class TelephoneRepairVisual : MonoBehaviour
    {
        [SerializeField]
        private bool _damaged;

        [SerializeField]
        private Transform _signPivot;

        [SerializeField]
        private Renderer[] _signSurfaces;

        [SerializeField]
        private Light[] _signLights;

        [SerializeField]
        private Light[] _interiorLights;

        [SerializeField]
        private Renderer[] _interiorBulbs;

        [SerializeField]
        private Renderer[] _intactGlass;

        [SerializeField]
        private GameObject[] _damagedGlass;

        private MaterialPropertyBlock _block;
        private Color[] _baseColors;
        private Color[] _emissions;
        private int[] _colorProperties;
        private int[] _emissionProperties;
        private Color[] _interiorEmissions;
        private Quaternion _restRotation;
        private float _damage;
        private bool _glassDamaged;

        public void SetDamaged(bool damaged)
        {
            _damaged = damaged;
        }

        private void Awake()
        {
            _block = new MaterialPropertyBlock();
            _damage = _damaged ? 1f : 0f;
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
            _interiorEmissions = new Color[_interiorBulbs.Length];
            for (int i = 0; i < _interiorBulbs.Length; i++)
            {
                _interiorEmissions[i] = _interiorBulbs[i].sharedMaterial.GetColor("_EmissionColor");
            }
        }

        private void Update()
        {
            _damage = Mathf.MoveTowards(_damage, _damaged ? 1f : 0f, Time.deltaTime / 0.85f);
            double time = Time.timeAsDouble;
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
            foreach (var light in _interiorLights)
            {
                light.enabled = _damage < 0.05f;
            }
            for (int i = 0; i < _interiorBulbs.Length; i++)
            {
                _interiorBulbs[i].GetPropertyBlock(_block);
                _block.SetColor("_EmissionColor", _interiorEmissions[i] * (1f - _damage));
                _interiorBulbs[i].SetPropertyBlock(_block);
            }
            bool glassDamaged = _damage > 0.05f;
            if (glassDamaged != _glassDamaged)
            {
                _glassDamaged = glassDamaged;
                foreach (var pane in _intactGlass)
                {
                    pane.enabled = !glassDamaged;
                }
                foreach (var pane in _damagedGlass)
                {
                    pane.SetActive(glassDamaged);
                }
            }
        }
    }
}
