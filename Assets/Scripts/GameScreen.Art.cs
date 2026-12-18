using System.Collections.Generic;
using UnityEngine;

namespace SortStreak
{
    public sealed partial class GameScreen
    {
        private static readonly Color Cream = new Color32(252, 246, 227, 255);
        private static readonly Color Biscuit = new Color32(226, 188, 134, 255);
        private static readonly Color Cocoa = new Color32(96, 58, 22, 255);
        private static readonly Color Toast = new Color32(116, 208, 42, 255);
        private static readonly Color Honey = new Color32(255, 198, 52, 255);
        private static readonly Color Terracotta = new Color32(244, 106, 78, 255);
        private static readonly Color Shade = new Color32(52, 36, 18, 58);

        private static readonly Color PlayBlue = new Color32(26, 136, 242, 255);
        private static readonly Color SkyBlue = new Color32(78, 196, 255, 255);
        private static readonly Color GoldEdge = new Color32(138, 214, 48, 255);
        private static readonly Color BarkInk = new Color32(84, 48, 20, 255);
        private static readonly Color PillInk = new Color32(134, 76, 26, 255);

        private Font botanicalFont;
        private Texture2D flowers;
        private Texture2D sky;
        private Texture2D gardenSky;
        private Texture2D apkHomeBg;
        private Texture2D fsHomeMeadowHills;
        private Texture2D picnicAvatars;
        private Texture2D fsHomeSettingsBtn;
        private Texture2D fsHomeCoinPill;
        private Texture2D fsHomeGiftPill;
        private Texture2D fsHomeGiftFill;
        private Texture2D fsHomePuzzleFrame;
        private Texture2D fsHomePuzzleGridBg;
        private Texture2D fsHomePuzzleGridOverlay;
        private Texture2D homeSheet;
        private Texture2D fsHomeWorldHeader;
        private Texture2D apkBoardBg;
        private Texture2D[] apkFlowers;
        private Texture2D[] apkPots;
        private Texture2D[] apkFullPots;

        // Skin 0: Satin Swallowtail Ribbons (default matching Art goc!)
        private Texture2D[] apkRopeTop;
        private Texture2D[] apkRopeMid;
        private Texture2D[] apkRopeBot;
        private Texture2D apkRopeParkTop, apkRopeParkMid, apkRopeParkBot;

        // Skin 1: Twisted Candy Cords
        private Texture2D[] fsCordTop;
        private Texture2D[] fsCordMid;
        private Texture2D[] fsCordBot;
        private Texture2D fsCordParkTop, fsCordParkMid, fsCordParkBot;

        // 3D 5-Petal Capacity Knots
        private Texture2D[] fsKnots;
        private Texture2D fsKnotPark;

        // Event Gift Box System (rank_collectible)
        private Texture2D fsEventRibbonTop, fsEventRibbonMid, fsEventRibbonBot;
        private Texture2D fsGiftBoxOpen;
        private Texture2D[] fsGiftBoxClosed;
        private Texture2D[] fsEventSweets;

        private Texture2D apkPotPark;
        private Texture2D apkMysteryFlower;
        private Texture2D fsMysteryPink, fsMysteryYellow;
        private Texture2D apkIceCube;
        private Texture2D fsBasketFrozen;
        private Texture2D apkWoodLockFrame;
        private Texture2D apkWoodLockLeft;
        private Texture2D apkWoodLockRight;
        private Texture2D apkWoodLockClasp;
        private Texture2D apkShelfBoard;
        private Texture2D fsShelfBunnyHappy;
        private Texture2D fsShelfBunnySurprised;
        private Texture2D apkQuotaBarBg;
        private Texture2D apkQuotaSlotEmpty;
        private Texture2D apkBackIcon;
        private Texture2D apkBtnUndo, apkBtnUndoDis;
        private Texture2D apkBtnHint, apkBtnHintDis;
        private Texture2D apkBtnRope, apkBtnRopeDis;
        private Texture2D apkBtnRestart, apkBtnRestartDis;
        private Texture2D apkBtnPrimary;
        private Texture2D apkBtnSecondary;
        private Texture2D apkBtnOrange;
        private Texture2D apkBtnRed;
        private Texture2D fsBtnPink, fsBtnYellow, fsBtnPurple, fsBtnGrey;
        private Texture2D apkCardCream;
        private Texture2D apkBtnClose;
        private Texture2D fsBtnCloseGreen;
        private Texture2D apkDialogBg;
        private Texture2D fsPopupHeaderRibbon;
        private Texture2D fsSoftRadialShadow;
        private Texture2D apkCircleGreen, apkCircleGrey;
        private Texture2D fsToggleOn, fsToggleOff;
        private Texture2D apkSoundOn, apkSoundOff;
        private Texture2D apkVibOn, apkVibOff;
        private Texture2D fsIconMusic, fsIconPlay, fsIconMenu, fsIconStar, fsIconHeart;
        private Texture2D apkLevelPlaque;
        private Texture2D apkFireIcon;
        private Texture2D apkLogo;
        private Texture2D apkNavRoundBg;
        private Texture2D apkSettingsIcon;
        private Texture2D apkCoinPill;
        private Texture2D apkCoinIcon;
        private Texture2D fsCoinStack, fsStarGold, fsStarSilver;
        private Texture2D apkHexFrame;
        private Texture2D apkHexGrid;
        private Texture2D apkHexMask;
        private Texture2D[] fsHexBadges;
        private Texture2D[] fsSagaWorlds;
        private Texture2D[] fsSagaWorldsBlur;
        private Texture2D fsPedestalBlue, fsPedestalPink, fsPedestalHard;
        private Texture2D fsHotAirBalloon;
        private Texture2D fsGirlWave, fsGirlSmile, fsGirlCheer, fsGirlShocked, fsGirlCry;
        private Texture2D fsGirlBunnyVictory;
        private Texture2D fsVictoryCart;
        private Texture2D fsVictoryStars;
        private Texture2D fsIqGauge, fsIqBarEmpty, fsIqBarHalf, fsIqBarFull;
        private Texture2D[] fsPraiseBanners;
        private Texture2D[] fsConfettiParticles;
        private Texture2D apkColHighlightGreen;
        private Texture2D apkColHighlightRed;
        private Texture2D apkColMarkTick;
        private Texture2D apkColMarkCross;
        private Texture2D apkFlowerAura;
        private Texture2D fsStarburstRing;
        private Texture2D apkGuideGlove;
        private bool apkArtLoaded;

        private readonly Dictionary<int, Color32[]> readableTexCache = new Dictionary<int, Color32[]>();
        private readonly Dictionary<long, Texture2D> nineSliceCache = new Dictionary<long, Texture2D>();

        private static readonly string[] ApkColorNames = {
            "red", "yellow", "blue", "green", "purple",
            "orange", "cyan", "pink", "lavender", "cream"
        };

        /// <summary>
        /// Loads from the new FruitSwipeArt pack first; keeps BotanicalArt & ApkAssets intact as backup fallback.
        /// </summary>
        private static Texture2D LoadFruitSwipeTex(string fruitSwipeRel, string botanicalBackup = null, string apkBackup = null)
        {
            var tex = Resources.Load<Texture2D>("FruitSwipeArt/Sprites/" + fruitSwipeRel);
#if UNITY_EDITOR
            if (tex == null)
                tex = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(
                    "Assets/Resources/FruitSwipeArt/Sprites/" + fruitSwipeRel + ".png");
#endif
            if (tex == null && !string.IsNullOrEmpty(botanicalBackup))
                tex = Resources.Load<Texture2D>("BotanicalArt/Sprites/" + botanicalBackup);
            if (tex == null && !string.IsNullOrEmpty(apkBackup))
                tex = Resources.Load<Texture2D>("ApkAssets/Sprites/" + apkBackup);
            return tex;
        }

        private void EnsureApkArt()
        {
            if (apkArtLoaded) return;
            apkArtLoaded = true;

            apkHomeBg = LoadFruitSwipeTex("UI/bg_home_sky_meadow", "bg_garden_home", "common_homepage_bg");
            apkBoardBg = LoadFruitSwipeTex("UI/bg_board_picnic", "bg_garden_board", "juice_sort/board");
            fsHomeMeadowHills = LoadFruitSwipeTex("UI/bg_home_meadow_hills");
            fsHomeSettingsBtn = LoadFruitSwipeTex("UI/home_settings_btn");
            fsHomeCoinPill = LoadFruitSwipeTex("UI/home_coin_pill");
            fsHomeGiftPill = LoadFruitSwipeTex("UI/home_gift_pill");
            fsHomeGiftFill = LoadFruitSwipeTex("UI/home_gift_fill");
            fsHomePuzzleFrame = LoadFruitSwipeTex("UI/home_puzzle_frame");
            fsHomePuzzleGridBg = LoadFruitSwipeTex("UI/home_puzzle_grid_bg");
            fsHomePuzzleGridOverlay = LoadFruitSwipeTex("UI/home_puzzle_grid_overlay");
            homeSheet = LoadFruitSwipeTex("UI/home_picnic_sheet");
            fsHomeWorldHeader = LoadFruitSwipeTex("UI/home_world_header");
            apkBackIcon = LoadFruitSwipeTex("UI/ic_back_arrow", "ic_back", "juice_sort/ic_back");
            apkShelfBoard = LoadFruitSwipeTex("Ropes/shelf_board", "vine_canopy_bar", "juice_sort/progress_pot_board");
            fsShelfBunnyHappy = LoadFruitSwipeTex("Mascots/bunny_peek_happy");
            fsShelfBunnySurprised = LoadFruitSwipeTex("Mascots/bunny_peek_surprised");

            apkQuotaBarBg = LoadFruitSwipeTex("UI/quota_shelf_panel", "quota_shelf_toptab", "juice_sort/quota_bar_bg");
            apkQuotaSlotEmpty = LoadFruitSwipeTex("Baskets/quota_basket_empty", "quota_slot_empty", "juice_sort/quota_slot_empty");
            apkLevelPlaque = LoadFruitSwipeTex("UI/header_wood_plaque", "level_plaque_floral");

            apkPotPark = LoadFruitSwipeTex("Baskets/basket_park", "pot_park", "juice_sort/pot_park");
            apkRopeParkTop = LoadFruitSwipeTex("Ropes/ribbon_park_top", "vine_park_top", "juice_sort/rope_park_top");
            apkRopeParkMid = LoadFruitSwipeTex("Ropes/ribbon_park_mid", "vine_park_mid", "juice_sort/rope_park_mid");
            apkRopeParkBot = LoadFruitSwipeTex("Ropes/ribbon_park_bottom", "vine_park_bottom", "juice_sort/rope_park_bottom");

            fsCordParkTop = LoadFruitSwipeTex("Ropes/rope_park_top");
            fsCordParkMid = LoadFruitSwipeTex("Ropes/rope_park_mid");
            fsCordParkBot = LoadFruitSwipeTex("Ropes/rope_park_bottom");
            fsKnotPark = LoadFruitSwipeTex("Ropes/knot_park");

            // Event Gift Box & Royal Red-Gold Ribbon
            fsEventRibbonTop = LoadFruitSwipeTex("Ropes/ribbon_event_top");
            fsEventRibbonMid = LoadFruitSwipeTex("Ropes/ribbon_event_mid");
            fsEventRibbonBot = LoadFruitSwipeTex("Ropes/ribbon_event_bottom");
            fsGiftBoxOpen = LoadFruitSwipeTex("EventGift/gift_box_open");
            string[] giftCols = { "0_red", "1_green", "2_yellow", "3_blue", "4_orange" };
            fsGiftBoxClosed = new Texture2D[giftCols.Length];
            for (int g = 0; g < giftCols.Length; g++)
                fsGiftBoxClosed[g] = LoadFruitSwipeTex("EventGift/gift_box_closed_" + giftCols[g]);

            string[] sweetNames = {
                "0_strawberry_cake", "1_swirl_lollipop", "2_rainbow_pop", "3_star_candy", "4_sprinkle_ball"
            };
            fsEventSweets = new Texture2D[sweetNames.Length];
            for (int s = 0; s < sweetNames.Length; s++)
                fsEventSweets[s] = LoadFruitSwipeTex("EventGift/event_sweet_" + sweetNames[s]);

            // Special Mechanics
            apkMysteryFlower = LoadFruitSwipeTex("Mechanics/mystery_gift_purple", "mystery_bud", "juice_sort/gp_flower_question");
            fsMysteryPink = LoadFruitSwipeTex("Mechanics/mystery_gift_pink");
            fsMysteryYellow = LoadFruitSwipeTex("Mechanics/mystery_gift_yellow");
            apkIceCube = LoadFruitSwipeTex("Mechanics/ice_block_overlay", "ice_crystal", "juice_sort/frozen_ice_cube");
            fsBasketFrozen = LoadFruitSwipeTex("Mechanics/basket_frozen");
            apkWoodLockFrame = LoadFruitSwipeTex("Mechanics/wood_crate_shutter", "trellis_lock_frame", "juice_sort/wood_door/frame");
            apkWoodLockClasp = LoadFruitSwipeTex("Mechanics/gold_padlock", "trellis_lock_seal", "juice_sort/wood_door/clasp");

            // Boosters
            apkBtnUndo = LoadFruitSwipeTex("UI/booster_undo", "booster_undo", "prop_btn_undo");
            apkBtnUndoDis = LoadFruitSwipeTex("UI/booster_undo_dis", "booster_undo_disabled", "prop_btn_undo_disabled");
            apkBtnHint = LoadFruitSwipeTex("UI/booster_hint", "booster_hint", "prop_btn_hint");
            apkBtnHintDis = LoadFruitSwipeTex("UI/booster_hint_dis", "booster_hint_disabled", "prop_btn_hint_disabled");
            apkBtnRope = LoadFruitSwipeTex("UI/booster_rope", "booster_vine", "prop_btn_rope");
            apkBtnRopeDis = LoadFruitSwipeTex("UI/booster_rope_dis", "booster_vine_disabled", "prop_btn_rope_disabled");
            apkBtnRestart = LoadFruitSwipeTex("UI/booster_restart", "booster_restart", "juice_sort/reset_icon_bg");
            apkBtnRestartDis = LoadFruitSwipeTex("UI/booster_restart_dis", "booster_restart_disabled");

            // Glossy Candy Pill Buttons
            apkBtnPrimary = LoadFruitSwipeTex("UI/btn_pill_green", "btn_cta_green", "common_btn_bg_primary");
            apkBtnSecondary = LoadFruitSwipeTex("UI/btn_pill_blue", "btn_cta_blue", "common_btn_bg_secondary");
            apkBtnOrange = LoadFruitSwipeTex("UI/btn_pill_orange", "btn_cta_amber", "btn_primary_bg_orange");
            apkBtnRed = LoadFruitSwipeTex("UI/btn_pill_red", "btn_cta_coral", "btn_red_bg");
            fsBtnPink = LoadFruitSwipeTex("UI/btn_pill_pink");
            fsBtnYellow = LoadFruitSwipeTex("UI/btn_pill_yellow");
            fsBtnPurple = LoadFruitSwipeTex("UI/btn_pill_purple");
            fsBtnGrey = LoadFruitSwipeTex("UI/btn_pill_grey");

            // 2-Layer Separated Popup System + Soft Drag Shadow
            apkCardCream = LoadFruitSwipeTex("UI/card_cream_inner", "btn_card_cream");
            apkBtnClose = LoadFruitSwipeTex("UI/btn_round_close", "btn_close_red", "common_btn_close_red");
            fsBtnCloseGreen = LoadFruitSwipeTex("UI/btn_round_close_green");
            apkDialogBg = LoadFruitSwipeTex("UI/popup_card_cream_lime", "dialog_wood_floral", "common_dialog_bg");
            fsPopupHeaderRibbon = LoadFruitSwipeTex("UI/popup_header_ribbon");
            fsSoftRadialShadow = LoadFruitSwipeTex("UI/soft_radial_shadow");

            // Toggles & White UI Icons
            fsToggleOn = LoadFruitSwipeTex("UI/toggle_on");
            fsToggleOff = LoadFruitSwipeTex("UI/toggle_off");
            apkCircleGreen = LoadFruitSwipeTex("UI/toggle_on", "toggle_circle_on", "common_btn_cricle_green");
            apkCircleGrey = LoadFruitSwipeTex("UI/toggle_off", "toggle_circle_off", "common_btn_cricle_grey");
            apkSoundOn = LoadFruitSwipeTex("UI/ic_sound", "ic_sound_on", "ic_sounds_on");
            apkSoundOff = LoadFruitSwipeTex("UI/ic_sound", "ic_sound_off", "ic_sounds_off");
            fsIconMusic = LoadFruitSwipeTex("UI/ic_music");
            fsIconPlay = LoadFruitSwipeTex("UI/ic_play");
            fsIconMenu = LoadFruitSwipeTex("UI/ic_menu");
            fsIconStar = LoadFruitSwipeTex("UI/ic_star");
            fsIconHeart = LoadFruitSwipeTex("UI/ic_heart");
            apkFireIcon = LoadFruitSwipeTex("UI/ic_warning_wood", "ic_fire", "common_btn_fire_white");

            // Header, Logo, Coins & Avatars
            apkLogo = LoadFruitSwipeTex("UI/game_logo", "logo_sort_and_bloom", "splash_logo");
            apkNavRoundBg = LoadFruitSwipeTex("UI/btn_round_blue", "btn_round_blue", "common_nav_round_bg");
            apkSettingsIcon = LoadFruitSwipeTex("UI/ic_gear", "ic_settings", "common_setting");
            picnicAvatars = LoadFruitSwipeTex("UI/picnic_avatars");

            apkCoinPill = LoadFruitSwipeTex("UI/coin_pill_cream", "coin_pill_glass", "game_coin_pill_bg");
            apkCoinIcon = LoadFruitSwipeTex("UI/coin", "coin_flower_gold", "game_coin_icon");
            fsCoinStack = LoadFruitSwipeTex("UI/coin_stack");
            fsStarGold = LoadFruitSwipeTex("UI/star_gold");
            fsStarSilver = LoadFruitSwipeTex("UI/star_silver");

            // Hexagon Mosaic, 6 Saga Worlds & 3D Level Pedestals
            apkHexFrame = LoadFruitSwipeTex("UI/home_hex_frame", "hex_garden_frame", "home_hex_hex_frame");
            apkHexGrid = LoadFruitSwipeTex("UI/home_hex_grid", "hex_garden_grid", "home_hex_hex_grid_shadow");
            apkHexMask = LoadFruitSwipeTex("UI/home_hex_mask", "hex_garden_mask", "home_hex_hex_mask");

            string[] hexNames = { "0_beach", "1_meadow", "2_candyland", "3_snow", "4_lagoon", "5_crystal" };
            fsHexBadges = new Texture2D[6];
            fsSagaWorlds = new Texture2D[8];
            fsSagaWorldsBlur = new Texture2D[6];
            for (int w = 0; w < 6; w++)
            {
                fsHexBadges[w] = LoadFruitSwipeTex("UI/hex_scene_" + hexNames[w]);
                fsSagaWorlds[w] = LoadFruitSwipeTex("UI/saga_world_" + w);
                fsSagaWorldsBlur[w] = LoadFruitSwipeTex("UI/saga_world_blur_" + w);
            }

            for (int w = 6; w < fsSagaWorlds.Length; w++)
                fsSagaWorlds[w] = LoadFruitSwipeTex("UI/saga_world_" + w);

            fsPedestalBlue = LoadFruitSwipeTex("UI/pedestal_cleared_blue");
            fsPedestalPink = LoadFruitSwipeTex("UI/pedestal_current_pink");
            fsPedestalHard = LoadFruitSwipeTex("UI/pedestal_hard_gold");

            // Mascots, IQ Gauge & 3-Tier Picnic Victory Cart
            fsHotAirBalloon = LoadFruitSwipeTex("Mascots/hot_air_balloon");
            fsGirlWave = LoadFruitSwipeTex("Mascots/girl_wave");
            fsGirlSmile = LoadFruitSwipeTex("Mascots/girl_smile");
            fsGirlCheer = LoadFruitSwipeTex("Mascots/girl_cheer");
            fsGirlShocked = LoadFruitSwipeTex("Mascots/girl_shocked");
            fsGirlCry = LoadFruitSwipeTex("Mascots/girl_cry");
            fsGirlBunnyVictory = LoadFruitSwipeTex("Mascots/girl_and_bunny_victory");
            fsVictoryCart = LoadFruitSwipeTex("UI/victory_picnic_cart");
            fsVictoryStars = LoadFruitSwipeTex("UI/victory_three_stars");

            fsIqGauge = LoadFruitSwipeTex("UI/iq_genius_gauge");
            fsIqBarEmpty = LoadFruitSwipeTex("UI/iq_bar_empty");
            fsIqBarHalf = LoadFruitSwipeTex("UI/iq_bar_half");
            fsIqBarFull = LoadFruitSwipeTex("UI/iq_bar_full");

            // VFX Praise Banners & Particles
            string[] praiseNames = {
                "nice", "great", "amazing", "excellent", "incredible",
                "legendary", "unstoppable", "smart_move", "perfect_match"
            };
            fsPraiseBanners = new Texture2D[praiseNames.Length];
            for (int p = 0; p < praiseNames.Length; p++)
                fsPraiseBanners[p] = LoadFruitSwipeTex("VFX/praise_" + praiseNames[p]);

            string[] partNames = {
                "part_ribbon_blue", "part_ribbon_orange", "part_confetti_pink",
                "part_confetti_gold", "part_star_3d", "part_sparkle_4pt"
            };
            fsConfettiParticles = new Texture2D[partNames.Length];
            for (int pt = 0; pt < partNames.Length; pt++)
                fsConfettiParticles[pt] = LoadFruitSwipeTex("VFX/" + partNames[pt]);

            // Board Interaction Indicators
            apkColHighlightGreen = LoadFruitSwipeTex("UI/col_capsule_green", "col_capsule_green", "juice_sort/gp_col_highlight_green");
            apkColHighlightRed = LoadFruitSwipeTex("UI/col_capsule_red", "col_capsule_red");
            apkColMarkTick = LoadFruitSwipeTex("UI/mark_tick", "mark_tick", "juice_sort/gp_col_mark_tick");
            apkColMarkCross = LoadFruitSwipeTex("UI/mark_cross", "mark_cross", "juice_sort/gp_col_mark_cross");
            apkFlowerAura = LoadFruitSwipeTex("VFX/selection_ring", "flower_aura_sparkle", "juice_sort/sunlight_collected_halo_main");
            fsStarburstRing = LoadFruitSwipeTex("VFX/starburst_ring");
            apkGuideGlove = LoadFruitSwipeTex("UI/hand_pointer", "guide_glove_hand");

            // 10 Fruits, 10 Empty Baskets, 10 Full Overflowing Baskets, 10 Satin Ribbons, 10 Candy Cords, 10 3D Knots
            int n = ApkColorNames.Length;
            apkFlowers = new Texture2D[n];
            apkPots = new Texture2D[n];
            apkFullPots = new Texture2D[n];
            apkRopeTop = new Texture2D[n];
            apkRopeMid = new Texture2D[n];
            apkRopeBot = new Texture2D[n];
            fsCordTop = new Texture2D[n];
            fsCordMid = new Texture2D[n];
            fsCordBot = new Texture2D[n];
            fsKnots = new Texture2D[n];

            for (int i = 0; i < n; i++)
            {
                string c = ApkColorNames[i];
                string idxPrefix = i + "_" + c;
                apkFlowers[i] = LoadFruitSwipeTex("Fruits/fruit_" + idxPrefix, "flower_" + c, "juice_sort/flower_" + c);
                apkPots[i] = LoadFruitSwipeTex("Baskets/basket_" + idxPrefix, "pot_" + c, "juice_sort/pot_" + c);
                apkFullPots[i] = LoadFruitSwipeTex("Baskets/basket_full_" + idxPrefix);
                apkRopeTop[i] = LoadFruitSwipeTex("Ropes/ribbon_" + c + "_top", "vine_" + c + "_top", "juice_sort/rope_" + c + "_top");
                apkRopeMid[i] = LoadFruitSwipeTex("Ropes/ribbon_" + c + "_mid", "vine_" + c + "_mid", "juice_sort/rope_" + c + "_mid");
                apkRopeBot[i] = LoadFruitSwipeTex("Ropes/ribbon_" + c + "_bottom", "vine_" + c + "_bottom", "juice_sort/rope_" + c + "_bottom");
                fsCordTop[i] = LoadFruitSwipeTex("Ropes/rope_" + c + "_top");
                fsCordMid[i] = LoadFruitSwipeTex("Ropes/rope_" + c + "_mid");
                fsCordBot[i] = LoadFruitSwipeTex("Ropes/rope_" + c + "_bottom");
                fsKnots[i] = LoadFruitSwipeTex("Ropes/knot_" + c);
            }
        }

#if UNITY_EDITOR
        public int PreviewSkin = -1;
#endif
        private int ActiveRopeSkinMode
        {
            get
            {
#if UNITY_EDITOR
                if (PreviewSkin >= 0) return PreviewSkin;
#endif
                return PlayerPrefs.GetInt("SortStreak.RopeSkinMode", 0) % 3;
            }
            set
            {
                PlayerPrefs.SetInt("SortStreak.RopeSkinMode", Mathf.Clamp(value, 0, 2));
                PlayerPrefs.Save();
            }
        }

        private void ClearArtCaches()
        {
            foreach (var kv in nineSliceCache)
            {
                if (kv.Value != null)
                {
                    if (Application.isPlaying) Destroy(kv.Value);
                    else DestroyImmediate(kv.Value);
                }
            }
            nineSliceCache.Clear();
            readableTexCache.Clear();
        }

        private static Rect PressVisualRect(Rect rect, bool enabled = true)
        {
            if (!enabled || !GUI.enabled || !InputStateIsPressed) return rect;
            Event ev = Event.current;
            if (ev != null && rect.Contains(InputPressOrigin) && rect.Contains(ev.mousePosition))
            {
                float sw = Mathf.Round(rect.width * 0.96f);
                float sh = Mathf.Round(rect.height * 0.96f);
                return new Rect(
                    Mathf.Round(rect.center.x - sw * 0.5f),
                    Mathf.Round(rect.center.y - sh * 0.5f + 1f),
                    sw, sh);
            }
            return rect;
        }

        private static bool InputStateIsPressed;
        private static Vector2 InputPressOrigin;

        private static Texture2D Gradient(Color bottom, Color middle, Color top)
        {
            var texture = new Texture2D(1, 96, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < texture.height; y++)
            {
                float t = y / (texture.height - 1f);
                texture.SetPixel(0, y, t < 0.5f ? Color.Lerp(bottom, middle, t * 2)
                    : Color.Lerp(middle, top, t * 2 - 1));
            }
            texture.Apply(false, true);
            return texture;
        }

        private void DrawPaper()
        {
            EnsureApkArt();
            bool onBoard = flow.CurrentPage == Page.Board || (verifiedPreview != null && !mainExpansionPicker && !pilotPicker);
            Rect full = fullScreenLogical.width > 0f ? fullScreenLogical : new Rect(0, 0, canvasWidth, canvasHeight);

            // In Saga Chapters Picker, draw soft-focus blurred Saga World scenery so 3D level pedestals pop with zero distraction!
            if (mainExpansionPicker && fsSagaWorldsBlur != null && fsSagaWorldsBlur.Length > 0)
            {
                Texture2D worldBg = fsSagaWorldsBlur[Mathf.Abs(mainExpansionPage) % fsSagaWorldsBlur.Length];
                if (worldBg != null)
                {
                    GUI.DrawTexture(full, worldBg, ScaleMode.ScaleAndCrop, false);
                    Fill(full, new Color(1f, 0.98f, 0.92f, 0.32f), 0f);
                    return;
                }
            }

            Texture2D bg = onBoard ? apkBoardBg : apkHomeBg;
            if (bg != null)
            {
                GUI.DrawTexture(full, bg, ScaleMode.ScaleAndCrop, false);
                // On wide tablets, foldables & landscape screens, anchor the lush green daisy hills along the bottom edge
                if (fsHomeMeadowHills != null && ((!onBoard && full.width > full.height * 0.62f) || (onBoard && full.width > full.height * 0.88f)))
                {
                    float hillH = onBoard
                        ? Mathf.Clamp(full.height * 0.16f, 96f, 148f)
                        : Mathf.Clamp(full.height * 0.30f, 180f, 260f);
                    GUI.DrawTexture(new Rect(full.x, full.yMax - hillH, full.width, hillH),
                        fsHomeMeadowHills, ScaleMode.StretchToFill, true);
                }
                return;
            }
            if (!onBoard && gardenSky == null)
                gardenSky = Gradient(new Color32(106, 198, 48, 255), new Color32(156, 228, 255, 255),
                    new Color32(72, 186, 255, 255));
            if (onBoard && sky == null)
                sky = Gradient(new Color32(245, 235, 206, 255), new Color32(253, 247, 230, 255),
                    new Color32(122, 208, 255, 255));
            GUI.DrawTexture(full, onBoard ? sky : gardenSky, ScaleMode.StretchToFill, false);
        }

        /// <summary>
        /// Draws the authentic 2-Layer Fruit Swipe Popup (9-Slice Cream+Lime body card + unstretched Coral-Orange Riveted Ribbon Header!).
        /// Never squashes the header regardless of dialog height!
        /// </summary>
        private void DrawFruitSwipePopup(Rect card, string title, out Rect closeRect, bool showClose = true, Texture2D topMascot = null)
        {
            EnsureApkArt();
            // Soft outer drop shadow under popup card
            Fill(new Rect(card.x + 3f, card.y + 8f, card.width - 6f, card.height), new Color(0.12f, 0.16f, 0.08f, 0.28f), 28f);

            if (apkDialogBg != null)
                DrawNineSliceBox(card, apkDialogBg, 34f);
            else
                Surface(card, GoldEdge, Cream, 26f);

            // Optional expressive Mascot peeking above the header ribbon!
            if (topMascot != null)
            {
                float mh = 86f;
                float mw = mh * ((float)topMascot.width / Mathf.Max(1, topMascot.height));
                GUI.DrawTexture(new Rect(card.center.x - mw * 0.5f, card.y - mh + 18f, mw, mh),
                    topMascot, ScaleMode.ScaleToFit, true);
            }

            // Layer 2: Unstretched Coral-Orange Riveted Ribbon straddling top edge of card!
            float ribW = Mathf.Min(card.width + 22f, 396f);
            float ribH = ribW * (156f / 585f);
            Rect ribRect = new Rect(card.center.x - ribW * 0.5f, card.y - ribH * 0.28f, ribW, ribH);
            // First cover the green card border directly behind the center of the ribbon with cream so green never peeks below the curved ribbon arch!
            Fill(new Rect(card.x + 18f, card.y + 8f, card.width - 36f, 28f), Cream, 8f);
            if (fsPopupHeaderRibbon != null)
                GUI.DrawTexture(ribRect, fsPopupHeaderRibbon, ScaleMode.StretchToFill, true);
            else
                Surface(ribRect, new Color32(176, 52, 32, 255), Terracotta, 22f);

            if (!string.IsNullOrEmpty(title))
            {
                OutlinedText(new Rect(ribRect.x + 36f, ribRect.y + 4f, ribRect.width - 72f, ribRect.height * 0.68f),
                    title, 25, Color.white, new Color32(146, 40, 20, 235));
            }

            closeRect = new Rect(card.xMax - 36f, card.y - 16f, 44f, 44f);
            if (showClose)
            {
                Texture2D closeTex = fsBtnCloseGreen != null ? fsBtnCloseGreen : apkBtnClose;
                if (closeTex != null)
                    GUI.DrawTexture(PressVisualRect(closeRect), closeTex, ScaleMode.ScaleToFit, true);
            }
        }

        private bool RoundAction(Rect rect, string glyph, Color face)
        {
            Rect drawR = PressVisualRect(rect);
            Surface(drawR, Color.white, face, drawR.width * 0.5f);
            Text(drawR, glyph, 24, face == Cream ? PlayBlue : Color.white, true, TextAnchor.MiddleCenter);
            return ClickButton(rect);
        }

        private bool ClickButton(Rect hitRect, bool enabled = true)
        {
            if (!enabled) return false;
            float hw = Mathf.Max(48f, hitRect.width);
            float hh = Mathf.Max(48f, hitRect.height);
            Rect touch = new Rect(hitRect.center.x - hw * 0.5f, hitRect.center.y - hh * 0.5f, hw, hh);
            if (GUI.Button(touch, GUIContent.none, GUIStyle.none))
            {
                PlaySfx(buttonTone != null ? buttonTone : moveTone, 0.55f);
                HapticFeedback.LightTick();
                return true;
            }
            return false;
        }

        private bool ToolButton(Rect rect, string glyph, string title, bool enabled, bool primary = false, int badgeCount = -99)
        {
            EnsureApkArt();
            Rect vRect = PressVisualRect(rect, enabled);
            Texture2D iconTex = null;
            int resolvedBadge = badgeCount;

            if(glyph=="fill")
                {
                var bg=enabled?fillBack:fillBackDisabled;
                if(bg) GUI.DrawTexture(vRect,bg,ScaleMode.ScaleToFit,true);
                iconTex=badgeCount==-1 ? fillLocked : enabled ? fillActive : fillDisabled;
            }
            else if (glyph == "↶")
            {
                iconTex = enabled ? apkBtnUndo : apkBtnUndoDis;
                if (resolvedBadge == -99) resolvedBadge = -2;
            }
            else if (glyph == "?")
            {
                iconTex = enabled ? apkBtnHint : apkBtnHintDis;
                if (resolvedBadge == -99) resolvedBadge = -2;
            }
            else if (glyph == "+")
            {
                iconTex = enabled ? apkBtnRope : apkBtnRopeDis;
                if (resolvedBadge == -99) resolvedBadge = enabled ? 1 : 0;
            }
            else if (glyph == "↻")
            {
                iconTex = enabled ? apkBtnRestart : apkBtnRestartDis;
                if (resolvedBadge == -99) resolvedBadge = -1;
            }

            if (iconTex != null)
            {
                // Highlight ring when Out of Moves suggests "+1 Ribbon"
                if (primary && enabled && apkFlowerAura != null)
                {
                    GUI.DrawTexture(new Rect(vRect.x - 6f, vRect.y - 6f, vRect.width + 12f, vRect.height + 12f),
                        apkFlowerAura, ScaleMode.ScaleToFit, true);
                }
                GUI.DrawTexture(vRect, iconTex, ScaleMode.ScaleToFit, true);
                if (resolvedBadge != -1)
                {
                    Rect badge = new Rect(vRect.xMax - 25f, vRect.yMax - 21f, 25f, 20f);
                    if (resolvedBadge == -3 || resolvedBadge == -5) badge = new Rect(vRect.xMax - 50f, vRect.yMax - 21f, 50f, 20f);
                    Color badgeCol = enabled && resolvedBadge != 0
                        ? (Color)new Color32(244, 106, 78, 255)
                        : (Color)new Color32(128, 138, 146, 235);
                    Surface(badge, Color.white, badgeCol, 10f);
                    string bText = resolvedBadge == -3 ? RibbonPrice : resolvedBadge == -4 ? "★" :
                        resolvedBadge == -2 ? "∞" : resolvedBadge.ToString();
                    if (resolvedBadge == -5) bText = Coins(glyph=="fill"?RewardEconomy.FillPrice:RewardEconomy.HintPrice);
                    Text(badge, bText, resolvedBadge == -5 ? 9 : 12, Color.white, true, TextAnchor.MiddleCenter);
                }
                return ClickButton(rect, enabled);
            }

            Color face = primary ? PlayBlue : enabled ? Cream : (Color)new Color32(215, 225, 223, 255);
            Surface(vRect, Color.white, face, 17);
            Color ink = primary ? Color.white : enabled ? PlayBlue : Muted;
            Text(new Rect(vRect.x, vRect.y + 4, vRect.width, 31), glyph, 24, ink, true, TextAnchor.MiddleCenter);
            Text(new Rect(vRect.x, vRect.y + 34, vRect.width, 22), title, 12, ink, true, TextAnchor.MiddleCenter);
            return ClickButton(rect, enabled);
        }

        private float DrawWordmark(float y, float maxWidth = 0f)
        {
            EnsureApkArt();
            float w = maxWidth > 0f ? maxWidth : Mathf.Min(256f, canvasWidth - 84f);
            float aspect = apkLogo != null ? ((float)apkLogo.height / Mathf.Max(1, apkLogo.width)) : (436f / 860f);
            float h = Mathf.Round(w * aspect);
            Rect r = new Rect(Mathf.Round((canvasWidth - w) * 0.5f), Mathf.Round(y), Mathf.Round(w), h);
            if (apkLogo != null)
            {
                GUI.DrawTexture(r, apkLogo, ScaleMode.StretchToFill, true);
                return h;
            }
            Surface(r, Cream, Terracotta, 34);
            ShadowText(r, "FRUIT STREAK", 30, Color.white);
            return h;
        }

        private bool DrawApkAvatarButton(Rect rect)
        {
            EnsureApkArt();
            Rect v = PressVisualRect(rect);
            DrawPicnicAvatar(v,SelectedAvatar);
            return ClickButton(rect);
        }

        const int PicnicAvatarCount=20;
        const string PicnicAvatarKey="SortStreak.AvatarIdx";
        int SelectedAvatar => Mathf.Clamp(PlayerPrefs.GetInt(PicnicAvatarKey,PlayerPrefs.GetInt(AvatarKey)),0,PicnicAvatarCount-1);

        void DrawPicnicAvatar(Rect rect,int index)
        {
            EnsureApkArt();
            if (!picnicAvatars) return;
            // Original 2720×1530 atlas, five columns, four rows, transparent gutters.
            float x=340+510*(index%5), y=210+370*(index/5);
            GUI.DrawTextureWithTexCoords(rect,picnicAvatars,new Rect((x-178)/2720f,1-(y+178)/1530f,356/2720f,356/1530f),true);
        }

        private bool DrawApkBackButton(Rect rect)
        {
            EnsureApkArt();
            Rect v = PressVisualRect(rect);
            if (apkNavRoundBg != null)
                GUI.DrawTexture(v, apkNavRoundBg, ScaleMode.ScaleToFit, true);
            else
                Surface(v, Color.white, PlayBlue, v.width * 0.5f);
            if (apkBackIcon != null)
            {
                Rect iconRect = new Rect(v.x + v.width * 0.22f, v.y + v.height * 0.22f,
                    v.width * 0.56f, v.height * 0.56f);
                GUI.DrawTexture(iconRect, apkBackIcon, ScaleMode.ScaleToFit, true);
            }
            return ClickButton(rect);
        }

        private bool DrawApkSettingsButton(Rect rect)
        {
            EnsureApkArt();
            Rect v = PressVisualRect(rect);
            if (fsHomeSettingsBtn != null)
            {
                GUI.DrawTexture(v, fsHomeSettingsBtn, ScaleMode.ScaleToFit, true);
                return ClickButton(rect);
            }
            if (apkNavRoundBg != null)
                GUI.DrawTexture(v, apkNavRoundBg, ScaleMode.ScaleToFit, true);
            else
                Surface(v, Color.white, PlayBlue, v.width * 0.5f);
            if (apkSettingsIcon != null)
            {
                Rect iconRect = new Rect(v.x + v.width * 0.22f, v.y + v.height * 0.22f,
                    v.width * 0.56f, v.height * 0.56f);
                GUI.DrawTexture(iconRect, apkSettingsIcon, ScaleMode.ScaleToFit, true);
            }
            return ClickButton(rect);
        }

        private static float MapNineSliceAxis(float p, float total, float cap, float uSplit)
        {
            if (total <= 0.001f) return 0.5f;
            if (cap <= 0.001f) return Mathf.Clamp01(p / total);
            if (p < cap)
                return Mathf.Lerp(0f, uSplit, p / cap);
            if (p > total - cap)
                return Mathf.Lerp(1f - uSplit, 1f, (p - (total - cap)) / cap);
            float midSpan = Mathf.Max(0.001f, total - 2f * cap);
            return Mathf.Lerp(uSplit, 1f - uSplit, (p - cap) / midSpan);
        }

        private Texture2D GetBakedNineSlice(Texture2D tex, float logicalW, float logicalH,
            float uSplit, float vSplit, float capX, float capY, int modeTag)
        {
            int w = Mathf.Clamp(Mathf.RoundToInt(logicalW), 8, 560);
            int h = Mathf.Clamp(Mathf.RoundToInt(logicalH), 8, 680);
            int padTag = Mathf.Clamp(Mathf.RoundToInt(capX), 0, 255);
            long key = ((long)tex.GetInstanceID() << 32)
                | ((long)(w & 0x7FF) << 20)
                | ((long)(h & 0x7FF) << 9)
                | ((long)(padTag & 0xFF) << 1)
                | (uint)(modeTag & 1);

            Texture2D baked;
            if (nineSliceCache.TryGetValue(key, out baked) && baked != null)
                return baked;

            int srcW = tex.width;
            int srcH = tex.height;
            Color32[] srcPx;
            int id = tex.GetInstanceID();
            if (!readableTexCache.TryGetValue(id, out srcPx) || srcPx == null)
            {
                srcPx = ReadTexPixels(tex, srcW, srcH);
                readableTexCache[id] = srcPx;
            }

            int scale = (w * h <= 140000) ? 2 : 1;
            int outW = w * scale;
            int outH = h * scale;
            float sCapX = capX * scale;
            float sCapY = capY * scale;
            var outPx = new Color32[outW * outH];

            for (int y = 0; y < outH; y++)
            {
                float v = MapNineSliceAxis(y + 0.5f, outH, sCapY, vSplit);
                float sy = Mathf.Clamp(v * (srcH - 1), 0f, srcH - 1f);
                int y0 = (int)sy;
                int y1 = Mathf.Min(y0 + 1, srcH - 1);
                float fy = sy - y0;
                int row0 = y0 * srcW;
                int row1 = y1 * srcW;
                int outRow = y * outW;

                for (int x = 0; x < outW; x++)
                {
                    float u = MapNineSliceAxis(x + 0.5f, outW, sCapX, uSplit);
                    float sx = Mathf.Clamp(u * (srcW - 1), 0f, srcW - 1f);
                    int x0 = (int)sx;
                    int x1 = Mathf.Min(x0 + 1, srcW - 1);
                    float fx = sx - x0;

                    Color32 c00 = srcPx[row0 + x0];
                    Color32 c10 = srcPx[row0 + x1];
                    Color32 c01 = srcPx[row1 + x0];
                    Color32 c11 = srcPx[row1 + x1];

                    float w00 = (1f - fx) * (1f - fy);
                    float w10 = fx * (1f - fy);
                    float w01 = (1f - fx) * fy;
                    float w11 = fx * fy;

                    outPx[outRow + x] = new Color32(
                        (byte)(c00.r * w00 + c10.r * w10 + c01.r * w01 + c11.r * w11 + 0.5f),
                        (byte)(c00.g * w00 + c10.g * w10 + c01.g * w01 + c11.g * w11 + 0.5f),
                        (byte)(c00.b * w00 + c10.b * w10 + c01.b * w01 + c11.b * w11 + 0.5f),
                        (byte)(c00.a * w00 + c10.a * w10 + c01.a * w01 + c11.a * w11 + 0.5f));
                }
            }

            baked = new Texture2D(outW, outH, TextureFormat.RGBA32, false);
            baked.wrapMode = TextureWrapMode.Clamp;
            baked.filterMode = FilterMode.Bilinear;
            baked.SetPixels32(outPx);
            baked.Apply(false, true);
            nineSliceCache[key] = baked;
            return baked;
        }

        private void DrawNineSlicePill(Rect rect, Texture2D tex)
        {
            if (tex == null) return;
            float capX = Mathf.Min(rect.width * 0.46f, rect.height * 0.48f);
            float capY = rect.height * 0.45f;
            Texture2D baked = GetBakedNineSlice(tex, rect.width, rect.height, 0.35f, 0.45f, capX, capY, 0);
            GUI.DrawTexture(rect, baked, ScaleMode.StretchToFill, true);
        }

        private void DrawNineSliceBox(Rect rect, Texture2D tex, float pad = 28f)
        {
            if (tex == null) return;
            float cx = Mathf.Min(pad, rect.width * 0.42f);
            float cy = Mathf.Min(pad, rect.height * 0.42f);
            Texture2D baked = GetBakedNineSlice(tex, rect.width, rect.height, 0.22f, 0.22f, cx, cy, 1);
            GUI.DrawTexture(rect, baked, ScaleMode.StretchToFill, true);
        }

        /// <summary>
        /// Clean single drop-shadow typography using static Montserrat-ExtraBold font (0% hollow-outline artifacts, 100% Vietnamese accents!).
        /// </summary>
        private void ShadowText(Rect rect, string text, int size, Color color, TextAnchor align = TextAnchor.MiddleCenter)
        {
            Text(new Rect(rect.x + 1f, rect.y + 2f, rect.width, rect.height), text, size,
                new Color(0.14f, 0.08f, 0.04f, 0.50f), false, align);
            Text(rect, text, size, color, false, align);
        }

        private void OutlinedText(Rect rect, string text, int size, Color color, Color outline,
            TextAnchor align = TextAnchor.MiddleCenter)
        {
            // Crisp integer-aligned drop shadow/highlight (zero fractional subpixel jitter!)
            Color crispShadow = new Color(outline.r, outline.g, outline.b, Mathf.Clamp01(outline.a * 0.90f));
            Text(new Rect(rect.x + 1f, rect.y + 1.5f, rect.width, rect.height), text, size, crispShadow, false, align);
            Text(rect, text, size, color, false, align);
        }

        private void CrispStrokeText(Rect rect, string text, int size, Color fill, Color stroke,
            TextAnchor align = TextAnchor.MiddleCenter)
        {
            // Clean 4-way + bottom stroke matching the bold sticker typography on Gift 4/6, World 1 & 6/25!
            Text(new Rect(rect.x - 1f, rect.y, rect.width, rect.height), text, size, stroke, false, align);
            Text(new Rect(rect.x + 1f, rect.y, rect.width, rect.height), text, size, stroke, false, align);
            Text(new Rect(rect.x, rect.y - 1f, rect.width, rect.height), text, size, stroke, false, align);
            Text(new Rect(rect.x, rect.y + 1.5f, rect.width, rect.height), text, size, stroke, false, align);
            Text(new Rect(rect.x + 1f, rect.y + 1.5f, rect.width, rect.height), text, size, stroke, false, align);
            Text(rect, text, size, fill, false, align);
        }

        private bool DrawCandyPillButton(Rect rect, string title, Texture2D pillTex, Color shadowCol, int fontSize = 18, bool enabled = true)
        {
            EnsureApkArt();
            Rect v = PressVisualRect(rect, enabled);
            Texture2D tex = !enabled && fsBtnGrey != null ? fsBtnGrey : pillTex;
            if (tex != null)
            {
                DrawNineSlicePill(v, tex);
                OutlinedText(new Rect(v.x + 8f, v.y - 1f, v.width - 16f, v.height), title, fontSize,
                    enabled ? Color.white : new Color(0.94f, 0.94f, 0.96f, 0.85f),
                    enabled ? shadowCol : new Color32(72, 76, 84, 210));
                return ClickButton(rect, enabled);
            }
            return Button(rect, title, enabled, true);
        }

        private bool DrawApkPlayButton(Rect rect, string title, string subtitle, bool isHard, bool coralStyle = false)
        {
            EnsureApkArt();
            Rect v = PressVisualRect(rect);
            Texture2D bg = isHard && apkBtnRed != null
                ? apkBtnRed
                : (coralStyle && apkBtnOrange != null ? apkBtnOrange : apkBtnPrimary);
            if (bg != null)
            {
                DrawNineSlicePill(v, bg);
                Color stroke = isHard
                    ? new Color32(138, 24, 18, 235)
                    : (coralStyle ? new Color32(152, 46, 16, 235) : new Color32(24, 102, 12, 235));
                if (!string.IsNullOrEmpty(subtitle))
                {
                    OutlinedText(new Rect(v.x, v.y + 5, v.width, 34), title, 23, Color.white, stroke);
                    if (isHard && apkFireIcon != null)
                        GUI.DrawTexture(new Rect(v.center.x - 42, v.y + 40, 16, 16), apkFireIcon, ScaleMode.ScaleToFit, true);
                    ShadowText(new Rect(v.x + (isHard && apkFireIcon != null ? 10 : 0), v.y + 37, v.width, 22),
                        subtitle, 13, new Color32(255, 246, 204, 255));
                }
                else
                {
                    OutlinedText(new Rect(v.x, v.y - 1, v.width, v.height), title, 24, Color.white, stroke);
                }
                return ClickButton(rect);
            }
            return Button(rect, title, true, true);
        }

        private bool DrawApkSecondaryButton(Rect rect, string title)
        {
            return DrawCandyPillButton(rect, title, apkBtnSecondary, new Color32(14, 68, 148, 230), 17, true);
        }

        private void Flower(Rect rect, int color)
        {
            EnsureApkArt();
            if (color >= 0 && apkFlowers != null)
            {
                Texture2D tex = apkFlowers[color % apkFlowers.Length];
                if (tex != null)
                {
                    GUI.DrawTexture(rect, tex, ScaleMode.ScaleToFit, true);
                    return;
                }
            }
            Color c = color >= 0 && color < Colors.Length ? Colors[color] : VerifiedColor(color);
            Fill(rect, c, rect.width / 2);
        }

        private Texture2D GetPotTexture(int target, bool isFull)
        {
            EnsureApkArt();
            if (target < 0) return apkPotPark;
            Texture2D[] arr = isFull && apkFullPots != null ? apkFullPots : apkPots;
            return (arr != null && arr.Length > 0) ? arr[target % arr.Length] : null;
        }

        private static Rect FitBottomAnchoredAspect(Rect seatBox, Texture2D tex, float maxH = 999f)
        {
            if (tex == null || tex.width <= 0 || tex.height <= 0) return seatBox;
            float aspect = (float)tex.height / tex.width;
            float w = seatBox.width;
            float h = w * aspect;
            if (h > maxH && maxH > 8f)
            {
                h = maxH;
                w = h / aspect;
            }
            return new Rect(seatBox.center.x - w * 0.5f, seatBox.yMax - h, w, h);
        }

        private void Pot(Rect rect, int target, bool badge, bool isFull = false, float maxH = 999f)
        {
            Texture2D potTex = GetPotTexture(target, isFull);
            if (potTex != null)
            {
                Rect exact = FitBottomAnchoredAspect(rect, potTex, maxH);
                GUI.DrawTexture(exact, potTex, ScaleMode.StretchToFill, true);
                return;
            }
            Color color = target >= 0 ? VerifiedColor(target) : Biscuit;
            Surface(rect, Cocoa, color, rect.width * 0.2f);
        }

        /// <summary>
        /// Renders a soft radial drop shadow under dragged/flying items (100% immune to GUI.DrawTexture opaque black bug!).
        /// </summary>
        private void DrawSoftDropShadow(Rect rect, float alpha = 0.42f)
        {
            if (fsSoftRadialShadow != null)
            {
                Color prev = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, alpha);
                GUI.DrawTexture(rect, fsSoftRadialShadow, ScaleMode.StretchToFill, true);
                GUI.color = prev;
            }
            else
            {
                Fill(rect, new Color(0f, 0f, 0f, alpha * 0.45f), rect.width * 0.5f);
            }
        }

        private void Surface(Rect rect, Color border, Color color, float radius)
        {
            Fill(new Rect(rect.x, rect.y + 3, rect.width, rect.height), Shade, radius);
            Fill(rect, border, radius);
            Fill(new Rect(rect.x + 2, rect.y + 2, rect.width - 4, rect.height - 4), color, radius - 1);
        }

        private void Fill(Rect rect, Color color, float radius)
        {
            radius = Mathf.Min(radius, Mathf.Min(rect.width, rect.height) * 0.5f);
            GUI.DrawTexture(rect, rounded, ScaleMode.StretchToFill, true, 0, color, 0, radius);
        }
    }
}
