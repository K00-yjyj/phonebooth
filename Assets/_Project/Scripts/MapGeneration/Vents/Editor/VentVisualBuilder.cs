using UnityEditor;
using UnityEngine;

namespace FactoryEscape.MapGeneration.Vents.Editor
{
    // VentModule.prefab 의 Visual/Cover 안쪽을 프로토타입 큐브에서 실제 환풍구 아트로 바꾼다.
    //
    // Cover 게임오브젝트 자체는 절대 지우지 않는다. MonsterVent._cover 가 이 트랜스폼을
    // 직렬화 참조해서 괴물이 지나갈 때 흔드는 연출에 쓴다. 지우면 참조가 null 이 되고
    // 코드가 null 체크로 조용히 넘어가므로, 에러 없이 흔들림 연출만 사라진다.
    public static class VentVisualBuilder
    {
        private const string PrefabPath =
            "Assets/_Project/Prefabs/Environment/Vents/VentModule.prefab";
        private const string VisualPath = "Visual";
        private const string CoverPath = "Visual/Cover";

        // 프로토타입 시절 큐브 액자와, 재질이 회색으로 덮여 민짜로 보이는 덕트.
        // 어떤 스크립트도 참조하지 않는 걸 확인하고 지운다(참조는 Cover 하나뿐).
        private static readonly string[] _prototypeLeftovers =
        {
            "FrameLeft",
            "FrameRight",
            "FrameTop",
            "AirductVisual",
        };
        private const string ArtChildName = "VentArt";

        // CollisionRoot 의 BoxCollider 는 1.4 x 2.0 이다. 테두리가 보이도록 그보다 조금 작게 맞춘다.
        private const float TargetWidth = 1.12f;
        private const float TargetHeight = 1.72f;

        // 벽면(z=0)보다 방 쪽으로 튀어나오게 둔다. 벽마다 표면 보정이 0.06~0.13m 씩 달라서
        // (VentAdapter 로그 참고) 너무 작게 잡으면 문짝 안에 파묻혀 안 보인다.
        private const float FrontGap = 0.06f;

        // CollisionRoot 의 BoxCollider 깊이가 0.5 다. 원통형 덕트를 그대로 넣으면 벽을 뚫고
        // 뒤로 1m 넘게 나가므로, 가로세로와 따로 깊이만 눌러 벽 두께 안에 넣는다.
        private const float MaxDepth = 0.3f;

        // 후보를 메뉴에서 바로 갈아끼워 비교한다. 정한 뒤에는 쓰는 것만 남겨도 된다.
        [MenuItem("Tools/PHONE BOOTH/Vents/Art/1 Office 그릴 A")]
        public static void ApplyOfficeGridA()
        {
            Apply(
                "Assets/ThirdParty/OfficeAndPoliceStation/Prefabs/Props/Airventilation_grid_A.prefab"
            );
        }

        [MenuItem("Tools/PHONE BOOTH/Vents/Art/2 Office 그릴 B")]
        public static void ApplyOfficeGridB()
        {
            Apply(
                "Assets/ThirdParty/OfficeAndPoliceStation/Prefabs/Props/Airventilation_grid_B.prefab"
            );
        }

        [MenuItem("Tools/PHONE BOOTH/Vents/Art/3 SciFi 덕트 벤트")]
        public static void ApplyDuctVent()
        {
            Apply("Assets/ThirdParty/SciFiWarehouseKit/Prefabs/Props/Ducts/Duct Vent.prefab");
        }

        [MenuItem("Tools/PHONE BOOTH/Vents/Art/4 HorrorKit 철망")]
        public static void ApplySteelFencing()
        {
            Apply("Assets/ThirdParty/MODULAR_HORROR_ASSET/Prefabs/Steel_fencing.prefab");
        }

        [MenuItem("Tools/PHONE BOOTH/Vents/Art/5 HorrorKit 팬 (현재)")]
        public static void ApplyHorrorFan()
        {
            Apply("Assets/ThirdParty/MODULAR_HORROR_ASSET/Prefabs/Ventilation.prefab");
        }

        private static void Apply(string artPath)
        {
            GameObject artPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(artPath);
            if (artPrefab == null)
            {
                Debug.LogError($"[VentVisual] 아트 프리팹을 찾을 수 없습니다: {artPath}");
                return;
            }

            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                Transform cover = root.transform.Find(CoverPath);
                if (cover == null)
                {
                    Debug.LogError($"[VentVisual] {CoverPath} 를 찾을 수 없습니다.");
                    return;
                }

                StripPrototypeMesh(cover);
                RemoveExistingArt(cover);
                RemoveLeftovers(root.transform.Find(VisualPath));

                var art = (GameObject)PrefabUtility.InstantiatePrefab(artPrefab, cover);
                art.name = ArtChildName;
                art.transform.localScale = Vector3.one;
                art.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);

                DisableColliders(art);

                if (!TryGetLocalBounds(cover, art.transform, out Bounds unrotated))
                {
                    Debug.LogError(
                        "[VentVisual] 아트에 Renderer 가 없어 크기를 맞추지 못했습니다."
                    );
                    return;
                }

                // 그릴은 한 축으로 납작하다. 그 축이 면의 법선이므로 Z(방 쪽)로 돌려 벽에 붙인다.
                // 천장용으로 만들어진 모델은 Y 가 납작해서 그대로 두면 바닥을 보고 눕는다.
                Vector3 euler = FaceEuler(unrotated.size);
                art.transform.localRotation = Quaternion.Euler(euler);

                if (!TryGetLocalBounds(cover, art.transform, out Bounds raw))
                {
                    Debug.LogError("[VentVisual] 회전 후 범위를 재지 못했습니다.");
                    return;
                }

                Vector3 scale = FitScale(raw.size);
                art.transform.localScale = scale;

                if (!TryGetLocalBounds(cover, art.transform, out Bounds fitted))
                {
                    Debug.LogError("[VentVisual] 크기 조정 후 범위를 다시 재지 못했습니다.");
                    return;
                }

                var target = new Vector3(0f, 0f, FrontGap - fitted.extents.z);
                art.transform.localPosition += target - fitted.center;

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Debug.Log(
                    $"[VentVisual] {System.IO.Path.GetFileNameWithoutExtension(artPath)} | "
                        + $"원본 {unrotated.size:F2} -> 회전 {euler:F0} -> {raw.size:F2} -> "
                        + $"배율 {scale:F3} -> 최종 {fitted.size:F2}, "
                        + $"로컬 위치 {art.transform.localPosition:F3}"
                );
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
        }

        // 프로토타입 큐브의 메시만 떼고 Cover 자체는 남긴다. 스케일도 1 로 되돌려
        // 자식 아트가 1.12 x 1.72 라는 원래 의도대로 들어가게 한다.
        private static void StripPrototypeMesh(Transform cover)
        {
            cover.localScale = Vector3.one;
            var renderer = cover.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                Object.DestroyImmediate(renderer, true);
            }

            var filter = cover.GetComponent<MeshFilter>();
            if (filter != null)
            {
                Object.DestroyImmediate(filter, true);
            }
        }

        private static void RemoveLeftovers(Transform visual)
        {
            if (visual == null)
            {
                return;
            }

            foreach (string leftover in _prototypeLeftovers)
            {
                Transform found = visual.Find(leftover);
                if (found != null)
                {
                    Object.DestroyImmediate(found.gameObject, true);
                }
            }
        }

        private static void RemoveExistingArt(Transform cover)
        {
            Transform existing = cover.Find(ArtChildName);
            if (existing != null)
            {
                Object.DestroyImmediate(existing.gameObject, true);
            }
        }

        // 아트에 딸려 온 콜라이더를 끈다. 실제 충돌은 CollisionRoot 의 BoxCollider 가 담당한다.
        //
        // 지우지 않고 끄는 이유: VentArt 는 중첩 프리팹 인스턴스라 원본 컴포넌트를 삭제할 수 없다.
        // 삭제를 시도하면 조용히 남아서, 환풍구 배치 때 진입 공간 검사(OverlapBox)에 걸려
        // "진입 공간이 Cube.001 과 겹칩니다" 로 배치가 통째로 실패한다.
        // PlaceAirduct 도 같은 이유로 enabled = false 를 쓴다.
        private static void DisableColliders(GameObject target)
        {
            foreach (Collider collider in target.GetComponentsInChildren<Collider>(true))
            {
                collider.enabled = false;
            }
        }

        // 가장 짧은 축을 Z 로 보낸다. 이미 Z 가 가장 짧으면 돌리지 않는다.
        private static Vector3 FaceEuler(Vector3 size)
        {
            if (size.y <= size.x && size.y <= size.z)
            {
                return new Vector3(-90f, 0f, 0f);
            }

            if (size.x <= size.y && size.x <= size.z)
            {
                return new Vector3(0f, 90f, 0f);
            }

            return Vector3.zero;
        }

        // 가로세로는 비율을 지켜 같은 배율로 줄이고, 깊이만 따로 눌러 벽 안에 넣는다.
        private static Vector3 FitScale(Vector3 size)
        {
            float byWidth = size.x > 0.0001f ? TargetWidth / size.x : 1f;
            float byHeight = size.y > 0.0001f ? TargetHeight / size.y : 1f;
            float face = Mathf.Min(byWidth, byHeight);
            float byDepth = size.z > 0.0001f ? MaxDepth / size.z : 1f;
            return new Vector3(face, face, Mathf.Min(face, byDepth));
        }

        // VentPrototypeBuilder 와 같은 방식. 월드 바운즈의 여덟 꼭짓점을 기준 공간으로 옮겨 감싼다.
        private static bool TryGetLocalBounds(Transform space, Transform target, out Bounds bounds)
        {
            bounds = default;
            bool found = false;
            foreach (Renderer renderer in target.GetComponentsInChildren<Renderer>(true))
            {
                Bounds world = renderer.bounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    var point = new Vector3(
                        (corner & 1) == 0 ? world.min.x : world.max.x,
                        (corner & 2) == 0 ? world.min.y : world.max.y,
                        (corner & 4) == 0 ? world.min.z : world.max.z
                    );
                    Vector3 local = space.InverseTransformPoint(point);
                    if (found)
                    {
                        bounds.Encapsulate(local);
                    }
                    else
                    {
                        bounds = new Bounds(local, Vector3.zero);
                        found = true;
                    }
                }
            }

            return found;
        }
    }
}
