using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FactoryEscape.MapGeneration.Vents.Editor
{
    // 공용 Gameplay 씬을 건드리지 않고 환풍구 Gameplay 배치를 검증하는 전용 환경을 만든다.
    //
    // 원본 RoomCatalog 는 읽기만 하고 그대로 참조한다. 방 구성을 바꿀 이유가 없기 때문이다.
    // TempMapGenerator 는 씬에 붙은 자기 자신의 _catalog 를 읽으므로, 테스트 씬에 인스턴스를
    // 따로 두면 공용 씬과 완전히 분리된다.
    internal static class VentGameplayTestSetup
    {
        // 실제 Gameplay 씬과 같이 두 테마를 시드로 고른다. 기본은 Horror, Office 는 테마 목록에만 넣는다.
        private const string CatalogPath = "Assets/_Project/Data/Rooms/RoomCatalog_Horror.asset";
        private const string OfficeCatalogPath =
            "Assets/_Project/Data/Rooms/RoomCatalog_Office.asset";
        private const string VentPrefabPath =
            "Assets/_Project/Prefabs/Environment/Vents/VentModule.prefab";
        private const string ScenePath = "Assets/_Project/Scenes/Sandbox/VentGameplayTest.unity";
        private const string ReportPath =
            "Assets/_Project/Prefabs/Environment/Vents/VentGameplay.Report.md";

        private static readonly string[] _protectedPaths =
        {
            CatalogPath,
            OfficeCatalogPath,
            VentPrefabPath,
            "Assets/_Project/Scripts/MapGeneration/TempMapGenerator.cs",
            "Assets/_Project/Scripts/Networking/MapSeedSync.cs",
            "Assets/_Project/Scenes/Gameplay/Gameplay.unity",
            "Assets/_Project/Scenes/Sandbox/ProcGenTest.unity",
        };

        [MenuItem("Tools/PHONE BOOTH/Vents/Setup Vent Gameplay Test", false, 60)]
        public static void Setup()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            var before = Snapshot();

            // 여기서는 에셋을 "읽지" 않고 존재만 확인한다.
            // 아래 BuildScene 이 부르는 NewScene(Single) 이 쓰이지 않는 에셋을 내리기 때문에,
            // 그 전에 읽어 둔 참조는 씬이 바뀌는 순간 무효(fake null)가 된다.
            // 실제 로드는 새 씬을 연 뒤에 한다.
            if (string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(CatalogPath)))
            {
                Debug.LogError($"[VentGameplayTest] 에셋이 없습니다: {CatalogPath}");
                return;
            }

            if (string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(VentPrefabPath)))
            {
                Debug.LogError($"[VentGameplayTest] 에셋이 없습니다: {VentPrefabPath}");
                return;
            }

            if (!BuildScene())
            {
                return;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            var changed = before
                .Where(kv => Hash(kv.Key) != kv.Value)
                .Select(kv => kv.Key)
                .ToList();
            if (changed.Count > 0)
            {
                Debug.LogError(
                    "[VentGameplayTest] 보호 대상 파일이 바뀌었습니다: "
                        + string.Join(", ", changed)
                );
                return;
            }

            Debug.Log(
                "[VentGameplayTest] 준비 완료.\n"
                    + $"  테스트 씬 : {ScenePath}\n"
                    + "  공용 RoomCatalog 는 읽기 전용으로 참조만 했습니다.\n"
                    + "  이어서 Tools/PHONE BOOTH/Vents/Run Vent Gameplay Test 를 누르세요."
            );
        }

        [MenuItem("Tools/PHONE BOOTH/Vents/Run Vent Gameplay Test", false, 61)]
        public static void Run()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[VentGameplayTest] 이미 Play 중입니다.");
                return;
            }

            if (!File.Exists(ScenePath))
            {
                Setup();
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Debug.Log(
                "[VentGameplayTest] Play Mode 로 들어갑니다. 시드마다 서버 조건과 클라이언트 조건을 "
                    + "각각 생성해 배치 서명을 비교합니다. 끝나면 자동으로 멈춥니다."
            );
            EditorApplication.EnterPlaymode();
        }

        [MenuItem("Tools/PHONE BOOTH/Vents/Open Vent Gameplay Report", false, 62)]
        public static void OpenReport()
        {
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>(ReportPath);
            if (asset == null)
            {
                Debug.LogWarning($"[VentGameplayTest] 보고서가 아직 없습니다: {ReportPath}");
                return;
            }

            AssetDatabase.OpenAsset(asset);
        }

        private static bool BuildScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 씬을 바꾼 "뒤에" 읽어야 참조가 살아 있다. 필드 선언 타입과 똑같이 읽는다.
            string catalogGuid = AssetDatabase.AssetPathToGUID(CatalogPath);
            var catalog = AssetDatabase.LoadAssetAtPath<RoomCatalog>(CatalogPath);
            var ventPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(VentPrefabPath);
            if (catalog == null)
            {
                Debug.LogError(
                    $"[VentGameplayTest] RoomCatalog 을 읽지 못했습니다: {CatalogPath}. "
                        + "스크립트 참조가 깨졌는지 Inspector 에서 확인하세요."
                );
                return false;
            }

            if (ventPrefab == null)
            {
                Debug.LogError(
                    $"[VentGameplayTest] VentModule 프리팹을 읽지 못했습니다: {VentPrefabPath}"
                );
                return false;
            }

            var sun = new GameObject("Directional Light");
            var light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.AddComponent<Camera>();
            camera.farClipPlane = 300f;
            cameraObject.AddComponent<AudioListener>();
            cameraObject.transform.SetPositionAndRotation(
                new Vector3(30f, 70f, -20f),
                Quaternion.Euler(60f, 0f, 0f)
            );

            var generatorObject = new GameObject("MapGenerator");
            var generator = generatorObject.AddComponent<TempMapGenerator>();
            var serializedGenerator = new SerializedObject(generator);
            serializedGenerator.FindProperty("_generateOnAwake").boolValue = false;
            serializedGenerator.FindProperty("_fixedSeed").intValue = 0;
            serializedGenerator.ApplyModifiedPropertiesWithoutUndo();
            if (!AssignReference(serializedGenerator, "_catalog", catalog))
            {
                return false;
            }

            var officeCatalog = AssetDatabase.LoadAssetAtPath<RoomCatalog>(OfficeCatalogPath);
            if (officeCatalog == null)
            {
                Debug.LogError(
                    $"[VentGameplayTest] RoomCatalog 을 읽지 못했습니다: {OfficeCatalogPath}"
                );
                return false;
            }

            SerializedProperty choices = serializedGenerator.FindProperty("_catalogChoices");
            choices.arraySize = 2;
            RoomCatalog[] themes = { catalog, officeCatalog };
            for (int index = 0; index < themes.Length; index++)
            {
                SerializedProperty choice = choices.GetArrayElementAtIndex(index);
                choice.FindPropertyRelative("Catalog").objectReferenceValue = themes[index];
                choice.FindPropertyRelative("Weight").floatValue = 1f;
            }

            serializedGenerator.ApplyModifiedPropertiesWithoutUndo();

            var placerObject = new GameObject("VentGameplayPlacer");
            var placer = placerObject.AddComponent<VentGameplayPlacer>();
            var serializedPlacer = new SerializedObject(placer);
            serializedPlacer.FindProperty("_ventsPerFloor").intValue = 4;
            serializedPlacer.FindProperty("_floorHeight").floatValue = 9f;
            serializedPlacer.FindProperty("_mode").enumValueIndex = 0;
            serializedPlacer.ApplyModifiedPropertiesWithoutUndo();
            if (!AssignReference(serializedPlacer, "_ventPrefab", ventPrefab))
            {
                return false;
            }

            var runnerObject = new GameObject("VentGameplayTestRunner");
            var runner = runnerObject.AddComponent<VentGameplayTestRunner>();
            var serializedRunner = new SerializedObject(runner);
            if (!AssignReference(serializedRunner, "_placer", placer))
            {
                return false;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            return VerifySavedScene(catalogGuid);
        }

        // 메모리에서 확인하는 것으로는 모자란다. 디스크에 저장된 씬 파일을 다시 읽어
        // _catalog 줄이 실제 RoomCatalog 의 GUID 를 가리키는지까지 확인한다.
        private static bool VerifySavedScene(string catalogGuid)
        {
            if (!File.Exists(ScenePath))
            {
                Debug.LogError($"[VentGameplayTest] 씬이 저장되지 않았습니다: {ScenePath}");
                return false;
            }

            string line = FindLine(File.ReadAllText(ScenePath), "_catalog:");
            if (line == null)
            {
                Debug.LogError("[VentGameplayTest] 저장된 씬에 _catalog 줄이 없습니다.");
                return false;
            }

            if (!line.Contains(catalogGuid))
            {
                Debug.LogError(
                    $"[VentGameplayTest] 저장된 씬의 _catalog 가 RoomCatalog 를 가리키지 않습니다.\n"
                        + $"  저장된 값: {line}\n"
                        + $"  기대한 GUID: {catalogGuid}"
                );
                return false;
            }

            Debug.Log($"[VentGameplayTest] 저장된 씬 검증 통과. {line}");
            return true;
        }

        private static string FindLine(string text, string needle)
        {
            foreach (string row in text.Split('\n'))
            {
                if (row.Contains(needle))
                {
                    return row.Trim();
                }
            }

            return null;
        }

        // 넣은 참조가 실제로 남았는지 바로 되읽어 확인한다.
        // 타입이 어긋나면 Unity 가 예외 없이 대입을 버리기 때문에, 확인하지 않으면
        // 참조가 빈 씬이 그대로 저장되고 실행할 때서야 알게 된다.
        private static bool AssignReference(SerializedObject serialized, string field, Object value)
        {
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null)
            {
                Debug.LogError($"[VentGameplayTest] 직렬화 필드를 찾지 못했습니다: {field}");
                return false;
            }

            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            serialized.Update();

            if (serialized.FindProperty(field).objectReferenceValue != null)
            {
                return true;
            }

            Debug.LogError(
                $"[VentGameplayTest] {field} 에 넣은 참조가 남지 않았습니다. 넣은 값: {Describe(value)}"
            );
            return false;
        }

        private static string Describe(Object value)
        {
            if (value == null)
            {
                return "null — 에셋을 못 읽었거나, 씬이 바뀌면서 참조가 풀렸습니다.";
            }

            return $"{value.GetType().Name} '{value.name}' (instanceID {value.GetInstanceID()})";
        }

        private static Dictionary<string, string> Snapshot()
        {
            var map = new Dictionary<string, string>();
            foreach (string path in _protectedPaths)
            {
                map[path] = Hash(path);
            }

            return map;
        }

        private static string Hash(string path)
        {
            if (!File.Exists(path))
            {
                return "(없음)";
            }

            using var sha = System.Security.Cryptography.SHA1.Create();
            using var stream = File.OpenRead(path);
            return System.BitConverter.ToString(sha.ComputeHash(stream));
        }
    }
}
