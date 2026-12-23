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
        private const string MainIconPath = "Assets/GameArt/AppIcon/fruit_streak_app_icon.png";
        private const string AdaptiveIconPath = "Assets/GameArt/AppIcon/fruit_streak_app_icon_adaptive.png";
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
            BuildApkInternal(DefaultApkRelativePath, revealInFinder: true);
        }

        /// <summary>
        /// Batchmode entry point:
        /// Unity.exe -batchmode -quit -projectPath "<dir>" -executeMethod SortStreak.EditorTools.AndroidApkBuilder.BuildApkBatch
        /// </summary>
        public static void BuildApkBatch()
        {
            string output = DefaultApkRelativePath;
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "-apkOutput", StringComparison.OrdinalIgnoreCase))
                {
                    output = args[i + 1];
                    break;
                }
            }

            bool ok = BuildApkInternal(output, revealInFinder: false);
            if (!ok)
                EditorApplication.Exit(1);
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

        public static void ApplyAppIcon()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            EnsureIconImporter(MainIconPath);
            EnsureIconImporter(AdaptiveIconPath);

            var mainTex = AssetDatabase.LoadAssetAtPath<Texture2D>(MainIconPath);
            var adaptTex = AssetDatabase.LoadAssetAtPath<Texture2D>(AdaptiveIconPath) ?? mainTex;
            if (mainTex == null)
            {
                Debug.LogWarning($"[AndroidApkBuilder] App icon not found at {MainIconPath}");
                return;
            }

            // 1. Default Project Icon (shows in PlayerSettings & fallback on all platforms)
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { mainTex }, IconKind.Any);

            // 2. Android Adaptive Icons (API 26+)
            var adaptiveSlots = PlayerSettings.GetPlatformIcons(BuildTargetGroup.Android, AndroidPlatformIconKind.Adaptive);
            if (adaptiveSlots != null && adaptiveSlots.Length > 0)
            {
                for (int i = 0; i < adaptiveSlots.Length; i++)
                {
                    // Layer 0 = Background, Layer 1 = Foreground (both use full-bleed padded icon so mask looks crisp!)
                    adaptiveSlots[i].SetTextures(adaptTex, adaptTex);
                }
                PlayerSettings.SetPlatformIcons(BuildTargetGroup.Android, AndroidPlatformIconKind.Adaptive, adaptiveSlots);
            }

            // 3. Android Round & Legacy Icons (API < 26 & launchers using round/legacy slots)
            var roundSlots = PlayerSettings.GetPlatformIcons(BuildTargetGroup.Android, AndroidPlatformIconKind.Round);
            if (roundSlots != null && roundSlots.Length > 0)
            {
                for (int i = 0; i < roundSlots.Length; i++) roundSlots[i].SetTexture(mainTex);
                PlayerSettings.SetPlatformIcons(BuildTargetGroup.Android, AndroidPlatformIconKind.Round, roundSlots);
            }

            var legacySlots = PlayerSettings.GetPlatformIcons(BuildTargetGroup.Android, AndroidPlatformIconKind.Legacy);
            if (legacySlots != null && legacySlots.Length > 0)
            {
                for (int i = 0; i < legacySlots.Length; i++) legacySlots[i].SetTexture(mainTex);
                PlayerSettings.SetPlatformIcons(BuildTargetGroup.Android, AndroidPlatformIconKind.Legacy, legacySlots);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[AndroidApkBuilder] Applied Android Default + Adaptive + Round + Legacy icons from {MainIconPath}");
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

        private static bool BuildApkInternal(string relativeOrFullPath, bool revealInFinder)
        {
            // 1. Refresh, apply App Icon + Splash, optimize Android ASTC textures, ensure AdsConfig, and rebuild PolishRegistry!
            ApplyAppIcon();
            ApplySplashScreen();
            AndroidTextureOptimizer.OptimizeAll();
            AdsConfigSetup.EnsureConfigAssetExists();
            PolishRegistryBuilder.RebuildRegistry();

            // 2. Ensure official product name, strict Portrait lock, Release R8 Minify, Android APK target & Min SDK 24
            PlayerSettings.productName = "Fruit Streak";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
            PlayerSettings.Android.minifyRelease = true;
            if (PlayerSettings.Android.minSdkVersion < AndroidSdkVersions.AndroidApiLevel24)
                PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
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

            Debug.Log($"[AndroidApkBuilder] Starting Android APK build -> {apkPath}");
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
    }
}
