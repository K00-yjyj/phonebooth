using UnityEngine;

namespace FactoryEscape.Exploration
{
    // 스캔 파동이 닿으면 잠깐 장치 둘레가 은은하게 빛나 어둠 속에서 위치가 드러나게 한다. 미션 장치 같은 발견 대상에 붙인다.
    // 주변은 밝히지 않는다(조명 없이 더하기로만 그린다, Art/Shaders/ScanGlow.shader). 내 화면에서만 보이는 연출이다.
    // 파동 부채꼴 밖이거나 시작점에서 벽에 가려 있으면 빛나지 않는다.
    public sealed class ScanGlow : MonoBehaviour
    {
        private const float RiseSeconds = 0.5f;
        private const float HoldSeconds = 1.5f;
        private const float FadeSeconds = 1.5f;

        // 켜져 있는 동안 밝기가 이 빠르기(초당 횟수)로 천천히 오르내린다. 가장 어두울 때 밝기 비율.
        private const float BreathePerSecond = 0.8f;
        private const float BreatheLow = 0.6f;

        private static readonly int _colorId = Shader.PropertyToID("_Color");
        private static readonly int _boundsMinId = Shader.PropertyToID("_BoundsMin");
        private static readonly int _boundsMaxId = Shader.PropertyToID("_BoundsMax");

        // 벽 가림을 볼 때 노리는 자리(로컬). 장치 몸통 안쪽을 가리킨다.
        [SerializeField]
        private Vector3 _center = Vector3.up;

        // 빛을 씌울 메시. 겉모양만 넣는다(안쪽 작은 부품까지 넣으면 어지럽다).
        [SerializeField]
        private MeshFilter[] _glowMeshes;

        // Art/Materials/ScanGlow. 모서리·가장자리 세기와 두께는 재질에서 정하고 색·밝기는 여기서 넣는다.
        [SerializeField]
        private Material _glowMaterial;

        // 가장 밝을 때 색. 더해 그리므로 어두울수록 옅다.
        [SerializeField]
        private Color _color = new Color(0.55f, 0.22f, 0.15f);

        private MeshRenderer[] _shells;
        private MaterialPropertyBlock[] _blocks;
        private Vector3 _scanOrigin;
        private bool _waiting;
        private float _glowStart = float.NegativeInfinity;
        private bool _shown;

        private Vector3 Center => transform.TransformPoint(_center);

        private void Awake()
        {
            _shells = new MeshRenderer[_glowMeshes.Length];
            _blocks = new MaterialPropertyBlock[_glowMeshes.Length];
            for (int i = 0; i < _glowMeshes.Length; i++)
            {
                var mesh = _glowMeshes[i].sharedMesh;
                var shell = new GameObject("ScanGlowShell");
                shell.transform.SetParent(_glowMeshes[i].transform, false);
                shell.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = shell.AddComponent<MeshRenderer>();
                var materials = new Material[mesh.subMeshCount];
                for (int j = 0; j < materials.Length; j++)
                {
                    materials[j] = _glowMaterial;
                }

                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.enabled = false;
                _shells[i] = renderer;

                // 모서리 빛은 메시마다 자기 경계 상자를 기준으로 한다.
                _blocks[i] = new MaterialPropertyBlock();
                _blocks[i].SetVector(_boundsMinId, mesh.bounds.min);
                _blocks[i].SetVector(_boundsMaxId, mesh.bounds.max);
            }
        }

        private void OnEnable()
        {
            ScanPulse.Started += OnScanStarted;
        }

        private void OnDisable()
        {
            ScanPulse.Started -= OnScanStarted;
            _waiting = false;
            _glowStart = float.NegativeInfinity;
            Show(0f);
        }

        private void OnScanStarted(Vector3 origin, Vector3 forward)
        {
            Vector3 toTarget = Center - origin;
            _scanOrigin = origin;
            _waiting =
                toTarget.magnitude <= ScanPulse.MaxRadius
                && Vector3.Angle(forward, toTarget) <= ScanPulse.HalfAngle;
        }

        private void Update()
        {
            // 파동은 구라서 시작점에서 거리가 반지름에 닿는 순간 빛난다. 가림은 그때 다시 본다(그 사이 문이 닫힐 수 있다).
            if (
                _waiting
                && ScanPulse.IsActive
                && ScanPulse.Radius >= Vector3.Distance(_scanOrigin, Center)
            )
            {
                _waiting = false;
                if (IsVisibleFrom(_scanOrigin))
                {
                    _glowStart = Time.time;
                }
            }

            float elapsed = Time.time - _glowStart;
            float weight;
            if (elapsed < RiseSeconds)
            {
                weight = elapsed / RiseSeconds;
            }
            else if (elapsed < RiseSeconds + HoldSeconds)
            {
                weight = 1f;
            }
            else
            {
                weight = 1f - (elapsed - RiseSeconds - HoldSeconds) / FadeSeconds;
            }

            weight = Mathf.Clamp01(weight);
            if (weight > 0f)
            {
                weight *= Mathf.Lerp(
                    BreatheLow,
                    1f,
                    0.5f + 0.5f * Mathf.Cos(elapsed * BreathePerSecond * 2f * Mathf.PI)
                );
            }

            Show(weight);
        }

        // 더해 그리므로 색을 어둡게 하면 옅어진다. 0이면 그리지 않는다.
        private void Show(float weight)
        {
            bool shown = weight > 0f;
            if (!shown && !_shown)
            {
                return;
            }

            _shown = shown;
            for (int i = 0; i < _shells.Length; i++)
            {
                _blocks[i].SetColor(_colorId, _color * weight);
                _shells[i].enabled = shown;
                _shells[i].SetPropertyBlock(_blocks[i]);
            }
        }

        // 장치 자신의 콜라이더에 걸리는 건 가림으로 치지 않는다.
        private bool IsVisibleFrom(Vector3 origin)
        {
            return !Physics.Linecast(
                    origin,
                    Center,
                    out var hit,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore
                ) || hit.transform.IsChildOf(transform);
        }
    }
}
