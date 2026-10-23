using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// ML-Agents 학습 서버에 올릴 Linux Dedicated Server 빌드. 학습 씬만 넣고 Git이 제외하는 Builds/에 만든다.
internal static class MlAgentsServerBuild
{
    private const string PipelineTestScene =
        "Assets/_Project/Scenes/Sandbox/MlAgentsPipelineTest.unity";
    private const string MonsterTrainingScene =
        "Assets/_Project/Scenes/Sandbox/MonsterTraining.unity";

    [MenuItem("Tools/Monster AI/Build PipelineTest Linux Server")]
    public static void BuildPipelineTest()
    {
        Build(PipelineTestScene, "PipelineTest");
    }

    [MenuItem("Tools/Monster AI/Build MonsterTraining Linux Server")]
    public static void BuildMonsterTraining()
    {
        Build(MonsterTrainingScene, "MonsterTraining");
    }

    private static void Build(string scenePath, string name)
    {
        // BuildPlayer는 활성 플랫폼을 Linux Server로 바꾼 채 끝나므로 빌드 뒤 원래 플랫폼으로 되돌린다.
        BuildTarget previousTarget = EditorUserBuildSettings.activeBuildTarget;
        StandaloneBuildSubtarget previousSubtarget =
            EditorUserBuildSettings.standaloneBuildSubtarget;

        string outputDirectory = Path.Combine("Builds", "LinuxServer", name);
        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = new[] { scenePath },
            locationPathName = Path.Combine(outputDirectory, name + ".x86_64"),
            targetGroup = BuildTargetGroup.Standalone,
            target = BuildTarget.StandaloneLinux64,
            subtarget = (int)StandaloneBuildSubtarget.Server,
            options = BuildOptions.None,
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        Debug.Log(
            $"{name} Linux Server 빌드 {report.summary.result}: {outputDirectory} "
                + $"({report.summary.totalSize / (1024 * 1024)} MB)"
        );

        EditorUserBuildSettings.standaloneBuildSubtarget = previousSubtarget;
        EditorUserBuildSettings.SwitchActiveBuildTarget(
            BuildPipeline.GetBuildTargetGroup(previousTarget),
            previousTarget
        );
    }
}
