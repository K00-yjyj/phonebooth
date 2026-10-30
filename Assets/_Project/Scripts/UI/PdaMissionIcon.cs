using UnityEngine;

namespace FactoryEscape.UI
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PdaMissionIcon : UnityEngine.UI.MaskableGraphic
    {
        private PdaMissionKind _kind;
        private bool _completed;

        public void Show(PdaMissionKind kind, bool completed)
        {
            if (_kind != kind || _completed != completed)
            {
                _kind = kind;
                _completed = completed;
                SetVerticesDirty();
            }
        }

        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper mesh)
        {
            mesh.Clear();
            Draw(
                mesh,
                _kind,
                rectTransform.rect.center,
                Mathf.Min(rectTransform.rect.width, rectTransform.rect.height) * 0.32f,
                _completed,
                true
            );
        }

        public static void Draw(
            UnityEngine.UI.VertexHelper mesh,
            PdaMissionKind kind,
            Vector2 center,
            float radius,
            bool completed,
            bool marker = false,
            bool check = true
        )
        {
            Color tint = PdaMissionMarker.Tint(kind);
            if (completed)
            {
                tint = PdaMissionMarker.CompletedColor(tint);
                // 체크 없이 그리는 지도 표식은 더 어둡게 해서 밝기만으로 구분되게 한다.
                if (!check)
                {
                    tint *= new Color(0.7f, 0.7f, 0.7f, 1f);
                }
            }
            if (marker)
            {
                Disc(mesh, center, radius * 1.4f, new Color(0.015f, 0.04f, 0.025f));
                Arc(mesh, center, radius * 1.3f, 0f, 360f, tint, radius * 0.09f);
            }

            float width = radius * 0.17f;
            switch (kind)
            {
                case PdaMissionKind.Repair:
                    Stroke(mesh, center, radius, -0.65f, -0.7f, 0.35f, 0.3f, tint, width * 1.8f);
                    Arc(
                        mesh,
                        center + new Vector2(0.42f, 0.4f) * radius,
                        radius * 0.4f,
                        85f,
                        325f,
                        tint,
                        width
                    );
                    Arc(
                        mesh,
                        center - new Vector2(0.62f, 0.68f) * radius,
                        radius * 0.18f,
                        0f,
                        360f,
                        tint,
                        width * 0.55f
                    );
                    break;
                case PdaMissionKind.Valve:
                    Arc(mesh, center, radius * 0.86f, 0f, 360f, tint, width);
                    Arc(mesh, center, radius * 0.22f, 0f, 360f, tint, width);
                    for (int spoke = 0; spoke < 3; spoke++)
                    {
                        float angle = (90f + spoke * 120f) * Mathf.Deg2Rad;
                        Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                        Line(
                            mesh,
                            center + direction * radius * 0.2f,
                            center + direction * radius * 0.85f,
                            tint,
                            width
                        );
                    }
                    break;
                case PdaMissionKind.SecurityCode:
                    Quad(
                        mesh,
                        center + Vector2.down * radius * 0.28f,
                        radius * 1.45f,
                        radius * 1.1f,
                        tint
                    );
                    Arc(
                        mesh,
                        center + Vector2.up * radius * 0.25f,
                        radius * 0.5f,
                        0f,
                        180f,
                        tint,
                        width
                    );
                    Stroke(mesh, center, radius, -0.5f, 0.25f, -0.5f, -0.1f, tint, width);
                    Stroke(mesh, center, radius, 0.5f, 0.25f, 0.5f, -0.1f, tint, width);
                    Quad(
                        mesh,
                        center + Vector2.down * radius * 0.28f,
                        radius * 0.14f,
                        radius * 0.4f,
                        new Color(0.02f, 0.05f, 0.035f)
                    );
                    break;
                case PdaMissionKind.Generator:
                    int bolt = mesh.currentVertCount;
                    mesh.AddVert(center + new Vector2(0.18f, 1f) * radius, tint, Vector2.zero);
                    mesh.AddVert(center + new Vector2(-0.72f, -0.15f) * radius, tint, Vector2.zero);
                    mesh.AddVert(center + new Vector2(-0.1f, -0.15f) * radius, tint, Vector2.zero);
                    mesh.AddVert(center + new Vector2(-0.3f, -1f) * radius, tint, Vector2.zero);
                    mesh.AddVert(center + new Vector2(0.74f, 0.2f) * radius, tint, Vector2.zero);
                    mesh.AddVert(center + new Vector2(0.08f, 0.2f) * radius, tint, Vector2.zero);
                    mesh.AddTriangle(bolt, bolt + 1, bolt + 2);
                    mesh.AddTriangle(bolt, bolt + 2, bolt + 5);
                    mesh.AddTriangle(bolt + 2, bolt + 3, bolt + 4);
                    mesh.AddTriangle(bolt + 2, bolt + 4, bolt + 5);
                    break;
                case PdaMissionKind.GlassMaze:
                    Stroke(mesh, center, radius, -0.8f, -0.9f, -0.8f, 0.9f, tint, width);
                    Stroke(mesh, center, radius, -0.8f, 0.9f, 0.8f, 0.9f, tint, width);
                    Stroke(mesh, center, radius, 0.8f, 0.9f, 0.8f, -0.9f, tint, width);
                    Stroke(mesh, center, radius, 0.8f, -0.9f, 0.2f, -0.9f, tint, width);
                    Stroke(mesh, center, radius, -0.2f, -0.9f, -0.2f, 0.3f, tint, width);
                    Stroke(mesh, center, radius, -0.2f, 0.3f, 0.25f, 0.3f, tint, width);
                    Stroke(mesh, center, radius, 0.25f, 0.3f, 0.25f, -0.3f, tint, width);
                    Stroke(mesh, center, radius, 0.25f, -0.3f, 0.8f, -0.3f, tint, width);
                    break;
                case PdaMissionKind.Switchboard:
                    for (int wire = 0; wire < 3; wire++)
                    {
                        float y = radius * (0.65f - wire * 0.65f);
                        Line(
                            mesh,
                            center + new Vector2(-0.75f * radius, y),
                            center + new Vector2(0.75f * radius, -y),
                            tint,
                            width
                        );
                        Quad(
                            mesh,
                            center + new Vector2(-0.75f * radius, y),
                            width * 1.7f,
                            width * 1.7f,
                            tint
                        );
                        Quad(
                            mesh,
                            center + new Vector2(0.75f * radius, -y),
                            width * 1.7f,
                            width * 1.7f,
                            tint
                        );
                    }
                    break;
                case PdaMissionKind.TelephoneLine:
                    Arc(
                        mesh,
                        center + Vector2.right * radius * 0.25f,
                        radius * 0.75f,
                        130f,
                        230f,
                        tint,
                        radius * 0.2f
                    );
                    Stroke(mesh, center, radius, -0.3f, 0.52f, -0.05f, 0.74f, tint, radius * 0.26f);
                    Stroke(
                        mesh,
                        center,
                        radius,
                        -0.3f,
                        -0.52f,
                        -0.05f,
                        -0.74f,
                        tint,
                        radius * 0.26f
                    );
                    Arc(
                        mesh,
                        center + Vector2.right * radius * 0.15f,
                        radius * 0.38f,
                        -52f,
                        52f,
                        tint,
                        radius * 0.16f
                    );
                    Arc(
                        mesh,
                        center + Vector2.right * radius * 0.15f,
                        radius * 0.74f,
                        -52f,
                        52f,
                        tint,
                        radius * 0.16f
                    );
                    break;
                default:
                    Quad(mesh, center, radius * 1.5f, radius * 1.5f, tint);
                    Quad(mesh, center, radius, radius, new Color(0.02f, 0.05f, 0.035f));
                    break;
            }

            // 흐린 아이콘 위 한가운데에 큰 체크를 그린다. 어두운 테두리를 먼저 깔아 어느 색 위에서도 보이게 한다.
            if (completed && check)
            {
                var outline = new Color(0.01f, 0.03f, 0.02f);
                var checkColor = new Color(0.54f, 1f, 0.73f);
                float checkWidth = width * 1.6f;
                for (int pass = 0; pass < 2; pass++)
                {
                    Color color = pass == 0 ? outline : checkColor;
                    float stroke = pass == 0 ? checkWidth * 1.9f : checkWidth;
                    Stroke(mesh, center, radius, -0.6f, 0.02f, -0.16f, -0.45f, color, stroke);
                    Stroke(mesh, center, radius, -0.16f, -0.45f, 0.66f, 0.55f, color, stroke);
                }
            }
        }

        private static void Disc(
            UnityEngine.UI.VertexHelper mesh,
            Vector2 center,
            float radius,
            Color tint
        )
        {
            int start = mesh.currentVertCount;
            mesh.AddVert(center, tint, Vector2.zero);
            const int Segments = 32;
            for (int i = 0; i <= Segments; i++)
            {
                float angle = i * Mathf.PI * 2f / Segments;
                mesh.AddVert(
                    center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius,
                    tint,
                    Vector2.zero
                );
                if (i > 0)
                {
                    mesh.AddTriangle(start, start + i, start + i + 1);
                }
            }
        }

        private static void Stroke(
            UnityEngine.UI.VertexHelper mesh,
            Vector2 center,
            float scale,
            float x1,
            float y1,
            float x2,
            float y2,
            Color tint,
            float width
        )
        {
            Line(
                mesh,
                center + new Vector2(x1, y1) * scale,
                center + new Vector2(x2, y2) * scale,
                tint,
                width
            );
        }

        private static void Arc(
            UnityEngine.UI.VertexHelper mesh,
            Vector2 center,
            float radius,
            float from,
            float to,
            Color tint,
            float width
        )
        {
            int segments = Mathf.Max(4, Mathf.CeilToInt((to - from) / 15f));
            for (int index = 0; index < segments; index++)
            {
                float a = Mathf.Lerp(from, to, (float)index / segments) * Mathf.Deg2Rad;
                float b = Mathf.Lerp(from, to, (float)(index + 1) / segments) * Mathf.Deg2Rad;
                Line(
                    mesh,
                    center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius,
                    center + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * radius,
                    tint,
                    width
                );
            }
        }

        private static void Line(
            UnityEngine.UI.VertexHelper mesh,
            Vector2 start,
            Vector2 end,
            Color tint,
            float width
        )
        {
            Vector2 normal =
                new Vector2(start.y - end.y, end.x - start.x).normalized * width * 0.5f;
            int index = mesh.currentVertCount;
            mesh.AddVert(start - normal, tint, Vector2.zero);
            mesh.AddVert(start + normal, tint, Vector2.zero);
            mesh.AddVert(end + normal, tint, Vector2.zero);
            mesh.AddVert(end - normal, tint, Vector2.zero);
            mesh.AddTriangle(index, index + 1, index + 2);
            mesh.AddTriangle(index, index + 2, index + 3);
        }

        private static void Quad(
            UnityEngine.UI.VertexHelper mesh,
            Vector2 center,
            float width,
            float height,
            Color tint
        )
        {
            Line(
                mesh,
                center + Vector2.left * width * 0.5f,
                center + Vector2.right * width * 0.5f,
                tint,
                height
            );
        }
    }
}
