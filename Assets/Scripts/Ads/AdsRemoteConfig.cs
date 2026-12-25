using UnityEngine;

namespace SortStreak.Ads
{
    /// <summary>Local defaults for the ad-backed rewards. Remote providers may override these values.</summary>
    public sealed class AdsRemoteConfig : ScriptableObject
    {
        public int undo_ad_grant = 3;
        public int hint_ad_grant = 3;
        public int rope_ad_grant = 1;
        public bool enable_interstitials = true;
        public bool enable_rewarded = true;
        public bool enable_native = false;
        public bool IsFinishAdRewardEnabled = true;
        public bool finish_ad_only_hard_or_endless = false;
    }
}
