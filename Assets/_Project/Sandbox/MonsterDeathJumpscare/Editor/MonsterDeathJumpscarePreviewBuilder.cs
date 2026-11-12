using FactoryEscape.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace FactoryEscape.Testing.Editor
{
    // 괴물 7종 사망 점프스케어 프로필과 미리보기 씬을 만든다. 값은 이 표가 기준이며, 다시 실행하면 같은 값으로 덮어쓴다.
    // 작업자 괴물 프로필만 게임 데이터(Data/Player)에 두고, 아직 게임에 연결되지 않은 신규 6종은 이 테스트 폴더에 둔다.
    public static class MonsterDeathJumpscarePreviewBuilder
    {
        private const string Root = "Assets/_Project/Sandbox/MonsterDeathJumpscare";
        private const string GameProfiles = "Assets/_Project/Data/Player/DeathJumpscare";
        private const string ScenePath = Root + "/MonsterDeathJumpscarePreview.unity";
        private const string Variants = "Assets/_Project/Sandbox/MonsterSixVariantsTest";
        private const string Scream =
            "Assets/_Project/Audio/SFX/Player/Player_MonsterEncounter.wav";

        private struct Entry
        {
            public string Name;
            public string Folder;
            public string Model;
            public string Albedo;
            public string Controller;
            public string Pose;
            public float PoseTime;
            public string HeadBone;
            public Vector3 Start;
            public Vector3 End;
            public float Rush;
            public float Sharpness;
            public float Hold;
            public float Lean;
            public Vector3 Body;
            public float HeadAim;
            public Vector3 Head;
            public float Jitter;
            public float JitterRate;
            public float Shake;
            public float Fov;
            public float Pitch;
            public float Light;
            public float PreRush;
            public bool Pull;
            public JumpscareBoneMotion[] Motions;
        }

        private static readonly Vector3 _right = Vector3.right;
        private static readonly Vector3 _up = Vector3.up;
        private static readonly Vector3 _forward = Vector3.forward;

        private static JumpscareBoneMotion M(
            string bones,
            JumpscareBoneMove move,
            Vector3 axis,
            float degrees,
            float frequency,
            float start,
            float end,
            float ramp,
            float chainPhase = 0f
        )
        {
            return new JumpscareBoneMotion
            {
                Bones = bones,
                Move = move,
                Axis = axis,
                Degrees = degrees,
                Frequency = frequency,
                Start = start,
                End = end,
                Ramp = ramp,
                ChainPhase = chainPhase,
            };
        }

        // 괴물마다 다가오는 방향·속도·머리 꺾임을 다르게 잡는다(카메라 기준 x 오른쪽, y 위, z 앞, 머리 뼈 위치).
        private static readonly Entry[] _entries =
        {
            // 방독면 작업자: 오른쪽 아래에서 정면으로 몸을 던져 방독면을 들이민다.
            new Entry
            {
                Name = "MonsterJumpscare_Worker",
                Folder = GameProfiles,
                // 실제 괴물과 같은 외형(갈고리·공구벨트 포함)이어야 공격에서 점프스케어로 넘어갈 때 모델이 바뀌어 보이지 않는다.
                // 연출이 AI·네트워크 부품을 떼어 내고 화면용 외형만 쓴다.
                Model = "Assets/_Project/Prefabs/Monsters/Monster.prefab",
                Controller = "Assets/_Project/Art/Animations/Monster/Monster.controller",
                Pose = "Attack",
                PoseTime = 0.35f,
                Start = new Vector3(0.35f, -0.3f, 2.4f),
                End = new Vector3(0f, -0.05f, 0.45f),
                Rush = 0.18f,
                Sharpness = 3f,
                Hold = 1.1f,
                Lean = 0.04f,
                HeadAim = 0.85f,
                Head = new Vector3(0f, 0f, 8f),
                Jitter = 5f,
                JitterRate = 18f,
                Shake = 2.5f,
                Fov = -10f,
                Pitch = 1f,
            },
            // 왕눈이: 아래에서 솟아올라 큰 눈을 위로 치켜뜨고 거의 흔들림 없이 노려본다.
            new Entry
            {
                Name = "MonsterJumpscare_BigEyes",
                Folder = GameProfiles,
                Model = Variants + "/Models/Monster_BigEyes_Rigged.fbx",
                Albedo = Variants + "/Models/Monster_BigEyes_Albedo.png",
                Controller = Variants + "/Controllers/MonsterSixVariants_BigEyes.controller",
                Pose = "SpecialAttack",
                PoseTime = 0.5f,
                Start = new Vector3(0f, -1.1f, 1.6f),
                End = new Vector3(0f, -0.02f, 0.48f),
                Rush = 0.28f,
                Sharpness = 4f,
                Hold = 1.2f,
                Lean = 0.03f,
                HeadAim = 0.95f,
                Head = new Vector3(-10f, 0f, 0f),
                Jitter = 1.5f,
                JitterRate = 6f,
                Shake = 2f,
                Fov = -8f,
                Pitch = 0.85f,
            },
            // 긴 목: 몸은 공격한 자리에 두고 목(NeckLong_01~03)만 뱀처럼 늘어나 얼굴(NeckLong_04)을 카메라 앞으로 가져온다.
            // 제자리·목 늘이기·얼굴 기준점 값은 이 표가 아니라 프로필에 따로 두며 이 빌더가 덮어쓰지 않는다.
            new Entry
            {
                Name = "MonsterJumpscare_LongNeck",
                Folder = GameProfiles,
                Model = Variants + "/Models/Monster_LongNeck_WeightFix.fbx",
                Albedo = Variants + "/Models/Monster_LongNeck_Albedo.png",
                Controller = Variants + "/Controllers/MonsterSixVariants_LongNeck.controller",
                // Avatar Head(spine.006)는 머리 꼭대기 점 하나라 얼굴 메시는 NeckLong_04가 움직인다.
                // 공격 자세는 머리가 가슴 앞으로 처져 정수리만 보이므로, 목이 곧게 선 Idle 자세로 얼굴(+Z)을 카메라에 둔다.
                // 몸을 비스듬히 돌려 굽이치는 목 옆선이 보이고, 앞으로 숙여 다리·몸통은 얼굴 뒤 아래에 남는다.
                Pose = "Idle",
                PoseTime = 0.3f,
                HeadBone = "NeckLong_04",
                Start = new Vector3(0.2f, 0.1f, 2.2f),
                // 머리 뼈(NeckLong_04)가 목 쪽에 있어 몸을 돌린 만큼 얼굴이 왼쪽으로 밀린다. 끝 위치를 오른쪽으로 옮겨 얼굴을 화면 가운데에 둔다.
                End = new Vector3(0.17f, -0.02f, 0.55f),
                Rush = 0.7f,
                Sharpness = 4f,
                Hold = 1.1f,
                Lean = 0.05f,
                Body = new Vector3(25f, 25f, 0f),
                HeadAim = 0.9f,
                Head = new Vector3(0f, 0f, -20f),
                Jitter = 3f,
                JitterRate = 12f,
                Shake = 2.5f,
                Fov = -10f,
                Pitch = 0.75f,
                Light = 1f,
                // 목 굽이침은 뼈 회전 대신 JumpscareNeckReach(목 늘이기, 프로필 _neckWeights)가 만든다. 겹치지 않게 비워 둔다.
            },
            // 뒤틀린 머리: 목을 옆으로 비정상적으로 꺾은 채 목·머리가 경련하며 옆에서 돌진한다.
            new Entry
            {
                Name = "MonsterJumpscare_TwistedHead",
                Folder = GameProfiles,
                Model = Variants + "/Models/Monster_TwistedHead_WeightFix_Rigged.fbx",
                Albedo = Variants + "/Models/Monster_TwistedHead_Albedo.png",
                Controller = Variants + "/Controllers/MonsterSixVariants_TwistedHead.controller",
                Pose = "SpecialAttack",
                PoseTime = 0.5f,
                Start = new Vector3(-0.8f, -0.1f, 1.5f),
                End = new Vector3(0f, -0.03f, 0.42f),
                Rush = 0.3f,
                Sharpness = 2f,
                Hold = 1.1f,
                Lean = 0.03f,
                HeadAim = 0.85f,
                Head = new Vector3(-60f, 0f, 30f),
                Motions = new[]
                {
                    M("Neck", JumpscareBoneMove.Turn, _forward, 55f, 0f, 0f, 2f, 0.15f),
                    M("Neck", JumpscareBoneMove.Spasm, _forward, 35f, 9f, 0f, 2f, 0.05f),
                    M("Neck", JumpscareBoneMove.Spasm, _right, 25f, 7f, 0f, 2f, 0.05f),
                    M("Spine,Chest", JumpscareBoneMove.Spasm, _up, 10f, 6f, 0f, 2f, 0.05f),
                },
                Jitter = 12f,
                JitterRate = 30f,
                Shake = 3f,
                Fov = -12f,
                Pitch = 1.25f,
            },
            // 거미게: 다리는 원래 자세 그대로 두고, 집게를 떨며 얼굴과 몸통이 한 번에 빠르게 덮친다.
            new Entry
            {
                Name = "MonsterJumpscare_SpiderCrab",
                Folder = GameProfiles,
                Model = Variants + "/Models/Monster_SpiderCrab.fbx",
                Albedo = Variants + "/Models/Monster_SpiderCrab_Albedo.png",
                Controller = Variants + "/Controllers/MonsterSixVariants_SpiderCrab.controller",
                Pose = "SpecialAttack",
                PoseTime = 0.45f,
                HeadBone = "Head",
                Start = new Vector3(0f, -0.3f, 2.4f),
                End = new Vector3(0f, -0.08f, 1.05f),
                Rush = 0.28f,
                Sharpness = 3f,
                Hold = 1.1f,
                Lean = 0.06f,
                Body = new Vector3(-25f, 0f, 0f),
                HeadAim = 0.6f,
                Jitter = 6f,
                JitterRate = 40f,
                Shake = 3.5f,
                Fov = -10f,
                Pitch = 1.4f,
                Motions = new[]
                {
                    M(
                        "Mandible_L,Mandible_R",
                        JumpscareBoneMove.Spasm,
                        _up,
                        28f,
                        12f,
                        0f,
                        2f,
                        0.05f
                    ),
                    M("Jaw_Main", JumpscareBoneMove.Spasm, _right, 14f, 8f, 0.1f, 2f, 0.1f),
                },
            },
            // 얼굴 없는 추적자: 그 자리에서 떨며 멈칫했다가 상체를 숙여 얼굴과 가슴으로 한순간에 들이박고 긴 팔을 화면 양옆으로 뻗는다.
            new Entry
            {
                Name = "MonsterJumpscare_FacilityStalker",
                Folder = GameProfiles,
                Model = Variants + "/Models/Monster_FacilityStalker.fbx",
                Albedo = Variants + "/Models/Monster_FacilityStalker_Albedo.png",
                Controller =
                    Variants + "/Controllers/MonsterSixVariants_FacilityStalker.controller",
                Pose = "SpecialAttack",
                PoseTime = 0.5f,
                Start = new Vector3(0.3f, 0.25f, 2.2f),
                End = new Vector3(0f, 0f, 0.44f),
                PreRush = 0.45f,
                Rush = 0.13f,
                Sharpness = 1.5f,
                Hold = 1.1f,
                Lean = 0.04f,
                HeadAim = 1f,
                Head = new Vector3(-35f, 0f, 35f),
                Jitter = 4f,
                JitterRate = 14f,
                Shake = 3f,
                Fov = -14f,
                Pitch = 0.7f,
                Motions = new[]
                {
                    M(
                        "spine.003,spine.004,spine.005",
                        JumpscareBoneMove.Spasm,
                        _right,
                        3f,
                        22f,
                        0f,
                        0.45f,
                        0.05f
                    ),
                    M(
                        "spine.002,spine.003,spine.004",
                        JumpscareBoneMove.Turn,
                        _right,
                        -8f,
                        0f,
                        0.45f,
                        2f,
                        0.06f
                    ),
                    M(
                        "upper_arm.L,forearm.L",
                        JumpscareBoneMove.Aim,
                        new Vector3(-0.55f, 0.1f, 0.3f),
                        100f,
                        0f,
                        0.45f,
                        2f,
                        0.08f
                    ),
                    M(
                        "upper_arm.R,forearm.R",
                        JumpscareBoneMove.Aim,
                        new Vector3(0.55f, 0.1f, 0.3f),
                        100f,
                        0f,
                        0.45f,
                        2f,
                        0.08f
                    ),
                },
            },
            // 사무원: 예쁜 얼굴은 그대로, 몸은 거의 제자리에 두고 머리카락이 길게 뻗어 플레이어를 붙잡아 끌어온다.
            // 0~0.3초 서서 바라보며 머리카락 끝이 꿈틀댐, 0.3~0.7초 촉수 여섯 가닥이 뱀처럼 뻗음, 0.7~1.1초 화면 가장자리를 감아 붙잡고
            // 카메라가 버둥댐, 1.1~1.5초 촉수가 줄어들며 카메라(플레이어)가 끌려감, 1.5초 뒤 얼굴이 눈앞에서 한 번 더 들이민다.
            // 촉수는 프리팹의 JumpscareHairTendrils, 끌려가기는 PullViewer다. 얼굴 메시는 변형하지 않는다(입 구조 없음).
            new Entry
            {
                Name = "MonsterJumpscare_OfficeGirl",
                Folder = GameProfiles,
                // 원본 메시에 부드러운 노멀·음영 셰이더·머리카락 촉수를 더한 전용 프리팹이다.
                // 텍스처는 프리팹 머티리얼에 들어 있어 Albedo를 비운다(채우면 연출이 머티리얼을 덮어쓴다).
                Model = OfficeGirlJumpscareModelBuilder.PrefabPath,
                Controller = Variants + "/Controllers/MonsterSixVariants_OfficeGirl.controller",
                // 공격 자세는 고개를 숙여 얼굴이 가려지므로 똑바로 선 Idle 자세를 쓴다.
                Pose = "Idle",
                PoseTime = 0.3f,
                Start = new Vector3(0f, -0.03f, 2.6f),
                End = new Vector3(0f, -0.065f, 0.32f),
                Pull = true,
                PreRush = 1.1f,
                Rush = 0.4f,
                Sharpness = 2f,
                Hold = 0.45f,
                // 끌려온 뒤 얼굴이 10cm 더 들이민다.
                Lean = -0.1f,
                HeadAim = 0.8f,
                Head = new Vector3(0f, 0f, 8f),
                Jitter = 1f,
                JitterRate = 6f,
                Shake = 1.2f,
                Fov = -10f,
                Pitch = 1.1f,
                Motions = new[]
                {
                    // 원래 머리카락 끝은 처음부터 살아 있는 것처럼 천천히 꿈틀댄다.
                    M(
                        "Hair_Side_L_0*,Hair_Side_R_0*,Hair_Tail_L_0*,Hair_Tail_R_0*",
                        JumpscareBoneMove.Wave,
                        _right,
                        4f,
                        0.7f,
                        0f,
                        3f,
                        0.3f,
                        0.6f
                    ),
                },
            },
        };

        [MenuItem("Factory Escape/Testing/Build Monster Death Jumpscare Preview")]
        public static void Build()
        {
            EnsureFolder("Assets/_Project/Data/Player", "DeathJumpscare");
            OfficeGirlJumpscareModelBuilder.Build();
            foreach (var entry in _entries)
            {
                WriteProfile(entry);
            }

            AssetDatabase.SaveAssets();
            BuildScene();
        }

        private static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder($"{parent}/{name}"))
            {
                AssetDatabase.CreateFolder(parent, name);
            }
        }

        private static string ProfilePath(Entry entry) => $"{entry.Folder}/{entry.Name}.asset";

        private static void WriteProfile(Entry entry)
        {
            string path = ProfilePath(entry);
            var profile = AssetDatabase.LoadAssetAtPath<MonsterJumpscareProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<MonsterJumpscareProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }

            var data = new SerializedObject(profile);
            data.FindProperty("_model").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<GameObject>(entry.Model);
            data.FindProperty("_albedo").objectReferenceValue =
                entry.Albedo != null
                    ? AssetDatabase.LoadAssetAtPath<Texture2D>(entry.Albedo)
                    : null;
            data.FindProperty("_controller").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(entry.Controller);
            data.FindProperty("_poseState").stringValue = entry.Pose;
            data.FindProperty("_poseTime").floatValue = entry.PoseTime;
            data.FindProperty("_headBone").stringValue = entry.HeadBone ?? string.Empty;
            data.FindProperty("_startOffset").vector3Value = entry.Start;
            data.FindProperty("_endOffset").vector3Value = entry.End;
            data.FindProperty("_rushSeconds").floatValue = entry.Rush;
            data.FindProperty("_rushSharpness").floatValue = entry.Sharpness;
            data.FindProperty("_holdSeconds").floatValue = entry.Hold;
            data.FindProperty("_holdLean").floatValue = entry.Lean;
            data.FindProperty("_bodyEuler").vector3Value = entry.Body;
            data.FindProperty("_headAim").floatValue = entry.HeadAim;
            data.FindProperty("_headEuler").vector3Value = entry.Head;
            data.FindProperty("_headJitterDegrees").floatValue = entry.Jitter;
            data.FindProperty("_headJitterRate").floatValue = entry.JitterRate;
            data.FindProperty("_shakeDegrees").floatValue = entry.Shake;
            data.FindProperty("_fovKick").floatValue = entry.Fov;
            data.FindProperty("_lightIntensity").floatValue = entry.Light > 0f ? entry.Light : 0.8f;
            data.FindProperty("_preRushSeconds").floatValue = entry.PreRush;
            data.FindProperty("_pullViewer").boolValue = entry.Pull;
            var motions = data.FindProperty("_boneMotions");
            var list = entry.Motions ?? System.Array.Empty<JumpscareBoneMotion>();
            motions.arraySize = list.Length;
            for (int i = 0; i < list.Length; i++)
            {
                var item = motions.GetArrayElementAtIndex(i);
                item.FindPropertyRelative("Bones").stringValue = list[i].Bones;
                item.FindPropertyRelative("Move").enumValueIndex = (int)list[i].Move;
                item.FindPropertyRelative("Axis").vector3Value = list[i].Axis;
                item.FindPropertyRelative("Degrees").floatValue = list[i].Degrees;
                item.FindPropertyRelative("Frequency").floatValue = list[i].Frequency;
                item.FindPropertyRelative("ChainPhase").floatValue = list[i].ChainPhase;
                item.FindPropertyRelative("Start").floatValue = list[i].Start;
                item.FindPropertyRelative("End").floatValue = list[i].End;
                item.FindPropertyRelative("Ramp").floatValue = list[i].Ramp;
            }
            data.FindProperty("_scream").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<AudioClip>(Scream);
            data.FindProperty("_screamPitch").floatValue = entry.Pitch;
            data.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(profile);
        }

        private static void BuildScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // 새 씬을 열면 앞서 잡아 둔 에셋 참조가 내려가므로 여기서 다시 읽는다.
            var profiles = new MonsterJumpscareProfile[_entries.Length];
            for (int i = 0; i < _entries.Length; i++)
            {
                profiles[i] = AssetDatabase.LoadAssetAtPath<MonsterJumpscareProfile>(
                    ProfilePath(_entries[i])
                );
            }

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.08f, 0.08f, 0.1f);

            // 어두운 복도: 바닥, 양옆 벽, 막힌 끝, 천장 조명 하나.
            CreateBox("Floor", new Vector3(0f, -0.05f, 4f), new Vector3(3f, 0.1f, 12f));
            CreateBox("WallLeft", new Vector3(-1.5f, 1.5f, 4f), new Vector3(0.1f, 3f, 12f));
            CreateBox("WallRight", new Vector3(1.5f, 1.5f, 4f), new Vector3(0.1f, 3f, 12f));
            CreateBox("WallEnd", new Vector3(0f, 1.5f, 10f), new Vector3(3f, 3f, 0.1f));
            CreateBox("Ceiling", new Vector3(0f, 3.05f, 4f), new Vector3(3f, 0.1f, 12f));
            var lamp = new GameObject("CeilingLamp").AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.range = 8f;
            lamp.intensity = 1.2f;
            lamp.color = new Color(1f, 0.9f, 0.75f);
            lamp.transform.position = new Vector3(0f, 2.8f, 3f);

            var cameraObject = new GameObject("PreviewCamera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.SetPositionAndRotation(
                new Vector3(0f, 1.6f, 0f),
                Quaternion.identity
            );
            var camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 70f;
            camera.nearClipPlane = 0.05f;
            camera.GetUniversalAdditionalCameraData();
            cameraObject.AddComponent<AudioListener>();

            var preview = new GameObject(
                "MonsterDeathJumpscarePreview"
            ).AddComponent<MonsterDeathJumpscarePreview>();
            var data = new SerializedObject(preview);
            var list = data.FindProperty("_profiles");
            list.arraySize = profiles.Length;
            for (int i = 0; i < profiles.Length; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = profiles[i];
            }

            data.FindProperty("_viewCamera").objectReferenceValue = camera;
            data.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        private static void CreateBox(string name, Vector3 position, Vector3 size)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.position = position;
            box.transform.localScale = size;
        }
    }
}
