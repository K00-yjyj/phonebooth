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

        // 원 안에서 최대 밝기를 유지하는 안쪽 각도 비율. 클수록 가운데만 몰리지 않고 원 전체가 고르게 밝다.
        private const float InnerAngleRatio = 0.8f;

        // 비친 거리에 따른 세기 증가 지수. 2면 비친 지점 밝기가 거리와 상관없이 같고, 그보다 작으면 먼 곳이 조금 어둡다.
        private const float BoostPower = 1.5f;

        // 세기 배율이 초당 바뀌는 최대량. 문틀 가장자리를 스칠 때 밝기가 튀지 않게 한다.
        private const float BoostSmoothing = 6f;

        private static readonly int _emissionColorId = Shader.PropertyToID("_EmissionColor");

        // 괴물이 불빛을 알아채는 범위(MonsterSettings 18 m, 55°)와 맞춘다.
        [SerializeField]
        private float _range = 18f;

        [SerializeField]
        private float _spotAngle = 55f;

        // 비친 지점이 _boostStartDistance 안일 때의 세기.
        [SerializeField]
        private float _intensity = 12f;

        [SerializeField]
        private Color _color = new Color(1f, 0.88f, 0.7f);

        // 빛은 거리 제곱으로 약해져서 불빛 하나로는 먼 곳이 거의 안 보인다.
        // 비친 지점이 이 거리보다 멀면 거리 비율에 따라 세기를 키운다. 가까운 곳은 본 세기 그대로다.
        [SerializeField]
        private float _boostStartDistance = 4f;

        // 잔량이 바닥일 때 남는 밝기 비율. 부족 구간에서 이 값까지 어두워진다.
        [SerializeField, Range(0f, 1f)]
        private float _lowBrightness = 0.35f;

        // 바늘 각도(위에서 본 Y축 회전). 0도는 바늘이 렌즈 쪽(다이얼 12시)을 가리킨다.
        [SerializeField]
        private float _needleEmptyAngle = -110f;

        [SerializeField]
        private float _needleFullAngle = 110f;

        private Light _light;
        private Renderer _lens;
        private Transform _needle;
        private Color _lensEmission;
        private MaterialPropertyBlock _lensBlock;
        private float _flickerSeed;
        private float _boost = 1f;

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
            if (_light.enabled)
            {
                UpdateBoost();
            }

            _light.intensity = _intensity * brightness * _boost;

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

        // 손전등 방향으로 처음 닿는 곳까지의 거리로 세기 배율을 정한다. 문 구멍처럼 레이가 멀리 빠지면
        // 가까운 문틀은 그만큼 더 밝아지는데, 이는 실제 손전등과 같은 결과다.
        private void UpdateBoost()
        {
            var beam = _light.transform;
            float distance = Physics.Raycast(
                beam.position,
                beam.forward,
                out var hit,
                _range,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore
            )
                ? hit.distance
                : _range;
            float target = Mathf.Pow(Mathf.Max(1f, distance / _boostStartDistance), BoostPower);
            _boost = Mathf.MoveTowards(_boost, target, BoostSmoothing * Time.deltaTime);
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
