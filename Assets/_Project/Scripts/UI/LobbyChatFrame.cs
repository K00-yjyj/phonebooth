using UnityEngine;
using UnityEngine.UI;

namespace FactoryEscape.UI
{
    // 서류철 크기가 바뀌어도 얇은 테두리와 둥근 모서리가 유지되는 채팅창 배경.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class LobbyChatFrame : MaskableGraphic
    {
        [SerializeField]
        private float _cornerRadius = 18;

        [SerializeField]
        private float _borderWidth = 1.7f;

        [SerializeField]
        private Color _borderColor = new(.58f, .54f, .45f, .8f);

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            var rect = GetPixelAdjustedRect();
            var radius = Mathf.Min(_cornerRadius, Mathf.Min(rect.width, rect.height) * .5f);
            var inner = new Rect(
                rect.x + _borderWidth,
                rect.y + _borderWidth,
                Mathf.Max(0, rect.width - 2 * _borderWidth),
                Mathf.Max(0, rect.height - 2 * _borderWidth)
            );
            const int Points = 36;
            for (var i = 0; i < Points; i++)
            {
                vertices.AddVert(Point(rect, radius, i), _borderColor, Vector2.zero);
                vertices.AddVert(
                    Point(inner, Mathf.Max(0, radius - _borderWidth), i),
                    color,
                    Vector2.zero
                );
            }
            vertices.AddVert(rect.center, color, Vector2.zero);
            for (var i = 0; i < Points; i++)
            {
                var next = (i + 1) % Points;
                vertices.AddTriangle(i * 2, next * 2, i * 2 + 1);
                vertices.AddTriangle(next * 2, next * 2 + 1, i * 2 + 1);
                vertices.AddTriangle(Points * 2, i * 2 + 1, next * 2 + 1);
            }
        }

        private static Vector2 Point(Rect rect, float radius, int index)
        {
            var corner = index / 9;
            var angle = (-90 + corner * 90 + index % 9 * 90f / 8) * Mathf.Deg2Rad;
            var center = new Vector2(
                corner < 2 ? rect.xMax - radius : rect.xMin + radius,
                corner == 0 || corner == 3 ? rect.yMin + radius : rect.yMax - radius
            );
            return center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }
    }
}
