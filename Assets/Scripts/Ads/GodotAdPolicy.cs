using UnityEngine;

namespace SortStreak.Ads
{
    /// <summary>Small, provider-independent ad policy shared by shop and gameplay UI.</summary>
    public static class GodotAdPolicy
    {
        private const string NoAdsKey = "SortStreak.Ads.NoAds";
        private const string DebugNoAdsKey = "SortStreak.Ads.DebugNoAds";

        public static bool IsNoAdsPurchased
        {
            get => PlayerPrefs.GetInt(NoAdsKey, 0) != 0;
            set { PlayerPrefs.SetInt(NoAdsKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static bool IsDebugNoAds
        {
            get => PlayerPrefs.GetInt(DebugNoAdsKey, 0) != 0;
            set { PlayerPrefs.SetInt(DebugNoAdsKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static bool ShouldSuppressAds => IsNoAdsPurchased || IsDebugNoAds;

        public static void ResetAllPrefsForQa()
        {
            PlayerPrefs.DeleteKey(NoAdsKey);
            PlayerPrefs.DeleteKey(DebugNoAdsKey);
            PlayerPrefs.Save();
        }
    }
}
