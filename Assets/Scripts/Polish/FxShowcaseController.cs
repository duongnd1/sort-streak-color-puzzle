using System;
using System.Collections;
using System.Collections.Generic;
using Spine.Unity;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SortStreak.Polish
{
    /// <summary>
    /// Interactive sandbox & deterministic demo runner for Assets/Scenes/FxShowcase.unity.
    /// Allows previewing all 51 Spine 4.2 rigs, all 17 Built-in HLSL shaders, 17-pt GPU rope physics,
    /// all 5 Intro styles, Refill-Inplace, all Gameplay & Finish VFX, Audio (112 clips) & Haptics (38 AHAPs)
    /// with 0.25x / 0.5x / 1x slow-motion, Full-Juice vs Control toggle, and Theme switch.
    /// </summary>
    public sealed class FxShowcaseController : MonoBehaviour
    {
        public enum CategoryTab
        {
            Spine,
            Shaders,
            RopeAndIntro,
            GameplayVfx,
            FinishAndUi,
            AudioAndHaptic
        }

        public Camera stageCamera;
        public Transform stageRoot;
        public Canvas uiCanvas;

        public float CurrentTimeScale { get; private set; } = 1f;
        public bool FullJuiceEnabled { get; private set; } = true;
        public bool UseGodotFlowerTheme { get; private set; } = true;
        public string ActiveDemoName { get; private set; } = "Ready";

        private MicroCameraShake _cameraShake;
        private CategoryTab _activeTab = CategoryTab.RopeAndIntro;
        private TMP_Text _statusLabel;
        private TMP_Text _timeScaleLabel;
        private TMP_Text _juiceLabel;
        private TMP_Text _themeLabel;
        private RectTransform _buttonListContent;
        private readonly List<GameObject> _stageObjects = new List<GameObject>();
        private readonly List<Coroutine> _activeCoroutines = new List<Coroutine>();
        private readonly List<Material> _runtimeMaterials = new List<Material>();

        // Active live stage drivers
        private readonly List<GodotRopeMeshView> _activeRopes = new List<GodotRopeMeshView>();
        private readonly List<Transform> _activePots = new List<Transform>();
        private readonly List<Transform[]> _activeFlowers = new List<Transform[]>();
        private GodotIntroMotion _activeIntro;
        private GodotRefillInplaceMotion _activeRefill;
        private SkeletonAnimation _activeSpine;
        private int _activeSpineAnimIndex;
        private float _shaderClock;
        private Action<float> _activeShaderTick;

        private void Start()
        {
            EnsureStageAndUi();
            SwitchTab(CategoryTab.RopeAndIntro);
            TriggerDemo("RopeDemo");
        }

        private void Update()
        {
            StepManual(Time.deltaTime);
        }

        public void StepManual(float dt)
        {
            _shaderClock += dt;
            _activeShaderTick?.Invoke(_shaderClock);
            TickRopesAndIntro(dt);
        }

        public void SetTimeScale(float scale)
        {
            CurrentTimeScale = Mathf.Clamp(scale, 0.1f, 2f);
            Time.timeScale = CurrentTimeScale;
            if (_timeScaleLabel != null)
                _timeScaleLabel.text = $"Speed: {CurrentTimeScale:0.##}x";
        }

        public void ToggleFullJuice()
        {
            FullJuiceEnabled = !FullJuiceEnabled;
            HapticService.Instance.ActiveStyle = FullJuiceEnabled
                ? HapticService.ShakeStyle.Style1V2
                : HapticService.ShakeStyle.Base;
            foreach (var r in _activeRopes)
                r.Feedback.Settings.SetEnhancedResponseEnabled(FullJuiceEnabled);
            if (_juiceLabel != null)
                _juiceLabel.text = FullJuiceEnabled ? "Mode: Full-Juice" : "Mode: Control";
        }

        public void ToggleTheme()
        {
            UseGodotFlowerTheme = !UseGodotFlowerTheme;
            if (_themeLabel != null)
                _themeLabel.text = UseGodotFlowerTheme ? "Theme: Godot Flower" : "Theme: FruitSwipeArt";
            if (_activeRopes.Count > 0)
                TriggerDemo("RopeDemo");
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        public void ClearStage()
        {
            foreach (var co in _activeCoroutines)
                if (co != null) StopCoroutine(co);
            _activeCoroutines.Clear();

            foreach (var go in _stageObjects)
                SafeDestroy(go);
            _stageObjects.Clear();

            foreach (var mat in _runtimeMaterials)
                SafeDestroy(mat);
            _runtimeMaterials.Clear();

            _activeRopes.Clear();
            _activePots.Clear();
            _activeFlowers.Clear();
            _activeIntro = null;
            _activeRefill = null;
            _activeSpine = null;
            _activeShaderTick = null;
            _shaderClock = 0f;
        }

        public void SetStatus(string text)
        {
            ActiveDemoName = text;
            if (_statusLabel != null)
                _statusLabel.text = text;
        }

        /// <summary>
        /// Programmatic entry point used by both UI buttons and FxShowcaseCapture automated verification.
        /// </summary>
        public void TriggerDemo(string demoId)
        {
            EnsureStageAndUi();
            if (string.IsNullOrEmpty(demoId)) return;

            if (demoId.StartsWith("Spine:", StringComparison.OrdinalIgnoreCase))
            {
                SpawnSpineDemo(demoId.Substring(6));
                return;
            }
            if (demoId.StartsWith("Shader:", StringComparison.OrdinalIgnoreCase))
            {
                SpawnShaderDemo(demoId.Substring(7));
                return;
            }

            switch (demoId)
            {
                case "RopeDemo":
                    BuildLiveBoardDemo(null, false);
                    SetStatus("17-pt GPU Rope Rig (Pull / Drop / Intro ready)");
                    break;
                case "RopePull":
                    BuildLiveBoardDemo(null, false);
                    for (int i = 0; i < _activeRopes.Count; i++)
                    {
                        float dir = (i % 2 == 0) ? 1f : -1f;
                        _activeRopes[i].Feedback.SetPull(260f, dir * 24f, 0.3f);
                    }
                    if (Application.isPlaying)
                        _activeCoroutines.Add(StartCoroutine(DelayedReleasePull(0.32f)));
                    AudioService.Instance.PlaySfx("juice_pick");
                    HapticService.Instance.Trigger(HapticEvent.PickUp);
                    SetStatus("Rope Pull + Release Elastic Recoil");
                    break;
                case "RopeDrop":
                    BuildLiveBoardDemo(null, false);
                    for (int i = 0; i < _activeRopes.Count; i++)
                        _activeRopes[i].Feedback.TriggerDrop(320f, (i % 2 == 0) ? 1f : -1f, 26f, 0.3f);
                    AudioService.Instance.PlaySfx("juice_move");
                    HapticService.Instance.Trigger(HapticEvent.MoveOk);
                    SetStatus("Rope Drop Impact Wave");
                    break;
                case "Intro:Fan": BuildLiveBoardDemo(IntroChoreographyStyle.Fan, false); break;
                case "Intro:Tap": BuildLiveBoardDemo(IntroChoreographyStyle.Tap, false); break;
                case "Intro:Curtain": BuildLiveBoardDemo(IntroChoreographyStyle.Curtain, false); break;
                case "Intro:Latch": BuildLiveBoardDemo(IntroChoreographyStyle.Latch, false); break;
                case "Intro:Fold": BuildLiveBoardDemo(IntroChoreographyStyle.Fold, false); break;
                case "RefillInplace": BuildLiveBoardDemo(null, true); break;

                case "Vfx:ComboFullscreen":
                    ClearStage();
                    SpawnSpineOnStage("combo_fullscreen", Vector3.zero, 0.45f, null, false, 70);
                    SpawnSpineOnStage("combo", new Vector3(0f, 1.3f, 0f), 0.55f, null, false, 75);
                    GodotVfxLibrary.SpawnComboClearBurst(stageRoot, Vector3.zero, new Color(1f, 0.48f, 0.72f), 80);
                    AudioService.Instance.PlayComboSfx(6);
                    HapticService.Instance.TriggerCombo(6);
                    _cameraShake?.Shake(0.14f, 0.28f);
                    SetStatus("Combo x6 Fullscreen + Burst + Camera Shake");
                    break;
                case "Vfx:SmartMove":
                    ClearStage();
                    SpawnSpineOnStage("effect_smart_move", new Vector3(0f, 0.5f, 0f), 0.55f, null, false, 75);
                    AudioService.Instance.PlaySfx("smart_move");
                    SetStatus("SmartMove Spine + SFX");
                    break;
                case "Vfx:LongLink":
                    ClearStage();
                    SpawnSpineOnStage("Horn_Flag", new Vector3(-1.4f, 0.6f, 0f), 0.42f, null, true, 70);
                    SpawnSpineOnStage("Rainbow", new Vector3(0f, 1.8f, 0f), 0.42f, null, true, 72);
                    SpawnSpineOnStage("Seed", new Vector3(1.4f, 0.4f, 0f), 0.45f, null, true, 74);
                    AudioService.Instance.PlaySfx("long_link_rainbow");
                    SetStatus("LongLink Spine Trio (HornFlag + Rainbow + Seed)");
                    break;
                case "Vfx:IceShatter":
                    ClearStage();
                    GodotVfxLibrary.SpawnIceShatter(stageRoot, new Vector3(0f, 0.8f, 0f), 78);
                    _cameraShake?.Shake(0.11f, 0.22f);
                    SetStatus("Ice Shatter (Spine + 3D Shards + SFX + Haptic)");
                    break;
                case "Vfx:MysteryReveal":
                    ClearStage();
                    GodotVfxLibrary.SpawnMysteryReveal(stageRoot, new Vector3(0f, 0.8f, 0f), 78);
                    SetStatus("Mystery Material Reveal Burst + SFX");
                    break;
                case "Vfx:WoodDoorBreak":
                    ClearStage();
                    GodotVfxLibrary.SpawnWoodDoorBreak(stageRoot, new Vector3(0f, 0.8f, 0f), 78);
                    _cameraShake?.Shake(0.10f, 0.20f);
                    SetStatus("Wood Door Lock Shatter + SFX");
                    break;
                case "Vfx:SunlightMelt":
                    SpawnShaderDemo("SunlightRaysAndMelt");
                    break;
                case "Vfx:LastPotStream":
                    ClearStage();
            if (Application.isPlaying)
                _activeCoroutines.Add(StartCoroutine(GodotVfxLibrary.PlayColumnStreamSweep(
                    stageRoot, new Vector3(0f, 0.8f, 0f), 1.4f, 6.2f, new Color(1f, 0.92f, 0.45f, 1f), 1.1f, 80)));
                    AudioService.Instance.PlaySfx("juice_quota");
                    SetStatus("LastPot Column Additive Stream");
                    break;
                case "Vfx:StartPetals":
                    ClearStage();
                    GodotVfxLibrary.SpawnStartPetals(stageRoot, new Vector3(-2.5f, 3.6f, 0f), 6.5f, 44, 85);
                    SetStatus("Start Petals Wind Sweep + SFX");
                    break;
                case "Vfx:FinishCelebration":
                    ClearStage();
                    SpawnFinishCelebrationDemo();
                    break;
                case "Vfx:SpecialChest":
                    ClearStage();
                    SpawnSpineOnStage("Box_kk_merged", new Vector3(0f, 0.2f, 0f), 0.55f, null, true, 75);
                    AudioService.Instance.PlaySfx("special_challenge_chest_open");
                    SetStatus("Special Challenge Chest (Box_kk_merged Spine)");
                    break;
                case "Vfx:DailyCheckin":
                    ClearStage();
                    SpawnSpineOnStage("celebration_confetti_only", new Vector3(0f, 0.5f, 0f), 0.5f, null, true, 68);
                    SpawnSpineOnStage("gift_box", new Vector3(0f, 0.2f, 0f), 0.55f, null, true, 74);
                    AudioService.Instance.PlaySfx("checkin_gift_open");
                    HapticService.Instance.Trigger(HapticEvent.DailyFirstWinStamp);
                    SetStatus("Daily Check-in Gift + Confetti Spine + Stamp Haptic");
                    break;
                case "Vfx:HexReveal":
                    SpawnShaderDemo("HexMaskReveal");
                    GodotVfxLibrary.SpawnHexCellReveal(stageRoot, new Vector3(0f, 0.8f, 0f), 92);
                    break;
                case "Vfx:HomeSweepWave":
                    SpawnShaderDemo("HomeButtonSweep");
                    break;
                case "Vfx:RankShowcase":
                    ClearStage();
                    SpawnSpineOnStage("rank_completion", new Vector3(0f, 0.6f, 0f), 0.50f, null, true, 72);
                    SpawnSpineOnStage("effect_like", new Vector3(1.8f, 1.5f, 0f), 0.55f, null, true, 76);
                    AudioService.Instance.PlaySfx("rank_promote");
                    SetStatus("Rank Promotion + EffectLike Spine + SFX");
                    break;
            }
        }

        private IEnumerator DelayedReleasePull(float delay)
        {
            yield return new WaitForSeconds(delay);
            foreach (var r in _activeRopes) r.Feedback.ReleasePull();
        }

        private void SpawnFinishCelebrationDemo()
        {
            var reg = PolishMaterialRegistry.Instance;
            // Radiated light behind cart
            var lightTex = reg != null ? reg.GetTexture("radiated_light_orange") : null;
            if (lightTex != null)
            {
                var lightQuad = CreateStageQuad("FinishRadiatedLight", new Vector3(0f, 0.8f, 0f), new Vector2(5.6f, 5.6f), "SortStreak/FinishRadiatedLight", lightTex, 60, out var mat);
                _activeShaderTick = t =>
                {
                    if (lightQuad != null) lightQuad.transform.localRotation = Quaternion.Euler(0f, 0f, -t * 14f);
                };
            }

            // Rainbow sweep
            var rainbowTex = reg != null ? reg.GetTexture("rainbow") : null;
            if (rainbowTex != null)
            {
                CreateStageQuad("FinishRainbow", new Vector3(0f, 2.3f, 0f), new Vector2(4.8f, 2.4f), "SortStreak/FinishRainbowSweep", rainbowTex, 62, out var rMat);
                var prevTick = _activeShaderTick;
                _activeShaderTick = t =>
                {
                    prevTick?.Invoke(t);
                    if (rMat != null) rMat.SetFloat("_SweepProgress", Mathf.Repeat(t * 0.65f, 1.6f) - 0.3f);
                };
            }

            // Flower Cart Spine
            SpawnSpineOnStage("SortParad", new Vector3(0f, -0.3f, 0f), 0.52f, null, true, 70);

            // ConfettiFlip 3-axis rain + Fireworks volley
            GodotVfxLibrary.SpawnConfettiRain(stageRoot, new Vector3(0f, 5.2f, 0f), 6.2f, 75, 4.0f, 88);
            if (Application.isPlaying)
                _activeCoroutines.Add(StartCoroutine(GodotVfxLibrary.PlayFireworkShowRoutine(stageRoot, new Vector3(0f, 1.8f, 0f), 4.2f, 2.8f, 6, 92)));
            else
            {
                GodotVfxLibrary.SpawnFireworkBurst(stageRoot, new Vector3(-1.4f, 2.5f, 0f), null, 92);
                GodotVfxLibrary.SpawnFireworkBurst(stageRoot, new Vector3(1.3f, 2.1f, 0f), null, 92);
            }
            AudioService.Instance.PlaySfx("level_complete_rich");
            HapticService.Instance.Trigger(HapticEvent.FinishPotDrop);
            SetStatus("Finish Celebration: FlowerCart Spine + Fireworks + ConfettiFlip + Rainbow + RadiatedLight");
        }

        private void SpawnSpineOnStage(string key, Vector3 pos, float scale, string anim, bool loop, int sortingOrder)
        {
            var sa = GodotSpineHelper.SpawnWorld(key, stageRoot, pos, scale, anim, loop, sortingOrder);
            if (sa != null)
            {
                _stageObjects.Add(sa.gameObject);
                _activeSpine = sa;
                _activeSpineAnimIndex = 0;
            }
        }

        private void SpawnSpineDemo(string key)
        {
            ClearStage();
            var reg = PolishMaterialRegistry.Instance;
            var sda = reg != null ? reg.GetSpine(key) : null;
            if (sda == null)
            {
                SetStatus("Spine not found: " + key);
                return;
            }

            var sa = GodotSpineHelper.SpawnWorld(sda, stageRoot, new Vector3(0f, 0.2f, 0f), 0.5f, null, true, 70);
            if (sa != null)
            {
                _stageObjects.Add(sa.gameObject);
                _activeSpine = sa;
                _activeSpineAnimIndex = 0;
                var anims = GodotSpineHelper.GetAnimationNames(sda);
                string firstAnim = anims.Count > 0 ? anims[0] : "(none)";
                SetStatus($"Spine [{key}] Anim: {firstAnim} (1/{anims.Count})");
            }
        }

        public void CycleActiveSpineAnimation()
        {
            if (_activeSpine == null || _activeSpine.skeletonDataAsset == null) return;
            var anims = GodotSpineHelper.GetAnimationNames(_activeSpine.skeletonDataAsset);
            if (anims.Count == 0) return;
            _activeSpineAnimIndex = (_activeSpineAnimIndex + 1) % anims.Count;
            string name = anims[_activeSpineAnimIndex];
            _activeSpine.AnimationState.SetAnimation(0, name, true);
            SetStatus($"Spine [{_activeSpine.skeletonDataAsset.name}] Anim: {name} ({_activeSpineAnimIndex + 1}/{anims.Count})");
        }

        private void BuildLiveBoardDemo(IntroChoreographyStyle? introStyle, bool refillDemo)
        {
            ClearStage();
            var reg = PolishMaterialRegistry.Instance;
            int cols = 5;
            float pitchPx = 115f;
            float ppu = 100f;
            float startX = -((cols - 1) * 0.5f) * (pitchPx / ppu);
            float topWorldY = 3.2f;

            int[] demoColors = { 7, 1, 0, 4, 2 }; // red, yellow, blue, purple, green
            var theme = UseGodotFlowerTheme ? BoardVisualTheme.GodotFlower : BoardVisualTheme.FruitSwipeArt;

            if (introStyle.HasValue)
            {
                _activeIntro = new GodotIntroMotion(introStyle.Value, pitchPx);
                var centers = new float[cols];
                for (int c = 0; c < cols; c++) centers[c] = (c + 0.5f) * pitchPx;
                var latchLanes = _activeIntro.ComputeLatchLanes(centers, cols * pitchPx);
                var colorDict = new Dictionary<int, int[]>();

                for (int c = 0; c < cols; c++)
                {
                    float[] depths = { 120f, 210f, 300f, 390f };
                    _activeIntro.AddColumn(c, c, cols, depths, false, new Vector2(80f, 440f), latchLanes[c], 440f);
                    colorDict[c] = new[] { c % 5, (c + 1) % 5, (c + 2) % 5, (c + 3) % 5 };
                }
                if (introStyle.Value == IntroChoreographyStyle.Fold)
                    _activeIntro.PlanColorBloom(colorDict);
                _activeIntro.Seal();
                AudioService.Instance.PlaySfx("juice_whoosh");
                SetStatus($"Intro Choreography: {introStyle.Value} ({_activeIntro.Duration:0.00}s)");
            }
            else if (refillDemo)
            {
                _activeRefill = new GodotRefillInplaceMotion(pitchPx, new[] { 120f, 210f, 300f, 390f }, false, new Vector2(80f, 440f));
                AudioService.Instance.PlaySfx("juice_whoosh");
                SetStatus($"Refill-Inplace Motion ({_activeRefill.Duration:0.00}s)");
            }

            for (int c = 0; c < cols; c++)
            {
                float colX = startX + c * (pitchPx / ppu);
                var colGo = new GameObject($"DemoCol_{c}");
                colGo.transform.SetParent(stageRoot, false);
                colGo.transform.localPosition = new Vector3(colX, topWorldY, 0f);
                _stageObjects.Add(colGo);

                // 17-point GPU Rope (color-matched Godot rope texture!)
                var ropeGo = new GameObject("Rope");
                ropeGo.transform.SetParent(colGo.transform, false);
                ropeGo.transform.localPosition = Vector3.zero;
                var ropeView = ropeGo.AddComponent<GodotRopeMeshView>();
                ropeView.Feedback.Settings.SetEnhancedResponseEnabled(FullJuiceEnabled);
                var ropeTex = GodotThemeCatalog.GetRopeMidTexture(demoColors[c % demoColors.Length]);
                ropeView.BuildRope(ropeTex, 26f, 450f, 35f, 90f, ppu, 20);
                _activeRopes.Add(ropeView);

                // Pot Sprite
                var potGo = new GameObject("Pot");
                potGo.transform.SetParent(colGo.transform, false);
                potGo.transform.localPosition = new Vector3(0f, 0.32f, 0f);
                var potSr = potGo.AddComponent<SpriteRenderer>();
                potSr.sortingOrder = 35;
                potSr.sprite = GodotThemeCatalog.GetPotSprite(demoColors[c % demoColors.Length], false, theme);
                if (potSr.sprite != null)
                    potGo.transform.localScale = Vector3.one * (0.95f / Mathf.Max(0.2f, potSr.sprite.bounds.size.x));
                _activePots.Add(potGo.transform);

                // 4 Flowers along rope
                var flArr = new Transform[4];
                for (int f = 0; f < 4; f++)
                {
                    var flGo = new GameObject($"Flower_{f}");
                    flGo.transform.SetParent(colGo.transform, false);
                    float hPx = 120f + f * 90f;
                    flGo.transform.localPosition = new Vector3(0f, -hPx / ppu, 0f);
                    var sr = flGo.AddComponent<SpriteRenderer>();
                    sr.sortingOrder = 30 - f;
                    sr.sprite = GodotThemeCatalog.GetFlowerSprite(demoColors[(c + f) % demoColors.Length], theme);
                    if (sr.sprite != null)
                        flGo.transform.localScale = Vector3.one * (0.86f / Mathf.Max(0.2f, sr.sprite.bounds.size.x));
                    flArr[f] = flGo.transform;
                }
                _activeFlowers.Add(flArr);
            }
        }

        private Sprite FindBoardSprite(string preferred, string fallbackContains)
        {
            var reg = PolishMaterialRegistry.Instance;
            if (reg == null) return null;

            if (!UseGodotFlowerTheme)
            {
                // Optional FruitSwipeArt fallback
                var tex = Resources.Load<Texture2D>("FruitSwipeArt/Fruits/apple");
                if (tex != null)
                    return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }

            var exact = reg.GetSprite(preferred);
            if (exact != null) return exact;
            foreach (var entry in reg.sprites)
            {
                if (entry.sprite != null && entry.key.IndexOf(preferred, StringComparison.OrdinalIgnoreCase) >= 0)
                    return entry.sprite;
            }
            foreach (var entry in reg.sprites)
            {
                if (entry.sprite != null && entry.key.IndexOf(fallbackContains, StringComparison.OrdinalIgnoreCase) >= 0)
                    return entry.sprite;
            }
            return null;
        }

        private void TickRopesAndIntro(float dt)
        {
            if (_activeRopes.Count == 0) return;

            if (_activeIntro != null)
            {
                _activeIntro.Time = Mathf.Min(_activeIntro.Time + dt, _activeIntro.Duration);
            }
            if (_activeRefill != null)
            {
                _activeRefill.Time = Mathf.Min(_activeRefill.Time + dt, _activeRefill.Duration);
            }

            float ppu = 100f;
            for (int c = 0; c < _activeRopes.Count; c++)
            {
                var rope = _activeRopes[c];
                Func<float, float> baseDx = null;

                if (_activeIntro != null)
                {
                    Vector4 rp = _activeIntro.RopePose(c, 450f);
                    baseDx = h => rp.x + GodotIntroMotion.RopeTipBend(rp.z, h / 450f, Mathf.Max(rp.y, 0.001f));
                    if (c < _activePots.Count && _activePots[c] != null)
                    {
                        Vector4 pp = _activeIntro.PotPose(c);
                        _activePots[c].localPosition = new Vector3(pp.x / ppu, 0.32f - pp.y / ppu, 0f);
                        _activePots[c].localRotation = Quaternion.Euler(0f, 0f, -_activeIntro.PotRotationRad(c) * Mathf.Rad2Deg);
                    }
                    if (c < _activeFlowers.Count)
                    {
                        var fls = _activeFlowers[c];
                        for (int f = 0; f < fls.Length; f++)
                        {
                            float hPx = 120f + f * 90f;
                            Vector4 fp = _activeIntro.FlowerPose(c, f);
                            float dxWorld = (baseDx(hPx) + rope.Feedback.SampleDx(hPx)) / ppu;
                            fls[f].localPosition = new Vector3(dxWorld, -hPx / ppu, 0f);
                            fls[f].localRotation = Quaternion.Euler(0f, 0f, -fp.z * Mathf.Rad2Deg);
                            var sr = fls[f].GetComponent<SpriteRenderer>();
                            if (sr != null) sr.color = new Color(1f, 1f, 1f, fp.w);
                        }
                    }
                }
                else if (_activeRefill != null && c == 2)
                {
                    Vector4 rp = _activeRefill.RopePose();
                    baseDx = h => _activeRefill.RopeBend(rp.z, h / 450f, Mathf.Max(rp.y, 0.001f));
                    if (c < _activePots.Count && _activePots[c] != null)
                    {
                        Vector4 pp = _activeRefill.PotPose();
                        _activePots[c].localPosition = new Vector3(pp.x / ppu, 0.32f - pp.y / ppu, 0f);
                    }
                    if (c < _activeFlowers.Count)
                    {
                        var fls = _activeFlowers[c];
                        for (int f = 0; f < fls.Length; f++)
                        {
                            float hPx = 120f + f * 90f;
                            Vector4 fp = _activeRefill.FlowerPose(f);
                            float dxWorld = baseDx(hPx) / ppu;
                            fls[f].localPosition = new Vector3(dxWorld, -(hPx + fp.z) / ppu, 0f);
                            var sr = fls[f].GetComponent<SpriteRenderer>();
                            if (sr != null) sr.color = new Color(1f, 1f, 1f, fp.w);
                        }
                    }
                }
                else
                {
                    rope.StepAndUpload(dt, null);
                    if (c < _activeFlowers.Count)
                    {
                        var fls = _activeFlowers[c];
                        for (int f = 0; f < fls.Length; f++)
                        {
                            float hPx = 120f + f * 90f;
                            fls[f].localPosition = new Vector3(rope.SampleWorldDx(hPx), -hPx / ppu, 0f);
                        }
                    }
                    continue;
                }

                rope.StepAndUpload(dt, baseDx);
            }
        }

        private GameObject CreateStageQuad(string name, Vector3 pos, Vector2 size, string shaderKey, Texture2D tex, int sortingOrder, out Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            SafeDestroy(go.GetComponent<Collider>());
            go.transform.SetParent(stageRoot, false);
            go.transform.localPosition = pos;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            _stageObjects.Add(go);

            var reg = PolishMaterialRegistry.Instance;
            Shader sh = reg != null ? reg.GetShader(shaderKey) : Shader.Find(shaderKey);
            mat = sh != null ? new Material(sh) : new Material(Shader.Find("Sprites/Default"));
            if (tex != null) mat.mainTexture = tex;
            _runtimeMaterials.Add(mat);

            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.sortingOrder = sortingOrder;
            return go;
        }

        private void SpawnShaderDemo(string shaderName)
        {
            ClearStage();
            var reg = PolishMaterialRegistry.Instance;
            Texture2D sampleFlower = reg != null ? (reg.GetTexture("flower_red") ?? reg.GetTexture("rainbow")) : Texture2D.whiteTexture;

            switch (shaderName)
            {
                case "HomeButtonSweep":
                {
                    var btnTex = reg != null ? (reg.GetTexture("common_btn_bg_primary") ?? reg.GetTexture("rainbow")) : Texture2D.whiteTexture;
                    CreateStageQuad("BaseBtn", new Vector3(0f, 0.8f, 0f), new Vector2(4.6f, 1.35f), "Sprites/Default", btnTex, 40, out _);
                    CreateStageQuad("SweepLayer", new Vector3(0f, 0.8f, 0f), new Vector2(4.6f, 1.35f), "SortStreak/HomeButtonSweep", btnTex, 42, out var sweepMat);
                    CreateStageQuad("RimGlowLayer", new Vector3(0f, 0.8f, 0f), new Vector2(5.1f, 1.85f), "SortStreak/HomeButtonSweep", btnTex, 41, out var rimMat);
                    rimMat.SetFloat("_GlowMode", 1f);
                    _activeShaderTick = t =>
                    {
                        float p = Mathf.Repeat(t * 0.7f, 1.8f) - 0.3f;
                        float env = Mathf.Sin(Mathf.Clamp01((p + 0.25f) / 1.5f) * Mathf.PI);
                        float breath = 0.5f + 0.5f * Mathf.Sin(t * 2.4f);
                        sweepMat.SetFloat("_Progress", p);
                        sweepMat.SetFloat("_Envelope", env);
                        sweepMat.SetFloat("_Breath", breath);
                        rimMat.SetFloat("_RimProgress", Mathf.Repeat(t * 0.35f, 1f));
                        rimMat.SetFloat("_RimEnvelope", 0.9f);
                        rimMat.SetFloat("_Breath", breath);
                    };
                    SetStatus("Shader: SortStreak/HomeButtonSweep (Diagonal Band + Perimeter Rim Glow)");
                    break;
                }
                case "FlowerHintOutline":
                {
                    CreateStageQuad("HintFlower", new Vector3(0f, 0.8f, 0f), new Vector2(2.6f, 2.6f), "SortStreak/FlowerHintOutline", sampleFlower, 50, out var mat);
                    _activeShaderTick = t =>
                    {
                        mat.SetFloat("_GlowStrength", 0.8f + 0.6f * Mathf.Sin(t * 4f));
                    };
                    SetStatus("Shader: SortStreak/FlowerHintOutline (24-dir White Outline + Golden Outer Glow)");
                    break;
                }
                case "FlowerGroupHalo":
                {
                    var haloTex = reg != null ? (reg.GetTexture("et_glow_601") ?? sampleFlower) : sampleFlower;
                    CreateStageQuad("GroupHalo", new Vector3(0f, 0.8f, 0f), new Vector2(3.2f, 3.2f), "SortStreak/FlowerGroupHalo", haloTex, 48, out var mat);
                    CreateStageQuad("CenterFlower", new Vector3(0f, 0.8f, 0f), new Vector2(2.2f, 2.2f), "Sprites/Default", sampleFlower, 50, out _);
                    _activeShaderTick = t => mat.SetFloat("_HaloStrength", 0.7f + 0.6f * Mathf.Sin(t * 3.2f));
                    SetStatus("Shader: SortStreak/FlowerGroupHalo (Clamped 0.74 Soft Halo)");
                    break;
                }
                case "SunlightRaysAndMelt":
                case "SunlightRays":
                case "SunlightIceMelt":
                {
                    var iceTex = reg != null ? (reg.GetTexture("ice_shard_silhouette") ?? reg.GetTexture("pot_blue") ?? sampleFlower) : sampleFlower;
                    CreateStageQuad("MeltingIce", new Vector3(0f, 0.5f, 0f), new Vector2(2.4f, 2.4f), "SortStreak/SunlightIceMelt", iceTex, 50, out var meltMat);
                    CreateStageQuad("SunlightOverlay", new Vector3(0f, 0.8f, 0f), new Vector2(6.5f, 10.5f), "SortStreak/SunlightRays", Texture2D.whiteTexture, 60, out var sunMat);
                    var backTex = reg != null ? reg.GetTexture("sunlight_collected_halo_back") : null;
                    var mainTex = reg != null ? reg.GetTexture("sunlight_collected_halo_main") : null;
                    var upperTex = reg != null ? reg.GetTexture("sunlight_collected_halo_upper") : null;
                    var radialTex = reg != null ? reg.GetTexture("sunlight_collected_halo_radial_user") : null;
                    if (backTex != null) sunMat.SetTexture("_HaloBackTex", backTex);
                    if (mainTex != null) sunMat.SetTexture("_HaloMainTex", mainTex);
                    if (upperTex != null) sunMat.SetTexture("_HaloUpperTex", upperTex);
                    if (radialTex != null) sunMat.SetTexture("_HaloRadialTex", radialTex);
                    _activeShaderTick = t =>
                    {
                        float cycle = Mathf.Repeat(t, 3.6f);
                        sunMat.SetFloat("_Clock", cycle);
                        sunMat.SetFloat("_Envelope", 1f);
                        meltMat.SetFloat("_MeltProgress", Mathf.Clamp01((cycle - 0.4f) / 2.2f));
                    };
                    SetStatus("Shaders: SortStreak/SunlightRays + SortStreak/SunlightIceMelt (3.4s Melt + Rainbow + Lens Ghosts)");
                    break;
                }
                case "HexMaskReveal":
                {
                    var picTex = reg != null ? (reg.GetTexture("rainbow") ?? sampleFlower) : sampleFlower;
                    var maskTex = reg != null ? (reg.GetTexture("home_hex_hex_mask") ?? reg.GetTexture("hex_soft") ?? Texture2D.whiteTexture) : Texture2D.whiteTexture;
                    CreateStageQuad("HexPicture", new Vector3(0f, 0.8f, 0f), new Vector2(4.2f, 3.9f), "SortStreak/HexMaskReveal", picTex, 50, out var mat);
                    mat.SetTexture("_MaskTex", maskTex);
                    SetStatus("Shader: SortStreak/HexMaskReveal (Aspect-Cover Crop + Soft Alpha Hex Mask)");
                    break;
                }
                case "FinishRainbowSweep":
                {
                    var rTex = reg != null ? (reg.GetTexture("rainbow") ?? sampleFlower) : sampleFlower;
                    CreateStageQuad("Rainbow", new Vector3(0f, 0.8f, 0f), new Vector2(4.8f, 2.5f), "SortStreak/FinishRainbowSweep", rTex, 50, out var mat);
                    _activeShaderTick = t => mat.SetFloat("_SweepProgress", Mathf.Repeat(t * 0.65f, 1.4f) - 0.2f);
                    SetStatus("Shader: SortStreak/FinishRainbowSweep");
                    break;
                }
                case "FinishRadiatedLight":
                {
                    var lTex = reg != null ? (reg.GetTexture("radiated_light_purple") ?? sampleFlower) : sampleFlower;
                    var quad = CreateStageQuad("RadiatedLight", new Vector3(0f, 0.8f, 0f), new Vector2(5.2f, 5.2f), "SortStreak/FinishRadiatedLight", lTex, 50, out _);
                    _activeShaderTick = t => { if (quad != null) quad.transform.localRotation = Quaternion.Euler(0f, 0f, -t * 18f); };
                    SetStatus("Shader: SortStreak/FinishRadiatedLight (Additive Radial Fade)");
                    break;
                }
                case "BannerClothWave":
                {
                    var bTex = reg != null ? (reg.GetTexture("gamedata_bg_superhard") ?? reg.GetTexture("rainbow") ?? sampleFlower) : sampleFlower;
                    CreateStageQuad("ClothBanner", new Vector3(0f, 0.8f, 0f), new Vector2(5.0f, 1.5f), "SortStreak/BannerClothWave", bTex, 50, out var mat);
                    mat.SetFloat("_HalfWidth", 0.5f);
                    mat.SetVector("_ClothScale", new Vector4(1f, 1f, 0f, 0f));
                    _activeShaderTick = t => mat.SetFloat("_Elapsed", Mathf.Repeat(t, 1.4f));
                    SetStatus("Shader: SortStreak/BannerClothWave (6-Section Cloth Unfold + Curl + Settle)");
                    break;
                }
                case "ProgressBling":
                {
                    var barTex = reg != null ? (reg.GetTexture("clear_progress_fill") ?? Texture2D.whiteTexture) : Texture2D.whiteTexture;
                    var colTex = reg != null ? (reg.GetTexture("rainbow") ?? sampleFlower) : sampleFlower;
                    CreateStageQuad("ProgressBling", new Vector3(0f, 0.8f, 0f), new Vector2(4.4f, 0.8f), "SortStreak/ProgressBling", barTex, 50, out var mat);
                    mat.SetTexture("_ColorTex", colTex);
                    mat.SetFloat("_ColorSize", 2.0f);
                    _activeShaderTick = t => mat.SetFloat("_Angle", t * 1.8f);
                    SetStatus("Shader: SortStreak/ProgressBling (Rotating Color Sweep)");
                    break;
                }
                case "UndoGuideRipple":
                {
                    var ripTex = reg != null ? (reg.GetTexture("et_glow_601") ?? sampleFlower) : sampleFlower;
                    var quad = CreateStageQuad("UndoRipple", new Vector3(0f, 0.8f, 0f), new Vector2(2.4f, 2.4f), "SortStreak/UndoGuideRipple", ripTex, 50, out _);
                    _activeShaderTick = t =>
                    {
                        float p = Mathf.Repeat(t, 1.1f) / 1.1f;
                        if (quad != null) quad.transform.localScale = Vector3.one * Mathf.Lerp(1.2f, 3.2f, p);
                    };
                    SetStatus("Shader: SortStreak/UndoGuideRipple");
                    break;
                }
                case "DisabledGray":
                {
                    CreateStageQuad("NormalSprite", new Vector3(-1.5f, 0.8f, 0f), new Vector2(2.2f, 2.2f), "Sprites/Default", sampleFlower, 50, out _);
                    CreateStageQuad("DisabledSprite", new Vector3(1.5f, 0.8f, 0f), new Vector2(2.2f, 2.2f), "SortStreak/DisabledGray", sampleFlower, 50, out _);
                    SetStatus("Shader: SortStreak/DisabledGray (Normal vs Desaturated+Lifted Gray)");
                    break;
                }
                case "TutorialFocusMask":
                {
                    CreateStageQuad("BehindFlower", new Vector3(0f, 0.8f, 0f), new Vector2(3.5f, 3.5f), "Sprites/Default", sampleFlower, 45, out _);
                    CreateStageQuad("FocusScrim", new Vector3(0f, 0.8f, 0f), new Vector2(6.5f, 9.0f), "SortStreak/TutorialFocusMask", Texture2D.whiteTexture, 55, out var mat);
                    mat.SetVector("_MaskSize", new Vector4(1080f, 1920f, 0f, 0f));
                    mat.SetVector("_CapsuleRect", new Vector4(360f, 640f, 360f, 620f));
                    mat.SetFloat("_DimAlpha", 0.68f);
                    SetStatus("Shader: SortStreak/TutorialFocusMask (Capsule Spotlight Cutout)");
                    break;
                }
                case "ConfettiFlip":
                {
                    GodotVfxLibrary.SpawnConfettiRain(stageRoot, new Vector3(0f, 4.5f, 0f), 5.6f, 80, 4.5f, 85);
                    SetStatus("Shader: SortStreak/ConfettiFlip (3x3 Atlas + Arbitrary-Axis 3D Orthographic Flip)");
                    break;
                }
                default:
                {
                    CreateStageQuad("GenericShader", new Vector3(0f, 0.8f, 0f), new Vector2(3.2f, 3.2f), "SortStreak/" + shaderName, sampleFlower, 50, out _);
                    SetStatus("Shader: SortStreak/" + shaderName);
                    break;
                }
            }
        }

        private void EnsureStageAndUi()
        {
            if (stageCamera == null)
            {
                stageCamera = Camera.main;
                if (stageCamera == null)
                {
                    var camGo = new GameObject("ShowcaseCamera");
                    stageCamera = camGo.AddComponent<Camera>();
                    camGo.AddComponent<AudioListener>();
                    camGo.tag = "MainCamera";
                }
                stageCamera.orthographic = true;
                stageCamera.orthographicSize = 6.4f;
                stageCamera.backgroundColor = new Color(0.11f, 0.14f, 0.20f, 1f);
                stageCamera.transform.position = new Vector3(0f, 0f, -10f);
            }
            _cameraShake = stageCamera.GetComponent<MicroCameraShake>() ?? stageCamera.gameObject.AddComponent<MicroCameraShake>();

            if (stageRoot == null)
            {
                var rootGo = new GameObject("StageRoot");
                stageRoot = rootGo.transform;
            }

            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }

            if (uiCanvas == null)
            {
                BuildUiOverlay();
            }
        }

        private void BuildUiOverlay()
        {
            var canvasGo = new GameObject("ShowcaseCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            uiCanvas = canvasGo.GetComponent<Canvas>();
            uiCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            GodotSpineHelper.EnsureCanvasSpineChannels(uiCanvas);

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;

            // Top Control Bar
            var topBar = CreatePanel("TopBar", canvasGo.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -180f), new Vector2(0f, 0f), new Color(0.06f, 0.08f, 0.13f, 0.88f));
            _statusLabel = CreateLabel("StatusLabel", topBar, new Vector2(24f, -14f), new Vector2(1032f, 54f), "SortStreak FX Showcase — Godot 100% Parity Sandbox", 28, TextAlignmentOptions.Left);

            // Top row buttons: 0.25x, 0.5x, 1x, Mode, Theme, NextAnim
            float bx = 24f;
            CreateButton("Btn025", topBar, new Vector2(bx, -84f), new Vector2(110f, 64f), "0.25x", () => SetTimeScale(0.25f)); bx += 120f;
            CreateButton("Btn050", topBar, new Vector2(bx, -84f), new Vector2(110f, 64f), "0.5x", () => SetTimeScale(0.5f)); bx += 120f;
            CreateButton("Btn100", topBar, new Vector2(bx, -84f), new Vector2(110f, 64f), "1.0x", () => SetTimeScale(1.0f)); bx += 124f;
            _juiceLabel = CreateButton("BtnJuice", topBar, new Vector2(bx, -84f), new Vector2(220f, 64f), "Mode: Full-Juice", ToggleFullJuice); bx += 230f;
            _themeLabel = CreateButton("BtnTheme", topBar, new Vector2(bx, -84f), new Vector2(230f, 64f), "Theme: Godot Flower", ToggleTheme); bx += 240f;
            CreateButton("BtnAnim", topBar, new Vector2(bx, -84f), new Vector2(190f, 64f), "Next Anim", CycleActiveSpineAnimation);

            // Bottom Control Dock (Category Tabs + Scrollable Trigger Grid)
            var bottomDock = CreatePanel("BottomDock", canvasGo.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(0f, 540f), new Color(0.06f, 0.08f, 0.13f, 0.90f));

            string[] tabLabels = { "Rope/Intro", "Spine (51)", "Shaders (17)", "Game VFX", "Finish/UI", "Audio/Hap" };
            CategoryTab[] tabValues = { CategoryTab.RopeAndIntro, CategoryTab.Spine, CategoryTab.Shaders, CategoryTab.GameplayVfx, CategoryTab.FinishAndUi, CategoryTab.AudioAndHaptic };
            float tabW = 172f;
            for (int i = 0; i < tabLabels.Length; i++)
            {
                var tabVal = tabValues[i];
                CreateButton("Tab_" + tabVal, bottomDock, new Vector2(16f + i * (tabW + 4f), -12f), new Vector2(tabW, 64f), tabLabels[i], () => SwitchTab(tabVal));
            }

            // ScrollRect for buttons
            var scrollGo = new GameObject("ScrollView", typeof(RectTransform), typeof(Image), typeof(Mask), typeof(ScrollRect));
            scrollGo.transform.SetParent(bottomDock, false);
            var scrollRt = scrollGo.GetComponent<RectTransform>();
            scrollRt.anchorMin = Vector2.zero;
            scrollRt.anchorMax = Vector2.one;
            scrollRt.offsetMin = new Vector2(16f, 16f);
            scrollRt.offsetMax = new Vector2(-16f, -88f);
            scrollGo.GetComponent<Image>().color = new Color(0.09f, 0.12f, 0.18f, 0.85f);

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(scrollGo.transform, false);
            _buttonListContent = contentGo.GetComponent<RectTransform>();
            _buttonListContent.anchorMin = new Vector2(0f, 1f);
            _buttonListContent.anchorMax = new Vector2(1f, 1f);
            _buttonListContent.pivot = new Vector2(0.5f, 1f);
            _buttonListContent.sizeDelta = new Vector2(0f, 400f);

            var grid = contentGo.GetComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(332f, 70f);
            grid.spacing = new Vector2(10f, 10f);
            grid.padding = new RectOffset(10, 10, 10, 10);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 3;

            var fitter = contentGo.GetComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var sr = scrollGo.GetComponent<ScrollRect>();
            sr.content = _buttonListContent;
            sr.horizontal = false;
            sr.vertical = true;
            sr.scrollSensitivity = 35f;
        }

        public void SwitchTab(CategoryTab tab)
        {
            _activeTab = tab;
            if (_buttonListContent == null) return;
            for (int i = _buttonListContent.childCount - 1; i >= 0; i--)
                Destroy(_buttonListContent.GetChild(i).gameObject);

            switch (tab)
            {
                case CategoryTab.RopeAndIntro:
                    AddGridButton("Reset 5-Col Rope", () => TriggerDemo("RopeDemo"));
                    AddGridButton("Rope Pull & Release", () => TriggerDemo("RopePull"));
                    AddGridButton("Rope Drop Impact", () => TriggerDemo("RopeDrop"));
                    AddGridButton("Intro: Fan (折扇)", () => TriggerDemo("Intro:Fan"));
                    AddGridButton("Intro: Tap (垂绳)", () => TriggerDemo("Intro:Tap"));
                    AddGridButton("Intro: Curtain (花帘)", () => TriggerDemo("Intro:Curtain"));
                    AddGridButton("Intro: Latch (扣阵)", () => TriggerDemo("Intro:Latch"));
                    AddGridButton("Intro: Fold (接力)", () => TriggerDemo("Intro:Fold"));
                    AddGridButton("Refill Inplace", () => TriggerDemo("RefillInplace"));
                    break;

                case CategoryTab.Spine:
                {
                    var reg = PolishMaterialRegistry.Instance;
                    var seen = new HashSet<SkeletonDataAsset>();
                    if (reg != null)
                    {
                        foreach (var e in reg.spineAssets)
                        {
                            if (e.skeletonData == null || !seen.Add(e.skeletonData)) continue;
                            string key = e.key;
                            string label = e.folder.Length > 18 ? e.folder.Substring(0, 18) : e.folder;
                            AddGridButton(label, () => TriggerDemo("Spine:" + key));
                        }
                    }
                    break;
                }

                case CategoryTab.Shaders:
                {
                    string[] shaderNames =
                    {
                        "HomeButtonSweep", "FlowerHintOutline", "FlowerGroupHalo", "SunlightRaysAndMelt",
                        "HexMaskReveal", "FinishRainbowSweep", "FinishRadiatedLight", "ConfettiFlip",
                        "BannerClothWave", "ProgressBling", "UndoGuideRipple", "DisabledGray",
                        "TutorialFocusMask", "LastPotColumnStream", "IceShatter"
                    };
                    foreach (string s in shaderNames)
                    {
                        string localS = s;
                        AddGridButton(localS, () => TriggerDemo("Shader:" + localS));
                    }
                    break;
                }

                case CategoryTab.GameplayVfx:
                    AddGridButton("Combo x6 Fullscreen", () => TriggerDemo("Vfx:ComboFullscreen"));
                    AddGridButton("SmartMove Spine", () => TriggerDemo("Vfx:SmartMove"));
                    AddGridButton("LongLink Trio", () => TriggerDemo("Vfx:LongLink"));
                    AddGridButton("Ice Shatter", () => TriggerDemo("Vfx:IceShatter"));
                    AddGridButton("Mystery Reveal", () => TriggerDemo("Vfx:MysteryReveal"));
                    AddGridButton("Wood Door Break", () => TriggerDemo("Vfx:WoodDoorBreak"));
                    AddGridButton("Sunlight + Melt", () => TriggerDemo("Vfx:SunlightMelt"));
                    AddGridButton("LastPot Stream", () => TriggerDemo("Vfx:LastPotStream"));
                    AddGridButton("Start Petals", () => TriggerDemo("Vfx:StartPetals"));
                    break;

                case CategoryTab.FinishAndUi:
                    AddGridButton("Finish Celebration", () => TriggerDemo("Vfx:FinishCelebration"));
                    AddGridButton("Home Sweep + Glow", () => TriggerDemo("Vfx:HomeSweepWave"));
                    AddGridButton("25-Piece Hex Reveal", () => TriggerDemo("Vfx:HexReveal"));
                    AddGridButton("Rank + EffectLike", () => TriggerDemo("Vfx:RankShowcase"));
                    AddGridButton("Special Chest", () => TriggerDemo("Vfx:SpecialChest"));
                    AddGridButton("Daily Checkin", () => TriggerDemo("Vfx:DailyCheckin"));
                    break;

                case CategoryTab.AudioAndHaptic:
                    AddGridButton("BGM 1", () => AudioService.Instance.PlayMusic("bgm1"));
                    AddGridButton("BGM 2 (Crossfade)", () => AudioService.Instance.PlayMusic("bgm2"));
                    AddGridButton("BGM Stop", () => AudioService.Instance.StopMusic());
                    AddGridButton("QOA: PerfectMatch", () => AudioService.Instance.PlaySfx("first_link_perfect_match"));
                    AddGridButton("QOA: FullBloom", () => AudioService.Instance.PlaySfx("first_link_full_bloom"));
                    AddGridButton("OGG: IQ Genius", () => AudioService.Instance.PlaySfx("iq_genius_feedback"));
                    AddGridButton("OGG: Chest Fly", () => AudioService.Instance.PlaySfx("special_challenge_chest_fly"));
                    AddGridButton("Combo SFX Lv1-8", () => AudioService.Instance.PlayComboSfx(UnityEngine.Random.Range(1, 9)));
                    AddGridButton("Haptic: Combo V2", () => { HapticService.Instance.Trigger(HapticEvent.ComboLegendary); SetStatus("Haptic Fired: ComboLegendary (" + HapticService.Instance.ActiveStyle + ")"); });
                    AddGridButton("Haptic: Pot Drop", () => { HapticService.Instance.Trigger(HapticEvent.FinishPotDrop); SetStatus("Haptic Fired: FinishPotDrop"); });
                    AddGridButton("Haptic: Stamp", () => { HapticService.Instance.Trigger(HapticEvent.DailyFirstWinStamp); SetStatus("Haptic Fired: DailyFirstWinStamp"); });
                    AddGridButton("AHAP: 38 Files Check", () => { var f = HapticService.ListAvailableAhapFiles(); SetStatus($"AHAP JSONs in StreamingAssets: {f.Length}"); });
                    break;
            }
        }

        private void AddGridButton(string label, Action onClick)
        {
            var go = new GameObject("Btn_" + label, typeof(RectTransform), typeof(Image), typeof(Button), typeof(CommonButtonMotion));
            go.transform.SetParent(_buttonListContent, false);
            var img = go.GetComponent<Image>();
            img.color = new Color(0.18f, 0.27f, 0.42f, 1f);

            var btn = go.GetComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());

            var txtGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtGo.transform.SetParent(go.transform, false);
            var trt = txtGo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(8f, 4f);
            trt.offsetMax = new Vector2(-8f, -4f);

            var tmp = txtGo.GetComponent<TextMeshProUGUI>();
            var reg = PolishMaterialRegistry.Instance;
            if (reg != null && reg.primaryFont != null) tmp.font = reg.primaryFont;
            tmp.text = label;
            tmp.fontSize = 24;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 16;
            tmp.fontSizeMax = 24;
        }

        private static RectTransform CreatePanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            go.GetComponent<Image>().color = color;
            return rt;
        }

        private static TMP_Text CreateLabel(string name, Transform parent, Vector2 topLeft, Vector2 size, string text, float fontSize, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = topLeft;
            rt.sizeDelta = size;
            var tmp = go.GetComponent<TextMeshProUGUI>();
            var reg = PolishMaterialRegistry.Instance;
            if (reg != null && reg.primaryFont != null) tmp.font = reg.primaryFont;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.alignment = align;
            tmp.color = Color.white;
            return tmp;
        }

        private static TMP_Text CreateButton(string name, Transform parent, Vector2 topLeft, Vector2 size, string label, Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(CommonButtonMotion));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = topLeft;
            rt.sizeDelta = size;
            go.GetComponent<Image>().color = new Color(0.22f, 0.34f, 0.52f, 1f);
            go.GetComponent<Button>().onClick.AddListener(() => onClick?.Invoke());

            var txtGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtGo.transform.SetParent(go.transform, false);
            var trt = txtGo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(4f, 2f);
            trt.offsetMax = new Vector2(-4f, -2f);
            var tmp = txtGo.GetComponent<TextMeshProUGUI>();
            var reg = PolishMaterialRegistry.Instance;
            if (reg != null && reg.primaryFont != null) tmp.font = reg.primaryFont;
            tmp.text = label;
            tmp.fontSize = 22;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            return tmp;
        }
    }
}
