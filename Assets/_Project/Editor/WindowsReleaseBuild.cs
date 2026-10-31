using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// master 배포 CI(game-release 작업)가 batchmode로 부르는 Windows 64비트 빌드.
// 출력 경로와 exe 이름은 Velopack 패키징(--mainExe S15P31E107.exe)과 기존 설치본이 기대하는 값이라 바꾸지 않는다.
internal static class WindowsReleaseBuild
{
    private const string OutputPath = "Builds/Velopack/PhoneBooth/S15P31E107.exe";

    // unity-editor -batchmode -executeMethod WindowsReleaseBuild.Build -releaseVersion 1.0.2
    public static void Build()
    {
        string version = ReadArgument("-releaseVersion");
        if (!string.IsNullOrEmpty(version))
        {
            PlayerSettings.bundleVersion = version;
        }

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = EditorBuildSettings
                .scenes.Where(scene => scene.enabled)
                .Select(scene => scene.path)
                .ToArray(),
            locationPathName = OutputPath,
            targetGroup = BuildTargetGroup.Standalone,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        Debug.Log(
            $"[WindowsReleaseBuild] {report.summary.result} {version}: {OutputPath} "
                + $"({report.summary.totalSize / (1024 * 1024)} MB, 오류 {report.summary.totalErrors})"
        );
        EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }

    private static string ReadArgument(string name)
    {
        string[] args = System.Environment.GetCommandLineArgs();
        int index = System.Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }
}
