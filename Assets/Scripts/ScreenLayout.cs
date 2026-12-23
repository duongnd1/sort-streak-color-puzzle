using System;
using UnityEngine;

namespace SortStreak
{
    public struct ScreenLayout
    {
        public const float Width = 420f;
        public const float Height = 740f;
        private const float MaxAdaptiveWidth = 540f;
        private const float MaxAdaptiveHeight = 1040f;
        private const float BannerUnits = 64f;

        public float Scale;
        public float CanvasWidth;
        public float CanvasHeight;
        public Rect Canvas;
        public Rect BannerPixels;
        public Rect FullScreenLogical;

        public struct PlayfieldMetrics
        {
            public Rect BackButton;
            public Rect SettingsButton;
            public Rect LevelPlaque;
            public Rect CoinPill;
            public Rect QuotaShelf;
            public Rect QuotaCounter;
            public Rect CanopyBar;
            public Rect ToolbarArea;
            public float PlayLeft;
            public float PlayWidth;
            public float PotTopY;
            public float RopeTopY;
            public float PlayBottomY;
            public float ColumnWidth;
            public float FlowerDiameter;
            public float SlotStep;
        }

        public static float ExtraHeight(float canvasHeight) { return Math.Max(0f, canvasHeight - Height); }
        public static float BoardTop(float canvasHeight) { return 278f + ExtraHeight(canvasHeight) * 0.20f; }
        public static float BoardHeight(float canvasHeight) { return 244f + ExtraHeight(canvasHeight) * 0.58f; }
        public static float ToolbarTop(float canvasHeight) { return canvasHeight - 96f; }

        public static float FlowerDiameter(float columnWidth, float columnHeight, int maxCapacity)
        {
            float shortestStep = Math.Min(53f, (columnHeight - 79f) / Math.Max(1, maxCapacity));
            return Math.Min(columnWidth - 8f, shortestStep + 2f);
        }

        public static PlayfieldMetrics ComputePlayfield(float canvasW, float canvasH, int columnCount, int maxCapacity)
        {
            var m = new PlayfieldMetrics();
            float extraH = Mathf.Max(0f, canvasH - Height);

            // Zone 1: Header Bar (guaranteed >=12u safe gap across 420..540 width)
            m.BackButton = new Rect(14f, 16f, 48f, 48f);
            m.SettingsButton = new Rect(68f, 18f, 44f, 44f);
            float plaqueW = Mathf.Clamp(canvasW * 0.41f, 170f, 206f);
            m.LevelPlaque = new Rect((canvasW - plaqueW) * 0.5f, 12f, plaqueW, 54f);
            m.CoinPill = new Rect(canvasW - 112f, 19f, 98f, 42f);

            // Zone 2: Top-Arch Quota Shelf
            float shelfW = Mathf.Min(400f, canvasW - 20f);
            float shelfY = 76f + Mathf.Min(14f, extraH * 0.06f);
            m.QuotaShelf = new Rect((canvasW - shelfW) * 0.5f, shelfY, shelfW, 88f);
            m.QuotaCounter = new Rect(m.QuotaShelf.center.x - 52f, shelfY + 5f, 104f, 24f);

            // Zone 5: Bottom-Anchored Booster Dock (inside SafeArea, above optional Banner)
            float dockW = Mathf.Min(396f, canvasW - 24f);
            float dockY = canvasH - 88f;
            m.ToolbarArea = new Rect((canvasW - dockW) * 0.5f, dockY, dockW, 76f);

            // Zone 3: Flex-Grow Playfield (auto-fits 4..9 columns and 3..8 capacity with clean clearance below QuotaShelf)
            m.PotTopY = m.QuotaShelf.yMax + 22f + Mathf.Min(26f, extraH * 0.12f);
            m.PlayBottomY = m.ToolbarArea.y - 12f;
            m.CanopyBar = new Rect(4f, m.PotTopY + 42f, canvasW - 8f, 42f);
            m.RopeTopY = m.PotTopY + 55f;

            int cols = Mathf.Max(3, columnCount);
            int cap = Mathf.Max(3, maxCapacity);
            m.PlayWidth = Mathf.Min(504f, canvasW - 18f);
            m.PlayLeft = (canvasW - m.PlayWidth) * 0.5f;
            m.ColumnWidth = m.PlayWidth / cols;

            // Ensure even maxCap=8 flowers + bottom vine tip fit comfortably above PlayBottomY on 16:9
            float availRopeSpan = Mathf.Max(136f, m.PlayBottomY - m.RopeTopY - 26f);
            m.SlotStep = Mathf.Clamp(availRopeSpan / cap, 32f, 51f);
            m.FlowerDiameter = Mathf.Clamp(Mathf.Min(m.ColumnWidth - 6f, m.SlotStep + 2f), 26f, 48f);
            return m;
        }

        public static Rect BoosterSlot(Rect toolbarArea, int index, int total = 4)
        {
            float size = Mathf.Min(74f, (toolbarArea.width - (total - 1) * 14f) / total);
            float step = (toolbarArea.width - size) / Mathf.Max(1, total - 1);
            float x = toolbarArea.x + index * step;
            float y = toolbarArea.center.y - size * 0.5f;
            return new Rect(x, y, size, size);
        }

        public static ScreenLayout Calculate(Rect safe, bool showBanner, int nativeBannerHeight)
        {
            return Calculate(safe, Screen.width, Screen.height, showBanner, nativeBannerHeight);
        }

        public static ScreenLayout Calculate(Rect safe, float screenW, float screenH, bool showBanner, int nativeBannerHeight)
        {
            showBanner = showBanner && nativeBannerHeight <= safe.height * 0.35f;
            float scaledBanner = showBanner ? BannerUnits : 0f;
            float nativeHeight = showBanner ? Math.Max(0, nativeBannerHeight) : 0f;
            if (safe.height <= nativeHeight)
                nativeHeight = 0f;

            float availH = Math.Max(1f, safe.height - nativeHeight);
            float scaleByW = safe.width / Width;
            float scaleByH = Math.Min(safe.height / (Height + scaledBanner), availH / Height);
            float scale = Math.Min(scaleByW, scaleByH);

            float bannerHeight = showBanner ? Math.Max(nativeHeight, scaledBanner * scale) : 0f;
            float usableH = Math.Max(1f, safe.height - bannerHeight);

            // Adaptive width for tablets / foldables (420u on phones, widens up to 540u on 4:3 iPads)
            float canvasW = scale > 0f ? Mathf.Clamp(safe.width / scale, Width, MaxAdaptiveWidth) : Width;
            // Adaptive height for tall 19.5:9 / 20:9 / 21:9 phones (740u up to 1040u so bottom dock hugs SafeArea)
            float canvasH = scale > 0f ? Mathf.Clamp(usableH / scale, Height, MaxAdaptiveHeight) : Height;

            float contentWidth = canvasW * scale;
            float contentHeight = canvasH * scale;
            float x = safe.x + (safe.width - contentWidth) * 0.5f;
            float y = safe.y + bannerHeight + (usableH - contentHeight) * 0.5f;

            // Compute Full-Bleed logical rectangle covering 100% of physical screen (0..screenW, 0..screenH)
            Rect fullLogical;
            if (scale > 0f)
            {
                float topOriginY = screenH - (y + contentHeight);
                fullLogical = new Rect(-x / scale, -topOriginY / scale, screenW / scale, screenH / scale);
            }
            else
            {
                fullLogical = new Rect(0f, 0f, Width, Height);
            }

            return new ScreenLayout
            {
                Scale = scale,
                CanvasWidth = canvasW,
                CanvasHeight = canvasH,
                Canvas = new Rect(x, y, contentWidth, contentHeight),
                BannerPixels = showBanner ? new Rect(safe.x, safe.y, safe.width, bannerHeight) : new Rect(),
                FullScreenLogical = fullLogical
            };
        }
    }
}
