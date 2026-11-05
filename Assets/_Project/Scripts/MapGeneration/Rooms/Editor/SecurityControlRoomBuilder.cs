using System;
using System.Collections.Generic;
using System.IO;
using FactoryEscape.Audio;
using FactoryEscape.MapGeneration.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace FactoryEscape.EditorTools.Rooms
{
    public static class SecurityControlRoomBuilder
    {
        private const string BaseRoomPath =
            "Assets/_Project/Prefabs/Rooms/HorrorKit/Rooms/ControlRoom_A.prefab";
        private const string OutputPrefabPath =
            "Assets/_Project/Prefabs/Rooms/HorrorKit/Rooms/SecurityControlRoom_A.prefab";

        // 오피스 맵용. 같은 배치를 오피스 벽·바닥 방에 놓고, 고장·비상등 연출 대신 밝은 사무실 조명을 쓴다.
        private const string OfficeBaseRoomPath =
            "Assets/_Project/Prefabs/Rooms/OfficeKit/Rooms/ControlRoom_A.prefab";
        private const string OfficeOutputPrefabPath =
            "Assets/_Project/Prefabs/Rooms/OfficeKit/Rooms/SecurityControlRoom_A.prefab";
        private const string OfficeCatalogPath = "Assets/_Project/Data/Rooms/RoomCatalog_Office.asset";
        private const string TestScenePath =
            "Assets/_Project/Scenes/Sandbox/SecurityControlRoomTest.unity";
        private const string MaterialFolder = "Assets/_Project/Art/Materials/SecurityControlRoom";
        private const string ScreenTextureFolder =
            "Assets/_Project/Art/Materials/SecurityControlRoom/Screens";
        private const string CctvStaticAudioPath =
            "Assets/_Project/Audio/SFX/Environment/SecurityRoom_CRTStatic.wav";

        private const string CrtPrefabPath =
            "Assets/ThirdParty/Pekdata/PekdataCRTMonitor/Prefabs/CRTMonitor.prefab";
        private const string SurveillanceCameraPrefabPath =
            "Assets/ThirdParty/AK Studio Art/Surveillance Camera/Prefabs/Surveillance Camera.prefab";
        private const string LongDeskPath =
            "Assets/ThirdParty/ScifiOfficeLite/Prefabs/Tables/Grey Wood/Drawer Table Long Grey Wood Variant.prefab";
        private const string ChairPath =
            "Assets/ThirdParty/ScifiOfficeLite/Prefabs/Chairs and Stools/Office Chair.prefab";
        private const string ServerRackPath =
            "Assets/ThirdParty/ScifiOfficeLite/Prefabs/Tech Accessories/Server Rack.prefab";
        private const string PcPath = "Assets/ThirdParty/ScifiOfficeLite/Prefabs/Tech Accessories/PC 2.prefab";
        private const string PhonePath =
            "Assets/ThirdParty/OfficeAndPoliceStation/Prefabs/Props/Phone.prefab";
        private const string KeyboardPath =
            "Assets/ThirdParty/OfficeAndPoliceStation/Prefabs/Props/PC_keyboard.prefab";
        private const string PapersPath =
            "Assets/ThirdParty/OfficeAndPoliceStation/Prefabs/Props/Papers_pile.prefab";
        private const string FluorescentPath =
            "Assets/ThirdParty/OfficeAndPoliceStation/Prefabs/Props/Lamp_fluorescent_A.prefab";

        [MenuItem("Tools/PHONEBOOTH/Rooms/Build Security Control Room")]
        public static void BuildAll()
        {
            BuildRoom(BaseRoomPath, OutputPrefabPath, false);
            BuildTestScene();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Report(OutputPrefabPath, false);
        }

        [MenuItem("Tools/PHONEBOOTH/Rooms/Build Office Security Control Room")]
        public static void BuildOffice()
        {
            BuildRoom(OfficeBaseRoomPath, OfficeOutputPrefabPath, true);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            AddToOfficeCatalog();
            Report(OfficeOutputPrefabPath, true);
        }

        // Horror 목록과 같이 맵마다 정확히 한 번 나오게 한다. 오피스 맵 생성기로 목록을 다시 만들면 빠지므로
        // 그때 이 메뉴를 다시 누르면 된다. 이미 있으면 그대로 둔다.
        private static void AddToOfficeCatalog()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ScriptableObject>(OfficeCatalogPath);
            var room = AssetDatabase.LoadAssetAtPath<GameObject>(OfficeOutputPrefabPath);
            if (catalog == null || room == null)
            {
                Debug.LogError(
                    $"[SecurityControlRoom] {OfficeCatalogPath} 또는 오피스 보안실 프리팹이 없어 목록에 넣지 못했습니다."
                );
                return;
            }

            var serialized = new SerializedObject(catalog);
            var rooms = serialized.FindProperty("_rooms");
            if (!Contains(rooms, room, null))
            {
                rooms.arraySize++;
                rooms.GetArrayElementAtIndex(rooms.arraySize - 1).objectReferenceValue = room;
            }

            var rules = serialized.FindProperty("_roomRules");
            if (!Contains(rules, room, "Room"))
            {
                rules.arraySize++;
                var rule = rules.GetArrayElementAtIndex(rules.arraySize - 1);
                rule.FindPropertyRelative("Room").objectReferenceValue = room;
                rule.FindPropertyRelative("Weight").floatValue = 1f;
                rule.FindPropertyRelative("MinPerMap").intValue = 1;
                rule.FindPropertyRelative("MaxPerMap").intValue = 1;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
        }

        private static bool Contains(SerializedProperty array, GameObject room, string field)
        {
            for (int i = 0; i < array.arraySize; i++)
            {
                var element = array.GetArrayElementAtIndex(i);
                var value = field == null ? element : element.FindPropertyRelative(field);
                if (value.objectReferenceValue == room)
                {
                    return true;
                }
            }

            return false;
        }

        private static void Report(string prefabPath, bool office)
        {
            Debug.Log(Validate(prefabPath, office));
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            EditorGUIUtility.PingObject(Selection.activeObject);
        }

        private static void BuildRoom(string basePath, string outputPath, bool office)
        {
            EnsureRequiredAssets();

            EnsureFolder(MaterialFolder);
            EnsureFolder($"{MaterialFolder}/Converted");
            EnsureFolder(ScreenTextureFolder);
            EnsureFolder(Path.GetDirectoryName(outputPath)?.Replace('\\', '/'));
            EnsureFolder(Path.GetDirectoryName(TestScenePath)?.Replace('\\', '/'));

            var liveA = CreateOrUpdateEmissiveMaterial(
                $"{MaterialFolder}/SCR_ScreenLiveA.mat",
                new Color(0.02f, 0.13f, 0.15f, 1f),
                new Color(0.05f, 0.48f, 0.54f, 1f),
                CreateOrUpdateScreenTexture("LiveA", 101)
            );
            var liveB = CreateOrUpdateEmissiveMaterial(
                $"{MaterialFolder}/SCR_ScreenLiveB.mat",
                new Color(0.02f, 0.12f, 0.07f, 1f),
                new Color(0.06f, 0.4f, 0.22f, 1f),
                CreateOrUpdateScreenTexture("LiveB", 202)
            );
            var staticNoise = CreateOrUpdateEmissiveMaterial(
                $"{MaterialFolder}/SCR_ScreenStatic.mat",
                new Color(0.07f, 0.08f, 0.09f, 1f),
                new Color(0.24f, 0.29f, 0.32f, 1f),
                CreateOrUpdateScreenTexture("Static", 303)
            );
            var signalLost = CreateOrUpdateEmissiveMaterial(
                $"{MaterialFolder}/SCR_ScreenSignalLost.mat",
                new Color(0.07f, 0.015f, 0.012f, 1f),
                new Color(0.5f, 0.08f, 0.04f, 1f),
                CreateOrUpdateScreenTexture("SignalLost", 404)
            );
            var off = CreateOrUpdateEmissiveMaterial(
                $"{MaterialFolder}/SCR_ScreenOff.mat",
                new Color(0.003f, 0.006f, 0.006f, 1f),
                Color.black,
                CreateOrUpdateScreenTexture("Off", 505)
            );
            var broken = CreateOrUpdateEmissiveMaterial(
                $"{MaterialFolder}/SCR_ScreenBroken.mat",
                new Color(0.015f, 0.02f, 0.022f, 1f),
                new Color(0.12f, 0.17f, 0.18f, 1f),
                CreateOrUpdateScreenTexture("Broken", 606)
            );
            var unknown = CreateOrUpdateEmissiveMaterial(
                $"{MaterialFolder}/SCR_ScreenUnknown.mat",
                new Color(0.045f, 0.006f, 0.006f, 1f),
                new Color(0.42f, 0.02f, 0.012f, 1f),
                CreateOrUpdateScreenTexture("Unknown", 707)
            );
            var red = CreateOrUpdateEmissiveMaterial(
                $"{MaterialFolder}/SCR_EmergencyRed.mat",
                new Color(0.12f, 0.004f, 0.003f, 1f),
                new Color(1.4f, 0.025f, 0.012f, 1f)
            );
            var rackMaterial = CreateOrUpdateEmissiveMaterial(
                $"{MaterialFolder}/SCR_MonitorRack.mat",
                new Color(0.018f, 0.022f, 0.024f, 1f),
                Color.black
            );

            var root = PrefabUtility.LoadPrefabContents(basePath);
            try
            {
                root.name = "SecurityControlRoom_A";
                RemoveExistingDecoration(root.transform);

                var environment = CreateGroup(root.transform, "Environment");
                var cctv = CreateGroup(root.transform, "CCTV");
                var controlDesk = CreateGroup(root.transform, "ControlDesk");
                var electronics = CreateGroup(root.transform, "Electronics");
                var lighting = CreateGroup(root.transform, "Lighting");
                var ambientAudio = CreateGroup(root.transform, "AmbientAudio");

                // 오피스는 깔끔한 사무실이라 부서진 경고판·늘어진 전선을 두지 않는다.
                if (!office)
                {
                    BuildEnvironment(environment, staticNoise);
                }

                BuildCctvWall(
                    cctv,
                    liveA,
                    liveB,
                    staticNoise,
                    signalLost,
                    off,
                    broken,
                    unknown,
                    rackMaterial,
                    office
                );
                if (office)
                {
                    FitUnderOfficeCeiling(cctv);
                }

                BuildControlDesk(controlDesk);
                BuildElectronics(electronics, office ? liveB : red, office);
                if (office)
                {
                    BuildOfficeLighting(lighting);
                }
                else
                {
                    BuildLighting(lighting, liveA, red);
                }

                BuildAmbientAudio(ambientAudio);

                PrefabUtility.SaveAsPrefabAsset(root, outputPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        [MenuItem("Tools/PHONEBOOTH/Rooms/Validate Security Control Room")]
        public static void ValidateFromMenu()
        {
            Debug.Log(Validate(OutputPrefabPath, false));
            if (AssetDatabase.LoadAssetAtPath<GameObject>(OfficeOutputPrefabPath) != null)
            {
                Debug.Log(Validate(OfficeOutputPrefabPath, true));
            }
        }

        public static string Validate(string prefabPath, bool office)
        {
            var failures = new List<string>();
            var notes = new List<string>();
            var root = PrefabUtility.LoadPrefabContents(prefabPath);

            try
            {
                Require(root.transform.Find("Structure") != null, "Structure 보존", failures);
                Require(
                    root.transform.Find("Points/DoorPoint_01") != null,
                    "DoorPoint_01 보존",
                    failures
                );
                Require(
                    root.transform.Find("Points/TelephoneSpawnPoint_01") != null,
                    "TelephoneSpawnPoint_01 보존",
                    failures
                );

                foreach (
                    var groupName in new[]
                    {
                        "Environment",
                        "CCTV",
                        "ControlDesk",
                        "Electronics",
                        "Lighting",
                        "AmbientAudio",
                    }
                )
                {
                    Require(
                        root.transform.Find(groupName) != null,
                        $"{groupName} 그룹 존재",
                        failures
                    );
                }

                var monitors = FindNamedChildren(root.transform, "CCTV_Monitor_").Count;
                Require(monitors == 8, $"CCTV 모니터 8대 (현재 {monitors}대)", failures);

                var cctvGroup = root.transform.Find("CCTV");
                if (cctvGroup != null)
                {
                    var unstableBodies = 0;
                    foreach (var body in cctvGroup.GetComponentsInChildren<Rigidbody>(true))
                    {
                        if (!body.isKinematic || body.useGravity)
                        {
                            unstableBodies++;
                        }
                    }

                    Require(
                        unstableBodies == 0,
                        $"CRT Rigidbody 고정 (불안정 {unstableBodies}개)",
                        failures
                    );

                    var enabledExploders = 0;
                    foreach (
                        var behaviour in cctvGroup.GetComponentsInChildren<MonoBehaviour>(true)
                    )
                    {
                        if (
                            behaviour != null
                            && behaviour
                                .GetType()
                                .Name.Equals("ExplodableMonitor", StringComparison.Ordinal)
                            && behaviour.enabled
                        )
                        {
                            enabledExploders++;
                        }
                    }

                    Require(
                        enabledExploders == 0,
                        $"ExplodableMonitor 비활성화 (활성 {enabledExploders}개)",
                        failures
                    );

                    var effects = cctvGroup.GetComponentsInChildren<SecurityRoomScreenEffect>(true);
                    int expectedEffects = office ? 1 : 2;
                    Require(
                        effects.Length == expectedEffects,
                        $"동적 화면 효과 {expectedEffects}개 (현재 {effects.Length}개)",
                        failures
                    );

                    var liveCctv = cctvGroup.GetComponent<SecurityRoomCctvSystem>();
                    Require(liveCctv != null, "실시간 CCTV 연결 컴포넌트 존재", failures);
                }

                var sources = root.GetComponentsInChildren<AudioSource>(true);
                Require(
                    sources.Length >= 4,
                    $"3D AudioSource 슬롯 4개 이상 (현재 {sources.Length}개)",
                    failures
                );
                foreach (var source in sources)
                {
                    Require(
                        Mathf.Approximately(source.spatialBlend, 1f),
                        $"{source.name} Spatial Blend 3D",
                        failures
                    );
                    if (source.clip == null)
                    {
                        notes.Add($"{source.name}: AudioClip 미지정(의도된 확장 슬롯)");
                    }
                }

                var doorClearance = new Bounds(
                    new Vector3(3f, 1.2f, 1.15f),
                    new Vector3(2.4f, 2.4f, 2.3f)
                );
                foreach (var groupName in new[] { "CCTV", "ControlDesk", "Electronics" })
                {
                    var group = root.transform.Find(groupName);
                    if (group == null)
                    {
                        continue;
                    }

                    foreach (var renderer in group.GetComponentsInChildren<Renderer>(true))
                    {
                        Require(
                            !renderer.bounds.Intersects(doorClearance),
                            $"출입구 여유 공간과 겹침: {renderer.name}",
                            failures
                        );
                    }
                }

                if (office)
                {
                    const float officeCeiling = 4f;
                    foreach (var groupName in new[] { "CCTV", "ControlDesk", "Electronics", "Lighting" })
                    {
                        var group = root.transform.Find(groupName);
                        if (group == null)
                        {
                            continue;
                        }

                        foreach (var renderer in group.GetComponentsInChildren<Renderer>(true))
                        {
                            Require(
                                renderer.bounds.max.y <= officeCeiling,
                                $"오피스 천장(4 m) 뚫음: {renderer.name} 꼭대기 {renderer.bounds.max.y:0.00} m",
                                failures
                            );
                        }
                    }
                }

                var centralLane = new Bounds(
                    new Vector3(6f, 1.1f, 2.6f),
                    new Vector3(2.2f, 2.2f, 3.2f)
                );
                var blockingCount = 0;
                foreach (var groupName in new[] { "ControlDesk", "Electronics" })
                {
                    var group = root.transform.Find(groupName);
                    if (group == null)
                    {
                        continue;
                    }

                    foreach (var collider in group.GetComponentsInChildren<Collider>(true))
                    {
                        if (collider.bounds.Intersects(centralLane))
                        {
                            blockingCount++;
                        }
                    }
                }

                Require(
                    blockingCount == 0,
                    $"중앙 이동 통로 확보 (방해 Collider {blockingCount}개)",
                    failures
                );

                var missingScripts = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(
                    root
                );
                Require(
                    missingScripts == 0,
                    $"Missing Script 0개 (현재 {missingScripts}개)",
                    failures
                );
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            var status = failures.Count == 0 ? "PASS" : "FAIL";
            return $"[SecurityControlRoom] {status} | 실패 {failures.Count}개\n"
                + (failures.Count > 0 ? "- " + string.Join("\n- ", failures) + "\n" : string.Empty)
                + "- "
                + string.Join("\n- ", notes);
        }

        private static void BuildEnvironment(Transform parent, Material staticNoise)
        {
            var sign = CreatePanel(
                "WarningPanel_Broken",
                parent,
                new Vector3(0.12f, 2.7f, 4.75f),
                new Vector3(0.04f, 0.65f, 1.0f),
                staticNoise
            );
            sign.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

            CreateCable(
                parent,
                "Cable_BackWall_A",
                new Vector3(0.2f, 4.9f, 5.82f),
                new Vector3(5.8f, 4.75f, 5.82f),
                0.025f
            );
            CreateCable(
                parent,
                "Cable_BackWall_B",
                new Vector3(6.4f, 4.85f, 5.82f),
                new Vector3(11.75f, 4.55f, 5.82f),
                0.022f
            );
            CreateCable(
                parent,
                "Cable_ServerDrop_A",
                new Vector3(10.7f, 4.65f, 5.78f),
                new Vector3(10.7f, 1.2f, 5.78f),
                0.025f
            );
            CreateCable(
                parent,
                "Cable_ServerDrop_B",
                new Vector3(11.25f, 4.45f, 5.76f),
                new Vector3(11.25f, 1.2f, 5.76f),
                0.018f
            );
        }

        private static void BuildCctvWall(
            Transform parent,
            Material liveA,
            Material liveB,
            Material staticNoise,
            Material signalLost,
            Material off,
            Material broken,
            Material unknown,
            Material rackMaterial,
            bool office
        )
        {
            var crt = LoadPrefab(CrtPrefabPath);
            var surveillanceCamera = LoadPrefab(SurveillanceCameraPrefabPath);
            var liveScreenRenderers = new List<Renderer>(4);
            // 아래 줄은 실시간 화면이 아니다. 오피스는 정상 감시 화면처럼 보이게 하고 잡음 화면 하나만 둔다.
            var materials = office
                ? new[] { liveA, liveB, liveA, liveB, liveB, liveA, staticNoise, liveB }
                : new[] { liveA, liveB, liveA, liveB, staticNoise, off, broken, staticNoise };
            var states = office
                ? new[]
                {
                    "LIVE_A",
                    "LIVE_B",
                    "LIVE_C",
                    "LIVE_D",
                    "IDLE",
                    "IDLE",
                    "STATIC",
                    "IDLE",
                }
                : new[]
                {
                    "LIVE_A",
                    "LIVE_B",
                    "LIVE_C",
                    "LIVE_D",
                    "STATIC",
                    "OFF",
                    "BROKEN",
                    "STATIC",
                };
            // Keep the surveillance wall visually dense: large CRTs sit in two tight rows
            // directly above the control desks, leaving the server-rack side clear.
            // The complete monitor wall is centered on the 12 m room instead of leaning left.
            var xs = new[] { 2.75f, 4.9f, 7.05f, 9.2f };
            var ys = new[] { 3.82f, 2.5f };

            BuildMonitorRack(parent, rackMaterial, xs);

            var index = 0;
            for (var row = 0; row < 2; row++)
            {
                for (var column = 0; column < 4; column++)
                {
                    var isBroken = states[index] == "BROKEN";
                    var rotation = new Vector3(
                        isBroken ? 5f : 0f,
                        180f + (column - 1.5f) * 1.8f,
                        isBroken ? -8f : 0f
                    );
                    var monitor = InstantiateAndCenter(
                        crt,
                        parent,
                        $"CCTV_Monitor_{index + 1:00}_{states[index]}",
                        new Vector3(xs[column], ys[row], 5.5f),
                        rotation,
                        Vector3.one * 0.7f
                    );
                    ConfigureMonitorInstance(monitor, isBroken);

                    var hook = new GameObject($"CCTVFeedAnchor_{index + 1:00}");
                    hook.transform.SetParent(monitor.transform, false);

                    var screen = CreatePanel(
                        $"CCTV_Screen_{index + 1:00}_{states[index]}",
                        parent,
                        new Vector3(xs[column], ys[row], 5.05f),
                        new Vector3(1.42f, 0.68f, 0.022f),
                        materials[index]
                    );
                    screen.transform.localRotation = Quaternion.Euler(
                        rotation.x,
                        rotation.y - 180f,
                        rotation.z
                    );
                    var renderer = screen.GetComponent<Renderer>();
                    if (index < 4)
                    {
                        liveScreenRenderers.Add(renderer);
                    }

                    if (index >= 4 && states[index] == "STATIC")
                    {
                        screen
                            .AddComponent<SecurityRoomScreenEffect>()
                            .Configure(
                                SecurityRoomScreenEffect.ScreenMode.StaticNoise,
                                renderer,
                                0.06f
                            );
                    }
                    else if (states[index] == "FLICKER")
                    {
                        screen
                            .AddComponent<SecurityRoomScreenEffect>()
                            .Configure(
                                SecurityRoomScreenEffect.ScreenMode.Flicker,
                                renderer,
                                0.12f
                            );
                    }

                    var stateHook = new GameObject($"DisplayState_{states[index]}");
                    stateHook.transform.SetParent(screen.transform, false);
                    index++;
                }
            }

            parent
                .gameObject.AddComponent<SecurityRoomCctvSystem>()
                .Configure(surveillanceCamera, liveScreenRenderers.ToArray());
        }

        private static void BuildMonitorRack(
            Transform parent,
            Material rackMaterial,
            IReadOnlyList<float> monitorColumns
        )
        {
            CreatePanel(
                "MonitorWall_Backplate",
                parent,
                new Vector3(5.98f, 3.15f, 5.68f),
                new Vector3(9.25f, 3.1f, 0.12f),
                rackMaterial
            );

            foreach (var x in new[] { 1.65f, 3.83f, 5.98f, 8.13f, 10.3f })
            {
                CreatePanel(
                    $"MonitorRack_Vertical_{x:0.00}",
                    parent,
                    new Vector3(x, 3.15f, 5.54f),
                    new Vector3(0.075f, 3.25f, 0.12f),
                    rackMaterial
                );
            }

            foreach (var y in new[] { 1.78f, 3.15f, 4.5f })
            {
                CreatePanel(
                    $"MonitorRack_Horizontal_{y:0.00}",
                    parent,
                    new Vector3(5.98f, y, 5.54f),
                    new Vector3(9.4f, 0.08f, 0.12f),
                    rackMaterial
                );
            }

            CreatePanel(
                "MonitorRack_LowerShelf",
                parent,
                new Vector3(5.98f, 1.72f, 5.28f),
                new Vector3(9.45f, 0.1f, 0.62f),
                rackMaterial
            );

            for (var index = 0; index < monitorColumns.Count; index++)
            {
                var x = monitorColumns[index];
                CreateCable(
                    parent,
                    $"MonitorPowerCable_{index + 1:00}",
                    new Vector3(x, 2.05f, 5.58f),
                    new Vector3(x + (index % 2 == 0 ? -0.18f : 0.18f), 1.2f, 5.58f),
                    0.012f,
                    rackMaterial
                );
            }
        }

        private static void ConfigureMonitorInstance(GameObject monitor, bool broken)
        {
            foreach (var body in monitor.GetComponentsInChildren<Rigidbody>(true))
            {
                body.useGravity = false;
                body.isKinematic = true;
            }

            foreach (var behaviour in monitor.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (
                    behaviour != null
                    && behaviour
                        .GetType()
                        .Name.Equals("ExplodableMonitor", StringComparison.Ordinal)
                )
                {
                    behaviour.enabled = false;
                }
            }

            foreach (var particle in monitor.GetComponentsInChildren<ParticleSystem>(true))
            {
                particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = particle.main;
                main.playOnAwake = false;
                particle.gameObject.SetActive(false);
            }

            foreach (var child in monitor.GetComponentsInChildren<Transform>(true))
            {
                if (
                    child == monitor.transform
                    || child.name.IndexOf("screenShard", StringComparison.OrdinalIgnoreCase) < 0
                )
                {
                    continue;
                }

                child.gameObject.SetActive(broken);
                foreach (var collider in child.GetComponentsInChildren<Collider>(true))
                {
                    collider.enabled = false;
                }
            }
        }

        private static Texture2D CreateOrUpdateScreenTexture(string mode, int seed)
        {
            var path = $"{ScreenTextureFolder}/SCR_{mode}.asset";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null)
            {
                texture = new Texture2D(256, 128, TextureFormat.RGBA32, false)
                {
                    name = $"SCR_{mode}",
                    wrapMode = TextureWrapMode.Repeat,
                    filterMode = FilterMode.Bilinear,
                };
                AssetDatabase.CreateAsset(texture, path);
            }
            else
            {
                texture.Reinitialize(256, 128, TextureFormat.RGBA32, false);
            }

            var random = new System.Random(seed);
            var pixels = new Color[256 * 128];
            var baseColor =
                mode == "Unknown"
                    ? new Color(0.035f, 0.003f, 0.003f, 1f)
                    : new Color(0.012f, 0.03f, 0.032f, 1f);
            for (var y = 0; y < 128; y++)
            {
                for (var x = 0; x < 256; x++)
                {
                    var scanline = y % 4 == 0 ? 0.55f : 1f;
                    var grain = (float)random.NextDouble() * 0.045f;
                    pixels[y * 256 + x] = new Color(
                        (baseColor.r + grain) * scanline,
                        (baseColor.g + grain) * scanline,
                        (baseColor.b + grain) * scanline,
                        1f
                    );
                }
            }

            if (mode == "Static")
            {
                for (var i = 0; i < pixels.Length; i++)
                {
                    var value = (float)random.NextDouble();
                    var scanline = i / 256 % 3 == 0 ? 0.55f : 1f;
                    pixels[i] = new Color(value * scanline, value * scanline, value * scanline, 1f);
                }

                DrawCctvOverlay(pixels, 256, 128, new Color(0.72f, 0.82f, 0.82f, 1f), false);
            }
            else if (mode == "LiveA" || mode == "LiveB")
            {
                var tint =
                    mode == "LiveA"
                        ? new Color(0.38f, 0.82f, 0.88f, 1f)
                        : new Color(0.38f, 0.78f, 0.5f, 1f);
                DrawSurveillanceFeed(pixels, 256, 128, tint, mode == "LiveB");
                DrawCctvOverlay(pixels, 256, 128, tint, true);
            }
            else if (mode == "SignalLost")
            {
                var cold = new Color(0.35f, 0.48f, 0.5f, 1f);
                DrawSurveillanceFeed(pixels, 256, 128, cold, false);
                for (var band = 0; band < 7; band++)
                {
                    var y = 18 + band * 14 + random.Next(-3, 4);
                    FillRect(
                        pixels,
                        256,
                        128,
                        0,
                        y,
                        256,
                        random.Next(2, 6),
                        new Color(0.02f, 0.02f, 0.02f, 1f)
                    );
                }

                var warning = new Color(0.92f, 0.12f, 0.06f, 1f);
                FillRect(pixels, 256, 128, 56, 53, 144, 18, new Color(0.03f, 0.005f, 0.004f, 1f));
                DrawThickLine(pixels, 256, 128, 80, 57, 176, 67, warning, 2);
                DrawThickLine(pixels, 256, 128, 176, 57, 80, 67, warning, 2);
                DrawCctvOverlay(pixels, 256, 128, warning, false);
            }
            else if (mode == "Unknown")
            {
                var tint = new Color(0.62f, 0.24f, 0.2f, 1f);
                DrawSurveillanceFeed(pixels, 256, 128, new Color(0.32f, 0.42f, 0.42f, 1f), true);

                var shadow = new Color(0.005f, 0.004f, 0.004f, 1f);
                FillRect(pixels, 256, 128, 121, 47, 14, 35, shadow);
                FillRect(pixels, 256, 128, 116, 76, 24, 16, shadow);
                DrawThickLine(pixels, 256, 128, 121, 49, 110, 25, shadow, 4);
                DrawThickLine(pixels, 256, 128, 134, 49, 145, 25, shadow, 4);

                DrawThickLine(pixels, 256, 128, 105, 22, 105, 98, tint, 1);
                DrawThickLine(pixels, 256, 128, 150, 22, 150, 98, tint, 1);
                DrawThickLine(pixels, 256, 128, 105, 22, 150, 22, tint, 1);
                DrawThickLine(pixels, 256, 128, 105, 98, 150, 98, tint, 1);
                DrawCctvOverlay(pixels, 256, 128, tint, true);
            }
            else if (mode == "Broken")
            {
                var tint = new Color(0.34f, 0.46f, 0.48f, 1f);
                DrawSurveillanceFeed(pixels, 256, 128, tint, false);
                DrawCctvOverlay(pixels, 256, 128, tint, false);

                var crack = new Color(0.82f, 0.9f, 0.92f, 1f);
                foreach (
                    var target in new[]
                    {
                        new Vector2Int(18, 112),
                        new Vector2Int(236, 104),
                        new Vector2Int(220, 18),
                        new Vector2Int(42, 16),
                    }
                )
                {
                    DrawThickLine(pixels, 256, 128, 130, 64, target.x, target.y, crack, 1);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(false, false);
            EditorUtility.SetDirty(texture);
            return texture;
        }

        private static void DrawSurveillanceFeed(
            Color[] pixels,
            int width,
            int height,
            Color tint,
            bool alternateLayout
        )
        {
            var dark = tint * 0.16f;
            dark.a = 1f;
            var mid = tint * 0.36f;
            mid.a = 1f;
            var bright = tint * 0.72f;
            bright.a = 1f;

            // Shadowy factory corridor: floor, ceiling and walls converge on a vanishing point.
            FillRect(pixels, width, height, 0, 0, width, 42, dark);
            FillRect(pixels, width, height, 0, 91, width, 37, dark * 0.75f);
            DrawThickLine(pixels, width, height, 0, 18, 128, 62, mid, 2);
            DrawThickLine(pixels, width, height, 255, 18, 128, 62, mid, 2);
            DrawThickLine(pixels, width, height, 0, 112, 128, 62, mid, 2);
            DrawThickLine(pixels, width, height, 255, 112, 128, 62, mid, 2);
            DrawThickLine(pixels, width, height, 0, 42, 255, 42, bright, 1);
            DrawThickLine(pixels, width, height, 0, 91, 255, 91, bright, 1);

            // Repeating wall panels and door frames make the image read as an industrial camera feed.
            foreach (var x in new[] { 16, 48, 81, 174, 207, 239 })
            {
                var towardCenter = x < 128 ? x + 18 : x - 18;
                DrawThickLine(pixels, width, height, x, 42, towardCenter, 88, mid, 1);
            }

            var doorX = alternateLayout ? 156 : 112;
            FillRect(pixels, width, height, doorX, 46, 30, 43, dark * 0.45f);
            DrawThickLine(pixels, width, height, doorX, 46, doorX, 89, bright, 2);
            DrawThickLine(pixels, width, height, doorX + 30, 46, doorX + 30, 89, bright, 2);
            DrawThickLine(pixels, width, height, doorX, 89, doorX + 30, 89, bright, 2);

            // Pipes and ceiling lamps.
            DrawThickLine(pixels, width, height, 12, 102, 112, 78, mid, 3);
            DrawThickLine(pixels, width, height, 244, 102, 148, 78, mid, 3);
            FillRect(pixels, width, height, 68, 103, 22, 4, bright);
            FillRect(pixels, width, height, 164, 103, 22, 4, bright);
            FillRect(pixels, width, height, 119, 96, 18, 5, bright * 0.8f);
        }

        private static void DrawCctvOverlay(
            Color[] pixels,
            int width,
            int height,
            Color tint,
            bool recording
        )
        {
            var overlay = tint * 0.9f;
            overlay.a = 1f;

            // Corner brackets and pseudo telemetry bars.
            DrawThickLine(pixels, width, height, 8, 8, 38, 8, overlay, 1);
            DrawThickLine(pixels, width, height, 8, 8, 8, 22, overlay, 1);
            DrawThickLine(pixels, width, height, width - 9, 8, width - 39, 8, overlay, 1);
            DrawThickLine(pixels, width, height, width - 9, 8, width - 9, 22, overlay, 1);
            DrawThickLine(pixels, width, height, 8, height - 9, 38, height - 9, overlay, 1);
            DrawThickLine(pixels, width, height, 8, height - 9, 8, height - 23, overlay, 1);
            DrawThickLine(
                pixels,
                width,
                height,
                width - 9,
                height - 9,
                width - 39,
                height - 9,
                overlay,
                1
            );
            DrawThickLine(
                pixels,
                width,
                height,
                width - 9,
                height - 9,
                width - 9,
                height - 23,
                overlay,
                1
            );

            FillRect(pixels, width, height, 15, 15, 34, 3, overlay);
            FillRect(pixels, width, height, width - 84, 15, 69, 3, overlay);
            FillRect(pixels, width, height, width - 71, height - 19, 56, 3, overlay);

            if (recording)
            {
                var rec = new Color(1f, 0.08f, 0.04f, 1f);
                FillRect(pixels, width, height, 15, height - 22, 7, 7, rec);
                FillRect(pixels, width, height, 27, height - 20, 24, 3, overlay);
            }
        }

        private static void DrawThickLine(
            Color[] pixels,
            int width,
            int height,
            int x0,
            int y0,
            int x1,
            int y1,
            Color color,
            int thickness
        )
        {
            for (var offset = -thickness; offset <= thickness; offset++)
            {
                DrawLine(pixels, width, height, x0 + offset, y0, x1 + offset, y1, color);
                DrawLine(pixels, width, height, x0, y0 + offset, x1, y1 + offset, color);
            }
        }

        private static void FillRect(
            Color[] pixels,
            int width,
            int height,
            int startX,
            int startY,
            int rectWidth,
            int rectHeight,
            Color color
        )
        {
            for (var y = startY; y < Mathf.Min(startY + rectHeight, height); y++)
            {
                for (var x = startX; x < Mathf.Min(startX + rectWidth, width); x++)
                {
                    pixels[y * width + x] = color;
                }
            }
        }

        private static void DrawLine(
            Color[] pixels,
            int width,
            int height,
            int x0,
            int y0,
            int x1,
            int y1,
            Color color
        )
        {
            var dx = Mathf.Abs(x1 - x0);
            var sx = x0 < x1 ? 1 : -1;
            var dy = -Mathf.Abs(y1 - y0);
            var sy = y0 < y1 ? 1 : -1;
            var error = dx + dy;

            while (true)
            {
                if (x0 >= 0 && x0 < width && y0 >= 0 && y0 < height)
                {
                    pixels[y0 * width + x0] = color;
                }

                if (x0 == x1 && y0 == y1)
                {
                    break;
                }

                var twiceError = 2 * error;
                if (twiceError >= dy)
                {
                    error += dy;
                    x0 += sx;
                }

                if (twiceError <= dx)
                {
                    error += dx;
                    y0 += sy;
                }
            }
        }

        private static void BuildControlDesk(Transform parent)
        {
            var desk = LoadPrefab(LongDeskPath);
            var chair = LoadPrefab(ChairPath);
            var pc = LoadPrefab(PcPath);
            var phone = LoadPrefab(PhonePath);
            var keyboard = LoadPrefab(KeyboardPath);
            var papers = LoadPrefab(PapersPath);

            foreach (var x in new[] { 2.2f, 5.35f, 8.5f })
            {
                InstantiateAndCenter(
                    desk,
                    parent,
                    $"ControlDesk_{x:0.0}",
                    new Vector3(x, 0.5f, 5.0f),
                    Vector3.zero,
                    Vector3.one
                );
            }

            var operatorChair01 = InstantiateAndCenter(
                chair,
                parent,
                "OperatorChair_01",
                new Vector3(4.25f, 0.76f, 3.78f),
                new Vector3(0f, 180f, 0f),
                Vector3.one
            );
            ReplaceMeshCollidersWithBox(operatorChair01);

            var operatorChair02 = InstantiateAndCenter(
                chair,
                parent,
                "OperatorChair_02",
                new Vector3(7.85f, 0.76f, 3.72f),
                new Vector3(0f, 166f, 0f),
                Vector3.one
            );
            ReplaceMeshCollidersWithBox(operatorChair02);

            InstantiateAndCenter(
                pc,
                parent,
                "DeskComputer_01",
                new Vector3(2.1f, 1.25f, 4.95f),
                new Vector3(0f, 180f, 0f),
                Vector3.one * 0.9f
            );
            InstantiateAndCenter(
                pc,
                parent,
                "DeskComputer_02",
                new Vector3(8.25f, 1.25f, 4.95f),
                new Vector3(0f, 180f, 0f),
                Vector3.one * 0.9f
            );
            InstantiateAndCenter(
                phone,
                parent,
                "EmergencyPhone",
                new Vector3(9.25f, 1.07f, 4.7f),
                new Vector3(0f, 10f, 0f),
                Vector3.one * 1.25f
            );

            for (var i = 0; i < 3; i++)
            {
                InstantiateAndCenter(
                    keyboard,
                    parent,
                    $"Keyboard_{i + 1:00}",
                    new Vector3(2.8f + i * 2.4f, 1.03f, 4.55f),
                    new Vector3(0f, -3f + i * 4f, 0f),
                    Vector3.one
                );
            }

            InstantiateAndCenter(
                papers,
                parent,
                "PapersPile_01",
                new Vector3(1.15f, 1.05f, 4.62f),
                new Vector3(0f, 16f, 0f),
                Vector3.one * 1.15f
            );
            InstantiateAndCenter(
                papers,
                parent,
                "PapersPile_02",
                new Vector3(7.7f, 1.05f, 4.55f),
                new Vector3(0f, -12f, 0f),
                Vector3.one * 0.9f
            );
        }

        private static void BuildElectronics(Transform parent, Material red, bool office)
        {
            var rack = LoadPrefab(ServerRackPath);
            InstantiateAndCenter(
                rack,
                parent,
                "ServerRack_01",
                new Vector3(11.45f, 1.14f, 5.12f),
                new Vector3(0f, 270f, 0f),
                Vector3.one
            );
            InstantiateAndCenter(
                rack,
                parent,
                "ServerRack_02",
                new Vector3(11.45f, 1.14f, 4.35f),
                new Vector3(0f, 270f, 0f),
                Vector3.one
            );
            InstantiateAndCenter(
                rack,
                parent,
                office ? "ServerRack_03" : "ServerRack_03_Broken",
                new Vector3(11.45f, 1.14f, 3.58f),
                office ? new Vector3(0f, 270f, 0f) : new Vector3(0f, 266f, 4f),
                Vector3.one
            );

            for (var i = 0; i < 7; i++)
            {
                var indicator = CreatePanel(
                    $"ServerLED_{i + 1:00}",
                    parent,
                    new Vector3(11.07f, 0.65f + i * 0.24f, 3.58f + (i % 3) * 0.76f),
                    new Vector3(0.025f, 0.025f, 0.06f),
                    red
                );
                indicator.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            }
        }

        private static void BuildLighting(Transform parent, Material cyan, Material red)
        {
            var fluorescent = LoadPrefab(FluorescentPath);
            InstantiateAndCenter(
                fluorescent,
                parent,
                "Fluorescent_Failing_01",
                new Vector3(5.8f, 5.72f, 4.9f),
                new Vector3(0f, 0f, 0f),
                Vector3.one
            );

            CreateLight(
                parent,
                "CCTV_CyanFill",
                new Vector3(5.55f, 3.45f, 4.35f),
                new Color(0.05f, 0.72f, 0.78f),
                0.9f,
                4.6f,
                LightType.Point
            );

            var redFixture = CreatePanel(
                "EmergencyLightFixture",
                parent,
                new Vector3(11.84f, 3.65f, 1.25f),
                new Vector3(0.07f, 0.42f, 0.28f),
                red
            );
            redFixture.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

            var emergency = CreateLight(
                parent,
                "Emergency_RedFlicker",
                new Vector3(11.45f, 3.65f, 1.25f),
                new Color(1f, 0.025f, 0.01f),
                2.4f,
                5.5f,
                LightType.Point
            );
            emergency.AddComponent<SecurityRoomLightFlicker>();

            CreateLight(
                parent,
                "Desk_WarmPool",
                new Vector3(3.0f, 2.3f, 4.2f),
                new Color(1f, 0.43f, 0.16f),
                0.38f,
                3.0f,
                LightType.Point
            );

            _ = cyan;
        }

        // 오피스 천장은 4 m라 호러(6 m) 기준 모니터 벽(랙 꼭대기 약 4.8 m)이 뚫고 나간다.
        // 랙 선반 높이를 기준점으로 고르게 줄여 선반은 책상 위 그대로 두고 꼭대기만 천장 아래로 내린다.
        private const float OfficeMonitorWallScale = 0.72f;
        private static readonly Vector3 _officeMonitorWallPivot = new Vector3(5.98f, 1.72f, 5.7f);

        private static void FitUnderOfficeCeiling(Transform cctv)
        {
            cctv.localPosition = _officeMonitorWallPivot * (1f - OfficeMonitorWallScale);
            cctv.localScale = Vector3.one * OfficeMonitorWallScale;
        }

        // 깜빡임·빨간 비상등 없이 일정하게 밝은 흰 형광등. 책상 위만 조금 따뜻하게 둔다.
        private static void BuildOfficeLighting(Transform parent)
        {
            var fluorescent = LoadPrefab(FluorescentPath);
            foreach (var x in new[] { 3.4f, 8.4f })
            {
                InstantiateAndCenter(
                    fluorescent,
                    parent,
                    $"Fluorescent_{(x < 6f ? 1 : 2):00}",
                    new Vector3(x, 3.66f, 3.4f),
                    Vector3.zero,
                    Vector3.one
                );
                CreateLight(
                    parent,
                    $"Office_CeilingWhite_{(x < 6f ? 1 : 2):00}",
                    new Vector3(x, 3.3f, 3.4f),
                    new Color(0.93f, 0.96f, 1f),
                    1.6f,
                    8.5f,
                    LightType.Point
                );
            }

            CreateLight(
                parent,
                "Desk_WarmPool",
                new Vector3(3.0f, 2.3f, 4.2f),
                new Color(1f, 0.82f, 0.62f),
                0.35f,
                3.0f,
                LightType.Point
            );
        }

        private static void BuildAmbientAudio(Transform parent)
        {
            var staticAudio = CreateAudioSlot(
                parent,
                "SFX_CCTVStatic_01",
                new Vector3(5.5f, 3.3f, 5.0f),
                0.10f,
                1.5f,
                10.5f
            );
            var staticSource = staticAudio.GetComponent<AudioSource>();
            staticSource.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(CctvStaticAudioPath);
            staticSource.playOnAwake = staticSource.clip != null;
            CreateAudioSlot(
                parent,
                "SFX_ServerFan_01",
                new Vector3(11.2f, 1.4f, 4.4f),
                0.12f,
                1.0f,
                6f
            );
            CreateAudioSlot(
                parent,
                "SFX_ElectricalHum_01",
                new Vector3(6.0f, 5.4f, 4.7f),
                0.08f,
                1.0f,
                7f
            );
            CreateAudioSlot(
                parent,
                "SFX_WarningBeep_01",
                new Vector3(11.4f, 3.5f, 1.25f),
                0.10f,
                1.0f,
                5f
            );
        }

        private static GameObject CreateAudioSlot(
            Transform parent,
            string name,
            Vector3 position,
            float volume,
            float minDistance,
            float maxDistance
        )
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;

            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.volume = volume;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = minDistance;
            source.maxDistance = maxDistance;
            go.AddComponent<AudioVolumeBinding>();
            return go;
        }

        private static void BuildTestScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = "SecurityControlRoomTest";

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(OutputPrefabPath);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.name = "SecurityControlRoom_A";

            var cameraObject = new GameObject("Preview Camera");
            var camera = cameraObject.AddComponent<Camera>();
            cameraObject.tag = "MainCamera";
            camera.fieldOfView = 62f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 60f;
            cameraObject.transform.position = new Vector3(6f, 2.15f, 0.85f);
            cameraObject.transform.LookAt(new Vector3(6.0f, 2.55f, 5.0f));

            var listener = cameraObject.AddComponent<AudioListener>();
            listener.enabled = true;

            EditorSceneManager.SaveScene(scene, TestScenePath);
        }

        private static void RemoveExistingDecoration(Transform root)
        {
            foreach (
                var groupName in new[]
                {
                    "Props",
                    "Lights",
                    "Environment",
                    "CCTV",
                    "ControlDesk",
                    "Electronics",
                    "Lighting",
                    "AmbientAudio",
                }
            )
            {
                var existing = root.Find(groupName);
                if (existing != null)
                {
                    UnityEngine.Object.DestroyImmediate(existing.gameObject);
                }
            }
        }

        private static Transform CreateGroup(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static GameObject InstantiateAndCenter(
            GameObject prefab,
            Transform parent,
            string name,
            Vector3 desiredCenter,
            Vector3 localEulerAngles,
            Vector3 localScale
        )
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.name = name;
            instance.transform.SetParent(parent, false);
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.Euler(localEulerAngles);
            instance.transform.localScale = localScale;
            ConvertInstanceMaterials(instance);

            var renderers = instance.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length > 0)
            {
                var bounds = renderers[0].bounds;
                foreach (var renderer in renderers)
                {
                    bounds.Encapsulate(renderer.bounds);
                }

                instance.transform.position += desiredCenter - bounds.center;
            }
            else
            {
                instance.transform.localPosition = desiredCenter;
            }

            return instance;
        }

        private static void ReplaceMeshCollidersWithBox(GameObject instance)
        {
            if (instance == null)
            {
                return;
            }

            var meshFilter = instance.GetComponent<MeshFilter>();
            foreach (var meshCollider in instance.GetComponentsInChildren<MeshCollider>(true))
            {
                UnityEngine.Object.DestroyImmediate(meshCollider);
            }

            if (meshFilter == null || meshFilter.sharedMesh == null)
            {
                return;
            }

            var boxCollider = instance.GetComponent<BoxCollider>();
            if (boxCollider == null)
            {
                boxCollider = instance.AddComponent<BoxCollider>();
            }

            boxCollider.center = meshFilter.sharedMesh.bounds.center;
            boxCollider.size = meshFilter.sharedMesh.bounds.size;
        }

        private static GameObject CreatePanel(
            string name,
            Transform parent,
            Vector3 localPosition,
            Vector3 localScale,
            Material material
        )
        {
            var panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            panel.name = name;
            panel.transform.SetParent(parent, false);
            panel.transform.localPosition = localPosition;
            panel.transform.localScale = localScale;
            var collider = panel.GetComponent<Collider>();
            if (collider != null)
            {
                UnityEngine.Object.DestroyImmediate(collider);
            }

            panel.GetComponent<Renderer>().sharedMaterial = material;
            return panel;
        }

        private static GameObject CreateLight(
            Transform parent,
            string name,
            Vector3 position,
            Color color,
            float intensity,
            float range,
            LightType type
        )
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            var light = go.AddComponent<Light>();
            light.type = type;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.Soft;
            return go;
        }

        private static void CreateCable(
            Transform parent,
            string name,
            Vector3 start,
            Vector3 end,
            float radius,
            Material overrideMaterial = null
        )
        {
            var cable = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cable.name = name;
            cable.transform.SetParent(parent, false);

            var direction = end - start;
            cable.transform.localPosition = (start + end) * 0.5f;
            cable.transform.localRotation = Quaternion.FromToRotation(
                Vector3.up,
                direction.normalized
            );
            cable.transform.localScale = new Vector3(radius, direction.magnitude * 0.5f, radius);

            var collider = cable.GetComponent<Collider>();
            if (collider != null)
            {
                UnityEngine.Object.DestroyImmediate(collider);
            }

            var renderer = cable.GetComponent<Renderer>();
            var material =
                overrideMaterial
                ?? AssetDatabase.LoadAssetAtPath<Material>(
                    "Assets/ThirdParty/OfficeAndPoliceStation/Materials/Metal_Cleantiled.mat"
                );
            if (material != null)
            {
                renderer.sharedMaterial = material;
            }
        }

        private static void ConvertInstanceMaterials(GameObject instance)
        {
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                var changed = false;
                for (var i = 0; i < materials.Length; i++)
                {
                    var source = materials[i];
                    if (
                        source == null
                        || (
                            source.shader != null
                            && source.shader.name.StartsWith(
                                "Universal Render Pipeline/",
                                StringComparison.Ordinal
                            )
                        )
                    )
                    {
                        continue;
                    }

                    materials[i] = GetOrCreateUrpMaterialCopy(source);
                    changed = true;
                }

                if (changed)
                {
                    renderer.sharedMaterials = materials;
                }
            }
        }

        private static Material GetOrCreateUrpMaterialCopy(Material source)
        {
            var sourcePath = AssetDatabase.GetAssetPath(source);
            var guid = string.IsNullOrEmpty(sourcePath)
                ? source.GetInstanceID().ToString()
                : AssetDatabase.AssetPathToGUID(sourcePath);
            var safeName = string.Concat(source.name.Split(Path.GetInvalidFileNameChars()));
            var targetPath =
                $"{MaterialFolder}/Converted/{safeName}_{guid.Substring(0, Mathf.Min(8, guid.Length))}.mat";
            var converted = AssetDatabase.LoadAssetAtPath<Material>(targetPath);
            if (converted != null)
            {
                return converted;
            }

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                throw new InvalidOperationException("URP/Lit 셰이더를 찾지 못했습니다.");
            }

            converted = new Material(shader) { name = source.name + "_URP" };

            var baseTexture = ReadTexture(source, "_BaseMap", "_MainTex");
            if (baseTexture != null)
            {
                converted.SetTexture("_BaseMap", baseTexture);
            }

            converted.SetColor(
                "_BaseColor",
                ReadColor(source, "_BaseColor", "_Color", Color.white)
            );

            var normalTexture = ReadTexture(source, "_BumpMap", "_NormalMap");
            if (normalTexture != null)
            {
                converted.SetTexture("_BumpMap", normalTexture);
                converted.EnableKeyword("_NORMALMAP");
            }

            if (source.HasProperty("_Metallic"))
            {
                converted.SetFloat("_Metallic", source.GetFloat("_Metallic"));
            }

            if (source.HasProperty("_Smoothness"))
            {
                converted.SetFloat("_Smoothness", source.GetFloat("_Smoothness"));
            }
            else if (source.HasProperty("_Glossiness"))
            {
                converted.SetFloat("_Smoothness", source.GetFloat("_Glossiness"));
            }

            var emissionTexture = ReadTexture(source, "_EmissionMap");
            var emission = ReadColor(source, "_EmissionColor", string.Empty, Color.black);
            if (emissionTexture != null || emission.maxColorComponent > 0.01f)
            {
                if (emissionTexture != null)
                {
                    converted.SetTexture("_EmissionMap", emissionTexture);
                }

                converted.SetColor("_EmissionColor", emission);
                converted.EnableKeyword("_EMISSION");
            }

            AssetDatabase.CreateAsset(converted, targetPath);
            return converted;
        }

        private static Texture ReadTexture(Material source, params string[] propertyNames)
        {
            foreach (var propertyName in propertyNames)
            {
                if (!string.IsNullOrEmpty(propertyName) && source.HasProperty(propertyName))
                {
                    var texture = source.GetTexture(propertyName);
                    if (texture != null)
                    {
                        return texture;
                    }
                }
            }

            return null;
        }

        private static Color ReadColor(
            Material source,
            string primary,
            string secondary,
            Color fallback
        )
        {
            if (!string.IsNullOrEmpty(primary) && source.HasProperty(primary))
            {
                return source.GetColor(primary);
            }

            if (!string.IsNullOrEmpty(secondary) && source.HasProperty(secondary))
            {
                return source.GetColor(secondary);
            }

            return fallback;
        }

        private static Material CreateOrUpdateEmissiveMaterial(
            string path,
            Color baseColor,
            Color emissionColor,
            Texture texture = null
        )
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null)
                {
                    throw new InvalidOperationException("URP/Lit 셰이더를 찾지 못했습니다.");
                }

                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", baseColor);
            material.SetColor("_EmissionColor", emissionColor);
            if (texture != null)
            {
                material.SetTexture("_BaseMap", texture);
                material.SetTexture("_EmissionMap", texture);
            }
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static GameObject LoadPrefab(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                throw new FileNotFoundException($"필수 프리팹을 찾지 못했습니다: {path}");
            }

            return prefab;
        }

        private static void EnsureRequiredAssets()
        {
            foreach (
                var path in new[]
                {
                    BaseRoomPath,
                    CrtPrefabPath,
                    LongDeskPath,
                    ChairPath,
                    ServerRackPath,
                    PcPath,
                    PhonePath,
                    KeyboardPath,
                    PapersPath,
                    FluorescentPath,
                }
            )
            {
                if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(path) == null)
                {
                    throw new FileNotFoundException(
                        $"[SecurityControlRoom] 필요한 에셋이 Import되어 있지 않습니다: {path}"
                    );
                }
            }
        }

        private static void EnsureFolder(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            var normalized = path.Replace('\\', '/');
            var parent = Path.GetDirectoryName(normalized)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent))
            {
                EnsureFolder(parent);
            }

            var name = Path.GetFileName(normalized);
            if (!AssetDatabase.IsValidFolder(normalized) && !string.IsNullOrEmpty(parent))
            {
                AssetDatabase.CreateFolder(parent, name);
            }
        }

        private static List<Transform> FindNamedChildren(Transform root, string prefix)
        {
            var result = new List<Transform>();
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name.StartsWith(prefix, StringComparison.Ordinal))
                {
                    result.Add(child);
                }
            }

            return result;
        }

        private static void Require(bool condition, string message, ICollection<string> failures)
        {
            if (!condition)
            {
                failures.Add(message);
            }
        }
    }
}
