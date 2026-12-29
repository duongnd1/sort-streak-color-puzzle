using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SortStreak.Polish
{
    /// <summary>
    /// Shared GPU ParticleSystem & Shader-driven VFX factory ported 1:1 from Godot:
    /// FireworkShow, ConfettiRain (3x3 ConfettiFlip shader), StartPetals, ComboClearBurst,
    /// MysteryReveal, WoodDoorBreak, IceShatter, SunlightMelt, LastPotStream, EmptyRopeSpiral, HexCellReveal.
    /// Used by both FxShowcase.unity and live ModernUGUI screens.
    /// </summary>
    public static class GodotVfxLibrary
    {
        private static readonly Color[] FireworkPalette =
        {
            new Color(1.00f, 0.36f, 0.48f, 1f),
            new Color(1.00f, 0.82f, 0.24f, 1f),
            new Color(0.32f, 0.88f, 1.00f, 1f),
            new Color(0.68f, 0.44f, 1.00f, 1f),
            new Color(0.36f, 0.96f, 0.56f, 1f),
            new Color(1.00f, 0.56f, 0.22f, 1f),
        };

        private static Texture2D _fallbackSoftCircle;

        private static Texture2D GetSoftCircleTexture()
        {
            if (_fallbackSoftCircle != null) return _fallbackSoftCircle;
            const int sz = 64;
            _fallbackSoftCircle = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { name = "VfxSoftCircle" };
            var px = new Color[sz * sz];
            float c = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c)) / c;
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a;
                    px[y * sz + x] = new Color(1f, 1f, 1f, a);
                }
            }
            _fallbackSoftCircle.SetPixels(px);
            _fallbackSoftCircle.Apply(false, true);
            return _fallbackSoftCircle;
        }

        private static Material CreateParticleMaterial(Texture2D tex, bool additive)
        {
            Shader sh = Shader.Find(additive ? "Legacy Shaders/Particles/Additive" : "Legacy Shaders/Particles/Alpha Blended");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            var mat = new Material(sh);
            mat.mainTexture = tex != null ? tex : GetSoftCircleTexture();
            return mat;
        }

        private static ParticleSystem CreateStoppedParticleSystem(GameObject go)
        {
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            return ps;
        }

        private static Texture2D LookupTexture(params string[] candidateKeys)
        {
            var reg = PolishMaterialRegistry.Instance;
            if (reg == null) return GetSoftCircleTexture();
            foreach (string k in candidateKeys)
            {
                var t = reg.GetTexture(k);
                if (t != null) return t;
            }
            return GetSoftCircleTexture();
        }

        /// <summary>
        /// 1:1 port of Godot confetti_rain.tscn using SortStreak/ConfettiFlip 3-axis orthographic flip shader.
        /// </summary>
        public static ParticleSystem SpawnConfettiRain(Transform parent, Vector3 localTopCenter, float widthWorld = 6.5f, int burstCount = 70, float duration = 3.2f, int sortingOrder = 90)
        {
            var go = new GameObject("Vfx_ConfettiRain");
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localTopCenter;

            var ps = CreateStoppedParticleSystem(go);
            var main = ps.main;
            main.duration = duration;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.42f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0.55f;
            main.maxParticles = burstCount * 2;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.stopAction = ParticleSystemStopAction.Destroy;

            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.34f, 0.46f), 0f),
                    new GradientColorKey(new Color(1f, 0.84f, 0.18f), 0.25f),
                    new GradientColorKey(new Color(0.26f, 0.86f, 1f), 0.5f),
                    new GradientColorKey(new Color(0.45f, 0.94f, 0.45f), 0.75f),
                    new GradientColorKey(new Color(0.85f, 0.45f, 1f), 1f)
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(grad) { mode = ParticleSystemGradientMode.RandomColor };

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[]
            {
                new ParticleSystem.Burst(0.0f, (short)(burstCount / 2)),
                new ParticleSystem.Burst(0.35f, (short)(burstCount / 2))
            });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(widthWorld, 0.4f, 0.1f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);
            vel.y = new ParticleSystem.MinMaxCurve(-1.2f, 0.4f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-3.5f, 3.5f);

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var alphaGrad = new Gradient();
            alphaGrad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(1f, 0.78f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = alphaGrad;

            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sortingOrder = sortingOrder;
            pr.renderMode = ParticleSystemRenderMode.Billboard;

            var reg = PolishMaterialRegistry.Instance;
            Shader flipShader = reg != null ? reg.GetShader("SortStreak/ConfettiFlip") : Shader.Find("SortStreak/ConfettiFlip");
            var confettiTex = LookupTexture("ef_point_002", "et_point_001", "et_point_000");

            if (flipShader != null)
            {
                var mat = new Material(flipShader);
                mat.mainTexture = confettiTex;
                mat.SetFloat("_HFrames", confettiTex != null && confettiTex.name.Contains("002") ? 3f : 1f);
                mat.SetFloat("_VFrames", confettiTex != null && confettiTex.name.Contains("002") ? 3f : 1f);
                mat.SetFloat("_FlipSpeedMin", 1.2f);
                mat.SetFloat("_FlipSpeedMax", 3.2f);
                pr.material = mat;

                // Provide UV (xy) + UV2 (zw) in TEXCOORD0, and Center (xyz) + StableRandom.x (w) in TEXCOORD1
                pr.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
                {
                    ParticleSystemVertexStream.Position,
                    ParticleSystemVertexStream.Color,
                    ParticleSystemVertexStream.UV,
                    ParticleSystemVertexStream.UV2,
                    ParticleSystemVertexStream.Center,
                    ParticleSystemVertexStream.StableRandomX
                });
            }
            else
            {
                pr.material = CreateParticleMaterial(confettiTex, false);
            }

            ps.Play();
            return ps;
        }

        /// <summary>
        /// 1:1 port of Godot firework_show.gd: radial burst + secondary glitter trail + warm flash glow.
        /// </summary>
        public static void SpawnFireworkBurst(Transform parent, Vector3 localPos, Color? tint = null, int sortingOrder = 92)
        {
            Color c = tint ?? FireworkPalette[UnityEngine.Random.Range(0, FireworkPalette.Length)];

            var go = new GameObject("Vfx_FireworkBurst");
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;

            var ps = CreateStoppedParticleSystem(go);
            var main = ps.main;
            main.duration = 1.6f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.35f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.4f, 5.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.30f);
            main.gravityModifier = 0.65f;
            main.startColor = new ParticleSystem.MinMaxGradient(c, Color.Lerp(c, Color.white, 0.55f));
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 38) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.08f;

            var limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.dampen = 0.14f;
            limit.limit = 1.2f;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(c, 0.3f), new GradientColorKey(c, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = g;

            var trails = ps.trails;
            trails.enabled = true;
            trails.lifetime = 0.18f;
            trails.widthOverTrail = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            trails.inheritParticleColor = true;

            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sortingOrder = sortingOrder;
            var starTex = LookupTexture("et_star_701", "et_star_003", "et_glow_005");
            pr.material = CreateParticleMaterial(starTex, true);
            pr.trailMaterial = CreateParticleMaterial(LookupTexture("et_trail_001", "et_glow_005"), true);

            ps.Play();
        }

        public static IEnumerator PlayFireworkShowRoutine(Transform parent, Vector3 centerLocal, float spreadX = 3.2f, float spreadY = 2.4f, int volleys = 5, int sortingOrder = 92)
        {
            for (int i = 0; i < volleys; i++)
            {
                if (parent == null) yield break;
                Vector3 pos = centerLocal + new Vector3(
                    UnityEngine.Random.Range(-spreadX * 0.5f, spreadX * 0.5f),
                    UnityEngine.Random.Range(-spreadY * 0.3f, spreadY * 0.6f),
                    0f);
                SpawnFireworkBurst(parent, pos, FireworkPalette[i % FireworkPalette.Length], sortingOrder);
                yield return new WaitForSeconds(0.26f);
            }
        }

        /// <summary>
        /// 1:1 port of Godot start_petals_fx: sweeping wind-blown blossom petals across the board on level start.
        /// </summary>
        public static ParticleSystem SpawnStartPetals(Transform parent, Vector3 localOrigin, float spanWidth = 7.5f, int count = 36, int sortingOrder = 85)
        {
            AudioService.Instance.PlaySfx("start_petals");
            var go = new GameObject("Vfx_StartPetals");
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localOrigin;

            var ps = CreateStoppedParticleSystem(go);
            var main = ps.main;
            main.duration = 2.6f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 4.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.52f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0.18f;
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[]
            {
                new ParticleSystem.Burst(0.0f, (short)(count / 2)),
                new ParticleSystem.Burst(0.18f, (short)(count / 2))
            });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(spanWidth, 1.2f, 0.1f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(1.4f, 3.2f);
            vel.y = new ParticleSystem.MinMaxCurve(-2.4f, -0.8f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.85f;
            noise.frequency = 0.7f;

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-4f, 4f);

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(1f, 0.72f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = g;

            var texSheet = ps.textureSheetAnimation;
            texSheet.enabled = true;
            texSheet.numTilesX = 3;
            texSheet.numTilesY = 3;
            texSheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            texSheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 1f);

            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sortingOrder = sortingOrder;
            var petalTex = LookupTexture("petal_pink_lilac_atlas", "petal_gold_atlas", "petal_mint_atlas");
            pr.material = CreateParticleMaterial(petalTex, false);

            ps.Play();
            return ps;
        }

        /// <summary>
        /// 1:1 port of Godot juice_combo_clear_fx.gd + complete_column_flower_fx.gd:
        /// Soft warm flash glow + swirling petals + crisp star sparkle burst at completed pot.
        /// </summary>
        public static ParticleSystem SpawnComboClearBurst(Transform parent, Vector3 localPos, Color flowerColor, int sortingOrder = 75)
        {
            var go = new GameObject("Vfx_ComboClearBurst");
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;

            // 1. Primary star sparkle burst with velocity drag & smooth fade
            var ps = CreateStoppedParticleSystem(go);
            var main = ps.main;
            main.duration = 0.85f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.36f, 0.68f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 4.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.36f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0.25f;
            Color brightTint = Color.Lerp(flowerColor, Color.white, 0.35f);
            main.startColor = new ParticleSystem.MinMaxGradient(flowerColor, Color.Lerp(flowerColor, Color.white, 0.72f));
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 20) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.22f;

            var limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.dampen = 0.16f;
            limit.limit = 0.65f;

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-5f, 5f);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1.05f, 1f, 0f));

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(brightTint, 0.35f), new GradientColorKey(flowerColor, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0.9f, 0.55f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = g;

            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sortingOrder = sortingOrder;
            pr.material = CreateParticleMaterial(LookupTexture("et_star_003", "et_shine_701", "et_glow_601"), true);

            // 2. Secondary petal scatter child emitter (matching CompleteColumnFlowerFx BURST_AMOUNT)
            var petalGo = new GameObject("PetalBurst");
            petalGo.transform.SetParent(go.transform, false);
            var pps = CreateStoppedParticleSystem(petalGo);
            var pmain = pps.main;
            pmain.duration = 0.75f;
            pmain.loop = false;
            pmain.startLifetime = new ParticleSystem.MinMaxCurve(0.42f, 0.72f);
            pmain.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.0f);
            pmain.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.42f);
            pmain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            pmain.gravityModifier = 0.45f;
            pmain.startColor = new ParticleSystem.MinMaxGradient(Color.Lerp(flowerColor, Color.white, 0.2f), Color.white);
            var pem = pps.emission;
            pem.rateOverTime = 0f;
            pem.SetBursts(new[] { new ParticleSystem.Burst(0.02f, 12) });
            var pshape = pps.shape;
            pshape.shapeType = ParticleSystemShapeType.Circle;
            pshape.radius = 0.25f;
            var prot = pps.rotationOverLifetime;
            prot.enabled = true;
            prot.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            var pcol = pps.colorOverLifetime;
            pcol.enabled = true;
            pcol.color = g;
            var ptex = pps.textureSheetAnimation;
            ptex.enabled = true;
            ptex.numTilesX = 3;
            ptex.numTilesY = 3;
            ptex.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            ptex.startFrame = new ParticleSystem.MinMaxCurve(0f, 1f);
            var ppr = petalGo.GetComponent<ParticleSystemRenderer>();
            ppr.sortingOrder = sortingOrder - 1;
            ppr.material = CreateParticleMaterial(LookupTexture("petal_pink_lilac_atlas", "petal_gold_atlas", "petal_mint_atlas"), false);

            // 3. Soft expanding glow flash ring matching Godot CompleteColumnFlowerFx
            var ringGo = new GameObject("FlashRing");
            ringGo.transform.SetParent(go.transform, false);
            var rps = CreateStoppedParticleSystem(ringGo);
            var rmain = rps.main;
            rmain.duration = 0.45f;
            rmain.loop = false;
            rmain.startLifetime = 0.36f;
            rmain.startSpeed = 0f;
            rmain.startSize = 1.65f;
            rmain.startColor = Color.Lerp(flowerColor, Color.white, 0.45f);
            var rem = rps.emission;
            rem.rateOverTime = 0f;
            rem.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
            var rsize = rps.sizeOverLifetime;
            rsize.enabled = true;
            rsize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.35f, 1f, 1.35f));
            var rcol = rps.colorOverLifetime;
            rcol.enabled = true;
            var rg = new Gradient();
            rg.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(flowerColor, 1f) },
                new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0.45f, 0.45f), new GradientAlphaKey(0f, 1f) });
            rcol.color = rg;
            var rpr = ringGo.GetComponent<ParticleSystemRenderer>();
            rpr.sortingOrder = sortingOrder - 2;
            rpr.material = CreateParticleMaterial(LookupTexture("ef_ring_001", "et_glow_601"), true);

            ps.Play();
            pps.Play();
            rps.Play();
            return ps;
        }

        /// <summary>
        /// 1:1 port of Godot juice_group_highlight_landing_particles.gd:
        /// Crisp pastel-gold star ring expanding softly on flower/fruit landing onto a target rope.
        /// </summary>
        public static ParticleSystem SpawnLandingSparkles(Transform parent, Vector3 localPos, Color tint, int sortingOrder = 72)
        {
            var go = new GameObject("Vfx_LandingSparkles");
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;

            var ps = CreateStoppedParticleSystem(go);
            var main = ps.main;
            main.duration = 0.45f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.38f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.85f, 1.95f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.11f, 0.22f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0.08f;
            Color softTint = Color.Lerp(tint, Color.white, 0.55f);
            main.startColor = new ParticleSystem.MinMaxGradient(softTint, new Color(1f, 0.97f, 0.78f, 1f));
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 10) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.28f;

            var limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.dampen = 0.22f;
            limit.limit = 0.35f;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(softTint, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.12f), new GradientAlphaKey(0.85f, 0.45f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = g;

            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sortingOrder = sortingOrder;
            pr.material = CreateParticleMaterial(LookupTexture("et_star_003", "et_shine_701", "et_glow_601"), true);

            ps.Play();
            return ps;
        }

        /// <summary>
        /// 1:1 port of Godot juice_mystery_reveal_effects.gd: expanding flash ring + star sparkles + real 5x4 shards_atlas burst.
        /// </summary>
        public static ParticleSystem SpawnMysteryReveal(Transform parent, Vector3 localPos, int sortingOrder = 78, bool iced = false)
        {
            AudioService.Instance.PlaySfx(iced ? "mystery_material_ice_reveal" : "mystery_material_reveal");
            var go = new GameObject("Vfx_MysteryReveal");
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;

            var ps = CreateStoppedParticleSystem(go);
            var main = ps.main;
            main.duration = 0.85f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.60f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.36f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.90f, 0.66f, 1f), new Color(1f, 0.94f, 0.56f));
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 14) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.16f;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var sg = new Gradient();
            sg.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.95f, 0.78f, 1f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = sg;

            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sortingOrder = sortingOrder;
            pr.material = CreateParticleMaterial(LookupTexture("et_shine_701", "et_star_701", "et_glow_602"), true);

            // 2. Real Godot 5x4 mystery shards burst (Sprites/juice_sort/mystery_material/shards_atlas)
            var shardGo = new GameObject("MysteryShards");
            shardGo.transform.SetParent(go.transform, false);
            var sps = CreateStoppedParticleSystem(shardGo);
            var smain = sps.main;
            smain.duration = 0.75f;
            smain.loop = false;
            smain.startLifetime = new ParticleSystem.MinMaxCurve(0.38f, 0.62f);
            smain.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 3.6f);
            smain.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.40f);
            smain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            smain.gravityModifier = 1.15f;
            var sem = sps.emission;
            sem.rateOverTime = 0f;
            sem.SetBursts(new[] { new ParticleSystem.Burst(0f, 10) });
            var sshape = sps.shape;
            sshape.shapeType = ParticleSystemShapeType.Circle;
            sshape.radius = 0.18f;
            var srot = sps.rotationOverLifetime;
            srot.enabled = true;
            srot.z = new ParticleSystem.MinMaxCurve(-7f, 7f);
            var stex = sps.textureSheetAnimation;
            stex.enabled = true;
            stex.numTilesX = 5;
            stex.numTilesY = 4;
            stex.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            stex.startFrame = new ParticleSystem.MinMaxCurve(0f, 1f);
            var scol = sps.colorOverLifetime;
            scol.enabled = true;
            scol.color = sg;
            var spr = shardGo.GetComponent<ParticleSystemRenderer>();
            spr.sortingOrder = sortingOrder + 1;
            spr.material = CreateParticleMaterial(LookupTexture("shards_atlas", "shards_01"), false);

            // 3. Expanding unwrap halo ring
            var ringGo = new GameObject("UnwrapRing");
            ringGo.transform.SetParent(go.transform, false);
            var rps = CreateStoppedParticleSystem(ringGo);
            var rmain = rps.main;
            rmain.duration = 0.42f;
            rmain.loop = false;
            rmain.startLifetime = 0.34f;
            rmain.startSpeed = 0f;
            rmain.startSize = 1.35f;
            rmain.startColor = new Color(1f, 0.92f, 0.64f, 0.9f);
            var rem = rps.emission;
            rem.rateOverTime = 0f;
            rem.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
            var rsize = rps.sizeOverLifetime;
            rsize.enabled = true;
            rsize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.3f, 1f, 1.35f));
            var rcol = rps.colorOverLifetime;
            rcol.enabled = true;
            rcol.color = sg;
            var rpr = ringGo.GetComponent<ParticleSystemRenderer>();
            rpr.sortingOrder = sortingOrder - 1;
            rpr.material = CreateParticleMaterial(LookupTexture("ef_ring_001", "et_glow_602"), true);

            ps.Play();
            sps.Play();
            rps.Play();
            return ps;
        }

        /// <summary>
        /// 1:1 port of Godot juice_ice_shatter_fx.gd + juice_frozen_shatter.gd:
        /// Spine ice_shatter ("shatter") + real ice_shard_silhouette falling shards + ice_crystal_glint additive glints.
        /// </summary>
        public static ParticleSystem SpawnIceShatter(Transform parent, Vector3 localPos, int sortingOrder = 78)
        {
            AudioService.Instance.PlaySfx("ice_shatter");
            HapticService.Instance.Trigger(HapticEvent.HexBreak);

            // Spawn ice_shatter Spine playing exact Godot "shatter" animation
            var spine = GodotSpineHelper.SpawnWorld("ice_shatter", parent, localPos, 0.72f, "shatter", false, sortingOrder + 2);
            if (spine != null && Application.isPlaying)
                UnityEngine.Object.Destroy(spine.gameObject, 1.35f);

            var go = new GameObject("Vfx_IceShatter");
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;

            // 1. Real Godot ice_shard_silhouette tumbling crystal shards (18 shards matching SHARD_COUNT)
            var ps = CreateStoppedParticleSystem(go);
            var main = ps.main;
            main.duration = 1.15f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.68f, 1.02f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 4.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.34f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 1.45f;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.68f, 0.92f, 1f, 0.95f), new Color(0.94f, 0.99f, 1f, 1f));
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0.05f, 18) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.24f;

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-9f, 9f);

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.74f, 0.94f, 1f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.58f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = g;

            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sortingOrder = sortingOrder;
            pr.material = CreateParticleMaterial(LookupTexture("ice_shard_silhouette", "et_star_003"), false);

            // 2. Real Godot ice_crystal_glint additive sparkle bursts (7 sparkles matching SPARKLE_COUNT)
            var glintGo = new GameObject("IceCrystalGlints");
            glintGo.transform.SetParent(go.transform, false);
            var gps = CreateStoppedParticleSystem(glintGo);
            var gmain = gps.main;
            gmain.duration = 0.85f;
            gmain.loop = false;
            gmain.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.55f);
            gmain.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.8f);
            gmain.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.44f);
            gmain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            gmain.startColor = new ParticleSystem.MinMaxGradient(Color.white, new Color(0.75f, 0.96f, 1f, 1f));
            var gem = gps.emission;
            gem.rateOverTime = 0f;
            gem.SetBursts(new[] { new ParticleSystem.Burst(0.03f, 7) });
            var gshape = gps.shape;
            gshape.shapeType = ParticleSystemShapeType.Circle;
            gshape.radius = 0.28f;
            var gsize = gps.sizeOverLifetime;
            gsize.enabled = true;
            gsize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1.1f, 1f, 0f));
            var gcol = gps.colorOverLifetime;
            gcol.enabled = true;
            gcol.color = g;
            var gpr = glintGo.GetComponent<ParticleSystemRenderer>();
            gpr.sortingOrder = sortingOrder + 1;
            gpr.material = CreateParticleMaterial(LookupTexture("ice_crystal_glint", "et_shine_701"), true);

            ps.Play();
            gps.Play();
            return ps;
        }

        /// <summary>
        /// 1:1 port of Godot wood_door_lock.gd shatter: plank splinters + dust puff + wood_break SFX.
        /// </summary>
        public static ParticleSystem SpawnWoodDoorBreak(Transform parent, Vector3 localPos, int sortingOrder = 78, bool playSfx = true)
        {
            if (playSfx)
            {
                AudioService.Instance.PlaySfx("wood_break");
                HapticService.Instance.Trigger(HapticEvent.HexBreak);
            }

            var go = new GameObject("Vfx_WoodDoorBreak");
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;

            var ps = CreateStoppedParticleSystem(go);
            var main = ps.main;
            main.duration = 1.1f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.95f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.0f, 4.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.20f, 0.42f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 1.6f;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.74f, 0.48f, 0.24f), new Color(0.56f, 0.34f, 0.16f));
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 20) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(0.6f, 0.6f, 0.1f);

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-9f, 9f);

            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sortingOrder = sortingOrder;
            pr.material = CreateParticleMaterial(LookupTexture("smoke_puff", "et_point_001"), false);
            ps.Play();
            return ps;
        }

        /// <summary>
        /// 1:1 port of Godot outer_loop_reveal hex cell unlock sparkles.
        /// </summary>
        public static ParticleSystem SpawnHexCellReveal(Transform parent, Vector3 localPos, int sortingOrder = 95)
        {
            AudioService.Instance.PlaySfx("outerloop_pieces_unlock");
            HapticService.Instance.Trigger(HapticEvent.HexBreak);

            var go = new GameObject("Vfx_HexReveal");
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;

            var ps = CreateStoppedParticleSystem(go);
            var main = ps.main;
            main.duration = 0.95f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.20f, 0.44f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.92f, 0.46f), new Color(1f, 0.72f, 0.92f));
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 20) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.25f;

            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sortingOrder = sortingOrder;
            pr.material = CreateParticleMaterial(LookupTexture("et_shine_701", "et_glow_601", "et_star_003"), true);
            ps.Play();
            return ps;
        }

        /// <summary>
        /// 1:1 port of Godot empty_rope_spiral_fx.gd + last_pot_column_stream upward light sweep.
        /// </summary>
        public static IEnumerator PlayColumnStreamSweep(Transform parent, Vector3 localCenter, float widthWorld, float heightWorld, Color tint, float duration = 0.72f, int sortingOrder = 80)
        {
            var reg = PolishMaterialRegistry.Instance;
            Shader sh = reg != null ? reg.GetShader("SortStreak/LastPotColumnStream") : Shader.Find("SortStreak/LastPotColumnStream");
            if (sh == null) yield break;

            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "Vfx_ColumnStream";
            UnityEngine.Object.Destroy(go.GetComponent<Collider>());
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localCenter;
            go.transform.localScale = new Vector3(widthWorld, heightWorld, 1f);

            var mr = go.GetComponent<MeshRenderer>();
            mr.sortingOrder = sortingOrder;
            var mat = new Material(sh);
            mat.mainTexture = LookupTexture("ef_beam_001", "et_trail_001", "et_glow_005");
            mat.SetColor("_Color", tint);
            mr.sharedMaterial = mat;

            float elapsed = 0f;
            while (elapsed < duration && go != null)
            {
                elapsed += Time.deltaTime;
                mat.SetFloat("_StreamProgress", Mathf.Clamp01(elapsed / duration));
                yield return null;
            }

            if (go != null) UnityEngine.Object.Destroy(go);
            UnityEngine.Object.Destroy(mat);
        }

        /// <summary>
        /// 1:1 port of Godot finish_dialog.gd side confetti cannons (Confetti + ConfettiRight, CONFETTI_SIDE_EMIT_DUR = 0.15s).
        /// Uses glossy confetti/star textures (zero flower petals on Fruit theme).
        /// </summary>
        public static void SpawnFinishSideConfetti(Transform parent, bool fromRight, Vector3 localOrigin, int count = 34, int sortingOrder = 111)
        {
            var go = new GameObject(fromRight ? "Vfx_FinishConfettiRight" : "Vfx_FinishConfettiLeft");
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localOrigin;

            var ps = CreateStoppedParticleSystem(go);
            var main = ps.main;
            main.duration = 2.4f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.20f, 0.36f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0.72f;
            main.stopAction = ParticleSystemStopAction.Destroy;

            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.36f, 0.44f), 0f),
                    new GradientColorKey(new Color(1f, 0.84f, 0.18f), 0.25f),
                    new GradientColorKey(new Color(0.28f, 0.88f, 0.48f), 0.5f),
                    new GradientColorKey(new Color(0.26f, 0.82f, 1f), 0.75f),
                    new GradientColorKey(new Color(0.92f, 0.45f, 1f), 1f)
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(grad) { mode = ParticleSystemGradientMode.RandomColor };

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[]
            {
                new ParticleSystem.Burst(0.0f, (short)(count / 2)),
                new ParticleSystem.Burst(0.08f, (short)(count - count / 2))
            });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(0.25f, 2.8f, 0.1f);

            float dir = fromRight ? -1f : 1f;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(dir * 2.2f, dir * 5.2f);
            vel.y = new ParticleSystem.MinMaxCurve(1.4f, 4.4f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            var limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.dampen = 0.12f;
            limit.limit = 1.6f;

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-5f, 5f);

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var ag = new Gradient();
            ag.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.72f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = ag;

            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sortingOrder = sortingOrder;
            var tex = LookupTexture("ef_point_002", "et_star_003", "et_point_001");
            var reg = PolishMaterialRegistry.Instance;
            Shader flipShader = reg != null ? reg.GetShader("SortStreak/ConfettiFlip") : Shader.Find("SortStreak/ConfettiFlip");
            if (flipShader != null)
            {
                var mat = new Material(flipShader);
                mat.mainTexture = tex;
                mat.SetFloat("_HFrames", tex != null && tex.name.Contains("002") ? 3f : 1f);
                mat.SetFloat("_VFrames", tex != null && tex.name.Contains("002") ? 3f : 1f);
                mat.SetFloat("_FlipSpeedMin", 1.5f);
                mat.SetFloat("_FlipSpeedMax", 3.6f);
                pr.material = mat;
                pr.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
                {
                    ParticleSystemVertexStream.Position,
                    ParticleSystemVertexStream.Color,
                    ParticleSystemVertexStream.UV,
                    ParticleSystemVertexStream.UV2,
                    ParticleSystemVertexStream.Center,
                    ParticleSystemVertexStream.StableRandomX
                });
            }
            else
            {
                pr.material = CreateParticleMaterial(tex, false);
            }

            ps.Play();
        }

        /// <summary>
        /// 1:1 port of Godot finish_card_burst.gd: crisp golden star burst radiating from a GameData card perimeter on badge impact.
        /// </summary>
        public static void SpawnFinishCardBurst(Transform parent, Vector3 localCenter, Color tint, int sortingOrder = 114)
        {
            var go = new GameObject("Vfx_FinishCardBurst");
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localCenter;

            var ps = CreateStoppedParticleSystem(go);
            var main = ps.main;
            main.duration = 0.85f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.62f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.28f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0.15f;
            main.startColor = new ParticleSystem.MinMaxGradient(tint, Color.white);
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 18) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.42f;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1.0f, 1f, 0f));

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(tint, 0.5f), new GradientColorKey(tint, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.10f), new GradientAlphaKey(0.85f, 0.60f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = g;

            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sortingOrder = sortingOrder;
            pr.material = CreateParticleMaterial(LookupTexture("et_star_003", "ef_shine_001", "et_glow_601"), true);

            ps.Play();
        }
    }
}
