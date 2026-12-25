using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ArrowPuzzle.Editor
{
    public static class BuildPipelineTool
    {
        private const string PackageName = "com.webappypie.arrowfreeway";
        private const string IconDir = "Assets/Branding/Icon/";

        // Signing material lives outside the repository; passwords are read at build time and never saved here.
        private const string KeystoreDir = "../../Keystore/ArrowFreeway";
        private const string KeystoreFile = "arrowfreeway.keystore";
        private const string CredentialsFile = "arrowfreeway_credentials.txt";

        [MenuItem("ArrowPuzzle/Configure Mobile Player Settings")]
        public static void ConfigureMobileSettings()
        {
            PlayerSettings.productName = "Arrow Freeway";
            PlayerSettings.companyName = "WebAppyPie";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;

            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageName);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, PackageName);

            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel25;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)36;
            PlayerSettings.Android.useCustomKeystore = false;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

            PlayerSettings.iOS.targetOSVersionString = "14.0";
            ApplyIcons();
            AssetDatabase.SaveAssets();
        }

        [MenuItem("ArrowPuzzle/Build Android Internal Debug APK")]
        public static void BuildAndroidDebugApkFromCli()
        {
            ConfigureMobileSettings();

            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "Android"));
            Directory.CreateDirectory(outDir);
            string apkPath = Path.Combine(outDir, "ArrowFreeway_InternalDebug.apk");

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

            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "Android"));
            Directory.CreateDirectory(outDir);
            string apkPath = Path.Combine(outDir, "ArrowFreeway.apk");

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

        [MenuItem("ArrowPuzzle/Build Android Release (AAB + APK)")]
        public static void BuildAndroidReleaseFromCli()
        {
            ConfigureMobileSettings();

            string keystoreDir = Path.GetFullPath(Path.Combine(Application.dataPath, KeystoreDir));
            Dictionary<string, string> creds = ReadCredentials(Path.Combine(keystoreDir, CredentialsFile));
            bool previousAppBundle = EditorUserBuildSettings.buildAppBundle;
            try
            {
                PlayerSettings.Android.useCustomKeystore = true;
                PlayerSettings.Android.keystoreName = Path.Combine(keystoreDir, KeystoreFile).Replace('\\', '/');
                PlayerSettings.Android.keystorePass = creds["Keystore password"];
                PlayerSettings.Android.keyaliasName = creds["Key alias"];
                PlayerSettings.Android.keyaliasPass = creds["Key password"];

                BuildRelease(true);
                BuildRelease(false);
            }
            finally
            {
                EditorUserBuildSettings.buildAppBundle = previousAppBundle;
                PlayerSettings.Android.keystorePass = string.Empty;
                PlayerSettings.Android.keyaliasPass = string.Empty;
                PlayerSettings.Android.keystoreName = string.Empty;
                PlayerSettings.Android.keyaliasName = string.Empty;
                PlayerSettings.Android.useCustomKeystore = false;
                AssetDatabase.SaveAssets();
            }
        }

        private static void BuildRelease(bool appBundle)
        {
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "Android", "Release"));
            Directory.CreateDirectory(outDir);
            string name = $"ArrowFreeway_{PlayerSettings.bundleVersion}_{PlayerSettings.Android.bundleVersionCode}";
            string path = Path.Combine(outDir, name + (appBundle ? ".aab" : ".apk"));

            EditorUserBuildSettings.buildAppBundle = appBundle;
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/SampleScene.unity" },
                locationPathName = path,
                target = BuildTarget.Android,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"Release build failed: {report.summary.result} ({report.summary.totalErrors} errors)");
            Debug.Log($"[BuildPipelineTool] Release SUCCEEDED: {path} ({report.summary.totalTime.TotalSeconds:F1}s)");
        }

        private static Dictionary<string, string> ReadCredentials(string path)
        {
            if (!File.Exists(path)) throw new BuildFailedException($"Keystore credentials file not found: {path}");
            var values = new Dictionary<string, string>();
            foreach (string line in File.ReadAllLines(path))
            {
                int split = line.IndexOf(':');
                if (split > 0) values[line.Substring(0, split).Trim()] = line.Substring(split + 1).Trim();
            }
            foreach (string key in new[] { "Keystore password", "Key alias", "Key password" })
                if (!values.TryGetValue(key, out string value) || value.Length == 0)
                    throw new BuildFailedException($"'{key}' is missing in {path}");
            return values;
        }

        private static void ApplyIcons()
        {
            Texture2D full = LoadIcon("icon_full.png");
            Texture2D[] adaptive = { LoadIcon("icon_background.png"), LoadIcon("icon_foreground.png"), LoadIcon("icon_monochrome.png") };
            Texture2D round = LoadIcon("icon_round.png");
            Texture2D legacy = LoadIcon("icon_legacy.png");

            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { full }, IconKind.Any);
            foreach (PlatformIconKind kind in PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.Android))
            {
                PlatformIcon[] icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
                foreach (PlatformIcon icon in icons)
                {
                    if (icon.maxLayerCount > 1) icon.SetTextures(adaptive.Take(icon.maxLayerCount).ToArray());
                    else icon.SetTexture(kind.ToString().IndexOf("Round", StringComparison.OrdinalIgnoreCase) >= 0 ? round : legacy);
                }
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
            }
        }

        private static Texture2D LoadIcon(string file)
        {
            string path = IconDir + file;
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
                throw new BuildFailedException($"Icon not found: {path}");
            if (importer.mipmapEnabled || importer.textureCompression != TextureImporterCompression.Uncompressed || !importer.alphaIsTransparency)
            {
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.maxTextureSize = 1024;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
