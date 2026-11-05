using UnityEngine;
using UnityEngine.UI;

namespace FactoryEscape.UI
{
    // The approved preview uses a 12-degree rolling cylinder with a 1.4s smooth sweep.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class DossierPaperLeaf : MaskableGraphic
    {
        private Texture _texture;
        private float _progress;
        private bool _reverse;
        private bool _back;
        private UIVertex[] _polygon = new UIVertex[12];
        private UIVertex[] _clipped = new UIVertex[12];

        public void Configure(Texture snapshot, Texture paper, bool reverse, bool back)
        {
            _texture = back ? paper : snapshot;
            _reverse = reverse;
            _back = back;
            raycastTarget = false;
            SetAllDirty();
        }

        protected override void UpdateMaterial()
        {
            base.UpdateMaterial();
            canvasRenderer.SetTexture(_texture);
        }

        public void SetProgress(float value)
        {
            _progress = value;
            SetVerticesDirty();
        }

        private static Vector3 Cylinder(float position, float fold, float radius)
        {
            float distance = position - fold;
            if (distance <= 0)
            {
                return new Vector3(position, 0, 0);
            }
            float angle = Mathf.Min(distance / radius, Mathf.PI);
            return new Vector3(
                fold + radius * Mathf.Sin(angle) - Mathf.Max(0, distance - Mathf.PI * radius),
                radius * (1 - Mathf.Cos(angle)),
                angle
            );
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var rect = rectTransform.rect;
            float progress = _reverse ? 1 - _progress : _progress;
            float travel = Mathf.SmoothStep(0, 1, progress);
            float cosine = Mathf.Cos(12 * Mathf.Deg2Rad),
                sine = Mathf.Sin(12 * Mathf.Deg2Rad);
            float span = rect.width * cosine + rect.height * sine;
            float radius = span * (.105f + .025f * Mathf.Sin(Mathf.PI * travel));
            float fold = span - (span + Mathf.PI * radius) * travel;
            var anchor = Cylinder(0, fold, radius);
            const int Columns = 96,
                Rows = 48;
            for (int row = 0; row < Rows; row++)
            {
                for (int col = 0; col < Columns; col++)
                {
                    float u = (col + .5f) / Columns,
                        v = (row + .5f) / Rows;
                    float pos = u * rect.width * cosine + v * rect.height * sine;
                    bool backFacing = Mathf.Cos(Cylinder(pos, fold, radius).z) < 0;
                    if (backFacing != _back)
                    {
                        continue;
                    }
                    _polygon[0] = Vertex(
                        col / (float)Columns,
                        row / (float)Rows,
                        rect,
                        fold,
                        radius,
                        anchor,
                        cosine,
                        sine
                    );
                    _polygon[1] = Vertex(
                        (col + 1f) / Columns,
                        row / (float)Rows,
                        rect,
                        fold,
                        radius,
                        anchor,
                        cosine,
                        sine
                    );
                    _polygon[2] = Vertex(
                        (col + 1f) / Columns,
                        (row + 1f) / Rows,
                        rect,
                        fold,
                        radius,
                        anchor,
                        cosine,
                        sine
                    );
                    _polygon[3] = Vertex(
                        col / (float)Columns,
                        (row + 1f) / Rows,
                        rect,
                        fold,
                        radius,
                        anchor,
                        cosine,
                        sine
                    );
                    AddClipped(vh, rect);
                }
            }
        }

        // Clip the actual polygon, rather than fading vertices across the spine.
        // The preview clips at the spine with 12% vertical and 3% right overscan.
        private void AddClipped(VertexHelper vh, Rect rect)
        {
            int count = 4;
            count = Clip(count, 0, rect.xMin, 1);
            count = Clip(count, 0, rect.xMax + rect.width * .03f, -1);
            count = Clip(count, 1, rect.yMin - rect.height * .12f, 1);
            count = Clip(count, 1, rect.yMax + rect.height * .12f, -1);
            int start = vh.currentVertCount;
            for (int i = 0; i < count; i++)
            {
                vh.AddVert(_polygon[i]);
            }
            for (int i = 1; i < count - 1; i++)
            {
                vh.AddTriangle(start, start + i, start + i + 1);
            }
        }

        private int Clip(int count, int axis, float edge, float direction)
        {
            int written = 0;
            for (int i = 0; i < count; i++)
            {
                var a = _polygon[i];
                var b = _polygon[(i + 1) % count];
                float da = (a.position[axis] - edge) * direction;
                float db = (b.position[axis] - edge) * direction;
                if (da >= 0)
                {
                    _clipped[written++] = a;
                }
                if ((da >= 0) != (db >= 0))
                {
                    float t = da / (da - db);
                    var vertex = UIVertex.simpleVert;
                    vertex.position = Vector3.Lerp(a.position, b.position, t);
                    vertex.uv0 = Vector4.Lerp(a.uv0, b.uv0, t);
                    vertex.color = Color.Lerp(a.color, b.color, t);
                    _clipped[written++] = vertex;
                }
            }
            var swap = _polygon;
            _polygon = _clipped;
            _clipped = swap;
            return written;
        }

        private UIVertex Vertex(
            float u,
            float v,
            Rect rect,
            float fold,
            float radius,
            Vector3 anchor,
            float cosine,
            float sine
        )
        {
            float sourceX = u * rect.width,
                sourceY = v * rect.height;
            float rotatedX = sourceX * cosine + sourceY * sine;
            float rotatedY = -sourceX * sine + sourceY * cosine;
            var point = Cylinder(rotatedX, fold, radius);
            float x = (point.x - anchor.x) * cosine - rotatedY * sine;
            float y = (point.x - anchor.x) * sine + rotatedY * cosine;
            float z = point.y - anchor.y;
            float perspective = 6500f / (6500f - z);
            x *= perspective;
            y = (y - rect.height * .5f) * perspective + rect.height * .5f;
            float shade = .012f + .16f * Mathf.Sin(point.z);
            if (_back)
            {
                shade = .035f + shade * .6f;
            }
            var tint = Color.Lerp(Color.white, new Color(.19f, .13f, .063f), shade);
            Vector2 uv = _back
                ? new Vector2(u, 1 - v)
                : new Vector2(.285f + u * .625f, .917f - v * .825f);
            var vertex = UIVertex.simpleVert;
            vertex.position = new Vector3(rect.xMin + x, rect.yMax - y, 0);
            vertex.color = _back ? tint * DossierUi.PaperTint : tint;
            vertex.uv0 = uv;
            return vertex;
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class DossierPaperShadow : MaskableGraphic
    {
        private float _progress;

        public void SetProgress(float value)
        {
            _progress = value;
            raycastTarget = false;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var rect = rectTransform.rect;
            float travel = Mathf.SmoothStep(0, 1, _progress);
            float cosine = Mathf.Cos(12 * Mathf.Deg2Rad);
            float sine = Mathf.Sin(12 * Mathf.Deg2Rad);
            float span = rect.width * cosine + rect.height * sine;
            float radius = span * (.105f + .025f * Mathf.Sin(Mathf.PI * travel));
            float fold = span - (span + Mathf.PI * radius) * travel;
            float width = Mathf.Max(12, radius * .7f);
            float start = Mathf.Clamp(fold, 0, span) - width * .5f;
            float opacity = .25f * Mathf.Pow(Mathf.Sin(Mathf.PI * travel), .7f) * .44f;
            // A soft sampled gradient is equivalent to the preview's blurred cast shadow.
            const int Strips = 32;
            for (int i = 0; i < Strips; i++)
            {
                int first = vh.currentVertCount;
                for (int corner = 0; corner < 4; corner++)
                {
                    float u = (i + (corner == 1 || corner == 2 ? 1f : 0)) / Strips;
                    float y = corner < 2 ? -rect.width * sine : rect.height * cosine;
                    float x = start + u * width;
                    float px = Mathf.Clamp(x * cosine - y * sine, 0, rect.width * 1.03f);
                    float py = x * sine + y * cosine;
                    var tint = new Color(
                        .169f,
                        .114f,
                        .051f,
                        opacity * Mathf.Pow(Mathf.Sin(u * Mathf.PI), 2)
                    );
                    vh.AddVert(new Vector3(rect.xMin + px, rect.yMax - py, 0), tint, Vector2.zero);
                }
                vh.AddTriangle(first, first + 1, first + 2);
                vh.AddTriangle(first, first + 2, first + 3);
            }
        }
    }
}
