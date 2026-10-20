using FactoryEscape.Player;
using UnityEngine;
using UnityEngine.UI;

namespace FactoryEscape.UI
{
    // 임시: 한 대 맞아 다친 동안 화면 가장자리를 붉게 칠한다. 최소 HUD(S15P31E107-167)에서 대체한다.
    // 화면 전체를 덮는 RawImage에 붙이고, 가장자리만 불투명한 텍스처를 코드로 만든다.
    [RequireComponent(typeof(RawImage))]
    public sealed class DamageVignette : MonoBehaviour
    {
        private const int TextureSize = 128;

        // 로컬 플레이어가 생기면 그 플레이어의 PlayerHealth를 연결한다.
        [SerializeField]
        private PlayerHealth _health;

        [SerializeField]
        private Color _color = new Color(0.6f, 0f, 0f, 0.55f);

        // 가장자리에서 이 비율만큼 안쪽까지 붉은색이 번진다.
        [SerializeField, Range(0.05f, 0.5f)]
        private float _edgeWidth = 0.25f;

        [SerializeField]
        private float _fadeSpeed = 3f;

        private RawImage _image;
        private float _strength;

        private void Awake()
        {
            _image = GetComponent<RawImage>();
            _image.texture = CreateEdgeTexture(_edgeWidth);
            _image.raycastTarget = false;
            ApplyStrength();
        }

        private void Update()
        {
            float target = _health != null && _health.IsWounded ? 1f : 0f;
            _strength = Mathf.MoveTowards(_strength, target, _fadeSpeed * Time.deltaTime);
            ApplyStrength();
        }

        private void ApplyStrength()
        {
            _image.color = new Color(_color.r, _color.g, _color.b, _color.a * _strength);
        }

        private static Texture2D CreateEdgeTexture(float edgeWidth)
        {
            var texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
            };
            float half = (TextureSize - 1) * 0.5f;
            for (int y = 0; y < TextureSize; y++)
            {
                for (int x = 0; x < TextureSize; x++)
                {
                    // 0은 화면 중앙, 1은 가장 가까운 가장자리.
                    float toEdge = Mathf.Max(Mathf.Abs(x - half), Mathf.Abs(y - half)) / half;
                    float alpha = Mathf.SmoothStep(0f, 1f, (toEdge - (1f - edgeWidth)) / edgeWidth);
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            texture.Apply();
            return texture;
        }
    }
}
