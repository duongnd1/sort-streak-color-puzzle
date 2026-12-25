using System;
using System.Collections.Generic;
using System.Globalization;
using SortStreak.Polish;
using SortStreak.Shop;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SortStreak.Modern
{
    /// <summary>
    /// Cozy Orchard Market-Stall Shop UI for Fruit Streak:
    /// - Top red-and-cream scalloped awning header with live Coin Pill & Close button.
    /// - Warm striped market wall scrollable body with dark-wood framed cream cards & glossy 3D lime/gold pills:
    ///   1. SPECIAL: Remove Ads ($2.99 & $4.99), Starter Pack (-75%), Piggy Bank (3x), Orchard & Mega Chests.
    ///   2. COINS: 3-column grid (Daily Free, Ad Coin Bag with red counter badge, 6 Coin Packs with progressive AI coin piles, Ad Helper Box).
    ///   3. BOOSTERS: 3-column & featured Coin Booster Shop (Undo, Hint, +1 Rope, Helper Combo).
    /// - Cozy wooden plank floor footer with Shop Stall icon + Restore Purchases button.
    /// - Uses the shared bottom reserve and adapts to the device safe area.
    /// </summary>
    public sealed class ModernShopView : MonoBehaviour
    {
        public event Action OnClosed;
        public event Action OnShopEconomyChanged;

        private const string HomeArt = "FruitSwipeArt/Sprites/UI/FruitHome/";
        private const string HudArt = "FruitSwipeArt/Sprites/UI/PlayHud/";
        private const string ShopArt = "FruitSwipeArt/Sprites/UI/Shop/";

        private static readonly Color32 InkEspresso = new Color32(62, 32, 14, 255);
        private static readonly Color32 InkWarmBody = new Color32(106, 68, 38, 255);
        private static readonly Color32 OutlineBrown = new Color32(68, 34, 14, 255);
        private static readonly Color32 OutlineGreen = new Color32(34, 96, 10, 255);
        private static readonly Color32 OutlineGold = new Color32(124, 62, 10, 255);
        private static readonly Color32 BadgeRed = new Color32(232, 56, 56, 255);

        private RectTransform _root;
        private RectTransform _panel;
        private RectTransform _awningRt;
        private RectTransform _headerControlsRt;
        private RectTransform _viewportRt;
        private RectTransform _floorRt;
        private RectTransform _floorContentRt;
        private ScrollRect _scroll;
        private RectTransform _content;
        private TMP_Text _balanceText;
        private TMP_Text _undoStock, _hintStock, _ropeStock;
        private RectTransform _coinPillRt;
        private RectTransform _toastRt;
        private Image _toastBg;
        private TMP_Text _toastText;
        private float _toastTimer;
        private float _balancePulse;
        private Vector2 _lastRootSize;
        private float _lastBannerSlot;
        private Rect _lastSafeArea;
        private bool _built;

        private readonly List<Action> _refreshCallbacks = new List<Action>();
        private GameObject _starterCardGo;

        // Runtime 9-sliced & cached sprites
        private Sprite _roundedSp;
        private Sprite _woodCardSp;
        private Sprite _btnGreenSp;
        private Sprite _btnGoldSp;
        private Sprite _btnGraySp;
        private Sprite _awningSp;
        private Sprite _wallStripesSp;
        private Sprite _woodFloorSp;
        private Sprite _noAdsSp;
        private Sprite _stallSp;
        private Sprite _sealPurpleSp;
        private Sprite _sealCoralSp;
        private Sprite _videoIconSp;
        private Sprite[] _coinPileSps;

        private Material _brownOutlineMat;
        private Material _greenOutlineMat;
        private Material _goldOutlineMat;

        public bool IsOpen => _root != null && _root.gameObject.activeSelf;

        private void OnDestroy()
        {
            if (_brownOutlineMat != null) Destroy(_brownOutlineMat);
            if (_greenOutlineMat != null) Destroy(_greenOutlineMat);
            if (_goldOutlineMat != null) Destroy(_goldOutlineMat);
            if (_roundedSp != null) Destroy(_roundedSp);
            if (_woodCardSp != null) Destroy(_woodCardSp);
            if (_btnGreenSp != null) Destroy(_btnGreenSp);
            if (_btnGoldSp != null) Destroy(_btnGoldSp);
            if (_btnGraySp != null) Destroy(_btnGraySp);
            if (ShopManager.Instance != null)
                ShopManager.Instance.OnShopStateChanged -= HandleShopChanged;
        }

        public void Build(Transform canvasParent)
        {
            if (_built) return;
            _built = true;

            LoadShopAssets();

            _root = CreateRect("ModernShopView", canvasParent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var scrim = _root.gameObject.AddComponent<Image>();
            scrim.color = new Color32(198, 174, 144, 255);
            scrim.raycastTarget = true;

            // True 100% Edge-to-Edge Full-Screen Market-Stall Container (ZERO outer dark gaps on any edge!)
            _panel = CreateRect("ShopMarketPanel", _root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // Tiled vertical warm beige stripes wall background filling 100% of screen
            var wallRt = CreateRect("WallStripes", _panel, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var wallImg = wallRt.gameObject.AddComponent<Image>();
            if (_wallStripesSp != null)
            {
                wallImg.sprite = _wallStripesSp;
                wallImg.type = Image.Type.Tiled;
                wallImg.pixelsPerUnitMultiplier = 0.50f;
            }
            else
            {
                wallImg.color = new Color32(198, 174, 144, 255);
            }
            wallImg.raycastTarget = false;

            // === SCROLLABLE MARKET SHELVES (edge-to-edge full width on phones, centered cleanly on tablets) ===
            _viewportRt = CreateRect("Viewport", _panel, Vector2.zero, Vector2.one, new Vector2(0f, 146f), new Vector2(0f, -242f));
            var vpImg = _viewportRt.gameObject.AddComponent<Image>();
            vpImg.color = new Color(1f, 1f, 1f, 0.004f);
            _viewportRt.gameObject.AddComponent<RectMask2D>();

            _content = CreateRect("Content", _viewportRt, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, 100f));
            _content.pivot = new Vector2(0.5f, 1f);
            var vlg = _content.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(28, 28, 14, 28);
            vlg.spacing = 20f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            _content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _scroll = _viewportRt.gameObject.AddComponent<ScrollRect>();
            _scroll.viewport = _viewportRt;
            _scroll.content = _content;
            _scroll.horizontal = false;
            _scroll.vertical = true;
            _scroll.movementType = ScrollRect.MovementType.Elastic;
            _scroll.scrollSensitivity = 45f;

            // === TOP SCALLOPED FRUIT-STAND AWNING HEADER (100% edge-to-edge full width) ===
            _awningRt = CreateRect("AwningHeader", _panel, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -242f), Vector2.zero);
            var awningImg = _awningRt.gameObject.AddComponent<Image>();
            awningImg.sprite = _awningSp;
            awningImg.color = Color.white;
            awningImg.raycastTarget = false;

            // Inner controls row anchored safely inside awning (shifts down automatically for phone notches)
            _headerControlsRt = CreateRect("HeaderControls", _awningRt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -152f), Vector2.zero);

            // Left: Round close button tucked into awning
            var closeRt = CreateRect("BtnClose", _headerControlsRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(36f, 0f), new Vector2(92f, 92f));
            closeRt.pivot = new Vector2(0f, 0.5f);
            var closeImg = closeRt.gameObject.AddComponent<Image>();
            closeImg.sprite = LoadHomeSprite("common_btn_close_red") ?? _roundedSp;
            closeImg.preserveAspect = true;
            closeRt.gameObject.AddComponent<Button>().onClick.AddListener(Hide);
            closeRt.gameObject.AddComponent<CommonButtonMotion>();

            // Center: Compact Booster Stock pill inside awning
            var stockPill = CreateRect("BoosterStockPill", _headerControlsRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-72f, 0f), new Vector2(438f, 80f));
            var spImg = stockPill.gameObject.AddComponent<Image>();
            spImg.sprite = _roundedSp;
            spImg.type = Image.Type.Sliced;
            spImg.color = new Color32(255, 248, 226, 244);
            _undoStock = CreateStockCounter(stockPill, "undo", -140f);
            _hintStock = CreateStockCounter(stockPill, "hint", 0f);
            _ropeStock = CreateStockCounter(stockPill, "rope", 140f);

            // Right: Live Coin Balance pill inside awning
            _coinPillRt = ModernHudView.CreateCoinPill(_headerControlsRt, null,
                out var cpBg, out var coinIcon, out _balanceText);
            _coinPillRt.anchorMin = _coinPillRt.anchorMax = _coinPillRt.pivot = new Vector2(1f, 0.5f);
            _coinPillRt.anchoredPosition = new Vector2(-34f, 0f);
            ModernHudView.ApplyCoinArt(cpBg, coinIcon, BoardVisualTheme.FruitSwipeArt);

            // === BOTTOM COZY WOODEN PLANK FLOOR DOCK (100% edge-to-edge full width to screen bottom) ===
            _floorRt = CreateRect("WoodFloorDock", _panel, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 146f));
            var floorImg = _floorRt.gameObject.AddComponent<Image>();
            floorImg.sprite = _woodFloorSp;
            floorImg.color = Color.white;
            floorImg.raycastTarget = true;

            _floorContentRt = CreateRect("FloorContent", _floorRt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // Left: Cute Shop Stall icon + "SHOP" label cleanly balanced inside left plank
            CreateIcon("FloorStallIcon", _floorContentRt, new Vector2(-346f, 16f), new Vector2(96f, 96f), _stallSp);
            var floorTitle = CreateTmp("FloorShopLbl", _floorContentRt, new Vector2(-346f, -46f), new Vector2(220f, 34f), "SHOP", 24, TextAlignmentOptions.Center, Color.white, OutlineStyle.Brown);
            floorTitle.fontStyle = FontStyles.Bold;

            // Right-Center: Gently-rounded rectangular gold Restore button + caption cleanly balanced over center & right planks
            var restoreBtn = CreatePillButton(_floorContentRt, new Vector2(148f, 14f), new Vector2(460f, 66f), _btnGoldSp, OutlineStyle.Gold, out _, out var restoreLbl);
            restoreBtn.onClick.AddListener(() => ShopManager.Instance.RestorePurchases((ok, msg) => ShowToast(msg, ok)));
            var modeNote = CreateTmp("ModeNote", _floorContentRt, new Vector2(148f, -44f), new Vector2(580f, 32f), "", 19, TextAlignmentOptions.Center, new Color32(255, 236, 200, 235), OutlineStyle.None);
            modeNote.enableAutoSizing = true; modeNote.fontSizeMin = 14f; modeNote.fontSizeMax = 19f;

            _refreshCallbacks.Add(() =>
            {
                bool vi = GodotLocalization.IsVietnamese;
                floorTitle.text = vi ? "CỬA HÀNG" : "SHOP";
                restoreLbl.text = vi ? "Khôi phục giao dịch" : "Restore Purchases";
                bool sim = ShopManager.Instance.Billing == null || ShopManager.Instance.Billing.IsSimulated;
                modeNote.text = sim
                    ? (vi ? "Chế độ test IAP mô phỏng (chưa trừ tiền thật)" : "Simulated IAP mode (no real charges)")
                    : (vi ? "Thanh toán an toàn qua Google Play" : "Secured by Google Play Billing");
            });

            // Floating Toast pill below awning
            _toastRt = CreateRect("ShopToast", _panel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -248f), new Vector2(840f, 60f));
            _toastRt.pivot = new Vector2(0.5f, 1f);
            _toastBg = _toastRt.gameObject.AddComponent<Image>();
            _toastBg.sprite = _roundedSp;
            _toastBg.type = Image.Type.Sliced;
            _toastBg.color = new Color32(52, 168, 42, 245);
            _toastText = CreateTmp("ToastTxt", _toastRt, Vector2.zero, new Vector2(760f, 50f), "", 26, TextAlignmentOptions.Center, Color.white, OutlineStyle.None);
            _toastText.fontStyle = FontStyles.Bold;
            _toastText.enableAutoSizing = true; _toastText.fontSizeMin = 18f; _toastText.fontSizeMax = 26f;
            _toastRt.gameObject.SetActive(false);

            BuildMarketSections();

            ShopManager.Instance.OnShopStateChanged += HandleShopChanged;
            _root.gameObject.SetActive(false);
        }

        private void LoadShopAssets()
        {
            _roundedSp = CreateRoundedSprite(32, 10);
            _woodCardSp = LoadSlicedShopSprite("shop_wood_card", new Vector4(36, 46, 36, 36));
            _btnGreenSp = LoadSlicedShopSprite("shop_btn_green", new Vector4(26, 24, 26, 28));
            _btnGoldSp = LoadSlicedShopSprite("shop_btn_gold", new Vector4(26, 24, 26, 28));
            _btnGraySp = LoadSlicedShopSprite("shop_btn_gray", new Vector4(26, 24, 26, 28));

            _awningSp = LoadRawShopSprite("shop_awning_header");
            _wallStripesSp = LoadRawShopSprite("shop_wall_stripes");
            _woodFloorSp = LoadRawShopSprite("shop_wood_floor");
            _noAdsSp = LoadRawShopSprite("shop_no_ads");
            _stallSp = LoadRawShopSprite("shop_stall_icon");
            _sealPurpleSp = LoadRawShopSprite("shop_seal_purple");
            _sealCoralSp = LoadRawShopSprite("shop_seal_coral");
            _videoIconSp = LoadRawShopSprite("shop_video_icon");

            _coinPileSps = new Sprite[6];
            for (int i = 0; i < 6; i++)
                _coinPileSps[i] = LoadRawShopSprite("shop_coins_" + (i + 1)) ?? LoadHomeSprite("game_coin_icon");
        }

        private void BuildMarketSections()
        {
            var mgr = ShopManager.Instance;

            // =========================================================================
            // 1. SPECIAL SECTION (Remove Ads $2.99 & $4.99, Starter Pack, Piggy Bank, Chests)
            // =========================================================================
            AddSectionTitle("SecSpecial", "ƯU ĐÃI ĐẶC BIỆT", "SPECIAL", null);
            BuildWideNoAdsCard(mgr.GetItem("com.chp.watersort.remove_ads"), false);
            BuildWideNoAdsCard(mgr.GetItem("com.chp.watersort.remove_ads_plus"), true);
            BuildStarterPackCard(mgr.GetItem("com.chp.watersort.starter_pack"));
            BuildPiggyBankCard(mgr.GetItem("com.chp.watersort.piggy_bank"));

            var chestRow = CreateGridRow("ChestRow", 18f, 316f);
            BuildChestSlotCard(chestRow, mgr.GetItem("com.chp.watersort.orchard_bundle"), _sealCoralSp);
            BuildChestSlotCard(chestRow, mgr.GetItem("com.chp.watersort.mega_harvest"), _sealPurpleSp);

            // =========================================================================
            // 2. COINS SECTION (3-Column Reference Market Grid: Daily Free/Ad + 6 Coin Packs)
            // =========================================================================
            AddSectionTitle("SecCoins", "XU & QUÀ MỖI NGÀY", "COINS", LoadHomeSprite("game_coin_icon"));

            var coinRow1 = CreateGridRow("CoinRow1", 16f, 336f);
            BuildThreeColDailyCard(coinRow1, mgr.GetItem("daily_free_coins"), _coinPileSps[0], false);
            BuildThreeColDailyCard(coinRow1, mgr.GetItem("daily_ad_coins"), _coinPileSps[1], true);
            BuildThreeColCoinPackCard(coinRow1, mgr.GetItem("com.chp.watersort.coins_1000"), _coinPileSps[0], null);

            var coinRow2 = CreateGridRow("CoinRow2", 16f, 336f);
            BuildThreeColCoinPackCard(coinRow2, mgr.GetItem("com.chp.watersort.coins_2500"), _coinPileSps[1], null);
            BuildThreeColCoinPackCard(coinRow2, mgr.GetItem("com.chp.watersort.coins_5500"), _coinPileSps[2], _sealPurpleSp);
            BuildThreeColCoinPackCard(coinRow2, mgr.GetItem("com.chp.watersort.coins_12000"), _coinPileSps[3], _sealCoralSp);

            var coinRow3 = CreateGridRow("CoinRow3", 16f, 336f);
            BuildThreeColCoinPackCard(coinRow3, mgr.GetItem("com.chp.watersort.coins_28000"), _coinPileSps[4], _sealCoralSp);
            BuildThreeColCoinPackCard(coinRow3, mgr.GetItem("com.chp.watersort.coins_75000"), _coinPileSps[5], _sealPurpleSp);
            BuildThreeColDailyCard(coinRow3, mgr.GetItem("daily_ad_booster"), LoadHomeSprite("chest"), true);

            // =========================================================================
            // 3. BOOSTERS SECTION (Coin Shop - Spend In-Game Coins!)
            // =========================================================================
            AddSectionTitle("SecBoosters", "ĐỔI XU LẤY VẬT PHẨM", "BOOSTERS", LoadHudSprite("play_btn_rope"));

            var bRow1 = CreateGridRow("BoosterRow1", 16f, 316f);
            BuildThreeColCoinBoosterCard(bRow1, mgr.GetItem("coin_undo_3"));
            BuildThreeColCoinBoosterCard(bRow1, mgr.GetItem("coin_hint_3"));
            BuildThreeColCoinBoosterCard(bRow1, mgr.GetItem("coin_rope_1"));

            var bRow2 = CreateGridRow("BoosterRow2", 18f, 296f);
            BuildThreeColCoinBoosterCard(bRow2, mgr.GetItem("coin_rope_3"));
            BuildThreeColCoinBoosterCard(bRow2, mgr.GetItem("coin_combo_helper"));
        }

        private void AddSectionTitle(string name, string viText, string enText, Sprite icon)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            go.transform.SetParent(_content, false);
            go.GetComponent<LayoutElement>().preferredHeight = 56f;
            var hlg = go.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 12f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            if (icon != null)
            {
                var icRt = CreateRect("SecIcon", go.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(46f, 46f));
                var im = icRt.gameObject.AddComponent<Image>();
                im.sprite = icon;
                im.preserveAspect = true;
                im.raycastTarget = false;
            }

            var lbl = CreateTmp("SecLbl", go.transform, Vector2.zero, new Vector2(520f, 52f), viText, 38, TextAlignmentOptions.Center, Color.white, OutlineStyle.Brown);
            lbl.fontStyle = FontStyles.Bold;
            var csf = lbl.gameObject.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            _refreshCallbacks.Add(() => lbl.text = GodotLocalization.IsVietnamese ? viText : enText);
        }

        private Transform CreateGridRow(string name, float spacing, float height)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            go.transform.SetParent(_content, false);
            go.GetComponent<LayoutElement>().preferredHeight = height;
            var hlg = go.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = spacing;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;
            return go.transform;
        }

        private void BuildWideNoAdsCard(ShopItemDef item, bool isPlus)
        {
            if (item == null) return;
            var card = CreateWoodFrameCard(_content, "Card_" + item.id, isPlus ? 228f : 214f);

            // Big iconic red NO AD sign on left (1:1 reference image!)
            CreateIcon("NoAdSign", card, new Vector2(-268f, 0f), new Vector2(168f, 168f), _noAdsSp);
            if (isPlus)
                CreateIcon("PlusBonus", card, new Vector2(-174f, -40f), new Vector2(80f, 80f), LoadHomeSprite("chest"));

            var title = CreateTmp("Title", card, new Vector2(106f, 54f), new Vector2(460f, 44f), "", 33, TextAlignmentOptions.Center, InkEspresso, OutlineStyle.None);
            title.fontStyle = FontStyles.Bold;
            title.enableAutoSizing = true; title.fontSizeMin = 22f; title.fontSizeMax = 33f;

            var desc = CreateTmp("Desc", card, new Vector2(106f, 10f), new Vector2(460f, 38f), "", 23, TextAlignmentOptions.Center, InkWarmBody, OutlineStyle.None);
            desc.enableAutoSizing = true; desc.fontSizeMin = 16f; desc.fontSizeMax = 23f;

            var btn = CreatePillButton(card, new Vector2(106f, -52f), new Vector2(292f, 68f), _btnGreenSp, OutlineStyle.Green, out var btnImg, out var btnTxt);
            btn.onClick.AddListener(() => OnBuyClicked(item.id));

            TMP_Text sealTxt = null;
            if (isPlus)
                CreateCornerSeal(card, _sealPurpleSp, out sealTxt, 88f);

            _refreshCallbacks.Add(() =>
            {
                bool vi = GodotLocalization.IsVietnamese;
                var mgr = ShopManager.Instance;
                title.text = item.GetTitle(vi).ToUpperInvariant();
                desc.text = item.GetDesc(vi);
                if (sealTxt != null) sealTxt.text = item.GetBadge(vi);
                if (mgr.IsNoAdsOwned)
                {
                    btnImg.sprite = _btnGraySp;
                    btn.interactable = false;
                    btnTxt.text = vi ? "ĐÃ SỞ HỮU" : "OWNED";
                }
                else
                {
                    btnImg.sprite = _btnGreenSp;
                    btn.interactable = true;
                    btnTxt.text = mgr.GetDisplayPrice(item, vi);
                }
            });
        }

        private void BuildStarterPackCard(ShopItemDef item)
        {
            if (item == null) return;
            var card = CreateWoodFrameCard(_content, "Card_Starter", 218f);
            _starterCardGo = card.gameObject;

            CreateIcon("ChestIcon", card, new Vector2(-274f, 0f), new Vector2(154f, 154f), LoadHomeSprite("chest"));
            CreateCornerSeal(card, _sealCoralSp, out var sealTxt, 88f);

            var title = CreateTmp("Title", card, new Vector2(84f, 56f), new Vector2(480f, 44f), "", 33, TextAlignmentOptions.Center, InkEspresso, OutlineStyle.None);
            title.fontStyle = FontStyles.Bold;
            var contents = CreateTmp("Contents", card, new Vector2(84f, 10f), new Vector2(480f, 38f), "", 24, TextAlignmentOptions.Center, new Color32(174, 78, 16, 255), OutlineStyle.None);
            contents.fontStyle = FontStyles.Bold;
            contents.enableAutoSizing = true; contents.fontSizeMin = 17f; contents.fontSizeMax = 24f;

            var btn = CreatePillButton(card, new Vector2(84f, -52f), new Vector2(292f, 68f), _btnGreenSp, OutlineStyle.Green, out _, out var btnTxt);
            btn.onClick.AddListener(() => OnBuyClicked(item.id));

            _refreshCallbacks.Add(() =>
            {
                bool vi = GodotLocalization.IsVietnamese;
                var mgr = ShopManager.Instance;
                bool bought = mgr.IsStarterBought;
                if (_starterCardGo != null) _starterCardGo.SetActive(!bought);
                if (bought) return;
                sealTxt.text = item.GetBadge(vi);
                title.text = item.GetTitle(vi).ToUpperInvariant();
                contents.text = vi
                    ? $"{item.coins:N0} Xu  |  {item.undos}U  |  {item.hints}H  |  {item.ropes} Dây"
                    : $"{item.coins:N0} Coins  |  {item.undos}U  |  {item.hints}H  |  {item.ropes} Rope";
                btnTxt.text = mgr.GetDisplayPrice(item, vi);
            });
        }

        private void BuildPiggyBankCard(ShopItemDef item)
        {
            if (item == null) return;
            var card = CreateWoodFrameCard(_content, "Card_Piggy", 236f);

            CreateIcon("PiggyIcon", card, new Vector2(-274f, -6f), new Vector2(154f, 154f), LoadHomeSprite("piggy"));
            CreateCornerSeal(card, _sealCoralSp, out var sealTxt, 88f);

            var title = CreateTmp("Title", card, new Vector2(82f, 66f), new Vector2(460f, 42f), "", 32, TextAlignmentOptions.Center, InkEspresso, OutlineStyle.None);
            title.fontStyle = FontStyles.Bold;
            var desc = CreateTmp("Desc", card, new Vector2(82f, 30f), new Vector2(470f, 32f), "", 20, TextAlignmentOptions.Center, InkWarmBody, OutlineStyle.None);
            desc.enableAutoSizing = true; desc.fontSizeMin = 15f; desc.fontSizeMax = 20f;

            // Cozy wood-rimmed fill progress bar
            var barBgRt = CreateRect("PiggyBarBg", card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(82f, -8f), new Vector2(420f, 36f));
            var barBg = barBgRt.gameObject.AddComponent<Image>();
            barBg.sprite = _roundedSp;
            barBg.type = Image.Type.Sliced;
            barBg.color = new Color32(224, 198, 162, 255);

            var barFillRt = CreateRect("PiggyFill", barBgRt, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
            var barFill = barFillRt.gameObject.AddComponent<Image>();
            barFill.sprite = _roundedSp;
            barFill.type = Image.Type.Sliced;
            barFill.color = new Color32(248, 166, 32, 255);

            var barTxt = CreateTmp("PiggyVal", barBgRt, Vector2.zero, new Vector2(400f, 32f), "0 / 3,000", 21, TextAlignmentOptions.Center, InkEspresso, OutlineStyle.None);
            barTxt.fontStyle = FontStyles.Bold;

            var btn = CreatePillButton(card, new Vector2(82f, -64f), new Vector2(292f, 64f), _btnGoldSp, OutlineStyle.Gold, out var btnImg, out var btnTxt);
            btn.onClick.AddListener(() => OnBuyClicked(item.id));

#if UNITY_EDITOR || SORTSTREAK_QA_TEST
            // Tucked neatly in top-left corner away from the Piggy Bank artwork
            var qaBtn = CreatePillButton(card, new Vector2(-346f, 82f), new Vector2(126f, 36f), _btnGoldSp, OutlineStyle.Gold, out _, out var qaLbl);
            qaLbl.fontSize = 17f;
            qaLbl.text = "QA +3000";
            qaBtn.onClick.AddListener(() =>
            {
                ShopManager.Instance.QaFillPiggy();
                ShowToast(GodotLocalization.IsVietnamese ? "QA: Đã đổ đầy Heo Đất 3.000 Xu!" : "QA: Piggy Bank filled to 3,000!", true);
            });
#endif

            _refreshCallbacks.Add(() =>
            {
                bool vi = GodotLocalization.IsVietnamese;
                var mgr = ShopManager.Instance;
                sealTxt.text = item.GetBadge(vi);
                title.text = item.GetTitle(vi).ToUpperInvariant();
                desc.text = item.GetDesc(vi);
                int cur = mgr.PiggyCoins;
                int cap = mgr.PiggyCapacity;
                barFillRt.anchorMax = new Vector2(Mathf.Clamp01((float)cur / Mathf.Max(1, cap)), 1f);
                barFill.color = mgr.CanBreakPiggy ? new Color32(84, 198, 42, 255) : new Color32(248, 166, 32, 255);
                barTxt.text = $"{cur:N0} / {cap:N0} " + (vi ? "Xu" : "Coins");

                if (mgr.CanBreakPiggy)
                {
                    btnImg.sprite = _btnGreenSp;
                    btnTxt.text = (vi ? "ĐẬP HEO - " : "BREAK - ") + mgr.GetDisplayPrice(item, vi);
                }
                else
                {
                    btnImg.sprite = _btnGraySp;
                    btnTxt.text = vi ? $"Cần {mgr.PiggyUnlockMin:N0} Xu" : $"Need {mgr.PiggyUnlockMin:N0}";
                }
            });
        }

        private void BuildChestSlotCard(Transform row, ShopItemDef item, Sprite sealSp)
        {
            if (item == null) return;
            var slot = CreateSlotContainer(row, "Slot_" + item.id);
            var card = CreateWoodFrameSlotTop(slot, 224f);
            CreateCornerSeal(card, sealSp, out var sealTxt, 82f);

            var title = CreateTmp("Title", card, new Vector2(0f, 68f), new Vector2(380f, 40f), "", 29, TextAlignmentOptions.Center, InkEspresso, OutlineStyle.None);
            title.fontStyle = FontStyles.Bold;
            title.enableAutoSizing = true; title.fontSizeMin = 20f; title.fontSizeMax = 29f;

            CreateIcon("Icon", card, new Vector2(0f, 0f), new Vector2(104f, 104f), LoadHomeSprite("chest"));

            var desc = CreateTmp("Desc", card, new Vector2(0f, -66f), new Vector2(386f, 38f), "", 22, TextAlignmentOptions.Center, InkWarmBody, OutlineStyle.None);
            desc.fontStyle = FontStyles.Bold;
            desc.enableAutoSizing = true; desc.fontSizeMin = 15f; desc.fontSizeMax = 22f;

            var btn = CreateSlotBottomButton(slot, _btnGreenSp, OutlineStyle.Green, out _, out var btnTxt);
            btn.onClick.AddListener(() => OnBuyClicked(item.id));

            _refreshCallbacks.Add(() =>
            {
                bool vi = GodotLocalization.IsVietnamese;
                sealTxt.text = item.GetBadge(vi);
                title.text = item.GetTitle(vi);
                desc.text = item.GetDesc(vi);
                btnTxt.text = ShopManager.Instance.GetDisplayPrice(item, vi);
            });
        }

        private void BuildThreeColDailyCard(Transform row, ShopItemDef item, Sprite iconSp, bool isVideoAd)
        {
            if (item == null) return;
            var slot = CreateSlotContainer(row, "Slot_" + item.id);
            var card = CreateWoodFrameSlotTop(slot, 240f);

            var amt = CreateTmp("Amt", card, new Vector2(0f, 74f), new Vector2(246f, 46f), "", 34, TextAlignmentOptions.Center, InkEspresso, OutlineStyle.None);
            amt.fontStyle = FontStyles.Bold;
            amt.enableAutoSizing = true; amt.fontSizeMin = 22f; amt.fontSizeMax = 34f;

            CreateIcon("Icon", card, new Vector2(0f, -14f), new Vector2(138f, 138f), iconSp);

            var btn = CreateSlotBottomButton(slot, _btnGreenSp, OutlineStyle.Green, out var btnImg, out var btnTxt);
            btn.onClick.AddListener(() => OnBuyClicked(item.id));

            Image vidIcon = null;
            if (isVideoAd && _videoIconSp != null)
            {
                vidIcon = CreateIcon("VidIc", btn.transform, new Vector2(-78f, 2f), new Vector2(36f, 36f), _videoIconSp);
                btnTxt.rectTransform.anchoredPosition = new Vector2(18f, 2f);
            }

            // Red remaining counter circle tucked at top-right of green button (1:1 reference "FREE [5]" badge!)
            var cntRt = CreateRect("RemBadge", btn.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-4f, -4f), new Vector2(40f, 40f));
            var cntImg = cntRt.gameObject.AddComponent<Image>();
            cntImg.sprite = _roundedSp;
            cntImg.type = Image.Type.Sliced;
            cntImg.color = BadgeRed;
            var cntTxt = CreateTmp("RemTxt", cntRt, Vector2.zero, new Vector2(36f, 34f), "1", 22, TextAlignmentOptions.Center, Color.white, OutlineStyle.None);
            cntTxt.fontStyle = FontStyles.Bold;

            _refreshCallbacks.Add(() =>
            {
                bool vi = GodotLocalization.IsVietnamese;
                var mgr = ShopManager.Instance;
                int rem = mgr.GetDailyRemaining(item.id);
                amt.text = item.coins > 0 ? $"+{item.coins:N0}" : (vi ? "+1 Quà" : "+1 Prop");
                cntRt.gameObject.SetActive(rem > 0);
                cntTxt.text = rem.ToString();
                if (vidIcon != null) vidIcon.enabled = rem > 0;

                if (rem <= 0)
                {
                    btnImg.sprite = _btnGraySp;
                    btn.interactable = false;
                    btnTxt.rectTransform.anchoredPosition = new Vector2(0f, 2f);
                    btnTxt.text = vi ? "ĐÃ NHẬN" : "DONE";
                }
                else
                {
                    btnImg.sprite = _btnGreenSp;
                    btn.interactable = true;
                    btnTxt.rectTransform.anchoredPosition = new Vector2(isVideoAd ? 18f : 0f, 2f);
                    btnTxt.text = isVideoAd ? (vi ? "MIỄN PHÍ" : "FREE") : (vi ? "NHẬN" : "FREE");
                }
            });
        }

        private void BuildThreeColCoinPackCard(Transform row, ShopItemDef item, Sprite coinStackSp, Sprite sealSp)
        {
            if (item == null) return;
            var slot = CreateSlotContainer(row, "Slot_" + item.id);
            var card = CreateWoodFrameSlotTop(slot, 240f);

            var amt = CreateTmp("Amt", card, new Vector2(0f, 74f), new Vector2(246f, 46f), "", 36, TextAlignmentOptions.Center, InkEspresso, OutlineStyle.None);
            amt.fontStyle = FontStyles.Bold;
            amt.enableAutoSizing = true; amt.fontSizeMin = 24f; amt.fontSizeMax = 36f;

            CreateIcon("CoinPile", card, new Vector2(0f, -14f), new Vector2(146f, 146f), coinStackSp);

            TMP_Text sealTxt = null;
            if (sealSp != null)
                CreateCornerSeal(card, sealSp, out sealTxt, 78f);

            var btn = CreateSlotBottomButton(slot, _btnGreenSp, OutlineStyle.Green, out _, out var btnTxt);
            btn.onClick.AddListener(() => OnBuyClicked(item.id));

            _refreshCallbacks.Add(() =>
            {
                bool vi = GodotLocalization.IsVietnamese;
                amt.text = item.coins.ToString("N0", CultureInfo.InvariantCulture);
                if (sealTxt != null) sealTxt.text = item.GetBadge(vi);
                btnTxt.text = ShopManager.Instance.GetDisplayPrice(item, vi);
            });
        }

        private void BuildThreeColCoinBoosterCard(Transform row, ShopItemDef item)
        {
            if (item == null) return;
            var slot = CreateSlotContainer(row, "Slot_" + item.id);
            var card = CreateWoodFrameSlotTop(slot, 220f);

            CreateCornerSeal(card, _sealCoralSp, out var sealTxt, 74f);

            var title = CreateTmp("Title", card, new Vector2(0f, 66f), new Vector2(246f, 38f), "", 27, TextAlignmentOptions.Center, InkEspresso, OutlineStyle.None);
            title.fontStyle = FontStyles.Bold;
            title.enableAutoSizing = true; title.fontSizeMin = 18f; title.fontSizeMax = 27f;

            CreateIcon("Icon", card, new Vector2(0f, -4f), new Vector2(96f, 96f), ResolveBoosterIcon(item.icon));

            var sub = CreateTmp("Sub", card, new Vector2(0f, -68f), new Vector2(246f, 30f), "", 19, TextAlignmentOptions.Center, InkWarmBody, OutlineStyle.None);
            sub.enableAutoSizing = true; sub.fontSizeMin = 14f; sub.fontSizeMax = 19f;

            var btn = CreateSlotBottomButton(slot, _btnGoldSp, OutlineStyle.Gold, out var btnImg, out var btnTxt);
            CreateIcon("CoinSm", btn.transform, new Vector2(-68f, 2f), new Vector2(36f, 36f), LoadHomeSprite("game_coin_icon"));
            btnTxt.rectTransform.anchoredPosition = new Vector2(18f, 2f);
            btn.onClick.AddListener(() => OnBuyClicked(item.id));

            _refreshCallbacks.Add(() =>
            {
                bool vi = GodotLocalization.IsVietnamese;
                var mgr = ShopManager.Instance;
                sealTxt.text = item.GetBadge(vi);
                title.text = item.GetTitle(vi);
                sub.text = item.GetDesc(vi);
                btnTxt.text = mgr.GetDisplayPrice(item, vi);
                btnImg.sprite = mgr.Coins >= item.coinCost ? _btnGoldSp : _btnGraySp;
            });
        }

        // =========================================================================
        // State, Actions & Layout
        // =========================================================================

        public void Show(string source = "home")
        {
            if (!_built) return;
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            UpdateLayout();
            RefreshAll();
            if (_scroll != null) _scroll.verticalNormalizedPosition = 1f;
            Debug.Log($"[Shop] Opened Market-Stall Shop from source={source}");
            AudioService.Instance.PlaySfx("btn_click_2");
        }

        public void Hide()
        {
            if (_root == null || !_root.gameObject.activeSelf) return;
            _root.gameObject.SetActive(false);
            AudioService.Instance.PlaySfx("btn_click_2");
            OnClosed?.Invoke();
        }

        private void HandleShopChanged()
        {
            if (IsOpen) RefreshAll();
            OnShopEconomyChanged?.Invoke();
        }

        private void OnBuyClicked(string itemId)
        {
            ShopManager.Instance.TryPurchaseItem(itemId, res =>
            {
                if (!string.IsNullOrEmpty(res.Message))
                    ShowToast(res.Message, res.Success);
                if (res.Success && res.GrantedCoins > 0)
                    _balancePulse = 0.34f;
                RefreshAll();
                OnShopEconomyChanged?.Invoke();
            });
        }

        private TMP_Text CreateStockCounter(RectTransform parent, string key, float centerX)
        {
            CreateIcon(key + "Icon", parent, new Vector2(centerX - 32f, 0f),
                new Vector2(62f, 62f), ResolveBoosterIcon(key));
            var count = CreateTmp(key + "Count", parent, new Vector2(centerX + 32f, 0f),
                new Vector2(64f, 54f), "0", 32, TextAlignmentOptions.Center, InkEspresso, OutlineStyle.None);
            count.fontStyle = FontStyles.Bold;
            count.enableAutoSizing = true;
            count.fontSizeMin = 14f;
            count.fontSizeMax = 32f;
            return count;
        }

        private void RefreshAll()
        {
            var mgr = ShopManager.Instance;
            if (_balanceText != null) _balanceText.text = mgr.Coins.ToString("N0", CultureInfo.InvariantCulture);
            if (_undoStock != null) _undoStock.text = mgr.Undos.ToString();
            if (_hintStock != null) _hintStock.text = mgr.Hints.ToString();
            if (_ropeStock != null) _ropeStock.text = mgr.Ropes.ToString();
            for (int i = 0; i < _refreshCallbacks.Count; i++)
                _refreshCallbacks[i]?.Invoke();
        }

        private void ShowToast(string msg, bool success)
        {
            if (_toastRt == null || _toastText == null) return;
            _toastText.text = msg;
            _toastBg.color = success ? new Color32(52, 168, 42, 245) : new Color32(214, 72, 68, 245);
            _toastRt.gameObject.SetActive(true);
            _toastTimer = 2.4f;
        }

        private void Update()
        {
            if (!IsOpen) return;
            if (_root.rect.size != _lastRootSize || Screen.safeArea != _lastSafeArea || _lastBannerSlot != UiViewportMetrics.BannerSlot)
                UpdateLayout();

            if (_toastTimer > 0f)
            {
                _toastTimer -= Time.unscaledDeltaTime;
                if (_toastTimer <= 0f && _toastRt != null)
                    _toastRt.gameObject.SetActive(false);
            }

            if (_balancePulse > 0f && _coinPillRt != null)
            {
                _balancePulse = Mathf.Max(0f, _balancePulse - Time.unscaledDeltaTime);
                float s = 1f + 0.14f * Mathf.Sin((_balancePulse / 0.34f) * Mathf.PI);
                _coinPillRt.localScale = Vector3.one * s;
            }
        }

        private void UpdateLayout()
        {
            if (_root == null || _panel == null) return;
            _lastRootSize = _root.rect.size;
            _lastSafeArea = Screen.safeArea;
            if (_lastRootSize.x <= 0f || _lastRootSize.y <= 0f) return;

            float pxToCanvas = _lastRootSize.y / Mathf.Max(1f, Screen.height);
            float topSafe = Mathf.Max(0f, (Screen.height - _lastSafeArea.yMax) * pxToCanvas);
            _lastBannerSlot = UiViewportMetrics.BannerSlot;
            // Restore sits 14 units above the center of the 146-unit footer.
            float botSafe = UiViewportMetrics.BottomActionCenter - (146f * .5f + 14f);

            // Expand awning smoothly over notch & wood floor over OS gesture bar (100% edge-to-edge full screen!)
            float awningH = 242f + topSafe;
            float floorH = 146f + botSafe;

            if (_awningRt != null)
            {
                _awningRt.offsetMin = new Vector2(0f, -awningH);
                _awningRt.offsetMax = Vector2.zero;
            }
            if (_headerControlsRt != null)
            {
                _headerControlsRt.offsetMax = new Vector2(0f, -topSafe);
                _headerControlsRt.offsetMin = new Vector2(0f, -(topSafe + 152f));
            }
            if (_floorRt != null)
            {
                _floorRt.offsetMin = Vector2.zero;
                _floorRt.offsetMax = new Vector2(0f, floorH);
            }
            if (_floorContentRt != null)
            {
                _floorContentRt.offsetMin = new Vector2(0f, botSafe);
                _floorContentRt.offsetMax = Vector2.zero;
            }

            // On wide tablets, keep cards cleanly centered within max 1080px column while wall/awning/floor span 100% full width
            float sidePad = Mathf.Max(0f, (_lastRootSize.x - 1080f) * 0.5f);
            if (_viewportRt != null)
            {
                _viewportRt.offsetMin = new Vector2(sidePad, floorH);
                _viewportRt.offsetMax = new Vector2(-sidePad, -awningH);
            }
            if (_toastRt != null)
            {
                _toastRt.anchoredPosition = new Vector2(0f, -(awningH + 8f));
            }
        }

        // =========================================================================
        // UI Element Builders
        // =========================================================================

        private enum OutlineStyle { None, Brown, Green, Gold }

        private RectTransform CreateWoodFrameCard(Transform parent, string name, float height)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<LayoutElement>().preferredHeight = height;
            var im = go.GetComponent<Image>();
            im.sprite = _woodCardSp ?? _roundedSp;
            im.type = Image.Type.Sliced;
            im.pixelsPerUnitMultiplier = 1.15f;
            im.color = Color.white;
            return go.GetComponent<RectTransform>();
        }

        private RectTransform CreateSlotContainer(Transform row, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(row, false);
            return go.GetComponent<RectTransform>();
        }

        private RectTransform CreateWoodFrameSlotTop(RectTransform slot, float cardHeight)
        {
            var rt = CreateRect("CardTop", slot, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -cardHeight), Vector2.zero);
            var im = rt.gameObject.AddComponent<Image>();
            im.sprite = _woodCardSp ?? _roundedSp;
            im.type = Image.Type.Sliced;
            im.pixelsPerUnitMultiplier = 1.15f;
            im.color = Color.white;
            return rt;
        }

        private Button CreateSlotBottomButton(RectTransform slot, Sprite pillSp, OutlineStyle outline, out Image bg, out TMP_Text lbl)
        {
            var rt = CreateRect("SlotBtn", slot, new Vector2(0.05f, 0f), new Vector2(0.95f, 0f), new Vector2(0f, 6f), new Vector2(0f, 76f));
            bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = pillSp ?? _roundedSp;
            bg.type = Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier = 1.1f;
            bg.color = Color.white;
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            rt.gameObject.AddComponent<CommonButtonMotion>();
            lbl = CreateTmp("BtnTxt", rt, new Vector2(0f, 3f), new Vector2(220f, 52f), "", 29, TextAlignmentOptions.Center, Color.white, outline);
            lbl.fontStyle = FontStyles.Bold;
            lbl.enableAutoSizing = true; lbl.fontSizeMin = 18f; lbl.fontSizeMax = 29f;
            return btn;
        }

        private Button CreatePillButton(Transform parent, Vector2 pos, Vector2 size, Sprite pillSp, OutlineStyle outline, out Image bg, out TMP_Text lbl)
        {
            var rt = CreateRect("PillBtn", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
            bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = pillSp ?? _roundedSp;
            bg.type = Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier = 1.1f;
            bg.color = Color.white;
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            rt.gameObject.AddComponent<CommonButtonMotion>();
            lbl = CreateTmp("BtnTxt", rt, new Vector2(0f, 3f), new Vector2(size.x - 24f, size.y - 12f), "", 30, TextAlignmentOptions.Center, Color.white, outline);
            lbl.fontStyle = FontStyles.Bold;
            lbl.enableAutoSizing = true; lbl.fontSizeMin = 18f; lbl.fontSizeMax = 30f;
            return btn;
        }

        private void CreateCornerSeal(Transform card, Sprite sealSp, out TMP_Text txt, float size = 86f)
        {
            // Seated cleanly inside the top-right corner of the card so the Viewport mask NEVER clips it!
            var rt = CreateRect("CornerSeal", card, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-size * 0.52f - 4f, -size * 0.48f - 4f), new Vector2(size, size));
            rt.localRotation = Quaternion.Euler(0f, 0f, -12f);
            var im = rt.gameObject.AddComponent<Image>();
            im.sprite = sealSp ?? _roundedSp;
            im.preserveAspect = true;
            im.raycastTarget = false;
            txt = CreateTmp("SealTxt", rt, Vector2.zero, new Vector2(size * 0.78f, size * 0.58f), "", 18, TextAlignmentOptions.Center, Color.white, OutlineStyle.Brown);
            txt.fontStyle = FontStyles.Bold;
            txt.enableWordWrapping = true;
            txt.enableAutoSizing = true; txt.fontSizeMin = 11f; txt.fontSizeMax = 18f;
        }

        private Image CreateIcon(string name, Transform parent, Vector2 pos, Vector2 size, Sprite sp)
        {
            var rt = CreateRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
            var im = rt.gameObject.AddComponent<Image>();
            im.sprite = sp;
            im.preserveAspect = true;
            im.raycastTarget = false;
            im.enabled = sp != null;
            return im;
        }

        private TMP_Text CreateTmp(string name, Transform parent, Vector2 pos, Vector2 size, string text, float fontSize, TextAlignmentOptions align, Color color, OutlineStyle outline)
        {
            var rt = CreateRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            var reg = PolishMaterialRegistry.Instance;
            if (reg != null && reg.primaryFont != null) t.font = reg.primaryFont;
            t.text = text;
            t.fontSize = fontSize;
            t.alignment = align;
            t.color = color;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            // The shop font has no ellipsis glyph. Keep labels within their own cells.
            t.overflowMode = TextOverflowModes.Truncate;
            t.raycastTarget = false;
            if (outline != OutlineStyle.None && t.font != null)
            {
                t.fontSharedMaterial = GetOutlineMaterial(t.font.material, outline);
            }
            return t;
        }

        private Material GetOutlineMaterial(Material baseMat, OutlineStyle style)
        {
            switch (style)
            {
                case OutlineStyle.Brown:
                    if (_brownOutlineMat == null) _brownOutlineMat = MakeOutlineMat(baseMat, OutlineBrown, 0.24f);
                    return _brownOutlineMat;
                case OutlineStyle.Green:
                    if (_greenOutlineMat == null) _greenOutlineMat = MakeOutlineMat(baseMat, OutlineGreen, 0.20f);
                    return _greenOutlineMat;
                case OutlineStyle.Gold:
                    if (_goldOutlineMat == null) _goldOutlineMat = MakeOutlineMat(baseMat, OutlineGold, 0.20f);
                    return _goldOutlineMat;
                default:
                    return baseMat;
            }
        }

        private static Material MakeOutlineMat(Material baseMat, Color32 col, float width)
        {
            var m = new Material(baseMat);
            m.EnableKeyword("OUTLINE_ON");
            m.SetColor(ShaderUtilities.ID_OutlineColor, col);
            m.SetFloat(ShaderUtilities.ID_OutlineWidth, width);
            m.SetFloat(ShaderUtilities.ID_FaceDilate, 0.06f);
            return m;
        }

        private static RectTransform CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMinOrPos, Vector2 offsetMaxOrSize)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            if (anchorMin == anchorMax)
            {
                rt.anchoredPosition = offsetMinOrPos;
                rt.sizeDelta = offsetMaxOrSize;
            }
            else
            {
                rt.offsetMin = offsetMinOrPos;
                rt.offsetMax = offsetMaxOrSize;
            }
            return rt;
        }

        private static Sprite LoadHomeSprite(string key) => GodotThemeCatalog.LoadResourceSprite(HomeArt + key);
        private static Sprite LoadHudSprite(string key) => GodotThemeCatalog.LoadResourceSprite(HudArt + key);

        private static Sprite LoadRawShopSprite(string key)
        {
            var sp = Resources.Load<Sprite>(ShopArt + key);
            if (sp != null) return sp;
            var tex = Resources.Load<Texture2D>(ShopArt + key);
            if (tex == null) return null;
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        private static Sprite LoadSlicedShopSprite(string key, Vector4 border)
        {
            var tex = Resources.Load<Texture2D>(ShopArt + key);
            if (tex == null) return Resources.Load<Sprite>(ShopArt + key);
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }

        private static Sprite ResolveBoosterIcon(string key)
        {
            switch (key)
            {
                case "undo": return LoadHudSprite("play_btn_undo") ?? LoadHomeSprite("game_coin_icon");
                case "hint": return LoadHudSprite("play_btn_hint") ?? LoadHomeSprite("game_coin_icon");
                case "rope": return LoadHudSprite("play_btn_rope") ?? LoadHomeSprite("game_coin_icon");
                default: return LoadHomeSprite("chest") ?? LoadHomeSprite("game_coin_icon");
            }
        }

        private static Sprite CreateRoundedSprite(int size, int radius)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "ShopRoundedRect" };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int dx = x < radius ? radius - x : (x >= size - radius ? x - (size - radius - 1) : 0);
                    int dy = y < radius ? radius - y : (y >= size - radius ? y - (size - radius - 1) : 0);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(radius - d + 0.5f) * 255f);
                    px[y * size + x] = new Color32(255, 255, 255, a);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        }
    }
}
