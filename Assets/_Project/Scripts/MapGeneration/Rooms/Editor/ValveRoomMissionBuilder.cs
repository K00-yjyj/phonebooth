using System.Collections.Generic;
using System.Linq;
using FactoryEscape.Monster;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FactoryEscape.MapGeneration.Rooms.Editor
{
    // ValveRoom_Mission(18 x 12m 미션용 밸브실) 전용 생성 도구.
    //
    // ValveRoom_A(12 x 12m 탐색용)와 완전히 분리된 파일·경로·머티리얼을 쓴다.
    // ValveRoom_A 쪽 파일은 읽지도 고치지도 않는다.
    //
    // 좌표 규칙은 TempMapGenerator 에서 그대로 가져왔다.
    //   - Floor Tile* 은 Structure 직계 자식, y = 0, 6m 격자
    //   - 방 크기 = round(maxX / 6) + 1 칸 → 원점은 반드시 (0,0,0)
    //   - DoorPoint 는 방 경계면 위 6m 벽의 정중앙, forward 는 방 바깥쪽
    //   - Wall Door* 는 Structure 직계 자식이고
    //     wall.position + wall.rotation * (0,0,3) 이 DoorPoint 와 같아야 한다
    //   - Structure 직계 자식 중 이름이 "Wall" 로 시작하면 전부 벽으로 취급된다
    //
    // 회전(0/90/180/270)은 생성기가 방 전체에 적용한다. DoorPoint 가 경계면 6m 벽의
    // 정중앙에 있으면 비정사각 방도 네 회전 모두 성립한다(Warehouse_A 3x3, Corridor_A 1x3 선례).
    public static class ValveRoomMissionBuilder
    {
        private const string RoomPrefabPath =
            "Assets/_Project/Prefabs/Rooms/ValveRoom_Mission.prefab";
        private const string ScenePath =
            "Assets/_Project/Scenes/Sandbox/ValveRoomMissionTest.unity";
        private const string MaterialFolder = "Assets/_Project/Art/Materials/ValveRoomMission";
        private const string ReportPath =
            "Assets/_Project/Prefabs/Rooms/ValveRoom_Mission.Report.md";

        private const string Kit = "Assets/ThirdParty/SciFiWarehouseKit/Prefabs";
        private const string KitMaterials = "Assets/ThirdParty/SciFiWarehouseKit/Art/Materials";
        private const string Pipe = "Assets/3D Models/Props/Industrial/Pipeline/Update_1.03";
        private const string PipePrefabs = Pipe + "/Prefabs";
        private const string PipeMaterials = Pipe + "/Mesh/Materials";

        // TempMapGenerator 와 같은 값이어야 한다.
        private const float Tile = 6f;
        private const float WallHalf = Tile / 2f;

        // 3 x 2 칸 = 18 x 12m
        private const float RoomWidth = 18f;
        private const float RoomDepth = 12f;
        private const float CeilingHeight = 9f;
        private const float LightHeight = 8.8f;
        private const float DoorClearRadius = 1.6f;

        // 중앙 미션 설비가 차지하는 사각형. 동서로 6m 씩, 남북으로 4m 씩 링이 남는다.
        private const float SkidMinX = 6f;
        private const float SkidMaxX = 12f;
        private const float SkidMinZ = 4f;
        private const float SkidMaxZ = 8f;

        private const string FloorTile1 = Kit + "/Structures/Floor/Floor Tile 01.prefab";
        private const string FloorTile2 = Kit + "/Structures/Floor/Floor Tile 02.prefab";
        private const string FloorTile3 = Kit + "/Structures/Floor/Floor Tile 03.prefab";
        private const string FloorTile4 = Kit + "/Structures/Floor/Floor Tile 04.prefab";
        private const string WallPlain = Kit + "/Structures/Walls/Wall Plain.prefab";
        private const string WallDoor = Kit + "/Structures/Walls/Wall Door.prefab";
        private const string Ceiling = Kit + "/Structures/Ceiling/Ceiling Closed.prefab";
        private const string Pillar = Kit + "/Structures/Pillars and Beams/Pillar.prefab";
        private const string CeilingSupport =
            Kit + "/Structures/Pillars and Beams/Ceiling Support.prefab";
        private const string WallSupport =
            Kit + "/Structures/Pillars and Beams/Wall Support.prefab";
        private const string HangingLight = Kit + "/Props/Misc Props/Hanging Light.prefab";
        private const string WallLight = Kit + "/Props/Misc Props/Wall Light.prefab";
        private const string Fusebox = Kit + "/Structures/Structure Props/Fusebox 01.prefab";
        private const string Fusebox2 = Kit + "/Structures/Structure Props/Fusebox 02.prefab";
        private const string ExitSign = Kit + "/Structures/Structure Props/Exit Sign.prefab";
        private const string Sprinkler = Kit + "/Structures/Structure Props/Sprinkler 01.prefab";
        private const string WallPipesA = Kit + "/Structures/Structure Props/Pipes 01.prefab";
        private const string WallPipesB = Kit + "/Structures/Structure Props/Pipes 03.prefab";
        private const string WallPipesC = Kit + "/Structures/Structure Props/Pipes 02.prefab";
        private const string DuctStraight = Kit + "/Props/Ducts/Duct Straight.prefab";
        private const string DuctElbow = Kit + "/Props/Ducts/Duct Elbow 01.prefab";
        private const string Barrel = Kit + "/Props/Crates Barrels Pallets/Barrel.prefab";
        private const string Pallet = Kit + "/Props/Crates Barrels Pallets/Pallet.prefab";
        private const string CrateShort = Kit + "/Props/Crates Barrels Pallets/Crate Short.prefab";
        private const string GarbageBin = Kit + "/Props/Misc Props/Garbage Bin.prefab";

        private const string ValveWheelA =
            PipePrefabs + "/Medium/M_Valve01_Yellow_BoltX8_01.prefab";
        private const string ValveWheelB =
            PipePrefabs + "/Medium/M_Valve02_Yellow_BoltX17_02.prefab";
        private const string ValveHandle = PipePrefabs + "/Medium/M_Valve_Handle_Yellow_01.prefab";
        private const string InlineValve = PipePrefabs + "/Medium/M_PipeValve_Yellow_01.prefab";
        private const string Manometer = PipePrefabs + "/Manometr.prefab";
        private const string PipeLong = PipePrefabs + "/Medium/M_Pipe_L200_Yellow_02.prefab";
        private const string PipeMid = PipePrefabs + "/Medium/M_Pipe_L100_Yellow_01.prefab";
        private const string PipeShort = PipePrefabs + "/Medium/M_Pipe_L50_Yellow_03.prefab";
        private const string PipeStub = PipePrefabs + "/Medium/M_Pipe_L25_Yellow_04.prefab";

        // 배관 이음쇠 치수. 슬리브는 주배관(지름 0.35)보다 굵어야 테두리가 보인다.
        private const float SleeveLength = 0.24f;
        private const float SleeveGirth = 1.2f;
        private const float WallPlateGirth = 1.4f;

        // SciFi 키트 벽은 두께 0.30 이고 피벗 평면이 그 가운데다.
        // 그래서 방 안쪽 면은 명목 좌표(x 0, x 18, z 12)에서 0.15 안쪽에 있다.
        // 배관은 벽 속까지 밀어 넣고, 디스크만 안쪽 면 바로 앞에 세워야 눈에 보인다.
        private const float WallInnerInset = 0.15f;
        private const float PlateHalfThickness = 0.05f;

        // 천장 타일(Ceiling Closed)은 피벗 y 9 에서 두께 0.20 이라 아랫면이 y 8.8 이다.
        // 방 높이가 9m 라 상단 배관(y 2.6~3.4)과 천장 사이가 5m 넘게 비어 있었다.
        private const float CeilingUnderY = 8.8f;

        // 90도 코너용 이음 토막. 두 관의 입구를 한꺼번에 삼킬 만큼 굵고 짧아야 한다.
        private const float JointLength = 0.5f;
        private const float JointGirth = 1.15f;

        // 밸브 지선을 밸브 몸통 속까지 밀어 넣는 길이. 지선 입구가 밸브에 가려진다.
        private const float ValveBranchLap = 0.15f;

        // 지선은 밸브 몸통(폭 0.30)보다 얇아야 윗끝이 밸브에 완전히 가려진다.
        // 기본 관 지름이 0.35 라 그대로 두면 지선 테두리가 밸브 밖으로 삐져나온다.
        private const float ValveBranchGirth = 0.82f;

        private const string PipeElbow = PipePrefabs + "/Medium/M_Pipe_Corner90_Yellow_13.prefab";
        private const string PipeCap = PipePrefabs + "/Medium/M_Cap_Yellow_01.prefab";
        private const string SupportA = PipePrefabs + "/Medium/M_Support_01.prefab";
        private const string SupportB = PipePrefabs + "/Medium/M_Support_02.prefab";

        private static readonly string[] _requiredAssets =
        {
            FloorTile1,
            FloorTile2,
            FloorTile3,
            FloorTile4,
            WallPlain,
            WallDoor,
            Ceiling,
            Pillar,
            CeilingSupport,
            WallSupport,
            HangingLight,
            WallLight,
            Fusebox,
            Fusebox2,
            ExitSign,
            Sprinkler,
            WallPipesA,
            WallPipesB,
            WallPipesC,
            DuctStraight,
            DuctElbow,
            Barrel,
            Pallet,
            CrateShort,
            GarbageBin,
            ValveWheelA,
            ValveWheelB,
            ValveHandle,
            InlineValve,
            Manometer,
            PipeLong,
            PipeMid,
            PipeShort,
            PipeStub,
            PipeElbow,
            PipeCap,
            SupportA,
            SupportB,
        };

        // Pipeline 원본(Built-in Standard Specular) → URP 사본. 접두사 VRM_ 로
        // ValveRoom_A 의 VR_ 머티리얼과 섞이지 않게 한다.
        private static readonly (string Source, string Output)[] _pipeMaterialMap =
        {
            ("Valve_Yellow_01", "VRM_Valve_Yellow_01"),
            ("Valve_Yellow_02", "VRM_Valve_Yellow_02"),
            ("PipeValve_Yellow_01", "VRM_PipeValve_Yellow_01"),
            ("Pipe_0_Yellow", "VRM_Pipe_Yellow"),
            ("Cap_0_Yellow", "VRM_Cap_Yellow"),
            ("Bolt_Yellow", "VRM_Bolt_Yellow"),
            ("Support_01", "VRM_Support_01"),
            ("Support_02", "VRM_Support_02"),
            ("Manometr", "VRM_Manometr"),
        };

        private static readonly (string Source, string Output)[] _grimeMap =
        {
            ("Walls", "VRM_Walls_Grime"),
            ("Floor Tile Mat", "VRM_Floor_Grime"),
            ("Ceiling Mat", "VRM_Ceiling_Grime"),
            ("Ducts Pillars Mat", "VRM_Pillar_Grime"),
            ("Structure Props Mat", "VRM_StructureProps_Grime"),
            ("Structure Mat", "VRM_Structure_Grime"),
        };

        // 배경은 어둡게, 미션 장치는 밝게. URP Additional Lights 가 Per Vertex 라
        // 큰 벽·바닥 판에는 Point/Spot 빛이 거의 들지 않는다. 화면 밝기는 사실상
        // "알베도 x 환경광 + 발광"이므로 대비를 알베도와 발광으로 만든다.
        private static readonly Color _grimeTint = new Color(0.68f, 0.67f, 0.64f);
        private const float GrimeSmoothness = 0.35f;

        private static readonly Dictionary<string, Color> _missionEmission = new Dictionary<
            string,
            Color
        >
        {
            { "Valve_Yellow_01", new Color(0.36f, 0.26f, 0.09f) },
            { "Valve_Yellow_02", new Color(0.36f, 0.26f, 0.09f) },
            { "PipeValve_Yellow_01", new Color(0.30f, 0.21f, 0.07f) },
            { "Manometr", new Color(0.42f, 0.41f, 0.35f) },
        };

        private const string LampMaterialName = "Light Mat";
        private const string SignMaterialName = "Sign Red";
        private static readonly Color _lampEmission = new Color(3f, 2.16f, 1.14f, 1f);
        private static readonly Color _emergencyEmission = new Color(4f, 0.72f, 0.4f, 1f);

        // 테스트 씬 환경은 ProcGenTest / Gameplay 와 같은 값을 쓴다.
        private static readonly Color _sceneAmbient = new Color(0.04f, 0.045f, 0.05f);
        private static readonly Color _sunColor = new Color(1f, 0.96f, 0.88f);
        private const float SunIntensity = 1.2f;
        private const float SceneReflectionIntensity = 0.25f;

        private const float CameraClearRadius = 0.45f;

        // 카메라 후보. 전부 방 로컬 좌표, 중앙 설비 바깥 링 위, 눈높이 1.7m.
        private static readonly (string Name, Vector3 Local)[] _cameraSpots =
        {
            ("남서 구석", new Vector3(2.4f, 1.7f, 3.0f)),
            ("남쪽 링", new Vector3(9f, 1.7f, 1.6f)),
            ("남동 구석", new Vector3(15.6f, 1.7f, 2.4f)),
            ("서쪽 링", new Vector3(2.6f, 1.7f, 6f)),
            ("동쪽 링", new Vector3(15.4f, 1.7f, 6f)),
            ("북쪽 링", new Vector3(9f, 1.7f, 10.4f)),
        };

        private sealed class MoodMaterials
        {
            public Material LampLive;
            public Material LampDead;
            public Material LampEmergency;
            public Material SignEmergency;
        }

        private readonly struct DoorSpec
        {
            public readonly string Name;
            public readonly Vector3 Point;
            public readonly float PointYaw;
            public readonly Vector3 WallPivot;
            public readonly float WallYaw;

            public DoorSpec(
                string name,
                Vector3 point,
                float pointYaw,
                Vector3 pivot,
                float wallYaw
            )
            {
                Name = name;
                Point = point;
                PointYaw = pointYaw;
                WallPivot = pivot;
                WallYaw = wallYaw;
            }
        }

        // 서·북·동 서로 다른 벽. 남쪽 벽 3칸은 통째로 막아 환풍구 후보로 남긴다.
        private static readonly DoorSpec[] _doors =
        {
            new DoorSpec("DoorPoint_01", new Vector3(0f, 0f, 3f), -90f, Vector3.zero, 0f),
            new DoorSpec(
                "DoorPoint_02",
                new Vector3(9f, 0f, 12f),
                0f,
                new Vector3(6f, 0f, 12f),
                90f
            ),
            new DoorSpec(
                "DoorPoint_03",
                new Vector3(18f, 0f, 9f),
                90f,
                new Vector3(18f, 0f, 6f),
                0f
            ),
        };

        // 문이 없는 벽 7장. 경계 4면을 빠짐없이 덮는다(동서 2칸씩, 남북 3칸씩 = 10장 중 7장).
        private static readonly (Vector3 Pivot, float Yaw)[] _plainWalls =
        {
            (new Vector3(0f, 0f, 6f), 0f),
            (new Vector3(18f, 0f, 0f), 0f),
            (new Vector3(0f, 0f, 0f), 90f),
            (new Vector3(6f, 0f, 0f), 90f),
            (new Vector3(12f, 0f, 0f), 90f),
            (new Vector3(0f, 0f, 12f), 90f),
            (new Vector3(12f, 0f, 12f), 90f),
        };

        [MenuItem("Tools/PHONE BOOTH/Rooms/Build ValveRoom_Mission")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                Debug.LogWarning("[ValveRoomMission] 열려 있는 씬을 저장하지 않아 중단했습니다.");
                return;
            }

            if (!ConfirmOverwrite())
            {
                Debug.Log("[ValveRoomMission] 취소했습니다. 아무것도 바꾸지 않았습니다.");
                return;
            }

            if (!ValidateSourceAssets())
            {
                return;
            }

            ProtectedSnapshot snapshot = ProtectedSnapshot.Capture();

            try
            {
                Dictionary<string, Material> materials = BuildMaterials();
                MoodMaterials mood = BuildEmissiveMaterials();

                Scene scene = EditorSceneManager.NewScene(
                    NewSceneSetup.EmptyScene,
                    NewSceneMode.Single
                );

                GameObject root = BuildRoom(materials, mood);
                EnsureFolder(RoomPrefabPath);
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, RoomPrefabPath);
                Object.DestroyImmediate(root);

                if (saved == null)
                {
                    Debug.LogError(
                        $"[ValveRoomMission] 프리팹 저장 실패: {RoomPrefabPath}\n"
                            + "복구: 경로가 읽기 전용인지, Unity 가 다른 작업 중인지 확인하세요."
                    );
                    return;
                }

                GameObject instance = BuildTestScene(scene, saved);
                ValveRoomReport report = ValveRoomMissionValidator.Validate(
                    instance,
                    RoomPrefabPath,
                    snapshot
                );
                report.PrintToConsole();
                WriteReport(report);

                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                Debug.Log(
                    $"[ValveRoomMission] 완료. 프리팹 {RoomPrefabPath}\n"
                        + $"  씬 {ScenePath}\n"
                        + $"  보고서 {ReportPath}\n"
                        + $"  PASS {report.PassCount} / FAIL {report.FailCount} / "
                        + $"NOT TESTED {report.SkipCount}"
                );
            }
            catch (System.Exception error)
            {
                Debug.LogError(
                    $"[ValveRoomMission] 생성 중 오류로 중단했습니다: "
                        + $"{error.GetType().Name} {error.Message}\n"
                        + "복구 방법\n"
                        + "  1. 지금 열려 있는 빈 씬은 저장하지 말고 버리세요.\n"
                        + $"  2. {RoomPrefabPath} 와 {ScenePath} 는 신규 파일입니다. "
                        + "지우고 메뉴를 다시 실행하면 처음부터 다시 만듭니다.\n"
                        + $"  3. 머티리얼은 {MaterialFolder} 폴더를 통째로 지우면 다시 만들어집니다.\n"
                        + "  4. ValveRoom_A 쪽 파일은 이 도구가 건드리지 않으므로 영향이 없습니다.\n"
                        + $"{error.StackTrace}"
                );
            }
        }

        [MenuItem("Tools/PHONE BOOTH/Rooms/Validate ValveRoom_Mission")]
        public static void ValidateOnly()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RoomPrefabPath);
            if (prefab == null)
            {
                Debug.LogError(
                    $"[ValveRoomMission] 프리팹이 없습니다: {RoomPrefabPath}\n"
                        + "먼저 Tools/PHONE BOOTH/Rooms/Build ValveRoom_Mission 을 실행하세요."
                );
                return;
            }

            ProtectedSnapshot snapshot = ProtectedSnapshot.Capture();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Physics.SyncTransforms();

            ValveRoomReport report = ValveRoomMissionValidator.Validate(
                instance,
                RoomPrefabPath,
                snapshot
            );
            report.PrintToConsole();
            WriteReport(report);

            if (System.IO.File.Exists(ScenePath))
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            Debug.Log(
                $"[ValveRoomMission] 검증만 수행했습니다. 보고서 {ReportPath} — "
                    + $"PASS {report.PassCount} / FAIL {report.FailCount} / "
                    + $"NOT TESTED {report.SkipCount}"
            );
        }

        private static bool ConfirmOverwrite()
        {
            var lines = new List<string>();
            foreach (string path in new[] { RoomPrefabPath, ScenePath, ReportPath })
            {
                lines.Add($"{(System.IO.File.Exists(path) ? "덮어씀" : "새로 만듦")}  {path}");
            }

            int count = AssetDatabase.IsValidFolder(MaterialFolder)
                ? AssetDatabase.FindAssets("t:Material", new[] { MaterialFolder }).Length
                : 0;
            lines.Add($"덮어씀  {MaterialFolder}/*.mat  (현재 {count}개 → 19개)");

            return EditorUtility.DisplayDialog(
                "ValveRoom_Mission 다시 만들기",
                "아래 파일을 다시 만듭니다. Inspector 에서 손으로 고친 값은 모두 사라집니다.\n"
                    + "ValveRoom_A 와 그 머티리얼·씬은 건드리지 않습니다.\n\n"
                    + string.Join("\n", lines)
                    + "\n\n열려 있는 씬도 닫힙니다.",
                "진행",
                "취소"
            );
        }

        private static bool ValidateSourceAssets()
        {
            var missing = _requiredAssets
                .Where(p => AssetDatabase.LoadAssetAtPath<GameObject>(p) == null)
                .ToList();
            if (missing.Count == 0)
            {
                return true;
            }

            Debug.LogError(
                "[ValveRoomMission] 다음 원본 에셋이 없어 중단합니다.\n  "
                    + string.Join("\n  ", missing)
            );
            return false;
        }

        private static void WriteReport(ValveRoomReport report)
        {
            try
            {
                EnsureFolder(ReportPath);

                // 보고서 틀은 ValveRoom_A 쪽 ValveRoomReport 를 그대로 쓴다.
                // 그 파일은 고치면 안 되므로, 제목 줄만 여기서 바꿔 쓴다.
                string markdown = report
                    .BuildMarkdown(RoomPrefabPath)
                    .Replace("ValveRoom_A 자동 검증 보고서", "ValveRoom_Mission 자동 검증 보고서")
                    .Replace("Rooms/Build ValveRoom_A", "Rooms/Build ValveRoom_Mission");

                System.IO.File.WriteAllText(
                    ReportPath,
                    markdown,
                    new System.Text.UTF8Encoding(false)
                );
                AssetDatabase.ImportAsset(ReportPath);
            }
            catch (System.Exception error)
            {
                Debug.LogWarning($"[ValveRoomMission] 보고서 저장 실패: {error.Message}");
            }
        }

        // ---------------------------------------------------------------- 머티리얼

        private static Dictionary<string, Material> BuildMaterials()
        {
            var result = new Dictionary<string, Material>();
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null)
            {
                Debug.LogError("[ValveRoomMission] URP/Lit 셰이더를 찾지 못했습니다.");
                return result;
            }

            EnsureFolder(MaterialFolder + "/dummy.mat");
            foreach ((string source, string output) in _pipeMaterialMap)
            {
                var src = AssetDatabase.LoadAssetAtPath<Material>($"{PipeMaterials}/{source}.mat");
                if (src == null)
                {
                    Debug.LogWarning($"[ValveRoomMission] 원본 머티리얼 없음: {source}");
                    continue;
                }

                string outputPath = $"{MaterialFolder}/{output}.mat";
                var dst = AssetDatabase.LoadAssetAtPath<Material>(outputPath);
                bool created = dst == null;
                if (created)
                {
                    dst = new Material(lit);
                }

                dst.shader = lit;
                CopyToUrpLit(src, dst, source);
                if (created)
                {
                    AssetDatabase.CreateAsset(dst, outputPath);
                }
                else
                {
                    EditorUtility.SetDirty(dst);
                }

                result[source] = dst;
            }

            foreach ((string source, string output) in _grimeMap)
            {
                Material grime = CreateGrimeCopy($"{KitMaterials}/{source}.mat", output);
                if (grime != null)
                {
                    result[source] = grime;
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[ValveRoomMission] URP 머티리얼 {result.Count}개 준비 → {MaterialFolder}");
            return result;
        }

        private static void CopyToUrpLit(Material src, Material dst, string sourceName)
        {
            dst.SetFloat("_WorkflowMode", 0f);
            dst.EnableKeyword("_SPECULAR_SETUP");

            CopyColor(src, "_Color", dst, "_BaseColor");
            CopyColor(src, "_Color", dst, "_Color");
            CopyColor(src, "_SpecColor", dst, "_SpecColor");
            CopyTexture(src, "_MainTex", dst, "_BaseMap");
            CopyTexture(src, "_MainTex", dst, "_MainTex");

            if (CopyTexture(src, "_BumpMap", dst, "_BumpMap"))
            {
                dst.EnableKeyword("_NORMALMAP");
            }

            if (CopyTexture(src, "_SpecGlossMap", dst, "_SpecGlossMap"))
            {
                dst.EnableKeyword("_METALLICSPECGLOSSMAP");
                dst.SetFloat("_SmoothnessTextureChannel", 0f);
            }

            if (CopyTexture(src, "_OcclusionMap", dst, "_OcclusionMap"))
            {
                dst.EnableKeyword("_OCCLUSIONMAP");
            }

            if (src.HasProperty("_GlossMapScale"))
            {
                dst.SetFloat("_Smoothness", src.GetFloat("_GlossMapScale"));
            }
            else if (src.HasProperty("_Glossiness"))
            {
                dst.SetFloat("_Smoothness", src.GetFloat("_Glossiness"));
            }

            bool isMission = _missionEmission.ContainsKey(sourceName);

            // 미션 장치는 알베도를 깎지 않는다. 배경(0.68)보다 밝아야 구분된다.
            if (dst.HasProperty("_BaseColor"))
            {
                dst.SetColor("_BaseColor", dst.GetColor("_BaseColor") * (isMission ? 1f : 0.86f));
            }

            if (dst.HasProperty("_Smoothness"))
            {
                float scale = isMission ? 0.85f : 0.72f;
                dst.SetFloat("_Smoothness", dst.GetFloat("_Smoothness") * scale);
            }

            if (isMission && dst.HasProperty("_EmissionColor"))
            {
                dst.SetColor("_EmissionColor", _missionEmission[sourceName]);
                dst.EnableKeyword("_EMISSION");
                dst.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
        }

        private static Material CreateGrimeCopy(string sourcePath, string output)
        {
            var src = AssetDatabase.LoadAssetAtPath<Material>(sourcePath);
            if (src == null)
            {
                Debug.LogWarning($"[ValveRoomMission] 원본 머티리얼 없음: {sourcePath}");
                return null;
            }

            string outputPath = $"{MaterialFolder}/{output}.mat";
            var dst = AssetDatabase.LoadAssetAtPath<Material>(outputPath);
            bool created = dst == null;
            if (created)
            {
                dst = new Material(src);
            }
            else
            {
                dst.shader = src.shader;
                dst.CopyPropertiesFromMaterial(src);
            }

            TintDown(dst, _grimeTint, GrimeSmoothness);
            if (created)
            {
                AssetDatabase.CreateAsset(dst, outputPath);
            }
            else
            {
                EditorUtility.SetDirty(dst);
            }

            return dst;
        }

        private static MoodMaterials BuildEmissiveMaterials()
        {
            var mood = new MoodMaterials
            {
                LampLive = CreateEmissiveCopy(
                    $"{KitMaterials}/{LampMaterialName}.mat",
                    "VRM_Lamp_Live",
                    _lampEmission
                ),
                LampDead = CreateEmissiveCopy(
                    $"{KitMaterials}/{LampMaterialName}.mat",
                    "VRM_Lamp_Dead",
                    Color.black
                ),
                LampEmergency = CreateEmissiveCopy(
                    $"{KitMaterials}/{LampMaterialName}.mat",
                    "VRM_Lamp_Emergency",
                    _emergencyEmission
                ),
                SignEmergency = CreateEmissiveCopy(
                    $"{KitMaterials}/{SignMaterialName}.mat",
                    "VRM_Emergency_Red",
                    _emergencyEmission
                ),
            };
            AssetDatabase.SaveAssets();
            Debug.Log($"[ValveRoomMission] 발광 머티리얼 4개 준비 → {MaterialFolder}");
            return mood;
        }

        private static Material CreateEmissiveCopy(string sourcePath, string output, Color emission)
        {
            var src = AssetDatabase.LoadAssetAtPath<Material>(sourcePath);
            if (src == null)
            {
                Debug.LogWarning($"[ValveRoomMission] 원본 머티리얼 없음: {sourcePath}");
                return null;
            }

            string outputPath = $"{MaterialFolder}/{output}.mat";
            var dst = AssetDatabase.LoadAssetAtPath<Material>(outputPath);
            bool created = dst == null;
            if (created)
            {
                dst = new Material(src);
            }
            else
            {
                dst.shader = src.shader;
                dst.CopyPropertiesFromMaterial(src);
            }

            bool lit = emission.maxColorComponent > 0.001f;
            if (dst.HasProperty("_EmissionColor"))
            {
                dst.SetColor("_EmissionColor", emission);
            }

            if (lit)
            {
                dst.EnableKeyword("_EMISSION");
                dst.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                dst.DisableKeyword("_EMISSION");
                dst.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
                if (dst.HasProperty("_EmissionMap"))
                {
                    dst.SetTexture("_EmissionMap", null);
                }

                TintDown(dst, new Color(0.34f, 0.33f, 0.31f), 0.3f);
            }

            if (created)
            {
                AssetDatabase.CreateAsset(dst, outputPath);
            }
            else
            {
                EditorUtility.SetDirty(dst);
            }

            return dst;
        }

        private static void TintDown(Material material, Color tint, float smoothness)
        {
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", tint);
            }

            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", tint);
            }

            if (material.HasProperty("_Smoothness"))
            {
                material.SetFloat("_Smoothness", smoothness);
            }

            if (material.HasProperty("_SpecColor"))
            {
                material.SetColor("_SpecColor", material.GetColor("_SpecColor") * 0.7f);
            }
        }

        private static bool CopyTexture(Material src, string from, Material dst, string to)
        {
            if (!src.HasProperty(from) || !dst.HasProperty(to))
            {
                return false;
            }

            Texture tex = src.GetTexture(from);
            dst.SetTexture(to, tex);
            return tex != null;
        }

        private static void CopyColor(Material src, string from, Material dst, string to)
        {
            if (src.HasProperty(from) && dst.HasProperty(to))
            {
                dst.SetColor(to, src.GetColor(from));
            }
        }

        // ---------------------------------------------------------------- 방 조립

        private static GameObject BuildRoom(
            Dictionary<string, Material> materials,
            MoodMaterials mood
        )
        {
            var root = new GameObject("ValveRoom_Mission");
            var structure = new GameObject("Structure").transform;
            var props = new GameObject("Props").transform;
            var lights = new GameObject("Lights").transform;
            var points = new GameObject("Points").transform;
            // 미션 담당자가 상호작용 스크립트를 붙일 빈 지점. 생성기는 Structure 와 Points 만
            // 읽으므로 이 그룹은 맵 생성에 전혀 영향을 주지 않는다.
            var interactions = new GameObject("Interactions").transform;
            structure.SetParent(root.transform, false);
            props.SetParent(root.transform, false);
            lights.SetParent(root.transform, false);
            points.SetParent(root.transform, false);
            interactions.SetParent(root.transform, false);

            BuildShell(structure, materials);
            BuildWalls(structure, materials);
            BuildMissionSkid(props, materials);
            BuildWallProps(props, materials, mood);
            BuildCeilingClutter(props, materials);
            BuildFloorClutter(props, materials);
            BuildLights(lights, materials, mood);
            BuildPoints(points);
            BuildInteractionAnchors(interactions);

            Physics.SyncTransforms();
            ResolveClutterClearance(props, points);
            return root;
        }

        private static void BuildShell(Transform structure, Dictionary<string, Material> materials)
        {
            string[] tiles =
            {
                FloorTile1,
                FloorTile3,
                FloorTile2,
                FloorTile4,
                FloorTile1,
                FloorTile3,
            };
            int index = 0;
            for (int x = 0; x < 3; x++)
            {
                for (int z = 0; z < 2; z++)
                {
                    var cell = new Vector3(x * Tile, 0f, z * Tile);
                    GameObject tile = Place(structure, tiles[index % tiles.Length], cell, 0f);
                    tile.name = $"Floor Tile ({x}-{z})";
                    ApplyMaterials(tile, materials);
                    index++;

                    GameObject ceiling = Place(
                        structure,
                        Ceiling,
                        cell + Vector3.up * CeilingHeight,
                        0f
                    );
                    ceiling.name = $"Ceiling Closed ({x}-{z})";
                    ApplyMaterials(ceiling, materials);
                }
            }

            // 기둥은 격자 교차점에. 중앙 설비(6~12, 4~8) 안쪽에 드는 교차점은 비운다.
            foreach (float x in new[] { 0f, 6f, 12f, 18f })
            {
                foreach (float z in new[] { 0f, 6f, 12f })
                {
                    bool insideSkid =
                        x > SkidMinX - 0.1f
                        && x < SkidMaxX + 0.1f
                        && z > SkidMinZ - 0.1f
                        && z < SkidMaxZ + 0.1f;
                    if (insideSkid)
                    {
                        continue;
                    }

                    GameObject pillar = Place(structure, Pillar, new Vector3(x, 0f, z), 0f);
                    pillar.name = $"Pillar ({x}-{z})";
                    ApplyMaterials(pillar, materials);
                }
            }
        }

        private static void BuildWalls(Transform structure, Dictionary<string, Material> materials)
        {
            foreach ((Vector3 pivot, float yaw) in _plainWalls)
            {
                ApplyMaterials(Place(structure, WallPlain, pivot, yaw), materials);
            }

            foreach (DoorSpec door in _doors)
            {
                GameObject wall = Place(structure, WallDoor, door.WallPivot, door.WallYaw);
                wall.name = $"Wall Door ({door.Name})";
                ApplyMaterials(wall, materials);
            }
        }

        private static void BuildPoints(Transform points)
        {
            foreach (DoorSpec door in _doors)
            {
                CreateMarker(points, door.Name, door.Point, door.PointYaw);
            }

            // 밸브 조작면 바로 앞. 세 문 어디서든 접근할 수 있는 남쪽 링 안이다.
            CreateMarker(points, "MissionSpawnPoint_01", new Vector3(9f, 0f, 2.6f), 0f);
            CreateMarker(points, "ItemSpawnPoint_01", new Vector3(1.9f, 0f, 10.2f), 0f);
            CreateMarker(points, "ItemSpawnPoint_02", new Vector3(16.1f, 0f, 1.8f), 0f);
            CreateMarker(points, "MonsterSpawnPoint_01", new Vector3(16.4f, 0f, 10.4f), 225f);
        }

        // 미션 로직은 구현하지 않는다. 상호작용 스크립트를 붙일 자리만 만들어 둔다.
        // 이름은 밸브 휠과 1:1 로 맞춰 두어 어느 밸브의 자리인지 바로 알 수 있게 한다.
        private static void BuildInteractionAnchors(Transform interactions)
        {
            for (int i = 0; i < _valveSpots.Length; i++)
            {
                (string name, Vector3 wheel, Vector3 stand) = _valveSpots[i];
                CreateMarker(interactions, $"{name}_Interact", stand, 0f);
            }

            CreateMarker(interactions, "PressureGauge_01_Read", new Vector3(8.1f, 1.6f, 3.4f), 0f);
            CreateMarker(interactions, "PressureGauge_02_Read", new Vector3(9.9f, 1.6f, 3.4f), 0f);
        }

        private static void CreateMarker(Transform parent, string name, Vector3 position, float yaw)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        }

        // ---------------------------------------------------------------- 중앙 미션 설비

        // 밸브 휠 3개. Wheel 은 휠이 달리는 자리, Stand 는 플레이어가 서는 자리다.
        private static readonly (string Name, Vector3 Wheel, Vector3 Stand)[] _valveSpots =
        {
            ("ValveWheel_01", new Vector3(7.2f, 1.25f, 4.55f), new Vector3(7.2f, 0f, 3.3f)),
            ("ValveWheel_02", new Vector3(9f, 1.25f, 4.55f), new Vector3(9f, 0f, 3.3f)),
            ("ValveWheel_03", new Vector3(10.8f, 1.25f, 4.55f), new Vector3(10.8f, 0f, 3.3f)),
        };

        // 압력계 2개. 플레이어 눈높이(1.6m)에 남쪽을 향해 단다.
        private static readonly (string Name, float X, float Tilt)[] _gaugeSpots =
        {
            ("PressureGauge_01", 8.1f, 0f),
            ("PressureGauge_02", 9.9f, -9f),
        };

        // 지면 충돌체는 x 6~12, z 4~8 안에만 둔다. 동서 6m, 남북 4m 링이 통로로 남는다.
        // 벽까지 뻗는 연결관은 2.8m 위로 지나가므로 통행을 막지 않는다.
        private static void BuildMissionSkid(
            Transform props,
            Dictionary<string, Material> materials
        )
        {
            var skid = new GameObject("MissionSkid").transform;
            skid.SetParent(props, false);

            const float HeaderY = 0.8f; // 밸브가 달리는 주 배관
            const float MidY = 1.9f;
            const float TopY = 2.6f;
            const float SouthZ = 4.55f;
            const float MidZ = 5.4f;
            const float NorthZ = 7.4f;

            // 주 헤더(밸브가 달리는 관)와 상단 리턴관. 길이를 다르게 해 대칭을 깬다.
            PlaceRun(
                skid,
                PipeLong,
                new Vector3(SkidMinX, HeaderY, SouthZ),
                new Vector3(SkidMaxX, HeaderY, SouthZ),
                materials,
                "Pipe_Header"
            );
            PlaceRun(
                skid,
                PipeLong,
                new Vector3(SkidMinX + 0.8f, MidY, MidZ),
                new Vector3(SkidMaxX, MidY, MidZ),
                materials,
                "Pipe_Mid"
            );
            PlaceRun(
                skid,
                PipeLong,
                new Vector3(SkidMinX + 0.4f, TopY, NorthZ),
                new Vector3(SkidMaxX - 0.3f, TopY, NorthZ),
                materials,
                "Pipe_Return"
            );

            // 설비 바닥 테두리를 네 변 모두 닫는다.
            //
            // NavMesh 는 agentHeight 2.0m 보다 높이 뜬 파이프 밑으로는 그냥 지나간다.
            // 리턴관이 y 2.6(하단 2.45m)이라 북쪽이 뚫려 있었고, LinkW 도 z 5.4 에서
            // 끊겨 서쪽 북반부가 열려 있었다. 그래서 설비 한가운데로 걸어 들어갈 수 있었다.
            //
            // 리턴관 높이는 외형상 그대로 두고, 바닥 높이(y 0.8)에 북쪽 하단관을 하나 깔고
            // LinkW 를 북쪽 끝까지 늘려 네 변을 모두 막는다. 설비 안쪽은 고립된 공간이 된다.
            PlaceRun(
                skid,
                PipeMid,
                new Vector3(SkidMaxX - 0.4f, HeaderY, SouthZ),
                new Vector3(SkidMaxX - 0.4f, HeaderY, NorthZ),
                materials,
                "Pipe_LinkE"
            );
            PlaceRun(
                skid,
                PipeMid,
                new Vector3(SkidMinX + 0.4f, HeaderY, SouthZ),
                new Vector3(SkidMinX + 0.4f, HeaderY, NorthZ),
                materials,
                "Pipe_LinkW"
            );
            PlaceRun(
                skid,
                PipeLong,
                new Vector3(SkidMinX + 0.4f, HeaderY, NorthZ),
                new Vector3(SkidMaxX - 0.4f, HeaderY, NorthZ),
                materials,
                "Pipe_HeaderN"
            );
            PlaceRun(
                skid,
                PipeMid,
                new Vector3(SkidMaxX - 0.4f, HeaderY, NorthZ),
                new Vector3(SkidMaxX - 0.4f, 3.4f, NorthZ),
                materials,
                "Pipe_Riser"
            );

            // 설비가 건물에 물려 있는 느낌을 주는 벽 연결관. 머리 위로 지나간다.
            PlaceRun(
                skid,
                PipeMid,
                new Vector3(SkidMaxX - 0.4f, 3.4f, NorthZ),
                new Vector3(SkidMaxX - 0.4f, 3.4f, RoomDepth - 0.4f),
                materials,
                "Pipe_ToWallN"
            );
            PlaceRun(
                skid,
                PipeMid,
                new Vector3(SkidMinX, 2.9f, MidZ),
                new Vector3(0.45f, 2.9f, MidZ),
                materials,
                "Pipe_ToWallW"
            );
            PlaceRun(
                skid,
                PipeMid,
                new Vector3(SkidMaxX, 3.1f, SouthZ),
                new Vector3(RoomWidth - 0.45f, 3.1f, SouthZ),
                materials,
                "Pipe_ToWallE"
            );

            // 90도 코너는 엘보 대신 굵은 이음 토막으로 막는다. PlaceJoint 주석 참고.
            PlaceJoint(
                skid,
                new Vector3(SkidMaxX - 0.4f, HeaderY, NorthZ),
                Vector3.up,
                Vector3.down,
                materials,
                "Pipe_Joint_NE_Low"
            );
            PlaceJoint(
                skid,
                new Vector3(SkidMaxX - 0.4f, 3.4f, NorthZ),
                Vector3.up,
                Vector3.up,
                materials,
                "Pipe_Joint_NE_Top"
            );
            PlaceJoint(
                skid,
                new Vector3(SkidMinX + 0.4f, HeaderY, NorthZ),
                Vector3.forward,
                Vector3.forward,
                materials,
                "Pipe_Joint_NW"
            );
            // 캡 디스크의 면 법선은 로컬 Y 다. yaw 만 주면 디스크가 누운 채로 남아
            // 관을 막지 못한다. 막으려는 관의 축을 넘겨 세운다. 둘 다 X 축 관이다.
            // 헤더 서쪽 끝. 의도한 막음이므로 플랜지 지름으로 키워 종단임을 분명히 한다.
            PlaceCapOn(
                skid,
                new Vector3(SkidMinX, HeaderY, SouthZ),
                Vector3.right,
                WallPlateGirth,
                materials,
                "Pipe_Cap_01"
            );
            // 리턴관 서쪽 끝. 예전에는 여기서 막혀 공중에 끊겨 보였다.
            // 지금은 BuildPipeFittings 가 서쪽 벽까지 이어 주므로, 이 디스크는 막음이 아니라
            // 설비 구간과 벽 구간이 만나는 자리의 플랜지로 쓴다. 그래서 지름을 키운다.
            PlaceCapOn(
                skid,
                new Vector3(SkidMinX + 0.4f, TopY, NorthZ),
                Vector3.right,
                WallPlateGirth,
                materials,
                "Pipe_Cap_02"
            );

            foreach (float x in new[] { 6.8f, 9.4f, 11.5f })
            {
                PlaceCentered(
                    skid,
                    SupportA,
                    new Vector3(x, HeaderY / 2f, SouthZ),
                    0f,
                    materials
                ).name = $"Support_Header_{x:0.0}";
            }

            PlaceCentered(
                skid,
                SupportB,
                new Vector3(7.4f, TopY / 2f, NorthZ),
                0f,
                materials
            ).name = "Support_Return_01";
            PlaceCentered(skid, SupportB, new Vector3(11f, TopY / 2f, NorthZ), 0f, materials).name =
                "Support_Return_02";
            PlaceCentered(
                skid,
                SupportA,
                new Vector3(8.2f, HeaderY / 2f, NorthZ),
                0f,
                materials
            ).name = "Support_HeaderN_01";
            PlaceCentered(
                skid,
                SupportA,
                new Vector3(10.4f, HeaderY / 2f, NorthZ),
                0f,
                materials
            ).name = "Support_HeaderN_02";

            BuildValves(skid, materials);
            BuildPipeFittings(skid, materials);
        }

        // 끊겨 보이던 배관 끝단 13곳을 잇는다. 기존 62개 조각은 그대로 두고 덧붙이기만 한다.
        //
        // 설계 원칙 네 가지.
        //  1. 바닥 높이 신규 조각은 모두 x 6~12, z 4~8 안이거나 그 경계선 위에 둔다.
        //     기존 설비 밀폐 구역을 넘지 않으므로 NavMesh 가 더 깎이지 않는다.
        //  2. 벽까지 가는 조각은 y 2.9 이상이다. agentHeight 2.0m 위라 통행을 막지 않는다.
        //  3. 팩에 T 부품이 없다. 가지관이 주배관에 박힌 자리는 짧은 관(L25)을 굵게 눌러
        //     용접 새들처럼 보이게 한다. 새 에셋을 추가하지 않으려는 선택이다.
        //  4. 기존 조각을 지우거나 옮기지 않는다. 전부 추가뿐이다.
        private static void BuildPipeFittings(
            Transform skid,
            Dictionary<string, Material> materials
        )
        {
            const float HeaderY = 0.8f;
            const float MidY = 1.9f;
            const float SouthZ = 4.55f;
            const float MidZ = 5.4f;
            const float EastTopY = 3.1f;
            const float WestTopY = 2.9f;
            const float NorthTopY = 3.4f;
            const float ReturnY = 2.6f;
            const float NorthZ = 7.4f;
            const float GaugeTopY = 1.6f;
            const float WestX = SkidMinX + 0.4f;
            const float EastX = SkidMaxX - 0.4f;

            // W1. 동쪽 토출 라인.
            // 헤더가 x 12 에서 그냥 끊기고 동쪽 천장관도 같은 x 에서 허공에 시작했다.
            // 둘을 수직관으로 이으면 떠 있던 끝단 두 개가 한 번에 없어진다.
            PlaceRun(
                skid,
                PipeMid,
                new Vector3(SkidMaxX, HeaderY, SouthZ),
                new Vector3(SkidMaxX, EastTopY, SouthZ),
                materials,
                "Pipe_RiserE"
            );
            PlaceJoint(
                skid,
                new Vector3(SkidMaxX, HeaderY, SouthZ),
                Vector3.up,
                Vector3.down,
                materials,
                "Pipe_Joint_SE_Low"
            );
            PlaceJoint(
                skid,
                new Vector3(SkidMaxX, EastTopY, SouthZ),
                Vector3.up,
                Vector3.up,
                materials,
                "Pipe_Joint_SE_Top"
            );

            // W2. 서쪽 수직 트렁크.
            // 중간관과 서쪽 천장관이 양쪽 다 떠 있었다. x 6.4 에 세로 간선을 세워
            // 바닥 루프 -> 중간관 -> 서쪽 천장관을 한 줄로 잇는다.
            PlaceRun(
                skid,
                PipeMid,
                new Vector3(WestX, HeaderY, MidZ),
                new Vector3(WestX, WestTopY, MidZ),
                materials,
                "Pipe_RiserW"
            );
            PlaceJoint(
                skid,
                new Vector3(WestX, WestTopY, MidZ),
                Vector3.up,
                Vector3.up,
                materials,
                "Pipe_Joint_W_Top"
            );
            PlaceRun(
                skid,
                PipeShort,
                new Vector3(WestX, WestTopY, MidZ),
                new Vector3(SkidMinX, WestTopY, MidZ),
                materials,
                "Pipe_LinkTopW"
            );
            PlaceRun(
                skid,
                PipeShort,
                new Vector3(WestX, MidY, MidZ),
                new Vector3(SkidMinX + 0.8f, MidY, MidZ),
                materials,
                "Pipe_MidW"
            );

            // 중간관 동쪽 끝은 블라인드 플랜지로 막는다. 막다른 지선으로 읽힌다.
            PlaceCapOn(
                skid,
                new Vector3(SkidMaxX, MidY, MidZ),
                Vector3.right,
                WallPlateGirth,
                materials,
                "Pipe_CapMidE"
            );

            // W3. T 분기 자리 새들 7곳.
            for (int i = 0; i < _valveSpots.Length; i++)
            {
                Vector3 wheel = _valveSpots[i].Wheel;
                PlaceSleeve(
                    skid,
                    new Vector3(wheel.x, HeaderY, wheel.z),
                    Vector3.right,
                    materials,
                    $"Sleeve_Valve_{i + 1:00}"
                );
            }

            PlaceSleeve(
                skid,
                new Vector3(WestX, HeaderY, SouthZ),
                Vector3.right,
                materials,
                "Sleeve_LinkW"
            );
            PlaceSleeve(
                skid,
                new Vector3(EastX, HeaderY, SouthZ),
                Vector3.right,
                materials,
                "Sleeve_LinkE"
            );
            PlaceSleeve(
                skid,
                new Vector3(WestX, HeaderY, MidZ),
                Vector3.forward,
                materials,
                "Sleeve_RiserW_Base"
            );
            PlaceSleeve(
                skid,
                new Vector3(WestX, MidY, MidZ),
                Vector3.up,
                materials,
                "Sleeve_RiserW_Mid"
            );

            // W4. 벽 관통 마감 3곳.
            // 벽 앞 0.40~0.45m 에서 끊겨 있었다. 벽 안쪽 면까지 늘리고 디스크로 접합부를 가린다.
            // 디스크 두께가 0.10 이라 중심을 0.06 에 둬야 벽 바깥으로 넘어가지 않는다.
            PlaceRun(
                skid,
                PipeShort,
                new Vector3(0.45f, WestTopY, MidZ),
                new Vector3(0f, WestTopY, MidZ),
                materials,
                "Pipe_ToWallW_End"
            );
            PlaceCapOn(
                skid,
                new Vector3(WallInnerInset + PlateHalfThickness, WestTopY, MidZ),
                Vector3.right,
                WallPlateGirth,
                materials,
                "Pipe_WallPlate_W"
            );
            PlaceRun(
                skid,
                PipeShort,
                new Vector3(RoomWidth - 0.45f, EastTopY, SouthZ),
                new Vector3(RoomWidth, EastTopY, SouthZ),
                materials,
                "Pipe_ToWallE_End"
            );
            PlaceCapOn(
                skid,
                new Vector3(RoomWidth - WallInnerInset - PlateHalfThickness, EastTopY, SouthZ),
                Vector3.right,
                WallPlateGirth,
                materials,
                "Pipe_WallPlate_E"
            );
            PlaceRun(
                skid,
                PipeShort,
                new Vector3(EastX, NorthTopY, RoomDepth - 0.4f),
                new Vector3(EastX, NorthTopY, RoomDepth),
                materials,
                "Pipe_ToWallN_End"
            );
            PlaceCapOn(
                skid,
                new Vector3(EastX, NorthTopY, RoomDepth - WallInnerInset - PlateHalfThickness),
                Vector3.forward,
                WallPlateGirth,
                materials,
                "Pipe_WallPlate_N"
            );

            // W5. 상단 리턴관을 서쪽 벽까지 잇는다.
            //
            // 리턴관(y 2.6, z 7.4)은 방에서 가장 눈에 띄는 높은 가로관인데
            // x 6.4 에서 캡으로 막혀 공중에 끊겨 보였다. 벽까지 이으면 설비가
            // 건물 배관에 물려 있는 것처럼 읽힌다. 서벽 z 6~12 구간은 Wall Plain 이라
            // 출입구와 겹치지 않고, y 2.6 은 agentHeight 2.0 위라 통행도 막지 않는다.
            //
            // 서벽 (0.30, 2.60, 8.40) 에 키트 벽배관(Wall Pipes A)이 같은 높이로 붙어 있어
            // 두 배관이 한 계통처럼 보인다.
            PlaceRun(
                skid,
                PipeLong,
                new Vector3(SkidMinX + 0.4f, ReturnY, NorthZ),
                new Vector3(0f, ReturnY, NorthZ),
                materials,
                "Pipe_ReturnW"
            );
            PlaceCapOn(
                skid,
                new Vector3(WallInnerInset + PlateHalfThickness, ReturnY, NorthZ),
                Vector3.right,
                WallPlateGirth,
                materials,
                "Pipe_WallPlate_RW"
            );

            // W6. 압력계 스템 윗끝 2곳을 중간관에 잇는다.
            //
            // 스템은 y 1.6 에서 끝나는데 압력계는 그보다 0.2m 앞(남쪽)에 달려 있다.
            // 그래서 관 입구가 위로 뚫린 채 남아, 설비 앞쪽에서 보면 두 자리가
            // 공중에서 뚝 끊긴 것처럼 보였다. 바운즈가 0.12 겹쳐 검증은 통과했지만
            // 실제로는 압력계가 입구를 가려 주지 못한다.
            //
            // 스템을 중간관 높이(y 1.9)까지 올리고 엘보로 꺾어 중간관에 티로 문다.
            // 압력계는 세로관 면에 붙은 계기로 읽히고, 열린 입구가 사라진다.
            // 새 조각은 전부 설비 안(x 6~12, z 4.55~5.4)이라 통로와 NavMesh 에 영향이 없고,
            // 압력계보다 북쪽(뒤)이라 미션 지점에서 보는 계기 시야도 가리지 않는다.
            for (int i = 0; i < _gaugeSpots.Length; i++)
            {
                float gaugeX = _gaugeSpots[i].X;
                PlaceRun(
                    skid,
                    PipeShort,
                    new Vector3(gaugeX, GaugeTopY, SouthZ),
                    new Vector3(gaugeX, MidY, SouthZ),
                    materials,
                    $"Pipe_GaugeRiser{i + 1:00}"
                );
                PlaceJoint(
                    skid,
                    new Vector3(gaugeX, MidY, SouthZ),
                    Vector3.up,
                    Vector3.up,
                    materials,
                    $"Pipe_Joint_Gauge_{i + 1:00}"
                );
                PlaceRun(
                    skid,
                    PipeMid,
                    new Vector3(gaugeX, MidY, SouthZ),
                    new Vector3(gaugeX, MidY, MidZ),
                    materials,
                    $"Pipe_GaugeLink{i + 1:00}"
                );
                PlaceSleeve(
                    skid,
                    new Vector3(gaugeX, MidY, MidZ),
                    Vector3.right,
                    materials,
                    $"Sleeve_Gauge_{i + 1:00}"
                );
            }

            // W7. 상단 좌·중·우 라인을 천장까지 올린다.
            //
            // 끝점은 전부 막혀 있었지만, 방 높이가 9m 인데 상단 배관이 y 2.6~3.4 라
            // 머리 위로 5m 넘게 빈 공간이 남아 배관이 공중에 떠 있는 것처럼 보였다.
            // 세 라인에서 각각 천장 아랫면까지 입상관을 올려 건물에 물린 것처럼 만든다.
            //
            // 전부 y 2.6 이상에서 시작해 바닥에 닿지 않으므로 NavMesh 와 통행에 영향이 없다.
            // 좌·우는 링 통로 한가운데(x 3, x 15)를 지나지만 통로 폭 6m 를 2.8m 씩 남긴다.
            BuildCeilingRiser(skid, new Vector3(3f, WestTopY, MidZ), materials, "L");
            BuildCeilingRiser(skid, new Vector3(9f, ReturnY, NorthZ), materials, "C");
            BuildCeilingRiser(skid, new Vector3(15f, EastTopY, SouthZ), materials, "R");
        }

        // 가로 배관에서 천장까지 올리는 입상관 한 벌.
        // 분기 자리에는 새들, 천장 아랫면에는 마감 디스크를 둔다.
        private static void BuildCeilingRiser(
            Transform skid,
            Vector3 tap,
            Dictionary<string, Material> materials,
            string tag
        )
        {
            PlaceSleeve(skid, tap, Vector3.right, materials, $"Sleeve_CeilRiser_{tag}");
            PlaceRun(
                skid,
                PipeLong,
                tap,
                new Vector3(tap.x, CeilingUnderY + 0.1f, tap.z),
                materials,
                $"Pipe_CeilRiser{tag}"
            );
            PlaceCapOn(
                skid,
                new Vector3(tap.x, CeilingUnderY - PlateHalfThickness, tap.z),
                Vector3.up,
                WallPlateGirth,
                materials,
                $"Pipe_CeilCap_{tag}"
            );
        }

        // 밸브 휠 3개. 각각 헤더에서 갈라진 짧은 지선으로 이어져 끊겨 보이지 않게 한다.
        private static void BuildValves(Transform skid, Dictionary<string, Material> materials)
        {
            const float HeaderY = 0.8f;
            string[] wheelPrefabs = { ValveWheelA, ValveWheelB, ValveWheelA };

            for (int i = 0; i < _valveSpots.Length; i++)
            {
                (string name, Vector3 wheel, Vector3 _) = _valveSpots[i];

                // 헤더에서 밸브까지 올라가는 지선.
                //
                // 이름을 "ValveWheel_" 로 시작하면 PlaceRun 이 ValveWheel_01_Branch_01 처럼
                // 만들어서 검증기가 이것까지 밸브 휠로 센다. 접두사를 다르게 둔다.
                string branchName = $"ValveBranch_{i + 1:00}";
                PlaceRun(
                    skid,
                    PipeShort,
                    new Vector3(wheel.x, HeaderY, wheel.z),
                    new Vector3(wheel.x, wheel.y + ValveBranchLap, wheel.z),
                    materials,
                    branchName
                );
                Transform branch = skid.Find($"{branchName}_01");
                if (branch != null)
                {
                    Vector3 branchScale = branch.localScale;
                    branch.localScale = new Vector3(
                        branchScale.x * ValveBranchGirth,
                        branchScale.y * ValveBranchGirth,
                        branchScale.z
                    );
                }

                GameObject go = PlaceCentered(skid, wheelPrefabs[i], wheel, 0f, materials);
                go.name = name;
            }

            PlaceCentered(
                skid,
                InlineValve,
                new Vector3(8.1f, HeaderY, 4.55f),
                0f,
                materials
            ).name = "InlineValve_01";
            PlaceCentered(skid, ValveHandle, new Vector3(7.6f, 1.9f, 5.4f), 180f, materials).name =
                "ValveHandle_01";

            // 압력계 2개를 눈높이(1.6m)에 남쪽을 향해 단다. 미션 지점에서 정면으로 보인다.
            //
            // 스템은 헤더관(y 0.8)에서 압력계 높이까지 실제로 이어 올린다.
            // 짧은 조각 하나만 두면 헤더와 압력계 사이에 틈이 보인다.
            // 압력계는 스템보다 0.2m 앞(남쪽)에 둬서 겹쳐 붙은 것처럼 보이게 한다.
            foreach ((string name, float x, float tilt) in _gaugeSpots)
            {
                PlaceRun(
                    skid,
                    PipeShort,
                    new Vector3(x, HeaderY, 4.55f),
                    new Vector3(x, 1.6f, 4.55f),
                    materials,
                    $"{name}_Stem"
                );

                GameObject gauge = PlaceCentered(
                    skid,
                    Manometer,
                    new Vector3(x, 1.6f, 4.35f),
                    180f,
                    materials
                );
                gauge.name = name;
                if (!Mathf.Approximately(tilt, 0f))
                {
                    gauge.transform.Rotate(0f, 0f, tilt, Space.Self);
                }
            }
        }

        // ---------------------------------------------------------------- 벽·천장·바닥 소품

        private static void BuildWallProps(
            Transform props,
            Dictionary<string, Material> materials,
            MoodMaterials mood
        )
        {
            Dress(props, WallPipesA, new Vector3(0.3f, 2.6f, 8.4f), 0f, materials, "Wall Pipes A");
            Dress(
                props,
                WallPipesB,
                new Vector3(17.7f, 3.2f, 3.4f),
                180f,
                materials,
                "Wall Pipes B"
            );
            Dress(
                props,
                WallPipesC,
                new Vector3(17.7f, 2.4f, 11f),
                180f,
                materials,
                "Wall Pipes C"
            );

            Dress(props, Fusebox, new Vector3(13.4f, 1.4f, 0.3f), 0f, materials, "Fusebox 01");
            Dress(props, Fusebox2, new Vector3(15.6f, 1.3f, 0.3f), 0f, materials, "Fusebox 02");

            // 이름이 "Wall" 로 시작하지만 Props 아래라 생성기가 벽으로 오해하지 않는다.
            Dress(
                props,
                WallSupport,
                new Vector3(5.2f, 0f, 0.3f),
                90f,
                materials,
                "Wall Support A"
            );
            Dress(
                props,
                WallSupport,
                new Vector3(17.7f, 0f, 6.4f),
                180f,
                materials,
                "Wall Support B"
            );

            GameObject sign = Dress(
                props,
                ExitSign,
                new Vector3(0.35f, 3.1f, 3f),
                90f,
                materials,
                "Exit Sign"
            );
            ReplaceMaterial(sign, SignMaterialName, mood.SignEmergency);
        }

        private static void BuildCeilingClutter(
            Transform props,
            Dictionary<string, Material> materials
        )
        {
            var ceiling = new GameObject("CeilingClutter").transform;
            ceiling.SetParent(props, false);

            // 기존 MachineRoom_A 와 같은 7.2m 높이. 방들이 이어져 보이게 한다.
            Dress(ceiling, DuctStraight, new Vector3(4f, 7.2f, 1.8f), 0f, materials, "Duct A");
            Dress(ceiling, DuctStraight, new Vector3(10f, 7.2f, 1.8f), 0f, materials, "Duct B");
            Dress(ceiling, DuctStraight, new Vector3(16f, 7.2f, 1.8f), 0f, materials, "Duct C");
            Dress(ceiling, DuctElbow, new Vector3(17.4f, 7.2f, 1.8f), 0f, materials, "Duct Elbow");

            Dress(
                ceiling,
                CeilingSupport,
                new Vector3(3f, CeilingHeight, 0f),
                0f,
                materials,
                "Ceiling Support A"
            );
            Dress(
                ceiling,
                CeilingSupport,
                new Vector3(15f, CeilingHeight, 12f),
                180f,
                materials,
                "Ceiling Support B"
            );

            Dress(ceiling, Sprinkler, new Vector3(4.6f, 8.6f, 10.4f), 0f, materials, "Sprinkler A");
            Dress(ceiling, Sprinkler, new Vector3(14.2f, 8.6f, 4.4f), 0f, materials, "Sprinkler B");
        }

        private static void BuildFloorClutter(
            Transform props,
            Dictionary<string, Material> materials
        )
        {
            var clutter = new GameObject("FloorClutter").transform;
            clutter.SetParent(props, false);

            // 드럼통 실측 바운즈가 약 0.76m 뻗는다. 문에서 넉넉히 떨어뜨려 둔다.
            Dress(clutter, Barrel, new Vector3(2.4f, 0f, 1.1f), 23f, materials, "Barrel A");
            Dress(clutter, Barrel, new Vector3(4.2f, 0f, 1.0f), -37f, materials, "Barrel B");
            Dress(clutter, Pallet, new Vector3(16.6f, 0f, 1.4f), 12f, materials, "Pallet A");
            Dress(clutter, CrateShort, new Vector3(16.4f, 0f, 3.0f), -7f, materials, "Crate A");
            Dress(clutter, GarbageBin, new Vector3(1.4f, 0f, 7.8f), 34f, materials, "Garbage Bin");
        }

        private static GameObject Dress(
            Transform parent,
            string path,
            Vector3 position,
            float yaw,
            Dictionary<string, Material> materials,
            string name
        )
        {
            GameObject go = Place(parent, path, position, yaw);
            go.name = name;
            ApplyMaterials(go, materials);
            return go;
        }

        // ---------------------------------------------------------------- 조명

        private static void BuildLights(
            Transform lights,
            Dictionary<string, Material> materials,
            MoodMaterials mood
        )
        {
            GameObject liveHang = Dress(
                lights,
                HangingLight,
                new Vector3(9f, LightHeight, 5.4f),
                0f,
                materials,
                "Hanging Light (Live)"
            );
            ReplaceMaterial(liveHang, LampMaterialName, mood.LampLive);

            GameObject liveHang2 = Dress(
                lights,
                HangingLight,
                new Vector3(4f, LightHeight, 9.4f),
                0f,
                materials,
                "Hanging Light (Live 2)"
            );
            ReplaceMaterial(liveHang2, LampMaterialName, mood.LampLive);

            GameObject deadHang = Dress(
                lights,
                HangingLight,
                new Vector3(14.6f, LightHeight, 9.6f),
                0f,
                materials,
                "Hanging Light (Dead)"
            );
            ReplaceMaterial(deadHang, LampMaterialName, mood.LampDead);

            GameObject liveWall = Dress(
                lights,
                WallLight,
                new Vector3(0.3f, 4.2f, 9.5f),
                0f,
                materials,
                "Wall Light (Live)"
            );
            ReplaceMaterial(liveWall, LampMaterialName, mood.LampLive);

            GameObject deadWall = Dress(
                lights,
                WallLight,
                new Vector3(17.7f, 4.2f, 2.5f),
                180f,
                materials,
                "Wall Light (Dead)"
            );
            ReplaceMaterial(deadWall, LampMaterialName, mood.LampDead);

            GameObject beacon = Dress(
                lights,
                WallLight,
                new Vector3(17.7f, 4.6f, 10.6f),
                180f,
                materials,
                "Wall Light (Emergency)"
            );
            ReplaceMaterial(beacon, LampMaterialName, mood.LampEmergency);

            // Per Vertex 조명이라 Range 를 좁혀 중앙 설비만 덮게 한다.
            // 벽·바닥 같은 큰 판에는 어차피 거의 들지 않으므로 방은 어두운 채로 남는다.
            CreatePointLight(
                lights,
                "PointLight_Work",
                new Vector3(9f, 4.3f, 5.4f),
                new Color(1f, 0.74f, 0.42f),
                2.8f,
                6.5f,
                true
            );

            // 밸브 조작면 전용 작업등. 반경 4m 라 벽까지 닿지 않는다.
            CreatePointLight(
                lights,
                "PointLight_Valve",
                new Vector3(9f, 1.7f, 3.9f),
                new Color(1f, 0.82f, 0.56f),
                2f,
                4f,
                false
            );

            CreatePointLight(
                lights,
                "PointLight_Dim",
                new Vector3(3.2f, 4.6f, 10f),
                new Color(1f, 0.86f, 0.6f),
                0.8f,
                6f,
                true
            );

            CreateSpot(
                lights,
                "SpotLight_Emergency",
                new Vector3(16.8f, 5.4f, 11f),
                new Vector3(58f, 215f, 0f),
                new Color(1f, 0.21f, 0.13f),
                2.4f,
                10f,
                95f
            );
        }

        private static void CreatePointLight(
            Transform parent,
            string name,
            Vector3 position,
            Color color,
            float intensity,
            float range,
            bool shadows
        )
        {
            Light light = CreateLight(parent, name, position, Vector3.zero);
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        }

        private static void CreateSpot(
            Transform parent,
            string name,
            Vector3 position,
            Vector3 euler,
            Color color,
            float intensity,
            float range,
            float angle
        )
        {
            Light light = CreateLight(parent, name, position, euler);
            light.type = LightType.Spot;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.spotAngle = angle;
            light.innerSpotAngle = angle * 0.35f;
            light.shadows = LightShadows.Soft;
        }

        private static Light CreateLight(
            Transform parent,
            string name,
            Vector3 position,
            Vector3 euler
        )
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(euler);
            Light light = go.AddComponent<Light>();
            light.bounceIntensity = 0f;
            light.shadowStrength = 1f;
            return light;
        }

        // ---------------------------------------------------------------- 배치 도우미

        private static GameObject Place(Transform parent, string path, Vector3 position, float yaw)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return go;
        }

        private static GameObject PlaceCentered(
            Transform parent,
            string path,
            Vector3 center,
            float yaw,
            Dictionary<string, Material> materials
        )
        {
            GameObject go = Place(parent, path, Vector3.zero, yaw);
            ApplyMaterials(go, materials);
            if (TryGetWorldBounds(go, out Bounds bounds))
            {
                go.transform.position += center - bounds.center;
            }
            else
            {
                go.transform.localPosition = center;
            }

            return go;
        }

        // 가지관이 주배관 몸통에 그냥 박혀 보이던 자리에 용접 새들(슬리브)을 덧씌운다.
        // 팩에 T 부품이 없어서, 짧은 관을 주배관보다 굵게 눌러 대신 쓴다.
        private static void PlaceSleeve(
            Transform skid,
            Vector3 center,
            Vector3 hostAxis,
            Dictionary<string, Material> materials,
            string name
        )
        {
            Vector3 half = hostAxis.normalized * (SleeveLength * 0.5f);
            PlaceRun(skid, PipeStub, center - half, center + half, materials, name);

            Transform placed = skid.Find($"{name}_01");
            if (placed == null)
            {
                Debug.LogWarning($"[ValveRoomMission] 슬리브를 만들지 못했습니다: {name}");
                return;
            }

            placed.name = name;

            // PlaceRun 이 관 축(로컬 Z)은 이미 맞췄다. 나머지 두 축만 굵혀 테두리를 만든다.
            Vector3 scale = placed.localScale;
            placed.localScale = new Vector3(scale.x * SleeveGirth, scale.y * SleeveGirth, scale.z);
        }

        // 캡 디스크의 면 법선은 로컬 Y 다. 막으려는 관의 축에 맞춰 세운다.
        //
        // 기존 Pipe_Cap_01/02 도 이 경로로 모았다. 예전에는 yaw 만 줘서 디스크가 누워 있었다.
        // openSide 는 이 코너에서 이어지는 관이 없는 쪽이다.
        // 이음 토막은 코너를 가운데 두고 양쪽으로 뻗어야 두 관의 입구를 다 덮는데,
        // 관이 없는 쪽은 토막 자신의 입구가 드러나므로 그쪽만 디스크로 막는다.
        private static void PlaceJoint(
            Transform skid,
            Vector3 corner,
            Vector3 axis,
            Vector3 openSide,
            Dictionary<string, Material> materials,
            string name
        )
        {
            Vector3 half = axis.normalized * (JointLength * 0.5f);
            PlaceRun(skid, PipeShort, corner - half, corner + half, materials, name);

            Transform placed = skid.Find($"{name}_01");
            if (placed == null)
            {
                Debug.LogWarning($"[ValveRoomMission] 코너 이음을 만들지 못했습니다: {name}");
                return;
            }

            placed.name = name;
            Vector3 scale = placed.localScale;
            placed.localScale = new Vector3(scale.x * JointGirth, scale.y * JointGirth, scale.z);

            Vector3 free = openSide.normalized * (JointLength * 0.5f);
            PlaceCapOn(skid, corner + free, openSide, JointGirth + 0.15f, materials, $"{name}_Cap");
        }

        private static void PlaceCapOn(
            Transform skid,
            Vector3 center,
            Vector3 pipeAxis,
            float girth,
            Dictionary<string, Material> materials,
            string name
        )
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PipeCap);
            if (prefab == null)
            {
                Debug.LogWarning($"[ValveRoomMission] 캡 프리팹을 읽지 못했습니다: {PipeCap}");
                return;
            }

            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, skid);
            go.name = name;
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, pipeAxis.normalized);
            go.transform.localScale = new Vector3(girth, 1f, girth);
            ApplyMaterials(go, materials);

            if (TryGetWorldBounds(go, out Bounds bounds))
            {
                go.transform.position += center - bounds.center;
            }
            else
            {
                go.transform.localPosition = center;
            }
        }

        private static void PlaceRun(
            Transform parent,
            string path,
            Vector3 from,
            Vector3 to,
            Dictionary<string, Material> materials,
            string namePrefix
        )
        {
            Vector3 delta = to - from;
            float total = delta.magnitude;
            if (total < 0.05f)
            {
                return;
            }

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!TryMeasure(prefab, out Vector3 localAxis, out float segment) || segment < 0.05f)
            {
                PlaceCentered(parent, path, (from + to) * 0.5f, 0f, materials).name = namePrefix;
                return;
            }

            Vector3 dir = delta / total;
            int count = Mathf.Max(1, Mathf.RoundToInt(total / segment));
            float step = total / count;
            Quaternion align = Quaternion.FromToRotation(localAxis, dir);

            for (int i = 0; i < count; i++)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                go.name = $"{namePrefix}_{i + 1:00}";
                go.transform.rotation = align;
                ApplyMaterials(go, materials);
                StretchAlong(go, localAxis, step / segment);

                if (TryGetWorldBounds(go, out Bounds bounds))
                {
                    go.transform.position += from + dir * (step * (i + 0.5f)) - bounds.center;
                }
                else
                {
                    go.transform.position = from + dir * (step * (i + 0.5f));
                }
            }
        }

        private static void StretchAlong(GameObject go, Vector3 localAxis, float factor)
        {
            if (Mathf.Abs(factor - 1f) < 0.01f)
            {
                return;
            }

            Vector3 scale = go.transform.localScale;
            if (localAxis == Vector3.right)
            {
                scale.x *= factor;
            }
            else if (localAxis == Vector3.up)
            {
                scale.y *= factor;
            }
            else
            {
                scale.z *= factor;
            }

            go.transform.localScale = scale;
        }

        private static bool TryMeasure(GameObject prefab, out Vector3 axis, out float length)
        {
            axis = Vector3.forward;
            length = 0f;
            if (prefab == null)
            {
                return false;
            }

            var temp = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            temp.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            bool ok = TryGetWorldBounds(temp, out Bounds bounds);
            Vector3 size = bounds.size;
            Object.DestroyImmediate(temp);
            if (!ok)
            {
                return false;
            }

            if (size.x >= size.y && size.x >= size.z)
            {
                axis = Vector3.right;
                length = size.x;
            }
            else if (size.y >= size.z)
            {
                axis = Vector3.up;
                length = size.y;
            }
            else
            {
                axis = Vector3.forward;
                length = size.z;
            }

            return true;
        }

        private static bool TryGetWorldBounds(GameObject go, out Bounds bounds)
        {
            bounds = new Bounds(go.transform.position, Vector3.zero);
            bool first = true;
            foreach (Renderer renderer in go.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is ParticleSystemRenderer)
                {
                    continue;
                }

                if (first)
                {
                    bounds = renderer.bounds;
                    first = false;
                }
                else
                {
                    bounds.Encapsulate(renderer.bounds);
                }
            }

            return !first;
        }

        private static void ApplyMaterials(GameObject go, Dictionary<string, Material> materials)
        {
            foreach (Renderer renderer in go.GetComponentsInChildren<Renderer>(true))
            {
                Material[] shared = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < shared.Length; i++)
                {
                    if (shared[i] == null)
                    {
                        continue;
                    }

                    if (materials.TryGetValue(shared[i].name, out Material replacement))
                    {
                        shared[i] = replacement;
                        changed = true;
                    }
                }

                if (changed)
                {
                    renderer.sharedMaterials = shared;
                }
            }
        }

        private static void ReplaceMaterial(GameObject go, string sourceName, Material replacement)
        {
            if (go == null || replacement == null)
            {
                return;
            }

            foreach (Renderer renderer in go.GetComponentsInChildren<Renderer>(true))
            {
                Material[] shared = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < shared.Length; i++)
                {
                    if (shared[i] != null && shared[i].name == sourceName)
                    {
                        shared[i] = replacement;
                        changed = true;
                    }
                }

                if (changed)
                {
                    renderer.sharedMaterials = shared;
                }
            }
        }

        // ---------------------------------------------------------------- 소품 간섭 자동 해소

        private static void ResolveClutterClearance(Transform props, Transform points)
        {
            Transform clutter = props.Find("FloorClutter");
            if (clutter == null)
            {
                return;
            }

            List<Transform> items = clutter.Cast<Transform>().ToList();
            List<Transform> doors = points
                .Cast<Transform>()
                .Where(t => t.name.StartsWith("DoorPoint"))
                .ToList();
            if (items.Count == 0 || doors.Count == 0)
            {
                return;
            }

            var start = items.ToDictionary(t => t, t => t.position);
            for (int round = 0; round < 6; round++)
            {
                bool moved = SeparateProps(items);
                moved |= PushOutOfDoorZones(items, doors);
                if (!moved)
                {
                    break;
                }
            }

            foreach (Transform prop in items)
            {
                float distance = Vector3.Distance(start[prop], prop.position);
                if (distance > 0.01f)
                {
                    Debug.Log(
                        $"[ValveRoomMission] {prop.name} 을 {distance:0.00}m 옮겨 간섭을 풀었습니다."
                    );
                }
            }
        }

        private static bool SeparateProps(List<Transform> items)
        {
            bool moved = false;
            for (int i = 0; i < items.Count; i++)
            {
                if (!TryGetWorldBounds(items[i].gameObject, out Bounds a))
                {
                    continue;
                }

                for (int j = i + 1; j < items.Count; j++)
                {
                    if (!TryGetWorldBounds(items[j].gameObject, out Bounds b))
                    {
                        continue;
                    }

                    float gapX = (a.extents.x + b.extents.x) - Mathf.Abs(a.center.x - b.center.x);
                    float gapZ = (a.extents.z + b.extents.z) - Mathf.Abs(a.center.z - b.center.z);
                    if (gapX <= 0.02f || gapZ <= 0.02f)
                    {
                        continue;
                    }

                    Vector3 delta = new Vector3(
                        a.center.x - b.center.x,
                        0f,
                        a.center.z - b.center.z
                    );
                    if (delta.sqrMagnitude < 0.0001f)
                    {
                        delta = Vector3.right;
                    }

                    float push = (Mathf.Min(gapX, gapZ) * 0.5f) + 0.05f;
                    items[i].position = ClampToRing(items[i].position + delta.normalized * push);
                    items[j].position = ClampToRing(items[j].position - delta.normalized * push);
                    Physics.SyncTransforms();
                    moved = true;
                    if (!TryGetWorldBounds(items[i].gameObject, out a))
                    {
                        break;
                    }
                }
            }

            return moved;
        }

        private static bool PushOutOfDoorZones(List<Transform> items, List<Transform> doors)
        {
            bool moved = false;
            foreach (Transform prop in items)
            {
                for (int pass = 0; pass < 6; pass++)
                {
                    if (!TryGetWorldBounds(prop.gameObject, out Bounds bounds))
                    {
                        break;
                    }

                    if (bounds.min.y > 2.2f)
                    {
                        break;
                    }

                    Transform worst = null;
                    float worstGap = float.MaxValue;
                    foreach (Transform door in doors)
                    {
                        Vector3 d = door.position;
                        Vector3 near = bounds.ClosestPoint(d);
                        float planar = new Vector2(near.x - d.x, near.z - d.z).magnitude;
                        if (planar < worstGap)
                        {
                            worstGap = planar;
                            worst = door;
                        }
                    }

                    if (worst == null || worstGap >= DoorClearRadius + 0.15f)
                    {
                        break;
                    }

                    Vector3 away = new Vector3(
                        bounds.center.x - worst.position.x,
                        0f,
                        bounds.center.z - worst.position.z
                    );
                    if (away.sqrMagnitude < 0.0001f)
                    {
                        away = Vector3.forward;
                    }

                    prop.position = ClampToRing(
                        prop.position + away.normalized * (DoorClearRadius + 0.2f - worstGap)
                    );
                    Physics.SyncTransforms();
                    moved = true;
                }
            }

            return moved;
        }

        private static Vector3 ClampToRing(Vector3 position)
        {
            const float Margin = 0.6f;
            position.x = Mathf.Clamp(position.x, Margin, RoomWidth - Margin);
            position.z = Mathf.Clamp(position.z, Margin, RoomDepth - Margin);

            bool insideSkid =
                position.x > SkidMinX
                && position.x < SkidMaxX
                && position.z > SkidMinZ
                && position.z < SkidMaxZ;
            if (!insideSkid)
            {
                return position;
            }

            float left = position.x - SkidMinX;
            float right = SkidMaxX - position.x;
            float back = position.z - SkidMinZ;
            float front = SkidMaxZ - position.z;
            float min = Mathf.Min(Mathf.Min(left, right), Mathf.Min(back, front));
            if (Mathf.Approximately(min, left))
            {
                position.x = SkidMinX - Margin;
            }
            else if (Mathf.Approximately(min, right))
            {
                position.x = SkidMaxX + Margin;
            }
            else if (Mathf.Approximately(min, back))
            {
                position.z = SkidMinZ - Margin;
            }
            else
            {
                position.z = SkidMaxZ + Margin;
            }

            return position;
        }

        // ---------------------------------------------------------------- 테스트 씬

        private static GameObject BuildTestScene(Scene scene, GameObject roomPrefab)
        {
            foreach (GameObject existing in scene.GetRootGameObjects())
            {
                Object.DestroyImmediate(existing);
            }

            // 부모를 원점에 둬야 방의 로컬 좌표와 월드 좌표가 같아진다.
            var navRoot = new GameObject("SandboxNavMesh");
            navRoot.transform.position = Vector3.zero;
            navRoot.AddComponent<MonsterSandboxNavMesh>();

            var room = (GameObject)PrefabUtility.InstantiatePrefab(roomPrefab);
            room.transform.SetParent(navRoot.transform, false);
            room.transform.localPosition = Vector3.zero;
            room.transform.localRotation = Quaternion.identity;

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = _sceneAmbient;
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.fog = false;
            RenderSettings.reflectionIntensity = SceneReflectionIntensity;

            var lightObject = new GameObject("Directional Light");
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = SunIntensity;
            light.color = _sunColor;
            light.shadows = LightShadows.Soft;
            lightObject.transform.rotation = Quaternion.Euler(50f, 210f, 0f);

            Physics.SyncTransforms();
            PlaceTestCamera(room);
            EnsureFolder(ScenePath);
            RemoveDuplicateRooms(scene, room);
            return room;
        }

        // 벽 10장과 천장 6장이 모두 닫혀 있어 바깥에 두면 외벽만 보인다.
        // 링 위 후보를 순서대로 보고 막히지 않은 첫 자리를 쓴다.
        private static void PlaceTestCamera(GameObject room)
        {
            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 70f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 120f;

            // 밸브 조작면 위쪽을 본다. 밸브 휠 3개와 압력계 2개가 한 화면에 들어온다.
            Vector3 target = room.transform.TransformPoint(new Vector3(9f, 2.6f, 5.0f));

            Vector3 chosen = Vector3.zero;
            string chosenName = null;
            foreach ((string name, Vector3 local) in _cameraSpots)
            {
                Vector3 world = room.transform.TransformPoint(local);
                if (Physics.CheckSphere(world, CameraClearRadius))
                {
                    continue;
                }

                chosen = world;
                chosenName = name;
                break;
            }

            if (chosenName == null)
            {
                chosen = room.transform.TransformPoint(new Vector3(9f, 6.5f, 6f));
                chosenName = "대체(방 중앙 위)";
                Debug.LogWarning(
                    "[ValveRoomMission] 링 위 카메라 후보가 모두 막혀 방 중앙 위로 올렸습니다."
                );
            }

            cameraObject.transform.SetPositionAndRotation(
                chosen,
                Quaternion.LookRotation(target - chosen, Vector3.up)
            );
            Debug.Log(
                $"[ValveRoomMission] 테스트 카메라: {chosenName} 월드 {chosen:F2} → 미션 설비"
            );
        }

        private static void RemoveDuplicateRooms(Scene scene, GameObject keep)
        {
            var extras = new List<GameObject>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                {
                    GameObject go = child.gameObject;
                    if (go == keep || !go.name.StartsWith("ValveRoom_Mission"))
                    {
                        continue;
                    }

                    if (PrefabUtility.GetNearestPrefabInstanceRoot(go) == go)
                    {
                        extras.Add(go);
                    }
                }
            }

            foreach (GameObject extra in extras)
            {
                Debug.LogWarning($"[ValveRoomMission] 중복 인스턴스 제거: {extra.name}");
                Object.DestroyImmediate(extra);
            }
        }

        private static void EnsureFolder(string assetPath)
        {
            string folder = System.IO.Path.GetDirectoryName(assetPath).Replace('\\', '/');
            if (AssetDatabase.IsValidFolder(folder))
            {
                return;
            }

            string[] parts = folder.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }

                current = next;
            }
        }
    }
}
