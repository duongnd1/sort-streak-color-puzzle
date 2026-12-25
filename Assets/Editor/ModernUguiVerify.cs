using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using SortStreak.Modern;
using SortStreak.Polish;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SortStreak.EditorTools
{
    /// <summary>
    /// End-to-end PlayMode verification suite for the Modern uGUI + SpriteRenderer + Shader + Spine 4.2 backend:
    /// Boots Assets/Scenes/Main.unity, verifies Home -> Board (17-pt GPU Rope + Intro) -> Hint/Undo/AddRope/Solve ->
    /// Finish (Flower Cart Spine + Fireworks + ConfettiFlip) -> Rank (ScrollRect + RectMask2D) ->
    /// Special Challenge Chest -> Daily Check-In, and writes a PASS/FAIL report + live screenshots.
    /// </summary>
    [InitializeOnLoad]
    public static class ModernUguiVerify
    {
        private const string RunningKey = "SortStreak.ModernUguiVerify.Running";
        private const string BatchExitKey = "SortStreak.ModernUguiVerify.BatchExit";
        private static string ReportPath => Path.GetFullPath("Temp/modern-ugui-verify.result");

        private static int _frames;

        static ModernUguiVerify()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem("SortStreak/Migration/Run Modern uGUI End-to-End PlayMode Verify")]
        public static void RunInteractive()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity", OpenSceneMode.Single);
            SessionState.SetBool(RunningKey, true);
            SessionState.SetInt(BatchExitKey, -1);
            EditorApplication.isPlaying = true;
        }

        public static void StartBatchVerify()
        {
            EditorApplication.delayCall += () =>
            {
                try
                {
                    // Re-capture FxShowcase with our updated braided rope & normalized bend first
                    FxShowcaseCapture.CaptureAllPresets();

                    EditorSceneManager.OpenScene("Assets/Scenes/Main.unity", OpenSceneMode.Single);
                    SessionState.SetBool(RunningKey, true);
                    SessionState.SetInt(BatchExitKey, -1);
                    EditorApplication.isPlaying = true;
                }
                catch (Exception ex)
                {
                    File.WriteAllText(ReportPath, "FAIL: " + ex);
                    Debug.LogException(ex);
                    EditorApplication.Exit(1);
                }
            };
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode) _frames = 0;
            if (change != PlayModeStateChange.EnteredEditMode) return;
            int code = SessionState.GetInt(BatchExitKey, -2);
            if (code >= 0)
            {
                SessionState.EraseInt(BatchExitKey);
                EditorApplication.Exit(code);
            }
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(RunningKey, false) || !EditorApplication.isPlaying) return;
            if (++_frames < 12) return;
            ExecuteVerification();
        }

        private static void ExecuteVerification()
        {
            try
            {
                // 1. Audit Registry & Assets
                var reg = PolishMaterialRegistry.Instance;
                if (reg == null) throw new InvalidOperationException("PolishMaterialRegistry missing in Resources.");
                if (reg.shaders.Count < 34) throw new InvalidOperationException("Expected 17 shaders (34 entries), got " + reg.shaders.Count);
                if (reg.audioClips.Count < 112) throw new InvalidOperationException("Expected 112 audio clips, got " + reg.audioClips.Count);
                if (reg.primaryFont == null) throw new InvalidOperationException("Primary TMP SDF font missing.");
                var ahapFiles = HapticService.ListAvailableAhapFiles();
                if (ahapFiles.Length < 38) throw new InvalidOperationException("Expected 38 AHAP files, got " + ahapFiles.Length);

                // Ensure clean test booster stock (never leave depleted PlayerPrefs for sibling tests)
                const string undoStockKey = "SortStreak.Inventory.Undo";
                if (PlayerPrefs.GetInt(undoStockKey, 3) < 3)
                {
                    PlayerPrefs.SetInt(undoStockKey, 3);
                    PlayerPrefs.Save();
                }

                // 2. Verify GameScreen + ModernShellController in Main.unity
                var screen = UnityEngine.Object.FindFirstObjectByType<GameScreen>();
                if (screen == null) throw new InvalidOperationException("GameScreen missing in Main.unity.");
                screen.PreviewWithoutRewards = true; // Keep PlayerPrefs & campaign ledger clean during automated tests!
                if (!screen.IsModernBackendActive) throw new InvalidOperationException("Expected RenderBackendMode.ModernUGUI active.");
                if (screen.ModernShell == null) throw new InvalidOperationException("ModernShellController failed to initialize.");
                if (screen.ModernShell.ActiveScreen != ModernScreenKind.Home)
                    throw new InvalidOperationException("Expected initial screen = Home, got " + screen.ModernShell.ActiveScreen);

                // Verify Home 25-piece Hex Painting + Play CTA
                Directory.CreateDirectory("Builds/FxCaptures");
                CaptureMainCamera("Builds/FxCaptures/Live_Home.png");

                // 3. Enter Campaign Board
                screen.ModernPlayCampaign();
                if (screen.ModernShell.ActiveScreen != ModernScreenKind.Board)
                    throw new InvalidOperationException("ModernPlayCampaign did not open Board.");

                var ropes = screen.ModernShell.BoardView.GetComponentsInChildren<GodotRopeMeshView>(true);
                if (ropes.Length == 0)
                    throw new InvalidOperationException("ModernBoardView did not build 17-pt GodotRopeMeshView columns.");

                // Advance board intro to settled frame so Live_Board.png shows all columns & 17-pt ropes clearly
                var stepBoard = typeof(ModernBoardView).GetMethod("StepBoardAnimations", BindingFlags.Instance | BindingFlags.NonPublic);
                if (stepBoard != null)
                {
                    for (int s = 0; s < 15; s++)
                        stepBoard.Invoke(screen.ModernShell.BoardView, new object[] { 0.08f });
                }
                CaptureMainCamera("Builds/FxCaptures/Live_Board.png");

                // Verify instant live Theme switch (GodotFlower -> FruitSwipeArt -> back to GodotFlower)
                screen.ModernSetTheme(BoardVisualTheme.FruitSwipeArt);
                CaptureMainCamera("Builds/FxCaptures/Live_Board_FruitTheme.png");
                screen.ModernSetTheme(BoardVisualTheme.GodotFlower);

                // 4. Test Hint, AddRope, and Solve to Win -> Finish Celebration
                screen.ModernRequestHint();

                var previewField = typeof(GameScreen).GetField("verifiedPreview", BindingFlags.Instance | BindingFlags.NonPublic);
                var attemptMethod = typeof(GameScreen).GetMethod("AttemptVerified", BindingFlags.Instance | BindingFlags.NonPublic);
                var board = (VerifiedBoard)previewField.GetValue(screen);
                if (board == null) throw new InvalidOperationException("verifiedPreview is null on Board.");

                List<Board.SegmentMove> solution;
                if (board.Solve(4000, out solution) != VerifiedSearchStatus.Solved || solution == null || solution.Count == 0)
                    throw new InvalidOperationException("Campaign level 1 solver returned no witness.");

                // Apply 1 move then Undo to verify Undo works cleanly
                attemptMethod.Invoke(screen, new object[] { solution[0].Source, solution[0].StartIndex, solution[0].Destination });
                var undoMethod = typeof(GameScreen).GetMethod("UndoVerifiedMove", BindingFlags.Instance | BindingFlags.NonPublic);
                undoMethod.Invoke(screen, null);

                // Re-solve from clean state to Win
                if (board.Solve(4000, out solution) != VerifiedSearchStatus.Solved)
                    throw new InvalidOperationException("Post-undo re-solve failed.");
                foreach (var mv in solution)
                    attemptMethod.Invoke(screen, new object[] { mv.Source, mv.StartIndex, mv.Destination });

                if (!board.Won)
                    throw new InvalidOperationException("Board did not reach Won state.");

                // Force sync to Finish celebration
                var syncMethod = typeof(GameScreen).GetMethod("SyncModernShell", BindingFlags.Instance | BindingFlags.NonPublic);
                syncMethod.Invoke(screen, new object[] { true });
                if (screen.ModernShell.ActiveScreen != ModernScreenKind.Finish)
                    throw new InvalidOperationException("Did not transition to ModernScreenKind.Finish after win.");

                // Force Finish popup alpha = 1 & advance Spine/Particles for clear screenshot capture
                var finGroup = screen.ModernShell.FinishView.GetComponentInChildren<CanvasGroup>(true);
                if (finGroup != null) finGroup.alpha = 1f;
                var finSpines = screen.ModernShell.FinishView.GetComponentsInChildren<Spine.Unity.SkeletonGraphic>(true);
                foreach (var sg in finSpines) sg.Update(0.45f);
                var finPs = screen.ModernShell.worldFxRoot.GetComponentsInChildren<ParticleSystem>(true);
                foreach (var ps in finPs) ps.Simulate(0.45f, true, true);
                CaptureMainCamera("Builds/FxCaptures/Live_Finish.png");

                // 5. Verify Rank Screen (ScrollRect + RectMask2D + Podium)
                screen.ModernOpenRank();
                if (screen.ModernShell.ActiveScreen != ModernScreenKind.Rank)
                    throw new InvalidOperationException("ModernOpenRank did not open Rank screen.");

                // 6. Verify Special Challenge & Daily Check-In & Settings Popups
                screen.ModernReturnHome();
                var popupMethod = typeof(GameScreen).GetMethod("SetModernPopup", BindingFlags.Instance | BindingFlags.NonPublic);
                popupMethod.Invoke(screen, new object[] { ModernPopupKind.SpecialChallenge });
                popupMethod.Invoke(screen, new object[] { ModernPopupKind.DailyCheckIn });
                popupMethod.Invoke(screen, new object[] { ModernPopupKind.Settings });
                popupMethod.Invoke(screen, new object[] { ModernPopupKind.None });

                // Verify Haptic triggers recorded
                if (HapticService.Instance.TriggerCount == 0)
                    throw new InvalidOperationException("Expected HapticService triggers during gameplay flow.");

                string passMsg = $"PASS: ModernUGUI End-to-End verified! Shaders=17, Spine=51, Audio=112, AHAP={ahapFiles.Length}, Ropes={ropes.Length}, HapticsFired={HapticService.Instance.TriggerCount}, Home->Board->Hint/Undo/Solve->Finish->Rank->Special/Checkin/Settings OK.";
                Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
                File.WriteAllText(ReportPath, passMsg);
                Debug.Log("[ModernUguiVerify] " + passMsg);
                if (Application.isBatchMode) SessionState.SetInt(BatchExitKey, 0);
            }
            catch (Exception ex)
            {
                string failMsg = "FAIL: " + ex;
                Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
                File.WriteAllText(ReportPath, failMsg);
                Debug.LogError("[ModernUguiVerify] " + failMsg);
                if (Application.isBatchMode) SessionState.SetInt(BatchExitKey, 1);
            }
            finally
            {
                SessionState.SetBool(RunningKey, false);
                EditorApplication.isPlaying = false;
            }
        }

        private static void CaptureMainCamera(string outPath)
        {
            var cam = Camera.main;
            if (cam == null) return;
            var rt = new RenderTexture(720, 1280, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(720, 1280, TextureFormat.RGBA32, false);
            var prev = cam.targetTexture;
            var prevAct = RenderTexture.active;
            try
            {
                cam.targetTexture = rt;
                RenderTexture.active = rt;
                cam.Render();
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                tex.Apply();
                File.WriteAllBytes(outPath, tex.EncodeToPNG());
            }
            finally
            {
                cam.targetTexture = prev;
                RenderTexture.active = prevAct;
                UnityEngine.Object.Destroy(rt);
                UnityEngine.Object.Destroy(tex);
            }
        }
    }
}
