using System.Collections.Generic;
using FactoryEscape.Audio;
using UnityEngine;

namespace FactoryEscape.Monster
{
    // 바닥에 깔린 SpiderCrab 거미줄 모습(S15P31E107-582). 판정·동기화는 SpiderCrabWebLayer가 맡고 여기서는 그리기만 한다.
    // 방사형 실과 나선 실을 얇은 띠 메시로 만든다. 같은 번호면 모든 피어에서 같은 모양이다.
    // 충돌체가 없어 이동·시야·소리를 막지 않는다. 머티리얼은 반투명 Lit이라 어두운 곳에서는 거의 안 보이고 손전등에 비친다.
    public sealed class SpiderWebVisual : MonoBehaviour
    {
        private const int Spokes = 9;
        private const int Turns = 4;
        private const float StrandWidth = 0.012f;
        private const float FloorLift = 0.008f;
        private const float InnerRadius = 0.08f;

        private Mesh _mesh;

        public int Id { get; private set; }

        public static SpiderWebVisual Create(
            int id,
            Vector3 position,
            float yaw,
            float radius,
            Material material
        )
        {
            var web = new GameObject($"SpiderWeb_{id}");
            web.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            var visual = web.AddComponent<SpiderWebVisual>();
            visual.Id = id;
            visual._mesh = BuildMesh(id, radius);
            web.AddComponent<MeshFilter>().sharedMesh = visual._mesh;
            var renderer = web.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return visual;
        }

        // 3D 효과음을 그 자리에서 한 번 낸다. 효과음 음량 설정과 다른 층 먹먹함은 괴물 소리와 같게 적용한다.
        public static void PlaySound(
            AudioClip clip,
            Vector3 position,
            float volume,
            MonsterSettings settings
        )
        {
            var sourceObject = new GameObject($"SpiderWebSound_{clip.name}");
            sourceObject.transform.position = position;
            var source = sourceObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.spatialize = true;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1.5f;
            source.maxDistance = 22f;
            source.dopplerLevel = 0f;
            sourceObject.AddComponent<AudioVolumeBinding>();
            sourceObject.AddComponent<OtherFloorMuffle>().Setup(settings);
            source.PlayOneShot(clip, volume);
            Destroy(sourceObject, clip.length + 0.2f);
        }

        private void OnDestroy()
        {
            if (_mesh != null)
            {
                Destroy(_mesh);
            }
        }

        private static Mesh BuildMesh(int id, float radius)
        {
            var random = new System.Random(id * 7919 + 17);
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();

            var angles = new float[Spokes];
            var reach = new float[Spokes];
            for (int i = 0; i < Spokes; i++)
            {
                float jitter = (float)(random.NextDouble() - 0.5) * 0.45f;
                angles[i] = (i + jitter) / Spokes * Mathf.PI * 2f;
                reach[i] = radius * (0.85f + (float)random.NextDouble() * 0.15f);
                AddStrand(vertices, uvs, triangles, Vector3.zero, Point(angles[i], reach[i]));
            }

            // 나선 실: 방사형 실을 차례로 이으며 안쪽에서 바깥쪽으로 커진다. 실 사이는 안쪽으로 살짝 처진다.
            int steps = Spokes * Turns;
            Vector3 previous = Point(angles[0], InnerRadius);
            for (int step = 1; step <= steps; step++)
            {
                int spoke = step % Spokes;
                float t = (float)step / steps;
                float r = Mathf.Lerp(InnerRadius, reach[spoke] * 0.95f, t);
                Vector3 next = Point(angles[spoke], r);
                Vector3 middle = (previous + next) * 0.5f * 0.92f;
                AddStrand(vertices, uvs, triangles, previous, middle);
                AddStrand(vertices, uvs, triangles, middle, next);
                previous = next;
            }

            var mesh = new Mesh { name = $"SpiderWeb_{id}" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Vector3 Point(float angle, float r)
        {
            return new Vector3(Mathf.Cos(angle) * r, FloorLift, Mathf.Sin(angle) * r);
        }

        private static void AddStrand(
            List<Vector3> vertices,
            List<Vector2> uvs,
            List<int> triangles,
            Vector3 a,
            Vector3 b
        )
        {
            Vector3 along = b - a;
            if (along.sqrMagnitude < 1e-6f)
            {
                return;
            }

            Vector3 side = Vector3.Cross(Vector3.up, along).normalized * (StrandWidth * 0.5f);
            int start = vertices.Count;
            vertices.Add(a - side);
            vertices.Add(a + side);
            vertices.Add(b + side);
            vertices.Add(b - side);
            uvs.Add(new Vector2(0f, 0f));
            uvs.Add(new Vector2(1f, 0f));
            uvs.Add(new Vector2(1f, 1f));
            uvs.Add(new Vector2(0f, 1f));
            triangles.Add(start);
            triangles.Add(start + 2);
            triangles.Add(start + 1);
            triangles.Add(start);
            triangles.Add(start + 3);
            triangles.Add(start + 2);
        }
    }
}
