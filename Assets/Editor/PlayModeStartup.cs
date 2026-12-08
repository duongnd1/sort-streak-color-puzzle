using UnityEditor;
using UnityEditor.SceneManagement;

namespace SortStreak
{
    [InitializeOnLoad]
    internal sealed class PlayModeStartup : AssetPostprocessor
    {
        private const string MainScenePath = "Assets/Scenes/Main.unity";

        static PlayModeStartup()
        {
            EditorApplication.delayCall += SetStartScene;
        }

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted,
            string[] moved, string[] movedFrom)
        {
            if (System.Array.IndexOf(imported, MainScenePath) >= 0 ||
                System.Array.IndexOf(moved, MainScenePath) >= 0)
                SetStartScene();
        }

        private static void SetStartScene()
        {
            SceneAsset scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(MainScenePath);
            if (scene != null)
                EditorSceneManager.playModeStartScene = scene;
        }
    }
}
