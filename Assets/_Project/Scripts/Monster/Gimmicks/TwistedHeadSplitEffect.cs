using UnityEngine;

namespace FactoryEscape.Monster
{
    // TwistedHead가 갈라지고 합쳐질 때 몸 둘레에 터지는 보라색 번개·불꽃과 살점(S15P31E107-590).
    // 프리팹 없이 코드로 만든다. 머티리얼은 빌드에 셰이더가 빠지지 않게 에셋으로 받아 쓴다.
    public static class TwistedHeadSplitEffect
    {
        private const int ArcCount = 5;
        private const int ArcPoints = 8;
        private const float Lifetime = 0.9f;
        private static readonly Color _spark = new Color(0.75f, 0.45f, 1f, 1f);
        private static readonly Color _flesh = new Color(0.45f, 0.08f, 0.08f, 1f);

        public static void Play(Vector3 center, float height, Material material)
        {
            if (material == null)
            {
                return;
            }

            var root = new GameObject("TwistedHeadSplitEffect");
            root.transform.position = center;
            CreateBurst(root.transform, material, _spark, 90, 7f, 0.06f, 0f, height);
            CreateBurst(root.transform, material, _flesh, 25, 4f, 0.1f, 1f, height);
            var arcs = root.AddComponent<Arcs>();
            arcs.Setup(material, height);
            Object.Destroy(root, Lifetime + 1.2f);
        }

        private static void CreateBurst(
            Transform parent,
            Material material,
            Color color,
            int count,
            float speed,
            float size,
            float gravity,
            float height
        )
        {
            var burst = new GameObject("Burst");
            burst.transform.SetParent(parent, false);
            burst.transform.localPosition = Vector3.up * (height * 0.55f);
            var particles = burst.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = particles.main;
            main.duration = 0.2f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
            main.startColor = color;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = particles.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = height * 0.25f;

            var renderer = burst.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.04f;
            particles.Play();
        }

        // 몸 둘레를 감는 들쭉날쭉한 번개. 매 프레임 모양을 바꾸며 흐려진다.
        private sealed class Arcs : MonoBehaviour
        {
            private readonly LineRenderer[] _lines = new LineRenderer[ArcCount];
            private float _height;
            private float _age;

            public void Setup(Material material, float height)
            {
                _height = height;
                for (int i = 0; i < ArcCount; i++)
                {
                    var arc = new GameObject("Arc");
                    arc.transform.SetParent(transform, false);
                    var line = arc.AddComponent<LineRenderer>();
                    line.sharedMaterial = material;
                    line.positionCount = ArcPoints;
                    line.useWorldSpace = true;
                    line.widthMultiplier = 0.035f;
                    line.startColor = _spark;
                    line.endColor = _spark;
                    _lines[i] = line;
                }
            }

            private void Update()
            {
                _age += Time.deltaTime;
                float fade = Mathf.Clamp01(1f - _age / Lifetime);
                foreach (LineRenderer line in _lines)
                {
                    line.enabled = fade > 0f;
                    if (fade <= 0f)
                    {
                        continue;
                    }

                    Color color = _spark;
                    color.a = fade;
                    line.startColor = color;
                    line.endColor = color;
                    Vector3 from = Point();
                    Vector3 to = Point();
                    for (int p = 0; p < ArcPoints; p++)
                    {
                        float t = p / (ArcPoints - 1f);
                        Vector3 jitter =
                            Random.insideUnitSphere * (0.18f * Mathf.Sin(t * Mathf.PI));
                        line.SetPosition(p, Vector3.Lerp(from, to, t) + jitter);
                    }
                }
            }

            private Vector3 Point()
            {
                Vector2 ring = Random.insideUnitCircle.normalized * 0.45f;
                return transform.position
                    + new Vector3(ring.x, Random.Range(0.2f, 1f) * _height, ring.y);
            }
        }
    }
}
