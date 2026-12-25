using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SortStreak
{
    public sealed class FruitSwipeTexturePostprocessor : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (assetPath != null && assetPath.StartsWith("Assets/Resources/FruitSwipeArt/Sprites/"))
            {
                var ti = (TextureImporter)assetImporter;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.mipmapEnabled = false;
                ti.alphaIsTransparency = true;
                ti.wrapMode = TextureWrapMode.Clamp;
            }
        }
    }

    [InitializeOnLoad]
    public static class ApkIntegrationVerify
    {
        private const string CaptureKey = "SortStreak.ApkVerify.Capture";
        private const string ExitKey = "SortStreak.ApkVerify.Exit";
        private static int captureStep;
        private static bool autoCaptureChecked;

        static ApkIntegrationVerify()
        {
            EditorApplication.update += TickCapture;
            EditorApplication.playModeStateChanged += OnPlayModeState;
            EditorApplication.delayCall += CheckSentinelCapture;
        }

        private static void CheckSentinelCapture()
        {
            string trigger = Path.GetFullPath("Temp/run_ui_capture.trigger");
            if (!File.Exists(trigger)) return;
            try { File.Delete(trigger); } catch { }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            InspectAndCaptureHeadless();
            File.WriteAllText(Path.GetFullPath("Temp/fix_capture_done.txt"), DateTime.UtcNow.ToString("O"));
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
            CampaignRegressionTests.Validate();
            Directory.CreateDirectory("Builds");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            string outPath = Path.GetFullPath("Builds/SortStreak_RankCollect_Test.apk");
            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Main.unity" },
                locationPathName = outPath,
                extraScriptingDefines = new[] { "SORTSTREAK_QA" },
                target = BuildTarget.Android,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log("[ApkBuild] Result=" + report.summary.result + " Path=" + outPath + " Size=" + report.summary.totalSize);
            if (Application.isBatchMode)
                EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
        }

        public static void InspectAndCaptureHeadless()
        {
            foreach (var m in typeof(GUIUtility).GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (m.Name.Contains("Begin") || m.Name.Contains("End") || m.Name.Contains("Depth") || m.Name.Contains("Check"))
                    Debug.Log("[GUIMethod] " + m);
            }

            string outDir = @"C:\Users\lov3t\.gemini\antigravity\brain\cd11c0cc-dc7a-4ab5-b4de-2ac810753330\unity_audit";
            Directory.CreateDirectory(outDir);
            if (!EditorApplication.isPlaying)
                EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            var gs = UnityEngine.Object.FindFirstObjectByType<GameScreen>();
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(GameScreen).GetMethod("ClearArtCaches", flags)?.Invoke(gs, null);
            typeof(GameScreen).GetField("apkArtLoaded", flags)?.SetValue(gs, false);
            typeof(GameScreen).GetMethod("EnsureFlow", flags)?.Invoke(gs, null);
            typeof(GameScreen).GetMethod("EnsureApkArt", flags)?.Invoke(gs, null);
            typeof(GameScreen).GetMethod("EnsureUnifiedCampaignLoaded", flags)?.Invoke(gs, null);
            typeof(GameScreen).GetField("startupDone", flags)?.SetValue(gs, true);
            typeof(GameScreen).GetField("reserveGameplayBanner", flags)?.SetValue(gs, false);

            const int W = 720;
            const int H = 1280;
            GameScreen.OverrideViewport = new Rect(0, 0, W, H);
            GameScreen.OverrideSafeArea = new Rect(0, 0, W, H);

            var beginOwner = typeof(GUIUtility).GetMethod("BeginContainerFromOwner", BindingFlags.Static | BindingFlags.NonPublic);
            var begin3Arg = typeof(GUIUtility).GetMethod("BeginGUI", BindingFlags.Static | BindingFlags.NonPublic, null, new[] { typeof(int), typeof(int), typeof(int) }, null);
            var endGui = typeof(GUIUtility).GetMethod("EndGUI", BindingFlags.Static | BindingFlags.NonPublic);
            var endCont = typeof(GUIUtility).GetMethod("EndContainer", BindingFlags.Static | BindingFlags.NonPublic);
            var dummyOwner = ScriptableObject.CreateInstance<EditorWindow>();
            var onGui = typeof(GameScreen).GetMethod("OnGUI", flags);

            // Ensure label GUIStyle & botanicalFont exist without calling GUI.skin before container begins!
            var font = Resources.Load<Font>("FruitSwipeArt/Fonts/FruitSwipeBold");
            typeof(GameScreen).GetField("botanicalFont", flags)?.SetValue(gs, font);
            var labelField = typeof(GameScreen).GetField("label", flags);
            if (labelField != null && labelField.GetValue(gs) == null)
            {
                typeof(GameScreen).GetField("rounded", flags)?.SetValue(gs, Texture2D.whiteTexture);
                labelField.SetValue(gs, new GUIStyle
                {
                    wordWrap = true,
                    font = font,
                    padding = new RectOffset(0, 0, 0, 0),
                    margin = new RectOffset(0, 0, 0, 0),
                    border = new RectOffset(0, 0, 0, 0),
                    clipping = TextClipping.Overflow
                });
            }
            var jumpField = typeof(GameScreen).GetField("levelJumpStyle", flags);
            if (jumpField != null && jumpField.GetValue(gs) == null)
            {
                jumpField.SetValue(gs, new GUIStyle { alignment = TextAnchor.MiddleCenter, fontSize = 19, fontStyle = FontStyle.Normal, font = font });
            }

            Action<string, int, int, Vector2> snapViewport = (string fname, int vpW, int vpH, Vector2 mouse) =>
            {
                GameScreen.OverrideViewport = new Rect(0, 0, vpW, vpH);
                GameScreen.OverrideSafeArea = new Rect(0, 0, vpW, vpH);
                for (int pass = 0; pass < 2; pass++)
                {
                    RenderTexture rt = RenderTexture.GetTemporary(vpW, vpH, 24, RenderTextureFormat.ARGB32);
                    RenderTexture prev = RenderTexture.active;
                    RenderTexture.active = rt;
                    GL.Viewport(new Rect(0, 0, vpW, vpH));
                    GL.Clear(true, true, new Color(0.95f, 0.92f, 0.85f, 1f));

                    beginOwner?.Invoke(null, new object[] { dummyOwner });
                    begin3Arg?.Invoke(null, new object[] { (int)EventType.Repaint, dummyOwner.GetInstanceID(), 0 });

                    try
                    {
                        Event.current = new Event { type = EventType.Repaint, mousePosition = mouse };
                        GL.PushMatrix();
                        GL.LoadPixelMatrix(0, vpW, vpH, 0);
                        GUI.matrix = Matrix4x4.identity;
                        GUI.color = Color.white;
                        onGui?.Invoke(gs, null);
                        GL.PopMatrix();
                    }
                    finally
                    {
                        try { endGui?.Invoke(null, new object[] { 0 }); } catch { }
                        try { endCont?.Invoke(null, null); } catch { }
                    }

                    if (pass == 1)
                    {
                        RenderTexture.active = rt;
                        Texture2D tex = new Texture2D(vpW, vpH, TextureFormat.RGB24, false);
                        tex.ReadPixels(new Rect(0, 0, vpW, vpH), 0, 0);
                        tex.Apply();
                        File.WriteAllBytes(Path.Combine(outDir, fname), ImageConversion.EncodeToPNG(tex));
                        UnityEngine.Object.DestroyImmediate(tex);
                        Debug.Log("[ApkCapture] Headless saved " + fname + " (" + vpW + "x" + vpH + ")");
                    }
                    RenderTexture.active = prev;
                    RenderTexture.ReleaseTemporary(rt);
                }
            };

            try
            {
                bool layoutOk = VerifyMultiScreenLayouts();
                Debug.Log("[ApkCapture] Multi-Screen Layout Check: " + layoutOk);
                if (!layoutOk)
                {
                    if (Application.isBatchMode) EditorApplication.Exit(2);
                    return;
                }

                // Set progress to 6 cleared levels in World 1, 4/6 Event Gifts, 190 Coins (exact match to user's test state!)
                UiText.IsVi = false;
                for (int lv = 1; lv <= 6; lv++)
                    PlayerPrefs.SetInt("SortStreak.MainExpansion.Clear." + lv, 1);
                for (int lv = 7; lv <= 30; lv++)
                    PlayerPrefs.DeleteKey("SortStreak.MainExpansion.Clear." + lv);
                PlayerPrefs.SetInt("SortStreak.Stage", 6);
                PlayerPrefs.SetInt("SortStreak.EventGifts", 4);
                PlayerPrefs.SetInt("SortStreak.RewardCoins", 190);
                typeof(GameScreen).GetMethod("InvalidateProgressCache", flags)?.Invoke(gs, null);

                // 1. HOME — Portrait 20:9 Tall Phone (720x1600)
                snapViewport("fix01_home_portrait_20x9.png", 720, 1600, Vector2.zero);

                // 2. HOME — Tablet 4:3 iPad (1024x1366)
                snapViewport("fix02_home_tablet_4x3.png", 1024, 1366, Vector2.zero);

                // 3. HOME — Wide Landscape 16:9 (1280x720, matching user's GameView window!)
                snapViewport("fix03_home_landscape_16x9.png", 1280, 720, Vector2.zero);

                // 4. WORLD ALBUM POPUP — 5x5 Scenic Art (zero baked-in level numbers!)
                var ovType = typeof(GameScreen).GetNestedType("Overlay", flags);
                typeof(GameScreen).GetField("overlay", flags)?.SetValue(gs, Enum.Parse(ovType, "StoryAlbum"));
                snapViewport("fix05_world_album_clean.png", 720, 1280, Vector2.zero);
                typeof(GameScreen).GetField("overlay", flags)?.SetValue(gs, Enum.Parse(ovType, "None"));

                // 5. GAMEPLAY BOARD — Baskets + Event Gift Box + Active High-Amplitude Swaying Ribbons (720x1440)
                var flowObj = typeof(GameScreen).GetField("flow", flags)?.GetValue(gs);
                if (flowObj != null)
                {
                    var modeType = flowObj.GetType().Assembly.GetType("SortStreak.Mode");
                    flowObj.GetType().GetMethod("OpenMode", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                        ?.Invoke(flowObj, new[] { Enum.Parse(modeType, "Main") });
                }
                typeof(GameScreen).GetMethod("OpenExpansionSource", flags)?.Invoke(gs, new object[] { 0 });
                typeof(GameScreen).GetMethod("LoadMainExpansion", flags)?.Invoke(gs, new object[] { 4 }); // Level 5 with Event Gift Box & Baskets!
                var springs = typeof(GameScreen).GetField("ropeSprings", flags)?.GetValue(gs) as RopeSpringSystem;
                if (springs != null)
                {
                    springs.ResetAll(7, false);
                    // Put column 0 in active drag state + trigger strong drop oscillation on columns 2 & 4 so ribbons curve dramatically!
                    var orderList = typeof(GameScreen).GetField("verifiedOrder", flags)?.GetValue(gs) as System.Collections.Generic.List<int>;
                    int col0Id = (orderList != null && orderList.Count > 0) ? orderList[0] : 0;
                    typeof(GameScreen).GetField("verifiedPressed", flags)?.SetValue(gs, col0Id);
                    typeof(GameScreen).GetField("verifiedPressedCut", flags)?.SetValue(gs, 2);
                    typeof(GameScreen).GetField("verifiedDragStarted", flags)?.SetValue(gs, true);
                    typeof(GameScreen).GetField("verifiedPress", flags)?.SetValue(gs, new Vector2(46f, 390f));
                    springs.SetPull(0, new Vector2(90f, 22f), 0.85f);
                    springs.TriggerDrop(2, -1f, 3f);
                    springs.TriggerDrop(4, 1f, 3f);
                    var lastStepField = typeof(RopeSpringSystem).GetField("lastStepTime", flags);
                    for (int k = 0; k < 5; k++)
                    {
                        lastStepField?.SetValue(springs, Time.unscaledTime - 0.028f);
                        springs.Step();
                    }
                }
                // Screen-pixel mouse position (390, 760) -> logical (~227, 443), pulling Column 0 strongly right!
                snapViewport("fix04_board_baskets_and_swaying_ribbons.png", 720, 1440, new Vector2(390f, 760f));

                // Clear active drag before capturing clean landscape board
                typeof(GameScreen).GetField("verifiedPressed", flags)?.SetValue(gs, -1);
                typeof(GameScreen).GetField("verifiedPressedCut", flags)?.SetValue(gs, -1);
                typeof(GameScreen).GetField("verifiedDragStarted", flags)?.SetValue(gs, false);
                springs?.ResetAll(7, false);

                // 6. GAMEPLAY BOARD — Wide Landscape 16:9 (1280x720)
                snapViewport("fix06_board_landscape_16x9.png", 1280, 720, Vector2.zero);

                // Reset back to clean Home view for live Editor session
                typeof(GameScreen).GetField("mainExpansionPicker", flags)?.SetValue(gs, false);
                typeof(GameScreen).GetField("verifiedPreview", flags)?.SetValue(gs, null);
                typeof(GameScreen).GetField("mainExpansionIndex", flags)?.SetValue(gs, -1);
                if (flowObj != null)
                {
                    var pageProp = flowObj.GetType().GetProperty("CurrentPage");
                    var backMeth = flowObj.GetType().GetMethod("Back");
                    int guard = 0;
                    while (pageProp != null && pageProp.GetValue(flowObj).ToString() != "Home" && guard++ < 6)
                        backMeth?.Invoke(flowObj, null);
                }
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            finally
            {
                GameScreen.OverrideViewport = new Rect();
                GameScreen.OverrideSafeArea = new Rect();
            }

            if (Application.isBatchMode)
                EditorApplication.Exit(0);
        }

        [MenuItem("Tools/Sort Streak/Capture Fruit Swipe Audit Screenshots")]
        public static void StartBatchPlayModeCapture()
        {
            EditorApplication.delayCall += () =>
            {
                try
                {
                    Directory.CreateDirectory(Path.GetFullPath("Temp/FruitSwipeAudit"));
                    EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
                    SessionState.SetInt(ExitKey, -1);
                    SessionState.SetBool(CaptureKey, true);
                    captureStep = 0;
                    EditorApplication.isPlaying = true;
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                    EditorApplication.Exit(1);
                }
            };
        }

        private static void OnPlayModeState(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode)
                captureStep = 0;
            if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetInt(ExitKey, -1) >= 0)
            {
                if (GameScreen.CaptureRenderTarget != null)
                {
                    GameScreen.CaptureRenderTarget.Release();
                    UnityEngine.Object.DestroyImmediate(GameScreen.CaptureRenderTarget);
                    GameScreen.CaptureRenderTarget = null;
                }
                GameScreen.OverrideViewport = new Rect();
                GameScreen.OverrideSafeArea = new Rect();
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
            var gs = UnityEngine.Object.FindFirstObjectByType<GameScreen>();
            if (gs == null) return;
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            const int W = 720;
            const int H = 1280;

            if (GameScreen.CaptureRenderTarget == null)
            {
                GameScreen.CaptureRenderTarget = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
                GameScreen.CaptureRenderTarget.Create();
                GameScreen.OverrideViewport = new Rect(0, 0, W, H);
                GameScreen.OverrideSafeArea = new Rect(0, 0, W, H);
                typeof(GameScreen).GetField("reserveGameplayBanner", flags)?.SetValue(gs, false);
            }

            string outDir = @"C:\Users\lov3t\.gemini\antigravity\brain\cd11c0cc-dc7a-4ab5-b4de-2ac810753330\unity_audit";
            Directory.CreateDirectory(outDir);
            Action<string> armCapture = (string fileName) =>
            {
                string full = Path.Combine(outDir, fileName);
                GameScreen.OnCaptureFrameReady = (Texture2D snap) =>
                {
                    File.WriteAllBytes(full, ImageConversion.EncodeToPNG(snap));
                    Debug.Log("[ApkCapture] Saved " + fileName);
                };
                UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
            };

            if (captureStep == 10)
            {
                typeof(GameScreen).GetField("startupDone", flags)?.SetValue(gs, true);
                UiText.IsVi = false;
                PlayerPrefs.SetInt("SortStreak.MainExpansion.Clear.1", 1);
                PlayerPrefs.SetInt("SortStreak.MainExpansion.Clear.2", 1);
                PlayerPrefs.SetInt("SortStreak.MainExpansion.Clear.3", 1);
                PlayerPrefs.SetInt("SortStreak.MainExpansion.Clear.4", 1);
                PlayerPrefs.SetInt("SortStreak.EventGifts", 2);
                PlayerPrefs.SetInt("SortStreak.RewardCoins", 150);
                typeof(GameScreen).GetMethod("InvalidateProgressCache", flags)?.Invoke(gs, null);
                typeof(GameScreen).GetField("bakedHexScene", flags)?.SetValue(gs, -1);
                armCapture("01_home.png");
            }
            else if (captureStep == 20)
            {
                UiText.IsVi = true;
                typeof(GameScreen).GetMethod("ShowSettings", flags)?.Invoke(gs, null);
                armCapture("02_settings_vi.png");
            }
            else if (captureStep == 30)
            {
                var ovType = typeof(GameScreen).GetNestedType("Overlay", flags);
                typeof(GameScreen).GetField("overlay", flags)?.SetValue(gs, Enum.Parse(ovType, "StoryAlbum"));
                armCapture("03_world_album.png");
            }
            else if (captureStep == 40)
            {
                UiText.IsVi = false;
                var ovType = typeof(GameScreen).GetNestedType("Overlay", flags);
                typeof(GameScreen).GetField("overlay", flags)?.SetValue(gs, Enum.Parse(ovType, "None"));
                var flowObj = typeof(GameScreen).GetField("flow", flags)?.GetValue(gs);
                if (flowObj != null)
                {
                    var modeType = flowObj.GetType().Assembly.GetType("SortStreak.Mode");
                    flowObj.GetType().GetMethod("OpenMode", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                        ?.Invoke(flowObj, new[] { Enum.Parse(modeType, "Main") });
                }
                typeof(GameScreen).GetMethod("EnsureUnifiedCampaignLoaded", flags)?.Invoke(gs, null);
                typeof(GameScreen).GetMethod("OpenExpansionSource", flags)?.Invoke(gs, new object[] { 0 });
                armCapture("04_chapters_pedestals.png");
            }
            else if (captureStep == 50)
            {
                typeof(GameScreen).GetMethod("LoadMainExpansion", flags)?.Invoke(gs, new object[] { 7 });
                var springs = typeof(GameScreen).GetField("ropeSprings", flags)?.GetValue(gs) as RopeSpringSystem;
                springs?.ResetAll(7, false);
                armCapture("05_board_level8_mechanics.png");
            }
            else if (captureStep == 60)
            {
                typeof(GameScreen).GetMethod("LoadMainExpansion", flags)?.Invoke(gs, new object[] { 4 });
                var springs = typeof(GameScreen).GetField("ropeSprings", flags)?.GetValue(gs) as RopeSpringSystem;
                springs?.ResetAll(6, false);
                var vfxObj = typeof(GameScreen).GetField("vfx", flags)?.GetValue(gs) as VfxSystem;
                vfxObj?.TriggerPraiseBanner(2, new Vector2(210f, 355f), 420f, true);
                typeof(GameScreen).GetField("verifiedSource", flags)?.SetValue(gs, 0);
                typeof(GameScreen).GetField("verifiedCut", flags)?.SetValue(gs, 1);
                typeof(GameScreen).GetField("verifiedHarvestColor", flags)?.SetValue(gs, 0);
                typeof(GameScreen).GetField("verifiedHarvestIsGift", flags)?.SetValue(gs, false);
                typeof(GameScreen).GetField("verifiedHarvestFrom", flags)?.SetValue(gs, new Vector2(125f, 210f));
                typeof(GameScreen).GetField("verifiedHarvestTo", flags)?.SetValue(gs, new Vector2(90f, 130f));
                typeof(GameScreen).GetField("verifiedHarvestAnimStart", flags)?.SetValue(gs, Time.unscaledTime - 0.04f);
                typeof(GameScreen).GetField("verifiedHarvestAnimEnd", flags)?.SetValue(gs, Time.unscaledTime + 0.50f);
                armCapture("06_combo_harvest_vfx.png");
            }
            else if (captureStep == 70)
            {
                typeof(GameScreen).GetField("verifiedHarvestAnimEnd", flags)?.SetValue(gs, 0f);
                var vb = typeof(GameScreen).GetField("verifiedPreview", flags)?.GetValue(gs) as VerifiedBoard;
                if (vb != null)
                {
                    System.Collections.Generic.List<Board.SegmentMove> sol;
                    if (vb.Solve(5000, out sol) == VerifiedSearchStatus.Solved && sol != null)
                        foreach (var mv in sol) vb.Execute(mv);
                }
                typeof(GameScreen).GetField("verifiedLastWinWasFirstClear", flags)?.SetValue(gs, true);
                var vfxObj = typeof(GameScreen).GetField("vfx", flags)?.GetValue(gs) as VfxSystem;
                vfxObj?.SpawnConfettiShower(420f, 260f, 56);
                armCapture("07_victory_cart.png");
            }
            else if (captureStep >= 82)
            {
                Debug.Log("[ApkCapture] All 7 PlayMode RenderTexture screenshots saved!");
                SessionState.SetBool(CaptureKey, false);
                SessionState.SetInt(ExitKey, 0);
                EditorApplication.isPlaying = false;
            }
        }

        private static readonly string[] RequiredFruitSwipeSprites =
        {
            "FruitSwipeArt/Sprites/UI/bg_home_sky_meadow",
            "FruitSwipeArt/Sprites/UI/bg_board_picnic",
            "FruitSwipeArt/Sprites/UI/game_logo",
            "FruitSwipeArt/Sprites/Ropes/shelf_board",
            "FruitSwipeArt/Sprites/Mascots/bunny_peek_happy",
            "FruitSwipeArt/Sprites/Mascots/hot_air_balloon",
            "FruitSwipeArt/Sprites/Mascots/girl_and_bunny_victory",
            "FruitSwipeArt/Sprites/UI/header_wood_plaque",
            "FruitSwipeArt/Sprites/UI/quota_shelf_panel",
            "FruitSwipeArt/Sprites/Baskets/quota_basket_empty",
            "FruitSwipeArt/Sprites/Baskets/basket_park",
            "FruitSwipeArt/Sprites/Ropes/ribbon_park_top",
            "FruitSwipeArt/Sprites/Ropes/ribbon_park_mid",
            "FruitSwipeArt/Sprites/Ropes/ribbon_park_bottom",
            "FruitSwipeArt/Sprites/Ropes/ribbon_event_top",
            "FruitSwipeArt/Sprites/Ropes/ribbon_event_mid",
            "FruitSwipeArt/Sprites/Ropes/ribbon_event_bottom",
            "FruitSwipeArt/Sprites/EventGift/gift_box_open",
            "FruitSwipeArt/Sprites/EventGift/gift_box_closed_0_red",
            "FruitSwipeArt/Sprites/EventGift/event_sweet_0_strawberry_cake",
            "FruitSwipeArt/Sprites/Mechanics/ice_block_overlay",
            "FruitSwipeArt/Sprites/Mechanics/basket_frozen",
            "FruitSwipeArt/Sprites/Mechanics/mystery_gift_purple",
            "FruitSwipeArt/Sprites/Mechanics/wood_crate_lock",
            "FruitSwipeArt/Sprites/UI/popup_card_cream_lime",
            "FruitSwipeArt/Sprites/UI/popup_header_ribbon",
            "FruitSwipeArt/Sprites/UI/soft_radial_shadow",
            "FruitSwipeArt/Sprites/UI/victory_picnic_cart",
            "FruitSwipeArt/Sprites/UI/victory_three_stars",
            "FruitSwipeArt/Sprites/UI/iq_bar_empty",
            "FruitSwipeArt/Sprites/UI/iq_bar_full",
            "FruitSwipeArt/Sprites/UI/pedestal_cleared_blue",
            "FruitSwipeArt/Sprites/UI/pedestal_current_pink",
            "FruitSwipeArt/Sprites/UI/pedestal_hard_gold",
            "FruitSwipeArt/Sprites/UI/toggle_on",
            "FruitSwipeArt/Sprites/UI/toggle_off",
            "FruitSwipeArt/Sprites/UI/booster_undo",
            "FruitSwipeArt/Sprites/UI/booster_hint",
            "FruitSwipeArt/Sprites/UI/booster_rope",
            "FruitSwipeArt/Sprites/UI/booster_restart",
            "FruitSwipeArt/Sprites/VFX/praise_nice",
            "FruitSwipeArt/Sprites/VFX/praise_amazing",
            "FruitSwipeArt/Sprites/VFX/praise_unstoppable",
            "FruitSwipeArt/Sprites/VFX/selection_ring"
        };

        private static readonly string[] ColorNames =
        {
            "red", "yellow", "blue", "green", "purple",
            "orange", "cyan", "pink", "lavender", "cream"
        };

        private static bool VerifyMultiScreenLayouts()
        {
            var cases = new[]
            {
                new { name = "21:9 Fold Cover", w = 1080f, h = 2520f, safe = new Rect(0, 48, 1080, 2400), banner = false },
                new { name = "20:9 Flagship",   w = 1080f, h = 2400f, safe = new Rect(0, 44, 1080, 2268), banner = false },
                new { name = "19.5:9 + Banner", w = 1179f, h = 2556f, safe = new Rect(0, 68, 1179, 2340), banner = true  },
                new { name = "16:9 Compact",    w = 1080f, h = 1920f, safe = new Rect(0, 0,  1080, 1920), banner = true  },
                new { name = "3:2 Foldable",    w = 1812f, h = 2176f, safe = new Rect(0, 32, 1812, 2112), banner = false },
                new { name = "4:3 iPad Tablet", w = 1536f, h = 2048f, safe = new Rect(0, 20, 1536, 2008), banner = false },
                new { name = "16:10 Landscape", w = 1600f, h = 1000f, safe = new Rect(0, 0,  1600, 1000), banner = false },
                new { name = "16:9 Landscape",  w = 1920f, h = 1080f, safe = new Rect(0, 0,  1920, 1080), banner = false },
            };

            foreach (var tc in cases)
            {
                var layout = ScreenLayout.Calculate(tc.safe, tc.w, tc.h, tc.banner, tc.banner ? 90 : 0);
                var pf = ScreenLayout.ComputePlayfield(layout.CanvasWidth, layout.CanvasHeight, 8, 8);

                bool headerNoOverlap =
                    pf.BackButton.xMax + 4f <= pf.SettingsButton.x &&
                    pf.SettingsButton.xMax + 8f <= pf.LevelPlaque.x &&
                    pf.LevelPlaque.xMax + 8f <= pf.CoinPill.x &&
                    pf.CoinPill.xMax <= layout.CanvasWidth - 8f;

                float lastFlowerBottom = pf.RopeTopY + 18f + 7 * pf.SlotStep + pf.FlowerDiameter;
                bool verticalNoOverlap =
                    pf.LevelPlaque.yMax <= pf.QuotaShelf.y &&
                    pf.QuotaShelf.yMax < pf.PotTopY &&
                    lastFlowerBottom <= pf.ToolbarArea.y - 6f &&
                    pf.ToolbarArea.yMax <= layout.CanvasHeight;

                if (!headerNoOverlap || !verticalNoOverlap)
                {
                    Debug.LogError("[ApkVerify] Layout overlap detected on " + tc.name);
                    return false;
                }
            }
            return true;
        }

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
            CampaignRegressionTests.Validate();
            int missing = 0;
            foreach (string path in RequiredFruitSwipeSprites)
            {
                if (Resources.Load<Texture2D>(path) == null)
                {
                    Debug.LogError("[ApkVerify] MISSING FruitSwipe Sprite: " + path);
                    missing++;
                }
            }
            for (int i = 0; i < ColorNames.Length; i++)
            {
                string c = ColorNames[i];
                string idxC = i + "_" + c;
                if (Resources.Load<Texture2D>("FruitSwipeArt/Sprites/Fruits/fruit_" + idxC) == null) { missing++; Debug.LogError("Missing fruit_" + idxC); }
                if (Resources.Load<Texture2D>("FruitSwipeArt/Sprites/Baskets/basket_" + idxC) == null) { missing++; Debug.LogError("Missing basket_" + idxC); }
                if (Resources.Load<Texture2D>("FruitSwipeArt/Sprites/Baskets/basket_full_" + idxC) == null) { missing++; Debug.LogError("Missing basket_full_" + idxC); }
                if (Resources.Load<Texture2D>("FruitSwipeArt/Sprites/Ropes/ribbon_" + c + "_top") == null) { missing++; Debug.LogError("Missing ribbon_" + c + "_top"); }
                if (Resources.Load<Texture2D>("FruitSwipeArt/Sprites/Ropes/ribbon_" + c + "_mid") == null) { missing++; Debug.LogError("Missing ribbon_" + c + "_mid"); }
                if (Resources.Load<Texture2D>("FruitSwipeArt/Sprites/Ropes/ribbon_" + c + "_bottom") == null) { missing++; Debug.LogError("Missing ribbon_" + c + "_bottom"); }
                if (Resources.Load<Texture2D>("FruitSwipeArt/Sprites/Ropes/rope_" + c + "_mid") == null) { missing++; Debug.LogError("Missing rope_" + c + "_mid"); }
                if (Resources.Load<Texture2D>("FruitSwipeArt/Sprites/Ropes/knot_" + c) == null) { missing++; Debug.LogError("Missing knot_" + c); }
            }
            if (Resources.Load<Font>("FruitSwipeArt/Fonts/FruitSwipeBold") == null)
            {
                Debug.LogError("[ApkVerify] MISSING FruitSwipeArt/Fonts/FruitSwipeBold");
                missing++;
            }

            var campaignAsset = Resources.Load<TextAsset>("Levels/UnifiedCampaign");
            if (campaignAsset == null)
            {
                Debug.LogError("[ApkVerify] MISSING Levels/UnifiedCampaign");
                EditorApplication.Exit(1);
                return;
            }
            var campaign = JsonUtility.FromJson<CampaignWrapper>(campaignAsset.text);
            int validLevels = campaign != null && campaign.levels != null ? campaign.levels.Length : 0;

            var spring = new RopeSpringSystem();
            spring.ResetAll(6, true);
            spring.TriggerDrop(2, 1f, 2f);
            bool physicsOk = Mathf.Abs(spring.GetHorizontalOffset(2, 0f)) < 0.001f &&
                             Mathf.Abs(spring.GetHorizontalOffset(1, 1f)) > 0.01f &&
                             AdaptiveFrameRate.ActiveTargetFps >= 60;

            bool layoutOk = VerifyMultiScreenLayouts();
            string summary = string.Format(
                "[ApkVerify] FRUIT_SWIPE_RESULT: missingAssets={0}, unifiedLevels={1}, physicsOk={2}, layoutOk={3}, targetFps={4}",
                missing, validLevels, physicsOk, layoutOk, AdaptiveFrameRate.ActiveTargetFps);
            Debug.Log(summary);
            File.WriteAllText(Path.GetFullPath("Temp/apk-verify.result"), summary);
            EditorApplication.Exit(missing == 0 && validLevels == 200 && physicsOk && layoutOk ? 0 : 1);
        }
    }
}
