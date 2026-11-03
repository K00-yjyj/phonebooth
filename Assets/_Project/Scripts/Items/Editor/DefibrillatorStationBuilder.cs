using System.Linq;
using FactoryEscape.Player;
using FactoryEscape.UI;
using TMPro;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Components;
using UnityEngine.Localization.Tables;
using UnityEngine.SceneManagement;

namespace FactoryEscape.Items.Editor
{
    // 재세동기 부활(S15P31E107-432)에 필요한 에셋을 만든다: 재세동기 재질·떨어진 재세동기 모델·스테이션 프리팹,
    // 네트워크 프리팹 등록, ItemPickup의 재세동기 모델 연결, Gameplay 씬의 스테이션 스포너, 한영 문구.
    // 스테이션 배치를 바꾸려면 프리팹을 직접 고치지 말고 이 생성기를 고쳐 다시 실행한다.
    public static class DefibrillatorStationBuilder
    {
        // 팀원이 만든 산업용 재세동기 모델(glb, 텍스처 포함). 같은 폴더에 같은 이름의 png를 두면 그 텍스처로 바꿔 입힌다.
        private const string ModelPath =
            "Assets/_Project/Art/Models/Defibrillator/IndustrialDefibrillator.glb";
        private const string TexturePath =
            "Assets/_Project/Art/Models/Defibrillator/IndustrialDefibrillator.png";
        private const string MaterialFolder = "Assets/_Project/Art/Materials/Defibrillator";
        private const string PrefabFolder = "Assets/_Project/Prefabs/Items";
        private const string StationPath = PrefabFolder + "/DefibrillatorStation.prefab";
        private const string ItemVisualPath = PrefabFolder + "/DefibrillatorItemVisual.prefab";
        private const string PickupPath = PrefabFolder + "/ItemPickup.prefab";
        private const string GameplayScenePath = "Assets/_Project/Scenes/Gameplay/Gameplay.unity";
        private const string CatalogPath = "Assets/_Project/Data/Rooms/RoomCatalog_Horror.asset";
        private const string SoundFolder = "Assets/_Project/Audio/SFX/Revive";
        private const string HealthSettingsPath =
            "Assets/_Project/Data/Player/PlayerHealthSettings.asset";
        private const string NetworkPrefabsPath =
            "Assets/_Project/Settings/Networking/DefaultNetworkPrefabs.asset";
        private const string SpawnerName = "DefibrillatorStationSpawner";

        // 카트 크기(가로 기준)와 위 물건 크기. 스테이션 앞(+Z)이 통로를 본다.
        private const float CartWidth = 1.0f;
        private const float CartDepth = 0.55f;
        private const float CartTop = 0.85f;
        private const float DefibrillatorSize = 0.62f;
        private const float LowerShelfTop = 0.295f;
        private const float BatterySpacing = 0.2f;
        private const float BoardWidth = 1.0f;
        private const float BoardHeight = 0.62f;
        private const float BoardBack = -0.32f;

        private const string RustPath =
            "Assets/ThirdParty/MODULAR_HORROR_ASSET/Textures/Other_TExtures/metal-rusty/MetalRusty.mat";
        private const string DecalFolder = "Assets/ThirdParty/MODULAR_HORROR_ASSET/Textures/Decals";

        private static readonly Color _boardColor = new(0.2f, 0.025f, 0.02f);
        private static readonly Color _poleColor = new(0.18f, 0.18f, 0.19f);
        private static readonly Color _textColor = new(0.8f, 0.76f, 0.7f);
        private static readonly Color _lampColor = new(1f, 0.12f, 0.08f);

        [MenuItem("Factory Escape/Revive/Build Defibrillator Station")]
        public static void Build()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (model == null)
            {
                Debug.LogError(
                    $"[DefibrillatorStationBuilder] 재세동기 모델이 없습니다: {ModelPath}"
                );
                return;
            }

            AddStrings();
            LinkReviveSounds();
            var material = BuildMaterial();
            var itemVisual = BuildItemVisual(model, material);
            var station = BuildStation(model, material);
            RegisterNetworkPrefab(station);
            LinkPickupVisual(itemVisual);
            InstallSpawner(station);
            AssetDatabase.SaveAssets();
            Debug.Log(
                "[DefibrillatorStationBuilder] 재세동기 스테이션·아이템·스포너·문구를 만들었습니다."
            );
        }

        // 재세동기 사용(누르는 동안)·부활 순간 소리는 플레이어 체력 설정에 둔다. PlayerHealth가 재생한다.
        private static void LinkReviveSounds()
        {
            var settings = AssetDatabase.LoadAssetAtPath<PlayerHealthSettings>(HealthSettingsPath);
            var data = new SerializedObject(settings);
            data.FindProperty("_defibrillatorUseSound").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<AudioClip>(SoundFolder + "/DefibrillatorUse.mp3");
            data.FindProperty("_reviveSound").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<AudioClip>(SoundFolder + "/ReviveComplete.mp3");
            data.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssetIfDirty(settings);
        }

        // 모델 옆에 텍스처가 있으면 그 텍스처로 재질을 만든다. 없으면 null을 돌려 FBX에 든 재질을 그대로 쓴다.
        private static Material BuildMaterial()
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
            if (texture == null)
            {
                return null;
            }

            string path = MaterialFolder + "/Defibrillator.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                EnsureFolder(MaterialFolder);
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", 0.35f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material BuildColorMaterial(string name, Color color, float emission)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                EnsureFolder(MaterialFolder);
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", color);
            if (emission > 0f)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * emission);
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        // 버린 재세동기가 바닥에 놓일 때 쓰는 모델. ItemPickup이 그 자리에 복사한다.
        private static GameObject BuildItemVisual(GameObject model, Material material)
        {
            var root = new GameObject("DefibrillatorItemVisual");
            try
            {
                var body = PlaceModel(model, root.transform, material);
                Fit(body, 0.5f, new Vector3(0f, 0f, 0f));
                StripColliders(root);
                return PrefabUtility.SaveAsPrefabAsset(root, ItemVisualPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static GameObject BuildStation(GameObject model, Material material)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(StationPath);
            var root =
                existing != null
                    ? PrefabUtility.LoadPrefabContents(StationPath)
                    : new GameObject("DefibrillatorStation");
            try
            {
                // 다시 만들 때 네트워크 GUID는 유지하고 겉모습만 새로 짓는다.
                foreach (Transform child in root.transform.Cast<Transform>().ToArray())
                {
                    Object.DestroyImmediate(child.gameObject);
                }

                var networkObject = GetOrAdd<NetworkObject>(root);
                var station = GetOrAdd<DefibrillatorStation>(root);

                var visual = new GameObject("Visual").transform;
                visual.SetParent(root.transform, false);
                float top = BuildCart(visual);

                var defibrillator = PlaceModel(model, visual, material);
                Fit(defibrillator, DefibrillatorSize, new Vector3(0f, top, 0f));
                StripColliders(defibrillator);

                // 재세동기가 완성된 순간 재세동기를 비추는 초록빛. 평소에는 꺼 둔다.
                var readyGlow = new GameObject("ReadyGlow").AddComponent<Light>();
                readyGlow.transform.SetParent(visual, false);
                readyGlow.transform.localPosition = new Vector3(0f, top + 0.45f, 0.25f);
                readyGlow.type = LightType.Point;
                readyGlow.color = new Color(0.45f, 1f, 0.55f);
                readyGlow.intensity = 3f;
                readyGlow.range = 1.6f;
                readyGlow.shadows = LightShadows.None;
                readyGlow.enabled = false;

                // 배터리 보관함은 아랫판에 한 줄. 맵에서 줍는 배터리와 같은 모델·배율(RoomCatalog)을 쓴다.
                // 넣은 칸만 배터리가 보이고 초록 불과 빛이 켜진다(DefibrillatorStation.ApplyCharge).
                var catalog =
                    AssetDatabase.LoadAssetAtPath<FactoryEscape.MapGeneration.RoomCatalog>(
                        CatalogPath
                    );
                var cell = catalog != null ? catalog.BatteryItem : null;
                var cellMaterial = BuildColorMaterial("ChargeLight", Color.white, 0f);
                var batteries = new GameObject[DefibrillatorStation.BatteriesPerDefibrillator];
                var lights = new Renderer[batteries.Length];
                var glows = new Light[batteries.Length];
                for (int i = 0; i < batteries.Length; i++)
                {
                    var slot = new Vector3(
                        (i - (batteries.Length - 1) * 0.5f) * BatterySpacing,
                        LowerShelfTop,
                        0f
                    );
                    var socket = Box(
                        visual,
                        $"BatterySocket{i + 1}",
                        slot + new Vector3(0f, 0.015f, 0f),
                        new Vector3(BatterySpacing - 0.04f, 0.03f, 0.16f),
                        BuildColorMaterial("SocketMetal", _poleColor, 0f)
                    );
                    StripColliders(socket.gameObject);
                    if (cell != null)
                    {
                        var stored = Object.Instantiate(cell, visual);
                        stored.name = $"StoredBattery{i + 1}";
                        stored.transform.localRotation = Quaternion.identity;
                        stored.transform.localScale *= catalog.BatteryScale;
                        var bounds = Bounds(stored);
                        stored.transform.position +=
                            visual.TransformPoint(slot + new Vector3(0f, 0.03f, 0f))
                            - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                        StripColliders(stored);
                        foreach (var body in stored.GetComponentsInChildren<Rigidbody>(true))
                        {
                            Object.DestroyImmediate(body);
                        }

                        batteries[i] = stored;
                    }

                    var light = Box(
                        visual,
                        $"ChargeLight{i + 1}",
                        slot + new Vector3(0f, 0.035f, 0.09f),
                        new Vector3(0.06f, 0.025f, 0.012f),
                        cellMaterial
                    );
                    StripColliders(light.gameObject);
                    lights[i] = light.GetComponent<Renderer>();

                    var glow = new GameObject($"ChargeGlow{i + 1}").AddComponent<Light>();
                    glow.transform.SetParent(visual, false);
                    glow.transform.localPosition = slot + new Vector3(0f, 0.12f, 0.12f);
                    glow.type = LightType.Point;
                    glow.color = new Color(0.25f, 1f, 0.35f);
                    glow.intensity = 0.9f;
                    glow.range = 0.7f;
                    glow.shadows = LightShadows.None;
                    glow.enabled = false;
                    glows[i] = glow;
                }

                var warning = BuildBoard(visual, top);

                // 상호작용은 카트 윗면 둘레의 트리거로 받는다. 카트 자체 충돌체는 길막이 그대로 남는다.
                var trigger = GetOrAdd<BoxCollider>(root);
                trigger.isTrigger = true;
                trigger.center = new Vector3(0f, top * 0.75f + 0.15f, 0f);
                trigger.size = new Vector3(CartWidth, top * 0.5f + 0.5f, 0.7f);

                var audio = GetOrAdd<AudioSource>(root);
                audio.playOnAwake = false;
                audio.spatialBlend = 1f;
                audio.minDistance = 1.5f;
                audio.maxDistance = 14f;
                audio.rolloffMode = AudioRolloffMode.Linear;

                var data = new SerializedObject(station);
                SetArray(data.FindProperty("_storedBatteries"), batteries);
                SetArray(data.FindProperty("_chargeLights"), lights);
                SetArray(data.FindProperty("_chargeGlows"), glows);
                data.FindProperty("_warningLight").objectReferenceValue = warning.Light;
                data.FindProperty("_warningLamp").objectReferenceValue = warning.Lamp;
                data.FindProperty("_readyGlow").objectReferenceValue = readyGlow;
                data.FindProperty("_audio").objectReferenceValue = audio;
                // 배터리를 넣을 때마다 같은 소리. 4개째(재세동기 완성)도 같은 소리로 알린다.
                var insert = AssetDatabase.LoadAssetAtPath<AudioClip>(
                    SoundFolder + "/BatteryInsert.wav"
                );
                data.FindProperty("_insertClip").objectReferenceValue = insert;
                data.FindProperty("_readyClip").objectReferenceValue = insert;
                data.ApplyModifiedPropertiesWithoutUndo();

                foreach (var item in root.GetComponentsInChildren<Transform>(true))
                {
                    item.gameObject.isStatic = false;
                }

                return PrefabUtility.SaveAsPrefabAsset(root, StationPath);
            }
            finally
            {
                if (existing != null)
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
                else
                {
                    Object.DestroyImmediate(root);
                }
            }
        }

        // 2단 금속 의료 카트(윗판·아랫판·다리 4개·앞 손잡이). 호러 키트의 녹슨 금속을 입혀 버려진 병원 장비처럼 보이게 한다.
        // 몸통 충돌체 하나로 길을 막고, 윗면 높이를 돌려준다.
        private static float BuildCart(Transform parent)
        {
            var metal =
                AssetDatabase.LoadAssetAtPath<Material>(RustPath)
                ?? BuildColorMaterial("CartMetal", new Color(0.35f, 0.3f, 0.26f), 0f);
            var dark = BuildColorMaterial("SocketMetal", _poleColor, 0f);
            var cart = new GameObject("Cart").transform;
            cart.SetParent(parent, false);
            Box(
                cart,
                "TopShelf",
                new Vector3(0f, CartTop - 0.02f, 0f),
                new Vector3(CartWidth, 0.04f, CartDepth),
                metal
            );
            Box(
                cart,
                "LowerShelf",
                new Vector3(0f, 0.28f, 0f),
                new Vector3(CartWidth, 0.03f, CartDepth),
                metal
            );
            foreach (float x in new[] { -0.47f, 0.47f })
            {
                foreach (float z in new[] { -0.24f, 0.24f })
                {
                    Box(
                        cart,
                        "Leg",
                        new Vector3(x, (CartTop - 0.04f) * 0.5f + 0.05f, z),
                        new Vector3(0.035f, CartTop - 0.14f, 0.035f),
                        metal
                    );
                    Box(
                        cart,
                        "Caster",
                        new Vector3(x, 0.04f, z),
                        new Vector3(0.06f, 0.08f, 0.06f),
                        dark
                    );
                }
            }

            Box(
                cart,
                "Handle",
                new Vector3(0f, CartTop + 0.08f, CartDepth * 0.5f + 0.04f),
                new Vector3(CartWidth * 0.8f, 0.03f, 0.03f),
                dark
            );
            // 윗판에 번진 핏자국.
            Decal(
                cart,
                "BloodTop",
                2,
                new Vector3(0.28f, CartTop + 0.002f, 0.08f),
                Quaternion.Euler(90f, 25f, 0f),
                0.35f
            );
            StripColliders(cart.gameObject);
            var body = cart.gameObject.AddComponent<BoxCollider>();
            body.center = new Vector3(0f, CartTop * 0.5f, 0f);
            body.size = new Vector3(CartWidth, CartTop, CartDepth);
            return CartTop;
        }

        // 카트 뒤의 두 기둥과 검붉은 안내판, 위의 경고등(DefibrillatorStation이 깜빡인다).
        // 벽에 붙지 않아도 서 있도록 바닥에서 세운다. 경고등 빛과 렌더러를 돌려준다.
        private static (Light Light, Renderer Lamp) BuildBoard(Transform parent, float top)
        {
            var poleMaterial =
                AssetDatabase.LoadAssetAtPath<Material>(RustPath)
                ?? BuildColorMaterial("SocketMetal", _poleColor, 0f);
            float boardBottom = top + 0.45f;
            float boardCenter = boardBottom + BoardHeight * 0.5f;
            float poleHeight = boardBottom + BoardHeight + 0.05f;
            foreach (float side in new[] { -0.5f, 0.5f })
            {
                var pole = Box(
                    parent,
                    side < 0f ? "PoleLeft" : "PoleRight",
                    new Vector3(side * BoardWidth, poleHeight * 0.5f, BoardBack),
                    new Vector3(0.04f, poleHeight, 0.04f),
                    poleMaterial
                );
                StripColliders(pole.gameObject);
            }

            // 안내판·글자·핏자국을 한 묶음으로 둔다.
            var sign = new GameObject("Sign").transform;
            sign.SetParent(parent, false);
            sign.localPosition = new Vector3(0f, boardCenter, BoardBack);

            var board = Box(
                sign,
                "SignBoard",
                Vector3.zero,
                new Vector3(BoardWidth, BoardHeight, 0.03f),
                BuildColorMaterial("SignBoard", _boardColor, 0f)
            );
            StripColliders(board.gameObject);

            Label(
                sign,
                "defibStationTitle",
                "응급 부활 스테이션",
                new Vector3(0f, 0.13f, 0.02f),
                0.9f
            );
            Label(
                sign,
                "defibStationGuide",
                "배터리 4개 = 재세동기 1개\n쓰러진 동료에게 사용",
                new Vector3(0f, -0.13f, 0.02f),
                0.5f
            );
            // 안내판 모서리에 튄 핏자국. 글자 위로 살짝 겹치게 둔다.
            Decal(
                sign,
                "BloodSign",
                1,
                new Vector3(0.33f, -0.17f, 0.024f),
                Quaternion.Euler(0f, 180f, 40f),
                0.3f
            );
            Decal(
                sign,
                "BloodSignTop",
                4,
                new Vector3(-0.36f, 0.2f, 0.024f),
                Quaternion.Euler(0f, 180f, -20f),
                0.22f
            );

            var lamp = Box(
                parent,
                "WarningLamp",
                new Vector3(0f, boardBottom + BoardHeight + 0.1f, BoardBack + 0.04f),
                new Vector3(0.16f, 0.12f, 0.1f),
                BuildColorMaterial("WarningLamp", _lampColor, 2.5f)
            );
            StripColliders(lamp.gameObject);
            var light = new GameObject("WarningLight").AddComponent<Light>();
            light.transform.SetParent(lamp, false);
            light.transform.localPosition = new Vector3(0f, 0f, 1.5f);
            light.type = LightType.Point;
            light.color = _lampColor;
            light.intensity = 1.6f;
            light.range = 4.5f;
            light.shadows = LightShadows.None;
            return (light, lamp.GetComponent<Renderer>());
        }

        // 호러 키트의 핏자국 재질(Decal1~5)을 얇은 사각형에 입힌다. 재질이 없으면 건너뛴다.
        private static void Decal(
            Transform parent,
            string name,
            int index,
            Vector3 position,
            Quaternion rotation,
            float size
        )
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(
                $"{DecalFolder}/Decal{index}.mat"
            );
            if (material == null)
            {
                return;
            }

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            quad.transform.SetParent(parent, false);
            quad.transform.localPosition = position;
            quad.transform.localRotation = rotation;
            quad.transform.localScale = Vector3.one * size;
            var renderer = quad.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Object.DestroyImmediate(quad.GetComponent<Collider>());
        }

        private static void Label(
            Transform parent,
            string key,
            string preview,
            Vector3 position,
            float fontSize
        )
        {
            var go = new GameObject(key, typeof(RectTransform), typeof(TextMeshPro));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.localPosition = position;
            // TextMeshPro는 -Z 쪽에서 읽히므로 통로(+Z)를 보게 돌린다.
            rect.localRotation = Quaternion.Euler(0f, 180f, 0f);
            rect.sizeDelta = new Vector2(BoardWidth - 0.08f, 0.24f);
            var text = go.GetComponent<TextMeshPro>();
            // 게임 UI와 같은 글씨체(FrontendFonts의 UI 항목): 한국어는 타자기체, 영어는 Special Elite.
            // 편집 화면용으로 한국어 글씨체를 먼저 넣고, 실행 중에는 LocalizedFontBinding이 언어에 맞게 바꾼다.
            text.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/_Project/UI/Fonts/Typewriter/Frontend-Korean-Typewriter.asset"
            );
            text.fontSize = fontSize;
            text.color = _textColor;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.Normal;
            // 문구는 실행 중 언어 설정으로 바뀐다. 프리팹 편집 화면에서도 보이게 한국어를 미리 넣어 둔다.
            text.text = preview;
            go.AddComponent<LocalizedFontBinding>();
            var localize = go.AddComponent<LocalizeStringEvent>();
            localize.StringReference.SetReference("Frontend", key);
            UnityEditor.Events.UnityEventTools.AddPersistentListener(
                localize.OnUpdateString,
                text.SetText
            );
        }

        private static GameObject PlaceModel(GameObject model, Transform parent, Material material)
        {
            var body = Object.Instantiate(model, parent);
            body.name = "Defibrillator";
            if (material == null)
            {
                return body;
            }

            foreach (var renderer in body.GetComponentsInChildren<Renderer>(true))
            {
                renderer.sharedMaterials = Enumerable
                    .Repeat(material, renderer.sharedMaterials.Length)
                    .ToArray();
            }

            return body;
        }

        // 가장 긴 변이 size가 되게 맞추고, 바닥 가운데를 position(부모 기준)에 둔다.
        private static void Fit(GameObject target, float size, Vector3 position)
        {
            var bounds = Bounds(target);
            float largest = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z, 0.0001f);
            target.transform.localScale *= size / largest;
            bounds = Bounds(target);
            var parent = target.transform.parent;
            Vector3 bottom = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            Vector3 desired = parent != null ? parent.TransformPoint(position) : position;
            target.transform.position += desired - bottom;
        }

        private static Bounds Bounds(GameObject target)
        {
            var renderers = target.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                return new Bounds(target.transform.position, Vector3.zero);
            }

            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers.Skip(1))
            {
                bounds.Encapsulate(renderer.bounds);
            }

            return bounds;
        }

        private static Transform Box(
            Transform parent,
            string name,
            Vector3 position,
            Vector3 size,
            Material material
        )
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = position;
            box.transform.localScale = size;
            box.GetComponent<Renderer>().sharedMaterial = material;
            return box.transform;
        }

        private static void StripColliders(GameObject target)
        {
            foreach (var collider in target.GetComponentsInChildren<Collider>(true))
            {
                Object.DestroyImmediate(collider);
            }
        }

        private static T GetOrAdd<T>(GameObject target)
            where T : Component
        {
            return target.TryGetComponent(out T component) ? component : target.AddComponent<T>();
        }

        private static void SetArray(SerializedProperty property, Object[] values)
        {
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
        }

        private static void RegisterNetworkPrefab(GameObject station)
        {
            var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(NetworkPrefabsPath);
            if (!list.PrefabList.Any(entry => entry.Prefab == station))
            {
                list.Add(new NetworkPrefab { Prefab = station });
                EditorUtility.SetDirty(list);
            }
        }

        private static void LinkPickupVisual(GameObject itemVisual)
        {
            var pickup = AssetDatabase.LoadAssetAtPath<GameObject>(PickupPath);
            var data = new SerializedObject(pickup.GetComponent<ItemPickup>());
            data.FindProperty("_defibrillatorVisual").objectReferenceValue = itemVisual;
            data.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pickup);
        }

        // Gameplay 씬에 스포너를 하나 둔다. 이미 있으면 참조만 다시 맞춘다.
        private static void InstallSpawner(GameObject station)
        {
            var scene = SceneManager.GetSceneByPath(GameplayScenePath);
            bool opened = !scene.isLoaded;
            if (opened)
            {
                scene = EditorSceneManager.OpenScene(GameplayScenePath, OpenSceneMode.Additive);
            }

            try
            {
                var spawner = scene
                    .GetRootGameObjects()
                    .Select(go => go.GetComponent<DefibrillatorStationSpawner>())
                    .FirstOrDefault(component => component != null);
                if (spawner == null)
                {
                    var go = new GameObject(SpawnerName, typeof(NetworkObject));
                    SceneManager.MoveGameObjectToScene(go, scene);
                    spawner = go.AddComponent<DefibrillatorStationSpawner>();
                }

                var data = new SerializedObject(spawner);
                data.FindProperty("_stationPrefab").objectReferenceValue =
                    station.GetComponent<DefibrillatorStation>();
                data.FindProperty("_pickupPrefab").objectReferenceValue = AssetDatabase
                    .LoadAssetAtPath<GameObject>(PickupPath)
                    .GetComponent<ItemPickup>();
                data.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            finally
            {
                if (opened)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            int split = path.LastIndexOf('/');
            EnsureFolder(path.Substring(0, split));
            AssetDatabase.CreateFolder(path.Substring(0, split), path.Substring(split + 1));
        }

        private static void AddStrings()
        {
            // {floor}는 HUD가 넘기는 숫자 칸이다. 스테이션에서는 지금까지 넣은 배터리 수로 쓴다.
            string[,] entries =
            {
                {
                    "interactionInsertBattery",
                    "배터리 넣기 ({floor}/4)",
                    "INSERT BATTERY ({floor}/4)",
                },
                {
                    "interactionStationNeedsBattery",
                    "재세동기 충전에 배터리 필요 ({floor}/4)",
                    "BATTERY NEEDED TO CHARGE ({floor}/4)",
                },
                { "interactionRevive", "재세동기로 소생", "REVIVE WITH DEFIBRILLATOR" },
                { "interactionPickupDefibrillator", "재세동기 줍기", "PICK UP DEFIBRILLATOR" },
                { "defibStationTitle", "응급 부활 스테이션", "EMERGENCY REVIVE STATION" },
                {
                    "defibStationGuide",
                    "배터리 4개 = 재세동기 1개\n쓰러진 동료에게 사용",
                    "4 BATTERIES = 1 DEFIBRILLATOR\nUSE ON A FALLEN TEAMMATE",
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
                    table.AddEntry(entries[i, 0], entries[i, locale + 1]).IsSmart = entries[
                        i,
                        locale + 1
                    ]
                        .Contains("{floor}");
                }

                EditorUtility.SetDirty(table);
                EditorUtility.SetDirty(table.SharedData);
                AssetDatabase.SaveAssetIfDirty(table.SharedData);
                AssetDatabase.SaveAssetIfDirty(table);
            }
        }
    }
}
