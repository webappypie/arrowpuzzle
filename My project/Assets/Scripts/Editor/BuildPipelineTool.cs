using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ArrowPuzzle.Editor
{
    public static class BuildPipelineTool
    {
        [MenuItem("ArrowPuzzle/Configure Mobile Player Settings")]
        public static void ConfigureMobileSettings()
        {
            PlayerSettings.productName = "Arrow Escape";
            PlayerSettings.companyName = "ArrowEscapeStudio";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;

            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.arrowescape.puzzle");
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, "com.arrowescape.puzzle");

            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

            PlayerSettings.iOS.targetOSVersionString = "14.0";
            AssetDatabase.SaveAssets();
        }

        [MenuItem("ArrowPuzzle/Build Android Internal Debug APK")]
        public static void BuildAndroidDebugApkFromCli()
        {
            ConfigureMobileSettings();

            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Builds", "Android"));
            Directory.CreateDirectory(outDir);
            string apkPath = Path.Combine(outDir, "ArrowEscape_InternalDebug.apk");

            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/SampleScene.unity" },
                locationPathName = apkPath,
                target = BuildTarget.Android,
                options = BuildOptions.Development
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[BuildPipelineTool] Internal Debug APK SUCCEEDED: {apkPath} ({summary.totalSize / (1024f * 1024f):F2} MB, {summary.totalTime.TotalSeconds:F1}s)");
            }
            else
            {
                throw new BuildFailedException($"Internal Debug APK build failed: {summary.result} ({summary.totalErrors} errors)");
            }
        }

        [MenuItem("ArrowPuzzle/Build Android APK")]
        public static void BuildAndroidApkFromMenu()
        {
            BuildAndroidApkFromCli();
        }

        public static void BuildAndroidApkFromCli()
        {
            ConfigureMobileSettings();

            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Builds", "Android"));
            Directory.CreateDirectory(outDir);
            string apkPath = Path.Combine(outDir, "ArrowEscape.apk");

            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/SampleScene.unity" },
                locationPathName = apkPath,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[BuildPipelineTool] Android APK build SUCCEEDED: {apkPath} ({summary.totalSize / (1024f * 1024f):F2} MB, {summary.totalTime.TotalSeconds:F1}s)");
            }
            else
            {
                throw new BuildFailedException($"Android APK build failed: {summary.result} ({summary.totalErrors} errors)");
            }
        }
    }
}
