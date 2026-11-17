using UnityEditor;
using UnityEngine;

namespace FactoryEscape.Monster.Editor
{
    // SpiderCrab 전용 기믹(벽·천장 이동, 다리 소리, 거미줄) 컴포넌트를 SpiderCrab 프리팹에 붙인다(S15P31E107-582).
    // MonsterVariantPrefabBuilder가 6종을 다시 만들 때 SpiderCrab에만 부르고, 메뉴로 기존 프리팹 하나에만 적용할 수도 있다.
    // 사람 발소리(MonsterSounds 발소리 목록)는 SpiderCrab에서만 비운다. 숨소리는 그대로 둔다.
    public static class SpiderCrabGimmickSetup
    {
        private const string PrefabPath =
            "Assets/_Project/Prefabs/Monsters/Variants/Monster_SpiderCrab.prefab";
        private const string AudioFolder = "Assets/_Project/Audio/SFX/Monster/SpiderCrab";
        private const string MaterialFolder = "Assets/_Project/Art/Materials/Monsters/SpiderCrab";
        private const string WebMaterialPath = MaterialFolder + "/SpiderCrab_Web.mat";
        private const int TapClipCount = 8;

        [MenuItem("Factory Escape/Monster/Apply SpiderCrab Gimmicks")]
        public static void ApplyToPrefab()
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

            AssetDatabase.SaveAssets();
            Debug.Log("[SpiderCrabGimmickSetup] SpiderCrab 프리팹에 기믹 컴포넌트를 적용했습니다.");
        }

        public static void Apply(GameObject root)
        {
            Ensure<SpiderCrabSurfaceCrawl>(root);
            Ensure<SpiderCrabLegGrounding>(root);
            var skitter = Ensure<SpiderCrabSkitterAudio>(root);
            var webs = Ensure<SpiderCrabWebLayer>(root);

            var skitterData = new SerializedObject(skitter);
            SerializedProperty taps = skitterData.FindProperty("_tapClips");
            taps.arraySize = TapClipCount;
            for (int i = 0; i < TapClipCount; i++)
            {
                taps.GetArrayElementAtIndex(i).objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<AudioClip>(
                        $"{AudioFolder}/SpiderCrab_LegTap_{i + 1:00}.wav"
                    );
            }

            skitterData.ApplyModifiedPropertiesWithoutUndo();

            var webData = new SerializedObject(webs);
            webData.FindProperty("_webMaterial").objectReferenceValue = LoadOrCreateWebMaterial();
            webData.FindProperty("_placeClip").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioFolder}/SpiderCrab_WebPlace.wav");
            webData.FindProperty("_triggerClip").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<AudioClip>(
                    $"{AudioFolder}/SpiderCrab_WebTrigger.wav"
                );
            webData.ApplyModifiedPropertiesWithoutUndo();

            // 벽·천장에서는 루트가 기울고 뒤집히므로 회전 전체를 쿼터니언으로 보낸다(다른 괴물은 Y축만 보낸다).
            var networkTransform = root.GetComponent<Unity.Netcode.Components.NetworkTransform>();
            if (networkTransform != null)
            {
                networkTransform.SyncRotAngleX = true;
                networkTransform.SyncRotAngleY = true;
                networkTransform.SyncRotAngleZ = true;
                networkTransform.UseQuaternionSynchronization = true;
                EditorUtility.SetDirty(networkTransform);
            }

            var sounds = root.GetComponent<MonsterSounds>();
            if (sounds != null)
            {
                var soundData = new SerializedObject(sounds);
                soundData.FindProperty("_footstepClips").arraySize = 0;
                soundData.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static T Ensure<T>(GameObject root)
            where T : Component
        {
            T component = root.GetComponent<T>();
            return component != null ? component : root.AddComponent<T>();
        }

        // 얇은 실이 어둠 속에서는 거의 안 보이고 손전등 빛에는 반짝이게, 반투명·양면·매끈한 URP Lit으로 만든다.
        private static Material LoadOrCreateWebMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(WebMaterialPath);
            if (material != null)
            {
                return material;
            }

            if (!AssetDatabase.IsValidFolder(MaterialFolder))
            {
                AssetDatabase.CreateFolder("Assets/_Project/Art/Materials/Monsters", "SpiderCrab");
            }

            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", new Color(0.86f, 0.88f, 0.9f, 0.55f));
            material.SetFloat("_Smoothness", 0.85f);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_Cull", 0f);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            material.SetFloat(
                "_DstBlendAlpha",
                (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha
            );
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetShaderPassEnabled("DepthOnly", false);
            material.SetShaderPassEnabled("ShadowCaster", false);
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            // 손전등이 없어도 아주 가까이서 희미하게 보이는 정도의 자체 발광.
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", new Color(0.035f, 0.037f, 0.04f));
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            AssetDatabase.CreateAsset(material, WebMaterialPath);
            return material;
        }
    }
}
