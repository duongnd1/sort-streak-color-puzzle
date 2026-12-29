using System;
using System.IO;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SortStreak.EditorTools
{
    public static class AndroidApkBuilder
    {
        private const string DefaultApkRelativePath = "Builds/FruitStreak_v1.4.0_Latest.apk";
        private const string TestApkRelativePath = "Builds/FruitStreak_v1.4.0_TEST.apk";
        private const string QaDefineSymbol = "SORTSTREAK_QA_TEST";
        private const string IconFolder = "Assets/GameArt/AppIcon/Android/";
        private const string LoadingSplashPath = "Assets/Resources/FruitSwipeArt/Sprites/UI/Loading/loading_bg.png";

        [MenuItem("SortStreak/Build/Apply App Icon Only")]
        public static void ApplyAppIconMenu()
        {
            ApplyAppIcon();
        }

        [MenuItem("SortStreak/Build/Apply Loading Splash & Hide Made With Unity")]
        public static void ApplySplashScreenMenu()
        {
            ApplySplashScreen();
        }

        [MenuItem("SortStreak/Build/Build Android APK")]
        public static void BuildApkMenu()
        {
            BuildApkInternal(DefaultApkRelativePath, revealInFinder: true, qaTestMode: false);
        }

        [MenuItem("SortStreak/Build/Build Android TEST APK (Level Picker + Auto Win)")]
        public static void BuildTestApkMenu()
        {
            BuildApkInternal(TestApkRelativePath, revealInFinder: true, qaTestMode: true);
        }

        /// <summary>
        /// Batchmode entry point (Production Release APK - zero QA buttons):
        /// Unity.exe -batchmode -quit -projectPath "<dir>" -executeMethod SortStreak.EditorTools.AndroidApkBuilder.BuildApkBatch
        /// </summary>
        public static void BuildApkBatch()
        {
            string output = ResolveOutputArg(DefaultApkRelativePath);
            bool ok = BuildApkInternal(output, revealInFinder: false, qaTestMode: false);
            if (!ok)
                EditorApplication.Exit(1);
        }

        /// <summary>
        /// Batchmode entry point (QA TEST APK with Level Picker + Auto Win button):
        /// Unity.exe -batchmode -quit -projectPath "<dir>" -executeMethod SortStreak.EditorTools.AndroidApkBuilder.BuildTestApkBatch
        /// </summary>
        public static void BuildTestApkBatch()
        {
            string output = ResolveOutputArg(TestApkRelativePath);
            bool ok = BuildApkInternal(output, revealInFinder: false, qaTestMode: true);
            if (!ok)
                EditorApplication.Exit(1);
        }

        private static string ResolveOutputArg(string fallback)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "-apkOutput", StringComparison.OrdinalIgnoreCase))
                    return args[i + 1];
            }
            return fallback;
        }

        private static void EnsureIconImporter(string assetPath)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;
            bool changed = false;
            if (importer.textureType != TextureImporterType.Default) { importer.textureType = TextureImporterType.Default; changed = true; }
            if (importer.npotScale != TextureImporterNPOTScale.None) { importer.npotScale = TextureImporterNPOTScale.None; changed = true; }
            if (importer.mipmapEnabled) { importer.mipmapEnabled = false; changed = true; }
            if (importer.maxTextureSize < 1024) { importer.maxTextureSize = 1024; changed = true; }
            if (importer.textureCompression != TextureImporterCompression.Uncompressed) { importer.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
            if (changed) importer.SaveAndReimport();
        }

        private static Texture2D LoadIcon(string name)
        {
            string path = IconFolder + name + ".png";
            EnsureIconImporter(path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path)
                ?? throw new BuildFailedException("Missing app icon: " + path);
        }

        public static void ApplyAppIcon()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            PlayerSettings.Android.optimizedFramePacing = false;
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { LoadIcon("play_store_512") }, IconKind.Any);
            var kinds = new[] { AndroidPlatformIconKind.Adaptive, AndroidPlatformIconKind.Round, AndroidPlatformIconKind.Legacy };
            foreach (var kind in kinds)
            {
                var slots = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
                foreach (var slot in slots)
                {
                    // IconKitchen starts at mdpi. Unity downsizes it for the ldpi slots.
                    string density = slot.width switch
                    {
                        432 or 192 => "xxxhdpi",
                        324 or 144 => "xxhdpi",
                        216 or 96 => "xhdpi",
                        162 or 72 => "hdpi",
                        _ => "mdpi"
                    };
                    if (kind == AndroidPlatformIconKind.Adaptive)
                        slot.SetTextures(LoadIcon("ic_launcher_background_" + density),
                            LoadIcon("ic_launcher_foreground_" + density));
                    else
                        slot.SetTexture(LoadIcon("ic_launcher_" + density));
                }
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, slots);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[AndroidApkBuilder] Applied IconKitchen icons from {IconFolder}");
        }

        public static void ApplySplashScreen()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.backgroundColor = new Color(0.23f, 0.65f, 0.96f, 1f);
            PlayerSettings.SplashScreen.blurBackgroundImage = false;
            PlayerSettings.SplashScreen.overlayOpacity = 0f;
            PlayerSettings.Android.splashScreenScale = AndroidSplashScreenScale.ScaleToFill;

            var splashSp = AssetDatabase.LoadAssetAtPath<Sprite>(LoadingSplashPath);
            if (splashSp != null)
            {
                PlayerSettings.SplashScreen.backgroundPortrait = splashSp;
                PlayerSettings.SplashScreen.background = splashSp;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[AndroidApkBuilder] Disabled 'Made with Unity' splash & applied loading_bg.png.");
        }

        private static bool BuildApkInternal(string relativeOrFullPath, bool revealInFinder, bool qaTestMode)
        {
            string originalAndroidDefines = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android);
            bool definesChanged = false;
            try
            {
                string nextDefines = SetDefineSymbol(originalAndroidDefines, QaDefineSymbol, qaTestMode);
                if (!string.Equals(nextDefines, originalAndroidDefines, StringComparison.Ordinal))
                {
                    PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.Android, nextDefines);
                    definesChanged = true;
                    Debug.Log($"[AndroidApkBuilder] Android ScriptingDefineSymbols ({(qaTestMode ? "TEST" : "RELEASE")}): {nextDefines}");
                }

                // 1. Refresh, apply App Icon + Splash, optimize Android ASTC textures, ensure AdsConfig, and rebuild PolishRegistry!
                ApplyAppIcon();
                ApplySplashScreen();
                AndroidTextureOptimizer.OptimizeAll();
                AdsConfigSetup.EnsureConfigAssetExists();
                PolishRegistryBuilder.RebuildRegistry();

                // 2. Ensure official product name, strict Portrait lock, Release R8 Minify, Android APK target & Min SDK 25 (Unity 6 minimum)
                PlayerSettings.productName = qaTestMode ? "Fruit Streak QA" : "Fruit Streak";
                PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
                PlayerSettings.allowedAutorotateToPortrait = true;
                PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
                PlayerSettings.allowedAutorotateToLandscapeLeft = false;
                PlayerSettings.allowedAutorotateToLandscapeRight = false;
                PlayerSettings.Android.minifyRelease = true;
                if (PlayerSettings.Android.minSdkVersion < AndroidSdkVersions.AndroidApiLevel25)
                    PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel25;
                EditorUserBuildSettings.buildAppBundle = false;
                if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                {
                    Debug.Log("[AndroidApkBuilder] Switching active build target to Android...");
                    EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
                }

                string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
                string apkPath = Path.IsPathRooted(relativeOrFullPath)
                    ? relativeOrFullPath
                    : Path.Combine(projectRoot, relativeOrFullPath);
                Directory.CreateDirectory(Path.GetDirectoryName(apkPath) ?? projectRoot);

                string[] scenes = { "Assets/Scenes/Main.unity" };
                var options = new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = apkPath,
                    target = BuildTarget.Android,
                    targetGroup = BuildTargetGroup.Android,
                    options = BuildOptions.None
                };

                Debug.Log($"[AndroidApkBuilder] Starting Android {(qaTestMode ? "TEST" : "RELEASE")} APK build -> {apkPath}");
                BuildReport report = BuildPipeline.BuildPlayer(options);
                BuildSummary summary = report.summary;

                if (summary.result == BuildResult.Succeeded)
                {
                    double mb = summary.totalSize / (1024.0 * 1024.0);
                    Debug.Log($"[AndroidApkBuilder] APK SUCCEEDED: {apkPath} ({mb:F2} MB, {summary.totalTime.TotalSeconds:F1}s)");
                    if (revealInFinder)
                        EditorUtility.RevealInFinder(apkPath);
                    return true;
                }

                Debug.LogError($"[AndroidApkBuilder] APK FAILED ({summary.result}): errors={summary.totalErrors}, warnings={summary.totalWarnings}");
                return false;
            }
            finally
            {
                if (definesChanged)
                    PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.Android, originalAndroidDefines);
                if (qaTestMode)
                    PlayerSettings.productName = "Fruit Streak";
                AssetDatabase.SaveAssets();
            }
        }

        private static string SetDefineSymbol(string existing, string symbol, bool enabled)
        {
            var parts = new System.Collections.Generic.List<string>();
            if (!string.IsNullOrEmpty(existing))
            {
                foreach (string raw in existing.Split(';'))
                {
                    string s = raw.Trim();
                    if (!string.IsNullOrEmpty(s) && !string.Equals(s, symbol, StringComparison.Ordinal))
                        parts.Add(s);
                }
            }
            if (enabled) parts.Add(symbol);
            return string.Join(";", parts);
        }
    }
}
