using UnityEngine;
using UnityEngine.UI;

namespace SortStreak.Polish
{
    /// <summary>
    /// 1:1 Unity port of Godot's UiMetrics + stretch/aspect=expand:
    /// - Keeps a guaranteed minimum 1080x1920 logical canvas on ALL aspect ratios:
    ///   * Tall phones (18:9, 19.5:9, 20:9, 21:9): matches Width (1080), expands Height vertically.
    ///   * Wide phones / Tablets (3:4, 4:3, foldables): matches Height (1920), expands Width horizontally.
    /// - Converts Screen.safeArea (notches, punch-hole cameras, Dynamic Island, Android gesture pill)
    ///   directly into Canvas UI units so top headers, bottom docks, and modals never clip.
    /// </summary>
    public static class UiViewportMetrics
    {
        public const float ReferenceWidth = 1080f;
        public const float ReferenceHeight = 1920f;
        public const float ReferenceAspect = ReferenceWidth / ReferenceHeight; // 0.5625 (9:16)

        /// <summary>
        /// Convert the physical bottom margin to the current layout's coordinate space.
        /// </summary>
        public const float MinBottomPixels = 75f;
        public const float BoosterCenter = 108f;
        // Includes space for the price pill that extends below the circular button.
        private const float DockGap = 22f;
        public static float BannerSlot { get; private set; } = 162f;

        public static void InitializeBannerSlot()
        {
            GetCanvasSize(null, out _, out float canvasHeight);
            string key = $"SortStreak.AdaptiveBanner.v1.{Application.platform}.{Screen.width}x{Screen.height}.{Mathf.RoundToInt(Screen.dpi)}";
            float pixels = PlayerPrefs.GetFloat(key, 0f);
            if (!(pixels > 0f && pixels < Screen.height * .35f))
            {
                pixels = Ads.GodotAdManager.GetLayoutBannerHeightPixels();
                if (!(pixels > 0f && pixels < Screen.height * .35f))
                {
                    // Do not persist an estimate if the native SDK is unavailable.
                    BannerSlot = 162f;
                    return;
                }
                PlayerPrefs.SetFloat(key, pixels);
                PlayerPrefs.Save();
            }
            BannerSlot = Mathf.Ceil(pixels * canvasHeight / Mathf.Max(1, Screen.height));
        }
        public static float BottomReserve(float layoutHeight) =>
            MinBottomPixels * layoutHeight / Mathf.Max(1, Screen.height);

        public static void ApplyExpandScaler(CanvasScaler scaler)
        {
            if (scaler == null) return;
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;

            float sw = Mathf.Max(1f, Screen.width);
            float sh = Mathf.Max(1f, Screen.height);
            float aspect = sw / sh;
            // Tall narrow phones (aspect <= 9:16) -> match width (0f) so 1080-wide UI NEVER clips horizontally.
            // Tablets / wider aspect (aspect > 9:16) -> match height (1f) so 1920-tall UI NEVER clips vertically.
            scaler.matchWidthOrHeight = aspect <= ReferenceAspect ? 0f : 1f;
        }

        public static void GetCanvasSize(RectTransform anyChildOrRoot, out float canvasW, out float canvasH)
        {
            if (anyChildOrRoot != null)
            {
                var canvas = anyChildOrRoot.GetComponentInParent<Canvas>();
                if (canvas != null)
                {
                    var rootRt = canvas.rootCanvas.GetComponent<RectTransform>();
                    if (rootRt != null && rootRt.rect.width > 10f && rootRt.rect.height > 10f)
                    {
                        canvasW = rootRt.rect.width;
                        canvasH = rootRt.rect.height;
                        return;
                    }
                }
            }

            float sw = Mathf.Max(1f, Screen.width);
            float sh = Mathf.Max(1f, Screen.height);
            float aspect = sw / sh;
            if (aspect <= ReferenceAspect)
            {
                canvasW = ReferenceWidth;
                canvasH = ReferenceWidth / Mathf.Max(0.25f, aspect);
            }
            else
            {
                canvasH = ReferenceHeight;
                canvasW = ReferenceHeight * aspect;
            }
        }

        public static void GetSafeInsets(
            RectTransform anyChildOrRoot,
            out float canvasW,
            out float canvasH,
            out float topSafe,
            out float bottomSafe,
            out float leftSafe,
            out float rightSafe,
            bool includeBottomReserve = true)
        {
            GetCanvasSize(anyChildOrRoot, out canvasW, out canvasH);
            float sw = Mathf.Max(1f, Screen.width);
            float sh = Mathf.Max(1f, Screen.height);
            Rect safe = Screen.safeArea;

            // Clamp defensively in case a buggy Android OEM reports out-of-bounds safeArea
            float xMin = Mathf.Clamp(safe.xMin, 0f, sw * 0.25f);
            float xMax = Mathf.Clamp(safe.xMax, sw * 0.75f, sw);
            float yMin = Mathf.Clamp(safe.yMin, 0f, sh * 0.25f);
            float yMax = Mathf.Clamp(safe.yMax, sh * 0.75f, sh);

            leftSafe = (xMin / sw) * canvasW;
            rightSafe = ((sw - xMax) / sw) * canvasW;
            float rawBottom = (yMin / sh) * canvasH;
            bottomSafe = includeBottomReserve
                ? Mathf.Max(rawBottom, BottomReserve(canvasH))
                : rawBottom;
            topSafe = ((sh - yMax) / sh) * canvasH;
        }

        /// <summary>
        /// The safe area and banner share the minimum margin.
        /// </summary>
        public static float ComputeBottomDockPad(RectTransform anyChildOrRoot)
        {
            GetSafeInsets(anyChildOrRoot, out _, out float canvasH, out _, out float rawBottom, out _, out _, includeBottomReserve: false);
            return Mathf.Max(rawBottom + BannerSlot + DockGap, BottomReserve(canvasH));
        }

        public static float BottomActionCenter => ComputeBottomDockPad(null) + BoosterCenter;

        public static float ComputeSafeFitScale(
            RectTransform anyChildOrRoot,
            float contentWidth,
            float contentHeight,
            float fillRatio,
            out Vector2 safeCenterOffset)
        {
            GetSafeInsets(anyChildOrRoot, out float cw, out float ch, out float top, out _, out float left, out float right);
            float bot = ComputeBottomDockPad(anyChildOrRoot);
            float safeW = Mathf.Max(200f, cw - left - right);
            float safeH = Mathf.Max(200f, ch - top - bot);
            safeCenterOffset = new Vector2((left - right) * 0.5f, (bot - top) * 0.5f);
            float sx = (safeW * fillRatio) / Mathf.Max(1f, contentWidth);
            float sy = (safeH * fillRatio) / Mathf.Max(1f, contentHeight);
            return Mathf.Clamp(Mathf.Min(sx, sy), 0.45f, 1.0f);
        }
    }
}
