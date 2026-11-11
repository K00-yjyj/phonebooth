using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FactoryEscape.Testing.Editor
{
    public static class MonsterSixVariantsTestSceneBuilder
    {
        private const string Root = "Assets/_Project/Sandbox/MonsterSixVariantsTest";
        private const string Models = Root + "/Models";
        private const string ControllerFolder = Root + "/Controllers";
        private const string ScenePath = Root + "/MonsterSixVariantsTest.unity";
        private const string Mixamo = "Assets/ThirdParty/Mixamo/Animations/";

        private const string HandCrawlNote =
            "HandCrawl: 기존 MonsterHandCrawl은 Monster.prefab의 서버 동기화 절차형 모션이라 이 씬에서 독립 재생하지 않습니다(미지원).";

        [MenuItem("Factory Escape/Testing/Build Monster Six Variants Test")]
        public static void Build()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            ForceModelImports();
            if (!AssetDatabase.IsValidFolder(ControllerFolder))
            {
                AssetDatabase.CreateFolder(Root, "Controllers");
            }

            var variants = new[]
            {
                BuildHumanoidVariant(
                    "LongNeck",
                    "Monster_LongNeck_WeightFix.fbx",
                    true,
                    true,
                    string.Empty
                ),
                BuildHumanoidVariant(
                    "BigEyes",
                    "Monster_BigEyes_Rigged.fbx",
                    true,
                    true,
                    "원본에 Armature가 없어 Blender 복사본에서 새로 리깅했습니다."
                ),
                BuildHumanoidVariant(
                    "TwistedHead",
                    "Monster_TwistedHead_WeightFix_Rigged.fbx",
                    true,
                    true,
                    "원본에 Armature가 없어 Blender 복사본에서 새로 리깅했습니다."
                ),
                BuildSpiderVariant(),
                // FacilityStalker's long legs sink deeper with Foot IK, so it keeps plain retargeting.
                BuildHumanoidVariant(
                    "FacilityStalker",
                    "Monster_FacilityStalker.fbx",
                    false,
                    false,
                    "CreepyCrawl: 긴 팔다리 때문에 몸이 바닥을 23~45cm 뚫어 적용하지 않았습니다(BLOCKED)."
                ),
                BuildHumanoidVariant(
                    "OfficeGirl",
                    "Monster_OfficeGirl.fbx",
                    true,
                    false,
                    "CreepyCrawl: 치마·머리카락·촉수가 다리와 겹칠 위험이 있어 적용하지 않았습니다(BLOCKED)."
                ),
            };

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = "MonsterSixVariantsTest";
            var root = new GameObject("Monster Six Variants Test");
            root.AddComponent<MonsterSixVariantsTestController>().Configure(variants);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[MonsterSixVariantsTest] Built scene: {ScenePath}");
        }

        private static void ForceModelImports()
        {
            foreach (
                var path in AssetDatabase
                    .FindAssets("t:Model", new[] { Models })
                    .Select(AssetDatabase.GUIDToAssetPath)
            )
            {
                AssetDatabase.ImportAsset(
                    path,
                    ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate
                );
            }
        }

        private static MonsterSixVariantsTestController.Variant BuildHumanoidVariant(
            string displayName,
            string fileName,
            bool footIk,
            bool creepyCrawl,
            string note
        )
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/{fileName}");
            var animator = prefab.GetComponentInChildren<Animator>(true);
            var avatarValid =
                animator != null
                && animator.avatar != null
                && animator.avatar.isValid
                && animator.avatar.isHuman;
            var bones = prefab.GetComponentInChildren<SkinnedMeshRenderer>(true).bones.Length;
            RuntimeAnimatorController controller = null;
            if (avatarValid)
            {
                var clips = new Dictionary<string, AnimationClip>
                {
                    ["Idle"] = MonsterSixVariantsMotionAuthoring.MixamoIdle,
                    ["Walk"] = MonsterSixVariantsMotionAuthoring.MixamoWalk,
                    ["Run"] = LoadClip(Mixamo + "X Bot@Fast Run.fbx", "Fast Run"),
                    ["Attack"] = LoadClip(Mixamo + "Zombie Attack.fbx", "mixamo.com"),
                };
                if (creepyCrawl)
                {
                    clips["CreepyCrawl"] = MonsterSixVariantsMotionAuthoring.MixamoCrawl;
                }

                foreach (
                    var pair in MonsterSixVariantsMotionAuthoring.BuildHumanoidMotions(
                        displayName,
                        prefab
                    )
                )
                {
                    clips[pair.Key] = pair.Value;
                }

                controller = BuildController(displayName, clips, footIk);
            }

            return new MonsterSixVariantsTestController.Variant
            {
                DisplayName = displayName,
                ModelPrefab = prefab,
                AlbedoTexture = LoadAlbedo(fileName),
                Controller = controller,
                RigDescription = avatarValid
                    ? $"Humanoid (Avatar Valid, Bone {bones}개)"
                    : $"Humanoid 후보 (Avatar Invalid, Bone {bones}개)",
                AvailabilityNote = string.Join(
                    "\n",
                    new[] { note, HandCrawlNote }.Where(line => line.Length > 0)
                ),
                IsOfficeGirl = displayName == "OfficeGirl",
            };
        }

        private static MonsterSixVariantsTestController.Variant BuildSpiderVariant()
        {
            const string SpiderPath = Models + "/Monster_SpiderCrab.fbx";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SpiderPath);
            var animator = prefab.GetComponentInChildren<Animator>(true);
            var valid = animator != null && animator.avatar != null && animator.avatar.isValid;
            var bones = prefab.GetComponentInChildren<SkinnedMeshRenderer>(true).bones.Length;
            RuntimeAnimatorController controller = null;
            if (valid)
            {
                var clips = new Dictionary<string, AnimationClip>
                {
                    ["Idle"] = LoadClip(SpiderPath, "Monster_SpiderCrab_Rig|Idle"),
                    ["Walk"] = LoadClip(SpiderPath, "Monster_SpiderCrab_Rig|Walk"),
                    ["Run"] = LoadClip(SpiderPath, "Monster_SpiderCrab_Rig|Run"),
                    ["Attack"] = LoadClip(SpiderPath, "Monster_SpiderCrab_Rig|Attack"),
                    ["Chase"] = LoadClip(SpiderPath, "Monster_SpiderCrab_Rig|Chase"),
                };
                foreach (
                    var pair in MonsterSixVariantsMotionAuthoring.BuildSpiderMotions(
                        prefab,
                        clips["Attack"],
                        clips["Chase"]
                    )
                )
                {
                    clips[pair.Key] = pair.Value;
                }

                controller = BuildController("SpiderCrab", clips, false);
            }

            return new MonsterSixVariantsTestController.Variant
            {
                DisplayName = "SpiderCrab",
                ModelPrefab = prefab,
                AlbedoTexture = LoadAlbedo("Monster_SpiderCrab.fbx"),
                Controller = controller,
                RigDescription = valid ? $"Generic (Bone {bones}개)" : "Generic Avatar Invalid",
                AvailabilityNote =
                    "CreepyCrawl·HandCrawl: Humanoid 전용 모션이라 8족 Generic 리그에는 미지원입니다.",
                IsSpiderCrab = true,
            };
        }

        private static AnimatorController BuildController(
            string monster,
            IReadOnlyDictionary<string, AnimationClip> clips,
            bool footIk
        )
        {
            // Reuse the existing asset so its GUID (and the scene reference) survives a rebuild.
            var path = $"{ControllerFolder}/MonsterSixVariants_{monster}.controller";
            var controller =
                AssetDatabase.LoadAssetAtPath<AnimatorController>(path)
                ?? AnimatorController.CreateAnimatorControllerAtPath(path);
            var stateMachine = controller.layers[0].stateMachine;
            foreach (var child in stateMachine.states)
            {
                stateMachine.RemoveState(child.state);
            }

            foreach (var pair in clips)
            {
                var state = stateMachine.AddState(pair.Key);
                state.motion = pair.Value;
                state.writeDefaultValues = true;
                // Mixamo clips were authored on X Bot; Foot IK keeps retargeted feet on the clip's foot targets.
                // The authored clips already keep the pelvis and legs in the source pose, and their foot goals
                // follow the leaned body, so IK would lift the heels instead of pinning them.
                var authored = AssetDatabase
                    .GetAssetPath(pair.Value)
                    .StartsWith(
                        MonsterSixVariantsMotionAuthoring.AnimationFolder,
                        System.StringComparison.Ordinal
                    );
                state.iKOnFeet = footIk && !authored;
                if (pair.Key == "Idle")
                {
                    stateMachine.defaultState = state;
                }
            }

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static AnimationClip LoadClip(string path, string name)
        {
            return AssetDatabase
                .LoadAllAssetsAtPath(path)
                .OfType<AnimationClip>()
                .First(clip => clip.name == name);
        }

        private static Texture2D LoadAlbedo(string modelFileName)
        {
            var textureName =
                System
                    .IO.Path.GetFileNameWithoutExtension(modelFileName)
                    .Replace("_Rigged", string.Empty)
                    .Replace("_WeightFix", string.Empty) + "_Albedo.png";
            return AssetDatabase.LoadAssetAtPath<Texture2D>($"{Models}/{textureName}");
        }
    }
}
