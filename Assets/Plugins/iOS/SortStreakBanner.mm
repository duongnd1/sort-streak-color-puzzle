#if __has_include(<GoogleMobileAds/GoogleMobileAds.h>)
#import <GoogleMobileAds/GoogleMobileAds.h>

extern "C" float SortStreakBannerHeight(int width)
{
    return (float)GADCurrentOrientationAnchoredAdaptiveBannerAdSizeWithWidth(width).size.height;
}
#else
extern "C" float SortStreakBannerHeight(int width) { return 0; }
#endif
