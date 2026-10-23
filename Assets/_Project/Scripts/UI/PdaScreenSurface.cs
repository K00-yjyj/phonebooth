using UnityEngine;
using UnityEngine.UI;

namespace FactoryEscape.UI
{
    [RequireComponent(typeof(RawImage))]
    public sealed class PdaScreenSurface : MonoBehaviour
    {
        private const int LongTextureEdge = 1024;
        private const int ShortTextureEdge = 640;

        [SerializeField]
        private bool _recessed;

        private Texture2D _texture;

        private void Awake()
        {
            var surface = GetComponent<RawImage>();
            var rect = surface.rectTransform.rect;
            bool portrait = rect.height > rect.width;
            int textureWidth = portrait ? ShortTextureEdge : LongTextureEdge;
            int textureHeight = portrait ? LongTextureEdge : ShortTextureEdge;
            var pixels = new Color32[textureWidth * textureHeight];
            var grain = new System.Random(140);
            for (int y = 0; y < textureHeight; y++)
            {
                float vertical = Mathf.Abs((y + 0.5f) / textureHeight * 2f - 1f);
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
                for (int x = 0; x < textureWidth; x++)
                {
                    float horizontal = Mathf.Abs((x + 0.5f) / textureWidth * 2f - 1f);
                    float edge = (Mathf.Pow(horizontal, 4f) + verticalEdge) * 0.11f;
                    float noise = (float)grain.NextDouble() * 2f - 1f;
                    float dark = Mathf.Min(edge + Mathf.Max(-noise, 0f) * 0.025f, 0.26f);
                    float reflection = 0f;
                    if (_recessed)
                    {
                        float edgeDistance = Mathf.Min(1f - horizontal, 1f - vertical) * 0.5f;
                        float contact = 1f - Mathf.Clamp01(edgeDistance / 0.035f);
                        dark = Mathf.Max(dark, contact * contact * 0.6f);
                        float diagonal =
                            (x + 0.5f) / textureWidth * 0.6f + (y + 0.5f) / textureHeight;
                        reflection =
                            Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(diagonal - 0.95f) / 0.45f), 3f)
                            * 0.025f;
                    }
                    float light =
                        (Mathf.Max(noise, 0f) * 0.05f + scanline + reflection) * (1f - dark);
                    float alpha = dark + light;
                    pixels[y * textureWidth + x] =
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

            _texture = new Texture2D(textureWidth, textureHeight, TextureFormat.RGBA32, false, true)
            {
                name = "PdaScreenSurface",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            _texture.SetPixels32(pixels);
            _texture.Apply(false, true);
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
