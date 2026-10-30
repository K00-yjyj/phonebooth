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
        private const string ArmLayerName = "Flashlight Arm";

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

        // 손에 쥘 때 손바닥 중심에 오는 모델 기준 지점. 몸통 뒤쪽 손잡이다.
        [SerializeField]
        private Vector3 _gripPoint = new Vector3(0f, 0f, -0.04f);

        // 켜면 꺼내 들고 끄면 넣는 데 걸리는 시간(초).
        [SerializeField, Min(0.01f)]
        private float _raiseSeconds = 0.25f;

        // 1인칭에서 넣을 때 모델이 내려가는 거리. HUD 장비 안내가 루트 위치를 쓰므로 안쪽 모델만 옮긴다.
        [SerializeField]
        private Vector3 _stowedViewOffset = new Vector3(0f, -0.35f, -0.1f);

        private Transform _wrist;
        private Transform _knuckle;
        private Transform _aim;
        private Animator _animator;
        private int _armLayer = -1;
        private Transform _visual;
        private Vector3 _visualPosition;
        private Renderer[] _renderers;
        private bool _visible = true;
        private float _raise;
        private float _raised;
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
            _visual = transform.childCount > 0 ? transform.GetChild(0) : null;
            if (_visual != null)
            {
                _visualPosition = _visual.localPosition;
            }

            _renderers = GetComponentsInChildren<Renderer>(true);
            SetVisible(false);
        }

        // 다른 플레이어 손전등은 손바닥(손목과 집게손가락 뿌리 사이)에 두고 그 사람의 시선 방향으로 비춘다.
        // 켜져 있는 동안 Animator의 Flashlight Arm 레이어로 팔을 앞으로 든다.
        public void HoldIn(Transform wrist, Transform knuckle, Transform aim, Animator animator)
        {
            _wrist = wrist;
            _knuckle = knuckle;
            _aim = aim;
            _animator = animator;
            _armLayer = animator.GetLayerIndex(ArmLayerName);
        }

        // 손 위치는 애니메이션이 끝난 뒤 확정되므로 LateUpdate에서 맞춘다.
        private void LateUpdate()
        {
            if (_wrist == null || _knuckle == null || _aim == null)
            {
                if (_visual != null)
                {
                    _visual.localPosition = _visualPosition + _stowedViewOffset * (1f - _raised);
                }

                return;
            }

            Vector3 palm = Vector3.Lerp(_wrist.position, _knuckle.position, 0.5f);
            transform.rotation = _aim.rotation;
            transform.position = palm - transform.rotation * _gripPoint;
        }

        public void Apply(bool on, float charge, float lowCharge)
        {
            _raise = Mathf.MoveTowards(_raise, on ? 1f : 0f, Time.deltaTime / _raiseSeconds);
            _raised = Mathf.SmoothStep(0f, 1f, _raise);
            SetVisible(_raise > 0f);
            if (_animator != null && _armLayer >= 0)
            {
                _animator.SetLayerWeight(_armLayer, _raised);
            }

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

        private void SetVisible(bool visible)
        {
            if (_visible == visible)
            {
                return;
            }

            _visible = visible;
            foreach (var modelRenderer in _renderers)
            {
                modelRenderer.enabled = visible;
            }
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
