using System.Linq;
using FactoryEscape.Telephone;
using FactoryEscape.UI;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace FactoryEscape.Hiding.Editor
{
    // 오피스 에셋의 Closet_A(안이 빈 옷장)로 숨는 캐비닛 프리팹을 만든다. 원본은 얕고 충돌체가 꽉 찬 상자라
    // 몸통을 뒤로 늘려 사람이 들어갈 깊이를 만들고, 충돌은 뒤·옆·위 판과 문짝으로 다시 짠다.
    // 다시 만들면 프리팹을 덮어쓰므로 손으로 고친 값은 이 코드에 옮긴다.
    public static class HidingCabinetBuilder
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Hiding/HidingCabinet.prefab";
        private const string ModelPath =
            "Assets/ThirdParty/OfficeAndPoliceStation/Prefabs/Props/Furniture/Closet_A.prefab";
        private const string BoothPath = "Assets/_Project/Prefabs/Telephone/TelephoneBooth.prefab";
        private const string NetworkPrefabsPath =
            "Assets/_Project/Settings/Networking/DefaultNetworkPrefabs.asset";
        private const string SlatTexturePath =
            "Assets/_Project/Art/Materials/Hiding/CabinetSlats.png";
        private const string SlatMaterialPath =
            "Assets/_Project/Art/Materials/Hiding/CabinetSlats.mat";

        // 가로 살 한 칸(텍스처 한 바퀴) 가운데 뚫린 비율과, 유리판 높이(UV 0.86, 1.87 m)에 들어갈 살 수. 살 간격 약 5 cm, 틈 약 1.2 cm.
        private const float SlatGap = 0.25f;
        private const float SlatCount = 37f;
        private const float GlassUvHeight = 0.86f;

        // 뒤판은 원점 뒤 0.4m, 앞면(문)은 0.55m. 전화부스 자리 몸통 검사(문 쪽 -0.3~0.5m)와 비슷하게 맞춘다.
        private const float Back = -0.4f;
        private const float Front = 0.55f;
        private const float Wall = 0.05f;

        // 원본 옷장(1.56m)을 전화부스 자리 폭 검사(1.0m)에 가깝게 좁힌다. 안쪽 1.0m면 플레이어(지름 0.7m)가 들어간다.
        private const float Width = 1.12f;

        [MenuItem("Tools/PHONE BOOTH/Hiding/Build Hiding Cabinet")]
        public static void Build()
        {
            // 플레이 중에 만들면 붙인 컴포넌트의 Awake가 빈 필드로 먼저 돌아 꺼진 채 저장된다.
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("[HidingCabinetBuilder] 플레이를 멈춘 뒤 다시 만드세요.");
                return;
            }

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var booth = AssetDatabase.LoadAssetAtPath<GameObject>(BoothPath);
            var root = new GameObject("HidingCabinet");
            try
            {
                var visual = (GameObject)PrefabUtility.InstantiatePrefab(model);
                PrefabUtility.UnpackPrefabInstance(
                    visual,
                    PrefabUnpackMode.Completely,
                    InteractionMode.AutomatedAction
                );
                visual.name = "Visual";
                visual.transform.SetParent(root.transform, false);
                foreach (var collider in visual.GetComponentsInChildren<Collider>())
                {
                    Object.DestroyImmediate(collider);
                }

                // 몸통·문짝·유리를 같은 비율로 좁히고, 몸통만 뒤로 늘린 뒤 문짝·유리를 새 앞면으로 민다.
                var body = visual.transform;
                var parts = body.Cast<Transform>().ToList();
                Bounds bodyBounds = body.GetComponent<MeshFilter>().sharedMesh.bounds;
                float widthScale = Width / bodyBounds.size.x;
                float depthScale = (Front - Back) / bodyBounds.size.z;
                float frontShift = Front - bodyBounds.max.z;
                foreach (var part in parts)
                {
                    part.SetParent(root.transform, false);
                    Vector3 position = part.localPosition;
                    part.localPosition = new Vector3(
                        position.x * widthScale,
                        position.y,
                        position.z + frontShift
                    );
                    part.localScale = new Vector3(widthScale, 1f, 1f);
                }

                body.localScale = new Vector3(widthScale, 1f, depthScale);
                body.localPosition = new Vector3(0f, 0f, Back - bodyBounds.min.z * depthScale);

                float width = Width;
                float height = bodyBounds.max.y;
                Transform left = null;
                Transform right = null;
                var doors = parts.Where(p => p.name.ToLowerInvariant().Contains("door")).ToList();
                Material doorMaterial = doors[0].GetComponent<Renderer>().sharedMaterial;
                foreach (var door in doors)
                {
                    var bounds = door.GetComponent<Renderer>().bounds;
                    bool isLeft = bounds.center.x < 0f;
                    var hinge = new GameObject(isLeft ? "LeftHinge" : "RightHinge").transform;
                    hinge.SetParent(root.transform, false);
                    hinge.localPosition = new Vector3(
                        isLeft ? bounds.min.x : bounds.max.x,
                        0f,
                        Front
                    );
                    door.SetParent(hinge, true);
                    var box = door.gameObject.AddComponent<BoxCollider>();
                    box.size = door.GetComponent<MeshFilter>().sharedMesh.bounds.size;
                    box.center = door.GetComponent<MeshFilter>().sharedMesh.bounds.center;
                    if (isLeft)
                    {
                        left = hinge;
                    }
                    else
                    {
                        right = hinge;
                    }
                }

                // 원본 문은 유리창 뒤가 문짝 판으로 막혀 있다. 문짝 모양은 끄고 유리 자리에 가로 살 판을,
                // 둘레에 얇은 테두리를 세워 살 사이로 밖이 조금 보이게 한다. 문짝 상자 충돌체는 그대로 둬서
                // 괴물 시야와 이동은 지금처럼 막는다. 멀리서는 밉맵 때문에 살 틈이 메워져 막힌 문처럼 보인다.
                Material slats = SlatMaterial(doorMaterial);
                foreach (var door in doors)
                {
                    var doorRenderer = door.GetComponent<Renderer>();
                    Bounds frame = doorRenderer.bounds;
                    doorRenderer.enabled = false;
                    var glass = door.GetComponentsInChildren<Renderer>()
                        .First(r => r != doorRenderer);
                    glass.sharedMaterials = Enumerable
                        .Repeat(slats, glass.sharedMaterials.Length)
                        .ToArray();
                    Bounds pane = glass.bounds;
                    var hinge = door.parent;
                    AddStrip(
                        hinge,
                        doorMaterial,
                        frame.min.x,
                        pane.min.x,
                        frame.min.y,
                        frame.max.y,
                        frame
                    );
                    AddStrip(
                        hinge,
                        doorMaterial,
                        pane.max.x,
                        frame.max.x,
                        frame.min.y,
                        frame.max.y,
                        frame
                    );
                    AddStrip(
                        hinge,
                        doorMaterial,
                        pane.min.x,
                        pane.max.x,
                        pane.max.y,
                        frame.max.y,
                        frame
                    );
                    AddStrip(
                        hinge,
                        doorMaterial,
                        pane.min.x,
                        pane.max.x,
                        frame.min.y,
                        pane.min.y,
                        frame
                    );
                }

                float depth = Front - Back;
                AddPanel(
                    root,
                    "BackPanel",
                    new Vector3(0f, height / 2f, Back + Wall / 2f),
                    new Vector3(width, height, Wall)
                );
                AddPanel(
                    root,
                    "LeftPanel",
                    new Vector3(-width / 2f + Wall / 2f, height / 2f, Back + depth / 2f),
                    new Vector3(Wall, height, depth)
                );
                AddPanel(
                    root,
                    "RightPanel",
                    new Vector3(width / 2f - Wall / 2f, height / 2f, Back + depth / 2f),
                    new Vector3(Wall, height, depth)
                );
                AddPanel(
                    root,
                    "TopPanel",
                    new Vector3(0f, height - Wall / 2f, Back + depth / 2f),
                    new Vector3(width, Wall, depth)
                );

                var boothDoor = booth.GetComponentInChildren<TelephoneBoothDoor>(true);
                var doorSettings = new SerializedObject(boothDoor);
                var boothAudio = (AudioSource)
                    doorSettings.FindProperty("_doorAudio").objectReferenceValue;
                var audio = Object.Instantiate(boothAudio.gameObject, root.transform, false);
                audio.name = "DoorAudio";
                audio.transform.localPosition = new Vector3(0f, 1.2f, Front);

                // 괴물 길찾기(NavMesh)는 충돌체를 모른다. 캐비닛 자리를 깎아 두지 않으면 조사하러 오다 닫힌 문을 통과해 들어온다.
                // 문 앞에서 노려보다 여는 자리(전화부스와 같은 1.15m 앞)는 깎인 범위 밖이다.
                var obstacle = root.AddComponent<UnityEngine.AI.NavMeshObstacle>();
                obstacle.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
                obstacle.center = new Vector3(0f, height / 2f, (Back + Front) / 2f);
                obstacle.size = new Vector3(width, height, Front - Back);
                obstacle.carving = true;

                // 문이 열리면 문짝이 옆판 바깥으로 젖혀져 안에서 닿지 않는다. 문틀 자리 트리거를 조작 대상으로 둔다.
                // 트리거라 이동과 괴물 시야(트리거 무시)는 막지 않는다.
                var doorway = new GameObject("Doorway");
                doorway.transform.SetParent(root.transform, false);
                var opening = doorway.AddComponent<BoxCollider>();
                opening.isTrigger = true;
                opening.center = new Vector3(0f, height / 2f, Front);
                opening.size = new Vector3(width - 2f * Wall, height - Wall, Wall);

                // 안에서 문을 보면 문짝 중심이 화면 가운데에서 32°를 넘어 일반 대상 판정에 안 잡힌다.
                // 전화부스처럼 조준 없이 고르고, 안내는 문 가운데에 띄운다.
                var anchor = new GameObject("HintAnchor").transform;
                anchor.SetParent(root.transform, false);
                anchor.localPosition = new Vector3(0f, 1.3f, Front);
                var hint = new SerializedObject(root.AddComponent<InteractionHint>());
                hint.FindProperty("_anchor").objectReferenceValue = anchor;
                hint.FindProperty("_requiresAim").boolValue = false;
                hint.ApplyModifiedPropertiesWithoutUndo();

                root.AddComponent<NetworkObject>();
                var cabinet = root.AddComponent<HidingCabinet>();
                var settings = new SerializedObject(cabinet);
                settings.FindProperty("_leftDoor").objectReferenceValue = left;
                settings.FindProperty("_rightDoor").objectReferenceValue = right;
                settings.FindProperty("_insideCenter").vector3Value = new Vector3(
                    0f,
                    0.9f,
                    (Back + Front) / 2f
                );
                settings.FindProperty("_insideSize").vector3Value = new Vector3(
                    width - 2f * Wall,
                    1.8f,
                    depth - Wall
                );
                settings.FindProperty("_audio").objectReferenceValue =
                    audio.GetComponent<AudioSource>();
                settings.FindProperty("_openClip").objectReferenceValue = doorSettings
                    .FindProperty("_openClip")
                    .objectReferenceValue;
                settings.FindProperty("_closeClip").objectReferenceValue = doorSettings
                    .FindProperty("_closeClip")
                    .objectReferenceValue;
                settings.ApplyModifiedPropertiesWithoutUndo();

                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(PrefabPath));
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Register(prefab);
                Debug.Log(
                    $"[HidingCabinetBuilder] {PrefabPath} 저장 (폭 {width:F2} m, 깊이 {depth:F2} m, 높이 {height:F2} m)"
                );
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // 문짝 테두리 한 변. 빌드 중에는 경첩이 돌지 않았으므로 월드 좌표를 그대로 경첩 기준으로 옮긴다.
        private static void AddStrip(
            Transform hinge,
            Material material,
            float minX,
            float maxX,
            float minY,
            float maxY,
            Bounds frame
        )
        {
            var strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(strip.GetComponent<Collider>());
            strip.name = "FrameStrip";
            strip.transform.SetParent(hinge, true);
            strip.transform.position = new Vector3(
                (minX + maxX) / 2f,
                (minY + maxY) / 2f,
                frame.center.z
            );
            strip.transform.localScale = new Vector3(maxX - minX, maxY - minY, frame.size.z);
            strip.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static Material SlatMaterial(Material door)
        {
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(SlatTexturePath));
            const int Rows = 64;
            var texture = new Texture2D(4, Rows, TextureFormat.RGBA32, false);
            for (int y = 0; y < Rows; y++)
            {
                bool gap = y < Rows * SlatGap;
                var color = gap ? new Color(0f, 0f, 0f, 0f) : new Color(0.32f, 0.33f, 0.34f, 1f);
                for (int x = 0; x < 4; x++)
                {
                    texture.SetPixel(x, y, color);
                }
            }

            System.IO.File.WriteAllBytes(SlatTexturePath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(SlatTexturePath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(SlatTexturePath);
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.SaveAndReimport();

            var material = AssetDatabase.LoadAssetAtPath<Material>(SlatMaterialPath);
            if (material == null)
            {
                material = new Material(door.shader);
                AssetDatabase.CreateAsset(material, SlatMaterialPath);
            }

            material.SetTexture(
                "_BaseMap",
                AssetDatabase.LoadAssetAtPath<Texture2D>(SlatTexturePath)
            );
            material.SetTextureScale("_BaseMap", new Vector2(1f, SlatCount / GlassUvHeight));
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Metallic", 0.4f);
            material.SetFloat("_Smoothness", 0.3f);
            // 살 사이를 잘라내는 컷아웃. 안에서도 보이게 양면으로 그린다. 반투명이 아니라 괴물 시야 판정(투명 큐)과 무관하다.
            material.SetFloat("_AlphaClip", 1f);
            material.SetFloat("_Cutoff", 0.5f);
            material.EnableKeyword("_ALPHATEST_ON");
            material.SetFloat("_Cull", 0f);
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
            return material;
        }

        private static void AddPanel(GameObject root, string name, Vector3 center, Vector3 size)
        {
            var panel = new GameObject(name);
            panel.transform.SetParent(root.transform, false);
            var box = panel.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
        }

        // 서버가 스폰하므로 네트워크 프리팹 목록에 있어야 한다.
        private static void Register(GameObject prefab)
        {
            var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(NetworkPrefabsPath);
            if (list.PrefabList.Any(p => p.Prefab == prefab))
            {
                return;
            }

            list.Add(new NetworkPrefab { Prefab = prefab });
            EditorUtility.SetDirty(list);
            AssetDatabase.SaveAssets();
        }
    }
}
