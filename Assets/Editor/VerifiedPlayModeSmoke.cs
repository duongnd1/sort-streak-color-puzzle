using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SortStreak
{
    [InitializeOnLoad]
    internal static class VerifiedPlayModeSmoke
    {
        private const string RunningKey = "SortStreak.VerifiedPlayModeSmoke.Running";
        private const string BatchExitKey = "SortStreak.VerifiedPlayModeSmoke.BatchExit";
        private static string Report { get { return Path.GetFullPath("Temp/verified-playmode-smoke.result"); } }
        private static int pendingFrames;
        private static GameScreen screen;

        static VerifiedPlayModeSmoke()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayModeState;
        }

        [MenuItem("Tools/Sort Streak/Run Verified Play Mode Smoke")]
        private static void StartSmoke()
        {
            if (EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode ||
                !EditorSceneManagerReady())
            {
                Debug.LogWarning("Open and save Main in Edit Mode before running the smoke test.");
                return;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(Report));
            SessionState.SetBool(RunningKey, true);
            EditorApplication.isPlaying = true;
        }

        // Use -projectPath with -executeMethod. -openfile needs Editor UI.
        public static void StartBatchSmoke()
        {
            EditorApplication.delayCall += () =>
            {
                try
                {
                    EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
                    SessionState.SetInt(BatchExitKey, -1);
                    StartSmoke();
                    if (!SessionState.GetBool(RunningKey, false))
                        EditorApplication.Exit(1);
                }
                catch (Exception error)
                {
                    Debug.LogException(error);
                    EditorApplication.Exit(1);
                }
            };
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(RunningKey, false) || !EditorApplication.isPlaying) return;
            if (++pendingFrames >= 15) Run();
        }

        private static bool EditorSceneManagerReady()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            return !scene.isDirty && scene.path == "Assets/Scenes/Main.unity";
        }

        private static void OnPlayModeState(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode) pendingFrames = 0;
            if (change != PlayModeStateChange.EnteredEditMode) return;
            int result = SessionState.GetInt(BatchExitKey, -2);
            if (result >= 0)
            {
                SessionState.EraseInt(BatchExitKey);
                EditorApplication.Exit(result);
            }
        }

        private static object Invoke(string name, params object[] parameters)
        {
            var method = typeof(GameScreen).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic);
            if (method == null) throw new MissingMethodException(name);
            return method.Invoke(screen, parameters);
        }

        private static VerifiedBoard Board()
        {
            return (VerifiedBoard)typeof(GameScreen).GetField("verifiedPreview",
                BindingFlags.Instance | BindingFlags.NonPublic).GetValue(screen);
        }

        private static void Run()
        {
            try
            {
                screen = UnityEngine.Object.FindFirstObjectByType<GameScreen>();
                if (screen == null) throw new InvalidOperationException("No GameScreen in Main.");
                Invoke("StartVerifiedPreview", false, false);
                Invoke("OpenPilotPicker");
                Invoke("ChangePilotBank", 2);
                Invoke("LoadPilot", 0);
                var original = Board().StateKey();
                if (Board().GetPositionStatus() != VerifiedPositionStatus.Playable)
                    throw new InvalidOperationException("DNA V2 level 1 did not load.");
                System.Collections.Generic.List<Board.SegmentMove> solution;
                if (Board().Solve(4000, out solution) != VerifiedSearchStatus.Solved)
                    throw new InvalidOperationException("DNA V2 level 1 has no smoke-test witness.");
                foreach (var move in solution)
                    Invoke("AttemptVerified", move.Source, move.StartIndex, move.Destination);
                if (Board().GetPositionStatus() != VerifiedPositionStatus.Won)
                    throw new InvalidOperationException("GameScreen did not reach win.");
                Invoke("LoadPilot", 0);
                if (Board().StateKey() != original)
                    throw new InvalidOperationException("Reload did not restore level 1.");
                Invoke("LoadPilot", 7);
                if (!Array.Exists(Board().ExportSnapshot().Ropes, rope => rope != null && rope.Covered.Length > 0))
                    throw new InvalidOperationException("DNA V2 level 8 effects are missing.");
                VerifyCascadePreview();
                var probeType = typeof(VerifiedBoard).GetNestedType("MechanicProbe", BindingFlags.NonPublic);
                Invoke("OpenMechanicProbe", Convert.ToInt32(Enum.Parse(probeType, "FinalMystery")));
                Invoke("AttemptVerified", 0, 0, 1);
                var milestones = (int[])typeof(GameScreen).GetField("verifiedComboMilestones",
                    BindingFlags.Instance | BindingFlags.NonPublic).GetValue(screen);
                if (!Board().Won || milestones.Length != 1 || milestones[0] != 2)
                    throw new InvalidOperationException("Final mystery did not complete the board and publish the combo.");
                VerifyMainExpansion("OpenMainExpansion", 387, 93, 1123);
                VerifyMainExpansion("OpenGeneratedChapters", 480, 100, 1995);
                File.WriteAllText(Report, "PASS: Main scene, DNA V2 win and reload, level 8 effects, cascade, final mystery and combo; Main 387–579 Hint, move, Undo, restart and win. IMGUI gestures untested.");
                if (Application.isBatchMode) SessionState.SetInt(BatchExitKey, 0);
            }
            catch (Exception error)
            {
                File.WriteAllText(Report, "FAIL: " + error);
                if (Application.isBatchMode) SessionState.SetInt(BatchExitKey, 1);
            }
            finally
            {
                SessionState.SetBool(RunningKey, false);
                Debug.Log(File.ReadAllText(Report));
                EditorApplication.isPlaying = false;
            }
        }

        private static void VerifyCascadePreview()
        {
            Invoke("StartVerifiedPreview", false, false);
            var board = new VerifiedBoard(3, new[] {
                new VerifiedBoard.Rope(2, -1, new[] { 0 }),
                new VerifiedBoard.Rope(2, 0, new[] { 0 }),
                new VerifiedBoard.Rope(2, -1, new int[0])
            }, new VerifiedBoard.Rope(2, 1, new[] { 1, 1 }),
               new VerifiedBoard.Rope(2, -1, new int[0]));
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(GameScreen).GetField("verifiedPreview", flags).SetValue(screen, board);
            var order = (System.Collections.Generic.List<int>)typeof(GameScreen)
                .GetField("verifiedOrder", flags).GetValue(screen);
            order.Clear();
            order.AddRange(new[] { 0, 1, 2 });
            Invoke("AttemptVerified", 0, 0, 1);
            if (board.Cups != 2 || board.Incoming != 0 || board.Get(1).Target != -1 ||
                order.Count != 3 || order[2] != 1)
                throw new InvalidOperationException("Cascade did not publish the final arrival in display order.");
        }

        private static void VerifyMainExpansion(string openBank, int firstLevel, int count, int expectedMoves)
        {
            Invoke(openBank);
            int moves = 0;
            for (int index = 0; index < count; index++)
            {
                string clearKey = "SortStreak.MainExpansion.Clear." + (firstLevel + index);
                bool hadClearKey = PlayerPrefs.HasKey(clearKey);
                int previousClearValue = PlayerPrefs.GetInt(clearKey);
                try
                {
                    Invoke("LoadMainExpansion", index);
                    string initialState = Board().StateKey();
                    PlayExpansionHint();
                    Invoke("UndoVerifiedMove");
                    if (Board().Moves != 0 || Board().StateKey() != initialState)
                        throw new InvalidOperationException("Main expansion Undo did not restore the board.");
                    for (int step = 0; !Board().Won && step < expectedMoves; step++)
                        PlayExpansionHint();
                    if (!Board().Won || Board().Incoming != 0 || PlayerPrefs.GetInt(clearKey) != 1)
                        throw new InvalidOperationException("Main expansion did not win at level " + (firstLevel + index));
                    moves += Board().Moves;
                    Invoke("LoadMainExpansion", index);
                    if (Board().StateKey() != initialState)
                        throw new InvalidOperationException("Main expansion restart did not restore the board.");
                }
                finally
                {
                    if (hadClearKey) PlayerPrefs.SetInt(clearKey, previousClearValue);
                    else PlayerPrefs.DeleteKey(clearKey);
                }
            }
            PlayerPrefs.Save();
            if (moves != expectedMoves)
                throw new InvalidOperationException("Unexpected verified proof count for Main " + firstLevel + ": " + moves);
        }

        private static void PlayExpansionHint()
        {
            object[] args = { default(Board.SegmentMove) };
            if (!(bool)Invoke("TryVerifiedGuide", args))
                throw new InvalidOperationException("Main expansion guide could not find a verified continuation.");
            var move = (Board.SegmentMove)args[0];
            int initialMoves = Board().Moves;
            Invoke("AttemptVerified", move.Source, move.StartIndex, move.Destination);
            if (Board().Moves != initialMoves + 1)
                throw new InvalidOperationException("Main expansion hinted move was rejected.");
        }
    }
}
