using System;
using System.Collections.Generic;
using UnityEngine;

namespace SortStreak.Polish
{
    public enum IntroChoreographyStyle
    {
        Fan,     // 折扇开园 (Normal)
        Tap,     // 垂绳点花 (Normal)
        Curtain, // 压放花帘 (Hard)
        Latch,   // 左右扣阵 (Normal)
        Fold     // 同色接力 (Hard)
    }

    /// <summary>
    /// 1:1 port of Godot juice_intro_motion.gd covering all 5 intro styles:
    /// Fan, Tap, Curtain, Latch, Fold — exact timings, springs, wing fan tilts, and flower pop-ins.
    /// </summary>
    public sealed class GodotIntroMotion
    {
        public struct StyleParams
        {
            public float DurationMs;
            public float PotGapMs;
            public float RopeDelayMs;
            public float SwayPct;
            public float FlowerGapMs;
            public float TurnDeg;
        }

        public struct LatchLane
        {
            public float Side;
            public float StartMs;
            public float ArriveMs;
            public float Dx;
        }

        private sealed class ColumnState
        {
            public float Side;
            public float LandMs;
            public float StartMs;
            public float ReleaseMs;
            public float EndMs;
            public float OpenMs;
            public bool Locked;
            public int Rank;
            public float Wing;
            public float FanInMs;
            public Vector2 RopeTipDepth;
            public LatchLane Latch;
            public float CurtainFallMs;
            public float[] Hits = Array.Empty<float>();
        }

        private const float RopeRevealLean = 0.18f;
        private const float FanAxisLandMs = 156f;
        private const float FanAxisLift = 0.66f;
        private const float FanAxisSpread = 0.24f;
        private const float FanAxisFadeEnd = 0.24f;
        private const float FanAxisArcStart = 0.2f;
        private const float FanAxisFallMs = 140f;
        private const float FanFirstWingInMs = 120f;
        private const float FanWingFadeMs = 48f;
        private const float FanWingRevealStaggerMaxMs = 26f;
        private const float FanWingFormMs = FanFirstWingInMs + FanWingRevealStaggerMaxMs + FanWingFadeMs;
        private const float FanFirstWingLandMs = 284f;
        private const float FanWingDropLeadMs = 128f;
        private const float FanOuterLift = 0.88f;
        private const float FanOuterSpread = 0.14f;
        private const float FanOuterTilt = Mathf.PI * 22f / 180f;

        private const float CurtainReferenceDurationMs = 1000f;
        private const float CurtainPotLift = 0.53f;
        private const float CurtainLeadPotLift = 0.63f;
        private const float CurtainPotFadeMs = 108f;
        private const float CurtainPotInMs = 10f;
        private const float CurtainLeadFallMs = 240f;
        private const float CurtainFillFallMs = 220f;
        private const float CurtainFillLiftRefMs = 280f;
        private const float CurtainMinFallMs = 148f;
        private const float CurtainFirstLandMs = CurtainPotInMs + CurtainPotFadeMs + CurtainLeadFallMs;

        private const float ColorPotLandMs = 150f;
        private const float ColorPotLift = 0.56f;
        private const float ColorPotSettleMs = 58f;
        private const float ColorLockedFadeMs = 70f;
        private const float ColorRopeSettleMs = 32f;
        private const float ColorRopeLengthDelayMs = 16f;
        private const float ColorRopeStaggerMs = 42f;
        private static readonly float[] ColorRopeStagger = { 0f, 0.6f, 0.4f, 0.31f, 1.0f, 0.69f, 0.47f };
        private const float ColorFlowerOpenMs = 152f;
        private const float RopeRecoilMs = 77f;

        private const float LatchWindDamp = 3.8475f;
        private const float LatchWindFreq = 7.635394145f;
        private static readonly Vector2 LatchWindDrive = new Vector2(0.013797849f, 0.005275053f);
        private static readonly Vector2 LatchWindDecay = new Vector2(-0.013797849f, -0.009123208f);
        private static readonly Vector2 LatchWindFree = new Vector2(-0.014051673f, -0.008878068f);
        private const float LatchWindSettleMs = 162f;

        public IntroChoreographyStyle Style { get; }
        public float Duration { get; private set; }
        public float Time { get; set; }
        public float Pitch { get; private set; }

        private readonly StyleParams _settings;
        private readonly float _sway;
        private readonly float _turn;
        private float _clockScale = 1f;
        private float _lastEnd;
        private Vector2 _fanWingLand;
        private readonly Dictionary<int, ColumnState> _columns = new Dictionary<int, ColumnState>();

        public static StyleParams DefaultParams(IntroChoreographyStyle style)
        {
            switch (style)
            {
                case IntroChoreographyStyle.Fan:
                    return new StyleParams { DurationMs = 950, PotGapMs = 63, RopeDelayMs = 24, SwayPct = 9, FlowerGapMs = 110, TurnDeg = 19 };
                case IntroChoreographyStyle.Tap:
                    return new StyleParams { DurationMs = 950, PotGapMs = 62, RopeDelayMs = 24, SwayPct = 9, FlowerGapMs = 110, TurnDeg = 8 };
                case IntroChoreographyStyle.Curtain:
                    return new StyleParams { DurationMs = 800, PotGapMs = 57, RopeDelayMs = 48, SwayPct = 9, FlowerGapMs = 56, TurnDeg = 10 };
                case IntroChoreographyStyle.Latch:
                    return new StyleParams { DurationMs = 920, PotGapMs = 30, RopeDelayMs = 48, SwayPct = 10, FlowerGapMs = 35, TurnDeg = 18 };
                case IntroChoreographyStyle.Fold:
                    return new StyleParams { DurationMs = 1050, PotGapMs = 20, RopeDelayMs = 0, SwayPct = 6, FlowerGapMs = 100, TurnDeg = 0 };
                default:
                    return DefaultParams(IntroChoreographyStyle.Fan);
            }
        }

        public GodotIntroMotion(IntroChoreographyStyle style, float columnPitch, StyleParams? custom = null)
        {
            Style = style;
            _settings = custom ?? DefaultParams(style);
            Duration = _settings.DurationMs * 0.001f;
            Pitch = columnPitch;
            _sway = _settings.SwayPct * 0.01f;
            _turn = _settings.TurnDeg * Mathf.Deg2Rad;
        }

        public bool IsFinished => Time >= Duration;

        public float ClockMs() => Time * 1000f * _clockScale;

        public static float Phase(float t, float start, float finish)
        {
            float denom = Mathf.Max(0.001f, finish - start);
            return Mathf.Clamp01((t - start) / denom);
        }

        public static float SmoothPhase(float t, float start, float finish)
        {
            float u = Phase(t, start, finish);
            return u * u * (3f - 2f * u);
        }

        private static float RestPulse(float u)
        {
            float s = Mathf.Sin(Mathf.PI * Mathf.Clamp01(u));
            return s * s;
        }

        private static float TipContactMs(float depth, Vector2 limits, float start, float finish)
        {
            float travel = Phase(depth, limits.x, limits.y);
            float crossing = 0.5f - Mathf.Sin(Mathf.Asin(Mathf.Clamp(1f - 2f * travel, -1f, 1f)) / 3f);
            return Mathf.Lerp(start, finish, crossing);
        }

        public LatchLane[] ComputeLatchLanes(float[] centers, float boardWidth)
        {
            int count = centers.Length;
            float middle = boardWidth * 0.5f;
            int centerCol = -1;
            if (count > 2 && centers[0] < middle && centers[count - 1] > middle)
            {
                float bestDist = Pitch * 0.35f;
                for (int i = 1; i < count - 1; i++)
                {
                    float d = Mathf.Abs(centers[i] - middle);
                    if (d < bestDist) { centerCol = i; bestDist = d; }
                }
            }

            var left = new List<int>();
            var right = new List<int>();
            for (int i = 0; i < count; i++)
            {
                if (i == centerCol) continue;
                if (count > 1 && centers[i] < middle) left.Insert(0, i);
                else right.Add(i);
            }
            if (centerCol >= 0)
            {
                if (left.Count <= right.Count) left.Insert(0, centerCol);
                else right.Insert(0, centerCol);
            }

            var lanes = new LatchLane[count];
            float rightArrival = left.Count > 0 ? 356f : 270f;
            float followGap = Mathf.Clamp(_settings.PotGapMs * 0.52f, 8f, 25f);

            for (int g = 0; g < 2; g++)
            {
                float dir = g == 0 ? -1f : 1f;
                var group = g == 0 ? left : right;
                if (group.Count == 0) continue;
                bool delayed = dir > 0f && left.Count > 0;
                float lead = centers[group[0]];
                float dx = dir < 0f ? (-lead - Pitch * 0.52f) : (boardWidth - lead + Pitch * 0.52f);
                float start = delayed ? 132f : 34f;
                float arrive = delayed ? rightArrival : 270f;
                for (int ring = 0; ring < group.Count; ring++)
                {
                    float trailing = ring * followGap;
                    lanes[group[ring]] = new LatchLane
                    {
                        Side = dir,
                        StartMs = start + trailing,
                        ArriveMs = arrive + trailing,
                        Dx = dx
                    };
                }
            }
            return lanes;
        }

        public void AddColumn(int ci, int index, int count, float[] depths, bool locked, Vector2 ropeTipDepth, LatchLane latch, float ropeSpan)
        {
            float lane = index - (count - 1) * 0.5f;
            float side = lane < 0f ? -1f : 1f;
            int centerRank = Mathf.FloorToInt(Mathf.Abs(lane) * 2f) + (lane > 0f ? 1 : 0);
            if (count % 2 == 0) centerRank -= 1;

            float potGap = _settings.PotGapMs;
            float delay = _settings.RopeDelayMs;
            float stride = _settings.FlowerGapMs;
            int rank = Style == IntroChoreographyStyle.Tap ? index : Mathf.Max(0, centerRank);
            float land = (Style == IntroChoreographyStyle.Tap ? 142f : 128f) + rank * potGap;
            float wing = 0f;
            float fanIn = 0f;
            int curtainStep = 0;
            float curtainFallMs = 0f;

            if (Style == IntroChoreographyStyle.Fan)
            {
                float wave = Mathf.Max(0f, Mathf.Abs(lane) - (count % 2 == 0 ? 0.5f : 0f));
                wing = wave / Mathf.Max(1f, Mathf.Floor((count - 1) * 0.5f));
                land = FanAxisLandMs;
                if (wave > 0f)
                {
                    float wingStep = Mathf.Max(22f, potGap * 0.82f);
                    fanIn = FanFirstWingInMs + Mathf.Min((wave - 1f) * wingStep * 0.4f, FanWingRevealStaggerMaxMs);
                    land = FanFirstWingLandMs + (wave - 1f) * wingStep;
                }
                if (side < 0f) _fanWingLand.x = Mathf.Max(_fanWingLand.x, land);
                else _fanWingLand.y = Mathf.Max(_fanWingLand.y, land);
            }
            else if (Style == IntroChoreographyStyle.Curtain)
            {
                curtainStep = Mathf.FloorToInt(index * 0.5f);
                int firstCount = Mathf.CeilToInt(count * 0.5f);
                bool filling = (index % 2) == 1;
                int waveCount = filling ? (count - firstCount) : firstCount;
                float fadeStep = Mathf.Clamp(potGap + 17f, 60f, 92f);
                float firstFall = filling ? CurtainFillFallMs : CurtainLeadFallMs;
                float catchUp = Mathf.Min(fadeStep - 28f, (firstFall - CurtainMinFallMs) / Mathf.Max(waveCount - 1, 1));
                curtainFallMs = firstFall - curtainStep * catchUp;
                float waveStart = CurtainPotInMs;
                if (filling)
                {
                    waveStart = Mathf.Max(CurtainFirstLandMs - 64f, CurtainPotInMs + (firstCount - 1) * fadeStep + CurtainPotFadeMs + 8f);
                }
                land = waveStart + curtainStep * fadeStep + CurtainPotFadeMs + curtainFallMs;
            }
            else if (Style == IntroChoreographyStyle.Latch)
            {
                side = latch.Side;
                land = latch.ArriveMs;
            }

            float ropeStart = land + delay;
            float release = ropeStart;
            float ropeEnd = release + 208f;
            float openMs = 182f;
            int n = depths != null ? depths.Length : 0;
            float cascade = Mathf.Max(0, n - 1) * stride;

            switch (Style)
            {
                case IntroChoreographyStyle.Fan:
                case IntroChoreographyStyle.Tap:
                    ropeEnd = release + (n > 0 ? (208f + cascade * 0.46f) : 174f);
                    openMs = 203f;
                    break;
                case IntroChoreographyStyle.Curtain:
                    release = land + _settings.RopeDelayMs * 0.25f;
                    ropeStart = release;
                    float gatherMs = Mathf.Min(curtainStep * 18f, 48f);
                    ropeEnd = release + (n > 0 ? Mathf.Max(210f, Mathf.Min(250f + cascade * 0.26f, 330f) - gatherMs) : 193f);
                    openMs = 198f;
                    break;
                case IntroChoreographyStyle.Latch:
                    ropeStart = latch.StartMs;
                    release = ropeStart;
                    ropeEnd = land + LatchWindSettleMs;
                    break;
                case IntroChoreographyStyle.Fold:
                    float microBeat = ((index * 2) % 3) * 0.5f;
                    land = ColorPotLandMs + Mathf.Min(potGap * 1.2f, 42f) * microBeat;
                    ropeStart = land + delay;
                    if (locked)
                    {
                        ropeEnd = ropeStart + ColorLockedFadeMs;
                    }
                    else
                    {
                        float ropeSize = Phase(ropeSpan / Mathf.Max(Pitch, 1f), 1.8f, 6.2f);
                        float stagger = ColorRopeStagger[((ci % ColorRopeStagger.Length) + ColorRopeStagger.Length) % ColorRopeStagger.Length];
                        ropeStart += ColorRopeLengthDelayMs * ropeSize + ColorRopeStaggerMs * stagger;
                        ropeEnd = ropeStart + Mathf.Lerp(118f, 182f, ropeSize);
                    }
                    release = ropeStart;
                    openMs = ColorFlowerOpenMs;
                    break;
            }

            int timedFlowers = (Style == IntroChoreographyStyle.Latch || Style == IntroChoreographyStyle.Fold) ? 0 : n;
            var hits = new float[timedFlowers];
            float last = Style == IntroChoreographyStyle.Latch ? ropeEnd : Mathf.Max(land + 102f, ropeEnd + 82f);
            if (Style == IntroChoreographyStyle.Curtain)
                last = locked ? (release + 92f) : (ropeEnd + RopeRecoilMs);
            else if (Style == IntroChoreographyStyle.Fold)
                last = Mathf.Max(land + ColorPotSettleMs, ropeEnd);

            for (int i = 0; i < timedFlowers; i++)
            {
                float hit = locked
                    ? (Style == IntroChoreographyStyle.Curtain ? release : land + 35f)
                    : TipContactMs(depths[i], ropeTipDepth, ropeStart, ropeEnd);
                hits[i] = hit;
                if (Style != IntroChoreographyStyle.Curtain)
                    last = Mathf.Max(last, hit + openMs + 19f);
                else if (!locked)
                    last = Mathf.Max(last, hit + openMs);
            }

            _lastEnd = Mathf.Max(_lastEnd, last);
            _columns[ci] = new ColumnState
            {
                Side = side,
                LandMs = land,
                StartMs = ropeStart,
                ReleaseMs = release,
                EndMs = ropeEnd,
                OpenMs = openMs,
                Locked = locked,
                Rank = index,
                Wing = wing,
                FanInMs = fanIn,
                RopeTipDepth = ropeTipDepth,
                Latch = latch,
                CurtainFallMs = curtainFallMs,
                Hits = hits
            };
        }

        public void PlanColorBloom(Dictionary<int, int[]> colorsByColumn)
        {
            var counts = new Dictionary<int, int>();
            var coverage = new Dictionary<int, int>();
            foreach (var kv in colorsByColumn)
            {
                var seen = new HashSet<int>();
                foreach (int col in kv.Value)
                {
                    if (col < 0) continue;
                    counts[col] = counts.TryGetValue(col, out int cnt) ? cnt + 1 : 1;
                    if (seen.Add(col))
                        coverage[col] = coverage.TryGetValue(col, out int cov) ? cov + 1 : 1;
                }
            }
            var order = new List<int>(counts.Keys);
            order.Sort((a, b) =>
            {
                int cmp = coverage[b].CompareTo(coverage[a]);
                if (cmp != 0) return cmp;
                cmp = counts[b].CompareTo(counts[a]);
                return cmp != 0 ? cmp : a.CompareTo(b);
            });

            var beats = new Dictionary<int, int>();
            if (order.Count > 0)
            {
                beats[order[0]] = 0;
                int[] loads = { 0, 0 };
                for (int i = 1; i < order.Count; i++)
                {
                    int col = order[i];
                    int grp = loads[0] <= loads[1] ? 0 : 1;
                    beats[col] = grp + 1;
                    loads[grp] += counts[col];
                }
            }

            int lastBeat = Mathf.Clamp(order.Count - 1, 0, 2);
            float beatGap = Mathf.Max(64f, _settings.FlowerGapMs);
            float ready = 0f;
            foreach (var c in _columns.Values)
            {
                float dropEnd = c.Locked ? c.EndMs : (c.EndMs - ColorRopeSettleMs);
                ready = Mathf.Max(ready, dropEnd);
            }

            foreach (var kv in colorsByColumn)
            {
                if (!_columns.TryGetValue(kv.Key, out var c)) continue;
                var hits = new float[kv.Value.Length];
                for (int i = 0; i < kv.Value.Length; i++)
                {
                    int beat = beats.TryGetValue(kv.Value[i], out int b) ? b : lastBeat;
                    float hit = ready + beat * beatGap;
                    hits[i] = hit;
                    _lastEnd = Mathf.Max(_lastEnd, hit + ColorFlowerOpenMs);
                }
                c.Hits = hits;
            }
        }

        public void Seal(float overrideDurationSec = 0f)
        {
            if (Style == IntroChoreographyStyle.Curtain)
            {
                float authoredMs = Mathf.Max(_lastEnd, 1f);
                Duration = authoredMs * 0.001f * _settings.DurationMs / CurtainReferenceDurationMs;
                if (overrideDurationSec > 0f) Duration = overrideDurationSec;
                _clockScale = authoredMs / (Duration * 1000f);
                return;
            }
            _clockScale = Mathf.Max(_lastEnd + 18f, 1f) / Mathf.Max(Duration * 1000f, 1f);
        }

        /// <summary>Returns (offsetX, offsetY_GodotDown, scaleY, alpha) for the column pot.</summary>
        public Vector4 PotPose(int ci)
        {
            if (!_columns.TryGetValue(ci, out var c)) return new Vector4(0f, 0f, 1f, 1f);
            float t = ClockMs();
            float a = t - c.LandMs;

            if (Style == IntroChoreographyStyle.Fan)
            {
                float settle = RestPulse(Phase(a, 0f, 64f));
                float lift = Pitch * (Mathf.Approximately(c.Wing, 0f) ? FanAxisLift : Mathf.Lerp(0.35f, FanOuterLift, c.Wing));
                float startX = c.Side * Pitch * (Mathf.Approximately(c.Wing, 0f) ? FanAxisSpread : (-FanOuterSpread * c.Wing));
                if (Mathf.Approximately(c.Wing, 0f))
                {
                    float u = Phase(a, -FanAxisFallMs, 0f);
                    float q = Phase(u, FanAxisArcStart, 1f);
                    float rest = 1f - q;
                    float drop = q * (0.22f + 0.78f * q);
                    return new Vector4(startX * rest * rest, -lift * (1f - drop), 1f - 0.036f * settle, SmoothPhase(u, 0f, FanAxisFadeEnd));
                }
                float open = SmoothPhase(t, c.FanInMs + 24f, c.LandMs - 42f);
                float dropStart = Mathf.Max(FanWingFormMs, c.LandMs - FanWingDropLeadMs);
                float dropWing = 0.14f * open + 0.86f * Mathf.Pow(Phase(t, dropStart, c.LandMs), 1.65f);
                return new Vector4(startX * (1f - open), -lift * (1f - dropWing), 1f - 0.036f * settle, SmoothPhase(t, c.FanInMs, c.FanInMs + FanWingFadeMs));
            }
            if (Style == IntroChoreographyStyle.Latch)
            {
                return new Vector4(LatchOffset(c, t), 0f, 1f, SmoothPhase(t, c.Latch.StartMs, c.Latch.StartMs + 36f));
            }
            if (Style == IntroChoreographyStyle.Curtain)
            {
                float fallStart = -c.CurtainFallMs;
                float alpha = SmoothPhase(a, fallStart - CurtainPotFadeMs, fallStart);
                float travel = SmoothPhase(a, fallStart, 0f);
                bool leading = (c.Rank % 2) == 0;
                float lift = leading ? CurtainLeadPotLift : CurtainPotLift;
                float liftRef = leading ? CurtainLeadFallMs : CurtainFillLiftRefMs;
                lift *= Mathf.Lerp(0.85f, 1f, Phase(c.CurtainFallMs, CurtainMinFallMs, liftRef));
                return new Vector4(0f, -Pitch * lift * (1f - travel), 1f, alpha);
            }
            if (Style == IntroChoreographyStyle.Fold)
            {
                float settle = RestPulse(Phase(a, 0f, ColorPotSettleMs));
                float drop = Phase(a, -128f, 0f);
                return new Vector4(0f, -Pitch * ColorPotLift * (1f - drop * drop), 1f - 0.036f * settle, SmoothPhase(a, -128f, -63f));
            }

            // Tap
            float touch = Phase(a, -132f, 0f);
            float compress = RestPulse(Phase(a, 0f, 66f));
            float liftTap = RestPulse(Phase(a, 37f, 103f));
            return new Vector4(
                c.Side * Pitch * 0.018f * (1f - SmoothPhase(a, -105f, -10f)),
                -Pitch * (0.44f * (1f - touch * touch) + 0.013f * liftTap),
                1f - 0.049f * compress,
                SmoothPhase(a, -132f, -99f));
        }

        public float PotRotationRad(int ci)
        {
            if (Style != IntroChoreographyStyle.Fan || !_columns.TryGetValue(ci, out var c) || Mathf.Approximately(c.Wing, 0f))
                return 0f;
            float t = ClockMs();
            float dropStart = Mathf.Max(FanWingFormMs, c.LandMs - FanWingDropLeadMs);
            float tiltPose = Mathf.Lerp(0.46f, 1f, SmoothPhase(t, c.FanInMs, FanWingFormMs))
                * (1f - SmoothPhase(t, dropStart + 8f, c.LandMs - 34f));
            return c.Side * (FanOuterTilt * c.Wing) * tiltPose;
        }

        /// <summary>Returns (offsetX, lengthFactor, tailBend, alpha).</summary>
        public Vector4 RopePose(int ci, float span)
        {
            if (!_columns.TryGetValue(ci, out var c)) return new Vector4(0f, 1f, 0f, 1f);
            float t = ClockMs();
            if (c.Locked) return new Vector4(LatchOffset(c, t), 1f, 0f, LockedAlpha(c, t));
            if (Style == IntroChoreographyStyle.Latch)
                return new Vector4(LatchOffset(c, t), 1f, LatchSlideBend(c, t, span), LatchAlpha(c, t));
            if (Style == IntroChoreographyStyle.Fold)
            {
                float lenFold = SmoothPhase(t, c.StartMs, c.EndMs - ColorRopeSettleMs);
                float swing = RestPulse(Phase(t, c.StartMs, c.EndMs));
                float dirFold = (c.Rank % 2 == 0) ? 1f : -1f;
                return new Vector4(0f, lenFold, dirFold * Pitch * _sway * 0.6f * swing, SmoothPhase(t, c.StartMs, c.StartMs + 30f));
            }
            float len = SmoothPhase(t, c.StartMs, c.EndMs);
            float dir = Style == IntroChoreographyStyle.Fan ? c.Side : ((c.Rank % 2 == 0) ? 1f : -1f);
            float fall = RestPulse(Phase(t, c.StartMs, c.EndMs));
            float recoil = RestPulse(Phase(t, c.EndMs, c.EndMs + RopeRecoilMs));
            return new Vector4(0f, len, Pitch * _sway * dir * (0.78f * fall - 0.21f * recoil), SmoothPhase(t, c.StartMs, c.StartMs + 30f));
        }

        /// <summary>Returns (scaleX, scaleY, rotationRad, alpha) for flower index in column ci.</summary>
        public Vector4 FlowerPose(int ci, int index)
        {
            if (!_columns.TryGetValue(ci, out var c)) return new Vector4(1f, 1f, 0f, 1f);
            float t = ClockMs();
            if (Style == IntroChoreographyStyle.Latch)
                return new Vector4(1f, 1f, 0f, LatchAlpha(c, t));
            if (c.Locked)
                return new Vector4(1f, 1f, 0f, LockedAlpha(c, t));
            if (index < 0 || index >= c.Hits.Length)
                return new Vector4(1f, 1f, 0f, 1f);

            float a = t - c.Hits[index];
            float u = Phase(a, 0f, c.OpenMs);
            if (Style == IntroChoreographyStyle.Fold)
            {
                float sz = Mathf.Lerp(0.45f, 1f, 1f - Mathf.Pow(1f - u, 3f));
                return new Vector4(sz, sz, 0f, a >= 0f ? 1f : 0f);
            }

            float q = 1f - Mathf.Pow(1f - u, 1.65f);
            float dir = Style == IntroChoreographyStyle.Fan ? c.Side : ((index % 2 == 0) ? -1f : 1f);
            float startW = Style == IntroChoreographyStyle.Curtain ? 0.43f : 0.39f;
            float startH = 0.47f;
            if (Style == IntroChoreographyStyle.Curtain) dir *= 0.38f;
            float alpha = a >= 0f ? (0.7f + 0.3f * SmoothPhase(a, 0f, 24f)) : 0f;
            return new Vector4(Mathf.Lerp(startW, 1f, q), Mathf.Lerp(startH, 1f, q), dir * _turn * (1f - q), alpha);
        }

        public static float RopeTipBend(float tail, float depth, float length, float lean = RopeRevealLean)
        {
            float u = Mathf.Clamp01(depth / Mathf.Max(length, 0.001f));
            return tail * length * (lean * u + (1f - lean) * u * u);
        }

        private float LatchOffset(ColumnState c, float t)
        {
            if (Style != IntroChoreographyStyle.Latch) return 0f;
            float u = Phase(t, c.Latch.StartMs, c.Latch.ArriveMs);
            return c.Latch.Dx * (0.5f + 0.5f * Mathf.Cos(Mathf.PI * u));
        }

        private static float LatchAlpha(ColumnState c, float t)
        {
            return SmoothPhase(t, c.StartMs, c.StartMs + (c.Locked ? 92f : 30f));
        }

        private float LockedAlpha(ColumnState c, float t)
        {
            if (Style == IntroChoreographyStyle.Latch) return LatchAlpha(c, t);
            if (Style == IntroChoreographyStyle.Fold) return SmoothPhase(t, c.StartMs, c.StartMs + ColorLockedFadeMs);
            float from = Style == IntroChoreographyStyle.Curtain ? c.ReleaseMs : (c.LandMs + 28f);
            return SmoothPhase(t, from, from + 92f);
        }

        private float LatchSlideBend(ColumnState c, float t, float span)
        {
            float start = c.Latch.StartMs;
            float arrive = c.Latch.ArriveMs;
            if (t <= start || t >= arrive + LatchWindSettleMs) return 0f;
            float slideMs = Mathf.Max(1f, arrive - start);
            float u = (t - start) / slideMs;
            float age = u <= 1f ? u : (u - 1f);
            Vector2 coeffs = u <= 1f ? LatchWindDecay : LatchWindFree;
            float swing = Mathf.Exp(-LatchWindDamp * age) * Vector2.Dot(coeffs, new Vector2(Mathf.Cos(LatchWindFreq * age), Mathf.Sin(LatchWindFreq * age)));
            if (u <= 1f)
                swing += Vector2.Dot(LatchWindDrive, new Vector2(Mathf.Cos(Mathf.PI * u), Mathf.Sin(Mathf.PI * u)));
            else
                swing *= 1f - SmoothPhase(t, arrive + 94f, arrive + LatchWindSettleMs);

            float tipDepth = Mathf.Max(0.001f, c.RopeTipDepth.y);
            float amp = Mathf.Min(span * Mathf.Min(_sway * 5.8f, 0.72f), Pitch * 0.42f / tipDepth);
            return c.Latch.Side * amp * (swing / -LatchWindFree.x);
        }
    }
}
