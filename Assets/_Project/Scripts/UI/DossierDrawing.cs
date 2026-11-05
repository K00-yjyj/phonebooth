using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

namespace FactoryEscape.UI
{
    // Resolution independent strokes for the hand-drawn keyboard and its leaders.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class DossierDrawing : MaskableGraphic
    {
        private struct Stroke
        {
            public Vector2 A,
                B;
            public float Width;
            public Color Color;
        }

        private readonly List<Stroke> _strokes = new();
        private readonly List<(Vector2[] Points, Color Tint)> _fills = new();

        public void Clear()
        {
            _strokes.Clear();
            _fills.Clear();
            SetVerticesDirty();
        }

        // Paths copied from the approved SVG, sampled without changing their proportions.
        public void Path(string path, Vector2 origin, Color tint, float width, bool fill = false)
        {
            var tokens = Regex.Matches(path, @"[MLCZ]|-?\d+(?:\.\d+)?");
            var points = new List<Vector2>();
            Vector2 cursor = Vector2.zero;
            int index = 0;
            float Number() => float.Parse(tokens[index++].Value, CultureInfo.InvariantCulture);
            Vector2 Point() => new Vector2(Number(), Number()) + origin;
            void Flush()
            {
                if (fill && points.Count > 2)
                {
                    _fills.Add((points.ToArray(), tint));
                }
                points.Clear();
            }
            while (index < tokens.Count)
            {
                string command = tokens[index++].Value;
                if (command == "M")
                {
                    Flush();
                    cursor = Point();
                    points.Add(cursor);
                }
                else if (command == "L")
                {
                    var end = Point();
                    if (!fill)
                    {
                        Line(cursor, end, tint, width);
                    }
                    cursor = end;
                    points.Add(cursor);
                }
                else if (command == "C")
                {
                    var a = cursor;
                    var b = Point();
                    var c = Point();
                    var d = Point();
                    for (int step = 1; step <= 20; step++)
                    {
                        float t = step / 20f,
                            s = 1 - t;
                        var end =
                            s * s * s * a + 3 * s * s * t * b + 3 * s * t * t * c + t * t * t * d;
                        if (!fill)
                        {
                            Line(cursor, end, tint, width);
                        }
                        cursor = end;
                        points.Add(cursor);
                    }
                }
                else if (command == "Z" && points.Count > 0)
                {
                    if (!fill)
                    {
                        Line(cursor, points[0], tint, width);
                    }
                    cursor = points[0];
                    Flush();
                }
            }
            Flush();
            SetVerticesDirty();
        }

        public void Line(Vector2 a, Vector2 b, Color color, float width = 2f)
        {
            _strokes.Add(
                new Stroke
                {
                    A = a,
                    B = b,
                    Color = color,
                    Width = width,
                }
            );
            SetVerticesDirty();
        }

        public void Box(Rect r, Color color, float width = 2f)
        {
            Line(new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), color, width);
            Line(new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), color, width);
            Line(new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax), color, width);
            Line(new Vector2(r.xMin, r.yMax), new Vector2(r.xMin, r.yMin), color, width);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var rect = rectTransform.rect;
            foreach (var fill in _fills)
            {
                int start = vh.currentVertCount;
                foreach (var p in fill.Points)
                {
                    vh.AddVert(
                        new Vector2(rect.xMin + p.x, rect.yMax - p.y),
                        fill.Tint,
                        Vector2.zero
                    );
                }
                for (int i = 1; i < fill.Points.Length - 1; i++)
                {
                    vh.AddTriangle(start, start + i, start + i + 1);
                }
            }
            foreach (var line in _strokes)
            {
                Vector2 a = new(rect.xMin + line.A.x, rect.yMax - line.A.y);
                Vector2 b = new(rect.xMin + line.B.x, rect.yMax - line.B.y);
                var d = (b - a).normalized;
                var n = new Vector2(-d.y, d.x) * line.Width * .5f;
                int start = vh.currentVertCount;
                vh.AddVert(a - n, line.Color, Vector2.zero);
                vh.AddVert(a + n, line.Color, Vector2.zero);
                vh.AddVert(b + n, line.Color, Vector2.zero);
                vh.AddVert(b - n, line.Color, Vector2.zero);
                vh.AddTriangle(start, start + 1, start + 2);
                vh.AddTriangle(start, start + 2, start + 3);
            }
        }
    }
}
