using UnityEngine;
using UnityEngine.UI;

namespace FactoryEscape.UI
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class DossierButtonSurface : MaskableGraphic
    {
        [SerializeField]
        private Color _left = new(.302f, .145f, .133f, .937f);

        [SerializeField]
        private Color _right = new(.173f, .133f, .118f, .91f);

        [SerializeField]
        private Color _border = new(.616f, .29f, .251f, .69f);
        private float _glow;

        public void SetAppearance(Color left, Color right, Color border, float glow = 0)
        {
            _left = left;
            _right = right;
            _border = border;
            _glow = glow;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = rectTransform.rect;
            void Quad(float x0, float y0, float x1, float y1, Color left, Color right)
            {
                int i = vh.currentVertCount;
                vh.AddVert(new Vector2(x0, y0), left, Vector2.zero);
                vh.AddVert(new Vector2(x0, y1), left, Vector2.zero);
                vh.AddVert(new Vector2(x1, y1), right, Vector2.zero);
                vh.AddVert(new Vector2(x1, y0), right, Vector2.zero);
                vh.AddTriangle(i, i + 1, i + 2);
                vh.AddTriangle(i, i + 2, i + 3);
            }
            Quad(r.xMin, r.yMin, r.xMax, r.yMax, _left, _right);
            Quad(r.xMin, r.yMax - 2, r.xMax, r.yMax, _border, _border);
            Quad(r.xMin, r.yMin, r.xMax, r.yMin + 2, _border, _border);
            Quad(r.xMin, r.yMin, r.xMin + 2, r.yMax, _border, _border);
            Quad(r.xMax - 2, r.yMin, r.xMax, r.yMax, _border, _border);
            for (int i = 2; i < 24; i += 2)
            {
                var glow = new Color(.675f, .263f, .2f, _glow * .035f * (1 - i / 24f));
                Quad(r.xMin + i, r.yMin + i, r.xMax - i, r.yMin + i + 2, glow, glow);
                Quad(r.xMin + i, r.yMax - i - 2, r.xMax - i, r.yMax - i, glow, glow);
            }
        }
    }
}
