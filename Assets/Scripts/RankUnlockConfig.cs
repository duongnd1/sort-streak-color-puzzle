using System;
using UnityEngine;

namespace SortStreak
{
    [Serializable]
    internal sealed class RankUnlockConfig
    {
        internal const string OverrideKey = "SortStreak.Rank.UnlockLevel";
        internal static event Action OnRemoteTimingChanged;
        internal const int DefaultLevel = 16;
        public string rank_unlock_timing = "level_16";
        static int localLevel;
        static string remoteTiming;

        // Supply the activated rank_unlock_timing value from Firebase Remote Config ("level_16").
        internal static void SetRemoteTiming(string value)
        {
            string normalized = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
            if (string.Equals(remoteTiming, normalized, StringComparison.Ordinal)) return;
            remoteTiming = normalized;
            OnRemoteTimingChanged?.Invoke();
        }

        static int Resolve(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return 0;
            switch (value.Trim().ToLowerInvariant())
            {
                case "level_16":
                case "16":
                    return DefaultLevel;
                case "old":
                case "20":
                case "level_20":
                    return 20;
                case "level_15":
                case "15":
                    return 15;
                case "level_10":
                case "10":
                    return 10;
                default:
                    return 0;
            }
        }

        internal static int Level
        {
            get
            {
                int manual = PlayerPrefs.GetInt(OverrideKey);
                if (manual == DefaultLevel) return manual;
                int remote = Resolve(remoteTiming);
                if (remote != 0) return remote;
                if (localLevel == 0)
                {
                    var file = Resources.Load<TextAsset>("Rank/RankConfig");
                    localLevel = ParseLocal(file ? file.text : null);
                }
                return localLevel;
            }
        }

        internal static int ParseLocal(string json)
        {
            if (string.IsNullOrEmpty(json)) return DefaultLevel;
            try
            {
                var config = JsonUtility.FromJson<RankUnlockConfig>(json);
                int level = Resolve(config?.rank_unlock_timing);
                return level == 0 ? DefaultLevel : level;
            }
            catch (ArgumentException) { return DefaultLevel; }
        }
    }
}
