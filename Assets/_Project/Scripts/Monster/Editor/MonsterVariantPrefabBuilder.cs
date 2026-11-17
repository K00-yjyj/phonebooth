using System.Collections.Generic;
using FactoryEscape.Player;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace FactoryEscape.Monster.Editor
{
    // 신규 괴물 6종을 실제 게임에 쓰도록 만든다. 다시 실행하면 같은 결과로 덮어쓴다(Monster.prefab을 바꾼 뒤에도 다시 실행).
    // 각 괴물 프리팹은 Monster.prefab(AI·NavMesh·네트워크 구성)을 그대로 복사하고 작업자 모델만 신규 모델로 바꾼다.
    // 모델 자식을 루트 바로 아래에 두어 루트 Animator가 Humanoid·Generic(SpiderCrab) 모두 같은 경로로 묶는다.
    // Humanoid 전용 크롤 모션(MonsterHandCrawl·MonsterCreepyCrawl)과 그 선택기는 빼고, MonsterVariantMotion이 각자 Animator의 특수 모션을 고른다.
    // 모델·애니메이션은 Sandbox/MonsterSixVariantsTest에 그대로 둔다. 가중치 보정 임포터가 그 경로에서만 동작하기 때문이다.
    public static class MonsterVariantPrefabBuilder
    {
        private const string WorkerPrefab = "Assets/_Project/Prefabs/Monsters/Monster.prefab";
        private const string PrefabFolder = "Assets/_Project/Prefabs/Monsters/Variants";
        private const string ControllerFolder = "Assets/_Project/Art/Animations/Monster/Variants";
        private const string MaterialFolder = "Assets/_Project/Art/Materials/Monsters/Variants";
        private const string Variants = "Assets/_Project/Sandbox/MonsterSixVariantsTest";
        private const string RosterFolder = "Assets/_Project/Data/Monster/Resources";
        private const string RosterPath =
            RosterFolder + "/" + MonsterRoster.ResourcePath + ".asset";
        private const string NetworkPrefabs =
            "Assets/_Project/Settings/Networking/DefaultNetworkPrefabs.asset";
        private const string NetworkPlayer = "Assets/_Project/Prefabs/Players/NetworkPlayer.prefab";
        private const string Jumpscares = "Assets/_Project/Data/Player/DeathJumpscare";
        private const string SettingsPath = "Assets/_Project/Data/Monster/MonsterSettings.asset";
        private const string OpenDoorClip =
            "Assets/ThirdParty/Mixamo/Animations/X Bot@Open Door Outwards.fbx";

        // 1라운드는 작업자 100%, 2라운드부터 작업자 20%·신규 6종이 80%를 나눠 각 13.33%.
        private const float WorkerLaterWeight = 20f;
        private const float VariantLaterWeight = 80f / 6f;

        // 일반 공격은 작업자처럼 짧게, 특수 공격은 공격 후 멈춤(AttackRecovery) 안에 끝나게 재생 속도를 맞춘다.
        private const float NormalAttackSeconds = 0.6f;
        private const float MaxSpecialAttackSeconds = 1.6f;

        // LongNeck 특수 공격 클립(LongNeck_NeckLunge)에서 목을 다 내미는 시점의 비율.
        private const float LongNeckThrustPeak = 0.46f;

        // 목 뿌리 뼈(0)와 머리 뼈(1) 사이에서 이 지점 위쪽을 머리로 떼어 낸다. 목 뼈에 이만큼 넘게 묶인 정점은 머리로 친다.
        private const float LongNeckCut = 0.25f;
        private const float LongNeckBoneShare = 0.5f;

        // 얼굴과 헬멧 앞쪽은 가슴 뼈(spine.003)에 묶여 있어 뼈로는 가릴 수 없다. 머리 뼈 기준 이 상자 안도 머리로 친다.
        private static readonly Bounds _longNeckHeadBox = new(
            new Vector3(0f, 0.2f, 0.075f),
            new Vector3(0.5f, 0.56f, 0.75f)
        );
        private const float LongNeckRadius = 0.06f;

        private struct Variant
        {
            public string Name;
            public string Model;
            public bool FootIk;
        }

        // 순서는 비율표와 플레이어 점프스케어 목록의 순번(작업자 0번 다음)과 같다.
        private static readonly Variant[] _variants =
        {
            new()
            {
                Name = "BigEyes",
                Model = "Monster_BigEyes_Rigged.fbx",
                FootIk = true,
            },
            new()
            {
                Name = "LongNeck",
                Model = "Monster_LongNeck_WeightFix.fbx",
                FootIk = true,
            },
            new()
            {
                Name = "TwistedHead",
                Model = "Monster_TwistedHead_WeightFix_Rigged.fbx",
                FootIk = true,
            },
            new()
            {
                Name = "SpiderCrab",
                Model = "Monster_SpiderCrab.fbx",
                FootIk = false,
            },
            // 긴 다리가 Foot IK에서 바닥을 파고들어 미리보기와 같이 끈다.
            new()
            {
                Name = "FacilityStalker",
                Model = "Monster_FacilityStalker.fbx",
                FootIk = false,
            },
            new()
            {
                Name = "OfficeGirl",
                Model = "Monster_OfficeGirl.fbx",
                FootIk = true,
            },
        };

        [MenuItem("Factory Escape/Monster/Build Variant Monsters")]
        public static void Build()
        {
            EnsureFolder(PrefabFolder);
            EnsureFolder(ControllerFolder);
            EnsureFolder(MaterialFolder);
            EnsureFolder(RosterFolder);
            var settings = AssetDatabase.LoadAssetAtPath<MonsterSettings>(SettingsPath);
            var prefabs = new List<NetworkObject>();
            foreach (var variant in _variants)
            {
                var controller = BuildController(variant, settings);
                var material = BuildMaterial(variant);
                prefabs.Add(BuildPrefab(variant, controller, material));
            }

            BuildRoster(prefabs);
            RegisterNetworkPrefabs(prefabs);
            ConnectJumpscares();
            SetWorkerChaseWeights();
            AssetDatabase.SaveAssets();
            Debug.Log($"[MonsterVariantPrefabBuilder] 신규 괴물 {prefabs.Count}종을 만들었습니다.");
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            int slash = path.LastIndexOf('/');
            EnsureFolder(path.Substring(0, slash));
            AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
        }

        // 미리보기 컨트롤러의 상태별 클립을 가져와 실제 게임 파라미터(Speed·Attack·OpenDoor·ChaseKind·AttackKind)로 다시 짠다.
        private static AnimatorController BuildController(Variant variant, MonsterSettings settings)
        {
            var source = AssetDatabase.LoadAssetAtPath<AnimatorController>(
                $"{Variants}/Controllers/MonsterSixVariants_{variant.Name}.controller"
            );
            var clips = new Dictionary<string, Motion>();
            foreach (var child in source.layers[0].stateMachine.states)
            {
                clips[child.state.name] = child.state.motion;
            }

            string path = $"{ControllerFolder}/Monster_{variant.Name}.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            }

            Clear(controller);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("OpenDoor", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("ChaseKind", AnimatorControllerParameterType.Int);
            controller.AddParameter("AttackKind", AnimatorControllerParameterType.Int);
            var machine = controller.layers[0].stateMachine;

            // 작업자 Monster.controller와 같은 기준(Speed 0 정지·2 걷기·5 달리기).
            var locomotion = controller.CreateBlendTreeInController("Locomotion", out var tree, 0);
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.AddChild(clips["Idle"], 0f);
            tree.AddChild(clips["Walk"], 2f);
            tree.AddChild(clips["Run"], 5f);
            locomotion.iKOnFeet = variant.FootIk;
            machine.defaultState = locomotion;

            var chase = machine.AddState("SpecialChase");
            chase.motion = clips["SpecialChase"];
            chase.iKOnFeet = variant.FootIk;
            var toChase = locomotion.AddTransition(chase);
            toChase.hasExitTime = false;
            toChase.duration = 0.2f;
            toChase.AddCondition(AnimatorConditionMode.Equals, 1f, "ChaseKind");
            toChase.AddCondition(AnimatorConditionMode.Greater, 2.5f, "Speed");
            Back(chase, locomotion).AddCondition(AnimatorConditionMode.NotEqual, 1f, "ChaseKind");
            Back(chase, locomotion).AddCondition(AnimatorConditionMode.Less, 1.5f, "Speed");

            float recovery = settings != null ? settings.AttackRecovery : 2f;
            // LongNeck의 특수 공격은 목 뻗기 공격(MonsterNeckLunge)이다. 목을 다 내미는 순간을 목 뻗기 선딜레이에 맞춘다.
            float specialSeconds =
                variant.Name == "LongNeck" && settings != null
                    ? settings.LungeWindup / LongNeckThrustPeak
                    : Mathf.Min(MaxSpecialAttackSeconds, recovery);
            AddAttack(machine, locomotion, "Attack", clips["Attack"], 0, NormalAttackSeconds);
            AddAttack(
                machine,
                locomotion,
                "SpecialAttack",
                clips["SpecialAttack"],
                1,
                specialSeconds
            );

            // 문 여는 동작은 Humanoid면 작업자와 같은 클립, Generic(SpiderCrab)은 해당 클립이 없어 정지 동작을 쓴다.
            var door = machine.AddState("OpenDoor");
            door.motion =
                variant.Name == "SpiderCrab"
                    ? clips["Idle"]
                    : AssetDatabase.LoadAssetAtPath<AnimationClip>(OpenDoorClip);
            var toDoor = machine.AddAnyStateTransition(door);
            toDoor.duration = 0.1f;
            toDoor.canTransitionToSelf = false;
            toDoor.AddCondition(AnimatorConditionMode.If, 0f, "OpenDoor");
            var doorBack = door.AddTransition(locomotion);
            doorBack.hasExitTime = true;
            doorBack.exitTime = 0.44f;
            doorBack.duration = 0.2f;

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static AnimatorStateTransition Back(AnimatorState from, AnimatorState to)
        {
            var transition = from.AddTransition(to);
            transition.hasExitTime = false;
            transition.duration = 0.2f;
            return transition;
        }

        // 공격 길이를 seconds에 맞추고, 끝나면 이동 상태로 부드럽게 돌아간다. 판정·데미지는 MonsterBrain이 따로 정한다.
        private static void AddAttack(
            AnimatorStateMachine machine,
            AnimatorState locomotion,
            string name,
            Motion motion,
            int kind,
            float seconds
        )
        {
            var state = machine.AddState(name);
            state.motion = motion;
            float length = motion is AnimationClip clip ? clip.length : seconds;
            state.speed = Mathf.Max(1f, length / seconds);
            var enter = machine.AddAnyStateTransition(state);
            enter.duration = 0.1f;
            enter.canTransitionToSelf = false;
            enter.AddCondition(AnimatorConditionMode.If, 0f, "Attack");
            enter.AddCondition(AnimatorConditionMode.Equals, kind, "AttackKind");
            var exit = state.AddTransition(locomotion);
            exit.hasExitTime = true;
            exit.exitTime = 0.9f;
            exit.duration = 0.15f;
        }

        private static void Clear(AnimatorController controller)
        {
            controller.parameters = System.Array.Empty<AnimatorControllerParameter>();
            while (controller.layers.Length > 1)
            {
                controller.RemoveLayer(controller.layers.Length - 1);
            }

            var machine = controller.layers[0].stateMachine;
            foreach (var transition in machine.anyStateTransitions)
            {
                machine.RemoveAnyStateTransition(transition);
            }

            foreach (var child in machine.states)
            {
                machine.RemoveState(child.state);
            }
        }

        private static Material BuildMaterial(Variant variant)
        {
            string path = $"{MaterialFolder}/Monster_{variant.Name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            string albedoName = variant
                .Model.Replace("_WeightFix", string.Empty)
                .Replace("_Rigged", string.Empty)
                .Replace(".fbx", "_Albedo.png");
            material.SetTexture(
                "_BaseMap",
                AssetDatabase.LoadAssetAtPath<Texture2D>($"{Variants}/Models/{albedoName}")
            );
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", 0.2f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static NetworkObject BuildPrefab(
            Variant variant,
            AnimatorController controller,
            Material material
        )
        {
            var root = (GameObject)
                PrefabUtility.InstantiatePrefab(
                    AssetDatabase.LoadAssetAtPath<GameObject>(WorkerPrefab)
                );
            try
            {
                PrefabUtility.UnpackPrefabInstance(
                    root,
                    PrefabUnpackMode.Completely,
                    InteractionMode.AutomatedAction
                );
                root.name = $"Monster_{variant.Name}";
                // 작업자 뼈대·옷 메시를 지우고 숨소리 AudioSource 자식만 남긴다.
                for (int i = root.transform.childCount - 1; i >= 0; i--)
                {
                    var child = root.transform.GetChild(i).gameObject;
                    if (child.GetComponent<AudioSource>() == null)
                    {
                        Object.DestroyImmediate(child);
                    }
                }

                var avatar = ReplaceModel(root, $"{Variants}/Models/{variant.Model}", material);
                if (variant.Name == "OfficeGirl")
                {
                    AddSmoothNormals(root);
                    root.AddComponent<OfficeGirlLightsOut>();
                    AddApparition(root);
                    UseHeelFootsteps(root);
                }

                if (variant.Name == "FacilityStalker")
                {
                    AddStalker(root);
                }

                var animator = root.GetComponent<Animator>();
                animator.avatar = avatar;
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;

                Object.DestroyImmediate(root.GetComponent<MonsterChasePicker>());
                Object.DestroyImmediate(root.GetComponent<MonsterHandCrawl>());
                Object.DestroyImmediate(root.GetComponent<MonsterCreepyCrawl>());
                if (root.GetComponent<MonsterVariantMotion>() == null)
                {
                    root.AddComponent<MonsterVariantMotion>();
                }

                if (variant.Name == "LongNeck")
                {
                    AddNeckLunge(root);
                }

                // 괴물별 대표 기술. 다시 만들어도 빠지지 않게 여기서 붙인다(S15P31E107-586).
                if (variant.Name == "TwistedHead")
                {
                    TwistedHeadScreamSetup.Apply(root);
                }

                if (variant.Name == "BigEyes")
                {
                    var peek = new SerializedObject(root.AddComponent<BigEyesHideoutPeek>());
                    peek.FindProperty("_grinClip").objectReferenceValue =
                        AssetDatabase.LoadAssetAtPath<AudioClip>(
                            "Assets/_Project/Audio/SFX/Monster/BigEyes_Grin.wav"
                        );
                    peek.ApplyModifiedPropertiesWithoutUndo();

                    var mouth = new SerializedObject(root.AddComponent<BigEyesDeathMouth>());
                    mouth.FindProperty("_mouthOpenSound").objectReferenceValue =
                        AssetDatabase.LoadAssetAtPath<AudioClip>(
                            "Assets/_Project/Audio/SFX/Monster/BigEyes_MouthOpen.wav"
                        );
                    mouth.FindProperty("_swallowSound").objectReferenceValue =
                        AssetDatabase.LoadAssetAtPath<AudioClip>(
                            "Assets/_Project/Audio/SFX/Monster/BigEyes_Swallow.wav"
                        );
                    mouth.ApplyModifiedPropertiesWithoutUndo();
                }

                var source = root.GetComponent<MonsterJumpscareSource>();
                if (source == null)
                {
                    source = root.AddComponent<MonsterJumpscareSource>();
                }

                var sourceData = new SerializedObject(source);
                sourceData.FindProperty("_profile").objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<MonsterJumpscareProfile>(
                        $"{Jumpscares}/MonsterJumpscare_{variant.Name}.asset"
                    );
                sourceData.ApplyModifiedPropertiesWithoutUndo();
                if (variant.Name == "SpiderCrab")
                {
                    SpiderCrabGimmickSetup.Apply(root);
                }

                // NetworkAnimator는 Editor의 OnValidate에서 동기화할 파라미터·전환 목록을 컨트롤러로부터 다시 만든다.
                Validate(root.GetComponent<NetworkAnimator>());
                string path = $"{PrefabFolder}/Monster_{variant.Name}.prefab";
                var saved = PrefabUtility.SaveAsPrefabAsset(root, path);
                // 새 프리팹마다 고유한 네트워크 ID를 받는다.
                var network = saved.GetComponent<NetworkObject>();
                Validate(network);
                EditorUtility.SetDirty(saved);
                PrefabUtility.SavePrefabAsset(saved);
                return network;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // LongNeck은 목 뻗기 모션을 무작위 특수 공격으로 쓰지 않고, 일반 공격 거리 밖에서 실제로 목을 뻗을 때만 쓴다.
        // 뻗는 동안 머리를 통째로 옮길 수 있게, 어느 삼각형이 머리인지 표시해 넣는다(MonsterNeckLunge가 게임에서 메시를 나눈다).
        private static void AddNeckLunge(GameObject root)
        {
            var motion = new SerializedObject(root.GetComponent<MonsterVariantMotion>());
            motion.FindProperty("_specialAttackCount").intValue = 0;
            motion.ApplyModifiedPropertiesWithoutUndo();

            var renderer = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
            var source = renderer.sharedMesh;
            var bones = renderer.bones;
            var bindposes = source.bindposes;
            int neckIndex = System.Array.FindIndex(bones, bone => bone.name == "NeckLong_01");
            int headIndex = System.Array.FindIndex(bones, bone => bone.name == "NeckLong_04");
            Vector3 neckPoint = bindposes[neckIndex].inverse.GetColumn(3);
            Vector3 headPoint = bindposes[headIndex].inverse.GetColumn(3);
            var span = headPoint - neckPoint;

            // 머리 정점: 자르는 지점보다 머리 쪽에 있고, 목·머리 뼈에 주로 묶여 있거나 머리 상자 안에 있다.
            var toHead = bindposes[headIndex];
            var vertices = source.vertices;
            var uv = source.uv;
            var perVertex = source.GetBonesPerVertex();
            var weights = source.GetAllBoneWeights();
            var isHead = new bool[vertices.Length];
            var neckSkin = new List<Vector2>();
            int read = 0;
            for (int v = 0; v < vertices.Length; v++)
            {
                float share = 0f;
                for (int k = 0; k < perVertex[v]; k++, read++)
                {
                    if (bones[weights[read].boneIndex].IsChildOf(bones[neckIndex]))
                    {
                        share += weights[read].weight;
                    }
                }

                var offset = vertices[v] - neckPoint;
                float along = Vector3.Dot(offset, span) / span.sqrMagnitude;
                isHead[v] =
                    along >= LongNeckCut
                    && (
                        share > LongNeckBoneShare
                        || _longNeckHeadBox.Contains(toHead.MultiplyPoint3x4(vertices[v]))
                    );
                if (share > 0.9f && along > 0.3f && along < 0.7f)
                {
                    neckSkin.Add(uv[v]);
                }
            }

            weights.Dispose();
            perVertex.Dispose();

            // 삼각형마다 한 비트. 꼭짓점 둘 이상이 머리면 머리 삼각형이다.
            var triangles = source.triangles;
            var headMask = new byte[((triangles.Length / 3) + 7) / 8];
            int headCount = 0;
            for (int t = 0; t < triangles.Length; t += 3)
            {
                int heads =
                    (isHead[triangles[t]] ? 1 : 0)
                    + (isHead[triangles[t + 1]] ? 1 : 0)
                    + (isHead[triangles[t + 2]] ? 1 : 0);
                if (heads >= 2)
                {
                    headMask[t / 3 / 8] |= (byte)(1 << (t / 3 % 8));
                    headCount++;
                }
            }

            var cut = neckPoint + (span * LongNeckCut);
            var lunge = root.GetComponent<MonsterNeckLunge>();
            if (lunge == null)
            {
                lunge = root.AddComponent<MonsterNeckLunge>();
            }

            var data = new SerializedObject(lunge);
            data.FindProperty("_settings").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<MonsterSettings>(SettingsPath);
            data.FindProperty("_renderer").objectReferenceValue = renderer;
            var mask = data.FindProperty("_headTriangles");
            mask.arraySize = headMask.Length;
            for (int i = 0; i < headMask.Length; i++)
            {
                mask.GetArrayElementAtIndex(i).intValue = headMask[i];
            }

            data.FindProperty("_neckBone").objectReferenceValue = bones[neckIndex];
            data.FindProperty("_headBone").objectReferenceValue = bones[headIndex];
            data.FindProperty("_bodyCut").vector3Value = bindposes[neckIndex].MultiplyPoint3x4(cut);
            data.FindProperty("_headCut").vector3Value = toHead.MultiplyPoint3x4(cut);
            data.FindProperty("_neckRadius").floatValue = LongNeckRadius;
            data.FindProperty("_neckUv").vector2Value = SkinTone(
                neckSkin,
                $"{Variants}/Models/Monster_LongNeck_Albedo.png"
            );
            data.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log(
                $"[MonsterVariantPrefabBuilder] LongNeck 머리 삼각형 {headCount}개, 몸 {(triangles.Length / 3) - headCount}개"
            );
        }

        // 목 통은 한 가지 색이다. 목 정점들이 가리키는 텍스처 색 가운데 밝은 쪽(어두운 끈·그늘이 아닌 살갗)을 고른다.
        private static Vector2 SkinTone(List<Vector2> candidates, string albedoPath)
        {
            var albedo = new Texture2D(2, 2);
            albedo.LoadImage(System.IO.File.ReadAllBytes(albedoPath));
            candidates.Sort(
                (a, b) =>
                    albedo
                        .GetPixelBilinear(a.x, a.y)
                        .grayscale.CompareTo(albedo.GetPixelBilinear(b.x, b.y).grayscale)
            );
            Object.DestroyImmediate(albedo);
            return candidates[candidates.Count * 19 / 20];
        }

        // 모델 루트의 자식(뼈대·메시)을 괴물 루트 바로 아래로 옮겨 Animator 경로를 모델 파일과 같게 한다.
        private static Avatar ReplaceModel(GameObject root, string modelPath, Material material)
        {
            var model = (GameObject)
                PrefabUtility.InstantiatePrefab(
                    AssetDatabase.LoadAssetAtPath<GameObject>(modelPath)
                );
            PrefabUtility.UnpackPrefabInstance(
                model,
                PrefabUnpackMode.Completely,
                InteractionMode.AutomatedAction
            );
            var modelAnimator = model.GetComponent<Animator>();
            var avatar = modelAnimator != null ? modelAnimator.avatar : null;
            model.transform.SetParent(root.transform, false);
            while (model.transform.childCount > 0)
            {
                model.transform.GetChild(0).SetParent(root.transform, true);
            }

            Object.DestroyImmediate(model);
            foreach (var renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var materials = new Material[renderer.sharedMaterials.Length];
                for (int i = 0; i < materials.Length; i++)
                {
                    materials[i] = material;
                }

                renderer.sharedMaterials = materials;
                renderer.updateWhenOffscreen = false;
            }

            return avatar;
        }

        // 가짜 오피스녀 환영은 외형만 있는 점프스케어 모델을 복제해 쓴다.
        private static void AddApparition(GameObject root)
        {
            var data = new SerializedObject(root.AddComponent<OfficeGirlApparition>());
            data.FindProperty("_model").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/_Project/Data/Player/DeathJumpscare/OfficeGirlModel/Monster_OfficeGirl_Jumpscare.prefab"
                );
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        // 작업자 괴물 발소리 대신 하이힐 한 걸음만 쓰고, 음을 낮추지 않아 날카롭게 낸다.
        // 거리 감쇠·걷기/추격 크기는 MonsterSounds 그대로다.
        private static void UseHeelFootsteps(GameObject root)
        {
            var sounds = new SerializedObject(root.GetComponent<MonsterSounds>());
            var clips = sounds.FindProperty("_footstepClips");
            clips.arraySize = 1;
            clips.GetArrayElementAtIndex(0).objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<AudioClip>(
                    "Assets/_Project/Audio/SFX/Monster/OfficeGirl_HeelStep.wav"
                );
            sounds.FindProperty("_footstepPitchMinimum").floatValue = 1f;
            sounds.FindProperty("_footstepPitchMaximum").floatValue = 1f;
            sounds.ApplyModifiedPropertiesWithoutUndo();
        }

        // OfficeGirl 원본 노멀은 크게 갈라져 조명에서 얼굴이 각진 면으로 깨진다. 점프스케어용으로 구운 부드러운 노멀을 같이 쓴다.
        private static void AddSmoothNormals(GameObject root)
        {
            var component = root.AddComponent<JumpscareSmoothNormals>();
            var data = new SerializedObject(component);
            data.FindProperty("_renderer").objectReferenceValue =
                root.GetComponentInChildren<SkinnedMeshRenderer>(true);
            data.FindProperty("_normals").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<TextAsset>(
                    $"{Jumpscares}/OfficeGirlModel/Monster_OfficeGirl_Jumpscare_Normals.bytes"
                );
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        // FacilityStalker는 눈이 거의 멀고 귀가 예민한 전용 설정을 쓰고, 소리로 미행·돌진하는 MonsterStalker와 표적 전용 신호를 붙인다(S15P31E107-584).
        // 신호 소리는 작업자에게서 복사해 온 괴물 발소리·숨소리를 그대로 쓴다.
        internal static void AddStalker(GameObject root)
        {
            const string Folder = "Assets/_Project/Data/Monster/FacilityStalker";
            var settings = AssetDatabase.LoadAssetAtPath<MonsterSettings>(
                $"{Folder}/MonsterSettings_FacilityStalker.asset"
            );
            var noise = AssetDatabase.LoadAssetAtPath<FactoryEscape.Audio.NoiseSettings>(
                $"{Folder}/NoiseSettings_FacilityStalker.asset"
            );
            var stalkerSettings = AssetDatabase.LoadAssetAtPath<StalkerSettings>(
                $"{Folder}/StalkerSettings_FacilityStalker.asset"
            );

            SetReference(root.GetComponent<MonsterBrain>(), "_settings", settings);
            SetReference(root.GetComponent<MonsterVision>(), "_settings", settings);
            SetReference(root.GetComponent<MonsterHearing>(), "_noiseSettings", noise);

            var stalker = root.GetComponent<MonsterStalker>();
            if (stalker == null)
            {
                stalker = root.AddComponent<MonsterStalker>();
            }

            SetReference(stalker, "_settings", stalkerSettings);
            SetReference(stalker, "_noiseSettings", noise);

            var cues = root.GetComponent<StalkerCues>();
            if (cues == null)
            {
                cues = root.AddComponent<StalkerCues>();
            }

            var sounds = new SerializedObject(root.GetComponent<MonsterSounds>());
            var cueData = new SerializedObject(cues);
            var steps = sounds.FindProperty("_footstepClips");
            var echoes = cueData.FindProperty("_echoSteps");
            echoes.arraySize = steps.arraySize;
            for (int i = 0; i < steps.arraySize; i++)
            {
                echoes.GetArrayElementAtIndex(i).objectReferenceValue = steps
                    .GetArrayElementAtIndex(i)
                    .objectReferenceValue;
            }

            var breath = (AudioSource)sounds.FindProperty("_breath").objectReferenceValue;
            cueData.FindProperty("_closeBreath").objectReferenceValue =
                breath != null ? breath.clip : null;
            cueData.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetReference(Object component, string field, Object value)
        {
            var data = new SerializedObject(component);
            data.FindProperty(field).objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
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

        private static void BuildRoster(List<NetworkObject> variants)
        {
            var roster = AssetDatabase.LoadAssetAtPath<MonsterRoster>(RosterPath);
            if (roster == null)
            {
                roster = ScriptableObject.CreateInstance<MonsterRoster>();
                AssetDatabase.CreateAsset(roster, RosterPath);
            }

            var data = new SerializedObject(roster);
            var entries = data.FindProperty("_entries");
            entries.arraySize = variants.Count + 1;
            SetEntry(
                entries.GetArrayElementAtIndex(0),
                AssetDatabase.LoadAssetAtPath<NetworkObject>(WorkerPrefab),
                100f,
                WorkerLaterWeight
            );
            for (int i = 0; i < variants.Count; i++)
            {
                SetEntry(
                    entries.GetArrayElementAtIndex(i + 1),
                    variants[i],
                    0f,
                    VariantLaterWeight
                );
            }

            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetEntry(
            SerializedProperty entry,
            NetworkObject prefab,
            float first,
            float later
        )
        {
            entry.FindPropertyRelative("Prefab").objectReferenceValue = prefab;
            entry.FindPropertyRelative("FirstRoundWeight").floatValue = first;
            entry.FindPropertyRelative("LaterRoundWeight").floatValue = later;
        }

        private static void RegisterNetworkPrefabs(List<NetworkObject> prefabs)
        {
            var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(NetworkPrefabs);
            foreach (var prefab in prefabs)
            {
                if (!list.Contains(prefab.gameObject))
                {
                    list.Add(new NetworkPrefab { Prefab = prefab.gameObject });
                }
            }

            EditorUtility.SetDirty(list);
        }

        // 모든 피어가 같은 순번으로 프로필을 찾도록 플레이어 프리팹 목록을 작업자 다음 6종 순서로 맞춘다.
        private static void ConnectJumpscares()
        {
            var player = AssetDatabase.LoadAssetAtPath<GameObject>(NetworkPlayer);
            var data = new SerializedObject(player.GetComponent<PlayerDeathJumpscare>());
            var profiles = data.FindProperty("_profiles");
            profiles.arraySize = _variants.Length + 1;
            profiles.GetArrayElementAtIndex(0).objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<MonsterJumpscareProfile>(
                    $"{Jumpscares}/MonsterJumpscare_Worker.asset"
                );
            for (int i = 0; i < _variants.Length; i++)
            {
                profiles.GetArrayElementAtIndex(i + 1).objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<MonsterJumpscareProfile>(
                        $"{Jumpscares}/MonsterJumpscare_{_variants[i].Name}.asset"
                    );
            }

            data.ApplyModifiedPropertiesWithoutUndo();
        }

        // 작업자 추격: 일반 Run 60, 특수 40을 CreepyCrawl·FastCreepyCrawl·HandCrawl이 나눈다.
        private static void SetWorkerChaseWeights()
        {
            var worker = AssetDatabase.LoadAssetAtPath<GameObject>(WorkerPrefab);
            var data = new SerializedObject(worker.GetComponent<MonsterChasePicker>());
            data.FindProperty("_runWeight").floatValue = 60f;
            data.FindProperty("_creepyCrawlWeight").floatValue = 13.33f;
            data.FindProperty("_fastCreepyCrawlWeight").floatValue = 13.33f;
            data.FindProperty("_handCrawlWeight").floatValue = 13.34f;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
