#if UNITY_EDITOR || (SORTSTREAK_ADMOB && (UNITY_ANDROID || UNITY_IOS))
using System;
using System.Collections;
using GoogleMobileAds.Api;
using GoogleMobileAds.Common;
using SortStreak.Polish;
using UnityEngine;
#if SORTSTREAK_FIREBASE_REMOTE_CONFIG && UNITY_ANDROID && !UNITY_EDITOR
using Firebase;
using Firebase.RemoteConfig;
#endif

namespace SortStreak.Ads
{
    public sealed partial class GodotAdManager
    {
        private AdMobTestConfig _ads = new AdMobTestConfig();
        private RewardedAd _reward;
        private InterstitialAd _inter;
        private AppOpenAd _open;
        private BannerView _banner;
        private bool _ready, _showing, _launchFinished, _loadingReward, _loadingInter, _collapsible;
        private int _bannerLevel;
        private float _startedAt, _retryReward, _retryInter, _retryBanner;
        private float _lastFullScreen = float.NegativeInfinity;
        private bool RewardReady => _ads.Reward && !_showing && _reward != null && _reward.CanShowAd();
        private bool InterEnabled => (_ads.OnEnd || _ads.OnRestart) && (Config == null || Config.enable_interstitials);

        private void StartMobileAds()
        {
            _startedAt = Time.realtimeSinceStartup;
#if SORTSTREAK_FIREBASE_REMOTE_CONFIG && UNITY_ANDROID && !UNITY_EDITOR
            ReadRemoteConfig();
#endif
            // All unit IDs are restricted to the sample publisher in AdMobTestConfig.
            // Always initialize SDK even when No Ads is owned so opt-in Rewarded Ads remain available.
            MobileAds.Initialize(status => Main(() =>
            {
                if (this == null || status == null) return;
                _ready = true;
                if (!_launchFinished && _ads.Open && !GodotAdPolicy.ShouldSuppressAds)
                {
                    AppOpenAd.Load(_ads.OpenId, new AdRequest(), (ad, error) => Main(() =>
                    {
                        if (this == null || _launchFinished || error != null || !_ads.Open || GodotAdPolicy.ShouldSuppressAds) ad?.Destroy();
                        else _open = ad;
                    }));
                }
                StartCoroutine(MaintainAds());
            }));
        }

        private static void Main(Action action) => MobileAdsEventExecutor.ExecuteInUpdate(action);

#if SORTSTREAK_FIREBASE_REMOTE_CONFIG && UNITY_ANDROID && !UNITY_EDITOR
        // Unity's synchronization context resumes these awaits on the game thread.
        // Activated values survive offline launches. A slow fetch never blocks gameplay.
        private async void ReadRemoteConfig()
        {
            try
            {
                var status = await FirebaseApp.CheckAndFixDependenciesAsync();
                if (this == null || status != DependencyStatus.Available) return;
                var remote = FirebaseRemoteConfig.DefaultInstance;
                ApplyRemote(remote);
                await remote.FetchAsync(TimeSpan.FromMinutes(1));
                if (this != null && await remote.ActivateAsync() && this != null) ApplyRemote(remote);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Ads] Using cached or local test settings. " + ex.Message);
            }
        }

        private void ApplyRemote(FirebaseRemoteConfig remote)
        {
            var values = remote.AllValues;
            _ads = new AdMobTestConfig(key => values.TryGetValue(key, out var value) ? value.StringValue : null);
            if (!_ads.Reward) { _reward?.Destroy(); _reward = null; }
            if (!InterEnabled) { _inter?.Destroy(); _inter = null; }
            RefreshBanner();
        }
#endif

        private IEnumerator MaintainAds()
        {
            var tick = new WaitForSecondsRealtime(1f);
            while (this != null && gameObject != null)
            {
                float now = Time.realtimeSinceStartup;
                bool suppressForced = GodotAdPolicy.ShouldSuppressAds;

                // Opt-in Rewarded Ads stay available even when No Ads is owned.
                if (!_showing && _ads.Reward && !_loadingReward && now >= _retryReward
                    && (Config == null || Config.enable_rewarded) && !RewardReady)
                {
                    _reward?.Destroy();
                    _reward = null;
                    _loadingReward = true;
                    RewardedAd.Load(_ads.RewardedId, new AdRequest(), (ad, error) => Main(() =>
                    {
                        _loadingReward = false;
                        if (this == null || error != null || !_ads.Reward)
                        {
                            ad?.Destroy();
                            _retryReward = Time.realtimeSinceStartup + 30f;
                            return;
                        }
                        _reward = ad;
                    }));
                }

                if (suppressForced)
                {
                    if (_banner != null || _activeBannerHeightCanvasPx > 0f) HideBanner();
                    if (_inter != null) { _inter.Destroy(); _inter = null; }
                    if (_open != null) { _open.Destroy(); _open = null; }
                }
                else
                {
                    if (!_showing && InterEnabled && !_loadingInter && now >= _retryInter
                        && (_inter == null || !_inter.CanShowAd()))
                    {
                        _inter?.Destroy();
                        _inter = null;
                        _loadingInter = true;
                        InterstitialAd.Load(_ads.InterstitialId, new AdRequest(), (ad, error) => Main(() =>
                        {
                            _loadingInter = false;
                            if (this == null || error != null || !InterEnabled || GodotAdPolicy.ShouldSuppressAds)
                            {
                                ad?.Destroy();
                                _retryInter = Time.realtimeSinceStartup + 30f;
                                return;
                            }
                            _inter = ad;
                        }));
                    }
                    if (_bannerLevel > 0 && _banner == null) RefreshBanner();
                }

                yield return tick;
            }
        }

        private void PresentReward(Action<bool> completed, Action onLateReward)
        {
            var ad = _reward;
            _reward = null;
            _showing = true;
            bool earned = false, finished = false;
            void Finish()
            {
                if (finished) return;
                finished = true;
                _showing = false;
                ad.Destroy();
                if (_ads.ResetAfterReward) _lastFullScreen = Time.realtimeSinceStartup;
                completed?.Invoke(earned);
            }
            ad.OnAdFullScreenContentClosed += () => Main(Finish);
            ad.OnAdFullScreenContentFailed += error => Main(Finish);
            try
            {
                ad.Show(reward => Main(() =>
                {
                    if (earned) return;
                    earned = true;
                    if (finished) onLateReward?.Invoke();
                }));
            }
            catch (Exception ex) { Debug.LogWarning(ex.Message); Finish(); }
        }

        private bool TryPresentInterstitial(int level, bool restart, Action completed)
        {
            float now = Time.realtimeSinceStartup;
            if (GodotAdPolicy.ShouldSuppressAds || _showing || !InterEnabled || _inter == null
                || !_inter.CanShowAd() || !_ads.AllowsInterstitial(level, restart, now - _startedAt, now - _lastFullScreen))
                return false;
            PresentInterstitial(completed);
            return true;
        }

        private void PresentInterstitial(Action completed)
        {
            var ad = _inter;
            _inter = null;
            _showing = true;
            bool finished = false;
            void Finish()
            {
                if (finished) return;
                finished = true;
                _showing = false;
                _lastFullScreen = Time.realtimeSinceStartup;
                ad.Destroy();
                completed?.Invoke();
            }
            ad.OnAdFullScreenContentClosed += () => Main(Finish);
            ad.OnAdFullScreenContentFailed += error => Main(Finish);
            try { ad.Show(); }
            catch (Exception ex) { Debug.LogWarning(ex.Message); Finish(); }
        }

        private IEnumerator LaunchAd(int level, Action completed, float maxWait)
        {
            bool Eligible() => !_launchFinished && !_showing && _ads.Open && level >= _ads.OpenLevel
                && !GodotAdPolicy.ShouldSuppressAds;
            float deadline = Time.realtimeSinceStartup + Mathf.Max(0, maxWait);
            while (Eligible() && _open == null && Time.realtimeSinceStartup < deadline) yield return null;
            var ad = _open;
            _open = null;
            bool canShow = Eligible() && ad != null && ad.CanShowAd();
            _launchFinished = true;
            if (!canShow)
            {
                ad?.Destroy();
                completed?.Invoke();
                yield break;
            }
            _showing = true;
            OnAoaBackdropRequested?.Invoke(true);
            bool finished = false;
            void Finish()
            {
                if (finished) return;
                finished = true;
                _showing = false;
                _lastFullScreen = Time.realtimeSinceStartup;
                ad.Destroy();
                OnAoaBackdropRequested?.Invoke(false);
                completed?.Invoke();
            }
            ad.OnAdFullScreenContentClosed += () => Main(Finish);
            ad.OnAdFullScreenContentFailed += error => Main(Finish);
            try { ad.Show(); }
            catch (Exception ex) { Debug.LogWarning(ex.Message); Finish(); }
        }

        private void RefreshBanner()
        {
            if (!_ready || _bannerLevel <= 0) return;
            if (GodotAdPolicy.ShouldSuppressAds || !_ads.Banner || _bannerLevel < _ads.BannerLevel)
            {
                ReleaseBanner();
                return;
            }
            bool collapse = _ads.Collapse && _bannerLevel >= _ads.CollapseLevel;
            if (_banner != null && _collapsible == collapse) return;
            if (Time.realtimeSinceStartup < _retryBanner) return;
            ReleaseBanner();
            _collapsible = collapse;
            var size = AdSize.GetCurrentOrientationAnchoredAdaptiveBannerAdSizeWithWidth(AdSize.FullWidth);
            var banner = new BannerView(collapse ? _ads.CollapseId : _ads.BannerId, size, AdPosition.Bottom);
            _banner = banner;
            banner.OnBannerAdLoaded += () => Main(() =>
            {
                if (this == null || banner != _banner) return;
                UiViewportMetrics.GetCanvasSize(null, out _, out float height);
                SetBannerHeight(banner.GetHeightInPixels() * height / Mathf.Max(1, Screen.height));
            });
            banner.OnBannerAdLoadFailed += error => Main(() =>
            {
                if (this == null || banner != _banner) return;
                _retryBanner = Time.realtimeSinceStartup + 30f;
                ReleaseBanner();
            });
            var request = new AdRequest();
            if (collapse) request.Extras.Add("collapsible", "bottom");
            banner.LoadAd(request);
        }

        private void ReleaseBanner()
        {
            _banner?.Destroy();
            _banner = null;
            SetBannerHeight(0f);
        }

        private void DisposeAds()
        {
            _ready = false;
            _reward?.Destroy();
            _reward = null;
            _inter?.Destroy();
            _inter = null;
            _open?.Destroy();
            _open = null;
            _banner?.Destroy();
            _banner = null;
        }

        private void OnDestroy()
        {
            if (_instance == this) DisposeAds();
        }
    }
}
#endif
