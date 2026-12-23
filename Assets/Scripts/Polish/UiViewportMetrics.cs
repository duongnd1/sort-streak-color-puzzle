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
        /// Guaranteed minimum bottom safe reserve (11% of screen height) across ALL UI screens
        /// so bottom banners, collapsible ads, and OS gesture bars never overlap interactive controls.
        /// </summary>
        public const float MinBottomReserveRatio = 0.11f;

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
                ? Mathf.Max(rawBottom, canvasH * MinBottomReserveRatio)
                : rawBottom;
            topSafe = ((sh - yMax) / sh) * canvasH;
        }

        /// <summary>
        /// Returns bottom dock clearance that guarantees at least 11% screen height WITHOUT double-stacking
        /// an active banner on top of the 11% reserve (only expands further if rawBottom + banner exceeds 11%).
        /// </summary>
        public static float ComputeBottomDockPad(RectTransform anyChildOrRoot, float activeBannerCanvasPx)
        {
            GetSafeInsets(anyChildOrRoot, out _, out float canvasH, out _, out float rawBottom, out _, out _, includeBottomReserve: false);
            return Mathf.Max(rawBottom + Mathf.Max(0f, activeBannerCanvasPx), canvasH * MinBottomReserveRatio);
        }

        public static float ComputeSafeFitScale(
            RectTransform anyChildOrRoot,
            float contentWidth,
            float contentHeight,
            float fillRatio,
            out Vector2 safeCenterOffset)
        {
            GetSafeInsets(anyChildOrRoot, out float cw, out float ch, out float top, out float bot, out float left, out float right);
            float safeW = Mathf.Max(200f, cw - left - right);
            float safeH = Mathf.Max(200f, ch - top - bot);
            safeCenterOffset = new Vector2((left - right) * 0.5f, (bot - top) * 0.5f);
            float sx = (safeW * fillRatio) / Mathf.Max(1f, contentWidth);
            float sy = (safeH * fillRatio) / Mathf.Max(1f, contentHeight);
            return Mathf.Clamp(Mathf.Min(sx, sy), 0.45f, 1.0f);
        }
    }
}
