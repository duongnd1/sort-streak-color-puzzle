using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace SortStreak.Polish
{
    public enum HapticEvent
    {
        Button,
        PickUp,
        MoveOk,
        MoveRejected,
        CupDone,
        HexBreak,
        LevelWin,
        ComboNice,
        ComboGreat,
        ComboExcellent,
        ComboAmazing,
        ComboIncredible,
        ComboUnstoppable,
        ComboLegendary,
        CoinFly,
        FinishPotDrop,
        GameEnter,
        FlowerMerge,
        IqScorePop,
        DailyFirstWinStamp
    }

    public struct HapticProfile
    {
        public int Priority;
        public long[] TimingsMs;
        public int[] Amplitudes;
        public string AhapJson;
        public int IosFallbackStyle; // 0=Light, 1=Medium, 2=Heavy
    }

    /// <summary>
    /// 1:1 port of Godot haptic_profiles.gd + Apple AHAP JSON runner:
    /// - Full-Juice Style1 V2 default (switchable to Base or Style2 V2 in FxShowcase).
    /// - Supports both Android API 26+ VibrationEffect.createWaveform / createOneShot
    ///   and iOS CoreHaptics CHHapticEngine via Assets/Plugins/iOS/SortStreakHaptics.mm.
    /// - Loads any of the 38 AHAP JSON files from StreamingAssets/Haptics/.
    /// </summary>
    public sealed class HapticService : MonoBehaviour
    {
        public enum ShakeStyle
        {
            Base = 0,
            Style1V2 = 1,
            Style2V2 = 2
        }

        private static HapticService _instance;
        public static HapticService Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("SortStreakHapticService");
                    if (Application.isPlaying) DontDestroyOnLoad(go);
                    _instance = go.AddComponent<HapticService>();
                }
                return _instance;
            }
        }

        public bool Enabled
        {
            get => HapticFeedback.IsEnabled;
            set
            {
                if (Enabled == value) return;
                PlayerPrefs.SetInt(HapticFeedback.VibrationKey, value ? 1 : 0);
                PlayerPrefs.Save();
                if (!value) StopHaptics();
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) StopHaptics();
        }

        private void StopHaptics()
        {
            _busyUntilSec = 0;
            _currentPriority = -1;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var vibrator = GetAndroidVibrator())
                    vibrator?.Call("cancel");
            }
            catch (AndroidJavaException) { }
#endif
        }
        public ShakeStyle ActiveStyle { get; set; } = ShakeStyle.Style1V2; // Full-Juice default

        // Diagnostic counters for Editor / FxShowcase visual verification
        public HapticEvent LastTriggeredEvent { get; private set; }
        public string LastTriggeredAhap { get; private set; } = "";
        public float LastTriggerTime { get; private set; } = -10f;
        public int TriggerCount { get; private set; }

        private int _currentPriority = -1;
        private double _busyUntilSec = 0.0;
        private readonly Dictionary<string, string> _ahapCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void SortStreak_PlayAHAPJson(string ahapJson);

        [DllImport("__Internal")]
        private static extern void SortStreak_PlayImpactFallback(int style);
#endif

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
        }

        public void Trigger(HapticEvent ev)
        {
            if (!Enabled) return;
            var profile = ResolveProfile(ev, ActiveStyle);
            double now = Time.realtimeSinceStartupAsDouble;
            if (now < _busyUntilSec && profile.Priority < _currentPriority)
                return;

            long totalMs = 0;
            if (profile.TimingsMs != null)
            {
                for (int i = 0; i < profile.TimingsMs.Length; i++)
                    totalMs += profile.TimingsMs[i];
            }

            _currentPriority = profile.Priority;
            _busyUntilSec = now + totalMs / 1000.0;
            LastTriggeredEvent = ev;
            LastTriggeredAhap = ev.ToString();
            LastTriggerTime = Time.unscaledTime;
            TriggerCount++;

            DispatchNative(profile);
        }

        public void TriggerCombo(int comboCount)
        {
            if (comboCount < 2) return;
            int idx = Mathf.Clamp(comboCount - 2, 0, 6);
            Trigger((HapticEvent)((int)HapticEvent.ComboNice + idx));
        }

        public bool TriggerAhapFile(string fileNameWithoutExt, int priority = 40)
        {
            if (!Enabled || string.IsNullOrEmpty(fileNameWithoutExt)) return false;
            string json = LoadAhapJson(fileNameWithoutExt);
            if (string.IsNullOrEmpty(json)) return false;

            LastTriggeredAhap = fileNameWithoutExt;
            LastTriggerTime = Time.unscaledTime;
            TriggerCount++;

            var profile = new HapticProfile
            {
                Priority = priority,
                AhapJson = json,
                TimingsMs = new long[] { 60 },
                Amplitudes = new int[] { 140 },
                IosFallbackStyle = 1
            };
            DispatchNative(profile);
            return true;
        }

        public string LoadAhapJson(string fileNameWithoutExt)
        {
            if (_ahapCache.TryGetValue(fileNameWithoutExt, out string cached))
                return cached;

            string fileName = fileNameWithoutExt.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
                ? fileNameWithoutExt
                : fileNameWithoutExt + ".json";
            string path = Path.Combine(Application.streamingAssetsPath, "Haptics", fileName);
            if (File.Exists(path))
            {
                string txt = File.ReadAllText(path);
                _ahapCache[fileNameWithoutExt] = txt;
                return txt;
            }
            return null;
        }

        public static string[] ListAvailableAhapFiles()
        {
            string dir = Path.Combine(Application.streamingAssetsPath, "Haptics");
            if (!Directory.Exists(dir)) return Array.Empty<string>();
            var files = Directory.GetFiles(dir, "*.json");
            var names = new string[files.Length];
            for (int i = 0; i < files.Length; i++)
                names[i] = Path.GetFileNameWithoutExtension(files[i]);
            Array.Sort(names, StringComparer.OrdinalIgnoreCase);
            return names;
        }

        private static void DispatchNative(HapticProfile profile)
        {
#if UNITY_IOS && !UNITY_EDITOR
            if (!string.IsNullOrEmpty(profile.AhapJson))
                SortStreak_PlayAHAPJson(profile.AhapJson);
            else
                SortStreak_PlayImpactFallback(profile.IosFallbackStyle);
#elif UNITY_ANDROID && !UNITY_EDITOR
            PlayAndroidWaveform(profile.TimingsMs, profile.Amplitudes);
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static AndroidJavaObject GetAndroidVibrator()
        {
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                return activity?.Call<AndroidJavaObject>("getSystemService", "vibrator");
        }

        private static void PlayAndroidWaveform(long[] timings, int[] amplitudes)
        {
            if (timings == null || timings.Length == 0) return;
            try
            {
                using (var vibrator = GetAndroidVibrator())
                {
                    if (vibrator == null) return;
                    using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                    {
                        int sdk = version.GetStatic<int>("SDK_INT");
                        if (sdk >= 26)
                        {
                            using (var veClass = new AndroidJavaClass("android.os.VibrationEffect"))
                            {
                                using (var effect = timings.Length == 1
                                    ? veClass.CallStatic<AndroidJavaObject>("createOneShot", timings[0], Mathf.Clamp(amplitudes[0], 1, 255))
                                    : veClass.CallStatic<AndroidJavaObject>("createWaveform", timings, amplitudes, -1))
                                    vibrator.Call("vibrate", effect);
                            }
                        }
                        else
                        {
                            // API 25 alternates silence and vibration, starting with silence.
                            var pattern = new List<long> { 0 };
                            for (int i = 0; i < timings.Length; i++)
                            {
                                bool vibrating = pattern.Count % 2 == 0;
                                if (vibrating != (amplitudes[i] > 0)) pattern.Add(0);
                                pattern[pattern.Count - 1] += timings[i];
                            }
                            vibrator.Call("vibrate", pattern.ToArray(), -1);
                        }
                    }
                }
            }
            catch (Exception)
            {
                // Device lacks vibrator permission or hardware
            }
        }
#endif

        public static HapticProfile ResolveProfile(HapticEvent ev, ShakeStyle style)
        {
            switch (ev)
            {
                case HapticEvent.Button:
                    return Oneshot(0, 25, 100, 0);
                case HapticEvent.PickUp:
                    return style == ShakeStyle.Base ? Oneshot(5, 25, 100, 0) : Oneshot(5, 50, 120, 0);
                case HapticEvent.MoveOk:
                    return style == ShakeStyle.Style1V2 ? Oneshot(8, 40, 120, 0)
                         : style == ShakeStyle.Style2V2 ? Oneshot(8, 30, 90, 0)
                         : Oneshot(8, 25, 100, 0);
                case HapticEvent.FlowerMerge:
                    return style == ShakeStyle.Style2V2
                        ? Waveform(8, new long[] { 130, 120, 130, 120 }, new int[] { 80, 0, 80, 0 }, 0)
                        : Waveform(8, new long[] { 150, 120, 150, 120 }, new int[] { 80, 0, 120, 0 }, 0);
                case HapticEvent.HexBreak:
                    return Oneshot(20, 120, 120, 1);
                case HapticEvent.MoveRejected:
                    return Oneshot(25, 120, 120, 1);
                case HapticEvent.CupDone:
                    return Oneshot(30, 120, 120, 1);
                case HapticEvent.GameEnter:
                    return Waveform(10, new long[] { 50, 50, 50 }, new int[] { 100, 0, 100 }, 0);
                case HapticEvent.ComboNice:
                    return style == ShakeStyle.Base
                        ? Waveform(40, new long[] { 100, 80, 100 }, new int[] { 20, 0, 10 }, 0)
                        : Waveform(40, new long[] { 140, 100, 140, 100, 160 }, new int[] { 80, 0, 120, 0, 60 }, 0);
                case HapticEvent.ComboGreat:
                    return style == ShakeStyle.Style1V2
                        ? Waveform(40, new long[] { 140, 100, 140, 100, 160 }, new int[] { 120, 0, 160, 0, 100 }, 0)
                        : style == ShakeStyle.Style2V2
                        ? Waveform(40, new long[] { 140, 100, 140, 100, 160 }, new int[] { 100, 0, 140, 0, 60 }, 0)
                        : Waveform(40, new long[] { 120, 80, 120 }, new int[] { 40, 0, 20 }, 0);
                case HapticEvent.ComboExcellent:
                    return style == ShakeStyle.Style1V2
                        ? Waveform(40, new long[] { 140, 100, 140, 100, 160 }, new int[] { 160, 0, 200, 0, 120 }, 0)
                        : style == ShakeStyle.Style2V2
                        ? Waveform(40, new long[] { 140, 100, 140, 100, 160 }, new int[] { 120, 0, 160, 0, 80 }, 0)
                        : Waveform(40, new long[] { 135, 90, 135 }, new int[] { 95, 0, 85 }, 0);
                case HapticEvent.ComboAmazing:
                    return style == ShakeStyle.Style1V2
                        ? Waveform(40, new long[] { 140, 100, 140, 100, 160 }, new int[] { 200, 0, 240, 0, 140 }, 1)
                        : style == ShakeStyle.Style2V2
                        ? Waveform(40, new long[] { 140, 100, 140, 100, 160 }, new int[] { 140, 0, 160, 0, 100 }, 1)
                        : Waveform(40, new long[] { 150, 100, 150 }, new int[] { 150, 0, 150 }, 1);
                case HapticEvent.ComboIncredible:
                case HapticEvent.ComboUnstoppable:
                case HapticEvent.ComboLegendary:
                    return style == ShakeStyle.Style1V2
                        ? Waveform(40, new long[] { 140, 100, 140, 100, 160 }, new int[] { 200, 0, 240, 0, 140 }, 2)
                        : style == ShakeStyle.Style2V2
                        ? Waveform(40, new long[] { 140, 100, 140, 100, 160 }, new int[] { 160, 0, 200, 0, 120 }, 2)
                        : Waveform(40, new long[] { 225, 100, 225 }, new int[] { 225, 0, 175 }, 2);
                case HapticEvent.LevelWin:
                    return Oneshot(50, 150, 200, 2);
                case HapticEvent.IqScorePop:
                    return style == ShakeStyle.Style2V2 ? Oneshot(50, 40, 100, 0) : Oneshot(50, 60, 140, 1);
                case HapticEvent.DailyFirstWinStamp:
                    return Waveform(50, new long[] { 0, 400, 100, 200, 0 }, new int[] { 0, 30, 0, 200, 0 }, 2);
                case HapticEvent.CoinFly:
                    return Waveform(55,
                        new long[] { 950, 50, 50, 50, 50, 50, 50, 50, 50, 50 },
                        new int[] { 0, 100, 0, 100, 0, 100, 0, 100, 0, 100 }, 0);
                case HapticEvent.FinishPotDrop:
                    return style == ShakeStyle.Style1V2
                        ? Waveform(60,
                            new long[] { 600, 1200, 80, 80, 80, 80, 80, 80, 80 },
                            new int[] { 80, 0, 160, 0, 160, 0, 160, 0, 160 }, 1)
                        : style == ShakeStyle.Style2V2
                        ? Waveform(60,
                            new long[] { 600, 1200, 80, 80, 80, 80, 80, 80, 80 },
                            new int[] { 100, 0, 200, 0, 200, 0, 200, 0, 200 }, 2)
                        : Waveform(60,
                            new long[] { 1690, 50, 60, 50, 60, 50, 60, 50, 60, 50, 60, 50, 60, 50 },
                            new int[] { 0, 100, 0, 100, 0, 100, 0, 100, 0, 100, 0, 100, 0, 100 }, 1);
                default:
                    return Oneshot(0, 25, 100, 0);
            }
        }

        private static HapticProfile Oneshot(int priority, long durationMs, int amplitude, int fallbackStyle)
        {
            return Waveform(priority, new long[] { durationMs }, new int[] { amplitude }, fallbackStyle);
        }

        private static HapticProfile Waveform(int priority, long[] timings, int[] amplitudes, int fallbackStyle)
        {
            // Generate matching AHAP v1 JSON for iOS CoreHaptics (sharpness = 0.5 matching Godot _IOS_SHARPNESS)
            var sb = new System.Text.StringBuilder(256);
            sb.Append("{\"Version\":1,\"Pattern\":[");
            double t = 0.0;
            bool first = true;
            for (int i = 0; i < timings.Length && i < amplitudes.Length; i++)
            {
                double dur = timings[i] / 1000.0;
                if (amplitudes[i] > 0 && dur > 0.0)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    double intensity = Math.Min(1.0, amplitudes[i] / 255.0);
                    sb.Append("{\"Event\":{\"EventType\":\"HapticContinuous\",\"Time\":")
                      .Append(t.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture))
                      .Append(",\"EventDuration\":")
                      .Append(dur.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture))
                      .Append(",\"EventParameters\":[{\"ParameterID\":\"HapticIntensity\",\"ParameterValue\":")
                      .Append(intensity.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture))
                      .Append("},{\"ParameterID\":\"HapticSharpness\",\"ParameterValue\":0.5}]}}");
                }
                t += dur;
            }
            sb.Append("]}");
            return new HapticProfile
            {
                Priority = priority,
                TimingsMs = timings,
                Amplitudes = amplitudes,
                AhapJson = sb.ToString(),
                IosFallbackStyle = fallbackStyle
            };
        }
    }
}
