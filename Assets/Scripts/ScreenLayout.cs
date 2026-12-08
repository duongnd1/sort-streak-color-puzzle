using System;
using UnityEngine;

namespace SortStreak
{
    internal struct ScreenLayout
    {
        internal const float Width = 420;
        internal const float Height = 740;
        private const float BannerUnits = 64;

        internal float Scale;
        internal float CanvasHeight;
        internal Rect Canvas;
        internal Rect BannerPixels;

        internal static float ExtraHeight(float canvasHeight) { return Math.Max(0, canvasHeight - Height); }
        internal static float BoardTop(float canvasHeight) { return 278 + ExtraHeight(canvasHeight) * 0.20f; }
        internal static float BoardHeight(float canvasHeight) { return 244 + ExtraHeight(canvasHeight) * 0.58f; }
        internal static float ToolbarTop(float canvasHeight) { return canvasHeight - 100; }

        internal static float FlowerDiameter(float columnWidth, float columnHeight, int maxCapacity)
        {
            float shortestStep = Math.Min(53, (columnHeight - 79) / maxCapacity);
            return Math.Min(columnWidth - 8, shortestStep + 2);
        }

        internal static ScreenLayout Calculate(Rect safe, bool showBanner, int nativeBannerHeight)
        {
            // An oversized native banner must not shrink the playable UI to an unusable size.
            showBanner = showBanner && nativeBannerHeight <= safe.height * 0.35f;
            float scaledBanner = showBanner ? BannerUnits : 0;
            float nativeHeight = showBanner ? Math.Max(0, nativeBannerHeight) : 0;
            if (safe.height <= nativeHeight)
                nativeHeight = 0;

            float scale = Math.Min(safe.width / Width, safe.height / (Height + scaledBanner));
            scale = Math.Min(scale, (safe.height - nativeHeight) / Height);
            float bannerHeight = Math.Max(nativeHeight, scaledBanner * scale);
            float contentHeight = Math.Min(safe.height - bannerHeight, 940 * scale);
            float contentWidth = Width * scale;
            float x = safe.x + (safe.width - contentWidth) / 2;
            float y = safe.y + bannerHeight + (safe.height - bannerHeight - contentHeight) / 2;

            return new ScreenLayout
            {
                Scale = scale,
                CanvasHeight = scale > 0 ? contentHeight / scale : Height,
                Canvas = new Rect(x, y, contentWidth, contentHeight),
                BannerPixels = showBanner ? new Rect(safe.x, safe.y, safe.width, bannerHeight) : new Rect()
            };
        }
    }
}
