using UnityEngine;
using UnityEngine.UI;

namespace FactoryEscape.Telephone
{
    public sealed class TelephoneInterferenceGraphic : MaskableGraphic
    {
        private float _strength;
        private int _tick;

        public void SetStrength(float strength)
        {
            strength = Mathf.Clamp01(strength);
            if (Mathf.Abs(_strength - strength) > 0.01f)
            {
                _strength = strength;
                SetVerticesDirty();
            }
        }

        private void Update()
        {
            int tick = Mathf.FloorToInt(Time.unscaledTime * 24f);
            if (_strength > 0f && tick != _tick)
            {
                _tick = tick;
                SetVerticesDirty();
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (_strength <= 0f)
            {
                return;
            }
            Rect r = rectTransform.rect;
            if (r.width <= 0f || r.height <= 0f)
            {
                return;
            }

            // Local hash avoids consuming Unity's gameplay random sequence.
            uint seed = unchecked((uint)(_tick + 1) * 747796405u);
            bool burst = Noise(ref seed) > 0.68f;
            Quad(vh, r, r, new Color(0f, 0.025f, 0.012f, burst ? 0.12f : 0.035f));

            for (float y = r.yMin + _tick % 7; y < r.yMax; y += 7f)
            {
                Quad(vh, r, new Rect(r.xMin, y, r.width, 1f), new Color(0f, 0f, 0f, 0.12f));
            }

            // Fine black/white snow remains translucent so floors and controls stay readable.
            for (int i = 0; i < 1100; i++)
            {
                float x = Mathf.Lerp(r.xMin, r.xMax, Noise(ref seed));
                float y = Mathf.Lerp(r.yMin, r.yMax, Noise(ref seed));
                float width = Mathf.Lerp(1.5f, burst ? 11f : 5f, Noise(ref seed));
                float height = Mathf.Lerp(1f, 3f, Noise(ref seed));
                float brightness = Noise(ref seed);
                float snowAlpha = burst ? 0.46f : 0.28f;
                var shade =
                    brightness > 0.45f
                        ? new Color(0.72f, 0.91f, 0.81f, snowAlpha)
                        : new Color(0f, 0.015f, 0.008f, 0.38f);
                Quad(vh, r, new Rect(x, y, width, height), shade);
            }

            int bands = burst ? 3 : 1;
            for (int band = 0; band < bands; band++)
            {
                float y = Mathf.Lerp(r.yMin, r.yMax, Noise(ref seed));
                float height = burst ? 28f : 8f;
                Quad(vh, r, new Rect(r.xMin, y, r.width, height), new Color(0f, 0f, 0f, 0.19f));
                for (int i = 0; i < 36; i++)
                {
                    float x = Mathf.Lerp(r.xMin, r.xMax, Noise(ref seed));
                    float row = y + Noise(ref seed) * height;
                    float width = Mathf.Lerp(8f, 105f, Noise(ref seed));
                    Quad(
                        vh,
                        r,
                        new Rect(x, row, width, 1.5f),
                        new Color(0.65f, 0.87f, 0.76f, 0.36f)
                    );
                }
            }
        }

        private void Quad(VertexHelper vh, Rect bounds, Rect rect, Color shade)
        {
            float xMin = Mathf.Max(bounds.xMin, rect.xMin);
            float yMin = Mathf.Max(bounds.yMin, rect.yMin);
            float xMax = Mathf.Min(bounds.xMax, rect.xMax);
            float yMax = Mathf.Min(bounds.yMax, rect.yMax);
            shade.a *= _strength;
            int start = vh.currentVertCount;
            vh.AddVert(new Vector3(xMin, yMin), shade, Vector2.zero);
            vh.AddVert(new Vector3(xMin, yMax), shade, Vector2.zero);
            vh.AddVert(new Vector3(xMax, yMax), shade, Vector2.zero);
            vh.AddVert(new Vector3(xMax, yMin), shade, Vector2.zero);
            vh.AddTriangle(start, start + 1, start + 2);
            vh.AddTriangle(start, start + 2, start + 3);
        }

        private static float Noise(ref uint state)
        {
            state = unchecked(state * 1664525u + 1013904223u);
            return (state >> 8) * (1f / 16777216f);
        }
    }
}
