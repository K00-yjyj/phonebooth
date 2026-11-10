using System.Linq;
using FactoryEscape.Telephone;
using FactoryEscape.UI;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FactoryEscape.Hiding.Editor
{
    // 호러 키트 plastic barrel(맵 잡동사니와 같은 모델)로 숨는 드럼통 프리팹을 만들고 Gameplay 씬 스포너에 연결한다.
    // 모델 위쪽 조각을 뚜껑으로 쓴다. 맵의 드럼통은 모두 이 숨는 통이라 겉모습은 원본 그대로다. 충돌은 통 전체를 감싸는 캡슐 하나다.
    // 다시 만들면 프리팹을 덮어쓰므로 손으로 고친 값은 이 코드에 옮긴다.
    public static class HidingBarrelBuilder
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Hiding/HidingBarrel.prefab";
        private const string ModelPath =
            "Assets/ThirdParty/MODULAR_HORROR_ASSET/Prefabs/plastic barrel.prefab";
        private const string BoothPath = "Assets/_Project/Prefabs/Telephone/TelephoneBooth.prefab";
        private const string LidBurstClipPath =
            "Assets/_Project/Audio/SFX/Monster/MonsterVentOpen.wav";
        private const string ScareClipPath =
            "Assets/_Project/Audio/SFX/Player/Player_MonsterEncounter.wav";
        private const string NetworkPrefabsPath =
            "Assets/_Project/Settings/Networking/DefaultNetworkPrefabs.asset";
        private const string GameplayScenePath = "Assets/_Project/Scenes/Gameplay/Gameplay.unity";

        // 뚜껑 조각: 통 높이의 40%보다 얇고, 가운데가 통 높이 60%보다 위에 있는 조각.
        private const float MaxLidHeightRatio = 0.4f;
        private const float MinLidCenterRatio = 0.6f;

        [MenuItem("Tools/PHONE BOOTH/Hiding/Build Hiding Barrel")]
        public static void Build()
        {
            // 플레이 중에 만들면 붙인 컴포넌트의 Awake가 빈 필드로 먼저 돌아 꺼진 채 저장된다.
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("[HidingBarrelBuilder] 플레이를 멈춘 뒤 다시 만드세요.");
                return;
            }

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var booth = AssetDatabase.LoadAssetAtPath<GameObject>(BoothPath);
            var root = new GameObject("HidingBarrel");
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
                foreach (var collider in visual.GetComponentsInChildren<Collider>(true))
                {
                    Object.DestroyImmediate(collider);
                }

                // 모델 크기로 통 높이·반지름을 정하고 바닥이 원점에 오게 맞춘다.
                var renderers = visual.GetComponentsInChildren<Renderer>(true);
                var bounds = renderers[0].bounds;
                foreach (var renderer in renderers)
                {
                    bounds.Encapsulate(renderer.bounds);
                }

                visual.transform.localPosition -= new Vector3(
                    bounds.center.x,
                    bounds.min.y,
                    bounds.center.z
                );
                float height = bounds.size.y;
                float radius = Mathf.Max(bounds.extents.x, bounds.extents.z);

                var body = root.AddComponent<CapsuleCollider>();
                body.direction = 1;
                body.radius = radius;
                body.height = Mathf.Max(height, radius * 2f);
                body.center = new Vector3(0f, height / 2f, 0f);

                var lid = FindLid(root.transform, renderers, height);

                var boothDoor = booth.GetComponentInChildren<TelephoneBoothDoor>(true);
                var doorSettings = new SerializedObject(boothDoor);
                var boothAudio = (AudioSource)
                    doorSettings.FindProperty("_doorAudio").objectReferenceValue;
                var audio = Object.Instantiate(boothAudio.gameObject, root.transform, false);
                audio.name = "BarrelAudio";
                audio.transform.localPosition = new Vector3(0f, height, 0f);

                // 괴물 길찾기(NavMesh)는 충돌체를 모른다. 통 자리를 깎아 두지 않으면 지나가다 통을 뚫는다.
                var obstacle = root.AddComponent<UnityEngine.AI.NavMeshObstacle>();
                obstacle.shape = UnityEngine.AI.NavMeshObstacleShape.Capsule;
                obstacle.center = body.center;
                obstacle.radius = radius;
                obstacle.height = body.height;
                obstacle.carving = true;

                // 안에서는 통 벽이 눈 바로 옆이라 조준 판정이 어긋난다. 조준 없이 고르고 안내는 뚜껑 위에 띄운다.
                var anchor = new GameObject("HintAnchor").transform;
                anchor.SetParent(root.transform, false);
                anchor.localPosition = new Vector3(0f, height + 0.15f, 0f);
                var hint = new SerializedObject(root.AddComponent<InteractionHint>());
                hint.FindProperty("_anchor").objectReferenceValue = anchor;
                hint.FindProperty("_requiresAim").boolValue = false;
                hint.ApplyModifiedPropertiesWithoutUndo();

                root.AddComponent<NetworkObject>();
                var barrel = root.AddComponent<HidingBarrel>();
                var settings = new SerializedObject(barrel);
                settings.FindProperty("_lid").objectReferenceValue = lid;
                settings.FindProperty("_height").floatValue = height;
                settings.FindProperty("_radius").floatValue = radius;
                settings.FindProperty("_audio").objectReferenceValue =
                    audio.GetComponent<AudioSource>();
                settings.FindProperty("_enterClip").objectReferenceValue = doorSettings
                    .FindProperty("_closeClip")
                    .objectReferenceValue;
                settings.FindProperty("_lidBurstClip").objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<AudioClip>(LidBurstClipPath);
                settings.FindProperty("_scareClip").objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<AudioClip>(ScareClipPath);
                settings.ApplyModifiedPropertiesWithoutUndo();

                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(PrefabPath));
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Register(prefab);
                ConnectSpawner(prefab);
                Debug.Log(
                    $"[HidingBarrelBuilder] {PrefabPath} 저장 (높이 {height:F2} m, 반지름 {radius:F2} m)"
                );
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // 모델은 몸통과 위쪽 부품(Cylinder.001) 두 조각이다. 위쪽에 붙은 납작한 조각을 뚜껑으로 쓴다.
        // 메시 원점이 통 바닥이라, 뚜껑 가운데에 빈 부모를 만들어 그 둘레로 날아가며 돌게 한다.
        // 뚜껑으로 볼 조각이 없으면 뚜껑 없이 소리만 낸다.
        private static Transform FindLid(Transform root, Renderer[] renderers, float height)
        {
            Renderer lid = renderers
                .Where(r => r.bounds.size.y < height * MaxLidHeightRatio)
                .Where(r => r.bounds.center.y > height * MinLidCenterRatio)
                .OrderBy(r => r.bounds.size.y)
                .FirstOrDefault();
            if (lid == null)
            {
                Debug.LogWarning(
                    "[HidingBarrelBuilder] 모델에서 뚜껑 조각을 찾지 못해 뚜껑 없이 만듭니다."
                );
                return null;
            }

            var pivot = new GameObject("Lid").transform;
            pivot.SetParent(root, false);
            pivot.position = lid.bounds.center;
            lid.transform.SetParent(pivot, true);
            return pivot;
        }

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

        // Gameplay 씬의 HidingCabinetSpawner에 드럼통 프리팹을 넣는다. 씬이 안 열려 있으면 잠깐 열었다 닫는다.
        private static void ConnectSpawner(GameObject prefab)
        {
            var scene = EditorSceneManager.GetSceneByPath(GameplayScenePath);
            bool opened = !scene.isLoaded;
            if (opened)
            {
                scene = EditorSceneManager.OpenScene(GameplayScenePath, OpenSceneMode.Additive);
            }

            try
            {
                var spawner = scene
                    .GetRootGameObjects()
                    .SelectMany(o => o.GetComponentsInChildren<HidingCabinetSpawner>(true))
                    .FirstOrDefault();
                if (spawner == null)
                {
                    Debug.LogError(
                        "[HidingBarrelBuilder] Gameplay 씬에 HidingCabinetSpawner가 없습니다."
                    );
                    return;
                }

                var settings = new SerializedObject(spawner);
                settings.FindProperty("_barrelPrefab").objectReferenceValue =
                    prefab.GetComponent<NetworkObject>();
                settings.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            finally
            {
                if (opened)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }
    }
}
