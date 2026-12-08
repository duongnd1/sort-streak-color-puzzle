using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SortStreak
{
    [InitializeOnLoad]
    public static class ApkIntegrationVerify
    {
        private const string CaptureKey = "SortStreak.ApkVerify.Capture";
        private const string ExitKey = "SortStreak.ApkVerify.Exit";
        private static int captureStep;

        static ApkIntegrationVerify()
        {
            EditorApplication.update += TickCapture;
            EditorApplication.playModeStateChanged += OnPlayModeState;
        }

        [MenuItem("Tools/Sort Streak/Reset Progress")]
        public static void ResetProgress()
        {
            PlayerPrefs.DeleteAll();
            PlayerPrefs.Save();
            Debug.Log("[SortStreak] Progress reset to Level 1.");
        }

        [MenuItem("Tools/Sort Streak/Build Test APK")]
        public static void BuildTestApk()
        {
            Directory.CreateDirectory("Builds");
            string outPath = Path.GetFullPath("Builds/SortStreak_Test.apk");
            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Main.unity" },
                locationPathName = outPath,
                target = BuildTarget.Android,
                options = BuildOptions.Development
            };
            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log("[ApkBuild] Result=" + report.summary.result + " Path=" + outPath + " Size=" + report.summary.totalSize);
            if (Application.isBatchMode)
                EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
        }

        public static void CaptureScreenshots()
        {
            EditorApplication.delayCall += () =>
            {
                Debug.Log("[ApkCapture] Opening Main.unity");
                EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
                SessionState.SetBool(CaptureKey, true);
                SessionState.SetInt(ExitKey, -1);
                captureStep = 0;
                EditorApplication.isPlaying = true;
            };
        }

        private static void OnPlayModeState(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode)
                captureStep = 0;
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetInt(ExitKey, -1) >= 0)
            {
                int code = SessionState.GetInt(ExitKey, 0);
                SessionState.EraseInt(ExitKey);
                Debug.Log("[ApkCapture] Exiting Editor with code " + code);
                EditorApplication.Exit(code);
            }
        }

        private static void TickCapture()
        {
            if (!SessionState.GetBool(CaptureKey, false) || !EditorApplication.isPlaying)
                return;
            captureStep++;
            if (captureStep == 20)
            {
                Debug.Log("[ApkCapture] Capturing Home");
                ScreenCapture.CaptureScreenshot(Path.GetFullPath("Temp/verify_home.png"));
            }
            else if (captureStep == 35)
            {
                var gs = UnityEngine.Object.FindObjectOfType<GameScreen>();
                if (gs != null)
                {
                    var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                    typeof(GameScreen).GetMethod("EnsureUnifiedCampaignLoaded", flags)?.Invoke(gs, null);
                    typeof(GameScreen).GetMethod("OpenExpansionSource", flags)?.Invoke(gs, new object[] { 0 });
                    typeof(GameScreen).GetMethod("LoadMainExpansion", flags)?.Invoke(gs, new object[] { 0 });
                }
            }
            else if (captureStep == 55)
            {
                Debug.Log("[ApkCapture] Capturing Board");
                ScreenCapture.CaptureScreenshot(Path.GetFullPath("Temp/verify_board.png"));
            }
            else if (captureStep == 70)
            {
                Debug.Log("[ApkCapture] Stopping PlayMode");
                SessionState.SetBool(CaptureKey, false);
                SessionState.SetInt(ExitKey, 0);
                EditorApplication.isPlaying = false;
            }
        }
        private static readonly string[] RequiredSprites =
        {
            "ApkAssets/Sprites/common_homepage_bg",
            "ApkAssets/Sprites/juice_sort/board",
            "ApkAssets/Sprites/splash_logo",
            "ApkAssets/Sprites/common_nav_round_bg",
            "ApkAssets/Sprites/common_setting",
            "ApkAssets/Sprites/common_rank_avatar_animal_01",
            "ApkAssets/Sprites/common_rank_avatar_frame_current",
            "ApkAssets/Sprites/game_coin_pill_bg",
            "ApkAssets/Sprites/game_coin_icon",
            "ApkAssets/Sprites/home_hex_hex_frame",
            "ApkAssets/Sprites/home_hex_hex_grid_shadow",
            "ApkAssets/Sprites/home_hex_hex_mask",
            "ApkAssets/Sprites/common_btn_bg_primary",
            "ApkAssets/Sprites/common_btn_bg_secondary",
            "ApkAssets/Sprites/btn_primary_bg_orange",
            "ApkAssets/Sprites/btn_red_bg",
            "ApkAssets/Sprites/common_btn_close_red",
            "ApkAssets/Sprites/common_dialog_bg",
            "ApkAssets/Sprites/common_btn_fire_white",
            "ApkAssets/Sprites/juice_sort/pot_park",
            "ApkAssets/Sprites/juice_sort/progress_pot_board",
            "ApkAssets/Sprites/juice_sort/quota_bar_bg",
            "ApkAssets/Sprites/juice_sort/gp_flower_question",
            "ApkAssets/Sprites/juice_sort/frozen_ice_cube",
            "ApkAssets/Sprites/juice_sort/reset_icon_bg",
            "ApkAssets/Sprites/ic_sounds_on",
            "ApkAssets/Sprites/common_btn_cricle_green",
            "ApkAssets/Sprites/prop_btn_undo",
            "ApkAssets/Sprites/prop_btn_undo_disabled",
            "ApkAssets/Sprites/prop_btn_hint",
            "ApkAssets/Sprites/prop_btn_hint_disabled",
            "ApkAssets/Sprites/prop_btn_rope",
            "ApkAssets/Sprites/prop_btn_rope_disabled"
        };

        private static readonly string[] ColorNames =
        {
            "red", "yellow", "blue", "green", "purple",
            "orange", "cyan", "pink", "lavender", "teal"
        };

        private static readonly string[] RequiredAudio =
        {
            "ApkAssets/Audio/button",
            "ApkAssets/Audio/reward_reveal",
            "ApkAssets/Audio/music/bgm1"
        };

        [Serializable]
        private sealed class CampaignWrapper
        {
            public int schemaVersion;
            public CampaignLevel[] levels;
        }

        [Serializable]
        private sealed class CampaignLevel
        {
            public int id;
            public int chapter;
            public string target;
            public VerifiedBoard.BoardSnapshot board;
        }

        public static void Run()
        {
            int missing = 0;
            foreach (string path in RequiredSprites)
            {
                var tex = Resources.Load<Texture2D>(path);
                if (tex == null)
                {
                    Debug.LogError("[ApkVerify] MISSING Sprite: " + path);
                    missing++;
                }
            }
            foreach (string c in ColorNames)
            {
                if (Resources.Load<Texture2D>("ApkAssets/Sprites/juice_sort/flower_" + c) == null)
                {
                    Debug.LogError("[ApkVerify] MISSING flower_" + c);
                    missing++;
                }
                if (Resources.Load<Texture2D>("ApkAssets/Sprites/juice_sort/bonsai_" + c) == null)
                {
                    Debug.LogError("[ApkVerify] MISSING bonsai_" + c);
                    missing++;
                }
            }
            foreach (string a in RequiredAudio)
            {
                if (Resources.Load<AudioClip>(a) == null)
                {
                    Debug.LogError("[ApkVerify] MISSING Audio: " + a);
                    missing++;
                }
            }

            var campaignAsset = Resources.Load<TextAsset>("Levels/UnifiedCampaign");
            if (campaignAsset == null)
            {
                Debug.LogError("[ApkVerify] MISSING Levels/UnifiedCampaign");
                EditorApplication.Exit(1);
                return;
            }
            var campaign = JsonUtility.FromJson<CampaignWrapper>(campaignAsset.text);
            int validLevels = 0;
            int coveredCount = 0;
            int iceCount = 0;
            if (campaign != null && campaign.levels != null)
            {
                foreach (var lv in campaign.levels)
                {
                    var board = VerifiedBoard.FromSnapshot(lv.board);
                    if (board != null) validLevels++;
                    if (lv.board != null && lv.board.Ropes != null)
                    {
                        foreach (var r in lv.board.Ropes)
                        {
                            if (r.Covered != null && r.Covered.Length > 0) { coveredCount++; break; }
                        }
                        foreach (var r in lv.board.Ropes)
                        {
                            if (r.Ice != null && r.Ice.Length > 0) { iceCount++; break; }
                        }
                    }
                }
            }

            string summary = string.Format(
                "[ApkVerify] RESULT: missingAssets={0}, unifiedLevels={1}/{2}, coveredLevels={3}, iceLevels={4}",
                missing, validLevels, campaign != null && campaign.levels != null ? campaign.levels.Length : 0,
                coveredCount, iceCount);
            Debug.Log(summary);
            File.WriteAllText(Path.GetFullPath("Temp/apk-verify.result"), summary);
            EditorApplication.Exit(missing == 0 && validLevels == 200 ? 0 : 1);
        }
    }
}
