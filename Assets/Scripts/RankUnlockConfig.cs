using System;
using UnityEngine;

namespace SortStreak
{
    [Serializable]
    internal sealed class RankUnlockConfig
    {
        internal const string OverrideKey = "SortStreak.Rank.UnlockLevel";
        public string rank_unlock_timing = "old";
        static int localLevel;
        static string remoteTiming;

        // Supply the activated rank_unlock_timing value before Home. Null clears it.
        internal static void SetRemoteTiming(string value) => remoteTiming = value;

        static int Resolve(string value)
        {
            switch (value)
            {
                case "old": return 20;
                case "level_15": return 15;
                case "level_10": return 10;
                default: return 0;
            }
        }

        internal static int Level
        {
            get
            {
                int manual = PlayerPrefs.GetInt(OverrideKey);
                if (manual == 10 || manual == 15 || manual == 20) return manual;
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
            if (string.IsNullOrEmpty(json)) return 20;
            try
            {
                var config = JsonUtility.FromJson<RankUnlockConfig>(json);
                int level = Resolve(config?.rank_unlock_timing);
                return level == 0 ? 20 : level;
            }
            catch (ArgumentException) { return 20; }
        }
    }
}
