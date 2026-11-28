using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class DropGlitchBuilder
{
    const string ScenePath = "Assets/Scenes/SpectrumDemo.unity";
    const string OutputDir = "Builds/macOS";
    const string AppName = "DropGlitch.app";

    [MenuItem("DropGlitch/Build macOS App")]
    public static void BuildMacApp()
    {
        int code = RunMacBuild();
        if (Application.isBatchMode)
            EditorApplication.Exit(code);
    }

    // Unity -batchmode -quit -projectPath ... -executeMethod DropGlitchBuilder.BuildMacApp
    static int RunMacBuild()
    {
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        string outDir = Path.Combine(projectRoot, OutputDir);
        Directory.CreateDirectory(outDir);
        string appPath = Path.Combine(outDir, AppName);

        var options = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = appPath,
            target = BuildTarget.StandaloneOSX,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result == BuildResult.Succeeded)
        {
            Debug.Log("DropGlitch macOS build OK: " + appPath);
            if (!Application.isBatchMode)
                EditorUtility.RevealInFinder(appPath);
            return 0;
        }

        Debug.LogError("DropGlitch build failed: " + report.summary.result);
        return 1;
    }
}
