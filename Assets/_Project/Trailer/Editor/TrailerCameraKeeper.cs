using FactoryEscape.Trailer;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;

namespace FactoryEscape.Trailer.Editor
{
    // 트레일러 맵은 Play 중에만 생기므로 카메라 자리도 Play 중에 맞춘다.
    // Play 중 선택한 컷 카메라의 위치·방향·화각을 기억해 두었다가 Play를 끄면 씬에 그대로 적용한다.
    [InitializeOnLoad]
    public static class TrailerCameraKeeper
    {
        private const string KeptKey = "TrailerCameraKeeper.Kept";

        static TrailerCameraKeeper()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem("Factory Escape/Trailer/Keep Selected Camera %&k")]
        private static void KeepSelected()
        {
            Keep(Selection.activeTransform);
        }

        // Play 중 이 카메라의 위치·방향·화각을 기억한다. Play를 끄면 씬에 적용된다.
        public static void Keep(Transform selected)
        {
            var launcher =
                selected != null ? selected.GetComponentInParent<TrailerLauncher>(true) : null;
            if (launcher == null)
            {
                Debug.LogWarning("[Trailer] TrailerLauncher 아래의 카메라를 선택하세요.");
                return;
            }

            var lens = selected.GetComponent<CinemachineCamera>();
            var kept = new KeptCamera
            {
                Path = PathFrom(launcher.transform, selected),
                Position = selected.position,
                Rotation = selected.rotation,
                FieldOfView = lens != null ? lens.Lens.FieldOfView : 0f,
            };
            SessionState.SetString(KeptKey, JsonUtility.ToJson(kept));
            Debug.Log($"[Trailer] {kept.Path} 자리를 기억했습니다. Play를 끄면 씬에 적용됩니다.");
        }

        [MenuItem("Factory Escape/Trailer/Keep Selected Camera %&k", true)]
        private static bool CanKeep()
        {
            return EditorApplication.isPlaying && Selection.activeTransform != null;
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredEditMode)
            {
                return;
            }

            string json = SessionState.GetString(KeptKey, string.Empty);
            SessionState.EraseString(KeptKey);
            if (string.IsNullOrEmpty(json))
            {
                return;
            }

            var kept = JsonUtility.FromJson<KeptCamera>(json);
            var launcher = Object.FindFirstObjectByType<TrailerLauncher>(
                FindObjectsInactive.Include
            );
            var target = launcher != null ? launcher.transform.Find(kept.Path) : null;
            if (target == null)
            {
                Debug.LogWarning(
                    $"[Trailer] {kept.Path}를 찾지 못해 카메라 자리를 적용하지 못했습니다."
                );
                return;
            }

            Undo.RecordObject(target, "Keep Trailer Camera");
            target.SetPositionAndRotation(kept.Position, kept.Rotation);
            var lens = target.GetComponent<CinemachineCamera>();
            if (lens != null && kept.FieldOfView > 0f)
            {
                Undo.RecordObject(lens, "Keep Trailer Camera");
                lens.Lens.FieldOfView = kept.FieldOfView;
            }

            Selection.activeTransform = target;
            Debug.Log($"[Trailer] {kept.Path} 자리를 적용했습니다. 씬을 저장하세요.");
        }

        private static string PathFrom(Transform root, Transform target)
        {
            string path = target.name;
            for (
                var parent = target.parent;
                parent != null && parent != root;
                parent = parent.parent
            )
            {
                path = parent.name + "/" + path;
            }

            return path;
        }

        [System.Serializable]
        private struct KeptCamera
        {
            public string Path;
            public Vector3 Position;
            public Quaternion Rotation;
            public float FieldOfView;
        }
    }
}
