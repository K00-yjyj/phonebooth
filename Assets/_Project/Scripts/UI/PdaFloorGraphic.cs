using UnityEngine;
using UnityEngine.Localization.Components;
using UnityEngine.Localization.SmartFormat.PersistentVariables;

namespace FactoryEscape.UI
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PdaFloorGraphic : UnityEngine.UI.MaskableGraphic
    {
        [SerializeField]
        private LocalizeStringEvent _label;

        [SerializeField]
        private GameObject _currentLabel;

        [SerializeField]
        private GameObject _viewingLabel;

        [SerializeField]
        private bool _flat;
        private bool _selected;
        private bool _current;
        private bool _repair;
        private int _floor = -1;

        public bool Selected => _selected;
        public bool Current => _current;

        public void ShowMissions(bool selected)
        {
            if (_label.StringReference.TableEntryReference.Key != "pdaMissionTab")
            {
                _label.StringReference.SetReference("Frontend", "pdaMissionTab");
            }
            Show(_floor, selected, false);
        }

        public void Show(int floor, bool selected, bool current, bool repair = false)
        {
            if (_floor != floor)
            {
                _floor = floor;
                ((IntVariable)_label.StringReference["floor"]).Value = floor + 1;
            }
            _currentLabel.SetActive(current && !_flat);
            _viewingLabel.SetActive(selected && !current && !_flat);
            if (_selected != selected || _current != current || _repair != repair || repair)
            {
                _selected = selected;
                _current = current;
                _repair = repair;
                SetVerticesDirty();
            }
        }

        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper mesh)
        {
            mesh.Clear();
            if (_flat)
            {
                Rect bounds = rectTransform.rect;
                Vector2 min = bounds.min + Vector2.one * 3f;
                Vector2 max = bounds.max - Vector2.one * 3f;
                Color border = _selected
                    ? new Color(0.33f, 1f, 0.63f)
                    : new Color(0.18f, 0.6f, 0.36f);
                if (_repair)
                {
                    border = new Color(0.84f, 0.69f, 0.36f);
                    border.a = Mathf.Repeat(Time.unscaledTime, 0.8f) < 0.45f ? 1f : 0.28f;
                }
                float thickness = _selected ? 2.5f : 1.5f;
                Edge(mesh, min, new Vector2(max.x, min.y), border, thickness);
                Edge(mesh, new Vector2(max.x, min.y), max, border, thickness);
                Edge(mesh, max, new Vector2(min.x, max.y), border, thickness);
                Edge(mesh, new Vector2(min.x, max.y), min, border, thickness);
                return;
            }
            float scale = Mathf.Min(rectTransform.rect.width / 230f, 1f);
            var left = new Vector2(-88f, 8f) * scale;
            var top = new Vector2(-28f, 35f) * scale;
            var right = new Vector2(32f, 8f) * scale;
            var bottom = new Vector2(-28f, -19f) * scale;
            var drop = new Vector2(0f, -24f) * scale;
            var tint = _selected ? new Color(0.33f, 1f, 0.63f) : new Color(0.18f, 0.7f, 0.4f);
            if (_current && !_selected)
            {
                tint = new Color(0.33f, 1f, 0.63f);
            }
            if (_repair)
            {
                tint = new Color(0.84f, 0.69f, 0.36f);
                tint.a = Mathf.Repeat(Time.unscaledTime, 0.8f) < 0.45f ? 1f : 0.28f;
            }
            if (_selected)
            {
                int index = mesh.currentVertCount;
                mesh.AddVert(left, new Color(0.08f, 0.6f, 0.25f, 0.25f), Vector2.zero);
                mesh.AddVert(top, new Color(0.08f, 0.6f, 0.25f, 0.25f), Vector2.zero);
                mesh.AddVert(right, new Color(0.08f, 0.6f, 0.25f, 0.25f), Vector2.zero);
                mesh.AddVert(bottom, new Color(0.08f, 0.6f, 0.25f, 0.25f), Vector2.zero);
                mesh.AddTriangle(index, index + 1, index + 2);
                mesh.AddTriangle(index, index + 2, index + 3);
            }
            float width = _selected ? 3f : 2f;
            Edge(mesh, left, top, tint, width);
            Edge(mesh, top, right, tint, width);
            Edge(mesh, right, bottom, tint, width);
            Edge(mesh, bottom, left, tint, width);
            Edge(mesh, left, left + drop, tint, width);
            Edge(mesh, right, right + drop, tint, width);
            Edge(mesh, bottom, bottom + drop, tint, width);
            Edge(mesh, left + drop, bottom + drop, tint, width);
            Edge(mesh, bottom + drop, right + drop, tint, width);
            Edge(mesh, top, top + drop, new Color(tint.r, tint.g, tint.b, 0.35f), 1f);
            Edge(mesh, top + drop, left + drop, new Color(tint.r, tint.g, tint.b, 0.35f), 1f);
            Edge(mesh, top + drop, right + drop, new Color(tint.r, tint.g, tint.b, 0.35f), 1f);
            if (_current)
            {
                var center = right + drop * 0.7f;
                for (int part = 0; part < 12; part++)
                {
                    float angle = part * Mathf.PI / 6f;
                    float next = (part + 1) * Mathf.PI / 6f;
                    int index = mesh.currentVertCount;
                    mesh.AddVert(center, Color.white, Vector2.zero);
                    mesh.AddVert(
                        center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 5f,
                        Color.white,
                        Vector2.zero
                    );
                    mesh.AddVert(
                        center + new Vector2(Mathf.Cos(next), Mathf.Sin(next)) * 5f,
                        Color.white,
                        Vector2.zero
                    );
                    mesh.AddTriangle(index, index + 1, index + 2);
                }
            }
        }

        private static void Edge(
            UnityEngine.UI.VertexHelper mesh,
            Vector2 a,
            Vector2 b,
            Color tint,
            float width
        )
        {
            Vector2 normal = new Vector2(a.y - b.y, b.x - a.x).normalized * width * 0.5f;
            int index = mesh.currentVertCount;
            mesh.AddVert(a - normal, tint, Vector2.zero);
            mesh.AddVert(a + normal, tint, Vector2.zero);
            mesh.AddVert(b + normal, tint, Vector2.zero);
            mesh.AddVert(b - normal, tint, Vector2.zero);
            mesh.AddTriangle(index, index + 1, index + 2);
            mesh.AddTriangle(index, index + 2, index + 3);
        }
    }
}
