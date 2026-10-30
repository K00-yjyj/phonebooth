using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FactoryEscape.MapGeneration.Vents.Editor
{
    // 공용 Gameplay 씬에 VentGameplayPlacer 오브젝트 하나를 붙인다.
    //
    // 씬 YAML 을 손으로 고치지 않고 Unity API 로 만든다.
    // Gameplay.unity 는 여러 팀원이 함께 쓰는 파일이라, 형식이 깨지면 피해가 크기 때문이다.
    // 대신 붙이기 전후로 기존 루트 오브젝트의 이름과 컴포넌트 수를 비교해
    // "추가 말고는 아무것도 바뀌지 않았다"를 확인하고 나서 저장한다.
    //
    // 되돌리기도 메뉴로 할 수 있다(Unlink). Git 을 쓰지 않고 원래대로 돌린다.
    internal static class VentGameplayLink
    {
        private const string ScenePath = "Assets/_Project/Scenes/Gameplay/Gameplay.unity";
        private const string VentPrefabPath =
            "Assets/_Project/Prefabs/Environment/Vents/VentModule.prefab";
        private const string ObjectName = "VentGameplayPlacer";
        private const int VentsPerFloor = 4;
        private const float FloorHeight = 9f;
        private const float ReadyTimeout = 20f;
        private const string LogPrefix = "[VentGameplayLink]";

        [MenuItem("Tools/PHONE BOOTH/Vents/Link Vent Placer To Gameplay", false, 70)]
        public static void Link()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            if (string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(VentPrefabPath)))
            {
                Debug.LogError($"{LogPrefix} 환풍구 프리팹이 없습니다: {VentPrefabPath}");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (FindPlacer(scene) != null)
            {
                Debug.Log(
                    $"{LogPrefix} 이미 붙어 있습니다. 아무것도 바꾸지 않았습니다. "
                        + "설정만 확인하려면 Verify 메뉴를 쓰세요."
                );
                return;
            }

            Dictionary<string, int> before = Snapshot(scene);

            var placerObject = new GameObject(ObjectName);
            placerObject.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var placer = placerObject.AddComponent<VentGameplayPlacer>();

            if (!Configure(placer))
            {
                Object.DestroyImmediate(placerObject);
                return;
            }

            if (!VerifyUntouched(scene, before, out string drift))
            {
                Object.DestroyImmediate(placerObject);
                Debug.LogError(
                    $"{LogPrefix} 기존 씬 요소가 바뀌어 저장을 중단했습니다. 씬은 그대로입니다.\n  {drift}"
                );
                return;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();

            if (!VerifySavedFile(out string fileReason))
            {
                Debug.LogError($"{LogPrefix} 저장은 됐지만 확인에 실패했습니다. {fileReason}");
                return;
            }

            Debug.Log(
                $"{LogPrefix} 연결 완료. 루트에 '{ObjectName}' 1개를 추가했습니다.\n"
                    + $"  Vent Prefab      : {VentPrefabPath}\n"
                    + $"  Vents Per Floor  : {VentsPerFloor}\n"
                    + $"  Floor Height     : {FloorHeight}\n"
                    + "  Mode             : Deterministic\n"
                    + $"  Ready Timeout    : {ReadyTimeout}\n"
                    + "  Audit Nav Access : true\n"
                    + "  NetworkObject    : 없음 (피어마다 같은 시드로 각자 계산)"
            );
        }

        [MenuItem("Tools/PHONE BOOTH/Vents/Verify Vent Placer In Gameplay", false, 71)]
        public static void Verify()
        {
            // 씬을 열지 않고 파일만 읽는다. 작업 중인 씬을 건드리지 않기 위해서다.
            if (!VerifySavedFile(out string reason))
            {
                Debug.LogWarning($"{LogPrefix} {reason}");
                return;
            }

            Debug.Log($"{LogPrefix} {reason}");
        }

        [MenuItem("Tools/PHONE BOOTH/Vents/Unlink Vent Placer From Gameplay", false, 72)]
        public static void Unlink()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            VentGameplayPlacer placer = FindPlacer(scene);
            if (placer == null)
            {
                Debug.Log($"{LogPrefix} 붙어 있지 않습니다. 아무것도 바꾸지 않았습니다.");
                return;
            }

            GameObject host = placer.gameObject;
            if (host.transform.childCount > 0 || host.GetComponents<Component>().Length > 2)
            {
                Debug.LogError(
                    $"{LogPrefix} '{host.name}' 에 다른 컴포넌트나 자식이 생겨서 지우지 않았습니다. "
                        + "직접 확인하세요."
                );
                return;
            }

            Object.DestroyImmediate(host);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();
            Debug.Log($"{LogPrefix} '{ObjectName}' 을 제거했습니다. 씬이 원래대로 돌아갔습니다.");
        }

        private static VentGameplayPlacer FindPlacer(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                var placer = root.GetComponent<VentGameplayPlacer>();
                if (placer != null)
                {
                    return placer;
                }
            }

            return null;
        }

        private static bool Configure(VentGameplayPlacer placer)
        {
            var ventPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(VentPrefabPath);
            if (ventPrefab == null)
            {
                Debug.LogError($"{LogPrefix} 환풍구 프리팹을 읽지 못했습니다: {VentPrefabPath}");
                return false;
            }

            var serialized = new SerializedObject(placer);
            serialized.FindProperty("_ventsPerFloor").intValue = VentsPerFloor;
            serialized.FindProperty("_floorHeight").floatValue = FloorHeight;
            serialized.FindProperty("_mode").enumValueIndex = 0;
            serialized.FindProperty("_readyTimeout").floatValue = ReadyTimeout;
            serialized.FindProperty("_auditNavAccess").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            SerializedProperty prefabProperty = serialized.FindProperty("_ventPrefab");
            prefabProperty.objectReferenceValue = ventPrefab;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            serialized.Update();

            if (serialized.FindProperty("_ventPrefab").objectReferenceValue != null)
            {
                return true;
            }

            Debug.LogError(
                $"{LogPrefix} Vent Prefab 참조가 남지 않았습니다. 씬을 저장하지 않았습니다."
            );
            return false;
        }

        // 루트 오브젝트 이름과 그 아래 컴포넌트 수를 적어 둔다.
        private static Dictionary<string, int> Snapshot(Scene scene)
        {
            var map = new Dictionary<string, int>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                map[root.name] = root.GetComponentsInChildren<Component>(true).Length;
            }

            return map;
        }

        private static bool VerifyUntouched(
            Scene scene,
            Dictionary<string, int> before,
            out string drift
        )
        {
            Dictionary<string, int> after = Snapshot(scene);
            foreach (var entry in before)
            {
                if (!after.TryGetValue(entry.Key, out int count))
                {
                    drift = $"루트 오브젝트가 사라졌습니다: {entry.Key}";
                    return false;
                }

                if (count != entry.Value)
                {
                    drift =
                        $"{entry.Key} 의 컴포넌트 수가 {entry.Value} → {count} 로 바뀌었습니다.";
                    return false;
                }
            }

            var added = after.Keys.Where(name => !before.ContainsKey(name)).ToList();
            if (added.Count != 1 || added[0] != ObjectName)
            {
                drift = $"추가된 루트가 예상과 다릅니다: {string.Join(", ", added)}";
                return false;
            }

            drift = string.Empty;
            return true;
        }

        // 저장된 씬 파일에서 직접 확인한다. 메모리 상태만 보는 것으로는 모자라기 때문이다.
        private static bool VerifySavedFile(out string reason)
        {
            if (!File.Exists(ScenePath))
            {
                reason = $"씬 파일이 없습니다: {ScenePath}";
                return false;
            }

            string text = File.ReadAllText(ScenePath);
            if (!text.Contains($"m_Name: {ObjectName}"))
            {
                reason = $"저장된 씬에 '{ObjectName}' 오브젝트가 없습니다.";
                return false;
            }

            string prefabGuid = AssetDatabase.AssetPathToGUID(VentPrefabPath);
            if (string.IsNullOrEmpty(prefabGuid) || !text.Contains(prefabGuid))
            {
                reason = "저장된 씬에서 VentModule 프리팹 참조를 찾지 못했습니다.";
                return false;
            }

            reason =
                $"저장된 씬에 '{ObjectName}' 와 VentModule 참조(guid {prefabGuid})가 있습니다.";
            return true;
        }
    }
}
