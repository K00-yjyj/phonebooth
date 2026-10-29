using UnityEngine;

namespace FactoryEscape.MapGeneration.Rooms
{
    public sealed class SecurityRoomScreenEffect : MonoBehaviour
    {
        public enum ScreenMode
        {
            None,
            StaticNoise,
            Flicker,
        }

        [SerializeField]
        private ScreenMode _mode;

        [SerializeField]
        private Renderer _targetRenderer;

        [SerializeField, Min(0.02f)]
        private float _interval = 0.08f;

        [SerializeField, Range(0f, 1f)]
        private float _minimumBrightness = 0.35f;

        private static readonly int _emissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int _baseMapStId = Shader.PropertyToID("_BaseMap_ST");
        private static readonly int _emissionMapStId = Shader.PropertyToID("_EmissionMap_ST");

        private MaterialPropertyBlock _properties;
        private Color _baseEmission = Color.white;
        private float _nextUpdate;

        public void Configure(
            ScreenMode screenMode,
            Renderer renderer,
            float updateInterval = 0.08f
        )
        {
            _mode = screenMode;
            _targetRenderer = renderer;
            _interval = Mathf.Max(0.02f, updateInterval);
        }

        private void Awake()
        {
            _properties = new MaterialPropertyBlock();
            if (_targetRenderer == null)
            {
                _targetRenderer = GetComponent<Renderer>();
            }

            var material = _targetRenderer != null ? _targetRenderer.sharedMaterial : null;
            if (material != null && material.HasProperty(_emissionColorId))
            {
                _baseEmission = material.GetColor(_emissionColorId);
            }
        }

        private void OnEnable()
        {
            _nextUpdate = 0f;
        }

        private void Update()
        {
            if (
                _targetRenderer == null
                || _mode == ScreenMode.None
                || Time.unscaledTime < _nextUpdate
            )
            {
                return;
            }

            _nextUpdate = Time.unscaledTime + _interval;
            _properties ??= new MaterialPropertyBlock();
            _targetRenderer.GetPropertyBlock(_properties);

            if (_mode == ScreenMode.StaticNoise)
            {
                var offset = new Vector2(Random.value, Random.value);
                _properties.SetVector(_baseMapStId, new Vector4(1f, 1f, offset.x, offset.y));
                _properties.SetVector(_emissionMapStId, new Vector4(1f, 1f, offset.x, offset.y));
                _properties.SetColor(_emissionColorId, _baseEmission * Random.Range(0.65f, 1.25f));
            }
            else
            {
                var brightness =
                    Random.value < 0.14f ? _minimumBrightness : Random.Range(0.72f, 1.08f);
                _properties.SetColor(_emissionColorId, _baseEmission * brightness);
            }

            _targetRenderer.SetPropertyBlock(_properties);
        }
    }
}
