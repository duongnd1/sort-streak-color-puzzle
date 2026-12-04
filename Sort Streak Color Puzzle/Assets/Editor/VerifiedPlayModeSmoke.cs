using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace SortStreak
{
    [InitializeOnLoad]
    internal static class VerifiedPlayModeSmoke
    {
        private const string RunningKey = "SortStreak.VerifiedPlayModeSmoke.Running";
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
                screen = UnityEngine.Object.FindObjectOfType<GameScreen>();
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
                File.WriteAllText(Report, "PASS: Unity Play Mode Main scene, GameScreen, DNA V2 Resources deserialization, real move handler to win, reload, level 8 effects. IMGUI gestures untested.");
            }
            catch (Exception error)
            {
                File.WriteAllText(Report, "FAIL: " + error);
            }
            finally
            {
                SessionState.SetBool(RunningKey, false);
                Debug.Log(File.ReadAllText(Report));
                EditorApplication.isPlaying = false;
            }
        }
    }
}