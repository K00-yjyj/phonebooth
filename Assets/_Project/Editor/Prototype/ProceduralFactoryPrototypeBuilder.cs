using System;
using System.Collections.Generic;
using PhoneBooth.MapGeneration;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class ProceduralFactoryPrototypeBuilder
{
    private const string DataFolder = "Assets/_Project/Data/Rooms/Prototype";
    private const string EnvironmentFolder = "Assets/_Project/Prefabs/Environment/Prototype";
    private const string MaterialFolder = "Assets/_Project/Art/Materials/Prototype";
    private const string RoomFolder = "Assets/_Project/Prefabs/Rooms/Prototype";
    private const string SceneFolder = "Assets/_Project/Scenes/Sandbox";

    private const string SettingsPath = DataFolder + "/ProceduralFactoryPrototypeSettings.asset";
    private const string CorridorPath = EnvironmentFolder + "/PrototypeCorridor.prefab";
    private const string TelephonePath = EnvironmentFolder + "/PrototypeTelephone.prefab";
    private const string ScenePath = SceneFolder + "/ProceduralFactoryPrototype.unity";

    private const string SciFiCorridorPath =
        "Assets/SciFi Warehouse Kit/Prefabs/Structures/Corridors/Corridor Passthrough.prefab";
    private const string SciFiFloorPath =
        "Assets/SciFi Warehouse Kit/Prefabs/Structures/Floor/Floor Tile 01.prefab";
    private const string SciFiShelfPath =
        "Assets/SciFi Warehouse Kit/Prefabs/Props/Shelves/Shelf Variation 01.prefab";
    private const string SciFiFuseboxPath =
        "Assets/SciFi Warehouse Kit/Prefabs/Structures/Structure Props/Fusebox 01.prefab";
    private const string SciFiPalletPath =
        "Assets/SciFi Warehouse Kit/Prefabs/Props/Crates Barrels Pallets/Pallet Variations/Pallet Variation 03.prefab";
    private const string PhoneBoxPath =
        "Assets/danthaigames/DS UK Public Telephone/Prefabs/UK Phone Box Distressed.prefab";
    private const string AirductPath =
        "Assets/Airduct BMT/_Prefabs/Airduct/AirductStraight00.prefab";
    private const string TankPath =
        "Assets/AssetsStore/Industrial_tanks/Assets/Prefabs/cistern_big_rust.prefab";
    private const string LockerPath = "Assets/Locker_HQ/Prefabs/locker_rusty_a.prefab";

    [MenuItem("Tools/PHONE BOOTH/Build Procedural Factory Prototype")]
    public static void Build()
    {
        EnsureFolder(DataFolder);
        EnsureFolder(EnvironmentFolder);
        EnsureFolder(MaterialFolder);
        EnsureFolder(RoomFolder);
        EnsureFolder(SceneFolder);

        Material floorMaterial = CreateOrUpdateMaterial(
            MaterialFolder + "/PrototypeFloor.mat",
            new Color(0.12f, 0.13f, 0.14f),
            0.25f,
            0.3f
        );
        Material wallMaterial = CreateOrUpdateMaterial(
            MaterialFolder + "/PrototypeWall.mat",
            new Color(0.22f, 0.23f, 0.21f),
            0.1f,
            0.2f
        );
        Material blockerMaterial = CreateOrUpdateMaterial(
            MaterialFolder + "/PrototypeDoorBlocker.mat",
            new Color(0.16f, 0.08f, 0.04f),
            0.35f,
            0.25f
        );

        GameObject corridorPrefab = BuildCorridorPrefab();
        GameObject telephonePrefab = BuildTelephonePrefab();
        var rooms = new List<RoomDefinition>
        {
            BuildRoomPrefab(RoomType.Warehouse, floorMaterial, wallMaterial, blockerMaterial),
            BuildRoomPrefab(RoomType.MachineRoom, floorMaterial, wallMaterial, blockerMaterial),
            BuildRoomPrefab(RoomType.ElectricalRoom, floorMaterial, wallMaterial, blockerMaterial),
            BuildRoomPrefab(RoomType.Office, floorMaterial, wallMaterial, blockerMaterial),
            BuildRoomPrefab(RoomType.ProductionRoom, floorMaterial, wallMaterial, blockerMaterial),
        };
        RoomDefinition elevator = BuildRoomPrefab(
            RoomType.ElevatorStart,
            floorMaterial,
            wallMaterial,
            blockerMaterial
        );

        MapGenerationSettings settings = CreateOrUpdateSettings(
            elevator,
            rooms,
            corridorPrefab,
            telephonePrefab
        );
        BuildScene(settings);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[ProceduralMap] 프로토타입 생성 완료: {ScenePath}");
    }

    private static GameObject BuildCorridorPrefab()
    {
        var root = new GameObject("PrototypeCorridor");
        Transform functionalRoot = CreateChild(root.transform, "FunctionalRoot");
        CreateCollider(
            functionalRoot,
            "FloorCollider",
            new Vector3(0f, -0.1f, 0f),
            new Vector3(6f, 0.2f, 6f)
        );
        CreateCollider(
            functionalRoot,
            "LeftWallCollider",
            new Vector3(-2.85f, 1.8f, 0f),
            new Vector3(0.3f, 3.6f, 6f)
        );
        CreateCollider(
            functionalRoot,
            "RightWallCollider",
            new Vector3(2.85f, 1.8f, 0f),
            new Vector3(0.3f, 3.6f, 6f)
        );

        Transform visualRoot = CreateChild(root.transform, "VisualRoot");
        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(SciFiCorridorPath);
        GameObject visual = InstantiateVisual(source, visualRoot, "SciFiCorridorVisual");
        if (visual != null)
        {
            visual.transform.localPosition = new Vector3(-3f, 0f, -3f);
        }

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, CorridorPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static GameObject BuildTelephonePrefab()
    {
        var root = new GameObject("PrototypeTelephone");
        CreateCollider(
            root.transform,
            "LeftWallCollider",
            new Vector3(-0.52f, 1.25f, 0f),
            new Vector3(0.08f, 2.5f, 1.1f)
        );
        CreateCollider(
            root.transform,
            "RightWallCollider",
            new Vector3(0.52f, 1.25f, 0f),
            new Vector3(0.08f, 2.5f, 1.1f)
        );
        CreateCollider(
            root.transform,
            "BackWallCollider",
            new Vector3(0f, 1.25f, -0.52f),
            new Vector3(1.1f, 2.5f, 0.08f)
        );

        Transform visualRoot = CreateChild(root.transform, "VisualRoot");
        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(PhoneBoxPath);
        GameObject visual = InstantiateVisual(source, visualRoot, "DistressedPhoneBoxVisual");
        if (visual != null)
        {
            visual.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            foreach (Transform child in visual.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == "Door")
                {
                    child.gameObject.SetActive(false);
                }
            }

            foreach (Light phoneLight in visual.GetComponentsInChildren<Light>(true))
            {
                phoneLight.intensity = 1.2f;
                phoneLight.range = 3f;
                phoneLight.shadows = LightShadows.None;
            }
        }

        Transform interactionPoint = CreateChild(root.transform, "InteractionPoint");
        interactionPoint.localPosition = new Vector3(0f, 1.1f, 0.1f);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, TelephonePath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static RoomDefinition BuildRoomPrefab(
        RoomType roomType,
        Material floorMaterial,
        Material wallMaterial,
        Material blockerMaterial
    )
    {
        var root = new GameObject($"Prototype{roomType}");
        RoomDefinition room = root.AddComponent<RoomDefinition>();
        room.ConfigurePrototype(roomType);

        Transform functionalRoot = CreateChild(root.transform, "FunctionalRoot");
        CreateCollider(
            functionalRoot,
            "FloorCollider",
            new Vector3(0f, -0.1f, 0f),
            new Vector3(12f, 0.2f, 12f)
        );
        BuildRoomWalls(functionalRoot, wallMaterial, blockerMaterial, root.transform);
        BuildSpawnPoints(root.transform, roomType);

        Transform visualRoot = CreateChild(root.transform, "VisualRoot");
        AddFloorVisuals(visualRoot);
        AddRoomVisuals(visualRoot, roomType);
        AddWarmLight(root.transform, roomType);

        room.ConfigurePrototype(roomType);
        string path = RoomFolder + $"/Prototype{roomType}.prefab";
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab.GetComponent<RoomDefinition>();
    }

    private static void BuildRoomWalls(
        Transform functionalRoot,
        Material wallMaterial,
        Material blockerMaterial,
        Transform roomRoot
    )
    {
        Transform doorRoot = CreateChild(roomRoot, "DoorPoints");
        BuildWallWithDoor(
            functionalRoot,
            doorRoot,
            DoorDirection.North,
            new Vector3(0f, 0f, 6f),
            0f,
            wallMaterial,
            blockerMaterial
        );
        BuildWallWithDoor(
            functionalRoot,
            doorRoot,
            DoorDirection.East,
            new Vector3(6f, 0f, 0f),
            90f,
            wallMaterial,
            blockerMaterial
        );
        BuildWallWithDoor(
            functionalRoot,
            doorRoot,
            DoorDirection.South,
            new Vector3(0f, 0f, -6f),
            180f,
            wallMaterial,
            blockerMaterial
        );
        BuildWallWithDoor(
            functionalRoot,
            doorRoot,
            DoorDirection.West,
            new Vector3(-6f, 0f, 0f),
            270f,
            wallMaterial,
            blockerMaterial
        );
    }

    private static void BuildWallWithDoor(
        Transform functionalRoot,
        Transform doorRoot,
        DoorDirection direction,
        Vector3 doorPosition,
        float yaw,
        Material wallMaterial,
        Material blockerMaterial
    )
    {
        bool horizontal = direction == DoorDirection.North || direction == DoorDirection.South;
        Vector3 firstPosition;
        Vector3 secondPosition;
        Vector3 segmentScale;
        Vector3 blockerScale;

        if (horizontal)
        {
            firstPosition = doorPosition + new Vector3(-3.75f, 1.8f, 0f);
            secondPosition = doorPosition + new Vector3(3.75f, 1.8f, 0f);
            segmentScale = new Vector3(4.5f, 3.6f, 0.3f);
            blockerScale = new Vector3(3f, 3.6f, 0.3f);
        }
        else
        {
            firstPosition = doorPosition + new Vector3(0f, 1.8f, -3.75f);
            secondPosition = doorPosition + new Vector3(0f, 1.8f, 3.75f);
            segmentScale = new Vector3(0.3f, 3.6f, 4.5f);
            blockerScale = new Vector3(0.3f, 3.6f, 3f);
        }

        CreateCube(functionalRoot, $"{direction}WallA", firstPosition, segmentScale, wallMaterial);
        CreateCube(functionalRoot, $"{direction}WallB", secondPosition, segmentScale, wallMaterial);
        GameObject blocker = CreateCube(
            functionalRoot,
            $"{direction}DoorBlocker",
            doorPosition + Vector3.up * 1.8f,
            blockerScale,
            blockerMaterial
        );

        Transform point = CreateChild(doorRoot, $"{direction}DoorPoint");
        point.localPosition = doorPosition;
        point.localRotation = Quaternion.Euler(0f, yaw, 0f);
        point.gameObject.AddComponent<DoorPoint>().Configure(direction, blocker);
    }

    private static void BuildSpawnPoints(Transform root, RoomType roomType)
    {
        Transform spawnRoot = CreateChild(root, "SpawnPoints");
        CreateSpawnPoint(spawnRoot, SpawnPointType.Telephone, new Vector3(-4.5f, 0f, -4.2f), 45f);
        CreateSpawnPoint(spawnRoot, SpawnPointType.Item, new Vector3(-3f, 0.15f, 2f), 0f);
        CreateSpawnPoint(spawnRoot, SpawnPointType.Mission, new Vector3(3f, 0.15f, 2f), 0f);
        CreateSpawnPoint(spawnRoot, SpawnPointType.Monster, new Vector3(0f, 0.15f, -2.5f), 0f);
        CreateSpawnPoint(
            spawnRoot,
            SpawnPointType.MonsterVent,
            new Vector3(4.5f, 2.4f, 4.5f),
            180f
        );

        if (roomType == RoomType.ElevatorStart)
        {
            CreateSpawnPoint(spawnRoot, SpawnPointType.Player, new Vector3(0f, 0.1f, 0f), 0f);
        }
    }

    private static void CreateSpawnPoint(
        Transform parent,
        SpawnPointType type,
        Vector3 localPosition,
        float yaw
    )
    {
        Transform marker = CreateChild(parent, type + "SpawnPoint");
        marker.localPosition = localPosition;
        marker.localRotation = Quaternion.Euler(0f, yaw, 0f);
        marker.gameObject.AddComponent<SpawnPointMarker>().Configure(type);
    }

    private static void AddFloorVisuals(Transform visualRoot)
    {
        GameObject floorTile = AssetDatabase.LoadAssetAtPath<GameObject>(SciFiFloorPath);
        Vector3[] offsets =
        {
            new Vector3(-6f, 0f, -6f),
            new Vector3(0f, 0f, -6f),
            new Vector3(-6f, 0f, 0f),
            Vector3.zero,
        };

        for (int index = 0; index < offsets.Length; index++)
        {
            GameObject visual = InstantiateVisual(floorTile, visualRoot, $"FloorVisual{index + 1}");
            if (visual != null)
            {
                visual.transform.localPosition = offsets[index];
            }
        }
    }

    private static void AddRoomVisuals(Transform visualRoot, RoomType roomType)
    {
        switch (roomType)
        {
            case RoomType.Warehouse:
                AddProp(visualRoot, LockerPath, new Vector3(-4.7f, 0f, 3.7f), 180f, "RustyLocker");
                AddProp(visualRoot, SciFiShelfPath, new Vector3(4.5f, 0f, 3.5f), 180f, "Shelf");
                break;
            case RoomType.MachineRoom:
                AddProp(
                    visualRoot,
                    TankPath,
                    new Vector3(-3.5f, 0f, 2.5f),
                    0f,
                    "IndustrialTankA",
                    true
                );
                AddProp(
                    visualRoot,
                    TankPath,
                    new Vector3(3.5f, 0f, 2.5f),
                    0f,
                    "IndustrialTankB",
                    true
                );
                break;
            case RoomType.ElectricalRoom:
                AddProp(
                    visualRoot,
                    SciFiFuseboxPath,
                    new Vector3(0f, 1.1f, 5.65f),
                    180f,
                    "Fusebox"
                );
                AddVentVisual(visualRoot);
                break;
            case RoomType.Office:
                AddProp(visualRoot, LockerPath, new Vector3(4.7f, 0f, 3.7f), 180f, "OfficeLocker");
                AddProp(
                    visualRoot,
                    SciFiShelfPath,
                    new Vector3(-4.5f, 0f, 3.5f),
                    180f,
                    "OfficeShelf"
                );
                break;
            case RoomType.ProductionRoom:
                AddProp(visualRoot, SciFiPalletPath, new Vector3(-3.5f, 0f, 2.5f), 20f, "Pallet");
                AddProp(
                    visualRoot,
                    TankPath,
                    new Vector3(3.5f, 0f, 2.5f),
                    0f,
                    "ProductionTank",
                    true
                );
                break;
            case RoomType.ElevatorStart:
                AddProp(
                    visualRoot,
                    SciFiFuseboxPath,
                    new Vector3(4.8f, 1.1f, 5.65f),
                    180f,
                    "ElevatorControl"
                );
                break;
            default:
                break;
        }
    }

    private static void AddVentVisual(Transform visualRoot)
    {
        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(AirductPath);
        GameObject visual = InstantiateVisual(source, visualRoot, "AirductVisual");
        if (visual == null)
        {
            return;
        }

        visual.transform.localPosition = new Vector3(3.8f, 2.4f, 4.8f);
        visual.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
        visual.transform.localScale = Vector3.one * 0.6f;
    }

    private static void AddProp(
        Transform parent,
        string assetPath,
        Vector3 localPosition,
        float yaw,
        string name,
        bool addFallbackCollider = false
    )
    {
        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        GameObject visual = InstantiateVisual(source, parent, name, false);
        if (visual == null)
        {
            return;
        }

        visual.transform.localPosition = localPosition;
        visual.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

        if (addFallbackCollider && visual.GetComponentInChildren<Collider>() == null)
        {
            Transform colliderRoot = CreateChild(parent, $"{name}Collider");
            colliderRoot.localPosition = localPosition;
            colliderRoot.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var collider = colliderRoot.gameObject.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, 1.5f, 0f);
            collider.size = new Vector3(2.5f, 3f, 2.5f);
        }
    }

    private static void AddWarmLight(Transform roomRoot, RoomType roomType)
    {
        Transform lightTransform = CreateChild(roomRoot, "WarmCeilingLight");
        lightTransform.localPosition = new Vector3(0f, 3.2f, 0f);
        var light = lightTransform.gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.72f, 0.42f);
        light.intensity = roomType == RoomType.ElevatorStart ? 1.7f : 1.25f;
        light.range = 8f;
        light.shadows = LightShadows.None;
    }

    private static MapGenerationSettings CreateOrUpdateSettings(
        RoomDefinition elevator,
        IReadOnlyList<RoomDefinition> rooms,
        GameObject corridor,
        GameObject telephone
    )
    {
        MapGenerationSettings settings = AssetDatabase.LoadAssetAtPath<MapGenerationSettings>(
            SettingsPath
        );
        if (settings == null)
        {
            settings = ScriptableObject.CreateInstance<MapGenerationSettings>();
            AssetDatabase.CreateAsset(settings, SettingsPath);
        }

        var serialized = new SerializedObject(settings);
        serialized.FindProperty("_roomSize").floatValue = 12f;
        serialized.FindProperty("_corridorLength").floatValue = 6f;
        serialized.FindProperty("_maxGenerationAttempts").intValue = 8;
        serialized.FindProperty("_elevatorStartPrefab").objectReferenceValue = elevator;
        serialized.FindProperty("_corridorPrefab").objectReferenceValue = corridor;
        serialized.FindProperty("_telephonePrefab").objectReferenceValue = telephone;

        SerializedProperty roomPrefabs = serialized.FindProperty("_roomPrefabs");
        roomPrefabs.arraySize = rooms.Count;
        for (int index = 0; index < rooms.Count; index++)
        {
            roomPrefabs.GetArrayElementAtIndex(index).objectReferenceValue = rooms[index];
        }

        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(settings);
        return settings;
    }

    private static void BuildScene(MapGenerationSettings settings)
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        scene.name = "ProceduralFactoryPrototype";

        var generatorObject = new GameObject("ProceduralFactoryGenerator");
        ProceduralFactoryGenerator generator =
            generatorObject.AddComponent<ProceduralFactoryGenerator>();
        var generatorSerialized = new SerializedObject(generator);
        generatorSerialized.FindProperty("_settings").objectReferenceValue = settings;
        generatorSerialized.FindProperty("_seed").intValue = 12345;
        generatorSerialized.FindProperty("_roomCount").intValue = 7;
        generatorSerialized.FindProperty("_generateOnStart").boolValue = true;
        generatorSerialized.ApplyModifiedPropertiesWithoutUndo();

        CreatePlayer();

        var debugObject = new GameObject("PrototypeDebugOverlay");
        PrototypeMapDebugOverlay overlay = debugObject.AddComponent<PrototypeMapDebugOverlay>();
        var overlaySerialized = new SerializedObject(overlay);
        overlaySerialized.FindProperty("_generator").objectReferenceValue = generator;
        overlaySerialized.ApplyModifiedPropertiesWithoutUndo();

        var lightObject = new GameObject("AmbientDirectionalLight");
        lightObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        var light = lightObject.AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = new Color(0.45f, 0.5f, 0.6f);
        light.intensity = 0.18f;
        light.shadows = LightShadows.None;

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.025f, 0.03f, 0.04f);
        RenderSettings.fog = true;
        RenderSettings.fogColor = new Color(0.025f, 0.03f, 0.035f);
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.012f;

        EditorSceneManager.SaveScene(scene, ScenePath);
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
    }

    private static void CreatePlayer()
    {
        var player = new GameObject("PrototypePlayer");
        player.transform.position = new Vector3(0f, 0.08f, 0f);
        var controller = player.AddComponent<CharacterController>();
        controller.height = 1.8f;
        controller.radius = 0.35f;
        controller.center = new Vector3(0f, 0.9f, 0f);
        controller.stepOffset = 0.3f;

        Transform cameraTransform = CreateChild(player.transform, "ViewCamera");
        cameraTransform.localPosition = new Vector3(0f, 1.62f, 0f);
        var camera = cameraTransform.gameObject.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.01f, 0.012f, 0.016f);
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 120f;
        cameraTransform.gameObject.AddComponent<AudioListener>();

        PrototypeFirstPersonController movement =
            player.AddComponent<PrototypeFirstPersonController>();
        var serialized = new SerializedObject(movement);
        serialized.FindProperty("_viewCamera").objectReferenceValue = camera;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Material CreateOrUpdateMaterial(
        string path,
        Color color,
        float metallic,
        float smoothness
    )
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Standard"));
            AssetDatabase.CreateAsset(material, path);
        }

        material.color = color;
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Glossiness", smoothness);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static GameObject CreateCube(
        Transform parent,
        string name,
        Vector3 localPosition,
        Vector3 localScale,
        Material material
    )
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = name;
        cube.transform.SetParent(parent, false);
        cube.transform.localPosition = localPosition;
        cube.transform.localScale = localScale;
        cube.GetComponent<MeshRenderer>().sharedMaterial = material;
        return cube;
    }

    private static Transform CreateChild(Transform parent, string name)
    {
        var child = new GameObject(name);
        child.transform.SetParent(parent, false);
        return child.transform;
    }

    private static void CreateCollider(Transform parent, string name, Vector3 center, Vector3 size)
    {
        Transform colliderRoot = CreateChild(parent, name);
        var collider = colliderRoot.gameObject.AddComponent<BoxCollider>();
        collider.center = center;
        collider.size = size;
    }

    private static GameObject InstantiateVisual(
        GameObject source,
        Transform parent,
        string name,
        bool stripColliders = true
    )
    {
        if (source == null)
        {
            Debug.LogWarning(
                $"[ProceduralMap] 무료 에셋을 찾지 못해 Primitive만 사용합니다: {name}"
            );
            return null;
        }

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
        instance.name = name;
        instance.transform.SetParent(parent, false);

        foreach (MonoBehaviour component in instance.GetComponentsInChildren<MonoBehaviour>(true))
        {
            Object.DestroyImmediate(component);
        }

        if (stripColliders)
        {
            foreach (Collider collider in instance.GetComponentsInChildren<Collider>(true))
            {
                Object.DestroyImmediate(collider);
            }
        }

        return instance;
    }

    private static void EnsureFolder(string path)
    {
        string[] segments = path.Split('/');
        string current = segments[0];
        for (int index = 1; index < segments.Length; index++)
        {
            string next = current + "/" + segments[index];
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, segments[index]);
            }

            current = next;
        }
    }
}
