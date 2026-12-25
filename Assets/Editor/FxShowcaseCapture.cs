using System;
using System.IO;
using SortStreak.Polish;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SortStreak.EditorTools
{
    /// <summary>
    /// Automated Editor capture tool that renders curated FxShowcase presets
    /// (17-pt Rope, 5 Intro styles, Finish Cart Spine + Fireworks + ConfettiFlip,
    /// HomeButtonSweep, FlowerHintOutline, SunlightRays+IceMelt, HexMaskReveal, BannerClothWave, Combo Fullscreen)
    /// into Builds/FxCaptures/*.png for 1:1 visual parity verification against Godot.
    /// </summary>
    public static class FxShowcaseCapture
    {
        private const string OutputDir = "Builds/FxCaptures";

        [MenuItem("SortStreak/Migration/Capture FxShowcase Snapshots (PNG)")]
        public static void CaptureAllPresets()
        {
            // Ensure PolishRegistry and FxShowcase scene are up to date
            PolishRegistryBuilder.RebuildRegistry();
            if (!File.Exists(BuildFxShowcaseScene.ScenePath))
                BuildFxShowcaseScene.BuildScene();

            Directory.CreateDirectory(OutputDir);
            EditorSceneManager.OpenScene(BuildFxShowcaseScene.ScenePath, OpenSceneMode.Single);

            var ctrl = UnityEngine.Object.FindFirstObjectByType<FxShowcaseController>();
            if (ctrl == null)
            {
                Debug.LogError("[FxCapture] FxShowcaseController missing in scene.");
                return;
            }

            var cam = ctrl.stageCamera != null ? ctrl.stageCamera : Camera.main;
            var rt = new RenderTexture(720, 1280, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(720, 1280, TextureFormat.RGBA32, false);

            string[] presets =
            {
                "Intro:Fan",
                "Intro:Curtain",
                "RopeDrop",
                "Shader:HomeButtonSweep",
                "Shader:FlowerHintOutline",
                "Shader:SunlightRaysAndMelt",
                "Shader:HexMaskReveal",
                "Shader:BannerClothWave",
                "Vfx:ComboFullscreen",
                "Vfx:FinishCelebration",
                "Vfx:SpecialChest",
                "Vfx:DailyCheckin"
            };

            try
            {
                cam.targetTexture = rt;
                RenderTexture.active = rt;

                foreach (string preset in presets)
                {
                    ctrl.TriggerDemo(preset);
                    // Simulate deterministic mid-action frame (~0.38s) for EditMode render capture
                    StepDeterministicForCapture(ctrl, 0.38f);
                    cam.Render();
                    tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                    tex.Apply();

                    string safeName = preset.Replace(":", "_").Replace("/", "_");
                    string filePath = Path.Combine(OutputDir, safeName + ".png");
                    File.WriteAllBytes(filePath, tex.EncodeToPNG());
                    Debug.Log("[FxCapture] Saved " + filePath);
                }
            }
            finally
            {
                cam.targetTexture = null;
                RenderTexture.active = null;
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(tex);
            }

            Debug.Log($"[FxCapture] Captured {presets.Length} snapshots into {OutputDir}");
        }

        private static void StepDeterministicForCapture(FxShowcaseController ctrl, float seconds)
        {
            // Advance Spine animations & ParticleSystems deterministically in EditMode
            var spines = ctrl.stageRoot.GetComponentsInChildren<Spine.Unity.SkeletonAnimation>(true);
            foreach (var sa in spines)
            {
                sa.Update(seconds);
                sa.LateUpdate();
            }

            var particles = ctrl.stageRoot.GetComponentsInChildren<ParticleSystem>(true);
            foreach (var ps in particles)
            {
                ps.Simulate(seconds, true, true);
            }

            // Advance shader & rope controller deterministically (EditMode Time.deltaTime is 0)
            const int steps = 20;
            float stepDt = seconds / steps;
            for (int i = 0; i < steps; i++)
                ctrl.StepManual(stepDt);
        }
    }
}
