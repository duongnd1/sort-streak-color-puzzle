#if UNITY_EDITOR || (SORTSTREAK_ADMOB && (UNITY_ANDROID || UNITY_IOS))
#define USE_MOBILE_ADS
#endif
using System;
using UnityEngine;

namespace SortStreak.Ads
{
    /// <summary>
    /// Play Mode uses Google's placeholder ads. Mobile players use the native SDK.
    /// </summary>
    public sealed partial class GodotAdManager : MonoBehaviour
    {
        public const string PosFinishAdReward = "finish_ad_reward";
        public const string PosSpecialChallenge = "special_challenge";
        public const string PosKeepStreak = "keep_streak";
        public const string PosUndo = "undo";
        public const string PosHint = "hint";
        public const string PosRope = "rope";

        private static GodotAdManager _instance;
        private AdsRemoteConfig _config;
        private float _activeBannerHeightCanvasPx;

        public static GodotAdManager Instance
        {
            get
            {
                if (_instance != null) return _instance;
                var go = new GameObject("GodotAdManager");
                _instance = go.AddComponent<GodotAdManager>();
                DontDestroyOnLoad(go);
                return _instance;
            }
        }

        public AdsRemoteConfig Config
        {
            get
            {
                if (_config == null) _config = Resources.Load<AdsRemoteConfig>("Ads/AdsConfig");
                return _config;
            }
        }

        public float ActiveBannerHeightCanvasPx => _activeBannerHeightCanvasPx;

        public event Action<float> OnBannerHeightChangedCanvasPx;
        public event Action<bool> OnAoaBackdropRequested;

        // Query the adaptive size without requesting or displaying an ad.
        public static float GetLayoutBannerHeightPixels()
        {
#if UNITY_EDITOR
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/GoogleMobileAds/Editor/Resources/PlaceholderAds/Banners/ADAPTIVE.prefab");
            var scaler = prefab != null ? prefab.GetComponent<UnityEngine.UI.CanvasScaler>() : null;
            var image = prefab != null ? prefab.GetComponentInChildren<UnityEngine.UI.Image>(true) : null;
            if (scaler != null && image != null)
                return image.rectTransform.sizeDelta.y * Screen.height / scaler.referenceResolution.y;
#elif USE_MOBILE_ADS
            try
            {
                int width = GoogleMobileAds.Api.MobileAds.Utils.GetDeviceSafeWidth();
                if (width <= 0) return 0f;
#if UNITY_ANDROID
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var adSize = new AndroidJavaClass("com.google.android.gms.ads.AdSize"))
                using (var adaptive = adSize.CallStatic<AndroidJavaObject>(
                    "getCurrentOrientationAnchoredAdaptiveBannerAdSizeWithWidth", activity, width))
                    return adaptive.Call<int>("getHeightInPixels", activity);
#elif UNITY_IOS
                return SortStreakBannerHeight(width) * GoogleMobileAds.Api.MobileAds.Utils.GetDeviceScale();
#endif
            }
            catch (Exception e) { Debug.LogWarning("[Ads] Adaptive banner measurement failed: " + e.Message); }
#endif
            return 0f;
        }

#if UNITY_IOS && USE_MOBILE_ADS && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern float SortStreakBannerHeight(int width);
#endif

        private void Awake()
        {
            if (_instance != null && _instance != this) { Destroy(gameObject); return; }
            _instance = this;
            DontDestroyOnLoad(gameObject);
#if USE_MOBILE_ADS
            StartMobileAds();
#endif
        }

        public bool CheckRewardAvailable(string position, bool allowFallback = false)
        {
            // No Ads only suppresses forced ads (banner, interstitial, app open); opt-in Rewarded Ads stay enabled.
            if (Config != null && !Config.enable_rewarded) return false;
#if USE_MOBILE_ADS
            return RewardReady;
#elif (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            return false;
#else
            return true;
#endif
        }

        public void ShowRewarded(string position, Action<bool> completed)
        {
            ShowRewarded(position, completed, null);
        }

        public void ShowRewarded(string position, Action<bool> completed, Action onLateReward = null)
        {
            if (!CheckRewardAvailable(position)) { completed?.Invoke(false); return; }
#if USE_MOBILE_ADS
            PresentReward(completed, onLateReward);
#else
            completed?.Invoke(true);
#endif
        }

        public void ShowInterstitialGameEnd(int level, Action completed) => Interstitial(level, false, completed);
        public void ShowInterstitialGameRestart(int level, Action completed) => Interstitial(level, true, completed);

        private void Interstitial(int level, bool restart, Action completed)
        {
#if USE_MOBILE_ADS
            if (TryPresentInterstitial(level, restart, completed)) return;
#endif
            completed?.Invoke();
        }

        public void HideBanner()
        {
#if USE_MOBILE_ADS
            _bannerLevel = 0;
            ReleaseBanner();
#endif
            SetBannerHeight(0f);
        }

        private void SetBannerHeight(float height)
        {
            if (Mathf.Approximately(height, _activeBannerHeightCanvasPx)) return;
            _activeBannerHeightCanvasPx = height;
            OnBannerHeightChangedCanvasPx?.Invoke(height);
        }
        public void NotifyLevelWon(int level) { }
        public void TrackPropGetFromAd(string prop, int amount, int stockAfterGrant) { }

        public void SyncGamePageBanner(int level, bool specialPlaying, int maxRows)
        {
            TryShowCollapsibleBanner(level, "game_page");
        }

        public void TryShowCollapsibleBanner(int level, string placement)
        {
            if (GodotAdPolicy.ShouldSuppressAds) { HideBanner(); return; }
#if USE_MOBILE_ADS
            _bannerLevel = level;
            RefreshBanner();
#endif
        }

        public void TryShowAppOpenOnLaunch(int level, Action completed = null, float maxWaitSec = 3.5f)
        {
#if USE_MOBILE_ADS
            StartCoroutine(LaunchAd(level, completed, maxWaitSec));
            return;
#else
            OnAoaBackdropRequested?.Invoke(false);
            completed?.Invoke();
#endif
        }

        public bool TryGetNativeAd(out NativeAdPayload payload)
        {
            payload = default;
            return Config != null && Config.enable_native && !GodotAdPolicy.ShouldSuppressAds;
        }
    }

    public readonly struct NativeAdPayload
    {
        public readonly string Headline;
        public readonly string Body;
        public readonly string CallToAction;
        public NativeAdPayload(string headline, string body, string callToAction)
        {
            Headline = headline; Body = body; CallToAction = callToAction;
        }
    }
}
