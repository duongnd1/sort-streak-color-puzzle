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
    ///   2. COINS: 3-column grid (Daily Free, Ad Coin Bag with red counter badge, 3 Coin Packs with progressive AI coin piles, Ad Helper Box).
    ///   3. BOOSTERS: 3-column & featured Coin Booster Shop (Undo, Hint, +1 Rope, Helper Combo).
    /// - Full-screen scrollable layout adapting to the device safe area and bottom banner reserve.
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
        private ScrollRect _scroll;
        private RectTransform _content;
        private VerticalLayoutGroup _contentVlg;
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
        private Sprite _stockFrame;
        private Sprite _woodCardSp;
        private Sprite _btnGreenSp;
        private Sprite _btnGoldSp;
        private Sprite _btnGraySp;
        private Sprite _awningSp;
        private Sprite _wallStripesSp;
        private Sprite _noAdsSp;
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
            if (_stockFrame != null) Destroy(_stockFrame);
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
            _viewportRt = CreateRect("Viewport", _panel, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0f, -242f));
            var vpImg = _viewportRt.gameObject.AddComponent<Image>();
            vpImg.color = new Color(1f, 1f, 1f, 0.004f);
            _viewportRt.gameObject.AddComponent<RectMask2D>();

            _content = CreateRect("Content", _viewportRt, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, 100f));
            _content.pivot = new Vector2(0.5f, 1f);
            _contentVlg = _content.gameObject.AddComponent<VerticalLayoutGroup>();
            _contentVlg.padding = new RectOffset(28, 28, 14, 180);
            _contentVlg.spacing = 20f;
            _contentVlg.childAlignment = TextAnchor.UpperCenter;
            _contentVlg.childControlWidth = true;
            _contentVlg.childControlHeight = true;
            _contentVlg.childForceExpandWidth = true;
            _contentVlg.childForceExpandHeight = false;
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
            _headerControlsRt = CreateRect("HeaderControls", _awningRt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -ModernHudView.CoinPillHeight), Vector2.zero);

            // Left: Round close button tucked into awning
            var closeRt = CreateRect("BtnClose", _headerControlsRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(36f, 0f), new Vector2(92f, 92f));
            closeRt.pivot = new Vector2(0f, 0.5f);
            var closeImg = closeRt.gameObject.AddComponent<Image>();
            closeImg.sprite = LoadHomeSprite("common_btn_close_red") ?? _roundedSp;
            closeImg.preserveAspect = true;
            closeRt.gameObject.AddComponent<Button>().onClick.AddListener(Hide);
            closeRt.gameObject.AddComponent<CommonButtonMotion>();

            // Keep the gold frame's rounded ends intact across all three counters.
            var stockPill = CreateRect("BoosterStockPill", _headerControlsRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-96f, 0f), new Vector2(568f, ModernHudView.CoinPillHeight));
            var spImg = stockPill.gameObject.AddComponent<Image>();
            spImg.raycastTarget = false;
            spImg.type = Image.Type.Sliced;
            _undoStock = CreateStockCounter(stockPill, "undo", -176f);
            _hintStock = CreateStockCounter(stockPill, "hint", 0f);
            _ropeStock = CreateStockCounter(stockPill, "rope", 176f);

            // Right: Live Coin Balance pill inside awning
            _coinPillRt = ModernHudView.CreateCoinPill(_headerControlsRt, null,
                out var cpBg, out var coinIcon, out _balanceText);
            ModernHudView.ApplyCoinArt(cpBg, coinIcon, BoardVisualTheme.FruitSwipeArt);
            var frame = cpBg.sprite;
            if (frame != null)
            {
                float cap = Mathf.Min(frame.rect.height * .6f, frame.rect.width * .45f);
                _stockFrame = Sprite.Create(frame.texture, frame.rect, Vector2.one * .5f,
                    frame.pixelsPerUnit, 0, SpriteMeshType.FullRect, new Vector4(cap, 0, cap, 0));
                spImg.sprite = _stockFrame;
                spImg.pixelsPerUnitMultiplier = frame.rect.height / (ModernHudView.CoinPillHeight * spImg.pixelsPerUnit);
            }
            else spImg.sprite = _roundedSp;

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
            _noAdsSp = LoadRawShopSprite("shop_no_ads");
            _sealPurpleSp = LoadRawShopSprite("shop_seal_purple");
            _sealCoralSp = LoadRawShopSprite("shop_seal_coral");
            _videoIconSp = LoadRawShopSprite("shop_video_icon");

            _coinPileSps = new Sprite[4];
            for (int i = 0; i < _coinPileSps.Length; i++)
                _coinPileSps[i] = LoadRawShopSprite("shop_coins_" + (i + 1)) ?? LoadHomeSprite("game_coin_icon");
        }

        private void BuildMarketSections()
        {
            var mgr = ShopManager.Instance;

            // =========================================================================
            // 1. SPECIAL SECTION (Remove Ads $2.99 & $4.99, Starter Pack, Piggy Bank, Chests)
            // =========================================================================
            AddSectionTitle("SecSpecial", "ƯU ĐÃI ĐẶC BIỆT", "SPECIAL", null);
            BuildWideNoAdsCard(mgr.GetItem("com.chp.fruitstreak.remove_ads"), false);
            BuildWideNoAdsCard(mgr.GetItem("com.chp.fruitstreak.remove_ads_plus"), true);
            BuildStarterPackCard(mgr.GetItem("com.chp.fruitstreak.starter_pack"));
            BuildPiggyBankCard(mgr.GetItem("com.chp.fruitstreak.piggy_bank"));

            var chestRow = CreateGridRow("ChestRow", 18f, 362f);
            BuildChestSlotCard(chestRow, mgr.GetItem("com.chp.fruitstreak.orchard_bundle"), _sealCoralSp);
            BuildChestSlotCard(chestRow, mgr.GetItem("com.chp.fruitstreak.mega_harvest"), _sealPurpleSp);

            // =========================================================================
            // 2. COINS SECTION (3-Column Reference Market Grid: Daily Free/Ad + 3 Coin Packs)
            // =========================================================================
            AddSectionTitle("SecCoins", "XU & QUÀ MỖI NGÀY", "COINS", LoadHomeSprite("game_coin_icon"));

            var coinRow1 = CreateGridRow("CoinRow1", 16f, 336f);
            BuildThreeColDailyCard(coinRow1, mgr.GetItem("daily_free_coins"), _coinPileSps[0], false);
            BuildThreeColDailyCard(coinRow1, mgr.GetItem("daily_ad_coins"), _coinPileSps[1], true);
            BuildThreeColCoinPackCard(coinRow1, mgr.GetItem("com.chp.fruitstreak.coins_1000"), _coinPileSps[0], null);

            var coinRow2 = CreateGridRow("CoinRow2", 16f, 336f);
            BuildThreeColCoinPackCard(coinRow2, mgr.GetItem("com.chp.fruitstreak.coins_5500"), _coinPileSps[2], _sealPurpleSp);
            BuildThreeColCoinPackCard(coinRow2, mgr.GetItem("com.chp.fruitstreak.coins_12000"), _coinPileSps[3], _sealCoralSp);
            BuildThreeColDailyCard(coinRow2, mgr.GetItem("daily_ad_booster"), LoadHomeSprite("chest"), true);

            // =========================================================================
            // 3. BOOSTERS SECTION (Coin Shop - Spend In-Game Coins!)
            // =========================================================================
            AddSectionTitle("SecBoosters", "ĐỔI XU LẤY VẬT PHẨM", "BOOSTERS", LoadHudSprite("play_btn_rope"));

            var bRow1 = CreateGridRow("BoosterRow1", 16f, 336f);
            BuildThreeColCoinBoosterCard(bRow1, mgr.GetItem("coin_undo_3"));
            BuildThreeColCoinBoosterCard(bRow1, mgr.GetItem("coin_hint_3"));
            BuildThreeColCoinBoosterCard(bRow1, mgr.GetItem("coin_rope_1"));

            var bRow2 = CreateGridRow("BoosterRow2", 18f, 336f);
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
            var card = CreateWoodFrameCard(_content, "Card_" + item.id, 320f);

            // Big iconic red NO AD sign on left (1:1 reference image!)
            CreateIcon("NoAdSign", card, new Vector2(-268f, 4f), new Vector2(168f, 168f), _noAdsSp);
            if (isPlus)
                CreateIcon("PlusBonus", card, new Vector2(-174f, -38f), new Vector2(80f, 80f), LoadHomeSprite("chest"));

            var title = CreateTmp("Title", card, new Vector2(106f, 111f), new Vector2(460f, 44f), "", 33, TextAlignmentOptions.Center, InkEspresso, OutlineStyle.None);
            title.fontStyle = FontStyles.Bold;
            title.enableAutoSizing = true; title.fontSizeMin = 22f; title.fontSizeMax = 33f;

            CreateRewards(card, item, 106f, 14f, 116f, 84f);

            var btn = CreatePillButton(card, new Vector2(106f, -94f), new Vector2(296f, 68f), _btnGreenSp, OutlineStyle.Green, out var btnImg, out var btnTxt);
            btn.onClick.AddListener(() => OnBuyClicked(item.id));

            TMP_Text sealTxt = null;
            if (isPlus)
                CreateCornerSeal(card, _sealPurpleSp, out sealTxt, 88f);

            _refreshCallbacks.Add(() =>
            {
                bool vi = GodotLocalization.IsVietnamese;
                var mgr = ShopManager.Instance;
                title.text = item.GetTitle(vi).ToUpperInvariant();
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
            var card = CreateWoodFrameCard(_content, "Card_Starter", 320f);
            _starterCardGo = card.gameObject;

            CreateIcon("ChestIcon", card, new Vector2(-274f, 4f), new Vector2(158f, 158f), LoadHomeSprite("chest"));
            CreateCornerSeal(card, _sealCoralSp, out var sealTxt, 88f);

            var title = CreateTmp("Title", card, new Vector2(84f, 111f), new Vector2(480f, 44f), "", 33, TextAlignmentOptions.Center, InkEspresso, OutlineStyle.None);
            title.fontStyle = FontStyles.Bold;
            CreateRewards(card, item, 84f, 14f, 116f, 84f);

            var btn = CreatePillButton(card, new Vector2(84f, -94f), new Vector2(296f, 68f), _btnGreenSp, OutlineStyle.Green, out _, out var btnTxt);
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
                btnTxt.text = mgr.GetDisplayPrice(item, vi);
            });
        }

        private void BuildPiggyBankCard(ShopItemDef item)
        {
            if (item == null) return;
            var card = CreateWoodFrameCard(_content, "Card_Piggy", 296f);

            CreateIcon("PiggyIcon", card, new Vector2(-274f, -6f), new Vector2(162f, 162f), LoadHomeSprite("piggy"));
            CreateCornerSeal(card, _sealCoralSp, out var sealTxt, 88f);

            var title = CreateTmp("Title", card, new Vector2(82f, 96f), new Vector2(460f, 42f), "", 32, TextAlignmentOptions.Center, InkEspresso, OutlineStyle.None);
            title.fontStyle = FontStyles.Bold;
            var desc = CreateTmp("Desc", card, new Vector2(82f, 52f), new Vector2(470f, 32f), "", 20, TextAlignmentOptions.Center, InkWarmBody, OutlineStyle.None);
            desc.enableAutoSizing = true; desc.fontSizeMin = 15f; desc.fontSizeMax = 20f;

            // Cozy wood-rimmed fill progress bar
            var barBgRt = CreateRect("PiggyBarBg", card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(82f, 4f), new Vector2(420f, 38f));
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

            var btn = CreatePillButton(card, new Vector2(82f, -72f), new Vector2(296f, 68f), _btnGoldSp, OutlineStyle.Gold, out var btnImg, out var btnTxt);
            btn.onClick.AddListener(() => OnBuyClicked(item.id));

#if UNITY_EDITOR || SORTSTREAK_QA_TEST
            // Tucked neatly in top-left corner away from the Piggy Bank artwork
            var qaBtn = CreatePillButton(card, new Vector2(-346f, 108f), new Vector2(126f, 36f), _btnGoldSp, OutlineStyle.Gold, out _, out var qaLbl);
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
            var card = CreateWoodFrameSlotTop(slot, 266f);
            CreateCornerSeal(card, sealSp, out var sealTxt, 82f);

            var title = CreateTmp("Title", card, new Vector2(0f, 78f), new Vector2(320f, 40f), "", 29, TextAlignmentOptions.Center, InkEspresso, OutlineStyle.None);
            title.fontStyle = FontStyles.Bold;
            title.enableAutoSizing = true; title.fontSizeMin = 20f; title.fontSizeMax = 29f;

            CreateRewards(card, item, 0f, -24f, 108f, 86f);

            var btn = CreateSlotBottomButton(slot, _btnGreenSp, OutlineStyle.Green, out _, out var btnTxt);
            btn.onClick.AddListener(() => OnBuyClicked(item.id));

            _refreshCallbacks.Add(() =>
            {
                bool vi = GodotLocalization.IsVietnamese;
                sealTxt.text = item.GetBadge(vi);
                title.text = item.GetTitle(vi);
                btnTxt.text = ShopManager.Instance.GetDisplayPrice(item, vi);
            });
        }

        private void BuildThreeColDailyCard(Transform row, ShopItemDef item, Sprite iconSp, bool isVideoAd)
        {
            if (item == null) return;
            var slot = CreateSlotContainer(row, "Slot_" + item.id);
            var card = CreateWoodFrameSlotTop(slot, 240f);

            var amt = CreateTmp("Amt", card, new Vector2(0f, -75f), new Vector2(246f, 46f), "", 34, TextAlignmentOptions.Center, InkEspresso, OutlineStyle.None);
            amt.fontStyle = FontStyles.Bold;
            amt.enableAutoSizing = true; amt.fontSizeMin = 22f; amt.fontSizeMax = 34f;

            if (item.randomBooster > 0)
            {
                CreateIcon("Undo", card, new Vector2(-68f, 24f), Vector2.one * 98f, ResolveBoosterIcon("undo"));
                CreateIcon("Hint", card, new Vector2(68f, 24f), Vector2.one * 98f, ResolveBoosterIcon("hint"));
                CreateTmp("Either", card, new Vector2(0f, 24f), new Vector2(36f, 50f), "/", 32,
                    TextAlignmentOptions.Center, InkWarmBody, OutlineStyle.None);
            }
            else CreateIcon("Icon", card, new Vector2(0f, 24f), new Vector2(138f, 138f), iconSp);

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
                amt.text = (item.coins > 0 ? item.coins : item.randomBooster).ToString("N0", CultureInfo.InvariantCulture);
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

            var amt = CreateTmp("Amt", card, new Vector2(0f, -75f), new Vector2(246f, 46f), "", 36, TextAlignmentOptions.Center, InkEspresso, OutlineStyle.None);
            amt.fontStyle = FontStyles.Bold;
            amt.enableAutoSizing = true; amt.fontSizeMin = 24f; amt.fontSizeMax = 36f;

            CreateIcon("CoinPile", card, new Vector2(0f, 24f), new Vector2(146f, 146f), coinStackSp);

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
            var card = CreateWoodFrameSlotTop(slot, 240f);

            CreateCornerSeal(card, _sealCoralSp, out var sealTxt, 74f);

            CreateRewards(card, item, 0f, -6f, 128f, item.id == "coin_combo_helper" ? 100f : 128f);

            var btn = CreateSlotBottomButton(slot, _btnGoldSp, OutlineStyle.Gold, out var btnImg, out var btnTxt);
            CreateIcon("CoinSm", btn.transform, new Vector2(-68f, 2f), new Vector2(36f, 36f), LoadHomeSprite("game_coin_icon"));
            btnTxt.rectTransform.anchoredPosition = new Vector2(18f, 2f);
            btn.onClick.AddListener(() => OnBuyClicked(item.id));

            _refreshCallbacks.Add(() =>
            {
                bool vi = GodotLocalization.IsVietnamese;
                var mgr = ShopManager.Instance;
                sealTxt.text = item.GetBadge(vi);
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
                if (_root == null) return;
                if (!string.IsNullOrEmpty(res.Message))
                    ShowToast(res.Message, res.Success);
                if (res.Success && res.GrantedCoins > 0)
                    _balancePulse = 0.34f;
                RefreshAll();
                OnShopEconomyChanged?.Invoke();
            });
        }

        private void CreateRewards(Transform parent, ShopItemDef item, float x, float y, float spacing, float size)
        {
            int count = (item.coins > 0 ? 1 : 0) + (item.undos > 0 ? 1 : 0)
                + (item.hints > 0 ? 1 : 0) + (item.ropes > 0 ? 1 : 0);
            float left = x - (count - 1) * spacing * 0.5f;
            void Add(string key, int amount)
            {
                if (amount <= 0) return;
                var sprite = key == "gold" ? LoadHomeSprite("game_coin_icon") : ResolveBoosterIcon(key);
                CreateIcon(key + "Reward", parent, new Vector2(left, y + 21f), Vector2.one * size, sprite);
                var label = CreateTmp(key + "Amount", parent, new Vector2(left, y - size * 0.5f - 2f),
                    new Vector2(spacing - 4f, 44f), amount.ToString("N0", CultureInfo.InvariantCulture),
                    36, TextAlignmentOptions.Center, InkEspresso, OutlineStyle.None);
                label.fontStyle = FontStyles.Bold;
                label.enableAutoSizing = true;
                label.fontSizeMin = 17f;
                label.fontSizeMax = 36f;
                left += spacing;
            }
            Add("gold", item.coins);
            Add("undo", item.undos);
            Add("hint", item.hints);
            Add("rope", item.ropes);
        }

        private TMP_Text CreateStockCounter(RectTransform parent, string key, float centerX)
        {
            CreateIcon(key + "Icon", parent, new Vector2(centerX - 38f, 0f),
                new Vector2(72f, 72f), ResolveBoosterIcon(key));
            var count = CreateTmp(key + "Count", parent, new Vector2(centerX + 42f, 2f),
                new Vector2(76f, 58f), "0", 46, TextAlignmentOptions.Center, InkEspresso, OutlineStyle.None);
            count.fontStyle = FontStyles.Bold;
            count.enableAutoSizing = true;
            count.fontSizeMin = 14f;
            count.fontSizeMax = 46f;
            return count;
        }

        private void RefreshAll()
        {
            var mgr = ShopManager.Instance;
            if (_balanceText != null) _balanceText.text = mgr.Coins.ToString();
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

            UiViewportMetrics.GetSafeInsets(null, out _, out float canvasHeight, out float topSafe, out _, out _, out _);
            topSafe = ModernHudView.HeaderInset(topSafe, canvasHeight);
            _lastBannerSlot = UiViewportMetrics.BannerSlot;
            float botPad = UiViewportMetrics.ComputeBottomDockPad(_root) + 28f;

            // Expand awning smoothly over notch (100% edge-to-edge full screen)
            float awningH = 242f + topSafe;

            if (_awningRt != null)
            {
                _awningRt.offsetMin = new Vector2(0f, -awningH);
                _awningRt.offsetMax = Vector2.zero;
            }
            if (_headerControlsRt != null)
            {
                _headerControlsRt.offsetMax = new Vector2(0f, -topSafe);
                _headerControlsRt.offsetMin = new Vector2(0f, -(topSafe + ModernHudView.CoinPillHeight));
            }

            // On wide tablets, keep cards cleanly centered within max 1080px column while wall/awning span 100% full width
            float sidePad = Mathf.Max(0f, (_lastRootSize.x - 1080f) * 0.5f);
            if (_viewportRt != null)
            {
                _viewportRt.offsetMin = new Vector2(sidePad, 0f);
                _viewportRt.offsetMax = new Vector2(-sidePad, -awningH);
            }
            if (_contentVlg != null)
            {
                int newBottomPad = Mathf.RoundToInt(botPad);
                if (_contentVlg.padding.bottom != newBottomPad)
                {
                    _contentVlg.padding.bottom = newBottomPad;
                    LayoutRebuilder.MarkLayoutForRebuild(_content);
                }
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
            txt.textWrappingMode = TextWrappingModes.Normal;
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
