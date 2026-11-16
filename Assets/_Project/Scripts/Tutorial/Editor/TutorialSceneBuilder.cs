using System.Collections.Generic;
using System.Linq;
using FactoryEscape.Audio;
using FactoryEscape.Items;
using FactoryEscape.MapGeneration;
using FactoryEscape.Missions;
using FactoryEscape.Player;
using FactoryEscape.UI;
using TMPro;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Components;
using UnityEngine.Localization.Tables;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FactoryEscape.Tutorial.Editor
{
    // 혼자 하는 일자 복도 튜토리얼 씬을 만든다. 다시 실행하면 씬을 새로 만들고 문구·프리팹·메뉴 버튼은 있으면 갱신한다.
    // 복도는 +Z 방향이다. 기본 조작(0~30: 달리기 직선 → 숙여 지나가는 낮은 통로) → 배전반(30~46)
    // → 미션 체험(46~66) → 재세동기 소생(66~78) → 추격(78~100) → 엘리베이터(100~114).
    public static class TutorialSceneBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/Tutorial/Tutorial.unity";
        private const string GameplayPath = "Assets/_Project/Scenes/Gameplay/Gameplay.unity";
        private const string MenuPath = "Assets/_Project/Scenes/Frontend/opening.unity";
        private const string SwitchboardPath =
            "Assets/_Project/Prefabs/Missions/Switchboard/SwitchboardMission.prefab";
        private const string TutorialSwitchboardPath =
            "Assets/_Project/Prefabs/Missions/Switchboard/TutorialSwitchboardMission.prefab";
        private const string GeneratorPath =
            "Assets/_Project/Prefabs/Missions/GeneratorStation.prefab";
        private const string TutorialGeneratorPath =
            "Assets/_Project/Prefabs/Missions/TutorialGeneratorMission.prefab";
        private const string CorpseModelPath =
            "Assets/_Project/Prefabs/Players/BaseWorkerFullGearBoots/BaseWorkerFullGearBootsCharacter.prefab";
        private const string StandUpPath = "Assets/_Project/Art/Animations/Player/Standing Up.fbx";
        private const string HealthSettingsPath =
            "Assets/_Project/Data/Player/PlayerHealthSettings.asset";
        private const string RoomCatalogPath =
            "Assets/_Project/Data/Rooms/RoomCatalog_Horror.asset";
        private const string MissionSettingsPath =
            "Assets/_Project/Data/Missions/MissionSettings.asset";
        private const string TutorialMissionSettingsPath =
            "Assets/_Project/Data/Missions/TutorialMissionSettings.asset";
        private const string NetworkPrefabsPath =
            "Assets/_Project/Settings/Networking/DefaultNetworkPrefabs.asset";
        private const string BoothPath = "Assets/_Project/Prefabs/Telephone/TelephoneBooth.prefab";
        private const string MonsterPath = "Assets/_Project/Prefabs/Monsters/Monster.prefab";
        private const string ElevatorPath =
            "Assets/_Project/Prefabs/Rooms/HorrorKit/Rooms/ElevatorEntry_A.prefab";
        private const string VentCrawlPath =
            "Assets/_Project/Audio/SFX/Monster/MonsterVentCrawlLoop.wav";
        private const string VentOpenPath = "Assets/_Project/Audio/SFX/Monster/MonsterVentOpen.wav";
        private const string WallMaterialPath =
            "Assets/_Project/Art/Materials/ValveRoom/VR_Walls_Grime.mat";
        private const string FloorMaterialPath =
            "Assets/_Project/Art/Materials/ValveRoom/VR_Floor_Grime.mat";
        private const string CeilingMaterialPath =
            "Assets/_Project/Art/Materials/ValveRoom/VR_Ceiling_Grime.mat";
        private const string SwitchboardMarker = "TutorialSwitchboard";

        private const float Width = 5f;

        // PDA 지도의 튜토리얼 방 폭. 복도 폭 그대로면 길이에 맞춘 축척에서 방이 너무 좁아 전화부스 아이콘이 절반 크기로 줄어든다.
        private const float MapWidth = 12f;
        private const float Height = 3f;
        private const float Start = -1f;
        private const float End = 114f;

        // 기본 조작 구간(0~30 m) 뒤의 배전반·추격·엘리베이터 구간이 시작하는 거리. 처음 만든 배치(14 m)에서 이만큼 밀었다.
        private const float Shift = 16f;

        // 배전반 문 뒤에 미션 체험 구간과 재세동기 소생 구간을 넣고, 추격·엘리베이터 구간을 그만큼 더 밀었다.
        private const float Practice = 20f;
        private const float ReviveRoom = 12f;
        private const float Showcase = Practice + ReviveRoom;
        private const float Chase = Shift + Showcase;
        private const float PracticeStart = Shift + 30f;
        private const float ReviveStart = PracticeStart + Practice;
        private const float DoorHeight = 2.4f;
        private const float CrawlHeight = 1.4f;
        private const float DoorPanelWidth = 1.05f;

        // 게임 씬과 똑같이 동작해야 하는 네트워크 관리 오브젝트. 게임 씬에서 복사해 설정을 맞춘다.
        private static readonly string[] _gameplayObjects =
        {
            "PlayerSpawner",
            "Flashlights",
            "Inventories",
            "MissionDirector",
            "VoiceChannelState",
            "ItemSpawner",
            "DefibrillatorStationSpawner",
        };

        // 미션 체험 구간에 둘 실제 미션. z는 배전반 문에서 떨어진 거리다.
        // 정보 교환형(밸브·보안 코드)은 정보 단말기를 같은 z의 맞은편 벽에 둔다.
        private static readonly (
            string Path,
            string Entry,
            float Z,
            bool Right
        )[] _showcaseMissions =
        {
            (
                "Assets/_Project/Prefabs/Missions/ValveStation.prefab",
                "tutorialShowValve",
                3f,
                false
            ),
            (
                "Assets/_Project/Prefabs/Missions/SecurityKeypad.prefab",
                "tutorialShowKeypad",
                8f,
                true
            ),
            (TutorialGeneratorPath, "tutorialShowGenerator", 13f, false),
            (
                "Assets/_Project/Prefabs/Missions/RepairStation.prefab",
                "tutorialShowRepair",
                17f,
                true
            ),
        };

        // 재세동기 소생 구간 바닥에 떨어뜨려 둘 배터리 자리(x, 소생 구간 시작에서 떨어진 거리).
        private static readonly Vector2[] _batterySpots =
        {
            new Vector2(-1f, 2f),
            new Vector2(1.1f, 2.8f),
            new Vector2(-0.6f, 4.2f),
            new Vector2(0.9f, 5f),
        };

        private static readonly string[] _gameplayUi = { "HUDCanvas", "PauseMenu" };

        [MenuItem("Factory Escape/Tutorial/Build Tutorial Scene")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            AddText();
            BuildSwitchboardVariant();
            BuildGeneratorVariant();
            BuildMissionSettings();
            BuildScene();
            AddToBuildSettings();
            AddMenuButton();
            AssetDatabase.SaveAssets();
            Debug.Log("[Tutorial] 튜토리얼 씬과 메뉴 버튼을 만들었습니다.");
        }

        private static void AddText()
        {
            string[,] entries =
            {
                { "menuTutorial", "튜토리얼", "TUTORIAL" },
                {
                    "tutorialMove",
                    "[{forward}] [{left}] [{back}] [{right}] 키로 이동하세요",
                    "MOVE WITH [{forward}] [{left}] [{back}] [{right}]",
                },
                {
                    "tutorialFlashlight",
                    "[{key}] 손전등을 켜세요. 배터리는 쓸수록 줄어듭니다",
                    "PRESS [{key}] TO TURN ON THE FLASHLIGHT. IT DRAINS THE BATTERY",
                },
                {
                    "tutorialMap",
                    "[{key}] 지도를 열어 보세요. 한 번 더 누르면 닫힙니다",
                    "PRESS [{key}] TO OPEN THE MAP. PRESS AGAIN TO CLOSE IT",
                },
                {
                    "tutorialSprint",
                    "[{key}]를 누른 채 앞으로 달려 보세요. 달리면 발소리가 멀리 퍼집니다",
                    "HOLD [{key}] AND RUN AHEAD. RUNNING IS LOUD",
                },
                {
                    "tutorialCrouch",
                    "[{key}]로 숙여서 앞의 낮은 통로를 지나가세요. 숙여서 걸으면 발소리가 새어 나가지 않습니다",
                    "CROUCH WITH [{key}] TO GET THROUGH THE LOW PASSAGE. CROUCH-WALKING MAKES NO FOOTSTEP NOISE",
                },
                {
                    "tutorialNote",
                    "전화부스 앞에 떨어진 수리 메모를 [{key}]로 주우세요",
                    "PICK UP THE SERVICE NOTE IN FRONT OF THE BOOTH WITH [{key}]",
                },
                {
                    "tutorialPhone",
                    "전화부스에 들어가 [{key}]로 수화기를 드세요",
                    "STEP INTO THE BOOTH AND PICK UP THE PHONE WITH [{key}]",
                },
                {
                    "tutorialCall",
                    "전화기 지도에서 옆 전화부스를 눌러 전화를 걸어 보세요. 다른 부스의 팀원과 통화로 정보를 나눌 수 있습니다",
                    "CLICK THE OTHER BOOTH ON THE PHONE MAP TO CALL IT. TEAMMATES AT OTHER BOOTHS CAN SHARE WHAT THEY KNOW",
                },
                {
                    "tutorialMemo",
                    "'수리 메모' 탭을 눌러 배선을 확인한 뒤 [{key}]로 수화기를 내려놓으세요",
                    "CLICK THE SERVICE NOTE TAB, CHECK THE WIRING, THEN HANG UP WITH [{key}]",
                },
                {
                    "tutorialWire",
                    "배전반에서 [{key}]로 플러그를 뽑아 메모와 같은 단자에 꽂으세요. 틀리면 경보가 울리고 잠깁니다",
                    "AT THE SWITCHBOARD, PULL A PLUG WITH [{key}] AND CONNECT IT AS THE NOTE SAYS. A WRONG ANSWER SOUNDS AN ALARM",
                },
                {
                    "tutorialShowcase",
                    "이 밖에도 여러 미션이 있습니다. 가까이 가서 직접 해 보세요. 하지 않고 지나가도 됩니다",
                    "THERE ARE OTHER JOBS TOO. GET CLOSE AND TRY THEM, OR JUST MOVE ON",
                },
                {
                    "tutorialShowValve",
                    "밸브: 맞은편 단말기에 뜬 목표 압력까지 바퀴를 돌린 뒤 확정 버튼을 누르세요. 게임에서는 단말기가 다른 층에 있습니다",
                    "VALVE: TURN THE WHEEL TO THE TARGET PRESSURE ON THE TERMINAL ACROSS, THEN CONFIRM. IN THE GAME THE TERMINAL IS ON ANOTHER FLOOR",
                },
                {
                    "tutorialShowKeypad",
                    "보안 코드: 맞은편 단말기에 뜬 4자리 코드를 입력하세요. 틀리면 경보가 울립니다. 게임에서는 단말기가 다른 층에 있습니다",
                    "SECURITY CODE: ENTER THE 4-DIGIT CODE ON THE TERMINAL ACROSS. WRONG CODES SOUND AN ALARM. IN THE GAME THE TERMINAL IS ON ANOTHER FLOOR",
                },
                {
                    "tutorialShowGenerator",
                    "발전기: 이 구역에 흩어진 부품 4개를 주워 끼운 뒤 길게 눌러 시동을 거세요. 게임에서는 맵 곳곳에 흩어져 있습니다",
                    "GENERATOR: PICK UP THE 4 PARTS IN THIS AREA, FIT THEM, THEN HOLD TO START IT. IN THE GAME THEY ARE SPREAD ACROSS THE MAP",
                },
                {
                    "tutorialShowRepair",
                    "수리: 길게 눌러 고치세요. 게임에서는 혼자 절반까지만 고칠 수 있어 팀원과 나눠야 합니다",
                    "REPAIR: HOLD TO FIX IT. IN THE GAME ONE PERSON CAN ONLY DO HALF, SO TAKE TURNS WITH A TEAMMATE",
                },
                {
                    "tutorialBatteries",
                    "쓰러진 동료가 있습니다. 바닥에 떨어진 배터리 4개를 [{key}]로 주우세요",
                    "A TEAMMATE IS DOWN. PICK UP THE 4 BATTERIES ON THE FLOOR WITH [{key}]",
                },
                {
                    "tutorialStation",
                    "재세동기 충전기에 [{key}]로 배터리를 넣으세요. 4개를 넣으면 재세동기가 나옵니다",
                    "PUT THE BATTERIES INTO THE DEFIBRILLATOR CHARGER WITH [{key}]. 4 BATTERIES MAKE A DEFIBRILLATOR",
                },
                {
                    "tutorialSelectDefibrillator",
                    "숫자 키나 마우스 휠로 재세동기가 든 칸을 고르세요",
                    "SELECT THE DEFIBRILLATOR SLOT WITH THE NUMBER KEYS OR MOUSE WHEEL",
                },
                {
                    "tutorialRevive",
                    "쓰러진 동료에게 다가가 [{key}]를 길게 눌러 살리세요",
                    "GO TO YOUR TEAMMATE AND HOLD [{key}] TO REVIVE THEM",
                },
                {
                    "tutorialReviveDone",
                    "동료가 살아났습니다. 살아난 동료는 한 대만 맞아도 쓰러집니다. 앞으로 나아가세요",
                    "YOUR TEAMMATE IS BACK, BUT ONE MORE HIT WILL TAKE THEM DOWN. MOVE ON",
                },
                {
                    "tutorialCorpseNeedsDefibrillator",
                    "재세동기가 필요합니다",
                    "NEEDS A DEFIBRILLATOR",
                },
                {
                    "tutorialVent",
                    "...환풍구에서 무언가 기어 다닙니다. 뒤를 돌아보세요",
                    "...SOMETHING IS CRAWLING IN THE VENT. LOOK BEHIND YOU",
                },
                {
                    "tutorialRun",
                    "[{key}]를 누르고 달리세요! 앞의 문을 지나가세요",
                    "HOLD [{key}] AND RUN! GET THROUGH THE DOOR AHEAD",
                },
                {
                    "tutorialMonsterInfo",
                    "괴물은 소리와 빛을 감지합니다. 달리는 발소리와 목소리를 듣고 다가오고, 켜진 손전등은 멀리서도 눈에 띕니다",
                    "THE MONSTER SENSES SOUND AND LIGHT. IT HEARS RUNNING AND VOICES, AND A LIT FLASHLIGHT STANDS OUT FROM AFAR",
                },
                {
                    "tutorialElevator",
                    "탈출 엘리베이터를 타고 탈출하세요",
                    "TAKE THE ESCAPE ELEVATOR OUT",
                },
                {
                    "tutorialElevatorClose",
                    "닫기 버튼을 [{key}]로 누르면 출발합니다. 실제 게임에서는 팀원을 두고 먼저 떠날지, 끝까지 기다릴지 직접 정해야 합니다",
                    "PRESS THE CLOSE BUTTON WITH [{key}] TO LEAVE. IN THE GAME, YOU DECIDE: LEAVE YOUR TEAMMATES BEHIND, OR WAIT FOR THEM TO THE END",
                },
            };
            for (int locale = 0; locale < 2; locale++)
            {
                var table = AssetDatabase.LoadAssetAtPath<StringTable>(
                    "Assets/_Project/Settings/Localization/Frontend_"
                        + (locale == 0 ? "ko" : "en")
                        + ".asset"
                );
                for (int i = 0; i < entries.GetLength(0); i++)
                {
                    var entry = table.AddEntry(entries[i, 0], entries[i, locale + 1]);
                    entry.IsSmart = entries[i, 1].Contains("{");
                }

                EditorUtility.SetDirty(table);
                EditorUtility.SetDirty(table.SharedData);
            }
        }

        // 튜토리얼은 한 층이라 쪽지를 같은 층 전화부스에 둔다. 무작위 배치 목록에는 넣지 않는다.
        private static void BuildSwitchboardVariant()
        {
            BuildVariant(
                SwitchboardPath,
                TutorialSwitchboardPath,
                instance =>
                {
                    var mission = new SerializedObject(instance.GetComponent<SwitchboardMission>());
                    mission.FindProperty("_phoneOnAnyFloor").boolValue = true;
                    mission.ApplyModifiedPropertiesWithoutUndo();
                }
            );
        }

        // 체험 구간(20 m) 안에 부품 4개가 다 놓이게 발전기와 부품 사이 거리 조건을 줄인다.
        private static void BuildGeneratorVariant()
        {
            BuildVariant(
                GeneratorPath,
                TutorialGeneratorPath,
                instance =>
                {
                    var mission = new SerializedObject(instance.GetComponent<GeneratorMission>());
                    mission.FindProperty("_minPartDistance").floatValue = 3f;
                    mission.FindProperty("_minPartSpacing").floatValue = 2.5f;
                    mission.ApplyModifiedPropertiesWithoutUndo();
                }
            );
        }

        private static void BuildVariant(
            string sourcePath,
            string variantPath,
            System.Action<GameObject> edit
        )
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
            edit(instance);
            var variant = PrefabUtility.SaveAsPrefabAsset(instance, variantPath);
            Object.DestroyImmediate(instance);

            var prefabs = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(NetworkPrefabsPath);
            if (!prefabs.Contains(variant))
            {
                prefabs.Add(new NetworkPrefab { Prefab = variant });
                EditorUtility.SetDirty(prefabs);
            }
        }

        // 수리 시간·경보 같은 수치는 게임과 같게 두고, 무작위 미션 목록만 비운다.
        private static void BuildMissionSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<MissionSettings>(
                TutorialMissionSettingsPath
            );
            if (settings == null)
            {
                AssetDatabase.CopyAsset(MissionSettingsPath, TutorialMissionSettingsPath);
                AssetDatabase.ImportAsset(
                    TutorialMissionSettingsPath,
                    ImportAssetOptions.ForceUpdate
                );
                settings = AssetDatabase.LoadAssetAtPath<MissionSettings>(
                    TutorialMissionSettingsPath
                );
            }

            var serialized = new SerializedObject(settings);
            serialized.FindProperty("_missions").arraySize = 0;

            // 튜토리얼 배전반 하나만 끝내면 목표 달성이다.
            var levels = serialized.FindProperty("_levels");
            for (int i = 0; i < levels.arraySize; i++)
            {
                levels.GetArrayElementAtIndex(i).FindPropertyRelative("MaxMissions").intValue = 1;
                levels.GetArrayElementAtIndex(i).FindPropertyRelative("EscapeTarget").intValue = 1;
            }

            // 밸브·보안 코드는 혼자 천천히 해 보도록 정보가 바뀌는 주기를 넉넉히(약 3분) 준다.
            serialized.FindProperty("_infoCallSeconds").floatValue = 60f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssetIfDirty(settings);
        }

        private static void BuildScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 새 씬을 열면 참조가 없던 에셋이 메모리에서 내려가므로 씬을 만든 뒤에 불러온다.
            var switchboard = AssetDatabase.LoadAssetAtPath<NetworkObject>(TutorialSwitchboardPath);
            var settings = AssetDatabase.LoadAssetAtPath<MissionSettings>(
                TutorialMissionSettingsPath
            );
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.005f, 0.005f, 0.007f);

            // 하늘이 없어도 기본 하늘 반사가 벽을 고르게 밝힌다. 반사를 꺼야 손전등이 필요할 만큼 어두워진다.
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = null;
            RenderSettings.reflectionIntensity = 0f;

            CopyGameplayObjects(scene, switchboard, settings);

            var wall = AssetDatabase.LoadAssetAtPath<Material>(WallMaterialPath);
            var floor = AssetDatabase.LoadAssetAtPath<Material>(FloorMaterialPath);
            var ceiling = AssetDatabase.LoadAssetAtPath<Material>(CeilingMaterialPath);
            var level = new GameObject("Level").transform;
            float length = End - Start;
            float middle = (Start + End) * 0.5f;
            Box(
                "Floor",
                level,
                new Vector3(0f, -0.05f, middle),
                new Vector3(Width, 0.1f, length),
                floor
            );
            Box(
                "Ceiling",
                level,
                new Vector3(0f, Height + 0.05f, middle),
                new Vector3(Width, 0.1f, length),
                ceiling
            );
            Box(
                "WallLeft",
                level,
                new Vector3(-Width * 0.5f - 0.05f, Height * 0.5f, middle),
                new Vector3(0.1f, Height, length),
                wall
            );
            Box(
                "WallRight",
                level,
                new Vector3(Width * 0.5f + 0.05f, Height * 0.5f, middle),
                new Vector3(0.1f, Height, length),
                wall
            );
            Box(
                "WallStart",
                level,
                new Vector3(0f, Height * 0.5f, Start - 0.05f),
                new Vector3(Width, Height, 0.1f),
                wall
            );
            Box(
                "WallEnd",
                level,
                new Vector3(0f, Height * 0.5f, End + 0.05f),
                new Vector3(Width, Height, 0.1f),
                wall
            );

            var doorAudio = AssetDatabase
                .LoadAssetAtPath<GameObject>(ElevatorPath)
                .GetComponentInChildren<ElevatorAudio>(true);
            var controlsDoor = Door("ControlsDoor", level, 30f, wall, doorAudio);
            var missionDoor = Door("MissionDoor", level, PracticeStart, wall, doorAudio);
            var reviveDoor = Door("ReviveDoor", level, Chase + 30f, wall, doorAudio);
            var safeDoor = Door("SafeDoor", level, Chase + 52f, wall, doorAudio);
            var elevatorDoor = Door("ElevatorDoor", level, Chase + 62f, wall, doorAudio);
            var closeButton = BuildCloseButton(level, Chase + 64.8f);

            // 손전등이 필요하도록 어둡게 둔다. 시작 자리와 탈출 엘리베이터만 조금 밝고, 나머지는 희미한 등이다.
            var warm = new Color(1f, 0.8f, 0.6f);
            var alarm = new Color(1f, 0.15f, 0.1f);
            Lamp(level, 3f, warm, 1.2f);
            Lamp(level, 13f, warm, 0.3f);
            Lamp(level, 27.5f, warm, 0.3f);
            Lamp(level, Shift + 18f, warm, 0.2f);
            Lamp(level, Shift + 25f, warm, 0.2f);
            Lamp(level, PracticeStart + 4f, warm, 0.25f);
            Lamp(level, PracticeStart + 10f, warm, 0.25f);
            Lamp(level, PracticeStart + 16f, warm, 0.25f);
            Lamp(level, ReviveStart + 3.5f, warm, 0.35f);
            Lamp(level, ReviveStart + 8.5f, warm, 0.35f);
            Lamp(level, Chase + 36f, alarm, 0.4f);
            Lamp(level, Chase + 46f, alarm, 0.4f);
            Lamp(level, Chase + 57f, warm, 0.15f);
            Lamp(level, Chase + 64f, warm, 0.6f);

            // 달리기 직선(3~21 m) 끝에 천장이 1.4 m로 낮은 2.5 m 통로를 둔다. 서면(1.8 m) 못 지나가고 숙여야(1.1 m) 지나간다.
            var pipe = AssetDatabase.LoadAssetAtPath<Material>(
                "Assets/_Project/Art/Materials/ValveRoom/VR_Pipe_Yellow.mat"
            );
            Box(
                "CrawlCeiling",
                level,
                new Vector3(0f, (CrawlHeight + Height) * 0.5f, 23f),
                new Vector3(Width, Height - CrawlHeight, 2.5f),
                wall
            );
            foreach (float z in new[] { 21.8f, 24.2f })
            {
                Box(
                    "CrawlPipe",
                    level,
                    new Vector3(0f, CrawlHeight + 0.1f, z),
                    new Vector3(Width, 0.2f, 0.2f),
                    pipe
                );
            }

            var playerStart = new GameObject("PlayerStart").transform;
            playerStart.position = new Vector3(0f, 0f, 1.5f);
            new GameObject("Spot_1").transform.SetParent(playerStart, false);

            // 미션과 전화부스는 맵 생성기처럼 SpawnMarkers 아래 자리 표시로 놓는다. forward는 벽을 등진 방향이다.
            var markers = new GameObject("SpawnMarkers").transform;
            var boothPose = new Pose(
                new Vector3(-1.9f, 0f, Shift + 17f),
                Quaternion.Euler(0f, 90f, 0f)
            );
            Marker("TelephoneSpawnPoint", markers, boothPose);
            Marker(
                SwitchboardMarker,
                markers,
                // 배전반 조작면은 로컬 -Z이고 뒷면이 원점에서 +0.06 m다. 뒷면을 오른쪽 벽에 붙이고 조작면을 복도로 향한다.
                new Pose(
                    new Vector3(Width * 0.5f - 0.06f, 0f, Shift + 22f),
                    Quaternion.Euler(0f, 90f, 0f)
                )
            );
            var booth = (GameObject)
                PrefabUtility.InstantiatePrefab(
                    AssetDatabase.LoadAssetAtPath<GameObject>(BoothPath),
                    scene
                );
            booth.transform.SetPositionAndRotation(boothPose.position, boothPose.rotation);

            // 혼자서도 전화를 걸어 볼 수 있게 맞은편에 전화부스를 하나 더 둔다. 미션 쪽지는 첫 부스에만 붙는다.
            // 전화기 지도는 복도 전체를 한 화면에 그리므로, 아이콘이 겹치지 않게 11 m 떨어뜨린다.
            var spareBooth = (GameObject)
                PrefabUtility.InstantiatePrefab(
                    AssetDatabase.LoadAssetAtPath<GameObject>(BoothPath),
                    scene
                );
            spareBooth.name = "TelephoneBooth (Call Test)";
            spareBooth.transform.SetPositionAndRotation(
                new Vector3(1.9f, 0f, Shift + 28f),
                Quaternion.Euler(0f, -90f, 0f)
            );

            var showcase = new List<Transform>();
            var showcaseEntries = new List<string>();
            var practice = BuildPractice(showcase, showcaseEntries);
            BuildReviveRoom(markers);
            var corpse = BuildCorpse(new Vector3(-1.2f, 0f, ReviveStart + 8.5f));

            var vent = Box(
                "Vent",
                level,
                new Vector3(0f, Height - 0.02f, Chase + 32f),
                new Vector3(0.8f, 0.04f, 0.8f),
                null
            );
            vent.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(
                "Assets/_Project/Art/Materials/CoreMissions/Dark enamel.mat"
            );
            var ventAudio = vent.AddComponent<AudioSource>();
            ventAudio.playOnAwake = false;
            ventAudio.spatialBlend = 1f;
            ventAudio.maxDistance = 30f;
            ventAudio.rolloffMode = AudioRolloffMode.Linear;

            // 괴물은 추격 구간 맨 뒤(전시 구간 바로 뒤)에 나타난다. 소리 지점(Chase + 40 m)에서 8 m 넘게 떨어진다.
            var chaser = BuildChaser(new Vector3(0f, 0f, Chase + 31.5f));
            var director = new GameObject("TutorialDirector").AddComponent<TutorialDirector>();
            var (captionPanel, caption) = BuildCaption();
            var serialized = new SerializedObject(director);
            serialized.FindProperty("_caption").objectReferenceValue = caption;
            serialized.FindProperty("_captionPanel").objectReferenceValue = captionPanel;
            serialized.FindProperty("_controlsDoor").objectReferenceValue = controlsDoor;
            serialized.FindProperty("_missionDoor").objectReferenceValue = missionDoor;
            serialized.FindProperty("_reviveDoor").objectReferenceValue = reviveDoor;
            serialized.FindProperty("_practice").objectReferenceValue = practice;
            serialized.FindProperty("_reviveArea").objectReferenceValue = Mark(
                "ReviveArea",
                ReviveStart
            );
            serialized.FindProperty("_corpse").objectReferenceValue = corpse;
            serialized.FindProperty("_safeDoor").objectReferenceValue = safeDoor;
            serialized.FindProperty("_elevatorDoor").objectReferenceValue = elevatorDoor;
            serialized.FindProperty("_closeButton").objectReferenceValue = closeButton;
            serialized.FindProperty("_ventTrigger").objectReferenceValue = Mark(
                "VentTrigger",
                Chase + 40f
            );
            serialized.FindProperty("_ventAudio").objectReferenceValue = ventAudio;
            serialized.FindProperty("_ventCrawl").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<AudioClip>(VentCrawlPath);
            serialized.FindProperty("_ventOpen").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<AudioClip>(VentOpenPath);
            serialized.FindProperty("_chaser").objectReferenceValue = chaser;
            serialized.FindProperty("_chaserStop").objectReferenceValue = Mark(
                "ChaserStop",
                Chase + 51.2f
            );
            serialized.FindProperty("_safeDoorPassed").objectReferenceValue = Mark(
                "SafeDoorPassed",
                Chase + 53.5f
            );
            serialized.FindProperty("_elevatorInside").objectReferenceValue = Mark(
                "ElevatorInside",
                Chase + 63.5f
            );
            var items = serialized.FindProperty("_showcase");
            items.arraySize = showcase.Count;
            for (int i = 0; i < showcase.Count; i++)
            {
                var item = items.GetArrayElementAtIndex(i);
                item.FindPropertyRelative("Spot").objectReferenceValue = showcase[i];
                item.FindPropertyRelative("Entry").stringValue = showcaseEntries[i];
            }

            serialized.FindProperty("_mapArea").rectValue = new Rect(
                -MapWidth * 0.5f,
                Start,
                MapWidth,
                length
            );
            serialized.ApplyModifiedPropertiesWithoutUndo();

            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);

            // 복사한 NetworkObject의 씬 오브젝트 ID는 저장된 씬 기준으로 다시 계산해야 한다. 다시 열면 OnValidate가 갱신한다.
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            foreach (
                var networkObject in Object.FindObjectsByType<NetworkObject>(
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None
                )
            )
            {
                EditorUtility.SetDirty(networkObject);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void CopyGameplayObjects(
            Scene tutorial,
            NetworkObject switchboard,
            MissionSettings settings
        )
        {
            var gameplay = EditorSceneManager.OpenScene(GameplayPath, OpenSceneMode.Additive);
            var roots = gameplay.GetRootGameObjects().ToDictionary(root => root.name);
            foreach (var name in _gameplayObjects)
            {
                var copy = Object.Instantiate(roots[name]);
                copy.name = name;
                SceneManager.MoveGameObjectToScene(copy, tutorial);
            }

            // UI는 프리팹 연결을 유지해야 HUD·일시정지 메뉴가 바뀌어도 따라간다. 게임 씬의 덮어쓰기와 추가 컴포넌트를 옮긴다.
            foreach (var name in _gameplayUi)
            {
                var source = roots[name];
                var prefab = PrefabUtility.GetCorrespondingObjectFromSource(source);
                var copy = (GameObject)PrefabUtility.InstantiatePrefab(prefab, tutorial);
                PrefabUtility.SetPropertyModifications(
                    copy,
                    PrefabUtility.GetPropertyModifications(source)
                );
                foreach (var added in PrefabUtility.GetAddedComponents(source))
                {
                    if (added.instanceComponent.gameObject != source)
                    {
                        Debug.LogWarning(
                            $"[Tutorial] {name}의 하위 추가 컴포넌트는 옮기지 않았습니다: {added.instanceComponent}"
                        );
                        continue;
                    }

                    UnityEditorInternal.ComponentUtility.CopyComponent(added.instanceComponent);
                    UnityEditorInternal.ComponentUtility.PasteComponentAsNew(copy);
                }
            }

            EditorSceneManager.CloseScene(gameplay, true);

            var director = Object
                .FindObjectsByType<MissionDirector>(FindObjectsSortMode.None)
                .First(found => found.gameObject.scene == tutorial);
            var serialized = new SerializedObject(director);
            serialized.FindProperty("_settings").objectReferenceValue = settings;
            var roomMissions = serialized.FindProperty("_roomMissions");
            roomMissions.arraySize = 1;
            var entry = roomMissions.GetArrayElementAtIndex(0);
            entry.FindPropertyRelative("MarkerName").stringValue = SwitchboardMarker;
            entry.FindPropertyRelative("Prefab").objectReferenceValue = switchboard;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            // 튜토리얼에서는 배터리 걱정 없이 손전등을 켜 두게 한다(게임은 100초, 여기선 20분).
            var flashlights = Object
                .FindObjectsByType<Items.Flashlights>(FindObjectsSortMode.None)
                .First(found => found.gameObject.scene == tutorial);
            var battery = new SerializedObject(flashlights);
            battery.FindProperty("_drainSeconds").floatValue = 1200f;
            battery.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject Box(
            string name,
            Transform parent,
            Vector3 center,
            Vector3 size,
            Material material
        )
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = center;
            box.transform.localScale = size;
            if (material != null)
            {
                box.GetComponent<Renderer>().sharedMaterial = material;
            }

            return box;
        }

        // 벽에 2.1 m 문간을 내고 엘리베이터 문과 같은 미닫이 문을 단다. 문짝은 문간 앞(+Z)으로 조금 띄워 벽과 겹치지 않게 한다.
        private static Escape.ElevatorDoor Door(
            string name,
            Transform parent,
            float z,
            Material material,
            ElevatorAudio audioSource
        )
        {
            var frame = new GameObject(name + "Frame").transform;
            frame.SetParent(parent, false);
            float stub = Width * 0.5f - DoorPanelWidth;
            float stubCenter = DoorPanelWidth + stub * 0.5f;
            Box(
                "Left",
                frame,
                new Vector3(-stubCenter, Height * 0.5f, z),
                new Vector3(stub, Height, 0.2f),
                material
            );
            Box(
                "Right",
                frame,
                new Vector3(stubCenter, Height * 0.5f, z),
                new Vector3(stub, Height, 0.2f),
                material
            );
            Box(
                "Header",
                frame,
                new Vector3(0f, (Height + DoorHeight) * 0.5f, z),
                new Vector3(DoorPanelWidth * 2f, Height - DoorHeight, 0.2f),
                material
            );

            var door = new GameObject(name);
            door.transform.SetParent(frame, false);
            door.transform.localPosition = new Vector3(0f, 0f, z + 0.15f);
            var panelMaterial = AssetDatabase.LoadAssetAtPath<Material>(
                "Assets/_Project/Art/Materials/CoreMissions/Weathered steel.mat"
            );
            float open = DoorPanelWidth * 1.5f;
            var left = Box(
                "LeftPanel",
                door.transform,
                new Vector3(-open, DoorHeight * 0.5f, 0f),
                new Vector3(DoorPanelWidth, DoorHeight, 0.08f),
                panelMaterial
            );
            var right = Box(
                "RightPanel",
                door.transform,
                new Vector3(open, DoorHeight * 0.5f, 0f),
                new Vector3(DoorPanelWidth, DoorHeight, 0.08f),
                panelMaterial
            );

            door.AddComponent<AudioSource>().spatialBlend = 1f;
            var audio = door.AddComponent<ElevatorAudio>();
            var audioSettings = new SerializedObject(audio);
            var sourceSettings = new SerializedObject(audioSource);
            audioSettings.FindProperty("_doorOpen").objectReferenceValue = sourceSettings
                .FindProperty("_doorOpen")
                .objectReferenceValue;
            audioSettings.FindProperty("_doorClose").objectReferenceValue = sourceSettings
                .FindProperty("_doorClose")
                .objectReferenceValue;
            audioSettings.ApplyModifiedPropertiesWithoutUndo();

            var elevatorDoor = door.AddComponent<Escape.ElevatorDoor>();
            var settings = new SerializedObject(elevatorDoor);
            settings.FindProperty("_leftPanel").objectReferenceValue = left.transform;
            settings.FindProperty("_rightPanel").objectReferenceValue = right.transform;
            settings.FindProperty("_slideDistance").floatValue = DoorPanelWidth;
            settings.FindProperty("_speed").floatValue = 1.6f;
            settings.FindProperty("_audio").objectReferenceValue = audio;
            settings.ApplyModifiedPropertiesWithoutUndo();
            return elevatorDoor;
        }

        private static void Lamp(Transform parent, float z, Color color, float intensity)
        {
            var lamp = new GameObject("Lamp").AddComponent<Light>();
            lamp.transform.SetParent(parent, false);
            lamp.transform.localPosition = new Vector3(0f, Height - 0.3f, z);
            lamp.type = LightType.Point;
            lamp.color = color;
            lamp.range = 5f;
            lamp.intensity = intensity;
            lamp.shadows = LightShadows.Soft;
        }

        private static void Marker(string name, Transform parent, Pose pose)
        {
            var marker = new GameObject(name).transform;
            marker.SetParent(parent, false);
            marker.SetPositionAndRotation(pose.position, pose.rotation);
        }

        // 진행 방향(+Z)으로 이 지점을 넘으면 다음 단계로 간다.
        private static Transform Mark(string name, float z)
        {
            var mark = new GameObject(name).transform;
            mark.position = new Vector3(0f, 0f, z);
            return mark;
        }

        // 게임 탈출 엘리베이터의 조작판을 복사해 오른쪽 벽에 붙인다. 열기 버튼은 빼고 닫기 버튼만 튜토리얼 버튼으로 바꾼다.
        private static TutorialElevatorButton BuildCloseButton(Transform parent, float z)
        {
            var source = AssetDatabase
                .LoadAssetAtPath<GameObject>(ElevatorPath)
                .GetComponentsInChildren<Transform>(true)
                .First(found => found.name == "ControlPanel");
            var panel = Object.Instantiate(source.gameObject, parent);
            panel.name = "ElevatorControlPanel";
            // 조작판 앞면은 로컬 +Z다. 오른쪽 벽(+X)에 붙여 복도 쪽(-X)을 보게 한다.
            panel.transform.SetLocalPositionAndRotation(
                new Vector3(Width * 0.5f - 0.03f, 1.3f, z),
                Quaternion.Euler(0f, -90f, 0f)
            );
            foreach (var name in new[] { "OpenButton", "Label_OpenButton" })
            {
                Object.DestroyImmediate(panel.transform.Find(name).gameObject);
            }

            var button = panel.transform.Find("CloseButton").gameObject;
            Object.DestroyImmediate(button.GetComponent<Escape.ElevatorEscapeButton>());
            var tutorialButton = button.AddComponent<TutorialElevatorButton>();
            var settings = new SerializedObject(tutorialButton);
            settings.FindProperty("_lamp").objectReferenceValue =
                button.GetComponent<Escape.ElevatorButtonLamp>();
            settings.ApplyModifiedPropertiesWithoutUndo();
            return tutorialButton;
        }

        // 게임 괴물의 외형과 애니메이터만 남긴다. AI·네트워크·소리 컴포넌트는 지운다.
        private static TutorialChaser BuildChaser(Vector3 position)
        {
            var chaser = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(MonsterPath));
            chaser.name = "TutorialMonster";
            chaser.transform.position = position;
            StripBehaviours(chaser, component => component is Animator);

            var animator = chaser.GetComponent<Animator>();
            animator.applyRootMotion = false;
            var tutorialChaser = chaser.AddComponent<TutorialChaser>();
            var settings = new SerializedObject(tutorialChaser);
            settings.FindProperty("_animator").objectReferenceValue = animator;
            settings.ApplyModifiedPropertiesWithoutUndo();
            chaser.SetActive(false);
            return tutorialChaser;
        }

        // 체험 구간의 미션 자리와, 정보 교환형이면 맞은편 벽의 정보 단말기 자리를 만든다. 미션은 플레이 때 TutorialMissionPractice가 놓는다.
        private static TutorialMissionPractice BuildPractice(
            List<Transform> spots,
            List<string> entries
        )
        {
            var root = new GameObject("TutorialMissionPractice");
            var practice = root.AddComponent<TutorialMissionPractice>();
            var serialized = new SerializedObject(practice);
            var stations = serialized.FindProperty("_stations");
            stations.arraySize = _showcaseMissions.Length;
            for (int i = 0; i < _showcaseMissions.Length; i++)
            {
                var (path, entry, z, right) = _showcaseMissions[i];
                var prefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(path);
                var spot = WallSpot(root.transform, prefab.gameObject, PracticeStart + z, right);
                var station = stations.GetArrayElementAtIndex(i);
                station.FindPropertyRelative("Prefab").objectReferenceValue = prefab;
                station.FindPropertyRelative("Spot").objectReferenceValue = spot;

                var terminal = prefab.TryGetComponent<InfoExchangeMission>(out var info)
                    ? (NetworkObject)
                        new SerializedObject(info)
                            .FindProperty("_terminalPrefab")
                            .objectReferenceValue
                    : null;
                station.FindPropertyRelative("Terminal").objectReferenceValue =
                    terminal != null
                        ? WallSpot(root.transform, terminal.gameObject, PracticeStart + z, !right)
                        : null;

                spots.Add(spot);
                entries.Add(entry);
            }

            // 벽에서 0.5 m씩 띄워 부품이 장치·벽에 묻히지 않게 한다.
            serialized.FindProperty("_partFloor").boundsValue = new Bounds(
                new Vector3(0f, 0f, PracticeStart + Practice * 0.5f),
                new Vector3(Width - 1f, 0f, Practice - 1f)
            );
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return practice;
        }

        // 조작면이 로컬 -Z이므로 뒷면(로컬 +Z 끝)을 벽에 붙이고 조작면을 복도로 향하는 자리.
        private static Transform WallSpot(Transform parent, GameObject prefab, float z, bool right)
        {
            var probe = Object.Instantiate(prefab);
            float back = float.MinValue;
            foreach (var renderer in probe.GetComponentsInChildren<Renderer>())
            {
                back = Mathf.Max(back, renderer.bounds.max.z);
            }

            Object.DestroyImmediate(probe);
            float side = right ? 1f : -1f;
            var spot = new GameObject(prefab.name + "Spot").transform;
            spot.SetParent(parent, false);
            spot.SetPositionAndRotation(
                new Vector3(side * (Width * 0.5f - back), 0f, z),
                Quaternion.Euler(0f, 90f * side, 0f)
            );
            return spot;
        }

        // 맵 생성기처럼 바닥에 배터리 모델을 SpawnMarkers 아래에 두면 ItemSpawner가 줍기를 붙인다. 충전기도 표시 자리에 스폰된다.
        private static void BuildReviveRoom(Transform markers)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<RoomCatalog>(RoomCatalogPath);
            foreach (var spot in _batterySpots)
            {
                var battery = Object.Instantiate(
                    catalog.BatteryItem,
                    new Vector3(spot.x, 0f, ReviveStart + spot.y),
                    Quaternion.identity,
                    markers
                );
                battery.name = ItemPickup.BatteryMarkerName;
                battery.transform.localScale *= catalog.BatteryScale;
                foreach (var body in battery.GetComponentsInChildren<Rigidbody>())
                {
                    body.isKinematic = true;
                }
            }

            Marker(
                DefibrillatorStationSpawner.SpawnMarkerName,
                markers,
                new Pose(
                    new Vector3(Width * 0.5f - 0.5f, 1f, ReviveStart + 6f),
                    Quaternion.identity
                )
            );
        }

        // 플레이어 외형만 남긴 쓰러진 동료. 기상 동작의 첫 자세로 누워 있다.
        private static TutorialCorpse BuildCorpse(Vector3 position)
        {
            var body = Object.Instantiate(
                AssetDatabase.LoadAssetAtPath<GameObject>(CorpseModelPath)
            );
            body.name = "TutorialCorpse";
            body.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 180f, 0f));
            StripBehaviours(body, component => component is Animator);
            foreach (var child in body.GetComponentsInChildren<Transform>(true))
            {
                // 1인칭 화면에만 보이는 장화는 끈다.
                if (child.name.StartsWith("FirstPersonBoot"))
                {
                    child.gameObject.SetActive(false);
                }
            }

            var animator = body.GetComponentInChildren<Animator>();
            // 기상 동작은 몸을 들어 올리는 높이가 루트 이동에 들어 있다. 끄면 일어선 뒤 하반신이 바닥에 묻힌다.
            animator.applyRootMotion = true;
            animator.runtimeAnimatorController = null;
            // 기상 동작 첫 자세로 누운 몸을 덮는 범위. 머리가 로컬 +Z, 발이 -Z 쪽이다(플레이로 잰 값).
            var collider = body.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, 0.2f, -0.15f);
            collider.size = new Vector3(1f, 0.4f, 1.9f);
            var audio = body.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 1f;
            audio.minDistance = 1.5f;
            audio.maxDistance = 12f;

            var corpse = body.AddComponent<TutorialCorpse>();
            var settings = new SerializedObject(corpse);
            settings.FindProperty("_animator").objectReferenceValue = animator;
            settings.FindProperty("_standUp").objectReferenceValue = AssetDatabase
                .LoadAllAssetsAtPath(StandUpPath)
                .OfType<AnimationClip>()
                .First(clip => !clip.name.StartsWith("__preview__"));
            settings.FindProperty("_body").objectReferenceValue = collider;
            settings.FindProperty("_sounds").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<PlayerHealthSettings>(HealthSettingsPath);
            settings.FindProperty("_audio").objectReferenceValue = audio;
            settings.ApplyModifiedPropertiesWithoutUndo();
            return corpse;
        }

        // 외형(Transform·렌더러)과 keep이 고른 컴포넌트만 남기고 동작·네트워크·소리 컴포넌트를 지운다.
        private static void StripBehaviours(GameObject root, System.Func<Component, bool> keep)
        {
            bool removed = true;
            while (removed)
            {
                removed = false;
                foreach (var component in root.GetComponentsInChildren<Component>(true))
                {
                    bool removable =
                        !(component is Transform)
                        && !(component is Renderer)
                        && !(component is MeshFilter)
                        && !keep(component)
                        && !IsRequired(component);
                    if (removable)
                    {
                        Object.DestroyImmediate(component);
                        removed = true;
                    }
                }
            }
        }

        // 같은 오브젝트의 다른 컴포넌트가 RequireComponent로 붙들고 있으면 아직 지울 수 없다.
        private static bool IsRequired(Component component)
        {
            foreach (var other in component.GetComponents<Component>())
            {
                if (other == component)
                {
                    continue;
                }

                foreach (
                    RequireComponent require in other
                        .GetType()
                        .GetCustomAttributes(typeof(RequireComponent), true)
                )
                {
                    if (
                        require.m_Type0 != null && require.m_Type0.IsInstanceOfType(component)
                        || require.m_Type1 != null && require.m_Type1.IsInstanceOfType(component)
                        || require.m_Type2 != null && require.m_Type2.IsInstanceOfType(component)
                    )
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static (GameObject Panel, TMP_Text Text) BuildCaption()
        {
            var canvasObject = new GameObject("TutorialCaption", typeof(RectTransform));
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
            var panelRect = (RectTransform)panel.transform;
            panelRect.SetParent(canvasObject.transform, false);
            // 화면 위쪽 가운데에 둔다. 아래쪽은 전화기·PDA 조작 안내와 겹친다.
            panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 1f);
            panelRect.pivot = new Vector2(0.5f, 1f);
            panelRect.anchoredPosition = new Vector2(0f, -30f);
            panelRect.sizeDelta = new Vector2(820f, 120f);
            var image = panel.GetComponent<Image>();
            image.color = new Color(0f, 0f, 0f, 0.6f);
            image.raycastTarget = false;

            var textObject = new GameObject("Text", typeof(RectTransform));
            var textRect = (RectTransform)textObject.transform;
            textRect.SetParent(panelRect, false);
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(30f, 10f);
            textRect.offsetMax = new Vector2(-30f, -10f);
            var text = textObject.AddComponent<TextMeshProUGUI>();
            // 위쪽 HUD(목표·체력) 사이에 들어가도록 폭을 좁히고 긴 문장은 글자를 줄여 맞춘다.
            text.enableAutoSizing = true;
            text.fontSizeMin = 22f;
            text.fontSizeMax = 32f;
            text.alignment = TextAlignmentOptions.MidlineGeoAligned;
            text.color = new Color(0.92f, 0.9f, 0.85f);
            text.raycastTarget = false;
            textObject.AddComponent<LocalizedFontBinding>();
            return (panel, text);
        }

        private static void AddToBuildSettings()
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(scene => scene.path == ScenePath))
            {
                return;
            }

            scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // 참가 버튼 아래에 튜토리얼 버튼을 넣고 설정·종료 버튼을 한 칸씩 내린다. 이미 있으면 그대로 둔다.
        // 메뉴 외형 통합(S15P31E107-400) 뒤 버튼이 다른 부모 아래로 옮겨졌으므로 씬 전체에서 찾는다.
        private static void AddMenuButton()
        {
            var scene = EditorSceneManager.OpenScene(MenuPath, OpenSceneMode.Single);
            var menu = Object.FindFirstObjectByType<MainMenuController>();
            var parent = menu.transform;
            if (
                Object
                    .FindObjectsByType<Button>(
                        FindObjectsInactive.Include,
                        FindObjectsSortMode.None
                    )
                    .Any(button => button.name == "TutorialButton")
            )
            {
                return;
            }

            var join = (RectTransform)parent.Find("JoinRoomButton");
            float step =
                join.anchoredPosition.y
                - ((RectTransform)parent.Find("CreateRoomButton")).anchoredPosition.y;
            foreach (var name in new[] { "SettingsButton", "ExitButton" })
            {
                var below = (RectTransform)parent.Find(name);
                below.anchoredPosition += new Vector2(0f, step);
            }

            var button = (RectTransform)Object.Instantiate(join, parent);
            button.name = "TutorialButton";
            button.SetSiblingIndex(join.GetSiblingIndex() + 1);
            button.anchoredPosition = join.anchoredPosition + new Vector2(0f, step);
            var click = button.GetComponent<Button>().onClick;
            while (click.GetPersistentEventCount() > 0)
            {
                UnityEventTools.RemovePersistentListener(click, 0);
            }

            UnityEventTools.AddPersistentListener(click, menu.OnTutorialClicked);
            var label = button.GetComponentInChildren<LocalizeStringEvent>();
            label.StringReference.TableEntryReference = "menuTutorial";
            EditorUtility.SetDirty(label);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }
}
