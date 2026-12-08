#if SORTSTREAK_ADMOB
using System;
using GoogleMobileAds.Api;
using UnityEngine;

namespace SortStreak
{
    public sealed class GoogleRewardedVideoSource : RewardedVideoSource
    {
        [SerializeField] private string androidAdUnit;
        [SerializeField] private string iosAdUnit;

        private RewardedAd ad;
        private bool initialized;
        private bool loading;
        private bool showing;
        private float retryAt;

        public override bool IsReady { get { return !showing && ad != null && ad.CanShowAd(); } }

        private string Unit
        {
            get
            {
#if UNITY_ANDROID
                return androidAdUnit;
#else
                return iosAdUnit;
#endif
            }
        }

        private void Start()
        {
            if (!Application.isMobilePlatform || Application.isEditor || string.IsNullOrWhiteSpace(Unit)) return;
            MobileAds.RaiseAdEventsOnUnityMainThread = true;
            MobileAds.Initialize(status => { if (this != null) initialized = true; });
        }

        private void Update()
        {
            if (!initialized || showing || loading || IsReady || Time.unscaledTime < retryAt)
                return;

            if (ad != null) ad.Destroy();
            ad = null;

            loading = true;
            RewardedAd.Load(Unit, new AdRequest(), (loaded, error) =>
            {
                if (this == null)
                {
                    if (loaded != null) loaded.Destroy();
                    return;
                }
                loading = false;
                ad = error == null ? loaded : null;
                if (error != null && loaded != null) loaded.Destroy();
                retryAt = Time.unscaledTime + 30;
            });
        }

        public override void Show(Action<bool> completed)
        {
            if (!IsReady)
            {
                completed(false);
                return;
            }

            showing = true;
            RewardedAd shown = ad;
            ad = null;
            bool earned = false;
            bool resolved = false;
            Action finish = () =>
            {
                if (resolved) return;
                resolved = true;
                showing = false;
                retryAt = Time.unscaledTime;
                shown.Destroy();
                completed(earned);
            };
            shown.OnAdFullScreenContentClosed += finish;
            shown.OnAdFullScreenContentFailed += error => finish();
            try { shown.Show(reward => earned = true); }
            catch
            {
                finish();
            }
        }

        private void OnDestroy()
        {
            if (ad != null) ad.Destroy();
        }
    }
}
#endif
