#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace SortStreak.Ads
{
    public sealed partial class GodotAdManager
    {
        private const string PreviewMenu = "SortStreak/Ads/Play Mode/";

        private static bool CanPreview(bool isForcedAd = true)
        {
            if (!Application.isPlaying || _instance == null)
                Debug.LogWarning("[Ads] Enter Play Mode and wait for the game to start.");
            else if (isForcedAd && GodotAdPolicy.ShouldSuppressAds)
                Debug.LogWarning("[Ads] No Ads is active. Check the purchase or Debug No-Ads setting.");
            else if (!_instance._ready || _instance._showing || !_instance._launchFinished)
                Debug.LogWarning("[Ads] Wait for startup to finish and close any open ad first.");
            else return true;
            return false;
        }

        [MenuItem(PreviewMenu + "Rewarded", false, 10)]
        private static void PreviewReward()
        {
            if (!CanPreview(false)) return;
            if (!_instance.CheckRewardAvailable("editor_preview"))
            {
                Debug.LogWarning("[Ads] Rewarded is disabled or still loading.");
                return;
            }
            _instance.ShowRewarded("editor_preview", earned =>
                Debug.Log($"[Ads] Rewarded preview closed. Earned={earned}. No inventory changes."));
        }

        [MenuItem(PreviewMenu + "Interstitial", false, 11)]
        private static void PreviewInterstitial()
        {
            if (!CanPreview()) return;
            if (!_instance.InterEnabled || _instance._inter == null || !_instance._inter.CanShowAd())
            {
                Debug.LogWarning("[Ads] Interstitial is disabled or still loading.");
                return;
            }
            // Manual previews skip the gameplay level and cooldown gates.
            _instance.PresentInterstitial(() => Debug.Log("[Ads] Interstitial preview closed."));
        }

        [MenuItem(PreviewMenu + "Show Banner", false, 12)]
        private static void PreviewBanner()
        {
            if (CanPreview()) _instance.TryShowCollapsibleBanner(_instance._ads.BannerLevel, "editor_preview");
        }

        [MenuItem(PreviewMenu + "Hide Banner", false, 13)]
        private static void HidePreviewBanner()
        {
            if (Application.isPlaying && _instance != null) _instance.HideBanner();
        }
    }
}
#endif
