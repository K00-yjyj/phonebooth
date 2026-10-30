using FactoryEscape.Audio;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FactoryEscape.MapGeneration.Rooms.Editor
{
    // 최신 HorrorKit 배관실의 기존 구조·문·포인트는 보존하고 수원 담당 연출만 덧붙인다.
    public static class ValveRoomHorrorDecorator
    {
        private const string RoomPrefab =
            "Assets/_Project/Prefabs/Rooms/HorrorKit/Rooms/ValveRoom_A.prefab";
        private const string TestScene = "Assets/_Project/Scenes/Sandbox/ValveRoomHorrorTest.unity";
        private const string SmokePrefab =
            "Assets/ThirdParty/MODULAR_HORROR_ASSET/ParticleEffects/Steam.prefab";
        private const string SteamClip =
            "Assets/_Project/Audio/SFX/Environment/ValveRoom_SteamHiss.wav";
        private const string PipeL200Prefab =
            "Assets/3D Models/Props/Industrial/Pipeline/Update_1.03/Prefabs/Medium/M_Pipe_L200_Yellow_02.prefab";
        private const string PipeL100Prefab =
            "Assets/3D Models/Props/Industrial/Pipeline/Update_1.03/Prefabs/Medium/M_Pipe_L100_Yellow_01.prefab";
        private const string PipeL50Prefab =
            "Assets/3D Models/Props/Industrial/Pipeline/Update_1.03/Prefabs/Medium/M_Pipe_L50_Yellow_03.prefab";
        private const string PipeL25Prefab =
            "Assets/3D Models/Props/Industrial/Pipeline/Update_1.03/Prefabs/Medium/M_Pipe_L25_Yellow_04.prefab";
        private const string ElbowPrefab =
            "Assets/3D Models/Props/Industrial/Pipeline/Update_1.03/Prefabs/Medium/M_Pipe_Corner90_Yellow_13.prefab";
        private const string InlineValvePrefab =
            "Assets/3D Models/Props/Industrial/Pipeline/Update_1.03/Prefabs/Medium/M_PipeValve_Yellow_01.prefab";
        private const string WheelValvePrefab =
            "Assets/3D Models/Props/Industrial/Pipeline/Update_1.03/Prefabs/Medium/M_Valve02_Yellow_BoltX17_02.prefab";
        private const string WallSupportPrefab =
            "Assets/3D Models/Props/Industrial/Pipeline/Update_1.03/Prefabs/Medium/M_Support_01.prefab";
        private const string FloorSupportPrefab =
            "Assets/3D Models/Props/Industrial/Pipeline/Update_1.03/Prefabs/Medium/M_Support_02.prefab";
        private const string CapPrefab =
            "Assets/3D Models/Props/Industrial/Pipeline/Update_1.03/Prefabs/Medium/M_Cap_Yellow_01.prefab";
        private const string ValveRoomMaterialFolder = "Assets/_Project/Art/Materials/ValveRoom";
        private const string PassRoot = "ValveRoomHorrorPass";

        private const float CeilingUnderY = 6f;

        // 환경음이 들리는 방 상자. 방은 12x12, 바닥 0 ~ 천장 6 이라 중심은 (6, 3, 6) 이다.
        private static readonly Vector3 _roomCenter = new Vector3(6f, 3f, 6f);
        private static readonly Vector3 _roomHalfExtents = new Vector3(6f, 3.5f, 6f);

        private static readonly (string Source, string Replacement)[] _pipelineMaterials =
        {
            ("Valve_Yellow_01", "VR_Valve_Yellow_01"),
            ("Valve_Yellow_02", "VR_Valve_Yellow_02"),
            ("PipeValve_Yellow_01", "VR_PipeValve_Yellow_01"),
            ("Pipe_0_Yellow", "VR_Pipe_Yellow"),
            ("Cap_0_Yellow", "VR_Cap_Yellow"),
            ("Bolt_Yellow", "VR_Bolt_Yellow"),
            ("Support_01", "VR_Support_01"),
            ("Support_02", "VR_Support_02"),
        };

        [MenuItem("Tools/PHONE BOOTH/Rooms/Decorate Horror ValveRoom_A")]
        public static void Decorate()
        {
            if (!ValidateAssets())
            {
                return;
            }

            if (
                !EditorUtility.DisplayDialog(
                    "Horror ValveRoom_A 연출 적용",
                    "최신 게임용 ValveRoom_A의 기존 Structure, Props, Lights, Points는 유지합니다.\n"
                        + "수원 담당 ValveRoomHorrorPass만 다시 만들어 증기·환경음을 적용합니다.",
                    "적용",
                    "취소"
                )
            )
            {
                return;
            }

            ApplyDecoration();
        }

        // Unity CLI 검증에서 확인창 없이 같은 작업을 재현한다.
        public static void ApplyForAutomation()
        {
            if (!ValidateAssets())
            {
                return;
            }

            ApplyDecoration();
        }

        private static void ApplyDecoration()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(RoomPrefab);
            try
            {
                Transform previous = root.transform.Find(PassRoot);
                if (previous != null)
                {
                    Object.DestroyImmediate(previous.gameObject);
                }

                RemoveOldCentralSkid(root.transform);

                var pass = new GameObject(PassRoot).transform;
                pass.SetParent(root.transform, false);

                var pipeNetwork = new GameObject("ConnectedPipeNetwork").transform;
                var vfx = new GameObject("VFX").transform;
                var audio = new GameObject("AmbientAudio").transform;
                var lighting = new GameObject("HorrorLighting").transform;
                pipeNetwork.SetParent(pass, false);
                vfx.SetParent(pass, false);
                audio.SetParent(pass, false);
                lighting.SetParent(pass, false);

                BuildConnectedPipeNetwork(pipeNetwork);
                BuildSteam(vfx);
                BuildAudio(audio);
                BuildHorrorLighting(lighting);

                PrefabUtility.SaveAsPrefabAsset(root, RoomPrefab);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            BuildTestScene();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log(
                "[ValveRoomHorror] 북쪽 벽-천장-오른쪽 벽-바닥 배관망과 지지대, "
                    + "증기 VFX 4곳, 3D 환경음을 적용했습니다."
            );
        }

        [MenuItem("Tools/PHONE BOOTH/Rooms/Validate Horror ValveRoom_A")]
        public static void Validate()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RoomPrefab);
            if (prefab == null)
            {
                Debug.LogError($"[ValveRoomHorror] 프리팹을 읽을 수 없습니다: {RoomPrefab}");
                return;
            }

            Transform pass = prefab.transform.Find(PassRoot);
            int steamCount =
                pass != null ? pass.GetComponentsInChildren<ParticleSystem>(true).Length : 0;
            AudioSource steam = pass
                ?.Find("AmbientAudio/SFX_SteamLoop_01")
                ?.GetComponent<AudioSource>();
            AudioSource drip = pass?.Find("AmbientAudio/SFX_Drip_01")?.GetComponent<AudioSource>();
            Transform pipeNetwork = pass?.Find("ConnectedPipeNetwork");
            // 천장을 뚫은 연출이 없는지 본다. 구버전 9m 좌표가 섞여 들어오는 걸 막는다.
            float highest = 0f;
            if (pass != null)
            {
                foreach (Transform child in pass.GetComponentsInChildren<Transform>(true))
                {
                    highest = Mathf.Max(highest, child.localPosition.y);
                }
            }

            bool ok =
                pass != null
                && highest <= CeilingUnderY
                && prefab.transform.Find("Props/CentralSkid") == null
                && pipeNetwork != null
                && pipeNetwork.Find("NorthCeilingMain") != null
                && pipeNetwork.Find("EastCeilingMain") != null
                && pipeNetwork.Find("NorthMidBranch") != null
                && pipeNetwork.Find("EastMidBranch") != null
                && pipeNetwork.Find("NorthFloorMain") != null
                && pipeNetwork.Find("EastFloorReturn") != null
                && pipeNetwork.Find("NorthLeftRiser") != null
                && pipeNetwork.Find("EastRiser") != null
                && pipeNetwork.GetComponentsInChildren<Collider>(true).Length == 0
                && !IntersectsDoorOrCenterClearance(pipeNetwork)
                && steamCount >= 4
                && steam != null
                && steam.clip != null
                && steam.loop
                && steam.spatialBlend > 0.99f
                && steam.GetComponent<AudioVolumeBinding>() != null
                && steam.GetComponent<RoomBoundAmbience>() != null
                && drip != null
                && drip.clip == null
                && !drip.playOnAwake;

            if (ok)
            {
                Debug.Log(
                    $"[ValveRoomHorror] PASS — 연결 배관망·문/중앙 동선·증기 {steamCount}개, "
                        + "3D 환경음 확인"
                );
            }
            else
            {
                Debug.LogError(
                    $"[ValveRoomHorror] FAIL — Pass={pass != null}, Steam={steamCount}, "
                        + $"PipeNetwork={pipeNetwork != null}, SteamAudio={steam?.clip != null}, "
                        + $"DripSlot={drip != null}"
                );
            }
        }

        private static bool ValidateAssets()
        {
            bool ok = true;
            ok &= Require<GameObject>(RoomPrefab);
            ok &= Require<GameObject>(SmokePrefab);
            ok &= Require<AudioClip>(SteamClip);
            ok &= Require<GameObject>(PipeL200Prefab);
            ok &= Require<GameObject>(PipeL100Prefab);
            ok &= Require<GameObject>(PipeL50Prefab);
            ok &= Require<GameObject>(PipeL25Prefab);
            ok &= Require<GameObject>(ElbowPrefab);
            ok &= Require<GameObject>(InlineValvePrefab);
            ok &= Require<GameObject>(WheelValvePrefab);
            ok &= Require<GameObject>(WallSupportPrefab);
            ok &= Require<GameObject>(FloorSupportPrefab);
            ok &= Require<GameObject>(CapPrefab);
            return ok;
        }

        private static bool Require<T>(string path)
            where T : Object
        {
            if (AssetDatabase.LoadAssetAtPath<T>(path) != null)
            {
                return true;
            }

            Debug.LogError($"[ValveRoomHorror] 필요한 에셋이 없습니다: {path}");
            return false;
        }

        // 중앙을 가로막고 끝이 허공에 남던 구형 스키드를 제거한다.
        // Structure, Points, 문과 방 규격은 그대로 두고 벽·천장형 배관망으로 대체한다.
        private static void RemoveOldCentralSkid(Transform room)
        {
            const string ParentPath = "Props/CentralSkid";
            Transform centralSkid = room.Find(ParentPath);
            if (centralSkid == null)
            {
                return;
            }

            Object.DestroyImmediate(centralSkid.gameObject);
        }

        private static void BuildConnectedPipeNetwork(Transform parent)
        {
            // 1차 회로: 북쪽 천장 -> 동쪽 천장 -> 동쪽 수직관 -> 바닥 귀환관.
            CreateStraightRun(
                parent,
                "NorthCeilingMain",
                new Vector3(0.8f, 5.15f, 11f),
                new Vector3(11f, 5.15f, 11f)
            );
            CreateStraightRun(
                parent,
                "EastCeilingMain",
                new Vector3(11f, 5.15f, 1f),
                new Vector3(11f, 5.15f, 11f)
            );
            CreateStraightRun(
                parent,
                "EastRiser",
                new Vector3(11f, 0.7f, 3f),
                new Vector3(11f, 5.15f, 3f)
            );
            CreateStraightRun(
                parent,
                "EastFloorReturn",
                new Vector3(11f, 0.7f, 3f),
                new Vector3(11f, 0.7f, 7.2f)
            );

            // 2차 회로: 북쪽 벽을 따라 낮게 얽히되 중앙 통로는 침범하지 않는다.
            CreateStraightRun(
                parent,
                "NorthLeftRiser",
                new Vector3(5f, 2.35f, 11f),
                new Vector3(5f, 5.15f, 11f)
            );
            CreateStraightRun(
                parent,
                "NorthMidBranch",
                new Vector3(5f, 2.35f, 11f),
                new Vector3(7.2f, 2.35f, 11f)
            );
            CreateStraightRun(
                parent,
                "NorthMidDrop",
                new Vector3(7.2f, 0.7f, 11f),
                new Vector3(7.2f, 2.35f, 11f)
            );
            CreateStraightRun(
                parent,
                "NorthFloorMain",
                new Vector3(4.4f, 0.7f, 11f),
                new Vector3(11f, 0.7f, 11f)
            );
            CreateStraightRun(
                parent,
                "EastMidBranch",
                new Vector3(11f, 2.35f, 3f),
                new Vector3(11f, 2.35f, 7.3f)
            );

            // 굵은 회로 뒤에 얇은 실루엣을 한 겹 더 두어 공포스러운 밀도를 만든다.
            CreateStraightRun(
                parent,
                "NorthAuxiliary",
                new Vector3(0.8f, 4.05f, 11f),
                new Vector3(5.6f, 4.05f, 11f),
                0.68f
            );
            CreateStraightRun(
                parent,
                "NorthAuxiliaryDrop",
                new Vector3(5.6f, 2.35f, 11f),
                new Vector3(5.6f, 4.05f, 11f),
                0.68f
            );
            CreateStraightRun(
                parent,
                "EastAuxiliary",
                new Vector3(11f, 3.75f, 5f),
                new Vector3(11f, 3.75f, 10.7f),
                0.68f
            );
            CreateStraightRun(
                parent,
                "EastAuxiliaryDrop",
                new Vector3(11f, 2.35f, 5f),
                new Vector3(11f, 3.75f, 5f),
                0.68f
            );
            CreateStraightRun(
                parent,
                "NorthUpperReturn",
                new Vector3(7.7f, 3.5f, 11f),
                new Vector3(9.7f, 3.5f, 11f),
                0.72f
            );
            CreateStraightRun(
                parent,
                "NorthUpperDrop",
                new Vector3(9.7f, 3.5f, 11f),
                new Vector3(9.7f, 5.15f, 11f),
                0.72f
            );

            CreateFitting(
                parent,
                "Elbow_NorthEast",
                ElbowPrefab,
                new Vector3(11f, 5.15f, 11f),
                new Vector3(0f, 90f, 0f)
            );
            CreateFitting(
                parent,
                "Elbow_EastDrop",
                ElbowPrefab,
                new Vector3(11f, 5.15f, 3f),
                new Vector3(90f, 0f, 0f)
            );
            CreateFitting(
                parent,
                "Elbow_EastFloor",
                ElbowPrefab,
                new Vector3(11f, 0.7f, 11f),
                new Vector3(0f, 90f, 0f)
            );
            CreateFitting(
                parent,
                "Elbow_NorthBranch",
                ElbowPrefab,
                new Vector3(5f, 2.35f, 11f),
                Vector3.zero
            );
            CreateFitting(
                parent,
                "Elbow_NorthDrop",
                ElbowPrefab,
                new Vector3(7.2f, 2.35f, 11f),
                new Vector3(0f, 90f, 0f)
            );

            CreateFitting(
                parent,
                "Valve_NorthMain",
                InlineValvePrefab,
                new Vector3(7.9f, 5.15f, 11f),
                new Vector3(0f, 90f, 0f)
            );
            CreateFitting(
                parent,
                "Valve_NorthMid",
                WheelValvePrefab,
                new Vector3(6.1f, 2.35f, 11f),
                new Vector3(0f, 180f, 0f)
            );
            CreateFitting(
                parent,
                "Valve_EastRiser",
                WheelValvePrefab,
                new Vector3(11f, 3.1f, 3f),
                new Vector3(270f, 0f, 0f)
            );
            CreateFitting(
                parent,
                "Valve_EastMid",
                InlineValvePrefab,
                new Vector3(11f, 2.35f, 6.1f),
                Vector3.zero
            );
            CreateFitting(
                parent,
                "Valve_FloorReturn",
                InlineValvePrefab,
                new Vector3(8.8f, 0.7f, 11f),
                new Vector3(0f, 90f, 0f)
            );
            CreateFitting(
                parent,
                "Valve_NorthUpper",
                InlineValvePrefab,
                new Vector3(8.7f, 3.5f, 11f),
                new Vector3(0f, 90f, 0f)
            );

            CreateCap(parent, "Cap_NorthCeiling", new Vector3(0.8f, 5.15f, 11f), Vector3.left);
            CreateCap(parent, "Cap_EastCeiling", new Vector3(11f, 5.15f, 1f), Vector3.back);
            CreateCap(parent, "Cap_NorthFloor", new Vector3(4.4f, 0.7f, 11f), Vector3.left);
            CreateCap(parent, "Cap_EastFloor", new Vector3(11f, 0.7f, 7.2f), Vector3.forward);
            CreateCap(parent, "Cap_NorthAux", new Vector3(0.8f, 4.05f, 11f), Vector3.left);
            CreateCap(parent, "Cap_EastAux", new Vector3(11f, 3.75f, 10.7f), Vector3.forward);
            CreateCap(parent, "Cap_NorthUpper", new Vector3(7.7f, 3.5f, 11f), Vector3.left);

            CreateWallSupport(parent, "Bracket_North_01", new Vector3(1.6f, 5.15f, 11.35f));
            CreateWallSupport(parent, "Bracket_North_02", new Vector3(5.2f, 5.15f, 11.35f));
            CreateWallSupport(parent, "Bracket_North_03", new Vector3(9.2f, 5.15f, 11.35f));
            CreateWallSupport(parent, "Bracket_NorthMid_01", new Vector3(5.4f, 2.35f, 11.35f));
            CreateWallSupport(parent, "Bracket_NorthMid_02", new Vector3(6.8f, 2.35f, 11.35f));
            CreateFloorSupport(parent, "Support_NorthFloor_01", new Vector3(5.2f, 0.43f, 11f));
            CreateFloorSupport(parent, "Support_NorthFloor_02", new Vector3(7.8f, 0.43f, 11f));
            CreateFloorSupport(parent, "Support_NorthFloor_03", new Vector3(10.1f, 0.43f, 11f));
        }

        private static void CreateStraightRun(
            Transform parent,
            string name,
            Vector3 from,
            Vector3 to,
            float radialScale = 1f
        )
        {
            Vector3 delta = to - from;
            float length = delta.magnitude;
            if (length < 0.01f)
            {
                return;
            }

            var run = new GameObject(name).transform;
            run.SetParent(parent, false);
            Vector3 direction = delta / length;
            int segmentCount = Mathf.Max(1, Mathf.CeilToInt(length / 2f));
            float segmentLength = length / segmentCount;
            GetSegmentPrefab(segmentLength, out string prefabPath, out float sourceLength);

            for (int index = 0; index < segmentCount; index++)
            {
                GameObject segment = CreateFitting(
                    run,
                    $"{name}_{index + 1:00}",
                    prefabPath,
                    from + direction * (segmentLength * (index + 0.5f)),
                    Vector3.zero
                );
                segment.transform.localRotation = Quaternion.FromToRotation(
                    Vector3.forward,
                    direction
                );
                Vector3 scale = segment.transform.localScale;
                scale.x *= radialScale;
                scale.y *= radialScale;
                scale.z *= segmentLength / sourceLength;
                segment.transform.localScale = scale;
            }
        }

        private static void GetSegmentPrefab(
            float length,
            out string prefabPath,
            out float sourceLength
        )
        {
            if (length >= 1.25f)
            {
                prefabPath = PipeL200Prefab;
                sourceLength = 2f;
            }
            else if (length >= 0.75f)
            {
                prefabPath = PipeL100Prefab;
                sourceLength = 1f;
            }
            else if (length >= 0.375f)
            {
                prefabPath = PipeL50Prefab;
                sourceLength = 0.5f;
            }
            else
            {
                prefabPath = PipeL25Prefab;
                sourceLength = 0.25f;
            }
        }

        private static GameObject CreateFitting(
            Transform parent,
            string name,
            string prefabPath,
            Vector3 position,
            Vector3 rotation
        )
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            GameObject fitting = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            fitting.name = name;
            fitting.transform.localPosition = position;
            fitting.transform.localRotation = Quaternion.Euler(rotation);
            ApplyUrpPipelineMaterials(fitting);
            RemoveColliders(fitting);
            return fitting;
        }

        // Pipeline Pack 원본은 Built-in 셰이더를 사용한다. 원본 머티리얼은 수정하지 않고
        // ValveRoomBuilder가 만든 URP 사본을 이 방의 생성 인스턴스에만 연결한다.
        private static void ApplyUrpPipelineMaterials(GameObject target)
        {
            foreach (Renderer renderer in target.GetComponentsInChildren<Renderer>(true))
            {
                Material[] shared = renderer.sharedMaterials;
                bool changed = false;
                for (int index = 0; index < shared.Length; index++)
                {
                    Material current = shared[index];
                    if (current == null)
                    {
                        continue;
                    }

                    foreach ((string source, string replacement) in _pipelineMaterials)
                    {
                        if (current.name != source)
                        {
                            continue;
                        }

                        Material urpMaterial = AssetDatabase.LoadAssetAtPath<Material>(
                            $"{ValveRoomMaterialFolder}/{replacement}.mat"
                        );
                        if (urpMaterial != null)
                        {
                            shared[index] = urpMaterial;
                            changed = true;
                        }

                        break;
                    }
                }

                if (changed)
                {
                    renderer.sharedMaterials = shared;
                }
            }
        }

        private static void CreateCap(
            Transform parent,
            string name,
            Vector3 position,
            Vector3 direction
        )
        {
            GameObject cap = CreateFitting(parent, name, CapPrefab, position, Vector3.zero);
            cap.transform.localRotation = Quaternion.FromToRotation(Vector3.up, direction);
        }

        private static void CreateWallSupport(Transform parent, string name, Vector3 position)
        {
            CreateFitting(parent, name, WallSupportPrefab, position, Vector3.zero);
        }

        private static void CreateFloorSupport(Transform parent, string name, Vector3 position)
        {
            CreateFitting(parent, name, FloorSupportPrefab, position, new Vector3(0f, 90f, 0f));
        }

        private static void RemoveColliders(GameObject target)
        {
            foreach (Collider collider in target.GetComponentsInChildren<Collider>(true))
            {
                Object.DestroyImmediate(collider);
            }
        }

        private static bool IntersectsDoorOrCenterClearance(Transform pipeNetwork)
        {
            Bounds[] clearances =
            {
                new Bounds(new Vector3(0.5f, 1.2f, 3f), new Vector3(1f, 2.4f, 2.2f)),
                new Bounds(new Vector3(3f, 1.2f, 11.5f), new Vector3(2.2f, 2.4f, 1f)),
                new Bounds(new Vector3(11.5f, 1.2f, 9f), new Vector3(1f, 2.4f, 2.2f)),
                new Bounds(new Vector3(6f, 1.2f, 6f), new Vector3(4f, 2.4f, 4f)),
            };

            foreach (Renderer renderer in pipeNetwork.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Bounds clearance in clearances)
                {
                    if (renderer.bounds.Intersects(clearance))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static void BuildSteam(Transform parent)
        {
            CreateSteam(
                parent,
                "VFX_Steam_01",
                new Vector3(7.2f, 2.35f, 10.72f),
                new Vector3(0f, 180f, 0f),
                0.50f
            );
            CreateSteam(
                parent,
                "VFX_Steam_02",
                new Vector3(10.72f, 3.1f, 3f),
                new Vector3(0f, 270f, 0f),
                0.46f
            );
            CreateSteam(
                parent,
                "VFX_Steam_03",
                new Vector3(8.8f, 0.9f, 10.72f),
                new Vector3(-15f, 180f, 0f),
                0.42f
            );
            CreateSteam(
                parent,
                "VFX_Steam_04",
                new Vector3(10.72f, 3.75f, 5f),
                new Vector3(-10f, 270f, 0f),
                0.40f
            );
        }

        private static void CreateSteam(
            Transform parent,
            string name,
            Vector3 position,
            Vector3 rotation,
            float scale
        )
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SmokePrefab);
            GameObject steam = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            steam.name = name;
            steam.transform.localPosition = position;
            steam.transform.localRotation = Quaternion.Euler(rotation);
            steam.transform.localScale = Vector3.one * scale;

            foreach (ParticleSystem particle in steam.GetComponentsInChildren<ParticleSystem>(true))
            {
                ParticleSystem.MainModule main = particle.main;
                main.loop = true;
                main.playOnAwake = true;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.startColor = new Color(0.70f, 0.73f, 0.75f, 0.8f);
                main.startSpeedMultiplier *= 0.4f;
                main.startSizeMultiplier *= 0.95f;

                ParticleSystem.EmissionModule emission = particle.emission;
                emission.enabled = true;
                emission.rateOverTimeMultiplier *= 1.1f;
                particle.Play();
            }
        }

        private static void BuildAudio(Transform parent)
        {
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(SteamClip);
            AudioSource steam = CreateAudio(
                parent,
                "SFX_SteamLoop_01",
                new Vector3(7.6f, 3.35f, 11.2f),
                clip,
                true,
                0.18f,
                1.5f,
                7f
            );
            // 방 전체에 깔리는 보일러실 암비언스.
            // Unity 3D 오디오는 벽이 소리를 막지 않아서 반경이 곧 들리는 범위다.
            // 방은 12x12, 중앙에서 벽까지 6m, 모서리까지 8.5m.
            // min 6 / max 10 이면 실내는 또렷하고(모서리만 약간 감쇠) 벽 밖 4m 에서 끊긴다.
            // 이전 값(11/30)은 옆 엘리베이터까지 들렸다.
            AudioSource roomTone = CreateAudio(
                parent,
                "SFX_RoomTone_01",
                new Vector3(6f, 2.6f, 6f),
                clip,
                true,
                0.26f,
                6f,
                10f
            );
            // 반경만으로는 벽 밖으로 새는 걸 막을 수 없어서, 방 상자를 벗어나면 소리를 닫는다.
            BindRoomBounds(steam);
            BindRoomBounds(roomTone);

            CreateAudio(
                parent,
                "SFX_Drip_01",
                new Vector3(1.2f, 0.4f, 9.8f),
                null,
                false,
                0.14f,
                1f,
                10f
            );
        }

        // 소스가 방 중앙에 있지 않아도 되도록, 방 중심을 소스 기준 오프셋으로 넘긴다.
        private static void BindRoomBounds(AudioSource source)
        {
            var ambience = source.gameObject.AddComponent<RoomBoundAmbience>();
            ambience.Setup(_roomCenter - source.transform.localPosition, _roomHalfExtents);
        }

        private static AudioSource CreateAudio(
            Transform parent,
            string name,
            Vector3 position,
            AudioClip clip,
            bool playOnAwake,
            float volume,
            float minDistance,
            float maxDistance
        )
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            AudioSource source = go.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = clip != null;
            source.playOnAwake = playOnAwake && clip != null;
            source.volume = volume;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = minDistance;
            source.maxDistance = maxDistance;
            source.dopplerLevel = 0f;
            go.AddComponent<AudioVolumeBinding>();
            return source;
        }

        private static void BuildHorrorLighting(Transform parent)
        {
            CreatePointLight(
                parent,
                "EmergencyRed_East",
                new Vector3(10.4f, 3.8f, 7.2f),
                new Color(0.95f, 0.055f, 0.025f),
                2.1f,
                5.2f
            );
            CreatePointLight(
                parent,
                "ColdLeak_North",
                new Vector3(3.8f, 4.5f, 10.2f),
                new Color(0.18f, 0.34f, 0.42f),
                0.65f,
                4.2f
            );
        }

        private static void CreatePointLight(
            Transform parent,
            string name,
            Vector3 position,
            Color color,
            float intensity,
            float range
        )
        {
            var lightObject = new GameObject(name);
            lightObject.transform.SetParent(parent, false);
            lightObject.transform.localPosition = position;
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
        }

        private static void BuildTestScene()
        {
            Scene scene = EditorSceneManager.NewScene(
                NewSceneSetup.EmptyScene,
                NewSceneMode.Single
            );
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RoomPrefab);
            GameObject room = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            room.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            var cameraObject = new GameObject("Preview Camera");
            Camera camera = cameraObject.AddComponent<Camera>();
            cameraObject.AddComponent<AudioListener>();
            cameraObject.transform.position = new Vector3(6f, 2.2f, 1.8f);
            cameraObject.transform.LookAt(new Vector3(6f, 2.5f, 6f));
            camera.fieldOfView = 68f;

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.055f, 0.065f, 0.075f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.018f, 0.022f, 0.026f);
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.022f;

            EditorSceneManager.SaveScene(scene, TestScene);
            Selection.activeGameObject = room;
        }
    }
}
