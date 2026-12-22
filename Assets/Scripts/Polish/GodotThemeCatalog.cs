using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SortStreak.Polish
{
    public enum BoardVisualTheme
    {
        GodotFlower = 0,
        FruitSwipeArt = 1
    }

    /// <summary>
    /// Maps SortStreak color indices (0..9) and UI chrome to 100% authentic Godot Flower/Pot/Rope/UI sprites
    /// in Assets/GameArt/, with full switchable FruitSwipeArt theme (Fruits, Baskets, Ribbons, Orchard UI).
    /// </summary>
    public static class GodotThemeCatalog
    {
        // Matches SortStreak color indices:
        // 0=Blue, 1=Yellow, 2=Green, 3=Pink, 4=Purple, 5=Orange, 6=Cyan, 7=Red, 8=Lavender, 9=Teal
        public static readonly string[] ColorTokens =
        {
            "blue", "yellow", "green", "pink", "purple",
            "orange", "cyan", "red", "lavender", "teal"
        };

        // FruitSwipeArt ribbon color tokens (teal -> cream)
        private static readonly string[] FruitRibbonTokens =
        {
            "blue", "yellow", "green", "pink", "purple",
            "orange", "cyan", "red", "lavender", "cream"
        };

        public static readonly Color[] Palette =
        {
            new Color32(66, 134, 245, 255),   // 0 blue
            new Color32(255, 198, 44, 255),   // 1 yellow
            new Color32(64, 194, 110, 255),   // 2 green
            new Color32(246, 102, 160, 255),  // 3 pink
            new Color32(168, 96, 232, 255),   // 4 purple
            new Color32(250, 128, 42, 255),   // 5 orange
            new Color32(46, 198, 224, 255),   // 6 cyan
            new Color32(236, 68, 72, 255),    // 7 red
            new Color32(194, 152, 248, 255),  // 8 lavender
            new Color32(36, 174, 158, 255),   // 9 teal
        };

        // Exact mapping from SortStreak color index (0..9) -> FruitSwipeArt sprite filenames
        private static readonly string[] FruitSwipeFruitPaths =
        {
            "FruitSwipeArt/Sprites/Fruits/fruit_2_blue",
            "FruitSwipeArt/Sprites/Fruits/fruit_1_yellow",
            "FruitSwipeArt/Sprites/Fruits/fruit_3_green",
            "FruitSwipeArt/Sprites/Fruits/fruit_7_pink",
            "FruitSwipeArt/Sprites/Fruits/fruit_4_purple",
            "FruitSwipeArt/Sprites/Fruits/fruit_5_orange",
            "FruitSwipeArt/Sprites/Fruits/fruit_6_cyan",
            "FruitSwipeArt/Sprites/Fruits/fruit_0_red",
            "FruitSwipeArt/Sprites/Fruits/fruit_8_lavender",
            "FruitSwipeArt/Sprites/Fruits/fruit_9_cream"
        };

        private static readonly string[] FruitSwipeBasketPaths =
        {
            "FruitSwipeArt/Sprites/Baskets/basket_2_blue",
            "FruitSwipeArt/Sprites/Baskets/basket_1_yellow",
            "FruitSwipeArt/Sprites/Baskets/basket_3_green",
            "FruitSwipeArt/Sprites/Baskets/basket_7_pink",
            "FruitSwipeArt/Sprites/Baskets/basket_4_purple",
            "FruitSwipeArt/Sprites/Baskets/basket_5_orange",
            "FruitSwipeArt/Sprites/Baskets/basket_6_cyan",
            "FruitSwipeArt/Sprites/Baskets/basket_0_red",
            "FruitSwipeArt/Sprites/Baskets/basket_8_lavender",
            "FruitSwipeArt/Sprites/Baskets/basket_9_cream"
        };

        private static readonly Dictionary<string, Sprite> ResourceSpriteCache = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Texture2D> ResourceTextureCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        public static Sprite LoadResourceSprite(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (ResourceSpriteCache.TryGetValue(resourcePath, out var cached) && cached != null)
                return cached;

            var tex = LoadResourceTexture(resourcePath);
            Sprite sp = null;
            if (tex != null)
            {
                // Use FullRect to avoid expensive runtime Tight-mesh CPU contour tracing hitches!
                sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            }
            else
            {
                sp = Resources.Load<Sprite>(resourcePath);
            }
            if (sp != null)
                ResourceSpriteCache[resourcePath] = sp;
            return sp;
        }

        private static bool _fruitThemePrewarmed;

        /// <summary>
        /// Pre-loads & caches FruitSwipeArt sprites upfront so gameplay intro, drag, and flight
        /// run at identical silky frame times to the pre-atlased GodotFlower theme (zero runtime IO hitches).
        /// </summary>
        public static void PrewarmTheme(BoardVisualTheme theme)
        {
            if (theme != BoardVisualTheme.FruitSwipeArt || _fruitThemePrewarmed) return;
            _fruitThemePrewarmed = true;
            for (int i = 0; i < FruitSwipeFruitPaths.Length; i++) LoadResourceSprite(FruitSwipeFruitPaths[i]);
            for (int i = 0; i < FruitSwipeBasketPaths.Length; i++)
            {
                LoadResourceSprite(FruitSwipeBasketPaths[i]);
                GetHarvestSprite(i, theme);
            }
            LoadResourceSprite("FruitSwipeArt/Sprites/Baskets/basket_park");
            LoadResourceSprite("FruitSwipeArt/Sprites/UI/Finish/fruit_cart_body");
            LoadResourceSprite("FruitSwipeArt/Sprites/UI/Finish/fruit_cart_wheel");
            LoadResourceSprite("FruitSwipeArt/Sprites/UI/Finish/fruit_cart_grass");
            LoadResourceSprite("FruitSwipeArt/Sprites/UI/Finish/iq_genius_fruit");
            for (int i = 0; i < FruitRibbonTokens.Length; i++)
            {
                string t = FruitRibbonTokens[i];
                LoadResourceTexture("FruitSwipeArt/Sprites/Ropes/ribbon_" + t + "_mid");
                LoadResourceSprite("FruitSwipeArt/Sprites/Ropes/ribbon_" + t + "_top");
                LoadResourceSprite("FruitSwipeArt/Sprites/Ropes/ribbon_" + t + "_bottom");
            }
            LoadResourceTexture("FruitSwipeArt/Sprites/Ropes/ribbon_park_mid");
            LoadResourceSprite("FruitSwipeArt/Sprites/Ropes/ribbon_park_top");
            LoadResourceSprite("FruitSwipeArt/Sprites/Ropes/ribbon_park_bottom");
            LoadResourceSprite("FruitSwipeArt/Sprites/Mechanics/mystery_gift_pink");
            LoadResourceSprite("FruitSwipeArt/Sprites/Mechanics/wood_crate_shutter");
            GetBoardBackgroundSprite(theme);
            LoadResourceSprite("FruitSwipeArt/Sprites/UI/bg_home_sky_meadow");
        }

        public static Texture2D LoadResourceTexture(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (ResourceTextureCache.TryGetValue(resourcePath, out var cached) && cached != null)
                return cached;
            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex != null)
                ResourceTextureCache[resourcePath] = tex;
            return tex;
        }

        public static Sprite GetGodotSprite(params string[] keys)
        {
            var reg = PolishMaterialRegistry.Instance;
            if (reg == null || keys == null) return null;
            for (int i = 0; i < keys.Length; i++)
            {
                if (string.IsNullOrEmpty(keys[i])) continue;
                var sp = reg.GetSprite(keys[i]);
                if (sp != null) return sp;
            }
            return null;
        }

        public static Sprite GetThemeUiSprite(BoardVisualTheme theme, string godotKey, string fruitResourcePath, string fallbackGodotKey = null)
        {
            if (theme == BoardVisualTheme.FruitSwipeArt && !string.IsNullOrEmpty(fruitResourcePath))
            {
                var fsp = LoadResourceSprite(fruitResourcePath);
                if (fsp != null) return fsp;
            }
            var gsp = GetGodotSprite(godotKey, fallbackGodotKey);
            if (gsp != null) return gsp;
            return !string.IsNullOrEmpty(fruitResourcePath) ? LoadResourceSprite(fruitResourcePath) : null;
        }

        public static void ApplySprite(Image img, Sprite sp, Color fallbackColor, bool preserveAspect = false)
        {
            if (img == null) return;
            img.sprite = sp;
            img.color = sp != null ? Color.white : fallbackColor;
            img.preserveAspect = preserveAspect;
        }

        public static string TokenForColor(int colorIdx)
        {
            if (colorIdx < 0) return "park";
            return ColorTokens[colorIdx % ColorTokens.Length];
        }

        public static Color ColorForIndex(int colorIdx)
        {
            if (colorIdx < 0) return new Color32(215, 200, 180, 255);
            return Palette[colorIdx % Palette.Length];
        }

        public static Sprite GetFlowerSprite(int colorIdx, BoardVisualTheme theme = BoardVisualTheme.GodotFlower)
        {
            if (theme == BoardVisualTheme.FruitSwipeArt && colorIdx >= 0)
            {
                var sp = LoadResourceSprite(FruitSwipeFruitPaths[colorIdx % FruitSwipeFruitPaths.Length]);
                if (sp != null) return sp;
            }

            string token = TokenForColor(Mathf.Max(0, colorIdx));
            return GetGodotSprite("Sprites/juice_sort/flower_" + token, "flower_" + token);
        }

        public static Sprite GetPotSprite(int targetColorIdx, bool locked = false, BoardVisualTheme theme = BoardVisualTheme.GodotFlower)
        {
            if (theme == BoardVisualTheme.FruitSwipeArt)
            {
                string path = targetColorIdx < 0
                    ? "FruitSwipeArt/Sprites/Baskets/basket_park"
                    : FruitSwipeBasketPaths[targetColorIdx % FruitSwipeBasketPaths.Length];
                var sp = LoadResourceSprite(path);
                if (sp != null) return sp;
            }

            if (targetColorIdx < 0)
                return GetGodotSprite("Sprites/juice_sort/pot_park", "pot_park", "pot_blue");

            string token = TokenForColor(targetColorIdx);
            return GetGodotSprite("Sprites/juice_sort/pot_" + token, "pot_" + token);
        }

        public static Sprite GetHarvestSprite(int colorIdx, BoardVisualTheme theme)
        {
            if (colorIdx >= 0)
            {
                // The filenames use a different colour order from the game.
                string path = FruitSwipeBasketPaths[colorIdx % FruitSwipeBasketPaths.Length];
                var full = theme == BoardVisualTheme.FruitSwipeArt
                    ? LoadResourceSprite(path.Replace("basket_", "basket_full_"))
                    : GetGodotSprite("Sprites/juice_sort/bonsai_" + TokenForColor(colorIdx));
                if (full != null) return full;
            }
            return GetPotSprite(colorIdx, false, theme) ?? GetFlowerSprite(colorIdx, theme);
        }

        public static Texture2D GetRopeMidTexture(int targetColorIdx, BoardVisualTheme theme = BoardVisualTheme.GodotFlower)
        {
            if (theme == BoardVisualTheme.FruitSwipeArt)
            {
                string rTok = targetColorIdx < 0 ? "park" : FruitRibbonTokens[targetColorIdx % FruitRibbonTokens.Length];
                var fTex = LoadResourceTexture("FruitSwipeArt/Sprites/Ropes/ribbon_" + rTok + "_mid");
                if (fTex != null) return fTex;
            }

            var reg = PolishMaterialRegistry.Instance;
            if (reg == null) return Texture2D.whiteTexture;
            string token = targetColorIdx >= 0 ? TokenForColor(targetColorIdx) : "park";
            return reg.GetTexture("Sprites/juice_sort/rope_" + token + "_mid")
                ?? reg.GetTexture("rope_" + token + "_mid")
                ?? reg.GetTexture("rope_park_mid")
                ?? reg.GetTexture("rope_blue_mid")
                ?? Texture2D.whiteTexture;
        }

        public static Vector4 GetRopeSampleUvBounds(BoardVisualTheme theme = BoardVisualTheme.GodotFlower)
        {
            // Godot rope_*_mid.png is 60x88 with opaque body in top 76 rows (Unity V in [12/88 = 0.136 .. 1.0])
            // FruitSwipeArt ribbon_*_mid.png is 87x118 smooth satin: V=[0.03..0.92] gives continuous silk body matching bottom cap RGB!
            return theme == BoardVisualTheme.FruitSwipeArt
                ? new Vector4(0.018f, 0.03f, 0.982f, 0.92f)
                : new Vector4(0.0f, 0.16f, 1.0f, 0.98f);
        }

        public static Sprite GetRopeTopSprite(int targetColorIdx, BoardVisualTheme theme = BoardVisualTheme.GodotFlower)
        {
            if (theme == BoardVisualTheme.FruitSwipeArt)
            {
                string rTok = targetColorIdx < 0 ? "park" : FruitRibbonTokens[targetColorIdx % FruitRibbonTokens.Length];
                var sp = LoadResourceSprite("FruitSwipeArt/Sprites/Ropes/ribbon_" + rTok + "_top");
                if (sp != null) return sp;
            }
            string token = targetColorIdx >= 0 ? TokenForColor(targetColorIdx) : "park";
            return GetGodotSprite("Sprites/juice_sort/rope_" + token + "_top", "rope_" + token + "_top", "rope_park_top");
        }

        public static Sprite GetRopeBottomSprite(int targetColorIdx, BoardVisualTheme theme = BoardVisualTheme.GodotFlower)
        {
            if (theme == BoardVisualTheme.FruitSwipeArt)
            {
                string rTok = targetColorIdx < 0 ? "park" : FruitRibbonTokens[targetColorIdx % FruitRibbonTokens.Length];
                var sp = LoadResourceSprite("FruitSwipeArt/Sprites/Ropes/ribbon_" + rTok + "_bottom");
                if (sp != null) return sp;
            }
            string token = targetColorIdx >= 0 ? TokenForColor(targetColorIdx) : "park";
            return GetGodotSprite("Sprites/juice_sort/rope_" + token + "_bottom", "rope_" + token + "_bottom", "rope_park_bottom");
        }

        public static Sprite GetBoardBackgroundSprite(BoardVisualTheme theme = BoardVisualTheme.GodotFlower)
        {
            if (theme == BoardVisualTheme.FruitSwipeArt)
            {
                var picnicBg = LoadResourceSprite("FruitSwipeArt/Sprites/UI/bg_board_picnic");
                if (picnicBg != null) return picnicBg;
            }
            return GetGodotSprite("Sprites/juice_sort/gamepage_bg_leaf_shadow", "gamepage_bg_leaf_shadow")
                ?? LoadResourceSprite("FruitSwipeArt/Sprites/UI/bg_board_picnic");
        }

        public static Sprite GetHomeBackgroundSprite(BoardVisualTheme theme = BoardVisualTheme.GodotFlower)
        {
            if (theme == BoardVisualTheme.FruitSwipeArt)
            {
                var sp = LoadResourceSprite("FruitSwipeArt/Sprites/UI/bg_home_sky_meadow");
                if (sp != null) return sp;
            }
            return GetGodotSprite("common_homepage_bg", "Sprites/common_homepage_bg", "background");
        }

        public static Sprite GetBoardShelfSprite(BoardVisualTheme theme = BoardVisualTheme.GodotFlower)
        {
            // Godot's wooden hanging shelf canopy (1144x243) fits both themes cleanly; FruitSwipeArt can also use quota_shelf_panel
            var godotBoard = GetGodotSprite("Sprites/juice_sort/board", "board");
            if (theme == BoardVisualTheme.FruitSwipeArt)
            {
                var picnicShelf = LoadResourceSprite("FruitSwipeArt/Sprites/UI/quota_shelf_panel");
                return godotBoard != null ? godotBoard : picnicShelf;
            }
            return godotBoard;
        }

        public static Sprite GetChapterPaintingSprite(int chapterIndex, BoardVisualTheme theme = BoardVisualTheme.GodotFlower)
        {
            int idx = Mathf.Abs(chapterIndex) % 8;
            var sp = LoadResourceSprite($"FruitSwipeArt/Sprites/UI/home_painting_{idx}");
            if (sp != null) return sp;
            return GetGodotSprite("common_homepage_bg", "rainbow");
        }

        public static Sprite GetDropHintCircleSprite()
        {
            return GetGodotSprite("Sprites/juice_sort/drop_hint/subtle/circle", "circle", "et_glow_601");
        }

        public static Sprite GetDropHintOutlineSprite()
        {
            return GetGodotSprite("Sprites/juice_sort/drop_hint/subtle/outline", "outline");
        }

        public static Sprite GetMysterySprite(BoardVisualTheme theme = BoardVisualTheme.GodotFlower)
        {
            if (theme == BoardVisualTheme.FruitSwipeArt)
            {
                var sp = LoadResourceSprite("FruitSwipeArt/Sprites/Mechanics/mystery_gift_pink");
                if (sp != null) return sp;
            }
            return GetGodotSprite("Sprites/juice_sort/mystery_material/mystery_1", "mystery_1");
        }

        public static Sprite GetWoodLockSprite(BoardVisualTheme theme = BoardVisualTheme.GodotFlower)
        {
            if (theme == BoardVisualTheme.FruitSwipeArt)
            {
                var sp = LoadResourceSprite("FruitSwipeArt/Sprites/Mechanics/wood_crate_shutter");
                if (sp != null) return sp;
            }
            return GetGodotSprite("Sprites/juice_sort/wood_door/wood_grain", "wood_grain");
        }

        public static Sprite GetIceOverlaySprite(BoardVisualTheme theme = BoardVisualTheme.GodotFlower)
        {
            return GetGodotSprite("Sprites/juice_sort/frozen_ice_cube")
                ?? LoadResourceSprite("FruitSwipeArt/Sprites/Mechanics/ice_block_overlay");
        }

        public static Sprite GetPotIceSprite()
        {
            return GetGodotSprite("Sprites/juice_sort/sunlight_pot_ice")
                ?? LoadResourceSprite("FruitSwipeArt/Sprites/Mechanics/ice_block_overlay");
        }

        public static Sprite GetSunItemSprite()
        {
            return GetGodotSprite("Sprites/juice_sort/sunlight_sunlight");
        }

        public static Sprite GetSunPotSprite()
        {
            return GetGodotSprite("Sprites/juice_sort/sunlight_collector_body");
        }

        public static Sprite GetSpecialHaloSprite(bool sunlight, string rankIcon)
        {
            string key = sunlight ? "sunlight_sun_body_top_figma_halo" : rankIcon + "_rank_collectible_halo";
            return GetGodotSprite("Sprites/juice_sort/group_halo/" + key, "et_glow_601");
        }

        public static Sprite GetGroupHaloSprite(int colorIdx, BoardVisualTheme theme = BoardVisualTheme.GodotFlower)
        {
            if (theme == BoardVisualTheme.FruitSwipeArt)
                return GetGodotSprite("et_glow_601");
            string token = TokenForColor(Mathf.Max(0, colorIdx));
            return GetGodotSprite("Sprites/juice_sort/group_halo/flower_" + token + "_halo", "et_glow_601");
        }

        public static Sprite GetRankCollectSprite(string iconName)
        {
            if (string.IsNullOrEmpty(iconName)) iconName = "collect_item";
            return LoadResourceSprite("Rank/" + iconName) ?? LoadResourceSprite("Rank/collect_item");
        }

        public static Sprite GetRankGiftSprite(string iconName)
        {
            if (string.IsNullOrEmpty(iconName)) iconName = "elk";
            return LoadResourceSprite("Rank/gift_" + iconName) ?? GetRankCollectSprite(iconName);
        }

        public static Sprite GetRankEmptyPotSprite()
        {
            return LoadResourceSprite("Rank/gift_empty") ?? LoadResourceSprite("Rank/gift_elk");
        }

        public static Texture2D GetRankRibbonMidTexture()
        {
            return LoadResourceTexture("FruitSwipeArt/Sprites/Ropes/ribbon_event_mid");
        }

        public static Sprite GetRankRibbonTopSprite()
        {
            return LoadResourceSprite("FruitSwipeArt/Sprites/Ropes/ribbon_event_top");
        }

        public static Sprite GetRankRibbonBottomSprite()
        {
            return LoadResourceSprite("FruitSwipeArt/Sprites/Ropes/ribbon_event_bottom");
        }
    }
}
