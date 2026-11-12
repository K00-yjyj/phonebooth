using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FactoryEscape.Trailer.Editor
{
    // 트레일러 촬영을 버튼으로 다루는 창. 컷 켜고 끄기, 팀원(고스트) 기록·본 촬영 전환, Play 중 카메라 자리 저장을 한곳에 모은다.
    // 컷 체크는 Hierarchy에서 컷 오브젝트를 켜고 끄는 것과 같다. 켜 둔 컷만 위에서부터 순서대로 재생된다.
    public sealed class TrailerPanel : EditorWindow
    {
        private const string ScenePath = "Assets/_Project/Trailer/Trailer.unity";

        [MenuItem("Factory Escape/Trailer/Trailer Panel")]
        private static void Open()
        {
            GetWindow<TrailerPanel>("트레일러");
        }

        private void OnInspectorUpdate()
        {
            Repaint();
        }

        private void OnGUI()
        {
            var launcher = Object.FindFirstObjectByType<TrailerLauncher>(
                FindObjectsInactive.Include
            );
            if (launcher == null)
            {
                EditorGUILayout.HelpBox("Trailer 씬이 열려 있지 않습니다.", MessageType.Info);
                if (
                    !EditorApplication.isPlaying
                    && GUILayout.Button("Trailer 씬 열기", GUILayout.Height(30))
                )
                {
                    EditorSceneManager.OpenScene(ScenePath);
                }

                return;
            }

            bool playing = EditorApplication.isPlaying;
            using (new EditorGUI.DisabledScope(playing))
            {
                DrawShotToggles(launcher);
                DrawTakeChoice(launcher);
            }

            EditorGUILayout.Space(8);
            if (GUILayout.Button(playing ? "■ 정지" : "▶ Play", GUILayout.Height(36)))
            {
                EditorApplication.isPlaying = !playing;
            }

            if (playing)
            {
                DrawCameraTools(launcher);
            }
            else
            {
                EditorGUILayout.HelpBox(
                    "녹화는 Window > General > Recorder > Recorder Window에서 Start Recording을 누른 뒤 Play합니다.",
                    MessageType.None
                );
            }
        }

        // Hierarchy 순서대로 컷을 보여 주고 체크로 켜고 끈다.
        private static void DrawShotToggles(TrailerLauncher launcher)
        {
            EditorGUILayout.LabelField("1. 나올 컷 (위에서부터 순서대로)", EditorStyles.boldLabel);
            foreach (Transform child in launcher.transform)
            {
                bool isLogo = child.GetComponent<TrailerLogoShot>() != null;
                if (!isLogo && child.GetComponent<TrailerShot>() == null)
                {
                    continue;
                }

                string label = isLogo ? $"{child.name} (켜면 이것만 나옴)" : child.name;
                bool active = EditorGUILayout.ToggleLeft(label, child.gameObject.activeSelf);
                if (active != child.gameObject.activeSelf)
                {
                    Undo.RecordObject(child.gameObject, "Toggle Trailer Shot");
                    child.gameObject.SetActive(active);
                    EditorSceneManager.MarkSceneDirty(launcher.gameObject.scene);
                }
            }
        }

        // 켜 둔 직접 플레이 컷이 있으면 이번 Play를 본 촬영으로 할지, 어느 팀원을 기록할지 고른다.
        private static void DrawTakeChoice(TrailerLauncher launcher)
        {
            var player = FirstActive<TrailerPlayer>(launcher);
            if (player == null)
            {
                return;
            }

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField($"2. 이번 Play ({player.name})", EditorStyles.boldLabel);
            var playerData = new SerializedObject(player);
            var record = playerData.FindProperty("_recordTake");
            if (Choice("본 촬영 (내 캐릭터 + 기록한 팀원들)", record.objectReferenceValue == null))
            {
                record.objectReferenceValue = null;
            }

            foreach (var ghost in player.GetComponentsInChildren<TrailerGhost>(true))
            {
                var take =
                    new SerializedObject(ghost).FindProperty("_take").objectReferenceValue
                    as TrailerGhostTake;
                if (take == null)
                {
                    continue;
                }

                string state =
                    take.Frames.Count > 0 ? $"{take.Duration:0.0}초 기록됨" : "비어 있음";
                if (Choice($"{ghost.name} 기록하기 ({state})", record.objectReferenceValue == take))
                {
                    record.objectReferenceValue = take;
                }
            }

            if (playerData.ApplyModifiedProperties())
            {
                EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
            }

            EditorGUILayout.HelpBox(
                record.objectReferenceValue == null
                    ? "미로 입구에서 시작합니다. 기록한 팀원이 같이 움직입니다."
                    : "관찰 복도에서 시작합니다. 팀원 역할로 움직이고 정지하면 저장됩니다.",
                MessageType.None
            );
        }

        // Play 중: 지금 재생 중인 컷의 카메라를 Scene 뷰 시점으로 옮기고, 정지하면 씬에 남긴다.
        private static void DrawCameraTools(TrailerLauncher launcher)
        {
            var shot = FirstActive<TrailerShot>(launcher);
            var camera = shot != null ? shot.transform.Find("VirtualCamera") : null;
            if (camera == null)
            {
                EditorGUILayout.HelpBox(
                    "컷이 시작되면 카메라를 맞출 수 있습니다.",
                    MessageType.None
                );
                return;
            }

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField($"3. 카메라 맞추기 ({shot.name})", EditorStyles.boldLabel);
            var lens = camera.GetComponent<CinemachineCamera>();
            if (lens != null)
            {
                lens.Lens.FieldOfView = EditorGUILayout.Slider(
                    "줌 (화각)",
                    lens.Lens.FieldOfView,
                    10f,
                    90f
                );
            }

            var sceneView = SceneView.lastActiveSceneView;
            using (new EditorGUI.DisabledScope(sceneView == null))
            {
                if (GUILayout.Button("Scene 뷰 시점으로 카메라 옮기기", GUILayout.Height(28)))
                {
                    camera.SetPositionAndRotation(
                        sceneView.camera.transform.position,
                        sceneView.camera.transform.rotation
                    );
                    TrailerCameraKeeper.Keep(camera);
                }
            }

            if (GUILayout.Button("지금 카메라 그대로 저장", GUILayout.Height(24)))
            {
                TrailerCameraKeeper.Keep(camera);
            }

            EditorGUILayout.HelpBox(
                "저장한 자리·줌은 정지하면 씬에 들어갑니다. 그다음 Ctrl+S로 씬을 저장하세요.",
                MessageType.None
            );
        }

        // 편집 중에는 켜 둔 컷, Play 중에는 지금 재생 중인 컷에서 찾는다.
        private static T FirstActive<T>(TrailerLauncher launcher)
            where T : Component
        {
            foreach (Transform child in launcher.transform)
            {
                if (child.gameObject.activeSelf && child.TryGetComponent<T>(out var found))
                {
                    return found;
                }
            }

            return null;
        }

        private static bool Choice(string label, bool selected)
        {
            return EditorGUILayout.ToggleLeft(label, selected) && !selected;
        }
    }
}
