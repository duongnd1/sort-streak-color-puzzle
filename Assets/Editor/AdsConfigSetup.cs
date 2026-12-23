using System.Collections.Generic;
using System.IO;
using SortStreak.Ads;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace SortStreak.EditorTools
{
    /// <summary>
    /// Editor tooling for AdMob-only + Godot Ads configuration (Ads/ads.txt + GodotAds).
    /// Creates Assets/Resources/Ads/AdsConfig.asset and toggles SORTSTREAK_ADMOB /
    /// SORTSTREAK_FIREBASE_REMOTE_CONFIG scripting defines safely across Android & iOS.
    /// </summary>
    public static class AdsConfigSetup
    {
        public const string ConfigAssetPath = "Assets/Resources/Ads/AdsConfig.asset";
        public const string GoogleServicesAssetPath = "Assets/google-services.json";
        private const string AdMobDefine = "SORTSTREAK_ADMOB";
        private const string FirebaseRcDefine = "SORTSTREAK_FIREBASE_REMOTE_CONFIG";
        private const string FirebaseAnalyticsDefine = "SORTSTREAK_FIREBASE_ANALYTICS";

        [MenuItem("SortStreak/Ads/Sync Android Package Name from google-services.json", false, 15)]
        public static void SyncPackageNameFromGoogleServices()
        {
            if (!File.Exists(GoogleServicesAssetPath))
            {
                Debug.LogWarning($"[AdsConfigSetup] {GoogleServicesAssetPath} not found.");
                return;
            }
            string json = File.ReadAllText(GoogleServicesAssetPath);
            const string key = "\"package_name\"";
            int idx = json.IndexOf(key, System.StringComparison.Ordinal);
            if (idx < 0)
            {
                Debug.LogWarning("[AdsConfigSetup] package_name not found in Assets/google-services.json.");
                return;
            }
            int colon = json.IndexOf(':', idx + key.Length);
            int q1 = colon >= 0 ? json.IndexOf('"', colon + 1) : -1;
            int q2 = q1 >= 0 ? json.IndexOf('"', q1 + 1) : -1;
            if (q1 < 0 || q2 <= q1 + 1)
            {
                Debug.LogWarning("[AdsConfigSetup] Failed to parse package_name from Assets/google-services.json.");
                return;
            }
            string pkg = json.Substring(q1 + 1, q2 - q1 - 1).Trim();
            if (string.IsNullOrEmpty(pkg)) return;

            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, pkg);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log($"[AdsConfigSetup] Synced Android Package Name to '{pkg}' from {GoogleServicesAssetPath}");
        }

        [MenuItem("SortStreak/Ads/Create or Select AdsConfig Asset", false, 10)]
        public static void CreateOrSelectConfigMenu()
        {
            var asset = EnsureConfigAssetExists();
            if (asset != null)
            {
                Selection.activeObject = asset;
                EditorGUIUtility.PingObject(asset);
            }
        }

        /// <summary>
        /// Batchmode & BuildPipeline entry point to ensure Assets/Resources/Ads/AdsConfig.asset exists.
        /// </summary>
        public static AdsRemoteConfig EnsureConfigAssetExists()
        {
            var existing = AssetDatabase.LoadAssetAtPath<AdsRemoteConfig>(ConfigAssetPath);
            if (existing != null)
            {
                Debug.Log($"[AdsConfigSetup] Verified existing AdsConfig at {ConfigAssetPath}");
                return existing;
            }

            string dir = Path.GetDirectoryName(ConfigAssetPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            var asset = ScriptableObject.CreateInstance<AdsRemoteConfig>();
            AssetDatabase.CreateAsset(asset, ConfigAssetPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log($"[AdsConfigSetup] Created AdMob + Godot AdsConfig asset at {ConfigAssetPath}");
            return asset;
        }

        [MenuItem("SortStreak/Ads/Enable AdMob SDK (Add SORTSTREAK_ADMOB)", false, 30)]
        public static void EnableAdMobDefine()
        {
            SetDefineForMobile(AdMobDefine, true);
            Debug.Log("[AdsConfigSetup] Added SORTSTREAK_ADMOB for Android & iOS. Make sure GoogleMobileAds Unity package is imported.");
        }

        [MenuItem("SortStreak/Ads/Use Mock Ad Simulator (Remove SORTSTREAK_ADMOB)", false, 31)]
        public static void DisableAdMobDefine()
        {
            SetDefineForMobile(AdMobDefine, false);
            Debug.Log("[AdsConfigSetup] Removed SORTSTREAK_ADMOB -> using interactive MockAdProvider simulator.");
        }

        [MenuItem("SortStreak/Ads/Enable Firebase Remote Config + Analytics", false, 40)]
        public static void EnableFirebaseRcDefine()
        {
            SetDefineForMobile(FirebaseRcDefine, true);
            SetDefineForMobile(FirebaseAnalyticsDefine, true);
            if (File.Exists(GoogleServicesAssetPath))
                AssetDatabase.ImportAsset(GoogleServicesAssetPath, ImportAssetOptions.ForceUpdate);
            Debug.Log("[AdsConfigSetup] Added SORTSTREAK_FIREBASE_REMOTE_CONFIG + SORTSTREAK_FIREBASE_ANALYTICS for Android, iOS & Standalone.");
        }

        [MenuItem("SortStreak/Ads/Disable Firebase Remote Config + Analytics", false, 41)]
        public static void DisableFirebaseRcDefine()
        {
            SetDefineForMobile(FirebaseRcDefine, false);
            SetDefineForMobile(FirebaseAnalyticsDefine, false);
            Debug.Log("[AdsConfigSetup] Removed SORTSTREAK_FIREBASE_REMOTE_CONFIG + SORTSTREAK_FIREBASE_ANALYTICS.");
        }

        [MenuItem("SortStreak/Ads/QA/Toggle Debug No-Ads", false, 60)]
        public static void ToggleDebugNoAds()
        {
            bool next = !GodotAdPolicy.IsDebugNoAds;
            GodotAdPolicy.IsDebugNoAds = next;
            Debug.Log($"[AdsConfigSetup] Debug No-Ads = {next}");
        }

        [MenuItem("SortStreak/Ads/QA/Reset Ad Policy Prefs (Fresh Install)", false, 61)]
        public static void ResetAdPolicyPrefs()
        {
            GodotAdPolicy.ResetAllPrefsForQa();
            Debug.Log("[AdsConfigSetup] Reset all Godot Ad Policy PlayerPrefs to fresh install state.");
        }

        [MenuItem("SortStreak/Ads/QA/Reset First-Time Progress (Test Level 1 Tutorial)", false, 62)]
        public static void ResetFirstTimeProgress()
        {
            if (!EditorUtility.DisplayDialog(
                "Reset First-Time Progress",
                "Clear local PlayerPrefs progress so next Play enters Level 1 Tutorial directly?",
                "Reset",
                "Cancel"))
                return;
            PlayerPrefs.DeleteAll();
            PlayerPrefs.Save();
            Debug.Log("[AdsConfigSetup] Cleared PlayerPrefs -> next Play will launch directly into Level 1 Tutorial!");
        }

        private static void SetDefineForMobile(string symbol, bool enable)
        {
            NamedBuildTarget[] targets = { NamedBuildTarget.Android, NamedBuildTarget.iOS, NamedBuildTarget.Standalone };
            foreach (var target in targets)
            {
                string raw = PlayerSettings.GetScriptingDefineSymbols(target);
                var list = new List<string>();
                if (!string.IsNullOrEmpty(raw))
                {
                    foreach (var s in raw.Split(';'))
                    {
                        string trimmed = s.Trim();
                        if (!string.IsNullOrEmpty(trimmed) && trimmed != symbol)
                            list.Add(trimmed);
                    }
                }
                if (enable) list.Add(symbol);
                PlayerSettings.SetScriptingDefineSymbols(target, string.Join(";", list));
            }
            AssetDatabase.SaveAssets();
        }
    }
}
