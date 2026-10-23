using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FactoryEscape.MapGeneration.Rooms.Editor
{
    // ValveRoom 2종을 절차적 맵 생성기에 통합 테스트하기 위한 환경을 만든다.
    //
    // 팀원 파일 보호 원칙
    //   원본 RoomCatalog.asset, TempMapGenerator.cs, RoomCatalog.cs, Gameplay.unity,
    //   ProcGenTest.unity 는 읽기만 한다. 테스트용 Catalog 와 씬은 새 파일로 만든다.
    //   TempMapGenerator 는 씬에 붙은 자기 자신의 _catalog 를 읽으므로,
    //   테스트 씬에 별도 인스턴스를 두면 원본을 고치지 않고 Catalog 를 바꿔 끼울 수 있다.
    internal static class ValveRoomIntegrationTestSetup
    {
        private const string SourceCatalogPath = "Assets/_Project/Data/Rooms/RoomCatalog.asset";
        private const string TestCatalogPath =
            "Assets/_Project/Data/Rooms/RoomCatalog_ValveIntegrationTest.asset";
        private const string ScenePath =
            "Assets/_Project/Scenes/Sandbox/ValveRoomIntegrationTest.unity";
        private const string ReportPath =
            "Assets/_Project/Prefabs/Rooms/ValveRoom_Integration.Report.md";
        private const string ValveAPath = "Assets/_Project/Prefabs/Rooms/ValveRoom_A.prefab";
        private const string ValveMissionPath =
            "Assets/_Project/Prefabs/Rooms/ValveRoom_Mission.prefab";

        private static readonly string[] _protectedPaths =
        {
            SourceCatalogPath,
            "Assets/_Project/Scripts/MapGeneration/TempMapGenerator.cs",
            "Assets/_Project/Scripts/MapGeneration/RoomCatalog.cs",
            "Assets/_Project/Scenes/Gameplay/Gameplay.unity",
            "Assets/_Project/Scenes/Sandbox/ProcGenTest.unity",
            "Assets/_Project/Scenes/Sandbox/ValveRoomTest.unity",
            "Assets/_Project/Scenes/Sandbox/ValveRoomMissionTest.unity",
            "Assets/_Project/Prefabs/Rooms/ValveRoom_A.prefab",
            "Assets/_Project/Prefabs/Rooms/ValveRoom_Mission.prefab",
        };

        [MenuItem("Tools/PHONE BOOTH/Rooms/Setup ValveRoom Integration Test", false, 40)]
        public static void Setup()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            var before = Snapshot();
            if (!BuildCatalog(out var catalog))
            {
                return;
            }

            BuildScene(catalog);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            var changed = before
                .Where(kv => Hash(kv.Key) != kv.Value)
                .Select(kv => kv.Key)
                .ToList();
            if (changed.Count > 0)
            {
                Debug.LogError(
                    "[ValveRoomIntegration] 보호 대상 파일이 바뀌었습니다: "
                        + string.Join(", ", changed)
                );
                return;
            }

            Debug.Log(
                "[ValveRoomIntegration] 준비 완료.\n"
                    + $"  테스트 Catalog : {TestCatalogPath}\n"
                    + $"  테스트 씬      : {ScenePath}\n"
                    + "  이어서 Tools/PHONE BOOTH/Rooms/Run ValveRoom Integration Test 를 누르세요."
            );
        }

        [MenuItem("Tools/PHONE BOOTH/Rooms/Run ValveRoom Integration Test", false, 41)]
        public static void Run()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[ValveRoomIntegration] 이미 Play 중입니다.");
                return;
            }

            if (!File.Exists(ScenePath) || !File.Exists(TestCatalogPath))
            {
                Setup();
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Debug.Log(
                "[ValveRoomIntegration] Play Mode 로 들어갑니다. "
                    + "검증이 끝나면 자동으로 Play 가 멈추고 보고서가 저장됩니다."
            );
            EditorApplication.EnterPlaymode();
        }

        [MenuItem("Tools/PHONE BOOTH/Rooms/Open ValveRoom Integration Report", false, 42)]
        public static void OpenReport()
        {
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>(ReportPath);
            if (asset == null)
            {
                Debug.LogWarning($"[ValveRoomIntegration] 보고서가 아직 없습니다: {ReportPath}");
                return;
            }

            AssetDatabase.OpenAsset(asset);
        }

        // 24개 시드를 다시 돌리지 않고 아이템 프리팹 하나만 확인한다.
        // 프리팹 파일에 적힌 메시 GUID 를 AssetDatabase 로 되짚어, 지금 프로젝트에서
        // 그 GUID 가 어떤 파일로 풀리는지 그대로 보여 준다. 원본은 읽기만 한다.
        [MenuItem("Tools/PHONE BOOTH/Rooms/Check Spawn Item Meshes", false, 43)]
        public static void CheckSpawnItemMeshes()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<RoomCatalog>(SourceCatalogPath);
            if (catalog == null)
            {
                Debug.LogError($"[ValveRoomIntegration] Catalog 없음: {SourceCatalogPath}");
                return;
            }

            ReportItemMesh("BatteryItem", catalog.BatteryItem);
            ReportItemMesh("RecoveryItem", catalog.RecoveryItem);
        }

        private static void ReportItemMesh(string label, GameObject prefab)
        {
            if (prefab == null)
            {
                Debug.LogWarning($"[ValveRoomIntegration] {label} 가 Catalog 에 비어 있습니다.");
                return;
            }

            string assetPath = AssetDatabase.GetAssetPath(prefab);
            var report = new System.Text.StringBuilder();
            report.AppendLine($"[ValveRoomIntegration] {label}: {assetPath}");

            int broken = 0;
            foreach (var filter in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                string state =
                    filter.sharedMesh == null ? "메시 없음 (Missing)" : filter.sharedMesh.name;
                report.AppendLine($"  MeshFilter '{filter.name}' -> {state}");
                if (filter.sharedMesh == null)
                {
                    broken++;
                }
            }

            foreach (var line in File.ReadAllLines(assetPath))
            {
                var match = Regex.Match(line, @"m_Mesh: \{fileID: (-?\d+), guid: ([0-9a-f]{32})");
                if (!match.Success)
                {
                    continue;
                }

                string guid = match.Groups[2].Value;
                string resolved = AssetDatabase.GUIDToAssetPath(guid);
                report.AppendLine(
                    $"  파일에 적힌 참조 fileID {match.Groups[1].Value}, guid {guid}"
                        + $" -> {(string.IsNullOrEmpty(resolved) ? "풀리지 않음 (끊어진 참조)" : resolved)}"
                );
            }

            if (broken > 0)
            {
                Debug.LogError(report.ToString() + $"  => 끊어진 메시 {broken}개");
            }
            else
            {
                Debug.Log(report.ToString() + "  => 정상");
            }
        }

        private static bool BuildCatalog(out RoomCatalog catalog)
        {
            catalog = null;
            var source = AssetDatabase.LoadAssetAtPath<RoomCatalog>(SourceCatalogPath);
            if (source == null)
            {
                Debug.LogError(
                    $"[ValveRoomIntegration] 원본 Catalog 를 찾지 못했습니다: {SourceCatalogPath}"
                );
                return false;
            }

            var valveA = AssetDatabase.LoadAssetAtPath<GameObject>(ValveAPath);
            var valveMission = AssetDatabase.LoadAssetAtPath<GameObject>(ValveMissionPath);
            if (valveA == null || valveMission == null)
            {
                Debug.LogError("[ValveRoomIntegration] ValveRoom 프리팹 2개를 찾지 못했습니다.");
                return false;
            }

            var copy = Object.Instantiate(source);
            copy.name = "RoomCatalog_ValveIntegrationTest";
            Directory.CreateDirectory(Path.GetDirectoryName(TestCatalogPath));
            if (File.Exists(TestCatalogPath))
            {
                AssetDatabase.DeleteAsset(TestCatalogPath);
            }

            AssetDatabase.CreateAsset(copy, TestCatalogPath);

            var serialized = new SerializedObject(copy);
            var rooms = serialized.FindProperty("_rooms");
            var existing = new HashSet<Object>();
            for (int i = 0; i < rooms.arraySize; i++)
            {
                existing.Add(rooms.GetArrayElementAtIndex(i).objectReferenceValue);
            }

            foreach (var prefab in new[] { valveA, valveMission })
            {
                if (existing.Contains(prefab))
                {
                    continue;
                }

                rooms.InsertArrayElementAtIndex(rooms.arraySize);
                rooms.GetArrayElementAtIndex(rooms.arraySize - 1).objectReferenceValue = prefab;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(copy);
            catalog = copy;

            Debug.Log(
                $"[ValveRoomIntegration] 테스트 Catalog 생성: 방 {rooms.arraySize}종 "
                    + "(기존 8종 + ValveRoom 2종). 원본 Catalog 는 수정하지 않았습니다."
            );
            return true;
        }

        private static void BuildScene(RoomCatalog catalog)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var sun = new GameObject("Directional Light");
            var light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.color = new Color(1f, 0.96f, 0.88f);
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.AddComponent<Camera>();
            camera.farClipPlane = 300f;

            // AudioListener 가 없으면 Play 중에 "no audio listeners" 로그가 계속 찍힌다.
            cameraObject.AddComponent<AudioListener>();
            cameraObject.transform.SetPositionAndRotation(
                new Vector3(30f, 70f, -20f),
                Quaternion.Euler(60f, 0f, 0f)
            );

            var generatorObject = new GameObject("MapGenerator");
            var generator = generatorObject.AddComponent<TempMapGenerator>();
            var serialized = new SerializedObject(generator);
            serialized.FindProperty("_catalog").objectReferenceValue = catalog;
            serialized.FindProperty("_generateOnAwake").boolValue = false;
            serialized.FindProperty("_fixedSeed").intValue = 0;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var runnerObject = new GameObject("ValveRoomIntegrationRunner");
            runnerObject.AddComponent<ValveRoomIntegrationRunner>();

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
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
