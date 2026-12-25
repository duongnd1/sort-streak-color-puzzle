#if SORTSTREAK_ADMOB
using System;
using SortStreak.Ads;

namespace SortStreak
{
    // Both victory views share one SDK and reward inventory.
    public sealed class GoogleRewardedVideoSource : RewardedVideoSource
    {
        public override bool IsReady =>
            GodotAdManager.Instance.CheckRewardAvailable(GodotAdManager.PosFinishAdReward);

        public override void Show(Action<bool> completed) =>
            GodotAdManager.Instance.ShowRewarded(GodotAdManager.PosFinishAdReward, completed);
    }
}
#endif
