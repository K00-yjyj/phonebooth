using UnityEditor;
using UnityEngine;

namespace FactoryEscape.Monster.Editor
{
    // TwistedHead 프리팹에 대표 기믹(외눈 비명 S15P31E107-586, 머리 돌리기 S15P31E107-588)을 붙인다.
    // MonsterVariantPrefabBuilder가 프리팹을 통째로 다시 만들 때도 Apply를 불러 같은 상태를 유지한다.
    public static class TwistedHeadScreamSetup
    {
        private const string PrefabPath =
            "Assets/_Project/Prefabs/Monsters/Variants/Monster_TwistedHead.prefab";
        private const string ClipPath = "Assets/_Project/Audio/SFX/Monster/TwistedHeadScream.mp3";
        private const string CrackClipPath =
            "Assets/_Project/Audio/SFX/Monster/TwistedHeadNeckCrack.wav";

        [MenuItem("Tools/PHONE BOOTH/Monster/Add TwistedHead Gimmicks")]
        private static void AddToPrefab()
        {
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

            Debug.Log(
                $"[TwistedHeadScreamSetup] {PrefabPath}에 외눈 비명·머리 돌리기를 붙였습니다."
            );
        }

        public static void Apply(GameObject root)
        {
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
        }
    }
}
