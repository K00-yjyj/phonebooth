using UnityEngine;

namespace FactoryEscape.Missions
{
    [RequireComponent(typeof(LineRenderer))]
    public sealed class CableTubeRenderer : MonoBehaviour
    {
        private const int Sides = 12;
        private LineRenderer _path;
        private Mesh _mesh;
        private Vector3[] _points;
        private Vector3[] _vertices;
        private Vector3[] _normals;
        private bool _hasGeometry;

        private void Awake()
        {
            _path = GetComponent<LineRenderer>();
            _points = new Vector3[_path.positionCount];
            _vertices = new Vector3[_points.Length * (Sides + 1)];
            _normals = new Vector3[_vertices.Length];
            var uv = new Vector2[_vertices.Length];
            var indices = new int[(_points.Length - 1) * Sides * 6];
            for (int row = 0; row < _points.Length; row++)
            {
                for (int side = 0; side <= Sides; side++)
                {
                    int index = row * (Sides + 1) + side;
                    uv[index] = new Vector2(side / (float)Sides, row / (float)(_points.Length - 1));
                    if (row == _points.Length - 1 || side == Sides)
                    {
                        continue;
                    }
                    int triangle = (row * Sides + side) * 6;
                    indices[triangle] = index;
                    indices[triangle + 1] = index + Sides + 1;
                    indices[triangle + 2] = index + 1;
                    indices[triangle + 3] = index + 1;
                    indices[triangle + 4] = index + Sides + 1;
                    indices[triangle + 5] = index + Sides + 2;
                }
            }
            _mesh = new Mesh { name = "Dynamic round cable" };
            _mesh.MarkDynamic();
            _mesh.vertices = _vertices;
            _mesh.uv = uv;
            _mesh.triangles = indices;
            var tube = new GameObject("Round cable surface");
            tube.transform.SetParent(transform, false);
            tube.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = tube.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _path.sharedMaterial;
            renderer.shadowCastingMode = _path.shadowCastingMode;
            renderer.receiveShadows = _path.receiveShadows;
            _path.enabled = false;
        }

        private void LateUpdate()
        {
            bool changed = !_hasGeometry;
            for (int i = 0; i < _points.Length; i++)
            {
                Vector3 point = _path.GetPosition(i);
                if (_path.useWorldSpace)
                {
                    point = transform.InverseTransformPoint(point);
                }
                changed |= (_points[i] - point).sqrMagnitude > .00000001f;
                _points[i] = point;
            }
            if (!changed)
            {
                return;
            }
            _hasGeometry = true;
            for (int row = 0; row < _points.Length; row++)
            {
                Vector3 tangent = (
                    _points[Mathf.Min(row + 1, _points.Length - 1)] - _points[Mathf.Max(row - 1, 0)]
                ).normalized;
                Vector3 axis =
                    Mathf.Abs(Vector3.Dot(tangent, Vector3.forward)) > .95f
                        ? Vector3.up
                        : Vector3.forward;
                Vector3 right = Vector3.Cross(tangent, axis).normalized;
                Vector3 up = Vector3.Cross(right, tangent).normalized;
                for (int side = 0; side <= Sides; side++)
                {
                    float angle = side * Mathf.PI * 2f / Sides;
                    Vector3 normal = right * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                    int index = row * (Sides + 1) + side;
                    _vertices[index] = _points[row] + normal * (_path.widthMultiplier * .5f);
                    _normals[index] = normal;
                }
            }
            _mesh.vertices = _vertices;
            _mesh.normals = _normals;
            _mesh.RecalculateBounds();
        }

        private void OnDestroy()
        {
            if (_mesh != null)
            {
                Destroy(_mesh);
            }
        }
    }
}
