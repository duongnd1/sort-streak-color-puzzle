using UnityEngine;

namespace SortStreak
{
    /// <summary>
    /// Zero-GC 60/120 FPS VFX & Celebration Engine for Fruit Swipe theme:
    /// - 3D Combo Praise Banners (Nice! -> Great! -> Amazing! -> Excellent! -> Incredible! -> Legendary! -> Unstoppable!)
    /// - Smart Move! / Perfect Match! chain banners
    /// - Full-screen physics Confetti & 3D Star/Sparkle bursts (matching Combo_confetti5.png)
    /// - Local ice-shatter, mystery-unwrap & basket-harvest starburst rings.
    /// </summary>
    public sealed class VfxSystem
    {
        private const int MaxParticles = 84;
        private const int MaxRings = 8;

        private struct Particle
        {
            public bool Active;
            public Vector2 Pos;
            public Vector2 Vel;
            public float Gravity;
            public float Size;
            public float BornAt;
            public float Lifetime;
            public int SpriteIdx;
            public float Phase;
            public Color Tint;
        }

        private struct RingBurst
        {
            public bool Active;
            public Vector2 Center;
            public float BornAt;
            public float Duration;
            public float StartRadius;
            public float EndRadius;
            public Color Tint;
        }

        private readonly Particle[] particles = new Particle[MaxParticles];
        private readonly RingBurst[] rings = new RingBurst[MaxRings];
        private int particleCursor;
        private int ringCursor;

        private int activeBannerIdx = -1;
        private float bannerBornAt = -99f;
        private float bannerDuration = 1.15f;
        private Vector2 bannerCenter;
        private float bannerWidth;
        private float lastStepAt;
        private uint rngState = 0x9E3779B9u;

        private float NextRand01()
        {
            rngState ^= rngState << 13;
            rngState ^= rngState >> 17;
            rngState ^= rngState << 5;
            return (rngState & 0x00FFFFFFu) / 16777215f;
        }

        private float NextRange(float min, float max)
        {
            return min + (max - min) * NextRand01();
        }

        public bool IsAnimating
        {
            get
            {
                float now = Time.unscaledTime;
                if (activeBannerIdx >= 0 && now - bannerBornAt < bannerDuration)
                    return true;
                for (int i = 0; i < MaxParticles; i++)
                    if (particles[i].Active) return true;
                for (int i = 0; i < MaxRings; i++)
                    if (rings[i].Active) return true;
                return false;
            }
        }

        public void Clear()
        {
            activeBannerIdx = -1;
            for (int i = 0; i < MaxParticles; i++) particles[i].Active = false;
            for (int i = 0; i < MaxRings; i++) rings[i].Active = false;
        }

        /// <summary>
        /// Triggers a 3D Praise Banner:
        /// 0=Nice, 1=Great, 2=Amazing, 3=Excellent, 4=Incredible, 5=Legendary, 6=Unstoppable, 7=Smart Move, 8=Perfect Match
        /// </summary>
        public void TriggerPraiseBanner(int bannerIdx, Vector2 center, float canvasW, bool fullConfetti)
        {
            activeBannerIdx = Mathf.Clamp(bannerIdx, 0, 8);
            bannerBornAt = Time.unscaledTime;
            bannerDuration = bannerIdx >= 4 ? 0.84f : 0.72f;
            bannerCenter = center;
            bannerWidth = Mathf.Min(186f, canvasW * 0.44f);
            AdaptiveFrameRate.Wake(bannerDuration + 0.4f);

            if (fullConfetti)
            {
                int count = Mathf.Clamp(18 + bannerIdx * 4, 18, 42);
                SpawnConfettiShower(canvasW, center.y, count);
            }
            else
            {
                SpawnLocalBurst(center, 16, Color.white, true);
            }
        }

        public void SpawnConfettiShower(float canvasW, float focusY, int count)
        {
            float now = Time.unscaledTime;
            for (int i = 0; i < count; i++)
            {
                ref Particle p = ref particles[particleCursor];
                particleCursor = (particleCursor + 1) % MaxParticles;

                bool fromSide = (i % 3) != 0;
                if (fromSide)
                {
                    bool leftSide = (i & 1) == 0;
                    p.Pos = new Vector2(leftSide ? NextRange(6f, 44f) : canvasW - NextRange(6f, 44f),
                        focusY + NextRange(-40f, 80f));
                    p.Vel = new Vector2(leftSide ? NextRange(75f, 235f) : -NextRange(75f, 235f),
                        NextRange(-310f, -135f));
                }
                else
                {
                    p.Pos = new Vector2(NextRange(24f, canvasW - 24f), NextRange(-24f, 65f));
                    p.Vel = new Vector2(NextRange(-75f, 75f), NextRange(35f, 155f));
                }

                p.Active = true;
                p.Gravity = NextRange(260f, 410f);
                p.Size = NextRange(14f, 26f);
                p.BornAt = now;
                p.Lifetime = NextRange(1.05f, 1.75f);
                p.SpriteIdx = i % 6;
                p.Phase = NextRange(0f, 6.28f);
                p.Tint = Color.white;
            }
            AdaptiveFrameRate.Wake(1.8f);
        }

        public void SpawnLocalBurst(Vector2 center, int count, Color tint, bool useStars = false)
        {
            float now = Time.unscaledTime;
            for (int i = 0; i < count; i++)
            {
                ref Particle p = ref particles[particleCursor];
                particleCursor = (particleCursor + 1) % MaxParticles;

                float ang = (i / (float)Mathf.Max(1, count)) * Mathf.PI * 2f + NextRange(-0.25f, 0.25f);
                float spd = NextRange(65f, 185f);
                p.Active = true;
                p.Pos = center;
                p.Vel = new Vector2(Mathf.Cos(ang) * spd, Mathf.Sin(ang) * spd - 45f);
                p.Gravity = 310f;
                p.Size = NextRange(12f, 22f);
                p.BornAt = now;
                p.Lifetime = NextRange(0.45f, 0.82f);
                p.SpriteIdx = useStars ? (4 + (i & 1)) : (i % 6);
                p.Phase = NextRange(0f, 6.28f);
                p.Tint = tint;
            }

            ref RingBurst r = ref rings[ringCursor];
            ringCursor = (ringCursor + 1) % MaxRings;
            r.Active = true;
            r.Center = center;
            r.BornAt = now;
            r.Duration = 0.38f;
            r.StartRadius = 14f;
            r.EndRadius = 62f;
            r.Tint = tint;
            AdaptiveFrameRate.Wake(0.9f);
        }

        public void Step()
        {
            float now = Time.unscaledTime;
            float dt = Mathf.Clamp(now - lastStepAt, 0f, 0.05f);
            lastStepAt = now;
            if (dt <= 0.00001f) return;

            for (int i = 0; i < MaxParticles; i++)
            {
                if (!particles[i].Active) continue;
                float age = now - particles[i].BornAt;
                if (age >= particles[i].Lifetime)
                {
                    particles[i].Active = false;
                    continue;
                }
                particles[i].Vel.y += particles[i].Gravity * dt;
                particles[i].Vel.x *= (1f - 1.15f * dt);
                particles[i].Pos += particles[i].Vel * dt;
                particles[i].Pos.x += Mathf.Sin(age * 7.5f + particles[i].Phase) * 22f * dt;
            }

            for (int i = 0; i < MaxRings; i++)
            {
                if (rings[i].Active && now - rings[i].BornAt >= rings[i].Duration)
                    rings[i].Active = false;
            }
        }

        public void Draw(Texture2D[] particleSprites, Texture2D[] bannerSprites, Texture2D ringTex)
        {
            float now = Time.unscaledTime;
            Color prev = GUI.color;

            // 1. Expanding Starburst Rings
            if (ringTex != null)
            {
                for (int i = 0; i < MaxRings; i++)
                {
                    if (!rings[i].Active) continue;
                    float t = Mathf.Clamp01((now - rings[i].BornAt) / rings[i].Duration);
                    float ease = 1f - (1f - t) * (1f - t);
                    float rad = Mathf.Lerp(rings[i].StartRadius, rings[i].EndRadius, ease);
                    Color c = rings[i].Tint;
                    c.a = (1f - t) * 0.88f;
                    GUI.color = c;
                    GUI.DrawTexture(new Rect(rings[i].Center.x - rad, rings[i].Center.y - rad, rad * 2f, rad * 2f),
                        ringTex, ScaleMode.ScaleToFit, true);
                }
            }

            // 2. Confetti, Stars & Sparkle Particles (3D tumble simulated via horizontal scale flutter!)
            if (particleSprites != null && particleSprites.Length > 0)
            {
                for (int i = 0; i < MaxParticles; i++)
                {
                    if (!particles[i].Active) continue;
                    ref Particle p = ref particles[i];
                    Texture2D tex = particleSprites[p.SpriteIdx % particleSprites.Length];
                    if (tex == null) continue;

                    float age = now - p.BornAt;
                    float life01 = Mathf.Clamp01(age / p.Lifetime);
                    float alpha = life01 < 0.72f ? 1f : (1f - (life01 - 0.72f) / 0.28f);
                    float flutterW = p.SpriteIdx < 4
                        ? Mathf.Lerp(0.42f, 1f, Mathf.Abs(Mathf.Cos(age * 9.5f + p.Phase)))
                        : (1f + 0.15f * Mathf.Sin(age * 8f + p.Phase));

                    float w = p.Size * flutterW;
                    float h = p.Size;
                    Color c = p.Tint;
                    c.a *= alpha;
                    GUI.color = c;
                    GUI.DrawTexture(new Rect(p.Pos.x - w * 0.5f, p.Pos.y - h * 0.5f, w, h),
                        tex, ScaleMode.StretchToFill, true);
                }
            }

            // 3. Elastic 3D Praise Banner ("NICE!", "GREAT!", "AMAZING!", "UNSTOPPABLE!", "SMART MOVE!", "PERFECT MATCH!")
            if (activeBannerIdx >= 0 && bannerSprites != null && activeBannerIdx < bannerSprites.Length)
            {
                float age = now - bannerBornAt;
                if (age < bannerDuration)
                {
                    Texture2D bTex = bannerSprites[activeBannerIdx];
                    if (bTex != null)
                    {
                        float t = age / bannerDuration;
                        float scale;
                        if (t < 0.16f)
                        {
                            float p = t / 0.16f;
                            scale = Mathf.Lerp(0.25f, 1.14f, 1f - (1f - p) * (1f - p));
                        }
                        else if (t < 0.28f)
                        {
                            scale = Mathf.Lerp(1.14f, 1.0f, (t - 0.16f) / 0.12f);
                        }
                        else
                        {
                            scale = 1.0f + 0.03f * Mathf.Sin((t - 0.28f) * 10f);
                        }

                        float alpha = t < 0.76f ? 1f : Mathf.Clamp01(1f - (t - 0.76f) / 0.24f);
                        float liftY = t > 0.72f ? -12f * ((t - 0.72f) / 0.28f) : 0f;

                        float baseW = bannerWidth;
                        float baseH = baseW * ((float)bTex.height / Mathf.Max(1, bTex.width));
                        float dw = baseW * scale;
                        float dh = baseH * scale;
                        // Subtle dark backdrop halo behind praise banner so it pops vividly over fruits & ribbons!
                        if (ringTex != null)
                        {
                            GUI.color = new Color(1f, 0.96f, 0.80f, alpha * 0.72f);
                            GUI.DrawTexture(new Rect(bannerCenter.x - dw * 0.56f, bannerCenter.y - dw * 0.34f + liftY, dw * 1.12f, dw * 0.68f),
                                ringTex, ScaleMode.ScaleToFit, true);
                        }
                        GUI.color = new Color(1f, 1f, 1f, alpha);
                        GUI.DrawTexture(new Rect(bannerCenter.x - dw * 0.5f, bannerCenter.y - dh * 0.5f + liftY, dw, dh),
                            bTex, ScaleMode.ScaleToFit, true);
                    }
                }
                else
                {
                    activeBannerIdx = -1;
                }
            }

            GUI.color = prev;
        }
    }
}
