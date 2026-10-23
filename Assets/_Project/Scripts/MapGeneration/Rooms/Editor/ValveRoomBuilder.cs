using System.Collections.Generic;
using System.Linq;
using FactoryEscape.Monster;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FactoryEscape.MapGeneration.Rooms.Editor
{
    // ValveRoom_A(산업용 밸브실) 전용 생성 도구.
    //
    // 기존 프리팹과 씬을 건드리지 않고, 메뉴 한 번으로 방을 처음부터 다시 만든다.
    // GUID는 AssetDatabase로 읽어 오고 YAML을 직접 쓰지 않는다.
    //
    // 좌표 규칙은 TempMapGenerator.LoadTemplates / Build 에서 그대로 가져왔다.
    //   - Floor Tile* 은 Structure 직계 자식, y = 0
    //   - 방 크기 = round(maxX / 6) + 1 칸 → 원점은 반드시 (0,0,0)
    //   - DoorPoint 는 방 경계면 위 6m 벽의 정중앙, forward 는 방 바깥쪽
    //   - Wall Door* 는 Structure 직계 자식이고
    //     wall.position + wall.rotation * (0,0,3) 이 DoorPoint 와 같아야 한다
    //   - Structure 직계 자식 중 이름이 "Wall" 로 시작하면 전부 벽으로 취급된다.
    //     그래서 Wall Light 같은 소품은 Props 아래에 둔다.
    public static class ValveRoomBuilder
    {
        private const string RoomPrefabPath = "Assets/_Project/Prefabs/Rooms/ValveRoom_A.prefab";
        private const string ScenePath = "Assets/_Project/Scenes/Sandbox/ValveRoomTest.unity";
        private const string MaterialFolder = "Assets/_Project/Art/Materials/ValveRoom";
        private const string ReportPath = "Assets/_Project/Prefabs/Rooms/ValveRoom_A.Report.md";

        private const string Kit = "Assets/ThirdParty/SciFiWarehouseKit/Prefabs";
        private const string Pipe = "Assets/3D Models/Props/Industrial/Pipeline/Update_1.03";
        private const string PipePrefabs = Pipe + "/Prefabs";
        private const string PipeMaterials = Pipe + "/Mesh/Materials";
        private const string KitMaterials = "Assets/ThirdParty/SciFiWarehouseKit/Art/Materials";

        // TempMapGenerator 와 같은 값이어야 한다. 한쪽이 바뀌면 여기도 바꾼다.
        private const float Tile = 6f;
        private const float WallHalf = Tile / 2f;

        private const float RoomSize = 12f; // 2 x 2 칸
        private const float CeilingHeight = 9f;
        private const float LightHeight = 8.8f;

        // 문 앞은 비워 둔다. 생성기의 닫힌 문 교체와 환풍구 ClearanceCheck(1 x 2 x 1.5)가 모두 통과해야 한다.
        private const float DoorClearRadius = 1.6f;

        // 중앙 설비가 차지하는 사각형. 바깥 링이 통로가 된다.
        private const float SkidMin = 4f;
        private const float SkidMax = 8f;

        private const string FloorTile = Kit + "/Structures/Floor/Floor Tile 01.prefab";
        private const string WallPlain = Kit + "/Structures/Walls/Wall Plain.prefab";
        private const string WallDoor = Kit + "/Structures/Walls/Wall Door.prefab";
        private const string Ceiling = Kit + "/Structures/Ceiling/Ceiling Closed.prefab";
        private const string Pillar = Kit + "/Structures/Pillars and Beams/Pillar.prefab";
        private const string HangingLight = Kit + "/Props/Misc Props/Hanging Light.prefab";
        private const string WallLight = Kit + "/Props/Misc Props/Wall Light.prefab";
        private const string Fusebox = Kit + "/Structures/Structure Props/Fusebox 01.prefab";
        private const string WallPipesA = Kit + "/Structures/Structure Props/Pipes 01.prefab";
        private const string WallPipesB = Kit + "/Structures/Structure Props/Pipes 03.prefab";
        private const string WallPipesC = Kit + "/Structures/Structure Props/Pipes 02.prefab";
        private const string Fusebox2 = Kit + "/Structures/Structure Props/Fusebox 02.prefab";
        private const string ExitSign = Kit + "/Structures/Structure Props/Exit Sign.prefab";
        private const string Sprinkler = Kit + "/Structures/Structure Props/Sprinkler 01.prefab";
        private const string CeilingSupport =
            Kit + "/Structures/Pillars and Beams/Ceiling Support.prefab";
        private const string WallSupport =
            Kit + "/Structures/Pillars and Beams/Wall Support.prefab";
        private const string DuctStraight = Kit + "/Props/Ducts/Duct Straight.prefab";
        private const string DuctElbow = Kit + "/Props/Ducts/Duct Elbow 01.prefab";
        private const string Barrel = Kit + "/Props/Crates Barrels Pallets/Barrel.prefab";
        private const string Pallet = Kit + "/Props/Crates Barrels Pallets/Pallet.prefab";
        private const string CrateShort = Kit + "/Props/Crates Barrels Pallets/Crate Short.prefab";
        private const string GarbageBin = Kit + "/Props/Misc Props/Garbage Bin.prefab";
        private const string FloorTile2 = Kit + "/Structures/Floor/Floor Tile 02.prefab";
        private const string FloorTile3 = Kit + "/Structures/Floor/Floor Tile 03.prefab";
        private const string FloorTile4 = Kit + "/Structures/Floor/Floor Tile 04.prefab";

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
        private const string PipeElbow = PipePrefabs + "/Medium/M_Pipe_Corner90_Yellow_13.prefab";
        private const string PipeCap = PipePrefabs + "/Medium/M_Cap_Yellow_01.prefab";
        private const string SupportA = PipePrefabs + "/Medium/M_Support_01.prefab";
        private const string SupportB = PipePrefabs + "/Medium/M_Support_02.prefab";

        // 원본 머티리얼(Built-in Standard Specular) → 신규 URP 사본.
        // 원본은 읽기만 하고 절대 수정하지 않는다.
        private static readonly (string Source, string Output)[] _materialMap =
        {
            ("Valve_Yellow_01", "VR_Valve_Yellow_01"),
            ("Valve_Yellow_02", "VR_Valve_Yellow_02"),
            ("PipeValve_Yellow_01", "VR_PipeValve_Yellow_01"),
            ("Pipe_0_Yellow", "VR_Pipe_Yellow"),
            ("Cap_0_Yellow", "VR_Cap_Yellow"),
            ("Bolt_Yellow", "VR_Bolt_Yellow"),
            ("Support_01", "VR_Support_01"),
            ("Support_02", "VR_Support_02"),
            ("Manometr", "VR_Manometr"),
        };

        private static readonly string[] _requiredAssets =
        {
            FloorTile,
            WallPlain,
            WallDoor,
            Ceiling,
            Pillar,
            HangingLight,
            WallLight,
            Fusebox,
            WallPipesA,
            WallPipesB,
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
            WallPipesC,
            Fusebox2,
            ExitSign,
            Sprinkler,
            CeilingSupport,
            WallSupport,
            DuctStraight,
            DuctElbow,
            Barrel,
            Pallet,
            CrateShort,
            GarbageBin,
            FloorTile2,
            FloorTile3,
            FloorTile4,
        };

        // SciFi Warehouse Kit 머티리얼은 다른 방도 함께 쓴다. 원본을 건드리지 않고
        // 어둡게 깎은 사본을 만들어 이 방 인스턴스에만 덮어쓴다.
        private static readonly (string Source, string Output)[] _grimeMap =
        {
            ("Walls", "VR_Walls_Grime"),
            ("Floor Tile Mat", "VR_Floor_Grime"),
            ("Ceiling Mat", "VR_Ceiling_Grime"),
            ("Ducts Pillars Mat", "VR_Pillar_Grime"),
            ("Structure Props Mat", "VR_StructureProps_Grime"),
            ("Structure Mat", "VR_Structure_Grime"),
        };

        // 낡은 금속 공장 톤.
        //
        // 주의: 이 프로젝트의 URP 설정은 Additional Lights 가 Per Vertex 라
        // Point/Spot 빛이 큰 판(6x6m 바닥·벽)에서는 거의 보이지 않는다. 실내 밝기는
        // 사실상 "알베도 x 환경광"으로 정해지므로, 알베도를 과하게 깎으면 음침한 게
        // 아니라 그냥 까맣게 뭉개진다. 분위기는 알베도가 아니라 발광 대비로 만든다.
        private static readonly Color _grimeTint = new Color(0.68f, 0.67f, 0.64f);
        private const float GrimeSmoothness = 0.35f;

        // 미션 장치(밸브 휠·인라인 밸브·압력계)는 배경에서 떠 보여야 한다.
        //
        // 이 파이프라인에서 화면 밝기는 사실상 "알베도 x 환경광 + 발광"이다.
        // 그래서 장치 쪽은 알베도를 깎지 않고, 아주 약한 자체 발광을 더해 검은 배경에서
        // 윤곽이 살아나게 한다. 값이 1 미만이라 전구처럼 빛나지는 않는다.
        // 발광은 주변을 비추지 않으므로, 바닥을 밝히는 일은 PointLight_Valve 가 맡는다.
        private static readonly Dictionary<string, Color> _missionEmission = new Dictionary<
            string,
            Color
        >
        {
            { "Valve_Yellow_01", new Color(0.34f, 0.24f, 0.08f) },
            { "Valve_Yellow_02", new Color(0.34f, 0.24f, 0.08f) },
            { "PipeValve_Yellow_01", new Color(0.30f, 0.21f, 0.07f) },
            { "Manometr", new Color(0.38f, 0.37f, 0.32f) },
        };

        // 발광 머티리얼. Emission 은 표면 셰이딩이라 Additional Lights 설정과 무관하게
        // Per Pixel 로 그려진다. 지금 파이프라인에서 확실히 작동하는 유일한 수단이다.
        // 단, 발광은 주변을 실제로 비추지 않는다. 바닥을 비추는 역할은 Point Light 몫이고,
        // 그쪽은 URP 설정이 Per Pixel 로 바뀌기 전까지는 효과가 약하다.
        private const string LampMaterialName = "Light Mat";
        private const string SignMaterialName = "Sign Red";
        private static readonly Color _lampEmission = new Color(3f, 2.16f, 1.14f, 1f);
        private static readonly Color _emergencyEmission = new Color(4f, 0.72f, 0.4f, 1f);

        // 테스트 카메라 후보. 전부 방 로컬 좌표이고, 중앙 설비(4~8) 바깥 링 위에 있다.
        // 눈높이 1.7m 는 플레이어 시점과 같아서 실제 플레이에서 보이는 모습에 가깝다.
        // 앞에 있는 것부터 써 보고, 소품에 박히면 다음 후보로 넘어간다.
        private static readonly (string Name, Vector3 Local)[] _cameraSpots =
        {
            ("남서 구석", new Vector3(1.5f, 1.7f, 2.9f)),
            ("남쪽 링", new Vector3(6f, 1.7f, 1.5f)),
            ("남동 구석", new Vector3(10.3f, 1.7f, 1.5f)),
            ("서쪽 링", new Vector3(1.5f, 1.7f, 6f)),
            ("북서 구석", new Vector3(1.6f, 1.7f, 10.2f)),
            ("북쪽 링", new Vector3(6f, 1.7f, 10.4f)),
            ("동쪽 링", new Vector3(10.4f, 1.7f, 6f)),
        };

        // 카메라가 이 반경 안에 콜라이더를 물면 그 자리는 버린다.
        private const float CameraClearRadius = 0.45f;

        // 테스트 씬은 ProcGenTest 와 같은 값을 쓴다. 그래야 여기서 본 것이
        // 실제 맵에서 보이는 것과 같아진다.
        private static readonly Color _sceneAmbient = new Color(0.04f, 0.045f, 0.05f);
        private static readonly Color _sunColor = new Color(1f, 0.96f, 0.88f);
        private const float SunIntensity = 1.2f;
        private const float SceneReflectionIntensity = 0.25f;

        private sealed class MoodMaterials
        {
            public Material LampLive;
            public Material LampDead;
            public Material LampEmergency;
            public Material SignEmergency;
        }

        // 문 3개. 서·북·동 서로 다른 벽에 두어 막다른 길을 없앤다.
        // WallPivot/WallYaw 는 wall.position + rotation * (0,0,3) 이 Point 와 같도록 계산한 값이다.
        private static readonly DoorSpec[] _doors =
        {
            new DoorSpec(
                "DoorPoint_01",
                new Vector3(0f, 0f, 3f),
                -90f,
                new Vector3(0f, 0f, 0f),
                0f
            ),
            new DoorSpec(
                "DoorPoint_02",
                new Vector3(3f, 0f, 12f),
                0f,
                new Vector3(0f, 0f, 12f),
                90f
            ),
            new DoorSpec(
                "DoorPoint_03",
                new Vector3(12f, 0f, 9f),
                90f,
                new Vector3(12f, 0f, 6f),
                0f
            ),
        };

        // 문이 없는 벽 5장.
        private static readonly (Vector3 Pivot, float Yaw)[] _plainWalls =
        {
            (new Vector3(0f, 0f, 6f), 0f),
            (new Vector3(12f, 0f, 0f), 0f),
            (new Vector3(0f, 0f, 0f), 90f),
            (new Vector3(6f, 0f, 0f), 90f),
            (new Vector3(6f, 0f, 12f), 90f),
        };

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

        // 메뉴 한 번으로 프리팹·머티리얼·테스트 씬을 다시 만들고 자동 검증까지 돌린다.
        // 몇 번을 눌러도 결과가 같아야 한다(덮어쓰기, 중복 생성 없음).
        [MenuItem("Tools/PHONE BOOTH/Rooms/Build ValveRoom_A")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                Debug.LogWarning("[ValveRoom] 열려 있는 씬을 저장하지 않아 중단했습니다.");
                return;
            }

            if (!ConfirmOverwrite())
            {
                Debug.Log("[ValveRoom] 사용자가 취소했습니다. 아무것도 바꾸지 않았습니다.");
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

                // 프리팹을 만들려면 열려 있는 씬이 필요하다. 빈 씬을 열고 거기서 조립한다.
                Scene scene = EditorSceneManager.NewScene(
                    NewSceneSetup.EmptyScene,
                    NewSceneMode.Single
                );

                GameObject root = BuildRoom(materials, mood);
                ValidateRoom(root);

                EnsureFolder(RoomPrefabPath);
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, RoomPrefabPath);
                Object.DestroyImmediate(root);

                if (saved == null)
                {
                    Debug.LogError(
                        $"[ValveRoom] 프리팹 저장 실패: {RoomPrefabPath}\n"
                            + "복구: 해당 경로가 읽기 전용인지, Unity 가 다른 작업 중인지 확인하세요."
                    );
                    return;
                }

                GameObject instance = BuildTestScene(scene, saved);
                ValveRoomReport report = ValveRoomValidator.Validate(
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
                    $"[ValveRoom] 완료. 프리팹 {RoomPrefabPath}\n"
                        + $"  씬 {ScenePath}\n"
                        + $"  보고서 {ReportPath}\n"
                        + $"  PASS {report.PassCount} / FAIL {report.FailCount} / "
                        + $"NOT TESTED {report.SkipCount}"
                );
            }
            catch (System.Exception error)
            {
                Debug.LogError(
                    $"[ValveRoom] 생성 중 오류로 중단했습니다: {error.GetType().Name} {error.Message}\n"
                        + "복구 방법\n"
                        + "  1. 지금 열려 있는 빈 씬은 저장하지 말고 버리세요.\n"
                        + $"  2. {RoomPrefabPath} 와 {ScenePath} 는 아직 Git 에 없는 신규 파일입니다.\n"
                        + "     지우고 메뉴를 다시 실행하면 처음부터 다시 만듭니다.\n"
                        + $"  3. 머티리얼은 {MaterialFolder} 폴더를 통째로 지우면 다시 만들어집니다.\n"
                        + $"  4. 그래도 안 되면 원본 에셋 경로를 확인하세요.\n{error.StackTrace}"
                );
            }
        }

        // 프리팹만 다시 만들지 않고, 이미 있는 결과물만 검사하고 싶을 때 쓴다.
        [MenuItem("Tools/PHONE BOOTH/Rooms/Validate ValveRoom_A")]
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
                    $"[ValveRoom] 프리팹이 없습니다: {RoomPrefabPath}\n"
                        + "먼저 Tools/PHONE BOOTH/Rooms/Build ValveRoom_A 를 실행하세요."
                );
                return;
            }

            ProtectedSnapshot snapshot = ProtectedSnapshot.Capture();
            Scene scene = EditorSceneManager.NewScene(
                NewSceneSetup.EmptyScene,
                NewSceneMode.Single
            );
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            ValveRoomReport report = ValveRoomValidator.Validate(
                instance,
                RoomPrefabPath,
                snapshot
            );
            report.PrintToConsole();
            WriteReport(report);

            // 검사용 임시 씬은 저장하지 않는다. 바로 테스트 씬을 다시 연다.
            if (System.IO.File.Exists(ScenePath))
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            else
            {
                Object.DestroyImmediate(instance);
            }

            Debug.Log(
                $"[ValveRoom] 검증만 수행했습니다. 보고서 {ReportPath} — "
                    + $"PASS {report.PassCount} / FAIL {report.FailCount} / "
                    + $"NOT TESTED {report.SkipCount}"
            );
        }

        // 무엇이 덮어써지는지 먼저 보여 준다. 수동으로 고쳐 둔 값이 있으면 여기서 멈출 수 있다.
        private static bool ConfirmOverwrite()
        {
            var lines = new List<string>();
            foreach (string path in new[] { RoomPrefabPath, ScenePath, ReportPath })
            {
                lines.Add($"{(System.IO.File.Exists(path) ? "덮어씀" : "새로 만듦")}  {path}");
            }

            int materialCount = AssetDatabase.IsValidFolder(MaterialFolder)
                ? AssetDatabase.FindAssets("t:Material", new[] { MaterialFolder }).Length
                : 0;
            lines.Add($"덮어씀  {MaterialFolder}/*.mat  (현재 {materialCount}개 → 19개)");

            return EditorUtility.DisplayDialog(
                "ValveRoom_A 다시 만들기",
                "아래 파일을 다시 만듭니다. Inspector 에서 손으로 고친 값은 모두 사라집니다.\n\n"
                    + string.Join("\n", lines)
                    + "\n\n열려 있는 씬도 닫힙니다(저장 여부는 방금 물었습니다).",
                "진행",
                "취소"
            );
        }

        private static void WriteReport(ValveRoomReport report)
        {
            try
            {
                EnsureFolder(ReportPath);
                System.IO.File.WriteAllText(
                    ReportPath,
                    report.BuildMarkdown(RoomPrefabPath),
                    new System.Text.UTF8Encoding(false)
                );
                AssetDatabase.ImportAsset(ReportPath);
            }
            catch (System.Exception error)
            {
                Debug.LogWarning($"[ValveRoom] 보고서 저장 실패: {error.Message}");
            }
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
                "[ValveRoom] 다음 원본 에셋이 없어 중단합니다. 에셋을 임포트했는지 확인하세요.\n  "
                    + string.Join("\n  ", missing)
            );
            return false;
        }

        // ---------------------------------------------------------------- 머티리얼

        // 원본은 Built-in "Standard (Specular setup)" 이다. URP/Lit 로 옮기되
        // Metallic 이 아니라 Specular 워크플로를 그대로 유지해야 금속 질감이 바뀌지 않는다.
        private static Dictionary<string, Material> BuildMaterials()
        {
            var result = new Dictionary<string, Material>();
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null)
            {
                Debug.LogError("[ValveRoom] URP/Lit 셰이더를 찾지 못했습니다.");
                return result;
            }

            EnsureFolder(MaterialFolder + "/dummy.mat");
            foreach ((string source, string output) in _materialMap)
            {
                string sourcePath = $"{PipeMaterials}/{source}.mat";
                var src = AssetDatabase.LoadAssetAtPath<Material>(sourcePath);
                if (src == null)
                {
                    Debug.LogWarning($"[ValveRoom] 원본 머티리얼이 없습니다: {sourcePath}");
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
            Debug.Log($"[ValveRoom] URP 머티리얼 {result.Count}개 준비 완료 → {MaterialFolder}");
            return result;
        }

        // 원본(이미 URP/Lit)을 그대로 복제한 뒤 색을 어둡게, 광택을 낮게 깎는다.
        // 원본 에셋은 읽기만 하므로 다른 방에는 영향이 없다.
        private static Material CreateGrimeCopy(string sourcePath, string output)
        {
            var src = AssetDatabase.LoadAssetAtPath<Material>(sourcePath);
            if (src == null)
            {
                Debug.LogWarning($"[ValveRoom] 원본 머티리얼이 없습니다: {sourcePath}");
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

        // 조명 기구용 발광 사본 3종. 원본 Light Mat / Sign Red 는 다른 방도 쓰므로
        // 읽기만 하고, 사본의 _EmissionColor 만 바꾼다.
        private static MoodMaterials BuildEmissiveMaterials()
        {
            var mood = new MoodMaterials
            {
                LampLive = CreateEmissiveCopy(
                    $"{KitMaterials}/{LampMaterialName}.mat",
                    "VR_Lamp_Live",
                    _lampEmission
                ),
                LampDead = CreateEmissiveCopy(
                    $"{KitMaterials}/{LampMaterialName}.mat",
                    "VR_Lamp_Dead",
                    Color.black
                ),
                // 기구용과 표지판용을 나눈다. Sign Red 사본을 전구에 쓰면
                // 출구 표지판 텍스처가 전구에 입혀진다.
                LampEmergency = CreateEmissiveCopy(
                    $"{KitMaterials}/{LampMaterialName}.mat",
                    "VR_Lamp_Emergency",
                    _emergencyEmission
                ),
                SignEmergency = CreateEmissiveCopy(
                    $"{KitMaterials}/{SignMaterialName}.mat",
                    "VR_Emergency_Red",
                    _emergencyEmission
                ),
            };

            int made = 0;
            made += mood.LampLive != null ? 1 : 0;
            made += mood.LampDead != null ? 1 : 0;
            made += mood.LampEmergency != null ? 1 : 0;
            made += mood.SignEmergency != null ? 1 : 0;
            Debug.Log($"[ValveRoom] 발광 머티리얼 {made}개 준비 완료 → {MaterialFolder}");
            return mood;
        }

        private static Material CreateEmissiveCopy(string sourcePath, string output, Color emission)
        {
            var src = AssetDatabase.LoadAssetAtPath<Material>(sourcePath);
            if (src == null)
            {
                Debug.LogWarning($"[ValveRoom] 원본 머티리얼이 없습니다: {sourcePath}");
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
                // 고장 난 기구. 발광을 끄고 전구 부분도 한 톤 어둡게 눌러 둔다.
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

        // 인스턴스 하나의 특정 머티리얼 슬롯만 바꾼다. 같은 프리팹을 살아 있는 등과
        // 고장 난 등으로 나눠 쓰려면 공용 치환 표가 아니라 이쪽이 필요하다.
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

            if (material.HasProperty("_Glossiness"))
            {
                material.SetFloat("_Glossiness", smoothness);
            }

            if (material.HasProperty("_SpecColor"))
            {
                Color spec = material.GetColor("_SpecColor");
                material.SetColor("_SpecColor", spec * 0.7f);
            }
        }

        private static void CopyToUrpLit(Material src, Material dst, string sourceName)
        {
            // 0 = Specular, 1 = Metallic. 원본이 Specular 셰이더이므로 0으로 둔다.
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
                CopyFloat(src, "_BumpScale", dst, "_BumpScale");
            }

            if (CopyTexture(src, "_SpecGlossMap", dst, "_SpecGlossMap"))
            {
                dst.EnableKeyword("_METALLICSPECGLOSSMAP");
                dst.SetFloat("_SmoothnessTextureChannel", 0f);
            }

            if (CopyTexture(src, "_OcclusionMap", dst, "_OcclusionMap"))
            {
                dst.EnableKeyword("_OCCLUSIONMAP");
                CopyFloat(src, "_OcclusionStrength", dst, "_OcclusionStrength");
            }

            CopyTexture(src, "_EmissionMap", dst, "_EmissionMap");

            // Standard 는 _GlossMapScale, URP 는 _Smoothness 를 쓴다.
            if (src.HasProperty("_GlossMapScale"))
            {
                dst.SetFloat("_Smoothness", src.GetFloat("_GlossMapScale"));
            }
            else if (src.HasProperty("_Glossiness"))
            {
                dst.SetFloat("_Smoothness", src.GetFloat("_Glossiness"));
            }

            if (src.HasProperty("_MainTex"))
            {
                dst.SetTextureScale("_BaseMap", src.GetTextureScale("_MainTex"));
                dst.SetTextureOffset("_BaseMap", src.GetTextureOffset("_MainTex"));
            }

            bool isMission = _missionEmission.ContainsKey(sourceName);

            // 미션 장치는 알베도를 깎지 않는다. 배경(0.68)보다 밝아야 구분된다.
            // 나머지 배관·받침은 살짝 눌러 장치가 더 도드라지게 한다.
            if (dst.HasProperty("_BaseColor"))
            {
                float scale = isMission ? 1f : 0.86f;
                dst.SetColor("_BaseColor", dst.GetColor("_BaseColor") * scale);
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

        private static void CopyFloat(Material src, string from, Material dst, string to)
        {
            if (src.HasProperty(from) && dst.HasProperty(to))
            {
                dst.SetFloat(to, src.GetFloat(from));
            }
        }

        // ---------------------------------------------------------------- 방 조립

        private static GameObject BuildRoom(
            Dictionary<string, Material> materials,
            MoodMaterials mood
        )
        {
            var root = new GameObject("ValveRoom_A");
            var structure = new GameObject("Structure").transform;
            var props = new GameObject("Props").transform;
            var lights = new GameObject("Lights").transform;
            var points = new GameObject("Points").transform;
            structure.SetParent(root.transform, false);
            props.SetParent(root.transform, false);
            lights.SetParent(root.transform, false);
            points.SetParent(root.transform, false);

            BuildShell(structure, materials);
            BuildWalls(structure, materials);
            BuildSkid(props, materials);
            BuildWallProps(props, materials, mood);
            BuildCeilingClutter(props, materials);
            BuildFloorClutter(props, materials);
            BuildLights(lights, materials, mood);
            BuildPoints(points);

            // 소품의 실제 크기는 프리팹마다 달라서 좌표만 보고 맞출 수 없다.
            // 배치가 끝난 뒤 실제 바운즈를 재서 문 앞 금지 구역 밖으로 밀어낸다.
            Physics.SyncTransforms();
            ResolveClutterClearance(props, points);
            return root;
        }

        private static void BuildShell(Transform structure, Dictionary<string, Material> materials)
        {
            // 바닥은 같은 타일만 깔면 테스트룸처럼 보인다. 네 칸을 서로 다른 변형으로 섞는다.
            // 이름이 "Floor Tile" 로 시작하므로 LoadTemplates 의 크기 계산에는 영향이 없다.
            string[] tiles = { FloorTile, FloorTile3, FloorTile2, FloorTile4 };
            int index = 0;
            for (int x = 0; x < 2; x++)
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

            // 기둥은 격자 교차점에 세우되 방 한가운데(6,6)는 중앙 설비 자리라 비운다.
            foreach (float x in new[] { 0f, Tile, RoomSize })
            {
                foreach (float z in new[] { 0f, Tile, RoomSize })
                {
                    if (Mathf.Approximately(x, Tile) && Mathf.Approximately(z, Tile))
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
                CreatePoint(points, door.Name, door.Point, door.PointYaw);
            }

            // 밸브 조작 자리 앞. 중앙 설비 남쪽 링 안이라 세 문 모두에서 접근할 수 있다.
            CreatePoint(points, "MissionSpawnPoint_01", new Vector3(6f, 0f, 2.8f), 0f);
            CreatePoint(points, "ItemSpawnPoint_01", new Vector3(1.6f, 0f, 10.2f), 0f);
            CreatePoint(points, "MonsterSpawnPoint_01", new Vector3(10.4f, 0f, 10.4f), 225f);
        }

        private static void CreatePoint(Transform parent, string name, Vector3 position, float yaw)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        }

        // ---------------------------------------------------------------- 중앙 설비

        // 지면 충돌체는 x 4~8, z 4~8 안에만 둔다. 바깥 4m 링이 통로로 남는다.
        // 벽까지 뻗는 연결관과 크로스오버는 2.8m 위로 지나가므로 통행을 막지 않는다.
        //
        // 일부러 좌우 대칭을 피했다. 정확히 대칭이면 "배치용 더미"처럼 보이고
        // 오래 방치된 설비 느낌이 나지 않는다.
        private static void BuildSkid(Transform props, Dictionary<string, Material> materials)
        {
            var skid = new GameObject("CentralSkid").transform;
            skid.SetParent(props, false);

            const float LowY = 0.75f;
            const float MidY = 1.25f;
            const float HighY = 1.95f;
            const float SouthZ = 4.6f;
            const float NorthZ = 7.6f;
            const float OverheadY = 3.4f;

            // 낮은 런 2줄을 나란히 깔아 설비를 두껍게 만든다. 길이를 다르게 해 대칭을 깬다.
            PlaceRun(
                skid,
                PipeLong,
                new Vector3(SkidMin, LowY, SouthZ),
                new Vector3(SkidMax, LowY, SouthZ),
                materials,
                "Pipe_Low_Main"
            );
            PlaceRun(
                skid,
                PipeLong,
                new Vector3(SkidMin + 1f, MidY, SouthZ + 0.55f),
                new Vector3(SkidMax, MidY, SouthZ + 0.55f),
                materials,
                "Pipe_Low_Sub"
            );
            PlaceRun(
                skid,
                PipeLong,
                new Vector3(SkidMin + 0.4f, HighY, NorthZ),
                new Vector3(SkidMax, HighY, NorthZ),
                materials,
                "Pipe_High"
            );

            // 남쪽 런과 북쪽 런을 잇는 가로관, 그리고 천장으로 올라가는 라이저.
            PlaceRun(
                skid,
                PipeMid,
                new Vector3(SkidMax - 0.4f, LowY, SouthZ),
                new Vector3(SkidMax - 0.4f, LowY, NorthZ),
                materials,
                "Pipe_Link"
            );
            PlaceRun(
                skid,
                PipeMid,
                new Vector3(SkidMax - 0.4f, LowY, NorthZ),
                new Vector3(SkidMax - 0.4f, OverheadY, NorthZ),
                materials,
                "Pipe_Riser"
            );

            // 설비가 건물에 물려 있는 느낌을 주는 벽 연결관. 머리 위로 지나간다.
            PlaceRun(
                skid,
                PipeMid,
                new Vector3(SkidMax - 0.4f, OverheadY, NorthZ),
                new Vector3(SkidMax - 0.4f, OverheadY, RoomSize - 0.4f),
                materials,
                "Pipe_ToWallN"
            );
            PlaceRun(
                skid,
                PipeMid,
                new Vector3(SkidMin, 2.9f, SouthZ),
                new Vector3(0.45f, 2.9f, SouthZ),
                materials,
                "Pipe_ToWallW"
            );

            // 짧은 조각으로 낮은 런에서 갈라지는 지선을 하나 만든다.
            PlaceRun(
                skid,
                PipeShort,
                new Vector3(5.5f, LowY, SouthZ),
                new Vector3(5.5f, LowY, SkidMin + 0.2f),
                materials,
                "Pipe_Branch"
            );
            PlaceCentered(
                skid,
                PipeStub,
                new Vector3(5.5f, LowY, SkidMin + 0.1f),
                0f,
                materials
            ).name = "Pipe_Branch_End";

            PlaceCentered(
                skid,
                PipeElbow,
                new Vector3(SkidMax - 0.4f, LowY, NorthZ),
                0f,
                materials
            ).name = "Pipe_Elbow_01";
            PlaceCentered(
                skid,
                PipeElbow,
                new Vector3(SkidMax - 0.4f, OverheadY, NorthZ),
                90f,
                materials
            ).name = "Pipe_Elbow_02";
            PlaceCentered(skid, PipeCap, new Vector3(SkidMin, LowY, SouthZ), 90f, materials).name =
                "Pipe_Cap_01";
            PlaceCentered(
                skid,
                PipeCap,
                new Vector3(SkidMin + 0.4f, HighY, NorthZ),
                90f,
                materials
            ).name = "Pipe_Cap_02";

            // 받침 간격을 일부러 어긋나게 둔다.
            PlaceCentered(
                skid,
                SupportA,
                new Vector3(4.4f, LowY / 2f, SouthZ),
                0f,
                materials
            ).name = "Support_01";
            PlaceCentered(
                skid,
                SupportA,
                new Vector3(6.9f, LowY / 2f, SouthZ),
                0f,
                materials
            ).name = "Support_02";
            PlaceCentered(
                skid,
                SupportB,
                new Vector3(7.4f, HighY / 2f, NorthZ),
                0f,
                materials
            ).name = "Support_03";
            PlaceCentered(
                skid,
                SupportB,
                new Vector3(5.1f, MidY / 2f, SouthZ + 0.55f),
                0f,
                materials
            ).name = "Support_04";

            // 조작 지점. 남쪽 링에서 접근하는 휠 2개와 북쪽 링의 핸들 1개.
            PlaceCentered(skid, ValveWheelA, new Vector3(4.9f, LowY, SouthZ), 0f, materials).name =
                "ValveWheel_A";
            PlaceCentered(skid, InlineValve, new Vector3(6.35f, LowY, SouthZ), 0f, materials).name =
                "InlineValve_01";
            PlaceCentered(
                skid,
                ValveWheelB,
                new Vector3(7.1f, HighY, NorthZ),
                180f,
                materials
            ).name = "ValveWheel_B";
            PlaceCentered(
                skid,
                ValveHandle,
                new Vector3(4.75f, HighY, NorthZ),
                180f,
                materials
            ).name = "ValveHandle_A";

            // 압력계 2개. 하나는 미션 지점에서 정면으로 보이게, 하나는 비스듬히 단다.
            PlaceCentered(
                skid,
                Manometer,
                new Vector3(5.8f, 1.5f, SkidMin + 0.2f),
                180f,
                materials
            ).name = "Manometer_01";
            GameObject tilted = PlaceCentered(
                skid,
                Manometer,
                new Vector3(7.85f, 2.6f, NorthZ),
                95f,
                materials
            );
            tilted.name = "Manometer_02";
            tilted.transform.Rotate(0f, 0f, -14f, Space.Self);
        }

        // ---------------------------------------------------------------- 벽·천장·바닥 소품

        private static void BuildWallProps(
            Transform props,
            Dictionary<string, Material> materials,
            MoodMaterials mood
        )
        {
            // 벽면 배관은 머리 위(2.6m 이상)에 둬서 이동을 막지 않는다.
            Dress(props, WallPipesA, new Vector3(0.3f, 2.6f, 6f), 0f, materials, "Wall Pipes A");
            Dress(props, WallPipesB, new Vector3(11.7f, 3.2f, 3f), 180f, materials, "Wall Pipes B");
            Dress(
                props,
                WallPipesC,
                new Vector3(11.7f, 2.4f, 11.2f),
                180f,
                materials,
                "Wall Pipes C"
            );

            Dress(props, Fusebox, new Vector3(8.6f, 1.4f, 0.3f), 0f, materials, "Fusebox 01");
            Dress(props, Fusebox2, new Vector3(10.4f, 1.3f, 0.3f), 0f, materials, "Fusebox 02");

            // 이름이 "Wall" 로 시작하지만 Props 아래이므로 생성기가 벽으로 오해하지 않는다.
            // 서쪽 벽에 두면 DoorPoint_01(0,0,3) 앞 1.6m 안에 들어간다. 남쪽 벽으로 옮긴다.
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
                new Vector3(11.7f, 0f, 6.4f),
                180f,
                materials,
                "Wall Support B"
            );

            // 비상 출구등. 문 위 3m 지점이라 통행에 걸리지 않고 붉은 포인트가 된다.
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

            // 천장 덕트는 기존 MachineRoom_A 와 같은 7.2m 높이에 둬서 건물이 이어져 보이게 한다.
            Dress(ceiling, DuctStraight, new Vector3(9f, 7.2f, 1.8f), 0f, materials, "Duct A");
            Dress(ceiling, DuctStraight, new Vector3(3f, 7.2f, 1.8f), 0f, materials, "Duct B");
            Dress(ceiling, DuctElbow, new Vector3(11.4f, 7.2f, 1.8f), 0f, materials, "Duct Elbow");

            // 천장 보. 그림자를 끊어 줘서 균일한 밝기를 깬다.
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
                new Vector3(9f, CeilingHeight, 12f),
                180f,
                materials,
                "Ceiling Support B"
            );

            Dress(ceiling, Sprinkler, new Vector3(4.2f, 8.6f, 10.6f), 0f, materials, "Sprinkler A");
            Dress(ceiling, Sprinkler, new Vector3(10.1f, 8.6f, 4.4f), 0f, materials, "Sprinkler B");
        }

        // 바닥 소품은 벽에서 1.3m 안쪽까지만, 문 앞과 링 통로를 피해 구석에만 둔다.
        // 살짝 비뚤게 놓아 "정리된 창고"가 아니라 "방치된 공간"처럼 보이게 한다.
        private static void BuildFloorClutter(
            Transform props,
            Dictionary<string, Material> materials
        )
        {
            var clutter = new GameObject("FloorClutter").transform;
            clutter.SetParent(props, false);

            // 드럼통 실측 바운즈가 문 방향으로 약 0.76m 뻗는다(처음 가정은 0.35m 였다).
            // DoorPoint_01(0,0,3) 에서 중심 간 2.4m 이상 떨어뜨려 둔다.
            Dress(clutter, Barrel, new Vector3(2.0f, 0f, 1.0f), 23f, materials, "Barrel A");
            Dress(clutter, Barrel, new Vector3(3.8f, 0f, 1.05f), -37f, materials, "Barrel B");
            Dress(clutter, Pallet, new Vector3(10.9f, 0f, 1.2f), 12f, materials, "Pallet A");
            Dress(clutter, CrateShort, new Vector3(10.6f, 0f, 2.5f), -7f, materials, "Crate A");
            Dress(clutter, GarbageBin, new Vector3(1.3f, 0f, 7.6f), 34f, materials, "Garbage Bin");
        }

        // 바닥 소품의 실제 크기는 프리팹마다 달라서 좌표만 보고 맞출 수 없다.
        // 배치가 끝난 뒤 실제 바운즈를 재서 (1) 소품끼리 겹침을 풀고
        // (2) 문 앞 금지 구역 밖으로 밀어낸다. 좌표를 손으로 재조정하지 않아도 된다.
        //
        // 벽에 붙여 둔 소품(WallProps)과 천장 소품은 대상이 아니다. 밀어내면 벽에서 떨어진다.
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
                        $"[ValveRoom] {prop.name} 을 {distance:0.00}m 옮겨 간섭을 풀었습니다."
                    );
                }
            }

            ReportRemaining(items, doors);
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
                        continue; // 겹치지 않는다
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
                        break; // 머리 위는 통행을 막지 않는다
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

                    float push = DoorClearRadius + 0.2f - worstGap;
                    prop.position = ClampToRing(prop.position + away.normalized * push);
                    Physics.SyncTransforms();
                    moved = true;
                }
            }

            return moved;
        }

        // 밀어내기로도 못 푼 경우를 남겨 둔다. 그래야 자동 검증 FAIL 과 원인이 이어진다.
        private static void ReportRemaining(List<Transform> items, List<Transform> doors)
        {
            foreach (Transform prop in items)
            {
                if (!TryGetWorldBounds(prop.gameObject, out Bounds bounds))
                {
                    continue;
                }

                if (bounds.min.y > 2.2f)
                {
                    continue;
                }

                foreach (Transform door in doors)
                {
                    Vector3 d = door.position;
                    Vector3 near = bounds.ClosestPoint(d);
                    float planar = new Vector2(near.x - d.x, near.z - d.z).magnitude;
                    if (planar < DoorClearRadius)
                    {
                        Debug.LogWarning(
                            $"[ValveRoom] {prop.name} 이 {door.name} 앞 {planar:0.00}m 에 남았습니다. "
                                + "BuildFloorClutter 의 기본 좌표를 바꾸세요."
                        );
                    }
                }
            }
        }

        // 방 안, 그리고 중앙 설비 바깥(링 위)으로 되돌린다.
        private static Vector3 ClampToRing(Vector3 position)
        {
            const float Margin = 0.6f;
            position.x = Mathf.Clamp(position.x, Margin, RoomSize - Margin);
            position.z = Mathf.Clamp(position.z, Margin, RoomSize - Margin);

            bool insideSkid =
                position.x > SkidMin
                && position.x < SkidMax
                && position.z > SkidMin
                && position.z < SkidMax;
            if (!insideSkid)
            {
                return position;
            }

            // 설비 안으로 들어갔으면 가장 가까운 변으로 꺼낸다.
            float left = position.x - SkidMin;
            float right = SkidMax - position.x;
            float back = position.z - SkidMin;
            float front = SkidMax - position.z;
            float min = Mathf.Min(Mathf.Min(left, right), Mathf.Min(back, front));
            if (Mathf.Approximately(min, left))
            {
                position.x = SkidMin - Margin;
            }
            else if (Mathf.Approximately(min, right))
            {
                position.x = SkidMax + Margin;
            }
            else if (Mathf.Approximately(min, back))
            {
                position.z = SkidMin - Margin;
            }
            else
            {
                position.z = SkidMax + Margin;
            }

            return position;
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

        // 공포용 조명 계획. 방 전체를 고르게 밝히지 않는 것이 핵심이다.
        //   밝은 곳 : 중앙 설비 위 작업등 하나
        //   희미한 곳: 북서 구석의 꺼져 가는 등
        //   붉은 곳 : 북동 비상등
        //   깜깜한 곳: 남동 구역(x 8~12, z 0~4) — 조명을 아예 두지 않는다
        // 기존 방 PointLight 가 intensity 0.8 / range 7 이므로 그 수준에 맞춘다.
        // 밝고 어두운 대비는 발광 기구로 만든다. Point/Spot 은 기존 방과 같은 수준으로
        // 남겨 두되, 현재 URP 설정(Additional Lights = Per Vertex)에서는 효과가 약하다.
        // 설정이 Per Pixel 로 바뀌면 손대지 않아도 그대로 살아난다.
        private static void BuildLights(
            Transform lights,
            Dictionary<string, Material> materials,
            MoodMaterials mood
        )
        {
            // 기구는 네 개지만 불이 들어오는 것은 두 개뿐이다.
            GameObject liveHang = Dress(
                lights,
                HangingLight,
                new Vector3(6f, LightHeight, 5.2f),
                0f,
                materials,
                "Hanging Light (Live)"
            );
            ReplaceMaterial(liveHang, LampMaterialName, mood.LampLive);

            GameObject deadHang = Dress(
                lights,
                HangingLight,
                new Vector3(9.6f, LightHeight, 9.6f),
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
                new Vector3(11.7f, 4.2f, 2.5f),
                180f,
                materials,
                "Wall Light (Dead)"
            );
            ReplaceMaterial(deadWall, LampMaterialName, mood.LampDead);

            // 비상등 기구. 붉은 발광만으로 북동 구석을 물들인다.
            GameObject beacon = Dress(
                lights,
                WallLight,
                new Vector3(11.7f, 4.6f, 10.6f),
                180f,
                materials,
                "Wall Light (Emergency)"
            );
            ReplaceMaterial(beacon, LampMaterialName, mood.LampEmergency);

            // Additional Lights 가 Per Vertex 라도 "정점이 많은 작은 메시"에는 빛이 제대로 든다.
            // 벽·바닥 같은 6x6m 판에서만 효과가 사라진다. 그래서 Range 를 좁혀
            // 중앙 설비(4~8m)만 덮게 하면 배관·밸브는 밝아지고 벽은 어두운 채로 남는다.
            //
            // Soft Shadow 는 URP 설정에서 꺼져 있어(m_AdditionalLightShadowsSupported: 0)
            // 지금은 아무 효과가 없다. 설정이 바뀔 때를 위해 켜 둔다.
            CreatePointLight(
                lights,
                "PointLight_Work",
                new Vector3(6f, 4.3f, 5.2f),
                new Color(1f, 0.74f, 0.42f),
                2.8f,
                6.5f,
                true
            );

            // 밸브 조작면 바로 앞의 좁은 작업등. 반경 3.5m 라 벽까지 닿지 않는다.
            CreatePointLight(
                lights,
                "PointLight_Valve",
                new Vector3(6f, 1.7f, 4.1f),
                new Color(1f, 0.82f, 0.56f),
                1.8f,
                3.5f,
                false
            );

            CreatePointLight(
                lights,
                "PointLight_Dim",
                new Vector3(2.6f, 4.6f, 10.2f),
                new Color(1f, 0.86f, 0.6f),
                0.8f,
                6f,
                true
            );

            CreateSpot(
                lights,
                "SpotLight_Emergency",
                new Vector3(11f, 5.4f, 11f),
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
            // 간접광이 섞이면 어두운 구역이 다시 밝아진다.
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

        // 파이프류는 피벗 위치가 제각각이라 "보이는 덩어리의 가운데"를 기준으로 놓는다.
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

        // from → to 를 같은 조각으로 채운다. 조각의 긴 축을 재서 진행 방향에 맞춘다.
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
                Debug.LogWarning($"[ValveRoom] {path} 크기를 재지 못해 한 조각만 놓습니다.");
                PlaceCentered(parent, path, (from + to) * 0.5f, 0f, materials).name = namePrefix;
                return;
            }

            Vector3 dir = delta / total;
            int count = Mathf.Max(1, Mathf.RoundToInt(total / segment));
            float step = total / count;
            Quaternion align = Quaternion.FromToRotation(localAxis, dir);

            for (int i = 0; i < count; i++)
            {
                GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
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
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            bool first = true;
            foreach (Renderer renderer in renderers)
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

        // 원본 머티리얼은 그대로 두고, 이 방에 놓인 인스턴스의 Renderer만 URP 사본으로 바꾼다.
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

        // ---------------------------------------------------------------- 검증

        // TempMapGenerator.LoadTemplates / Build 와 같은 계산을 돌려 본다.
        // 여기서 통과해야 맵 생성기가 이 방을 받아 준다.
        private static bool ValidateRoom(GameObject root)
        {
            bool ok = true;
            Transform structure = root.transform.Find("Structure");
            Transform points = root.transform.Find("Points");
            if (structure == null || points == null)
            {
                Debug.LogError("[ValveRoom] Structure 또는 Points가 없습니다.");
                return false;
            }

            List<Transform> tiles = structure
                .Cast<Transform>()
                .Where(t => t.name.StartsWith("Floor Tile") && Mathf.Abs(t.localPosition.y) < 0.01f)
                .ToList();
            if (tiles.Count == 0)
            {
                Debug.LogError("[ValveRoom] y=0 바닥 타일이 없습니다.");
                return false;
            }

            int width = Mathf.RoundToInt(tiles.Max(t => t.localPosition.x) / Tile) + 1;
            int depth = Mathf.RoundToInt(tiles.Max(t => t.localPosition.z) / Tile) + 1;
            if (width != 2 || depth != 2)
            {
                Debug.LogError($"[ValveRoom] 방 크기가 2x2가 아닙니다: {width}x{depth}");
                ok = false;
            }

            var doorPoints = points
                .Cast<Transform>()
                .Where(t => t.name.StartsWith("DoorPoint"))
                .ToList();
            if (doorPoints.Count != 3)
            {
                Debug.LogError($"[ValveRoom] DoorPoint가 3개가 아닙니다: {doorPoints.Count}");
                ok = false;
            }

            foreach (Transform point in doorPoints)
            {
                Vector3 facing = point.localRotation * Vector3.forward;
                if (!IsOutward(point.localPosition, facing))
                {
                    Debug.LogError(
                        $"[ValveRoom] {point.name} 의 forward가 방 바깥을 향하지 않습니다: {facing}"
                    );
                    ok = false;
                }

                Transform wall = structure
                    .Cast<Transform>()
                    .FirstOrDefault(t =>
                        t.name.StartsWith("Wall Door")
                        && (
                            t.localPosition
                            + t.localRotation * new Vector3(0f, 0f, WallHalf)
                            - point.localPosition
                        ).sqrMagnitude < 0.04f
                    );
                if (wall == null)
                {
                    Debug.LogError($"[ValveRoom] {point.name} 에 맞는 Wall Door가 없습니다.");
                    ok = false;
                }
            }

            // 벽 슬롯이 겹치면 생성기가 한쪽을 꺼 버려 구멍이 생긴다.
            var slots = structure
                .Cast<Transform>()
                .Where(t => t.name.StartsWith("Wall"))
                .Select(t => t.localPosition + t.localRotation * new Vector3(0f, 0f, WallHalf))
                .ToList();
            for (int i = 0; i < slots.Count; i++)
            {
                for (int j = i + 1; j < slots.Count; j++)
                {
                    if ((slots[i] - slots[j]).sqrMagnitude < 0.04f)
                    {
                        Debug.LogError($"[ValveRoom] 벽이 같은 자리에 겹칩니다: {slots[i]}");
                        ok = false;
                    }
                }
            }

            ok &= ValidateDoorClearance(root, doorPoints);
            ok &= ValidateRingWidth(root);
            Debug.Log(
                $"[ValveRoom] 정적 검증: 크기 {width}x{depth}칸({width * Tile}x{depth * Tile}m), "
                    + $"바닥 {tiles.Count}장, 문 {doorPoints.Count}개, 벽 {slots.Count}장 → "
                    + (ok ? "통과" : "실패")
            );
            return ok;
        }

        private static bool IsOutward(Vector3 position, Vector3 facing)
        {
            if (Mathf.Abs(position.x) < 0.01f)
            {
                return facing.x < -0.9f;
            }

            if (Mathf.Abs(position.x - RoomSize) < 0.01f)
            {
                return facing.x > 0.9f;
            }

            if (Mathf.Abs(position.z) < 0.01f)
            {
                return facing.z < -0.9f;
            }

            if (Mathf.Abs(position.z - RoomSize) < 0.01f)
            {
                return facing.z > 0.9f;
            }

            return false;
        }

        // 문 앞에 소품이 있으면 플레이어가 막히고 환풍구 ClearanceCheck도 실패한다.
        private static bool ValidateDoorClearance(GameObject root, List<Transform> doorPoints)
        {
            bool ok = true;
            Transform props = root.transform.Find("Props");
            if (props == null)
            {
                return true;
            }

            foreach (Renderer renderer in props.GetComponentsInChildren<Renderer>(true))
            {
                Bounds bounds = renderer.bounds;
                foreach (Transform point in doorPoints)
                {
                    Vector3 door = point.position;
                    Vector3 nearest = bounds.ClosestPoint(door);
                    float planar = new Vector2(nearest.x - door.x, nearest.z - door.z).magnitude;
                    if (planar < DoorClearRadius && nearest.y < 2.2f)
                    {
                        Debug.LogWarning(
                            $"[ValveRoom] {renderer.name} 이 {point.name} 앞 "
                                + $"{planar:F2}m 지점을 막습니다."
                        );
                        ok = false;
                    }
                }
            }

            return ok;
        }

        // 바닥 소품이 늘어나면 링 통로가 좁아진다. 괴물(agentRadius 0.5m)과 플레이어가
        // 함께 지나갈 수 있는 최소 폭을 2.0m 로 보고 검사한다.
        //
        // 링은 벽과 중앙 설비 사이의 띠다. 서쪽 띠(x 0~4)에 놓인 소품이라면
        // 소품 양옆(벽 쪽 / 설비 쪽) 중 넓은 쪽이 남은 통로 폭이다.
        private static bool ValidateRingWidth(GameObject root)
        {
            bool ok = true;
            Transform props = root.transform.Find("Props");
            if (props == null)
            {
                return true;
            }

            foreach (Renderer renderer in props.GetComponentsInChildren<Renderer>(true))
            {
                Bounds bounds = renderer.bounds;
                if (bounds.min.y > 2.2f)
                {
                    continue; // 머리 위 배관·덕트는 통행을 막지 않는다
                }

                Vector3 c = bounds.center;
                bool insideSkid = c.x > SkidMin && c.x < SkidMax && c.z > SkidMin && c.z < SkidMax;
                if (insideSkid)
                {
                    continue; // 중앙 설비 자신
                }

                float best = float.NegativeInfinity;
                if (c.x < SkidMin)
                {
                    best = Mathf.Max(best, SkidMin - bounds.max.x, bounds.min.x);
                }

                if (c.x > SkidMax)
                {
                    best = Mathf.Max(best, RoomSize - bounds.max.x, bounds.min.x - SkidMax);
                }

                if (c.z < SkidMin)
                {
                    best = Mathf.Max(best, SkidMin - bounds.max.z, bounds.min.z);
                }

                if (c.z > SkidMax)
                {
                    best = Mathf.Max(best, RoomSize - bounds.max.z, bounds.min.z - SkidMax);
                }

                if (float.IsNegativeInfinity(best))
                {
                    continue; // 링 밖(벽 안쪽 틈 등)
                }

                if (best < 2f)
                {
                    Debug.LogWarning(
                        $"[ValveRoom] {renderer.name} 때문에 링 통로가 {best:F2}m 로 좁아집니다."
                    );
                    ok = false;
                }
            }

            return ok;
        }

        // ---------------------------------------------------------------- 테스트 씬

        // 씬은 매번 처음부터 다시 만든다. 그래야 수동 테스트로 늘어난 중복 프리팹이 남지 않는다.
        private static GameObject BuildTestScene(Scene scene, GameObject roomPrefab)
        {
            foreach (GameObject existing in scene.GetRootGameObjects())
            {
                Object.DestroyImmediate(existing);
            }

            // MonsterSandboxNavMesh 는 자식 콜라이더에서 NavMesh를 굽는다. 방을 자식으로 둔다.
            // 부모를 원점에 두어야 방의 로컬 좌표와 월드 좌표가 같아진다.
            // 부모를 (6,0,6)에 두면 방 로컬이 (-6,0,-6)으로 찍혀 좌표를 읽기 어렵다.
            var navRoot = new GameObject("SandboxNavMesh");
            navRoot.transform.position = Vector3.zero;
            navRoot.AddComponent<MonsterSandboxNavMesh>();

            var room = (GameObject)PrefabUtility.InstantiatePrefab(roomPrefab);
            room.transform.SetParent(navRoot.transform, false);
            room.transform.localPosition = Vector3.zero;
            room.transform.localRotation = Quaternion.identity;

            // 환경 설정은 이 씬에만 저장된다. 프로젝트 설정은 건드리지 않는다.
            //
            // 값은 ProcGenTest / Gameplay 와 똑같이 맞춘다. 이 프로젝트에서 Per Pixel 로
            // 그려지는 조명은 Directional 하나뿐이라, 여기서 그 값을 낮추면 실제 맵보다
            // 훨씬 어두워져 보이는 것과 실제가 달라진다.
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

        // 카메라는 반드시 방 "안"에 둔다.
        //
        // 이 방은 벽 8장과 천장 4장이 모두 닫혀 있어서, 바깥에서 보면 외벽과 지붕만 보인다.
        // 예전에는 월드 (6, 10.5, -10.5) 남쪽 바깥에 두어 내부가 전혀 안 보였다.
        //
        // 좌표를 손으로 찍지 않고, 링 위 후보 지점을 순서대로 보면서
        // 소품·벽에 박히지 않는 첫 지점을 고른다. 전부 막히면 방 한가운데 위로 올린다.
        private static void PlaceTestCamera(GameObject room)
        {
            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            Camera camera = cameraObject.AddComponent<Camera>();
            // 바닥의 배관부터 천장의 작업등까지 한 화면에 담으려면 화각이 넓어야 한다.
            camera.fieldOfView = 72f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 120f;

            // 중앙 설비 위쪽을 본다. 밸브·압력계와 매달린 작업등이 같이 들어온다.
            Vector3 target = room.transform.TransformPoint(
                new Vector3(RoomSize / 2f, 3.6f, RoomSize / 2f)
            );

            Vector3 chosen = Vector3.zero;
            string chosenName = null;
            foreach ((string name, Vector3 local) in _cameraSpots)
            {
                Vector3 world = room.transform.TransformPoint(local);
                if (Physics.CheckSphere(world, CameraClearRadius))
                {
                    continue; // 소품이나 벽 안이다
                }

                chosen = world;
                chosenName = name;
                break;
            }

            if (chosenName == null)
            {
                chosen = room.transform.TransformPoint(
                    new Vector3(RoomSize / 2f, 6.5f, RoomSize / 2f)
                );
                chosenName = "대체(방 중앙 위)";
                Debug.LogWarning(
                    "[ValveRoom] 링 위 카메라 후보가 모두 막혀 방 중앙 위로 올렸습니다."
                );
            }

            cameraObject.transform.SetPositionAndRotation(
                chosen,
                Quaternion.LookRotation(target - chosen, Vector3.up)
            );
            Debug.Log(
                $"[ValveRoom] 테스트 카메라: {chosenName} 월드 {chosen:F2} → 중앙 설비를 바라봄"
            );
        }

        // 혹시라도 ValveRoom_A 인스턴스가 둘 이상 생기면 하나만 남긴다.
        // 수동 테스트에서 프리팹을 씬에 끌어다 놓고 저장하면 이런 상태가 된다.
        private static void RemoveDuplicateRooms(Scene scene, GameObject keep)
        {
            var extras = new List<GameObject>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                {
                    GameObject go = child.gameObject;
                    if (go == keep || !go.name.StartsWith("ValveRoom_A"))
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
                Debug.LogWarning($"[ValveRoom] 중복 인스턴스 제거: {extra.name}");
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
