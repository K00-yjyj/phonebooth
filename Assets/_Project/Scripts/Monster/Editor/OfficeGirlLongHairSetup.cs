using UnityEditor;
using UnityEngine;

namespace FactoryEscape.Monster.Editor
{
    // 오피스녀 프리팹에 바닥까지 끌리는 긴 머리(S15P31E107-594)를 붙인다.
    // 긴 머리는 원래 머리카락과 같은 둥근 다발 100개를 원래 오피스녀 재질·텍스처(머리카락 부분 UV)로 만든 FBX(OfficeGirl_HairLocks)다.
    // 별도 메시라 원래 몸 메시의 정점 데이터(부드러운 노멀·얼굴 기준점)는 그대로다.
    // 머리 뼈대 뿌리는 오피스녀 Head 뼈 아래로 옮겨, 바인드 자세에서 FBX와 같은 자리에 오게 둔다.
    // MonsterVariantPrefabBuilder가 프리팹을 다시 만들 때도 Apply를 불러 같은 상태를 유지한다.
    public static class OfficeGirlLongHairSetup
    {
        private const string PrefabPath =
            "Assets/_Project/Prefabs/Monsters/Variants/Monster_OfficeGirl.prefab";
        private const string Folder = "Assets/_Project/Art/Models/OfficeGirl";
        private const string HairModelPath = Folder + "/OfficeGirl_HairLocks.fbx";
        private const string MaterialPath =
            "Assets/_Project/Art/Materials/Monsters/Variants/Monster_OfficeGirl.mat";
        private const string BodyModelPath =
            "Assets/_Project/Sandbox/MonsterSixVariantsTest/Models/Monster_OfficeGirl.fbx";
        private const string HairObjectName = "OfficeGirl_LongHair";

        [MenuItem("Tools/PHONE BOOTH/Monster/Add OfficeGirl Long Hair")]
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

            Debug.Log($"[OfficeGirlLongHairSetup] {PrefabPath}에 긴 머리를 붙였습니다.");
        }

        public static void Apply(GameObject root)
        {
            Transform head = FindDeep(root.transform, "Head");
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(HairModelPath);
            if (head == null || model == null)
            {
                Debug.LogError(
                    "[OfficeGirlLongHairSetup] Head 뼈나 긴 머리 FBX를 찾지 못했습니다."
                );
                return;
            }

            RemoveOld(root.transform);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
            PrefabUtility.UnpackPrefabInstance(
                instance,
                PrefabUnpackMode.Completely,
                InteractionMode.AutomatedAction
            );
            instance.name = HairObjectName + "_Model";
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;
            Object.DestroyImmediate(instance.GetComponent<Animator>());

            var renderer = instance.GetComponentInChildren<SkinnedMeshRenderer>();
            renderer.sharedMaterial = LoadOrCreateMaterial();
            renderer.updateWhenOffscreen = true;
            renderer.transform.SetParent(root.transform, true);
            renderer.name = HairObjectName;

            // 뿌리를 Head 아래로: 몸 FBX의 바인드 자세 Head 기준 상대 위치를 그대로 쓴다.
            Transform hairRoot = FindDeep(instance.transform, "LongHair_Root");
            Transform bindHead = FindDeep(
                AssetDatabase.LoadAssetAtPath<GameObject>(BodyModelPath).transform,
                "Head"
            );
            // 프리팹 루트가 원점·기본 방향이 아닐 수 있어 괴물 루트 기준(모델 공간)으로 바꿔 계산한다.
            Vector3 modelPosition = root.transform.InverseTransformPoint(hairRoot.position);
            Quaternion modelRotation =
                Quaternion.Inverse(root.transform.rotation) * hairRoot.rotation;
            Vector3 localPosition =
                Quaternion.Inverse(bindHead.rotation) * (modelPosition - bindHead.position);
            Quaternion localRotation = Quaternion.Inverse(bindHead.rotation) * modelRotation;
            hairRoot.SetParent(head, false);
            hairRoot.localPosition = localPosition;
            hairRoot.localRotation = localRotation;
            hairRoot.localScale = Vector3.one;
            Object.DestroyImmediate(instance);

            // 예전(관 모양) 버전 값이 남지 않게 새로 붙인다.
            Object.DestroyImmediate(root.GetComponent<OfficeGirlHairGrowth>());
            root.AddComponent<OfficeGirlHairGrowth>();

            // 원래 머리카락·촉수 뼈도 걸을 때 살짝 흔들리게 한다.
            if (root.GetComponent<OfficeGirlHairSway>() == null)
            {
                root.AddComponent<OfficeGirlHairSway>();
            }

            UseOriginalBody(root.transform);
        }

        // 몸은 원래 FBX 메시 그대로 쓴다(예전에 시험한 몸 메시 수정본이 남아 있으면 되돌린다).
        private static void UseOriginalBody(Transform root)
        {
            var body = FindDeep(root, "Monster_OfficeGirl_Mesh")
                ?.GetComponent<SkinnedMeshRenderer>();
            if (body == null)
            {
                return;
            }

            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(BodyModelPath))
            {
                if (asset is Mesh mesh)
                {
                    body.sharedMesh = mesh;
                }
            }
        }

        private static void RemoveOld(Transform root)
        {
            foreach (
                var name in new[] { HairObjectName, HairObjectName + "_Model", "LongHair_Root" }
            )
            {
                Transform old = FindDeep(root, name);
                while (old != null)
                {
                    Object.DestroyImmediate(old.gameObject);
                    old = FindDeep(root, name);
                }
            }
        }

        // 원래 몸과 같은 재질을 써서 질감·빛 받는 느낌을 똑같이 맞춘다.
        private static Material LoadOrCreateMaterial()
        {
            return AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        }

        private static Transform FindDeep(Transform parent, string name)
        {
            foreach (var child in parent.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == name)
                {
                    return child;
                }
            }

            return null;
        }
    }
}
