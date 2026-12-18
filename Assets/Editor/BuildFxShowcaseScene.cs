using System.IO;
using System.Linq;
using SortStreak.Polish;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SortStreak.EditorTools
{
    public static class BuildFxShowcaseScene
    {
        public const string ScenePath = "Assets/Scenes/FxShowcase.unity";

        [MenuItem("SortStreak/Migration/Build FxShowcase.unity Scene")]
        public static void BuildScene()
        {
            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("ShowcaseCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 6.4f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.10f, 0.14f, 0.21f, 1f);
            cam.transform.position = new Vector3(0f, 0f, -10f);
            camGo.tag = "MainCamera";
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<MicroCameraShake>();

            var stageGo = new GameObject("StageRoot");
            var controllerGo = new GameObject("FxShowcaseController");
            var ctrl = controllerGo.AddComponent<FxShowcaseController>();
            ctrl.stageCamera = cam;
            ctrl.stageRoot = stageGo.transform;

            EditorSceneManager.SaveScene(scene, ScenePath);

            // Ensure FxShowcase is appended to EditorBuildSettings without displacing Main.unity at index 0
            var existing = EditorBuildSettings.scenes.ToList();
            if (!existing.Any(s => s.path == ScenePath))
            {
                existing.Add(new EditorBuildSettingsScene(ScenePath, true));
                EditorBuildSettings.scenes = existing.ToArray();
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[FxShowcase] Built and saved " + ScenePath);
        }
    }
}
