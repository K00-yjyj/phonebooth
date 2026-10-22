using UnityEngine;
using UnityEngine.UI;

namespace FactoryEscape.UI
{
    [RequireComponent(typeof(RawImage))]
    public sealed class PdaScreenSurface : MonoBehaviour
    {
        private const int TextureWidth = 1024;
        private const int TextureHeight = 640;
        private Texture2D _texture;

        private void Awake()
        {
            var pixels = new Color32[TextureWidth * TextureHeight];
            var grain = new System.Random(140);
            for (int y = 0; y < TextureHeight; y++)
            {
                float vertical = Mathf.Abs((y + 0.5f) / TextureHeight * 2f - 1f);
                float verticalEdge = Mathf.Pow(vertical, 4f);
                int row = y % 6;
                float scanline = 0f;
                if (row == 0)
                {
                    scanline = 0.075f;
                }
                else if (row == 1 || row == 5)
                {
                    scanline = 0.026f;
                }
                for (int x = 0; x < TextureWidth; x++)
                {
                    float horizontal = Mathf.Abs((x + 0.5f) / TextureWidth * 2f - 1f);
                    float edge = (Mathf.Pow(horizontal, 4f) + verticalEdge) * 0.11f;
                    float noise = (float)grain.NextDouble() * 2f - 1f;
                    float dark = Mathf.Min(edge + Mathf.Max(-noise, 0f) * 0.025f, 0.26f);
                    float light = (Mathf.Max(noise, 0f) * 0.05f + scanline) * (1f - dark);
                    float alpha = dark + light;
                    pixels[y * TextureWidth + x] =
                        alpha > 0f
                            ? new Color(
                                (0.008f * dark + 0.25f * light) / alpha,
                                (0.035f * dark + 0.48f * light) / alpha,
                                (0.024f * dark + 0.34f * light) / alpha,
                                alpha
                            )
                            : Color.clear;
                }
            }

            _texture = new Texture2D(TextureWidth, TextureHeight, TextureFormat.RGBA32, false, true)
            {
                name = "PdaScreenSurface",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            _texture.SetPixels32(pixels);
            _texture.Apply(false, true);
            var surface = GetComponent<RawImage>();
            surface.texture = _texture;
            surface.color = Color.white;
            surface.raycastTarget = false;
            transform.SetAsLastSibling();
        }

        private void OnDestroy()
        {
            if (_texture != null)
            {
                Destroy(_texture);
            }
        }
    }
}
