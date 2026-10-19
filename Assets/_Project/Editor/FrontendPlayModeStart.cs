using UnityEditor;
using UnityEditor.SceneManagement;

// 메뉴·로비 씬을 연 채로 Play해도 NetworkManager가 있는 Bootstrap부터 시작한다.
// 샌드박스 씬은 단독으로 테스트하므로 그대로 둔다.
[InitializeOnLoad]
internal static class FrontendPlayModeStart
{
    private const string FrontendSceneFolder = "Assets/_Project/Scenes/Frontend/";
    private const string BootstrapScenePath = FrontendSceneFolder + "Bootstrap.unity";

    static FrontendPlayModeStart()
    {
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.ExitingEditMode)
        {
            return;
        }

        var activeScenePath = EditorSceneManager.GetActiveScene().path;
        EditorSceneManager.playModeStartScene = activeScenePath.StartsWith(FrontendSceneFolder)
            ? AssetDatabase.LoadAssetAtPath<SceneAsset>(BootstrapScenePath)
            : null;
    }
}
