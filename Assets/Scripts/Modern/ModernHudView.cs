using System;
using SortStreak.Polish;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SortStreak.Modern
{
    /// <summary>
    /// uGUI Gameplay HUD matching Godot Gameplay page with 100% real Godot & FruitSwipeArt sprites:
    /// - Round Home & Settings icon buttons
    /// - Wooden / Botanical Level Title plaque
    /// - Coin pill (with gold coin icon) & IQ badge pill
    /// - Quota Progress Bar with real track/fill + SortStreak/ProgressBling shader + pot/basket icon
    /// - Booster Dock (Undo with UndoGuideRipple, Hint, Add-Rope with DisabledGray, Restart) with real icon buttons & count badges
    /// - Animated Toast Banner.
    /// </summary>
    public sealed class ModernHudView : MonoBehaviour
    {
        public event Action OnHomeClicked;
        public event Action OnSettingsClicked;
        public event Action OnUndoClicked;
        public event Action OnHintClicked;
        public event Action OnAddRopeClicked;
        public event Action OnRestartClicked;

        private RectTransform _root;
        private BoardVisualTheme _theme = BoardVisualTheme.GodotFlower;

        // Top Bar visuals
        private Image _homeBgImg;
        private Image _homeIconImg;
        private Image _settingsImg;
        private Image _titlePlaqueImg;
        private Image _coinPillImg;
        private Image _coinIconImg;
        private Image _iqPillImg;
        private Image _iqIconImg;
        private Image _quotaTrackImg;
        private RectTransform _quotaBarRt;
        private Image _quotaPotIconImg;
        private Image _quotaFill;
        private Image _toastBgImg;
        private RectTransform _rankCollectBarRt;
        private Image _rankCollectBgImg;
        private Image _rankCollectIconImg;
        private TMP_Text _rankCollectText;
        private TMP_Text _rankCollectFloatText;
        private float _rankPunchTimer;
        private float _rankFloatTimer;
        private int _rankDisplayedScore;
        private int _rankFloatAccum;
        private static Material _cachedOutlineMat;
        private static readonly Color InkDarkBrown = new Color(0.35f, 0.17f, 0.05f, 1f);
        private static readonly Color InkDeepCocoa = new Color(0.28f, 0.14f, 0.05f, 1f);

        private TMP_Text _levelTitle;
        private TMP_Text _quotaText;
        private TMP_Text _coinsText;
        private TMP_Text _iqText;
        private TMP_Text _toastText;
        private CanvasGroup _toastGroup;

        private Material _progressBlingMat;
        private Image _undoRipple;
        private Image _undoRipple2;
        private Material _undoRippleMat;
        private Material _disabledGrayMat;
        private float _targetQuotaFill;
        private float _quotaPunchTimer;

        private Button _undoBtn;
        private Button _hintBtn;
        private Button _addRopeBtn;
        private TMP_Text _undoBadge;
        private TMP_Text _hintBadge;
        private TMP_Text _addRopeBadge;
        private Image _undoIcon;
        private Image _hintIcon;
        private Image _addRopeIcon;
        private Image _restartIcon;
        private Image _restartInnerIcon;
        private Image _undoBadgeBg;
        private Image _hintBadgeBg;
        private Image _addRopeBadgeBg;

        private float _blingAngle;
        private float _rippleTime;
        private bool _showUndoGuide;
        private float _toastTimer;
        private bool _lastCanUndo = true;
        private bool _lastCanAddRope = true;

        public void Build(Transform canvasParent)
        {
            if (_root != null) return;
            var reg = PolishMaterialRegistry.Instance;

            var rootGo = new GameObject("ModernHudView", typeof(RectTransform));
            rootGo.transform.SetParent(canvasParent, false);
            _root = rootGo.GetComponent<RectTransform>();
            Stretch(_root);

            var disSh = reg != null ? reg.GetShader("SortStreak/DisabledGray") : Shader.Find("SortStreak/DisabledGray");
            if (disSh != null) _disabledGrayMat = new Material(disSh);

            // Top Header Strip (responsive Left / Center / Right anchors so Free Aspect & all mobile ratios stay symmetrical!)
            var topBar = CreateRect("TopHeader", _root, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -310f), Vector2.zero);

            // Row 1 (centerline y = -82): [Home Left]   [Level Plaque Center]   [Settings Right]
            var homeRt = CreateAlignedPanel("BtnHome", topBar, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -26f), new Vector2(112f, 112f), out _homeBgImg);
            homeRt.gameObject.AddComponent<Button>().onClick.AddListener(() => OnHomeClicked?.Invoke());
            homeRt.gameObject.AddComponent<CommonButtonMotion>();
            _homeIconImg = CreateChildIcon("HomeIcon", homeRt, new Vector2(-2f, 2f), new Vector2(56f, 56f));

            var setRt = CreateAlignedPanel("BtnSettings", topBar, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-34f, -26f), new Vector2(112f, 112f), out _settingsImg);
            setRt.gameObject.AddComponent<Button>().onClick.AddListener(() => OnSettingsClicked?.Invoke());
            setRt.gameObject.AddComponent<CommonButtonMotion>();

            var titlePill = CreateAlignedPanel("TitlePill", topBar, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(620f, 108f), out _titlePlaqueImg);
            _levelTitle = CreateTmp("LevelTitle", titlePill, new Vector2(0f, 2f), new Vector2(540f, 88f), "Level 1", 46, TextAlignmentOptions.Center, InkDarkBrown, false);

            // Row 2 (centerline y = -182): Symmetrical Coin Pill & IQ Pill centered beneath TitlePlaque
            var coinPill = CreateAlignedPanel("CoinPill", topBar, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-170f, -148f), new Vector2(292f, 68f), out _coinPillImg);
            _coinIconImg = CreateChildIcon("CoinIcon", coinPill, new Vector2(-98f, 0f), new Vector2(56f, 56f));
            _coinsText = CreateTmp("CoinsText", coinPill, new Vector2(24f, 0f), new Vector2(180f, 58f), "0", 34, TextAlignmentOptions.Center, InkDarkBrown, false);

            var iqPill = CreateAlignedPanel("IqPill", topBar, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(170f, -148f), new Vector2(292f, 68f), out _iqPillImg);
            _iqIconImg = CreateChildIcon("IqIcon", iqPill, new Vector2(-96f, 0f), new Vector2(54f, 54f));
            _iqText = CreateTmp("IqText", iqPill, new Vector2(24f, 0f), new Vector2(180f, 58f), "IQ 92", 32, TextAlignmentOptions.Center, Color.white, true);

            // Row 3 (centerline y = -260): Quota Progress Bar (centered or balanced left when Rank tab is shown) + Flush-Right RankCollectBar
            _quotaBarRt = CreateAlignedPanel("QuotaBar", topBar, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -228f), new Vector2(600f, 64f), out _quotaTrackImg);
            var quotaBg = _quotaBarRt;

            var fillGo = new GameObject("QuotaFill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(quotaBg, false);
            var fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = new Vector2(0f, 0f);
            fillRt.anchorMax = new Vector2(1f, 1f);
            fillRt.offsetMin = new Vector2(18f, 11f);
            fillRt.offsetMax = new Vector2(-18f, -11f);
            _quotaFill = fillGo.GetComponent<Image>();
            _quotaFill.type = Image.Type.Filled;
            _quotaFill.fillMethod = Image.FillMethod.Horizontal;
            _quotaFill.fillAmount = 0f;
            _quotaFill.color = new Color(0.36f, 0.90f, 0.50f, 1f);

            var blingSh = reg != null ? reg.GetShader("SortStreak/ProgressBling") : Shader.Find("SortStreak/ProgressBling");
            if (blingSh != null)
            {
                _progressBlingMat = new Material(blingSh);
                var rainbowTex = reg != null ? (reg.GetTexture("rainbow") ?? reg.GetTexture("color_rainbow")) : null;
                if (rainbowTex != null)
                {
                    rainbowTex.wrapMode = TextureWrapMode.Repeat;
                    _progressBlingMat.SetTexture("_ColorTex", rainbowTex);
                }
                _progressBlingMat.SetFloat("_ColorSize", 760f);
                _quotaFill.material = _progressBlingMat;
            }

            _quotaPotIconImg = CreateChildIcon("QuotaPotIcon", quotaBg, new Vector2(-302f, 4f), new Vector2(82f, 82f));
            _quotaText = CreateTmp("QuotaText", quotaBg, Vector2.zero, Vector2.zero, "0 / 6", 32, TextAlignmentOptions.Center, Color.white, true);
            Stretch(_quotaText.rectTransform);

            // Rank Collect Bar docked FLUSH to the right screen border (matching Godot rank_collect_bar_bg.png flat-right tab design!)
            _rankCollectBarRt = CreateAlignedPanel("RankCollectBar", topBar, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, -224f), new Vector2(216f, 72f), out _rankCollectBgImg);
            GodotThemeCatalog.ApplySprite(_rankCollectBgImg, GodotThemeCatalog.GetRankCollectSprite("rank_collect_bar_bg"), new Color(0.98f, 0.90f, 0.64f, 0.96f), false);
            _rankCollectIconImg = CreateChildIcon("RankCollectIcon", _rankCollectBarRt, new Vector2(-50f, 0f), new Vector2(56f, 56f));
            _rankCollectText = CreateTmp("RankCollectScore", _rankCollectBarRt, new Vector2(36f, 0f), new Vector2(118f, 58f), "0", 34, TextAlignmentOptions.Center, InkDeepCocoa, false);
            _rankCollectFloatText = CreateTmp("RankCollectFloat", _rankCollectBarRt, new Vector2(-10f, 56f), new Vector2(180f, 44f), "", 32, TextAlignmentOptions.Center, new Color(1f, 0.88f, 0.22f, 1f), true);
            _rankCollectFloatText.gameObject.SetActive(false);
            _rankCollectBarRt.gameObject.SetActive(false);

            // Toast Banner centered cleanly below Quota bar
            var toastPanel = CreateAlignedPanel("ToastBanner", _root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -314f), new Vector2(720f, 74f), out _toastBgImg);
            _toastGroup = toastPanel.gameObject.AddComponent<CanvasGroup>();
            _toastGroup.alpha = 0f;
            _toastGroup.blocksRaycasts = false;
            _toastText = CreateTmp("ToastText", toastPanel, Vector2.zero, Vector2.zero, "", 28, TextAlignmentOptions.Center, Color.white, true);
            Stretch(_toastText.rectTransform);

            // Bottom Booster Dock
            var dock = CreateRect("BoosterDock", _root, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 54f), new Vector2(0f, 260f));
            float[] xs = { 82f, 326f, 570f, 814f };

            // 1. Undo button + dual-ring UndoGuideRipple (matching Godot undo_guide_motion.gd)
            var undoGo = CreateBoosterButton("BtnUndo", dock, new Vector2(xs[0], 26f), "Undo", () => OnUndoClicked?.Invoke(), out _undoBtn, out _undoBadge, out _undoIcon, out _undoBadgeBg);
            var ringSp = reg != null ? (reg.GetSprite("ef_ring_001") ?? reg.GetSprite("et_ring_700") ?? reg.GetSprite("et_glow_601")) : null;
            var ripSh = reg != null ? reg.GetShader("SortStreak/UndoGuideRipple") : Shader.Find("SortStreak/UndoGuideRipple");
            if (ripSh != null) _undoRippleMat = new Material(ripSh);

            var ripGo = new GameObject("UndoGuideRipple", typeof(RectTransform), typeof(Image));
            ripGo.transform.SetParent(undoGo.transform, false);
            ripGo.transform.SetAsFirstSibling();
            var ripRt = ripGo.GetComponent<RectTransform>();
            ripRt.anchorMin = new Vector2(0.5f, 0.5f);
            ripRt.anchorMax = new Vector2(0.5f, 0.5f);
            ripRt.sizeDelta = new Vector2(228f, 228f);
            _undoRipple = ripGo.GetComponent<Image>();
            _undoRipple.raycastTarget = false;
            _undoRipple.sprite = ringSp;
            if (_undoRippleMat != null) _undoRipple.material = _undoRippleMat;
            ripGo.SetActive(false);

            var ripGo2 = new GameObject("UndoGuideRippleEcho", typeof(RectTransform), typeof(Image));
            ripGo2.transform.SetParent(undoGo.transform, false);
            ripGo2.transform.SetAsFirstSibling();
            var ripRt2 = ripGo2.GetComponent<RectTransform>();
            ripRt2.anchorMin = new Vector2(0.5f, 0.5f);
            ripRt2.anchorMax = new Vector2(0.5f, 0.5f);
            ripRt2.sizeDelta = new Vector2(228f, 228f);
            _undoRipple2 = ripGo2.GetComponent<Image>();
            _undoRipple2.raycastTarget = false;
            _undoRipple2.sprite = ringSp;
            if (_undoRippleMat != null) _undoRipple2.material = _undoRippleMat;
            ripGo2.SetActive(false);

            // 2. Hint button
            CreateBoosterButton("BtnHint", dock, new Vector2(xs[1], 26f), "Hint", () => OnHintClicked?.Invoke(), out _hintBtn, out _hintBadge, out _hintIcon, out _hintBadgeBg);

            // 3. Add Rope button
            CreateBoosterButton("BtnAddRope", dock, new Vector2(xs[2], 26f), "+Rope", () => OnAddRopeClicked?.Invoke(), out _addRopeBtn, out _addRopeBadge, out _addRopeIcon, out _addRopeBadgeBg);

            // 4. Restart button (no count badge needed)
            var resetGo = CreateBoosterButton("BtnRestart", dock, new Vector2(xs[3], 26f), "Reset", () => OnRestartClicked?.Invoke(), out _, out var resetBadge, out _restartIcon, out var resetBadgeBg);
            if (resetBadgeBg != null) resetBadgeBg.gameObject.SetActive(false);
            if (resetBadge != null) resetBadge.gameObject.SetActive(false);
            _restartInnerIcon = CreateChildIcon("RestartGlyph", resetGo.GetComponent<RectTransform>(), Vector2.zero, new Vector2(96f, 96f));

            ApplyTheme(_theme);
            SetVisible(false);
        }

        public void ApplyTheme(BoardVisualTheme theme)
        {
            _theme = theme;
            if (_root == null) return;

            GodotThemeCatalog.ApplySprite(_homeBgImg,
                GodotThemeCatalog.GetThemeUiSprite(theme, "common_nav_round_bg", "FruitSwipeArt/Sprites/UI/btn_round_blue"),
                new Color(0.24f, 0.56f, 0.42f, 1f), true);
            GodotThemeCatalog.ApplySprite(_homeIconImg,
                GodotThemeCatalog.GetThemeUiSprite(theme, "Sprites/juice_sort/ic_back", "FruitSwipeArt/Sprites/UI/ic_back_arrow", "ic_back"),
                Color.white, true);

            GodotThemeCatalog.ApplySprite(_settingsImg,
                GodotThemeCatalog.GetThemeUiSprite(theme, "game_nav_settings", "FruitSwipeArt/Sprites/UI/home_settings_btn"),
                new Color(0.28f, 0.42f, 0.62f, 1f), true);

            GodotThemeCatalog.ApplySprite(_titlePlaqueImg,
                GodotThemeCatalog.GetThemeUiSprite(theme, "common_btn_bg_secondary", "FruitSwipeArt/Sprites/UI/header_wood_plaque", "common_btn_bg_tertiary"),
                new Color(0.18f, 0.34f, 0.28f, 0.94f), false);

            GodotThemeCatalog.ApplySprite(_coinPillImg,
                GodotThemeCatalog.GetThemeUiSprite(theme, "game_coin_pill_bg", "FruitSwipeArt/Sprites/UI/coin_pill_cream"),
                new Color(0.95f, 0.72f, 0.16f, 0.95f), false);
            GodotThemeCatalog.ApplySprite(_coinIconImg,
                GodotThemeCatalog.GetThemeUiSprite(theme, "game_coin_icon", "FruitSwipeArt/Sprites/UI/coin"),
                new Color(1f, 0.84f, 0.2f, 1f), true);

            GodotThemeCatalog.ApplySprite(_iqPillImg,
                GodotThemeCatalog.GetThemeUiSprite(theme, "game_coin_pill_bg", "FruitSwipeArt/Sprites/UI/btn_pill_blue"),
                new Color(0.32f, 0.52f, 0.88f, 0.92f), false);
            // Always use crisp square IQ badge icon (iq_genius_gauge is a wide 2:1 illustration that squishes inside a 54px pill icon)
            GodotThemeCatalog.ApplySprite(_iqIconImg,
                GodotThemeCatalog.GetGodotSprite("game_iq_badge") ?? GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/UI/iq_genius_gauge"),
                Color.white, true);

            // Match text contrast to each theme's plaque/pill surface luminance (cream = rich dark brown ink, blue/dark = crisp white + outline!)
            bool isFruit = theme == BoardVisualTheme.FruitSwipeArt;
            ApplyTextContrast(_levelTitle, isFruit ? InkDarkBrown : Color.white, !isFruit);
            ApplyTextContrast(_coinsText, InkDarkBrown, false);
            ApplyTextContrast(_iqText, isFruit ? Color.white : InkDarkBrown, isFruit);
            ApplyTextContrast(_rankCollectText, InkDeepCocoa, false);
            ApplyTextContrast(_quotaText, Color.white, true);

            GodotThemeCatalog.ApplySprite(_quotaTrackImg,
                GodotThemeCatalog.GetThemeUiSprite(theme, "game_iq_track", "FruitSwipeArt/Sprites/UI/iq_bar_empty", "clear_progress_track"),
                new Color(0.14f, 0.20f, 0.28f, 0.92f), false);

            var fillSp = GodotThemeCatalog.GetThemeUiSprite(theme, "clear_progress_fill", "FruitSwipeArt/Sprites/UI/iq_bar_full", "game_iq_fill");
            if (_quotaFill != null && fillSp != null)
            {
                _quotaFill.sprite = fillSp;
                _quotaFill.color = Color.white;
            }

            GodotThemeCatalog.ApplySprite(_quotaPotIconImg,
                GodotThemeCatalog.GetThemeUiSprite(theme, "Sprites/juice_sort/progress_pot_board", "FruitSwipeArt/Sprites/UI/picnic_basket_icon", "progress_pot_board"),
                Color.white, true);

            GodotThemeCatalog.ApplySprite(_toastBgImg,
                GodotThemeCatalog.GetThemeUiSprite(theme, "Sprites/juice_sort/error_toast_bg", "FruitSwipeArt/Sprites/UI/btn_pill_orange", "error_toast_bg"),
                new Color(0.12f, 0.16f, 0.24f, 0.92f), false);

            RefreshBoosterSprites();

            GodotThemeCatalog.ApplySprite(_undoBadgeBg, GodotThemeCatalog.GetGodotSprite("prop_btn_badge_bg_blue"), new Color(0.18f, 0.44f, 0.82f, 1f), true);
            GodotThemeCatalog.ApplySprite(_hintBadgeBg, GodotThemeCatalog.GetGodotSprite("prop_btn_badge_bg_orange"), new Color(0.90f, 0.54f, 0.12f, 1f), true);
            GodotThemeCatalog.ApplySprite(_addRopeBadgeBg, GodotThemeCatalog.GetGodotSprite("prop_btn_badge_bg_green"), new Color(0.22f, 0.68f, 0.36f, 1f), true);
        }

        private void RefreshBoosterSprites()
        {
            GodotThemeCatalog.ApplySprite(_undoIcon,
                GodotThemeCatalog.GetThemeUiSprite(_theme, _lastCanUndo ? "prop_btn_undo" : "prop_btn_undo_disabled",
                    _lastCanUndo ? "FruitSwipeArt/Sprites/UI/booster_undo" : "FruitSwipeArt/Sprites/UI/booster_undo_dis"),
                new Color(0.24f, 0.58f, 0.84f, 1f), true);

            GodotThemeCatalog.ApplySprite(_hintIcon,
                GodotThemeCatalog.GetThemeUiSprite(_theme, "prop_btn_hint", "FruitSwipeArt/Sprites/UI/booster_hint"),
                new Color(0.92f, 0.64f, 0.16f, 1f), true);

            GodotThemeCatalog.ApplySprite(_addRopeIcon,
                GodotThemeCatalog.GetThemeUiSprite(_theme, _lastCanAddRope ? "prop_btn_rope" : "prop_btn_rope_disabled",
                    _lastCanAddRope ? "FruitSwipeArt/Sprites/UI/booster_rope" : "FruitSwipeArt/Sprites/UI/booster_rope_dis"),
                new Color(0.32f, 0.72f, 0.44f, 1f), true);

            if (_theme == BoardVisualTheme.FruitSwipeArt)
            {
                GodotThemeCatalog.ApplySprite(_restartIcon,
                    GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/UI/booster_restart"),
                    new Color(0.78f, 0.34f, 0.36f, 1f), true);
                if (_restartInnerIcon != null) _restartInnerIcon.enabled = false;
            }
            else
            {
                GodotThemeCatalog.ApplySprite(_restartIcon,
                    GodotThemeCatalog.GetGodotSprite("Sprites/juice_sort/reset_icon_bg", "reset_icon_bg", "prop_btn_bg"),
                    new Color(0.78f, 0.34f, 0.36f, 1f), true);
                if (_restartInnerIcon != null)
                {
                    var glyph = GodotThemeCatalog.GetGodotSprite("Sprites/juice_sort/common_ic_reset", "common_ic_reset");
                    _restartInnerIcon.enabled = glyph != null;
                    GodotThemeCatalog.ApplySprite(_restartInnerIcon, glyph, Color.white, true);
                }
            }
        }

        public void SetVisible(bool visible)
        {
            if (_root != null) _root.gameObject.SetActive(visible);
        }

        public void Sync(BoardViewSnapshot snap)
        {
            if (_root == null || snap == null) return;
            _levelTitle.text = string.IsNullOrEmpty(snap.HeaderTitle) ? $"Level {snap.LevelId}" : snap.HeaderTitle;
            _coinsText.text = snap.Coins.ToString();
            _iqText.text = $"IQ {snap.IqScore}";
            _quotaText.text = $"{snap.CupsCollected} / {Mathf.Max(1, snap.CupsGoal)}";
            _targetQuotaFill = Mathf.Clamp01((float)snap.CupsCollected / Mathf.Max(1, snap.CupsGoal));
            if (_targetQuotaFill < _quotaFill.fillAmount || snap.Moves == 0)
                _quotaFill.fillAmount = _targetQuotaFill;

            // Sync Rank Collect Bar & balance QuotaBar horizontally so there is never an awkward gap
            bool showRankBar = snap.RankCollectColor >= 0 && !string.IsNullOrEmpty(snap.RankCollectIcon);
            if (_quotaBarRt != null)
                _quotaBarRt.anchoredPosition = new Vector2(showRankBar ? -62f : 0f, -228f);
            if (_rankCollectBarRt != null)
            {
                _rankCollectBarRt.gameObject.SetActive(showRankBar);
                if (showRankBar)
                {
                    GodotThemeCatalog.ApplySprite(_rankCollectIconImg, GodotThemeCatalog.GetRankCollectSprite(snap.RankCollectIcon), Color.white, true);
                    int targetScore = snap.RankSeasonScore + snap.RankRoundCollected;
                    if (_rankPunchTimer <= 0f)
                        _rankDisplayedScore = targetScore;
                    if (_rankCollectText != null)
                        _rankCollectText.text = _rankDisplayedScore.ToString();
                }
            }

            if (_undoBadge != null) _undoBadge.text = snap.UndoCount >= 0 ? snap.UndoCount.ToString() : "+";
            if (_hintBadge != null) _hintBadge.text = snap.HintCount >= 0 ? snap.HintCount.ToString() : "+";
            if (_addRopeBadge != null) _addRopeBadge.text = snap.AddRopeCount >= 0 ? snap.AddRopeCount.ToString() : "+";

            bool stateChanged = _lastCanUndo != snap.CanUndo || _lastCanAddRope != snap.CanAddRope;
            _lastCanUndo = snap.CanUndo;
            _lastCanAddRope = snap.CanAddRope;
            if (stateChanged) RefreshBoosterSprites();

            if (_undoBtn != null) _undoBtn.interactable = snap.CanUndo;
            if (_undoIcon != null) _undoIcon.material = snap.CanUndo ? null : _disabledGrayMat;

            if (_addRopeBtn != null) _addRopeBtn.interactable = snap.CanAddRope;
            if (_addRopeIcon != null) _addRopeIcon.material = snap.CanAddRope ? null : _disabledGrayMat;

            _showUndoGuide = snap.IsDead && snap.CanUndo;
            if (_undoRipple != null) _undoRipple.gameObject.SetActive(_showUndoGuide);
            if (_undoRipple2 != null) _undoRipple2.gameObject.SetActive(_showUndoGuide);
            if (!_showUndoGuide && _undoIcon != null)
            {
                _undoIcon.rectTransform.localScale = Vector3.one;
                _undoIcon.rectTransform.localRotation = Quaternion.identity;
            }

            if (!string.IsNullOrEmpty(snap.ToastMessage))
                ShowToast(snap.ToastMessage);
        }

        public void PulseQuotaHarvest()
        {
            _quotaPunchTimer = 0.28f;
        }

        public void PulseRankCollect(int addedCount)
        {
            if (_rankCollectBarRt == null || !_rankCollectBarRt.gameObject.activeSelf) return;
            _rankDisplayedScore += Mathf.Max(1, addedCount);
            if (_rankCollectText != null) _rankCollectText.text = _rankDisplayedScore.ToString();
            _rankPunchTimer = 0.22f;
            if (_rankFloatTimer <= 0f) _rankFloatAccum = 0;
            _rankFloatAccum += Mathf.Max(1, addedCount);
            _rankFloatTimer = 0.85f;
            if (_rankCollectFloatText != null)
            {
                _rankCollectFloatText.gameObject.SetActive(true);
                _rankCollectFloatText.text = $"+{_rankFloatAccum}";
                _rankCollectFloatText.rectTransform.anchoredPosition = new Vector2(0f, 52f);
            }
        }

        public void ShowToast(string msg, float seconds = 1.6f)
        {
            if (_toastText == null) return;
            _toastText.text = msg;
            _toastTimer = seconds;
            if (_toastGroup != null) _toastGroup.alpha = 1f;
        }

        private void Update()
        {
            if (_root == null || !_root.gameObject.activeInHierarchy) return;
            float dt = Time.unscaledDeltaTime;

            if (_progressBlingMat != null)
            {
                _blingAngle += dt * 1.4f;
                _progressBlingMat.SetFloat("_Angle", _blingAngle);
            }

            if (_quotaFill != null)
            {
                _quotaFill.fillAmount = Mathf.MoveTowards(_quotaFill.fillAmount, _targetQuotaFill, dt * 1.45f);
            }
            if (_quotaPunchTimer > 0f && _quotaPotIconImg != null)
            {
                _quotaPunchTimer = Mathf.Max(0f, _quotaPunchTimer - dt);
                float u = 1f - _quotaPunchTimer / 0.28f;
                float s = 1f + 0.28f * Mathf.Sin(u * Mathf.PI);
                _quotaPotIconImg.rectTransform.localScale = Vector3.one * s;
                if (_quotaPunchTimer <= 0f) _quotaPotIconImg.rectTransform.localScale = Vector3.one;
            }

            // Godot undo_guide_motion.gd: 2.0s cycle (icon grow/shake +-13 deg + dual expanding ripple rings)
            if (_showUndoGuide && _undoRipple != null)
            {
                _rippleTime = Mathf.Repeat(_rippleTime + dt, 2.0f);
                ApplyUndoRing(_undoRipple, _rippleTime - 0.18f, 1.0f);
                if (_undoRipple2 != null)
                    ApplyUndoRing(_undoRipple2, _rippleTime - 0.44f, 0.65f);

                if (_undoIcon != null)
                {
                    float sc = 1f;
                    float rotDeg = 0f;
                    if (_rippleTime < 0.20f)
                    {
                        float u = _rippleTime / 0.20f;
                        sc = Mathf.Lerp(1f, 1.28f, u);
                    }
                    else if (_rippleTime < 0.48f)
                    {
                        sc = 1.28f;
                        float u = (_rippleTime - 0.20f) / 0.28f;
                        rotDeg = Mathf.Sin(u * Mathf.PI * 2f) * 13f;
                    }
                    else if (_rippleTime < 0.62f)
                    {
                        float u = (_rippleTime - 0.48f) / 0.14f;
                        sc = Mathf.Lerp(1.28f, 1f, u);
                    }
                    _undoIcon.rectTransform.localScale = Vector3.one * sc;
                    _undoIcon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, rotDeg);
                }
            }

            if (_toastTimer > 0f && _toastGroup != null)
            {
                _toastTimer -= dt;
                _toastGroup.alpha = Mathf.Clamp01(_toastTimer * 2.5f);
            }

            if (_rankPunchTimer > 0f && _rankCollectIconImg != null)
            {
                _rankPunchTimer = Mathf.Max(0f, _rankPunchTimer - dt);
                float u = 1f - _rankPunchTimer / 0.22f;
                float s = 1f + 0.26f * Mathf.Sin(u * Mathf.PI);
                _rankCollectIconImg.rectTransform.localScale = Vector3.one * s;
            }
            if (_rankFloatTimer > 0f && _rankCollectFloatText != null)
            {
                _rankFloatTimer = Mathf.Max(0f, _rankFloatTimer - dt);
                float u = 1f - _rankFloatTimer / 0.85f;
                _rankCollectFloatText.rectTransform.anchoredPosition = new Vector2(0f, 52f + u * 44f);
                _rankCollectFloatText.alpha = 1f - Mathf.Clamp01((u - 0.5f) * 2f);
                if (_rankFloatTimer <= 0f)
                {
                    _rankCollectFloatText.gameObject.SetActive(false);
                    _rankFloatAccum = 0;
                }
            }
        }

        private static void ApplyUndoRing(Image ring, float age, float strength)
        {
            if (age < 0f || age > 0.65f)
            {
                ring.color = new Color(1f, 0.96f, 0.65f, 0f);
                return;
            }
            float u = age / 0.65f;
            float fadeIn = Mathf.Clamp01(age / 0.045f);
            float fadeOut = 1f - Mathf.Clamp01((age - 0.12f) / 0.53f);
            ring.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.90f, 1.50f, u);
            ring.color = new Color(1f, 0.96f, 0.68f, fadeIn * fadeOut * 0.92f * strength);
        }

        private static RectTransform CreateRect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = oMin;
            rt.offsetMax = oMax;
            return rt;
        }

        private static RectTransform CreateAlignedPanel(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 anchoredPos, Vector2 size, out Image img)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            img = go.GetComponent<Image>();
            return rt;
        }

        private static void ApplyTextContrast(TMP_Text tmp, Color textColor, bool outlined)
        {
            if (tmp == null) return;
            tmp.color = textColor;
            if (outlined)
            {
                if (_cachedOutlineMat == null && tmp.font != null && tmp.font.material != null)
                {
                    _cachedOutlineMat = new Material(tmp.font.material);
                    _cachedOutlineMat.EnableKeyword("OUTLINE_ON");
                    _cachedOutlineMat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.22f);
                    _cachedOutlineMat.SetColor(ShaderUtilities.ID_OutlineColor, new Color32(34, 20, 10, 240));
                    _cachedOutlineMat.SetFloat(ShaderUtilities.ID_FaceDilate, 0.06f);
                }
                if (_cachedOutlineMat != null)
                    tmp.fontSharedMaterial = _cachedOutlineMat;
            }
            else if (tmp.font != null && tmp.font.material != null)
            {
                tmp.fontSharedMaterial = tmp.font.material;
            }
        }

        private static Image CreateChildIcon(string name, RectTransform parent, Vector2 offset, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = offset;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.raycastTarget = false;
            img.preserveAspect = true;
            return img;
        }

        private static GameObject CreateBoosterButton(string name, Transform parent, Vector2 bottomLeft, string label, Action onClick, out Button btn, out TMP_Text badge, out Image iconImg, out Image badgeBgImg)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(CommonButtonMotion));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = bottomLeft;
            rt.sizeDelta = new Vector2(182f, 182f);
            iconImg = go.GetComponent<Image>();
            iconImg.preserveAspect = true;
            btn = go.GetComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());

            // Crisp sub-label below the art button
            var lbl = CreateTmp("SubLabel", rt, new Vector2(0f, -104f), new Vector2(180f, 40f), label, 24, TextAlignmentOptions.Center, Color.white, true);
            lbl.raycastTarget = false;

            // Count badge pill in top-right corner
            var badgeBg = new GameObject("Badge", typeof(RectTransform), typeof(Image));
            badgeBg.transform.SetParent(go.transform, false);
            var brt = badgeBg.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(1f, 1f);
            brt.anchorMax = new Vector2(1f, 1f);
            brt.pivot = new Vector2(1f, 1f);
            brt.anchoredPosition = new Vector2(8f, 8f);
            brt.sizeDelta = new Vector2(68f, 58f);
            badgeBgImg = badgeBg.GetComponent<Image>();
            badgeBgImg.raycastTarget = false;
            badge = CreateTmp("Count", brt, Vector2.zero, Vector2.zero, "3", 25, TextAlignmentOptions.Center, Color.white, true);
            Stretch(badge.rectTransform);
            return go;
        }

        private static TMP_Text CreateTmp(string name, Transform parent, Vector2 pos, Vector2 size, string text, float fontSize, TextAlignmentOptions align, Color color, bool outlined = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var tmp = go.GetComponent<TextMeshProUGUI>();
            var reg = PolishMaterialRegistry.Instance;
            if (reg != null && reg.primaryFont != null) tmp.font = reg.primaryFont;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = align;
            tmp.color = color;
            tmp.raycastTarget = false;
            ApplyTextContrast(tmp, color, outlined);
            return tmp;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
