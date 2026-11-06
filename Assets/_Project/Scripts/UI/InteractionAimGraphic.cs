using UnityEngine;

namespace FactoryEscape.UI
{
    // 조준 중인 상호작용 대상 표시. 화면 중앙의 작은 원 조준점과 대상 충돌체 둘레의 모서리 테두리를 그린다.
    // 쓸 수 있는 대상은 연두색, 정보 안내만 있는 대상은 회백색이다.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class InteractionAimGraphic : UnityEngine.UI.MaskableGraphic
    {
        // 문·전화부스처럼 큰 충돌체는 테두리가 화면을 덮으므로 이 비율을 넘으면 조준점만 그린다.
        private const float MaxBracketFraction = 0.4f;

        private Collider _target;
        private Camera _view;
        private bool _available;

        public void SetTarget(Collider target, Camera view, bool available)
        {
            _target = target;
            _view = view;
            _available = available;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper vertices)
        {
            vertices.Clear();
            Vector2 center = rectTransform.rect.center;
            Color32 accent = new Color32(183, 222, 98, 255);
            Ring(vertices, center, 7f, 3f, new Color32(0, 0, 0, 200));
            Ring(vertices, center, 6f, 4f, _available ? accent : new Color32(224, 224, 224, 255));
            if (_target == null || _view == null)
            {
                return;
            }

            Bounds bounds = _target.bounds;
            Vector2 min = Vector2.positiveInfinity;
            Vector2 max = Vector2.negativeInfinity;
            var uiCamera =
                canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 point =
                    bounds.center
                    + Vector3.Scale(
                        bounds.extents,
                        new Vector3(
                            (corner & 1) == 0 ? -1f : 1f,
                            (corner & 2) == 0 ? -1f : 1f,
                            (corner & 4) == 0 ? -1f : 1f
                        )
                    );
                Vector3 screen = _view.WorldToScreenPoint(point);
                if (screen.z <= 0f)
                {
                    return;
                }
                RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    rectTransform,
                    screen,
                    uiCamera,
                    out Vector2 local
                );
                min = Vector2.Min(min, local);
                max = Vector2.Max(max, local);
            }
            Vector2 size = max - min;
            if (
                size.x > rectTransform.rect.width * MaxBracketFraction
                || size.y > rectTransform.rect.height * MaxBracketFraction
            )
            {
                return;
            }

            min -= Vector2.one * 5f;
            max += Vector2.one * 5f;
            for (int corner = 0; corner < 4; corner++)
            {
                bool right = (corner & 1) != 0;
                bool top = (corner & 2) != 0;
                float x = right ? max.x : min.x;
                float y = top ? max.y : min.y;
                Quad(vertices, new Rect(right ? x - 12f : x, y - 1f, 12f, 2f), accent);
                Quad(vertices, new Rect(x - 1f, top ? y - 12f : y, 2f, 12f), accent);
            }
        }

        private static void Ring(
            UnityEngine.UI.VertexHelper vertices,
            Vector2 center,
            float outerRadius,
            float innerRadius,
            Color32 tint
        )
        {
            const int Segments = 32;
            int start = vertices.currentVertCount;
            for (int segment = 0; segment <= Segments; segment++)
            {
                float angle = segment * (Mathf.PI * 2f / Segments);
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                vertices.AddVert(center + direction * innerRadius, tint, Vector2.zero);
                vertices.AddVert(center + direction * outerRadius, tint, Vector2.zero);
                if (segment > 0)
                {
                    int previous = start + (segment - 1) * 2;
                    vertices.AddTriangle(previous, previous + 2, previous + 3);
                    vertices.AddTriangle(previous, previous + 3, previous + 1);
                }
            }
        }

        private static void Quad(UnityEngine.UI.VertexHelper vertices, Rect rect, Color32 tint)
        {
            int start = vertices.currentVertCount;
            vertices.AddVert(new Vector3(rect.xMin, rect.yMin), tint, Vector2.zero);
            vertices.AddVert(new Vector3(rect.xMin, rect.yMax), tint, Vector2.zero);
            vertices.AddVert(new Vector3(rect.xMax, rect.yMax), tint, Vector2.zero);
            vertices.AddVert(new Vector3(rect.xMax, rect.yMin), tint, Vector2.zero);
            vertices.AddTriangle(start, start + 1, start + 2);
            vertices.AddTriangle(start, start + 2, start + 3);
        }
    }
}
