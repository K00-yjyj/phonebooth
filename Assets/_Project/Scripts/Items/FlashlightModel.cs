using UnityEngine;

namespace FactoryEscape.Items
{
    // 손전등 모델(Flashlight.prefab)에 붙인다. Flashlights가 매 프레임 켜짐·잔량을 넘기면 불빛·렌즈·게이지 바늘을 맞춘다.
    // 모델 안의 연결점은 블렌더에서 붙인 이름으로 찾는다: LightPoint(불빛 위치), Flashlight_Lens, Flashlight_GaugeNeedle.
    public sealed class FlashlightModel : MonoBehaviour
    {
        private const string LightPointName = "LightPoint";
        private const string LensName = "Flashlight_Lens";
        private const string NeedleName = "Flashlight_GaugeNeedle";

        // 보조 불빛을 비친 지점에서 얼마나 앞(손전등 쪽)에 둘지(m).
        private const float ThrowBackoff = 4f;

        // 원 안에서 최대 밝기를 유지하는 안쪽 각도 비율. 클수록 가운데만 몰리지 않고 원 전체가 고르게 밝다.
        private const float InnerAngleRatio = 0.8f;

        private static readonly int _emissionColorId = Shader.PropertyToID("_EmissionColor");

        // 괴물이 불빛을 알아채는 범위(MonsterSettings 18 m, 55°)와 맞춘다.
        [SerializeField]
        private float _range = 18f;

        [SerializeField]
        private float _spotAngle = 55f;

        [SerializeField]
        private float _intensity = 5f;

        [SerializeField]
        private Color _color = new Color(1f, 0.88f, 0.7f);

        // 멀리 비친 곳을 밝히는 보조 불빛 세기. 빛은 거리 제곱으로 약해져서 본 불빛만으로는 먼 곳이 거의 안 보인다.
        [SerializeField]
        private float _throwIntensity = 25f;

        // 비친 지점이 이 거리부터 보조 불빛이 켜지기 시작해 두 번째 거리에서 최대가 된다. 가까운 곳은 본 불빛만으로 충분히 밝다.
        [SerializeField]
        private float _throwStartDistance = 4f;

        [SerializeField]
        private float _throwFullDistance = 8f;

        // 잔량이 바닥일 때 남는 밝기 비율. 부족 구간에서 이 값까지 어두워진다.
        [SerializeField, Range(0f, 1f)]
        private float _lowBrightness = 0.35f;

        // 바늘 각도(위에서 본 Y축 회전). 0도는 바늘이 렌즈 쪽(다이얼 12시)을 가리킨다.
        [SerializeField]
        private float _needleEmptyAngle = -110f;

        [SerializeField]
        private float _needleFullAngle = 110f;

        private Light _light;
        private Light _throw;
        private Renderer _lens;
        private Transform _needle;
        private Color _lensEmission;
        private MaterialPropertyBlock _lensBlock;
        private float _flickerSeed;

        private void Awake()
        {
            var lightPoint = FindChild(LightPointName);
            _light = new GameObject("Beam").AddComponent<Light>();
            _light.transform.SetParent(lightPoint != null ? lightPoint : transform, false);
            _light.type = LightType.Spot;
            _light.range = _range;
            _light.spotAngle = _spotAngle;
            _light.innerSpotAngle = _spotAngle * InnerAngleRatio;
            _light.color = _color;
            _light.shadows = LightShadows.Soft;
            _light.enabled = false;

            // 그림자 없이 비친 지점 근처만 비추므로 범위를 짧게 둬서 벽 너머로 새지 않게 한다.
            _throw = new GameObject("BeamThrow").AddComponent<Light>();
            _throw.transform.SetParent(_light.transform, false);
            _throw.type = LightType.Spot;
            _throw.color = _color;
            _throw.shadows = LightShadows.None;
            _throw.enabled = false;

            var lens = FindChild(LensName);
            _lens = lens != null ? lens.GetComponent<Renderer>() : null;
            if (_lens != null)
            {
                _lensEmission = _lens.sharedMaterial.GetColor(_emissionColorId);
                _lensBlock = new MaterialPropertyBlock();
            }

            _needle = FindChild(NeedleName);
            _flickerSeed = Random.value * 100f;
        }

        public void Apply(bool on, float charge, float lowCharge)
        {
            float brightness = on ? Brightness(charge, lowCharge) : 0f;
            _light.enabled = brightness > 0f;
            _light.intensity = _intensity * brightness;
            UpdateThrow(brightness);

            if (_lens != null)
            {
                _lensBlock.SetColor(_emissionColorId, _lensEmission * brightness);
                _lens.SetPropertyBlock(_lensBlock);
            }

            if (_needle != null)
            {
                float angle = Mathf.Lerp(_needleEmptyAngle, _needleFullAngle, charge);
                _needle.localRotation = Quaternion.Euler(0f, angle, 0f);
            }
        }

        // 손전등 방향으로 처음 닿는 곳의 조금 앞에 보조 불빛을 두고, 본 불빛과 같은 크기의 원을 비추게 각도를 맞춘다.
        private void UpdateThrow(float brightness)
        {
            var beam = _light.transform;
            float distance =
                brightness > 0f
                && Physics.Raycast(
                    beam.position,
                    beam.forward,
                    out var hit,
                    _range,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore
                )
                    ? hit.distance
                    : _range;
            float weight = Mathf.InverseLerp(_throwStartDistance, _throwFullDistance, distance);
            _throw.enabled = brightness > 0f && weight > 0f;
            if (!_throw.enabled)
            {
                return;
            }

            float radius = distance * Mathf.Tan(_spotAngle * 0.5f * Mathf.Deg2Rad);
            _throw.transform.localPosition = Vector3.forward * (distance - ThrowBackoff);
            _throw.spotAngle = 2f * Mathf.Atan(radius / ThrowBackoff) * Mathf.Rad2Deg;
            _throw.innerSpotAngle = _throw.spotAngle * InnerAngleRatio;
            _throw.range = ThrowBackoff * 2f;
            _throw.intensity = _throwIntensity * brightness * weight;
        }

        // 부족 구간에서는 잔량에 따라 어두워지고, 잔량이 적을수록 자주 꺼질 듯 깜빡인다.
        private float Brightness(float charge, float lowCharge)
        {
            if (charge <= 0f)
            {
                return 0f;
            }

            if (charge >= lowCharge)
            {
                return 1f;
            }

            float low = charge / lowCharge;
            float brightness = Mathf.Lerp(_lowBrightness, 1f, low);
            float noise = Mathf.PerlinNoise(Time.time * 9f, _flickerSeed);
            return noise < 0.45f * (1f - low) ? brightness * 0.15f : brightness;
        }

        private Transform FindChild(string childName)
        {
            foreach (var child in GetComponentsInChildren<Transform>(true))
            {
                if (child.name == childName)
                {
                    return child;
                }
            }

            return null;
        }
    }
}
