using UnityEngine;

namespace SortStreak
{
    public static class AdaptiveFrameRate
    {
        private const string HighFpsKey = "SortStreak.HighFps";
        private const float IdleCooldownSeconds = 1.6f;

        private static int deviceMaxFps = 60;
        private static int currentAppliedFps = -1;
        private static float activeUntil;
        private static bool initialized;

        public static int DeviceMaxFps
        {
            get
            {
                EnsureInitialized();
                return deviceMaxFps;
            }
        }

        public static bool HighFpsEnabled
        {
            get { return PlayerPrefs.GetInt(HighFpsKey, 1) != 0; }
            set
            {
                PlayerPrefs.SetInt(HighFpsKey, value ? 1 : 0);
                PlayerPrefs.Save();
                Wake(2.0f);
            }
        }

        public static int ActiveTargetFps
        {
            get
            {
                EnsureInitialized();
                return HighFpsEnabled ? deviceMaxFps : 60;
            }
        }

        public static void EnsureInitialized()
        {
            if (initialized) return;
            initialized = true;
            QualitySettings.vSyncCount = 0;

            int detected = 60;
#if UNITY_2022_2_OR_NEWER
            double ratio = Screen.currentResolution.refreshRateRatio.value;
            if (ratio > 0)
                detected = Mathf.RoundToInt((float)ratio);
            // Some Android 120Hz devices (Samsung/Xiaomi) report 60Hz on frame 0 before elevating;
            // scan supported display modes to detect hardware 90Hz/120Hz capability reliably.
            var modes = Screen.resolutions;
            if (modes != null)
            {
                for (int i = 0; i < modes.Length; i++)
                {
                    int hz = Mathf.RoundToInt((float)modes[i].refreshRateRatio.value);
                    if (hz > detected) detected = hz;
                }
            }
#else
            if (Screen.currentResolution.refreshRate > 0)
                detected = Screen.currentResolution.refreshRate;
#endif
            // Support 90Hz and 120Hz displays cleanly; default to 120 ceiling on desktop/editor or high-refresh mobile
            if (detected >= 88)
                deviceMaxFps = Mathf.Clamp(detected, 90, 120);
            else if (!Application.isMobilePlatform)
                deviceMaxFps = 120;
            else
                deviceMaxFps = 60;

            Wake(2.5f);
        }

        public static void Wake(float durationSeconds = IdleCooldownSeconds)
        {
            EnsureInitialized();
            float until = Time.unscaledTime + durationSeconds;
            if (until > activeUntil)
                activeUntil = until;
            ApplyTarget(ActiveTargetFps);
        }

        public static void Tick(bool hasActiveMotion)
        {
            EnsureInitialized();
            // Keep a rock-steady target frame rate (60 or 120 FPS) without dropping to 30 FPS
            // so idle animations (hot-air balloon, gentle ribbon breeze) stay silky smooth.
            ApplyTarget(ActiveTargetFps);
        }

        private static void ApplyTarget(int fps)
        {
            if (currentAppliedFps == fps) return;
            currentAppliedFps = fps;
            Application.targetFrameRate = fps;
        }
    }

    public static class HapticFeedback
    {
        private const string VibrationKey = "SortStreak.Vibration";

#if UNITY_ANDROID && !UNITY_EDITOR
        private static bool jniInitialized;
        private static AndroidJavaObject vibrator;
        private static AndroidJavaClass vibrationEffectClass;
        private static int sdkInt;
#endif

        public static bool IsEnabled
        {
            get { return PlayerPrefs.GetInt(VibrationKey, 1) != 0; }
        }

        public static void LightTick()
        {
            Pulse(10, 48);
        }

        public static void MediumTick()
        {
            Pulse(15, 85);
        }

        public static void HeavyTick()
        {
            Pulse(24, 145);
        }

        public static void RejectTick()
        {
            Pulse(18, 110);
        }

        private static void Pulse(long milliseconds, int amplitude)
        {
            if (!IsEnabled) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                EnsureJni();
                if (vibrator == null) return;
                if (sdkInt >= 26 && vibrationEffectClass != null)
                {
                    using (var effect = vibrationEffectClass.CallStatic<AndroidJavaObject>(
                        "createOneShot", milliseconds, Mathf.Clamp(amplitude, 1, 255)))
                    {
                        vibrator.Call("vibrate", effect);
                    }
                }
                else
                {
                    vibrator.Call("vibrate", milliseconds);
                }
            }
            catch
            {
                // Ignore devices without vibrator hardware or permission
            }
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static void EnsureJni()
        {
            if (jniInitialized) return;
            jniInitialized = true;
            try
            {
                using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                {
                    sdkInt = version.GetStatic<int>("SDK_INT");
                }
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    if (activity != null)
                        vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                }
                if (sdkInt >= 26)
                    vibrationEffectClass = new AndroidJavaClass("android.os.VibrationEffect");
            }
            catch
            {
                vibrator = null;
            }
        }
#endif
    }

    /// <summary>
    /// Zero-allocation 10-segment damped harmonic spring physics modeled after APK JuiceRopeFeedback
    /// (frequency = 2.2 Hz, damping = 0.65, segment phase lag 1.0 -> 0.78).
    /// </summary>
    public sealed class RopeSpringSystem
    {
        public const int MaxColumns = 16;
        public const int SegmentCount = 10;

        // Silky, organic silk-ribbon pendulum physics (1.85 Hz natural frequency, 0.38 damping)
        private const float FrequencyHz = 1.85f;
        private const float Omega = 2f * Mathf.PI * FrequencyHz;
        private const float Damping = 0.38f;
        private const float MaxPullOffset = 20f;
        private const float MaxSwayOffset = 18f;

        private struct ColumnSpring
        {
            public float displacement;
            public float velocity;
            public float laggedDisplacement;
            public float pullTarget;
            public float pullCurrent;
            public float pullCutDepth;
            public bool pulling;

            public float verticalStretch;
            public float verticalVelocity;

            public float shakeTimer;
            public float shakeDuration;

            public float potScaleBoost;
            public float landSquashTimer;
        }

        private readonly ColumnSpring[] springs = new ColumnSpring[MaxColumns];
        private float lastStepTime = -1f;
        private bool anyActive;

        public bool IsAnimating
        {
            get { return anyActive; }
        }

        public void ResetAll(int columnCount, bool entranceBreeze = true)
        {
            lastStepTime = Time.unscaledTime;
            anyActive = false;
            for (int i = 0; i < MaxColumns; i++)
                springs[i] = default(ColumnSpring);

            if (!entranceBreeze) return;
            int count = Mathf.Min(columnCount, MaxColumns);
            for (int i = 0; i < count; i++)
            {
                float phase = i * 0.58f;
                springs[i].displacement = Mathf.Sin(phase) * 8.5f;
                springs[i].laggedDisplacement = springs[i].displacement * 0.78f;
                springs[i].velocity = Mathf.Cos(phase) * 52f;
                springs[i].verticalStretch = 3.2f;
            }
            anyActive = count > 0;
            AdaptiveFrameRate.Wake(1.2f);
        }

        public void SetPull(int col, Vector2 dragDelta, float cutDepth01)
        {
            if ((uint)col >= MaxColumns) return;
            float targetX = Mathf.Clamp(dragDelta.x * 0.24f, -MaxPullOffset, MaxPullOffset);
            float targetY = Mathf.Clamp(dragDelta.y * 0.06f, -3.5f, 5.5f);
            ref ColumnSpring s = ref springs[col];
            s.pulling = true;
            s.pullTarget = targetX;
            s.pullCutDepth = Mathf.Clamp01(cutDepth01);
            s.verticalStretch = Mathf.Lerp(s.verticalStretch, targetY, 0.35f);
            anyActive = true;
        }

        public void ReleasePull(int col, float snapMultiplier = 1f)
        {
            if ((uint)col >= MaxColumns) return;
            ref ColumnSpring s = ref springs[col];
            if (!s.pulling && Mathf.Abs(s.pullCurrent) < 0.05f) return;
            s.pulling = false;
            // Convert bent pull offset into elastic spring release oscillation
            s.displacement = Mathf.Clamp(s.displacement + s.pullCurrent * 0.85f, -MaxSwayOffset, MaxSwayOffset);
            s.velocity -= s.pullCurrent * 7.5f * snapMultiplier;
            s.pullTarget = 0f;
            s.pullCurrent = 0f;
            anyActive = true;
            AdaptiveFrameRate.Wake(1.1f);
        }

        public void ReleaseAllPulls()
        {
            for (int i = 0; i < MaxColumns; i++)
                if (springs[i].pulling)
                    ReleasePull(i);
        }

        public void TriggerDrop(int col, float horizontalDirection, float flowerCountWeight = 1f)
        {
            if ((uint)col >= MaxColumns) return;
            ref ColumnSpring s = ref springs[col];
            float weight = Mathf.Clamp(0.85f + flowerCountWeight * 0.12f, 0.85f, 1.35f);
            float dir = Mathf.Abs(horizontalDirection) < 0.01f ? 0.35f : Mathf.Sign(horizontalDirection);
            s.velocity = Mathf.Clamp(s.velocity + dir * 112f * weight, -210f, 210f);
            s.verticalVelocity += 52f * weight;
            s.landSquashTimer = 0.14f;
            anyActive = true;
            AdaptiveFrameRate.Wake(1.2f);
        }

        public void TriggerReject(int col)
        {
            if ((uint)col >= MaxColumns) return;
            ref ColumnSpring s = ref springs[col];
            s.shakeDuration = 0.15f;
            s.shakeTimer = s.shakeDuration;
            anyActive = true;
            AdaptiveFrameRate.Wake(0.8f);
        }

        public void TriggerPotPop(int col)
        {
            if ((uint)col >= MaxColumns) return;
            springs[col].potScaleBoost = 0.24f;
            springs[col].verticalVelocity -= 38f;
            anyActive = true;
            AdaptiveFrameRate.Wake(0.9f);
        }

        public void Step()
        {
            float now = Time.unscaledTime;
            if (lastStepTime < 0f)
            {
                lastStepTime = now;
                return;
            }
            float dt = now - lastStepTime;
            if (dt <= 0.0001f) return;
            lastStepTime = now;
            dt = Mathf.Min(dt, 0.022f); // Clamp level-load frame spikes so entrance sway never jumps!

            bool active = false;
            float dampTerm = 2f * Damping * Omega;
            float stiffTerm = Omega * Omega;
            float lagFollow = 1f - Mathf.Exp(-dt * 14f);
            float pullFollow = 1f - Mathf.Exp(-dt * 22f);

            for (int i = 0; i < MaxColumns; i++)
            {
                ref ColumnSpring s = ref springs[i];

                if (s.pulling)
                {
                    s.pullCurrent = Mathf.Lerp(s.pullCurrent, s.pullTarget, pullFollow);
                    active = true;
                }
                else if (Mathf.Abs(s.pullCurrent) > 0.01f)
                {
                    s.pullCurrent = Mathf.Lerp(s.pullCurrent, 0f, pullFollow);
                    active = true;
                }

                // Semi-implicit Euler integration for damped harmonic oscillator
                float accel = -stiffTerm * s.displacement - dampTerm * s.velocity;
                s.velocity += accel * dt;
                s.displacement = Mathf.Clamp(s.displacement + s.velocity * dt, -MaxSwayOffset, MaxSwayOffset);

                // Tail whip lag (bottom lags behind upper rope like APK segment_omega 1.0 -> 0.78)
                s.laggedDisplacement = Mathf.Lerp(s.laggedDisplacement, s.displacement, lagFollow);

                // Vertical subtle stretch & rebound
                float vAccel = -260f * s.verticalStretch - 22f * s.verticalVelocity;
                s.verticalVelocity += vAccel * dt;
                s.verticalStretch = Mathf.Clamp(s.verticalStretch + s.verticalVelocity * dt, -5f, 7f);

                if (s.shakeTimer > 0f)
                {
                    s.shakeTimer = Mathf.Max(0f, s.shakeTimer - dt);
                    active = true;
                }
                if (s.potScaleBoost > 0.002f)
                {
                    s.potScaleBoost = Mathf.MoveTowards(s.potScaleBoost, 0f, dt * 1.15f);
                    active = true;
                }
                else s.potScaleBoost = 0f;

                if (s.landSquashTimer > 0f)
                {
                    s.landSquashTimer = Mathf.Max(0f, s.landSquashTimer - dt);
                    active = true;
                }

                if (Mathf.Abs(s.displacement) > 0.015f || Mathf.Abs(s.velocity) > 0.08f ||
                    Mathf.Abs(s.laggedDisplacement) > 0.015f || Mathf.Abs(s.verticalStretch) > 0.015f)
                {
                    active = true;
                }
                else if (!s.pulling)
                {
                    s.displacement = 0f;
                    s.velocity = 0f;
                    s.laggedDisplacement = 0f;
                    s.verticalStretch = 0f;
                    s.verticalVelocity = 0f;
                }
            }
            anyActive = active;
        }

        public float GetHorizontalOffset(int col, float depth01)
        {
            if ((uint)col >= MaxColumns) return 0f;
            depth01 = Mathf.Clamp01(depth01);
            ref ColumnSpring s = ref springs[col];

            // Top anchor pinned at shelf hook (depth01 == 0 -> 0px), smooth curve down to tail
            float upperCurve = depth01 * (2f - depth01);
            float lowerWhip = depth01 * depth01;
            float blendedSway = Mathf.Lerp(s.displacement * upperCurve, s.laggedDisplacement * lowerWhip, depth01 * 0.65f);

            // Finger pull bends smoothly from top, strongest below cut point
            float pullFactor = Mathf.Pow(depth01, 1.15f);
            if (depth01 >= s.pullCutDepth)
                pullFactor = Mathf.Lerp(pullFactor, 1f, 0.35f);
            float pullOffset = s.pullCurrent * pullFactor;

            // Short crisp horizontal reject shake
            float shakeOffset = 0f;
            if (s.shakeTimer > 0f && s.shakeDuration > 0f)
            {
                float norm = s.shakeTimer / s.shakeDuration;
                shakeOffset = Mathf.Sin((1f - norm) * Mathf.PI * 6f) * 5.5f * norm * Mathf.Sqrt(depth01);
            }

            return blendedSway + pullOffset + shakeOffset;
        }

        public float GetVerticalOffset(int col, float depth01)
        {
            if ((uint)col >= MaxColumns) return 0f;
            return springs[col].verticalStretch * Mathf.Clamp01(depth01);
        }

        public float GetPotScale(int col)
        {
            if ((uint)col >= MaxColumns) return 1f;
            float boost = springs[col].potScaleBoost;
            if (boost <= 0f) return 1f;
            // Smooth pop curve peaking mid-way
            return 1f + Mathf.Sin((boost / 0.24f) * Mathf.PI) * 0.18f;
        }

        public Vector2 GetLandingSquash(int col)
        {
            if ((uint)col >= MaxColumns) return Vector2.one;
            float t = springs[col].landSquashTimer;
            if (t <= 0f) return Vector2.one;
            float norm = t / 0.14f;
            float wave = Mathf.Sin(norm * Mathf.PI);
            return new Vector2(1f + 0.11f * wave, 1f - 0.09f * wave);
        }
    }
}
