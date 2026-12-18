using UnityEngine;

namespace SortStreak.Polish
{
    /// <summary>
    /// 1:1 port of Godot juice_refill_inplace_motion.gd:
    /// Pot drop + squash-rebound (1.2x0.8 -> 0.97x1.05 -> 1x1), rope drop + recoil + settling sway,
    /// and flower pop-in (0.3 -> 1.07 -> 1.0) with vertical lift.
    /// </summary>
    public sealed class GodotRefillInplaceMotion
    {
        public const float IntroDuration = 0.95f;
        public const float SwayDuration = 1.3f;
        public const float TotalDuration = IntroDuration + SwayDuration;
        public const float SwayTimeRatio = 0.8f;
        public const float PotLandMs = 142f;
        public const float PotReboundExtraDuration = 0.2f;
        public const float PotDropHeightRatio = 0.66f;
        public const float RopeStartMs = PotLandMs + 24f;
        public const float FlowerOpenMs = 203f;
        public const float RopeRecoilMs = 77f;
        public const float RopeRevealLean = 0.18f;
        public const float FlowerStartScale = 0.3f;
        public const float FlowerPeakScale = 1.07f;
        public const float FlowerPeakPhase = 0.65f;
        public const float FlowerRise = 10f;
        public const float SwayMaxOffset = 28f;
        public const float SwayPitchRatio = 0.16f;

        public float Time { get; set; }
        public float Pitch { get; }
        public bool Locked { get; }
        public Vector2 TipDepth { get; }
        public float RopeEndMs { get; }
        public float SwayStartTime { get; }
        public float Duration { get; }
        public float[] Hits { get; }

        private readonly float _clockScale;
        private float _swaySampleTime = -1f;
        private Vector2 _swaySamples;

        public GodotRefillInplaceMotion(float columnPitch, float[] depths, bool isLocked, Vector2 visibleTipDepth)
        {
            Pitch = columnPitch;
            Locked = isLocked;
            TipDepth = visibleTipDepth;
            int n = depths != null ? depths.Length : 0;
            RopeEndMs = RopeStartMs + (n > 0 ? (208f + Mathf.Max(0, n - 1) * 110f * 0.46f) : 174f);

            float last = Mathf.Max(PotLandMs + 102f, RopeEndMs + 82f);
            Hits = new float[n];
            for (int i = 0; i < n; i++)
            {
                float travel = Phase(depths[i], TipDepth.x, TipDepth.y);
                float crossing = 0.5f - Mathf.Sin(Mathf.Asin(Mathf.Clamp(1f - 2f * travel, -1f, 1f)) / 3f);
                float hit = Locked ? (PotLandMs + 35f) : Mathf.Lerp(RopeStartMs, RopeEndMs, crossing);
                Hits[i] = hit;
                last = Mathf.Max(last, hit + FlowerOpenMs + 19f);
            }

            _clockScale = (last + 18f) / (IntroDuration * 1000f);
            SwayStartTime = RopeStartMs / (1000f * _clockScale);
            Duration = SwayStartTime + (TotalDuration - SwayStartTime) * SwayTimeRatio;
        }

        public bool IsFinished => Time >= Duration;
        public float ClockMs() => Mathf.Min(Time, IntroDuration) * 1000f * _clockScale;

        private static float Phase(float sample, float start, float finish)
            => Mathf.Clamp01((sample - start) / Mathf.Max(0.001f, finish - start));

        private static float SmoothPhase(float sample, float start, float finish)
        {
            float p = Phase(sample, start, finish);
            return p * p * (3f - 2f * p);
        }

        private static float SmootherPhase(float sample, float start, float finish)
        {
            float p = Phase(sample, start, finish);
            return p * p * p * (p * (p * 6f - 15f) + 10f);
        }

        private static float RestPulse(float p)
        {
            float s = Mathf.Sin(Mathf.PI * Mathf.Clamp01(p));
            return s * s;
        }

        private void SampleSettlingSway()
        {
            if (Mathf.Approximately(_swaySampleTime, Time)) return;
            _swaySampleTime = Time;
            _swaySamples = Vector2.zero;
            if (Locked || Hits.Length == 0 || Time <= SwayStartTime || Time >= Duration) return;

            float progress = Phase(Time, SwayStartTime, Duration);
            float env = SmootherPhase(progress, 0f, 0.18f) * SmootherPhase(1f - progress, 0f, 0.45f);
            float decay = Mathf.Lerp(1f, 0.55f, SmoothPhase(progress, 0.25f, 0.75f));
            float amp = Mathf.Min(SwayMaxOffset, Pitch * SwayPitchRatio) * env * decay;
            float ang = Mathf.PI * 2f * progress;
            _swaySamples = new Vector2(Mathf.Sin(ang), Mathf.Cos(ang)) * amp;
        }

        public float RopeBend(float tail, float depth, float length)
        {
            SampleSettlingSway();
            float p = Mathf.Clamp01(depth / Mathf.Max(length, 0.001f));
            float inv = 1f - p;
            float denom = Mathf.Max(0.0001f, p * p + inv * inv);
            float sway = (_swaySamples.x * (1f - 2f * p) - _swaySamples.y * 2f * p * inv) / denom;
            float tipBend = tail * length * (RopeRevealLean * p + (1f - RopeRevealLean) * p * p);
            return tipBend + length * SmoothPhase(p, 0f, 0.5f) * sway;
        }

        public Vector2 PotScale()
        {
            float landTime = PotLandMs / (1000f * _clockScale);
            float dur = 103f / (1000f * _clockScale) + PotReboundExtraDuration;
            float age = (Time - landTime) * 103f / dur;
            var compressed = new Vector2(1.2f, 0.8f);
            var rebound = new Vector2(0.97f, 1.05f);
            if (age <= 33f) return Vector2.Lerp(Vector2.one, compressed, SmoothPhase(age, 0f, 33f));
            if (age <= 70f) return Vector2.Lerp(compressed, rebound, SmoothPhase(age, 33f, 70f));
            return Vector2.Lerp(rebound, Vector2.one, SmoothPhase(age, 70f, 103f));
        }

        /// <summary>Returns (offsetX, offsetY_GodotDown, scaleY, alpha).</summary>
        public Vector4 PotPose()
        {
            float age = ClockMs() - PotLandMs;
            float touch = Phase(age, -132f, 0f);
            return new Vector4(
                Pitch * 0.018f * (1f - SmoothPhase(age, -105f, -10f)),
                -Pitch * PotDropHeightRatio * (1f - touch * touch),
                PotScale().y,
                SmoothPhase(age, -132f, -99f));
        }

        /// <summary>Returns (0, length, tailBend, alpha).</summary>
        public Vector4 RopePose()
        {
            if (Locked)
                return new Vector4(0f, 1f, 0f, SmoothPhase(ClockMs(), PotLandMs + 28f, PotLandMs + 120f));
            float sample = ClockMs();
            float length = SmoothPhase(sample, RopeStartMs, RopeEndMs);
            float fall = RestPulse(Phase(sample, RopeStartMs, RopeEndMs));
            float recoil = RestPulse(Phase(sample, RopeEndMs, RopeEndMs + RopeRecoilMs));
            return new Vector4(0f, length, Pitch * 0.09f * (0.78f * fall - 0.21f * recoil), SmoothPhase(sample, RopeStartMs, RopeStartMs + 30f));
        }

        /// <summary>Returns (scaleX, scaleY, offsetY_GodotDown, alpha).</summary>
        public Vector4 FlowerPose(int index)
        {
            if (Locked)
                return new Vector4(1f, 1f, 0f, SmoothPhase(ClockMs(), PotLandMs + 28f, PotLandMs + 120f));
            if (index < 0 || index >= Hits.Length)
                return new Vector4(1f, 1f, 0f, 1f);

            float age = ClockMs() - Hits[index];
            float progress = Phase(age, 0f, FlowerOpenMs);
            float scale;
            if (progress <= FlowerPeakPhase)
            {
                float grow = 1f - Mathf.Pow(1f - progress / FlowerPeakPhase, 3f);
                scale = Mathf.Lerp(FlowerStartScale, FlowerPeakScale, grow);
            }
            else
            {
                scale = Mathf.Lerp(FlowerPeakScale, 1f, SmoothPhase(progress, FlowerPeakPhase, 1f));
            }
            float offsetY = -FlowerRise * Mathf.Pow(1f - progress, 3f);
            float alpha = age >= 0f ? (0.7f + 0.3f * SmoothPhase(age, 0f, 24f)) : 0f;
            return new Vector4(scale, scale, offsetY, alpha);
        }
    }
}
