using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace FactoryEscape.Monster.Editor
{
    // TwistedHead 프리팹에 기믹(외눈 비명 S15P31E107-586, 머리 돌리기 S15P31E107-588, 정찰 쌍둥이 S15P31E107-590)을 붙인다.
    // MonsterVariantPrefabBuilder가 프리팹을 통째로 다시 만들 때도 Apply를 불러 같은 상태를 유지한다.
    // 메뉴는 정찰 쌍둥이 프리팹을 본체에서 만들고 네트워크 프리팹 목록에 등록한 뒤 본체에 연결한다.
    public static class TwistedHeadScreamSetup
    {
        private const string PrefabPath =
            "Assets/_Project/Prefabs/Monsters/Variants/Monster_TwistedHead.prefab";
        private const string TwinPrefabPath =
            "Assets/_Project/Prefabs/Monsters/Variants/Monster_TwistedHeadTwin.prefab";
        private const string NetworkPrefabsPath =
            "Assets/_Project/Settings/Networking/DefaultNetworkPrefabs.asset";
        private const string ClipPath = "Assets/_Project/Audio/SFX/Monster/TwistedHeadScream.mp3";
        private const string CrackClipPath =
            "Assets/_Project/Audio/SFX/Monster/TwistedHeadNeckCrack.wav";
        private const string SplitClipPath =
            "Assets/_Project/Audio/SFX/Monster/TwistedHeadSplitScreech.mp3";

        // 기믹만큼 약점도 둔다(S15P31E107-602): 외눈이라 시야가 좁고 짧으며, 뒤틀린 몸이라 추격이 느리다.
        // 공용 MonsterSettings를 복사한 전용 에셋이라 다른 괴물 수치는 그대로다.
        private const string SettingsPath =
            "Assets/_Project/Data/Monster/MonsterSettings_TwistedHead.asset";

        // 효과 머티리얼은 프로젝트의 URP 가산(Additive) 파티클 머티리얼을 복사해 쓴다.
        private const string EffectSourcePath =
            "Assets/ThirdParty/IC Interactive/Common/Materials/particles/faisca1.mat";
        private const string EffectMaterialPath =
            "Assets/_Project/Art/Materials/Monsters/Variants/TwistedHeadSplitSpark.mat";

        [MenuItem("Tools/PHONE BOOTH/Monster/Add TwistedHead Gimmicks")]
        private static void AddToPrefab()
        {
            BuildTwin();
            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                Apply(root);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            Debug.Log(
                $"[TwistedHeadScreamSetup] {PrefabPath}에 외눈 비명·머리 돌리기·정찰 쌍둥이를 붙였습니다."
            );
        }

        public static void Apply(GameObject root)
        {
            var settings = AssetDatabase.LoadAssetAtPath<MonsterSettings>(SettingsPath);
            UseSettings(root.GetComponent<MonsterBrain>(), settings);
            UseSettings(root.GetComponent<MonsterVision>(), settings);

            var scream = root.GetComponent<TwistedHeadScream>();
            if (scream == null)
            {
                scream = root.AddComponent<TwistedHeadScream>();
            }

            var data = new SerializedObject(scream);
            data.FindProperty("_screamClip").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<AudioClip>(ClipPath);

            // 괴물 청각과 같은 소리 설정을 쓴다.
            var hearing = root.GetComponent<MonsterHearing>();
            if (hearing != null)
            {
                data.FindProperty("_noiseSettings").objectReferenceValue = new SerializedObject(
                    hearing
                )
                    .FindProperty("_noiseSettings")
                    .objectReferenceValue;
            }

            data.ApplyModifiedPropertiesWithoutUndo();

            var lookBack = root.GetComponent<TwistedHeadLookBack>();
            if (lookBack == null)
            {
                lookBack = root.AddComponent<TwistedHeadLookBack>();
            }

            var lookData = new SerializedObject(lookBack);
            lookData.FindProperty("_crackClip").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<AudioClip>(CrackClipPath);
            lookData.ApplyModifiedPropertiesWithoutUndo();

            var split = root.GetComponent<TwistedHeadSplit>();
            if (split == null)
            {
                split = root.AddComponent<TwistedHeadSplit>();
            }

            // 쌍둥이 프리팹이 아직 없으면(빌더가 먼저 돈 경우) 비워 두고, 메뉴를 실행하면 채워진다.
            var splitData = new SerializedObject(split);
            splitData.FindProperty("_twinPrefab").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<NetworkObject>(TwinPrefabPath);
            splitData.FindProperty("_effectMaterial").objectReferenceValue = EffectMaterial();
            splitData.FindProperty("_splitClip").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<AudioClip>(SplitClipPath);
            splitData.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void UseSettings(Component component, MonsterSettings settings)
        {
            if (component == null || settings == null)
            {
                return;
            }

            var data = new SerializedObject(component);
            data.FindProperty("_settings").objectReferenceValue = settings;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        // 본체 프리팹을 복사해 괴물 AI·기믹 컴포넌트를 모두 빼고 정찰 쌍둥이 AI만 붙인다.
        // 모델·애니메이터·NavMeshAgent·네트워크 컴포넌트(NetworkObject·NetworkTransform·NetworkAnimator)는 남긴다.
        private static void BuildTwin()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                StripGameComponents(root);
                var twin = root.AddComponent<TwistedHeadTwin>();
                var twinData = new SerializedObject(twin);
                twinData.FindProperty("_shriekClip").objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<AudioClip>(SplitClipPath);
                twinData.ApplyModifiedPropertiesWithoutUndo();
                root.name = "Monster_TwistedHeadTwin";
                PrefabUtility.SaveAsPrefabAsset(root, TwinPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            // 새 경로의 프리팹은 고유한 네트워크 ID를 다시 받아야 한다(복사 원본의 값이 남아 있다).
            var saved = AssetDatabase.LoadAssetAtPath<GameObject>(TwinPrefabPath);
            var network = saved.GetComponent<NetworkObject>();
            Validate(network);
            EditorUtility.SetDirty(saved);
            PrefabUtility.SavePrefabAsset(saved);

            var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(NetworkPrefabsPath);
            if (list != null && !list.Contains(saved))
            {
                list.Add(new NetworkPrefab { Prefab = saved });
                EditorUtility.SetDirty(list);
            }
        }

        // RequireComponent로 묶인 컴포넌트는 의존하는 쪽부터 지워야 하므로 남은 것이 없을 때까지 여러 번 돈다.
        private static void StripGameComponents(GameObject root)
        {
            for (int pass = 0; pass < 6; pass++)
            {
                bool removed = false;
                foreach (
                    MonoBehaviour behaviour in root.GetComponentsInChildren<MonoBehaviour>(true)
                )
                {
                    string space = behaviour.GetType().Namespace ?? string.Empty;
                    bool game =
                        space.StartsWith("FactoryEscape", System.StringComparison.Ordinal)
                        || space.StartsWith("Unity.MLAgents", System.StringComparison.Ordinal);
                    if (game && CanRemove(behaviour))
                    {
                        Object.DestroyImmediate(behaviour, true);
                        removed = true;
                    }
                }

                if (!removed)
                {
                    return;
                }
            }
        }

        // 같은 오브젝트의 다른 컴포넌트가 RequireComponent로 이 타입을 요구하면 아직 못 지운다.
        private static bool CanRemove(Component component)
        {
            foreach (Component other in component.GetComponents<Component>())
            {
                if (other == component || other == null)
                {
                    continue;
                }

                foreach (
                    RequireComponent require in other
                        .GetType()
                        .GetCustomAttributes(typeof(RequireComponent), true)
                )
                {
                    System.Type type = component.GetType();
                    if (
                        require.m_Type0 == type
                        || require.m_Type1 == type
                        || require.m_Type2 == type
                    )
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private static Material EffectMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(EffectMaterialPath);
            if (material != null)
            {
                return material;
            }

            var source = AssetDatabase.LoadAssetAtPath<Material>(EffectSourcePath);
            if (source == null)
            {
                return null;
            }

            material = new Material(source) { name = "TwistedHeadSplitSpark" };
            AssetDatabase.CreateAsset(material, EffectMaterialPath);
            return material;
        }

        private static void Validate(Object component)
        {
            var method = component
                .GetType()
                .GetMethod(
                    "OnValidate",
                    System.Reflection.BindingFlags.Instance
                        | System.Reflection.BindingFlags.NonPublic
                        | System.Reflection.BindingFlags.Public
                );
            method?.Invoke(component, null);
        }
    }
}
