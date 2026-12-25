using System;
using System.Globalization;

namespace SortStreak.Ads
{
    // The Android Remote Config template uses the keys from BaseProject.FirebaseManager.
    // Only Google's sample unit for the requested platform and format is permitted.
    internal sealed class AdMobTestConfig
    {
        private const string Publisher = "ca-app-pub-3940256099942544/";
        public readonly string OpenId, BannerId, CollapseId, InterstitialId, RewardedId;
        public readonly bool Open, Banner, Collapse, OnEnd, OnRestart, Reward, ResetAfterReward;
        public readonly int OpenLevel, BannerLevel, CollapseLevel, InterLevel, LevelRange, FirstShow, Interval;

        public AdMobTestConfig(Func<string, string> read = null)
        {
            string Unit(string key, string android, string ios)
            {
#if UNITY_IOS
                string sample = Publisher + ios;
#else
                string sample = Publisher + android;
#endif
                string configured = read?.Invoke(key);
                if (string.IsNullOrWhiteSpace(configured)) return sample;
                // An explicit non-demo ID disables just this placement in a test build.
                return configured.Trim() == sample ? sample : null;
            }

            bool Flag(string key, bool fallback = true) =>
                bool.TryParse(read?.Invoke(key), out bool value) ? value : fallback;
            int Number(string key, int fallback, int minimum = 1) =>
                int.TryParse(read?.Invoke(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
                && value >= minimum && value <= 86400 ? value : fallback;

            OpenId = Unit("ads_aoa_id_admob", "9257395921", "5575463023");
            BannerId = Unit("ads_banner_id_admob", "9214589741", "2435281174");
            CollapseId = Unit("ads_collapse_id_admob", "9214589741", "2435281174");
            InterstitialId = Unit("ads_inter_id_admob", "1033173712", "4411468910");
            RewardedId = Unit("ads_reward_id_admob", "5224354917", "1712485313");
            Open = OpenId != null && Flag("ads_aoa_show");
            OpenLevel = Number("ads_aoa_start_level", 1);
            Banner = BannerId != null && Flag("ads_banner_show");
            BannerLevel = Number("ads_banner_start_level", 1);
            Collapse = CollapseId != null && Flag("ads_collapse_show", false);
            CollapseLevel = Number("ads_collapse_start_level", 1);
            OnEnd = InterstitialId != null && Flag("ads_inter_shown_on_level_end");
            OnRestart = InterstitialId != null && Flag("ads_inter_shown_on_game_restart");
            InterLevel = Number("ads_inter_start_level", 1);
            LevelRange = Number("ads_inter_level_range", 1);
            FirstShow = Number("ads_inter_first_show", 0, 0);
            Interval = Number("ads_inter_duration", 60, 0);
            Reward = RewardedId != null && Flag("ads_reward_show");
            ResetAfterReward = Flag("rewarded_reset_capping_time");
        }

        public bool AllowsInterstitial(int level, bool restart, float elapsed, float sinceLast) =>
            (restart ? OnRestart : OnEnd) && level >= InterLevel && (level - InterLevel) % LevelRange == 0
            && elapsed >= FirstShow && sinceLast >= Interval;
    }
}
