using System;
using System.Collections;
using System.Collections.Generic;
using SortStreak.Ads;
using SortStreak.Polish;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SortStreak.Modern
{
    /// <summary>
    /// uGUI Gameplay HUD styled 1:1 from Art Check/play custom asset sheet (PlayHud/):
    /// - Top-left glossy blue Back button + subtle Settings gear
    /// - Top-center bold "Level N" + flame "Streak N"
    /// - Top-right gold-rimmed cream Coin Pill with clover coin icon
    /// - IQ gauge, raised shelf, empty slots, collected baskets and counter
    /// - Full-width curved wooden plank + grass/clovers Bottom Booster Dock with 4 glossy gold-rimmed
    ///   round buttons (Undo + UndoGuideRipple, Hint, +Rope, Reset) & circular count badges.
    /// </summary>
    public sealed partial class ModernHudView : MonoBehaviour
    {
        private const string ArtPrefix = "FruitSwipeArt/Sprites/UI/PlayHud/";

        public event Action OnHomeClicked;
        public event Action OnSettingsClicked;
        public event Action OnShopClicked;
        public event Action OnUndoClicked;
        public event Action OnHintClicked;
        public event Action OnAddRopeClicked;
        public event Action OnRestartClicked;
#if UNITY_EDITOR || SORTSTREAK_QA_TEST
        public event Action OnQaAutoWinClicked;
        public event Action OnQaPickerClicked;
#endif

        private RectTransform _root;
        private RectTransform _topBarRt;
        private RectTransform _dockRootRt;
        private RectTransform _noMovesPanel;
        private TMP_Text _noMovesTitle, _noMovesHelp;
        private Rect _lastSafeArea;
        private Vector2 _lastScreenSize;
        private float _lastBottomPad;
        private BoardVisualTheme _theme = BoardVisualTheme.FruitSwipeArt;

        // Top HUD elements
        private Image _homeBgImg;
        private Image _settingsImg;
        private Image _flameIconImg;
        private Image _coinPillImg;
        private Image _coinIconImg;
        internal (Image icon, TMP_Text label) CoinTarget => (_coinIconImg, _coinsText);
        internal RectTransform QuotaCounter => _quotaText.rectTransform;
        private Image _iqBadgeImg;
        private RectTransform _iqScaleRow, _iqGauge;
        internal const float ShelfBottom = 478f;
        private Image _quotaFill;
        private float _displayedQuotaFill = 0.25f;
        private Sprite _slicedIqFillSp;
        private Sprite _shelfBack, _shelfLip, _iqFrame;
        private const float IqFrameHeight = 50f;
        private const float IqFillHeight = 30f;
        private RectTransform _quotaTrayRt;
        private RectTransform _basketsRowRt;
        private readonly List<Image> _basketSlots = new List<Image>();
        private Sprite _basketFullSp;
        private Sprite _basketEmptySp;

        // Bottom Dock elements
        private RectTransform _toastRt;
        private Image _toastBgImg;
        private Sprite _slicedErrorToastSp;
        private Sprite _slicedInfoToastSp;
        private float _toastAnimAge;

        // Level 1 Tutorial Banner (sits cleanly above BoosterDock, hides automatically when Toast is active or after Level 1)
        private RectTransform _tutorialRt;
        private Image _tutorialBgImg;
        private TMP_Text _tutorialText;
        private bool _tutorialVisible;

        // Rank Collect floating right-edge tab (1:1 Godot RankCollectBar: hidden during play, slides in/out on win!)
        private RectTransform _rankCollectBarRt;
        private Image _rankCollectBgImg;
        private Image _rankCollectIconImg;
        private TMP_Text _rankCollectText;
        private TMP_Text _rankCollectFloatText;
        private float _rankBarSlideOffset = 220f;
        private bool _rankBarPresenting;
        private float _rankPunchTimer;
        private float _rankFloatTimer;
        private int _rankDisplayedScore;
        private int _rankFloatAccum;
        private Coroutine _rankImpactRoutine;
        private Vector2 _rankIconBasePos = new Vector2(-42f, 0f);

        private TMP_Text _levelTitle;
        private TMP_Text _streakText;
        private RectTransform _streakRow;
        private TMP_Text _coinsText;
        private TMP_Text _quotaText;
        private TMP_Text _toastText;
        private CanvasGroup _toastGroup;

        private Material _progressBlingMat;
        private BoosterGuide _undoGuide;
        private BoosterGuide _ropeGuide;
        private Material _undoRippleMat;
        private Material _disabledGrayMat;
        private float _targetQuotaFill;
        private float _quotaPunchTimer;
        private int _lastBasketGoal = -1;
        private int _lastBasketCollected = -1;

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
        private Image _undoBadgeBg;
        private Image _hintBadgeBg;
        private Image _addRopeBadgeBg;
        private struct BoosterPillRefs
        {
            public GameObject Root;
            public Image Bg;
            public Image Icon;
            public TMP_Text Label;
        }

        private BoosterPillRefs _undoPill;
        private BoosterPillRefs _hintPill;
        private BoosterPillRefs _addRopePill;
        private Sprite _coinIconSp;
        private Sprite _adPlayIconSp;
        private Sprite _pillOrangeSp;
        private Sprite _pillGreenSp;

        private float _blingAngle;
        private float _rippleTime;
        private sealed class BoosterGuide
        {
            private readonly Image _icon;
            private readonly Image _ring;
            private readonly Image _echo;
            public bool Active { get; private set; }

            public BoosterGuide(Transform parent, Image icon, Sprite sprite, Material material)
            {
                _icon = icon;
                _ring = CreateRing("BoosterRipple");
                _echo = CreateRing("BoosterRippleEcho");

                Image CreateRing(string name)
                {
                    var go = new GameObject(name, typeof(RectTransform), typeof(Image));
                    go.transform.SetParent(parent, false);
                    go.transform.SetAsFirstSibling();
                    var ring = go.GetComponent<Image>();
                    ring.rectTransform.sizeDelta = new Vector2(226f, 226f);
                    ring.raycastTarget = false;
                    ring.sprite = sprite;
                    ring.material = material;
                    ring.color = Color.clear;
                    go.SetActive(false);
                    return ring;
                }
            }

            public void SetActive(bool active)
            {
                if (Active == active) return;
                Active = active;
                _ring.gameObject.SetActive(active);
                _echo.gameObject.SetActive(active);
                if (active) return;
                _icon.rectTransform.localScale = Vector3.one;
                _icon.rectTransform.localRotation = Quaternion.identity;
            }

            public void Animate(float time, float scale, Quaternion rotation)
            {
                if (!Active) return;
                ApplyUndoRing(_ring, time - 0.18f, 1f);
                ApplyUndoRing(_echo, time - 0.44f, 0.65f);
                _icon.rectTransform.localScale = Vector3.one * scale;
                _icon.rectTransform.localRotation = rotation;
            }
        }
        private float _toastTimer;
        private bool _lastCanUndo = true;
        private bool _lastCanAddRope = true;

        private static Material _cachedOutlineMat;
        private static readonly Color InkDarkBrown = new Color(0.35f, 0.17f, 0.05f, 1f);
        private static readonly Color InkDeepCocoa = new Color(0.28f, 0.14f, 0.05f, 1f);
        private static readonly Color InkWarmStreak = new Color32(223, 78, 66, 255);
        private static readonly Color HeaderInk = new Color32(23, 34, 48, 255);

        private CanvasGroup _hudInput;

        public void Build(Transform canvasParent)
        {
            if (_root != null) return;
            var reg = PolishMaterialRegistry.Instance;

            var rootGo = new GameObject("ModernHudView", typeof(RectTransform));
            rootGo.transform.SetParent(canvasParent, false);
            _root = rootGo.GetComponent<RectTransform>();
            _hudInput = rootGo.AddComponent<CanvasGroup>();
            Stretch(_root);

            var disSh = reg != null ? reg.GetShader("SortStreak/DisabledGray") : Shader.Find("SortStreak/DisabledGray");
            if (disSh != null) _disabledGrayMat = new Material(disSh);

            // Cache basket state sprites
            _basketFullSp = GodotThemeCatalog.LoadResourceSprite(ArtPrefix + "play_basket_full");
            _basketEmptySp = GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/Baskets/quota_basket_empty")
                ?? GodotThemeCatalog.LoadResourceSprite(ArtPrefix + "play_basket_ghost");

            // =========================================================================
            // 1. TOP HEADER (exact match to Play reference Image 1 + SafeArea notch clearance)
            // =========================================================================
            var topBar = CreateRect("TopHeader", _root, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -520f), Vector2.zero);
            _topBarRt = topBar;

            // Top-Left: Glossy blue round Back button in golden wooden ring
            var homeRt = CreateAlignedPanel("BtnHome", topBar, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -1f), new Vector2(116f, 116f), out _homeBgImg);
            homeRt.gameObject.AddComponent<Button>().onClick.AddListener(() => OnHomeClicked?.Invoke());
            homeRt.gameObject.AddComponent<CommonButtonMotion>();

            var restartRt = CreateAlignedPanel("BtnRestart", topBar, homeRt.anchorMin, homeRt.pivot,
                homeRt.anchoredPosition + Vector2.right * (homeRt.sizeDelta.x + 14f), homeRt.sizeDelta, out _restartIcon);
            restartRt.gameObject.AddComponent<Button>().onClick.AddListener(() => OnRestartClicked?.Invoke());
            restartRt.gameObject.AddComponent<CommonButtonMotion>();

            // Settings gear hidden on gameplay HUD per UX request (Settings remains accessible from Home)
            var setRt = CreateAlignedPanel("BtnSettings", topBar, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(162f, -38f), new Vector2(78f, 78f), out _settingsImg);
            setRt.gameObject.AddComponent<Button>().onClick.AddListener(() => OnSettingsClicked?.Invoke());
            setRt.gameObject.AddComponent<CommonButtonMotion>();
            setRt.gameObject.SetActive(false);

#if UNITY_EDITOR || SORTSTREAK_QA_TEST
            // Keep QA controls below the navigation row and clear of the level title.
            var qaWinRt = CreateAlignedPanel("BtnQaAutoWin", topBar, homeRt.anchorMin, homeRt.pivot, new Vector2(40f, -126f), new Vector2(116f, 48f), out var qaWinImg);
            qaWinImg.color = new Color32(46, 176, 68, 240);
            qaWinRt.gameObject.AddComponent<Button>().onClick.AddListener(() => OnQaAutoWinClicked?.Invoke());
            qaWinRt.gameObject.AddComponent<CommonButtonMotion>();
            CreateTmp("QaWinLabel", qaWinRt, Vector2.zero, new Vector2(110f, 42f), "WIN", 26, TextAlignmentOptions.Center, Color.white, true);

            var qaLvRt = CreateAlignedPanel("BtnQaLevelPick", topBar, restartRt.anchorMin, restartRt.pivot, new Vector2(170f, -126f), new Vector2(116f, 48f), out var qaLvImg);
            qaLvImg.color = new Color32(36, 134, 224, 240);
            qaLvRt.gameObject.AddComponent<Button>().onClick.AddListener(() => OnQaPickerClicked?.Invoke());
            qaLvRt.gameObject.AddComponent<CommonButtonMotion>();
            CreateTmp("QaLvLabel", qaLvRt, Vector2.zero, new Vector2(110f, 42f), "LV", 26, TextAlignmentOptions.Center, Color.white, true);
#endif

            _levelTitle = CreateTmp("LevelTitle", topBar, Vector2.zero, new Vector2(480f, 70f), "Level 1", 62, TextAlignmentOptions.Center, HeaderInk, false);
            var lvlRt = _levelTitle.rectTransform;
            lvlRt.anchorMin = new Vector2(0.5f, 1f);
            lvlRt.anchorMax = new Vector2(0.5f, 1f);
            lvlRt.pivot = new Vector2(0.5f, 1f);
            lvlRt.anchoredPosition = new Vector2(0f, -8f);

            var streakRow = CreateRect("StreakRow", topBar, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-210f, -132f), new Vector2(210f, -84f));
            _streakRow = streakRow;
            var streakHlg = streakRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            streakHlg.spacing = 6f;
            streakHlg.childAlignment = TextAnchor.MiddleCenter;
            // Size the flame and localized label in one layout pass, then center the pair.
            streakHlg.childControlWidth = true;
            streakHlg.childControlHeight = false;
            streakHlg.childForceExpandWidth = false;
            streakHlg.childForceExpandHeight = false;

            _flameIconImg = CreateChildIcon("FlameIcon", streakRow, Vector2.zero, new Vector2(40f, 46f));
            var flameLayout = _flameIconImg.gameObject.AddComponent<LayoutElement>();
            flameLayout.minWidth = flameLayout.preferredWidth = 40f;
            _flameIconImg.gameObject.AddComponent<IconEntrance>();
            _streakText = CreateTmp("StreakText", streakRow, Vector2.zero, new Vector2(0f, 46f), "Streak 0", 33, TextAlignmentOptions.Left, InkWarmStreak, false);
            _streakText.textWrappingMode = TextWrappingModes.NoWrap;
            _streakText.enableAutoSizing = true;
            _streakText.fontSizeMin = 20f;
            _streakText.fontSizeMax = 33f;

            CreateCoinPill(topBar, () => OnShopClicked?.Invoke(), out _coinPillImg, out _coinIconImg, out _coinsText);

            // =========================================================================
            // 2. WOODEN IQ + BASKET QUOTA TRAY (relaxed vertical spacing with airy sky pocket!)
            // =========================================================================
            var topCenter = new Vector2(0.5f, 1f);
            var counter = CreateAlignedPanel("QuotaCounter", topBar, topCenter, topCenter,
                new Vector2(0f, -ShelfBottom + 92f), new Vector2(188f, 92f), out var tab);
            tab.sprite = GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/UI/coin_pill_cream");
            tab.raycastTarget = false;
            _quotaText = CreateTmp("QuotaText", counter, new Vector2(0f, -16f), new Vector2(170f, 50f),
                "0/10", 37, TextAlignmentOptions.Center, InkDarkBrown, false);

            var trayRt = CreateRect("QuotaTray", topBar, topCenter, topCenter,
                new Vector2(-502f, -426f), new Vector2(502f, -232f));
            _quotaTrayRt = trayRt;
            var bottomCenter = new Vector2(0.5f, 0f);
            var wood = GodotThemeCatalog.LoadResourceTexture("BotanicalArt/Sprites/quota_shelf_toptab");
            if (wood != null)
            {
                // The 400x96 atlas has straight sides down to row 71. Extend those
                // behind the ledge so no curved cutouts show at the two lower corners.
                var backing = CreateAlignedPanel("ShelfBacking", trayRt, topCenter, topCenter,
                    Vector2.zero, new Vector2(1004f, -17f), out var shelf);
                backing.anchorMin = bottomCenter;
                _shelfBack = Sprite.Create(wood, new Rect(0, 32, 400, 64), Vector2.one * 0.5f,
                    100f, 0, SpriteMeshType.FullRect, new Vector4(168f, 0f, 168f, 44f));
                shelf.sprite = _shelfBack;
                shelf.type = Image.Type.Sliced;
                shelf.pixelsPerUnitMultiplier = 0.60f;
                shelf.raycastTarget = false;

                // The outer edge of the panel starts 9 texels in, the ledge starts 4 in.
                float inset = (9f - 4f) / shelf.pixelsPerUnitMultiplier;
                CreateAlignedPanel("ShelfLedge", trayRt, bottomCenter, topCenter,
                    new Vector2(0f, 24f), new Vector2(backing.rect.width - 2f * inset, 14f / shelf.pixelsPerUnitMultiplier), out var ledge);
                _shelfLip = Sprite.Create(wood, new Rect(0, 0, 400, 14), Vector2.one * 0.5f,
                    100f, 0, SpriteMeshType.FullRect, new Vector4(16f, 0f, 16f, 0f));
                ledge.sprite = _shelfLip;
                ledge.type = Image.Type.Sliced;
                ledge.pixelsPerUnitMultiplier = shelf.pixelsPerUnitMultiplier;
                ledge.raycastTarget = false;
                var cast = ledge.gameObject.AddComponent<Shadow>();
                cast.effectColor = new Color32(91, 54, 24, 52);
                cast.effectDistance = new Vector2(0f, -9f);
            }

            var iqScaleRow = CreateRect("IqScaleRow", trayRt, topCenter, topCenter, new Vector2(-260f, 4f), new Vector2(260f, 60f));
            _iqScaleRow = iqScaleRow;
            const float halfWidth = 205f;
            const float endLabel = halfWidth - 17f;
            const float division = halfWidth / 3f;
            CreateTmp("Iq40", iqScaleRow, new Vector2(-endLabel, -3f), new Vector2(88f, 42f), "40", 34, TextAlignmentOptions.Center, InkDarkBrown, false);
            CreateTmp("Iq90", iqScaleRow, new Vector2(-division, -3f), new Vector2(88f, 42f), "90", 34, TextAlignmentOptions.Center, InkDarkBrown, false);
            _iqBadgeImg = CreateChildIcon("IqBadge", iqScaleRow, new Vector2(division, 2f), new Vector2(58f, 58f));
            _iqBadgeImg.gameObject.AddComponent<IconEntrance>();
            CreateTmp("Iq180", iqScaleRow, new Vector2(endLabel, -3f), new Vector2(96f, 42f), "180", 34, TextAlignmentOptions.Center, InkDarkBrown, false);

            var gauge = CreateRect("IqTroughFrame", trayRt, topCenter, topCenter,
                new Vector2(-halfWidth, -10f - IqFrameHeight), new Vector2(halfWidth, -10f));
            _iqGauge = gauge;
            var frame = GodotThemeCatalog.LoadResourceTexture("FruitSwipeArt/Sprites/UI/iq_bar_empty");
            if (frame != null)
            {
                // Mirror the first 78 texels of the 222x56 gauge. Each half contains
                // one divider at x=60 and a fixed-width rounded outer cap.
                _iqFrame = Sprite.Create(frame, new Rect(0, 0, 78f, frame.height), Vector2.one * 0.5f,
                    100f, 0, SpriteMeshType.FullRect, new Vector4(31f, 0f, 0f, 0f));
                for (int side = -1; side <= 1; side += 2)
                {
                    var half = CreateAlignedPanel(side < 0 ? "IqTroughLeft" : "IqTroughRight", gauge,
                        topCenter, topCenter, new Vector2(side * halfWidth * 0.5f, 0f),
                        new Vector2(halfWidth, IqFrameHeight), out var img);
                    half.localScale = new Vector3(-side, 1f, 1f);
                    img.raycastTarget = false;
                    img.sprite = _iqFrame;
                    img.type = Image.Type.Sliced;
                    img.pixelsPerUnitMultiplier = frame.height / IqFrameHeight;
                }
            }
            float verticalInset = (IqFrameHeight - IqFillHeight) * 0.5f;
            var troughRt = CreateRect("IqTrough", gauge, Vector2.zero, Vector2.one,
                new Vector2(11f, verticalInset), new Vector2(-11f, -verticalInset));

            // Preserve the end caps even at the smallest nonzero progress.
            var fillGo = new GameObject("QuotaFill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(troughRt, false);
            var fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = new Vector2(0f, 0f);
            fillRt.anchorMax = new Vector2(0.25f, 1f);
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            _quotaFill = fillGo.GetComponent<Image>();
            _quotaFill.raycastTarget = false;
            _quotaFill.color = Color.white;
            ApplySlicedIqFillSprite();
            _progressBlingMat = null;

            // Align the bottoms of the empty slots and baskets to the front edge.
            var rowGo = new GameObject("BasketsRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            rowGo.transform.SetParent(trayRt, false);
            _basketsRowRt = rowGo.GetComponent<RectTransform>();
            _basketsRowRt.anchorMin = new Vector2(0.025f, 0f);
            _basketsRowRt.anchorMax = new Vector2(0.975f, 1f);
            _basketsRowRt.offsetMin = new Vector2(0f, 23f);
            _basketsRowRt.offsetMax = new Vector2(0f, -10f - IqFrameHeight);
            var hlg = rowGo.GetComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(8, 8, 2, 2);
            hlg.childAlignment = TextAnchor.LowerCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            // Rank Collect Bar tucked cleanly into open sky pocket BELOW CoinPill (-118) and ABOVE QuotaTray right wing (-224)
            // Zero overlap with BoardWoodenShelf or baskets on 9:16 portrait and all other aspect ratios!
            _rankCollectBarRt = CreateAlignedPanel("RankCollectBar", _root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, -134f), new Vector2(204f, 62f), out _rankCollectBgImg);
            GodotThemeCatalog.ApplySprite(_rankCollectBgImg, GodotThemeCatalog.GetRankCollectSprite("rank_collect_bar_bg"), new Color(0.98f, 0.90f, 0.64f, 0.96f), false);
            _rankCollectIconImg = CreateChildIcon("RankCollectIcon", _rankCollectBarRt, new Vector2(-42f, 0f), new Vector2(46f, 46f));
            _rankCollectText = CreateTmp("RankCollectScore", _rankCollectBarRt, new Vector2(30f, 0f), new Vector2(108f, 50f), "0", 29, TextAlignmentOptions.Center, InkDeepCocoa, false);
            _rankCollectFloatText = CreateTmp("RankCollectFloat", _rankCollectBarRt, new Vector2(-8f, -44f), new Vector2(160f, 40f), "", 28, TextAlignmentOptions.Center, new Color(1f, 0.88f, 0.22f, 1f), true);
            _rankCollectFloatText.gameObject.SetActive(false);
            _rankCollectBarRt.gameObject.SetActive(false);

            // Toast Banner placed cleanly in the open cream pocket ABOVE the floating Booster Dock & BELOW the ribbons (ZERO overlap with baskets!)
            _toastRt = CreateAlignedPanel("ToastBanner", _root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 264f), new Vector2(740f, 76f), out _toastBgImg);
            _toastBgImg.raycastTarget = false;
            _toastGroup = _toastRt.gameObject.AddComponent<CanvasGroup>();
            _toastGroup.alpha = 0f;
            _toastGroup.blocksRaycasts = false;
            _toastText = CreateTmp("ToastText", _toastRt, Vector2.zero, Vector2.zero, "", 28, TextAlignmentOptions.Center, InkDeepCocoa, false);
            _toastText.enableAutoSizing = true;
            _toastText.fontSizeMin = 21f;
            _toastText.fontSizeMax = 28f;
            _toastText.rectTransform.anchorMin = Vector2.zero;
            _toastText.rectTransform.anchorMax = Vector2.one;
            _toastText.rectTransform.offsetMin = new Vector2(40f, 8f);
            _toastText.rectTransform.offsetMax = new Vector2(-40f, -8f);

            // Level 1 Tutorial Guide Banner (warm cream pill with dark readable text directly above BoosterDock)
            _tutorialRt = CreateAlignedPanel("TutorialBanner", _root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 268f), new Vector2(880f, 94f), out _tutorialBgImg);
            _tutorialBgImg.raycastTarget = false;
            _tutorialText = CreateTmp("TutorialText", _tutorialRt, Vector2.zero, Vector2.zero, "", 27, TextAlignmentOptions.Center, InkDeepCocoa, false);
            _tutorialText.textWrappingMode = TextWrappingModes.Normal;
            _tutorialText.enableAutoSizing = true;
            _tutorialText.fontSizeMin = 19f;
            _tutorialText.fontSizeMax = 27f;
            _tutorialText.rectTransform.anchorMin = Vector2.zero;
            _tutorialText.rectTransform.anchorMax = Vector2.one;
            _tutorialText.rectTransform.offsetMin = new Vector2(44f, 10f);
            _tutorialText.rectTransform.offsetMax = new Vector2(-44f, -10f);
            _tutorialRt.gameObject.SetActive(false);

            // =========================================================================
            // 3. Floating booster dock above the reserved banner slot.
            // =========================================================================
            var dockRoot = CreateRect("BoosterDock", _root, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 216f));
            _dockRootRt = dockRoot;
            BuildNoMovesPanel(dockRoot);

            float[] btnXs = { -226f, 0f, 226f };
            float btnY = UiViewportMetrics.BoosterCenter;

            // 1. Undo button + dual-ring UndoGuideRipple
            var undoGo = CreateBoosterButton("BtnUndo", dockRoot, new Vector2(btnXs[0], btnY), "Undo", () => OnUndoClicked?.Invoke(), out _undoBtn, out _undoBadge, out _undoIcon, out _undoBadgeBg);
            _undoPill = CreateBoosterCoinBadge(undoGo.transform, RewardEconomy.UndoPrice);
            var ringSp = reg != null ? (reg.GetSprite("ef_ring_001") ?? reg.GetSprite("et_ring_700") ?? reg.GetSprite("et_glow_601")) : null;
            var ripSh = reg != null ? reg.GetShader("SortStreak/UndoGuideRipple") : Shader.Find("SortStreak/UndoGuideRipple");
            if (ripSh != null) _undoRippleMat = new Material(ripSh);

            _undoGuide = new BoosterGuide(undoGo.transform, _undoIcon, ringSp, _undoRippleMat);

            // 2. Hint button
            var hintGo = CreateBoosterButton("BtnHint", dockRoot, new Vector2(btnXs[1], btnY), "Hint", () => OnHintClicked?.Invoke(), out _hintBtn, out _hintBadge, out _hintIcon, out _hintBadgeBg);
            _hintPill = CreateBoosterCoinBadge(hintGo.transform, RewardEconomy.HintPrice);

            // 3. Add Rope button
            var ropeGo = CreateBoosterButton("BtnAddRope", dockRoot, new Vector2(btnXs[2], btnY), "+Rope", () => OnAddRopeClicked?.Invoke(), out _addRopeBtn, out _addRopeBadge, out _addRopeIcon, out _addRopeBadgeBg);
            _addRopePill = CreateBoosterCoinBadge(ropeGo.transform, RewardEconomy.RopePrice);
            _ropeGuide = new BoosterGuide(ropeGo.transform, _addRopeIcon, ringSp, _undoRippleMat);

            ApplyTheme(_theme);
            ApplySafeAreaLayout(true);
            SetVisible(false);
        }

        private void BuildNoMovesPanel(RectTransform dock)
        {
            EnsureSlicedToastSprites();
            var bottom = new Vector2(.5f, 0f);
            _noMovesPanel = CreateAlignedPanel("NoMovesPanel", dock, new Vector2(.5f, 1f), bottom,
                new Vector2(0f, 4f), new Vector2(890f, 234f), out var background);
            background.raycastTarget = false;
            background.sprite = _slicedErrorToastSp;
            background.type = Image.Type.Sliced;
            _noMovesTitle = CreateTmp("Title", _noMovesPanel, new Vector2(0, 49),
                new Vector2(760, 59), "", 47, TextAlignmentOptions.Center, new Color32(233, 91, 80, 255));
            _noMovesHelp = CreateTmp("Help", _noMovesPanel, new Vector2(0, -23),
                new Vector2(770, 104), "", 39, TextAlignmentOptions.Center, new Color32(76, 86, 103, 255));
            _noMovesTitle.enableAutoSizing = _noMovesHelp.enableAutoSizing = true;
            _noMovesTitle.fontSizeMin = _noMovesHelp.fontSizeMin = 24;
            _noMovesTitle.fontSizeMax = 47;
            _noMovesHelp.fontSizeMax = 39;
            _noMovesHelp.textWrappingMode = TextWrappingModes.Normal;
            _noMovesPanel.gameObject.SetActive(false);
        }

        private void SyncNoMovesPanel(bool dead)
        {
            if (dead)
            {
                if (!_noMovesPanel.gameObject.activeSelf)
                {
                    AudioService.Instance.PlaySfx("juice_dead");
                    _toastTimer = _toastGroup.alpha = 0f;
                }
                _noMovesTitle.text = GodotLocalization.IsVietnamese ? "Không còn nước đi"
                    : GodotLocalization.Tr("TIMED_CHALLENGE_DEAD_END", "No Moves Left");
                _noMovesHelp.text = GodotLocalization.IsVietnamese ? "Dùng vật phẩm hỗ trợ để tiếp tục\nhoặc bắt đầu lại"
                    : GodotLocalization.Tr("JUICE_DEAD_BOOSTER_HINT", "Use a booster to continue or restart")
                        .Replace("%1", "").Replace("%2", "");
            }
            _noMovesPanel.gameObject.SetActive(dead);
        }

        internal static float HeaderInset(float safe, float height) =>
            Mathf.Max(safe, Mathf.Clamp((height - 1920f) * 0.19f, 8f, 92f));

        internal static float DockPad(float height) =>
            Mathf.Max(UiViewportMetrics.ComputeBottomDockPad(null), height * 0.144f - UiViewportMetrics.BoosterCenter);

        private void ApplySafeAreaLayout(bool force = false)
        {
            if (_root == null) return;
            Vector2 curScreen = new Vector2(Screen.width, Screen.height);
            Rect curSafe = Screen.safeArea;
            if (!force && curScreen == _lastScreenSize && curSafe == _lastSafeArea) return;
            _lastScreenSize = curScreen;
            _lastSafeArea = curSafe;

            // Use the same expanded viewport as the board, even before CanvasScaler's first update.
            UiViewportMetrics.GetSafeInsets(null, out _, out float height, out float topSafe, out _, out _, out _);
            topSafe = HeaderInset(topSafe, height);
            float bottomPad = DockPad(height);
            _lastBottomPad = bottomPad;

            if (_topBarRt != null)
            {
                _topBarRt.offsetMax = new Vector2(0f, -topSafe);
                _topBarRt.offsetMin = new Vector2(0f, -520f - topSafe);
            }
            if (_rankCollectBarRt != null)
                _rankCollectBarRt.anchoredPosition = new Vector2(_rankBarSlideOffset, -134f - topSafe);
            if (_dockRootRt != null)
            {
                _dockRootRt.offsetMin = new Vector2(0f, bottomPad);
                _dockRootRt.offsetMax = new Vector2(0f, 216f + bottomPad);
            }
            if (_toastRt != null)
                _toastRt.anchoredPosition = new Vector2(0f, 264f + bottomPad);
            if (_tutorialRt != null)
                _tutorialRt.anchoredPosition = new Vector2(0f, 268f + bottomPad);
        }

        internal const float CoinPillHeight = 120f;

        internal static RectTransform CreateCoinPill(Transform parent, Action openShop,
            out Image background, out Image icon, out TMP_Text balance)
        {
            var pill = CreateAlignedPanel("CoinPill", parent, Vector2.one, Vector2.one,
                new Vector2(-42f, 0f), new Vector2(284f, CoinPillHeight), out background);
            background.raycastTarget = openShop != null;
            if (openShop != null)
            {
                pill.gameObject.AddComponent<Button>().onClick.AddListener(() => openShop());
                pill.gameObject.AddComponent<CommonButtonMotion>();
            }
            icon = CreateChildIcon("CoinIcon", pill, new Vector2(76f, 2f), new Vector2(72f, 72f));
            icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            balance = CreateTmp("CoinsText", pill, new Vector2(42f, 2f), new Vector2(120f, 58f),
                "0", 56, TextAlignmentOptions.Center, HeaderInk, false);
            balance.textWrappingMode = TextWrappingModes.NoWrap;
            balance.enableAutoSizing = true;
            balance.fontSizeMin = 14f;
            balance.fontSizeMax = 56f;
            return pill;
        }

        internal static void ApplyCoinArt(Image background, Image icon, BoardVisualTheme theme)
        {
            GodotThemeCatalog.ApplySprite(background,
                GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/UI/coin_pill_cream")
                ?? GodotThemeCatalog.LoadResourceSprite(ArtPrefix + "play_coin_pill")
                ?? GodotThemeCatalog.GetThemeUiSprite(theme, "game_coin_pill_bg", "FruitSwipeArt/Sprites/UI/coin_pill_cream"),
                Color.white, false);
            GodotThemeCatalog.ApplySprite(icon,
                GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/UI/FruitHome/game_coin_icon")
                ?? GodotThemeCatalog.GetThemeUiSprite(theme, "game_coin_icon", "FruitSwipeArt/Sprites/UI/coin"),
                Color.white, true);
        }

        public void ApplyTheme(BoardVisualTheme theme)
        {
            _theme = theme;
            if (_root == null) return;

            // Load custom PlayHud art assets directly (with graceful fallback to existing sprites)
            GodotThemeCatalog.ApplySprite(_homeBgImg,
                GodotThemeCatalog.LoadResourceSprite(ArtPrefix + "play_btn_back")
                ?? GodotThemeCatalog.GetThemeUiSprite(theme, "common_nav_round_bg", "FruitSwipeArt/Sprites/UI/btn_round_blue"),
                Color.white, true);

            GodotThemeCatalog.ApplySprite(_settingsImg,
                GodotThemeCatalog.GetThemeUiSprite(theme, "game_nav_settings", "FruitSwipeArt/Sprites/UI/home_settings_btn"),
                Color.white, true);

            GodotThemeCatalog.ApplySprite(_flameIconImg,
                GodotThemeCatalog.LoadResourceSprite(ArtPrefix + "play_ic_flame")
                ?? GodotThemeCatalog.GetGodotSprite("common_btn_fire_yellow"),
                Color.white, true);

            ApplyCoinArt(_coinPillImg, _coinIconImg, theme);

            GodotThemeCatalog.ApplySprite(_iqBadgeImg,
                GodotThemeCatalog.LoadResourceSprite(ArtPrefix + "play_ic_iq")
                ?? GodotThemeCatalog.GetGodotSprite("game_iq_badge"),
                Color.white, true);

            ApplySlicedIqFillSprite();

            EnsureSlicedToastSprites();
            ApplyToastStyle(false);
            if (_tutorialBgImg != null)
            {
                if (_slicedInfoToastSp != null)
                {
                    _tutorialBgImg.sprite = _slicedInfoToastSp;
                    _tutorialBgImg.type = Image.Type.Sliced;
                    _tutorialBgImg.fillCenter = true;
                    _tutorialBgImg.pixelsPerUnitMultiplier = _slicedInfoToastSp.rect.height / 94f;
                    _tutorialBgImg.color = Color.white;
                }
                else
                {
                    _tutorialBgImg.color = new Color(1.00f, 0.96f, 0.86f, 0.96f);
                }
            }

            RefreshBoosterSprites();

            GodotThemeCatalog.ApplySprite(_undoBadgeBg,
                GodotThemeCatalog.LoadResourceSprite(ArtPrefix + "play_badge_blue") ?? GodotThemeCatalog.GetGodotSprite("prop_btn_badge_bg_blue"),
                Color.white, true);
            GodotThemeCatalog.ApplySprite(_hintBadgeBg,
                GodotThemeCatalog.LoadResourceSprite(ArtPrefix + "play_badge_orange") ?? GodotThemeCatalog.GetGodotSprite("prop_btn_badge_bg_orange"),
                Color.white, true);
            GodotThemeCatalog.ApplySprite(_addRopeBadgeBg,
                GodotThemeCatalog.LoadResourceSprite(ArtPrefix + "play_badge_green") ?? GodotThemeCatalog.GetGodotSprite("prop_btn_badge_bg_green"),
                Color.white, true);
        }

        private void RefreshBoosterSprites()
        {
            GodotThemeCatalog.ApplySprite(_undoIcon,
                GodotThemeCatalog.LoadResourceSprite(ArtPrefix + "play_btn_undo")
                ?? GodotThemeCatalog.GetThemeUiSprite(_theme, "prop_btn_undo", "FruitSwipeArt/Sprites/UI/booster_undo"),
                Color.white, true);

            GodotThemeCatalog.ApplySprite(_hintIcon,
                GodotThemeCatalog.LoadResourceSprite(ArtPrefix + "play_btn_hint")
                ?? GodotThemeCatalog.GetThemeUiSprite(_theme, "prop_btn_hint", "FruitSwipeArt/Sprites/UI/booster_hint"),
                Color.white, true);

            GodotThemeCatalog.ApplySprite(_addRopeIcon,
                GodotThemeCatalog.LoadResourceSprite(ArtPrefix + "play_btn_rope")
                ?? GodotThemeCatalog.GetThemeUiSprite(_theme, "prop_btn_rope", "FruitSwipeArt/Sprites/UI/booster_rope"),
                Color.white, true);

            GodotThemeCatalog.ApplySprite(_restartIcon,
                GodotThemeCatalog.LoadResourceSprite(ArtPrefix + "play_btn_reset")
                ?? GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/UI/booster_restart"),
                Color.white, true);
        }

        public void PlayIconEntrance()
        {
            foreach (var icon in _root.GetComponentsInChildren<IconEntrance>())
                icon.PlayEntrance();
        }

        public void SetVisible(bool visible)
        {
            if (!visible) ClearTutorialIntro();
            if (_root != null) _root.gameObject.SetActive(visible);
        }

        public void SyncQuota(BoardViewSnapshot snap, int displayLimit)
        {
            if (_root == null || snap == null) return;
            int goal = Mathf.Max(1, snap.CupsGoal);
            int collected = Mathf.Clamp(snap.CupsCollected, 0, Mathf.Min(goal, displayLimit));
            _quotaText.text = $"{collected}/{goal}";

            bool showIq = snap.IqScore >= IqRound.StartScore;
            _iqScaleRow.gameObject.SetActive(showIq);
            _iqGauge.gameObject.SetActive(showIq);
            // Each divider spans a third of the bar, but the last band is only 40 points.
            _targetQuotaFill = showIq ? IqRound.Fill(snap.IqScore) : 0f;
            if (snap.Moves == 0 || _targetQuotaFill < _displayedQuotaFill)
            {
                _displayedQuotaFill = _targetQuotaFill;
                ApplyQuotaFillWidth(_displayedQuotaFill);
            }

            SyncBasketRow(collected, goal, snap.RankGiftSlotIndex, snap.RankCollectIcon, snap.HarvestedBasketColors, snap.SunColor);
        }

        public void Sync(BoardViewSnapshot snap, int displayLimit = int.MaxValue)
        {
            if (_root == null || snap == null) return;
            _hudInput.blocksRaycasts = !snap.IsWon;
            ApplySafeAreaLayout();
            SyncTutorialIntro(snap);

            _levelTitle.text = string.IsNullOrEmpty(snap.HeaderTitle) ? GodotLocalization.TrFmt("LEVEL_NUM", snap.LevelId) : snap.HeaderTitle;
            _streakRow.gameObject.SetActive(snap.ShowFruitTreeStreak);
            _levelTitle.rectTransform.anchoredPosition = new Vector2(0f, snap.ShowFruitTreeStreak ? -8f : -25f);
            if (snap.ShowFruitTreeStreak)
                _streakText.text = GodotLocalization.TrFmt("RANK_OPPONENT_STREAK", snap.WinStreak);
            var flights = GetComponent<ModernCoinFlights>();
            _coinsText.text = (flights != null ? flights.DisplayBalance(snap.Coins) : snap.Coins).ToString();

            SyncQuota(snap, displayLimit);

            // 1:1 Godot RankCollectBar: hidden offscreen during gameplay; slides in ONLY during RankCollectFlyStep on win!
            if (_rankCollectBarRt != null && !_rankBarPresenting)
            {
                if (!string.IsNullOrEmpty(snap.RankCollectIcon))
                    GodotThemeCatalog.ApplySprite(_rankCollectIconImg, GodotThemeCatalog.GetRankCollectSprite(snap.RankCollectIcon), Color.white, true);
                _rankDisplayedScore = snap.RankSeasonScore;
                if (_rankCollectText != null) _rankCollectText.text = _rankDisplayedScore.ToString();
                _rankBarSlideOffset = _rankCollectBarRt.sizeDelta.x + 16f;
                _rankCollectBarRt.gameObject.SetActive(false);
            }

            var adCfg = GodotAdManager.Instance.Config;
            int undoAdGrant = adCfg != null ? adCfg.undo_ad_grant : 3;
            int hintAdGrant = adCfg != null ? adCfg.hint_ad_grant : 3;
            int ropeAdGrant = adCfg != null ? adCfg.rope_ad_grant : 1;

            SyncBoosterBadge(_undoBadgeBg, _undoBadge, _undoPill, snap.UndoCount, RewardEconomy.UndoPrice, snap.Coins,
                undoAdGrant, snap.UndoLocked ? RewardEconomy.UndoUnlockLevel : 0);
            SyncBoosterBadge(_hintBadgeBg, _hintBadge, _hintPill, snap.HintCount, RewardEconomy.HintPrice, snap.Coins,
                hintAdGrant, snap.HintLocked ? RewardEconomy.HintUnlockLevel : 0, snap.GuidedBooster == BoosterLesson.Hint);
            if (snap.CanAddRope || snap.RopeLocked || snap.AddRopeCount > 0)
                SyncBoosterBadge(_addRopeBadgeBg, _addRopeBadge, _addRopePill, snap.AddRopeCount, RewardEconomy.RopePrice, snap.Coins,
                    ropeAdGrant, snap.RopeLocked ? RewardEconomy.RopeUnlockLevel : 0, snap.GuidedBooster == BoosterLesson.AddRope);
            else
            {
                _addRopeBadgeBg.gameObject.SetActive(false);
                _addRopePill.Root.SetActive(false);
            }

            bool stateChanged = _lastCanUndo != snap.CanUndo || _lastCanAddRope != snap.CanAddRope;
            _lastCanUndo = snap.CanUndo;
            _lastCanAddRope = snap.CanAddRope;
            if (stateChanged) RefreshBoosterSprites();

            var lesson = snap.ShowTutorialIntro ? BoosterLesson.None : snap.GuidedBooster;
            _undoBtn.interactable = snap.CanUndo && !snap.IsTutorialLevel;
            _hintBtn.interactable = !snap.HintLocked && !snap.IsDead &&
                (!snap.IsTutorialLevel || lesson == BoosterLesson.Hint);
            _addRopeBtn.interactable = snap.CanAddRope &&
                (!snap.IsTutorialLevel || lesson == BoosterLesson.AddRope);
            _undoIcon.material = snap.UndoLocked || snap.IsTutorialLevel ? _disabledGrayMat : null;
            _hintIcon.material = !_hintBtn.interactable ? _disabledGrayMat : null;
            _addRopeIcon.material = !_addRopeBtn.interactable ? _disabledGrayMat : null;
            SyncBoosterPointer(lesson);

            SyncNoMovesPanel(snap.IsDead);
            _undoGuide.SetActive(snap.IsDead && _undoBtn.interactable);
            _ropeGuide.SetActive(snap.IsDead && _addRopeBtn.interactable);
            if (!_undoGuide.Active && !_ropeGuide.Active) _rippleTime = 0f;

            if (!snap.IsDead && !string.IsNullOrEmpty(snap.ToastMessage))
                ShowToast(snap.ToastMessage);

            _tutorialVisible = !snap.IsDead && snap.IsTutorialLevel && !string.IsNullOrEmpty(snap.TutorialText);
            if (_tutorialText != null && _tutorialVisible)
                _tutorialText.text = snap.TutorialText;
            if (_tutorialRt != null)
                _tutorialRt.gameObject.SetActive(_tutorialVisible && _toastTimer <= 0.05f);
        }

        internal static float BasketSlotWidth(int slotCount, float rowWidth, out float spacing)
        {
            // Keep the handles below the IQ bar and leave space for the landing pulse.
            float cellWidth = rowWidth / slotCount;
            float width = Mathf.Min(107f, cellWidth * .90f);
            // Short rows stay centered without spreading a few baskets to opposite ends.
            spacing = slotCount == 1 ? 0f : Mathf.Min(cellWidth - width, width * 2f / 3f);
            return width;
        }

        private void SyncBasketRow(int collected, int goal, int rankGiftSlotIndex = -1, string rankIcon = "", int[] harvestedColors = null, int sunColor = -1)
        {
            if (_basketsRowRt == null) return;
            int slotCount = Mathf.Clamp(goal, 1, 14);

            if (_lastBasketGoal != slotCount)
            {
                _lastBasketGoal = slotCount;
                for (int i = _basketsRowRt.childCount - 1; i >= 0; i--)
                    Destroy(_basketsRowRt.GetChild(i).gameObject);
                _basketSlots.Clear();

                var hlg = _basketsRowRt.GetComponent<HorizontalLayoutGroup>();
                float rowWidth = _basketsRowRt.rect.width - hlg.padding.horizontal;
                float slotWidth = BasketSlotWidth(slotCount, rowWidth, out float spacing);
                hlg.spacing = spacing;
                float slotHeight = slotWidth * 1.17f;
                float trayHeight = 10f + IqFrameHeight + 10f + slotHeight + hlg.padding.bottom + _basketsRowRt.offsetMin.y;
                _quotaTrayRt.offsetMax = new Vector2(_quotaTrayRt.offsetMax.x, _quotaTrayRt.offsetMin.y + Mathf.Max(222f, trayHeight));

                for (int i = 0; i < slotCount; i++)
                {
                    var bGo = new GameObject($"BasketSlot_{i}", typeof(RectTransform), typeof(LayoutElement));
                    bGo.transform.SetParent(_basketsRowRt, false);
                    var le = bGo.GetComponent<LayoutElement>();
                    le.preferredHeight = slotHeight;
                    le.minHeight = 0f;
                    le.preferredWidth = slotWidth;
                    le.minWidth = 0f;
                    var art = new GameObject("Basket", typeof(RectTransform), typeof(Image), typeof(Shadow));
                    var img = art.GetComponent<Image>();
                    img.rectTransform.SetParent(bGo.transform, false);
                    img.rectTransform.pivot = new Vector2(0.5f, 0f);
                    img.rectTransform.sizeDelta = Vector2.zero;
                    img.rectTransform.anchoredPosition = Vector2.zero;
                    var shadow = art.GetComponent<Shadow>();
                    shadow.effectColor = new Color32(82, 55, 41, 35);
                    shadow.effectDistance = new Vector2(2f, -3f);
                    img.preserveAspect = true;
                    img.raycastTarget = false;
                    _basketSlots.Add(img);
                }
            }

            int filledCount = goal > slotCount
                ? Mathf.RoundToInt((float)collected / goal * slotCount)
                : collected;
            // A second arrival can redirect the pulse before the previous basket settles.
            if (filledCount != _lastBasketCollected && _lastBasketCollected > 0 && _lastBasketCollected <= _basketSlots.Count)
            {
                _basketSlots[_lastBasketCollected - 1].rectTransform.localScale = Vector3.one;
                _quotaPunchTimer = 0f;
            }
            int mappedGiftSlot = -1;
            if (rankGiftSlotIndex >= 0 && !string.IsNullOrEmpty(rankIcon))
            {
                mappedGiftSlot = goal > slotCount
                    ? Mathf.Clamp(Mathf.FloorToInt((float)rankGiftSlotIndex / goal * slotCount), 0, slotCount - 1)
                    : Mathf.Clamp(rankGiftSlotIndex, 0, slotCount - 1);
            }
            Sprite rankGiftSp = mappedGiftSlot >= 0 ? GodotThemeCatalog.GetRankGiftSprite(rankIcon) : null;

            for (int i = 0; i < _basketSlots.Count; i++)
            {
                var img = _basketSlots[i];
                if (img == null) continue;
                bool sun = false, giftBox = false, flowerPot = false;
                if (i < filledCount)
                {
                    if (i == mappedGiftSlot && rankGiftSp != null)
                    {
                        img.sprite = rankGiftSp;
                        giftBox = rankIcon != RankSeason.ParrotIcon;
                    }
                    else
                    {
                        int srcIdx = goal > slotCount && harvestedColors != null && harvestedColors.Length > 0
                            ? Mathf.Clamp(Mathf.FloorToInt((float)i / slotCount * goal), 0, harvestedColors.Length - 1)
                            : i;
                        int colorIdx = harvestedColors != null && srcIdx >= 0 && srcIdx < harvestedColors.Length
                            ? harvestedColors[srcIdx]
                            : -1;
                        Sprite harvestedSp = null;
                        if (colorIdx >= 0)
                        {
                            sun = sunColor >= 0 && colorIdx == sunColor;
                            flowerPot = !sun && _theme != BoardVisualTheme.FruitSwipeArt;
                            harvestedSp = sun
                                ? GodotThemeCatalog.GetSunPotSprite()
                                : GodotThemeCatalog.GetHarvestSprite(colorIdx, _theme);
                        }
                        img.sprite = harvestedSp ?? _basketFullSp;
                    }
                    img.color = Color.white;
                }
                else
                {
                    img.sprite = _basketEmptySp;
                    img.color = new Color32(255, 255, 255, 205);
                }
                // Only the art extends past the layout slot, by its transparent padding.
                float factor = ModernBoardView.BasketWidthFactor(sun, giftBox, flowerPot);
                float bottom = sun ? 31f / 198f : giftBox ? 66f / 540f : flowerPot ? 21f / 184f : 0f;
                float inset = (1f - factor) * .5f;
                float baseY = -bottom * factor / 1.17f;
                img.rectTransform.anchorMin = new Vector2(inset, baseY);
                img.rectTransform.anchorMax = new Vector2(1f - inset, baseY + factor);
            }
            _lastBasketCollected = filledCount;
        }

        public Vector3 GetRankGiftSlotWorldPos(int slotIndex)
        {
            if (_basketSlots.Count > 0)
            {
                int idx = slotIndex >= 0
                    ? Mathf.Clamp(slotIndex, 0, _basketSlots.Count - 1)
                    : Mathf.Clamp(_lastBasketCollected - 1, 0, _basketSlots.Count - 1);
                var img = _basketSlots[idx];
                if (img != null)
                {
                    var slot = (RectTransform)img.rectTransform.parent;
                    Vector3 wp = slot.TransformPoint(slot.rect.center);
                    return new Vector3(wp.x, wp.y, 0f);
                }
            }
            if (_basketsRowRt != null)
            {
                Vector3 wp = _basketsRowRt.position;
                return new Vector3(wp.x, wp.y, 0f);
            }
            return new Vector3(0f, 4.95f, 0f);
        }

        public Vector3 GetRankCollectWorldTarget()
        {
            if (_rankCollectIconImg != null && _rankCollectBarRt != null)
            {
                // Always return icon center at its fully-slid-in position (slideOffset == 0)
                Vector2 saved = _rankCollectBarRt.anchoredPosition;
                UiViewportMetrics.GetSafeInsets(_root, out _, out _, out float topSafe, out _, out _, out _);
                _rankCollectBarRt.anchoredPosition = new Vector2(0f, -134f - topSafe);
                Vector3 wp = _rankCollectIconImg.rectTransform.position;
                _rankCollectBarRt.anchoredPosition = saved;
                return new Vector3(wp.x, wp.y, 0f);
            }
            return new Vector3(2.85f, 5.28f, 0f);
        }

        /// <summary>
        /// Exact 1:1 Godot RankCollectBar.show_bar(0.30s Cubic Out): slides in from right screen edge.
        /// </summary>
        public IEnumerator ShowRankBarSlideIn(string iconName, int scoreBefore, float duration = 0.30f)
        {
            if (_rankCollectBarRt == null) yield break;
            _rankBarPresenting = true;
            if (!string.IsNullOrEmpty(iconName))
                GodotThemeCatalog.ApplySprite(_rankCollectIconImg, GodotThemeCatalog.GetRankCollectSprite(iconName), Color.white, true);

            _rankDisplayedScore = Mathf.Max(0, scoreBefore);
            if (_rankCollectText != null) _rankCollectText.text = _rankDisplayedScore.ToString();
            if (_rankCollectFloatText != null) _rankCollectFloatText.gameObject.SetActive(false);
            if (_rankCollectIconImg != null)
            {
                _rankCollectIconImg.rectTransform.anchoredPosition = _rankIconBasePos;
                _rankCollectIconImg.rectTransform.localScale = Vector3.one;
            }

            float offX = _rankCollectBarRt.sizeDelta.x + 16f;
            _rankBarSlideOffset = offX;
            _rankCollectBarRt.gameObject.SetActive(true);
            ApplyRankBarSlidePos();

            float dur = Mathf.Max(0.05f, duration);
            float t = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / dur);
                float eased = 1f - Mathf.Pow(1f - u, 3f); // Cubic Out
                _rankBarSlideOffset = Mathf.Lerp(offX, 0f, eased);
                ApplyRankBarSlidePos();
                yield return null;
            }
            _rankBarSlideOffset = 0f;
            ApplyRankBarSlidePos();
        }

        /// <summary>
        /// Exact 1:1 Godot RankCollectBar.punch_icon() + RankCollectImpact.play():
        /// press (+5px, 1.07x0.92, 0.025s) -> rebound (-4px, 0.98x1.06, 0.045s) -> settle (0.09s) + label 1.16x punch.
        /// </summary>
        public void ImpactRankCollect(int newDisplayedScore)
        {
            _rankDisplayedScore = Mathf.Max(0, newDisplayedScore);
            if (_rankCollectText != null) _rankCollectText.text = _rankDisplayedScore.ToString();
            if (_rankImpactRoutine != null) StopCoroutine(_rankImpactRoutine);
            if (isActiveAndEnabled && _rankCollectBarRt != null && _rankCollectBarRt.gameObject.activeInHierarchy)
                _rankImpactRoutine = StartCoroutine(PlayGodotRankImpactRoutine());
        }

        private IEnumerator PlayGodotRankImpactRoutine()
        {
            if (_rankCollectIconImg == null) yield break;
            var irt = _rankCollectIconImg.rectTransform;
            var lrt = _rankCollectText != null ? _rankCollectText.rectTransform : null;

            // Phase 1: Press (0.025s)
            float t = 0f;
            while (t < 0.025f)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / 0.025f);
                irt.anchoredPosition = Vector2.Lerp(_rankIconBasePos, _rankIconBasePos + new Vector2(0f, -5f), u);
                irt.localScale = Vector3.Lerp(Vector3.one, new Vector3(1.07f, 0.92f, 1f), u);
                if (lrt != null) lrt.localScale = Vector3.Lerp(Vector3.one, Vector3.one * 1.16f, u);
                yield return null;
            }
            // Phase 2: Rebound (0.045s)
            t = 0f;
            while (t < 0.045f)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / 0.045f);
                irt.anchoredPosition = Vector2.Lerp(_rankIconBasePos + new Vector2(0f, -5f), _rankIconBasePos + new Vector2(0f, 4f), u);
                irt.localScale = Vector3.Lerp(new Vector3(1.07f, 0.92f, 1f), new Vector3(0.98f, 1.06f, 1f), u);
                if (lrt != null) lrt.localScale = Vector3.Lerp(Vector3.one * 1.16f, Vector3.one * 1.12f, u);
                yield return null;
            }
            // Phase 3: Settle (0.09s)
            t = 0f;
            while (t < 0.09f)
            {
                t += Time.unscaledDeltaTime;
                float u = (1f - Mathf.Cos(Mathf.Clamp01(t / 0.09f) * Mathf.PI)) * 0.5f;
                irt.anchoredPosition = Vector2.Lerp(_rankIconBasePos + new Vector2(0f, 4f), _rankIconBasePos, u);
                irt.localScale = Vector3.Lerp(new Vector3(0.98f, 1.06f, 1f), Vector3.one, u);
                if (lrt != null) lrt.localScale = Vector3.Lerp(Vector3.one * 1.12f, Vector3.one, u);
                yield return null;
            }
            irt.anchoredPosition = _rankIconBasePos;
            irt.localScale = Vector3.one;
            if (lrt != null) lrt.localScale = Vector3.one;
            _rankImpactRoutine = null;
        }

        /// <summary>
        /// Exact 1:1 Godot RankCollectBar.float_delta(0.65s Quad Out) + hide_bar(0.30s Cubic In):
        /// floats +N upward & fades out, then slides the Rank bar smoothly back offscreen to the right.
        /// </summary>
        public IEnumerator FloatDeltaAndHideRankBar(int totalDelta)
        {
            if (_rankCollectBarRt == null) yield break;

            if (totalDelta > 0 && _rankCollectFloatText != null)
            {
                _rankCollectFloatText.gameObject.SetActive(true);
                _rankCollectFloatText.text = $"+{totalDelta}";
                _rankCollectFloatText.alpha = 1f;
                var frt = _rankCollectFloatText.rectTransform;
                Vector2 startPos = new Vector2(22f, 20f);
                Vector2 endPos = new Vector2(22f, 76f);
                frt.anchoredPosition = startPos;

                const float floatDur = 0.65f;
                float t = 0f;
                while (t < floatDur)
                {
                    t += Time.unscaledDeltaTime;
                    float u = Mathf.Clamp01(t / floatDur);
                    float quadOut = 1f - (1f - u) * (1f - u);
                    frt.anchoredPosition = Vector2.Lerp(startPos, endPos, quadOut);
                    _rankCollectFloatText.alpha = u < 0.5f ? 1f : (1f - Mathf.Clamp01((u - 0.5f) / 0.5f));
                    yield return null;
                }
                _rankCollectFloatText.gameObject.SetActive(false);
            }

            // Slide back offscreen to right edge (0.30s Cubic In)
            float offX = _rankCollectBarRt.sizeDelta.x + 16f;
            const float hideDur = 0.30f;
            float ht = 0f;
            while (ht < hideDur)
            {
                ht += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(ht / hideDur);
                float cubicIn = u * u * u;
                _rankBarSlideOffset = Mathf.Lerp(0f, offX, cubicIn);
                ApplyRankBarSlidePos();
                yield return null;
            }
            HideRankBarImmediate();
        }

        public void HideRankBarImmediate()
        {
            _rankBarPresenting = false;
            if (_rankImpactRoutine != null) { StopCoroutine(_rankImpactRoutine); _rankImpactRoutine = null; }
            if (_rankCollectFloatText != null) _rankCollectFloatText.gameObject.SetActive(false);
            if (_rankCollectBarRt != null)
            {
                _rankBarSlideOffset = _rankCollectBarRt.sizeDelta.x + 16f;
                ApplyRankBarSlidePos();
                _rankCollectBarRt.gameObject.SetActive(false);
            }
        }

        private void ApplyRankBarSlidePos()
        {
            if (_rankCollectBarRt == null || _root == null) return;
            UiViewportMetrics.GetSafeInsets(_root, out _, out _, out float topSafe, out _, out _, out _);
            _rankCollectBarRt.anchoredPosition = new Vector2(_rankBarSlideOffset, -134f - topSafe);
        }

        private void OnDestroy()
        {
            if (_shelfBack != null) Destroy(_shelfBack);
            if (_shelfLip != null) Destroy(_shelfLip);
            if (_iqFrame != null) Destroy(_iqFrame);
            if (_slicedIqFillSp != null) Destroy(_slicedIqFillSp);
        }

        private void ApplySlicedIqFillSprite()
        {
            if (_quotaFill == null) return;
            if (_slicedIqFillSp == null)
            {
                var tex = GodotThemeCatalog.LoadResourceTexture("FruitSwipeArt/Sprites/UI/coin_pill_cream");
                if (tex != null)
                {
                    float cap = Mathf.Min(tex.height * 0.49f, tex.width * 0.30f);
                    _slicedIqFillSp = Sprite.Create(
                        tex,
                        new Rect(0f, 0f, tex.width, tex.height),
                        new Vector2(0.5f, 0.5f),
                        100f,
                        0u,
                        SpriteMeshType.FullRect,
                        new Vector4(cap, 0f, cap, 0f));
                }
            }
            if (_slicedIqFillSp != null)
            {
                _quotaFill.sprite = _slicedIqFillSp;
                _quotaFill.type = Image.Type.Sliced;
                _quotaFill.fillCenter = true;
                _quotaFill.pixelsPerUnitMultiplier = _slicedIqFillSp.rect.height / IqFillHeight;
                _quotaFill.color = new Color32(255, 217, 53, 255);
            }
            else
            {
                var fallback = GodotThemeCatalog.GetThemeUiSprite(_theme, "clear_progress_fill", "FruitSwipeArt/Sprites/UI/iq_bar_full");
                if (fallback != null)
                {
                    _quotaFill.sprite = fallback;
                    _quotaFill.type = Image.Type.Simple;
                    _quotaFill.color = Color.white;
                }
            }
            ApplyQuotaFillWidth(_displayedQuotaFill);
        }

        private void ApplyQuotaFillWidth(float fill01)
        {
            if (_quotaFill == null) return;
            var rt = _quotaFill.rectTransform;
            float clamped = Mathf.Clamp01(fill01);
            bool visible = clamped > 0.005f;
            _quotaFill.enabled = visible;
            if (!visible) return;
            float w = Mathf.Max(0.04f, clamped);
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(w, 1f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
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
                _rankCollectFloatText.rectTransform.anchoredPosition = new Vector2(-8f, -44f);
            }
        }

        public void ShowToast(string msg, float seconds = 1.6f)
        {
            if (_toastText == null || string.IsNullOrEmpty(msg)) return;
            bool isSame = _toastTimer > 0.1f && _toastText.text == msg;
            _toastText.text = msg;
            _toastTimer = seconds;
            if (!isSame) _toastAnimAge = 0f;
            ApplyToastStyle(IsWarningToast(msg));
            if (_toastGroup != null) _toastGroup.alpha = 1f;
        }

        private static bool IsWarningToast(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return false;
            if (msg == GodotLocalization.Tr("JUICE_ERROR_CONNECT_SAME_COLOR", "")
                || msg == GodotLocalization.Tr("JUICE_ERROR_NOT_ENOUGH_SPACE", "")
                || msg == GodotLocalization.Tr("JUICE_PROP_COINS_INSUFFICIENT_TOAST", "")
                || msg == GodotLocalization.Tr("JUICE_PROP_HINT_EMPTY_TOAST", "")
                || msg == GodotLocalization.Tr("JUICE_PROP_ROPE_USED_TOAST", "")
                || msg == GodotLocalization.Tr("JUICE_PROP_UNDO_EMPTY_TOAST", "")
                || msg == GodotLocalization.Tr("JUICE_TOAST_ROPE_FULL", "")
                || msg == GodotLocalization.Tr("JUICE_TOAST_LOCKED_DROP", "")
                || msg == GodotLocalization.Tr("JUICE_TOAST_LOCKED_GRAB", ""))
                return true;
            return msg.IndexOf("Match", StringComparison.OrdinalIgnoreCase) >= 0
                || msg.IndexOf("No ", StringComparison.OrdinalIgnoreCase) >= 0
                || msg.IndexOf("Maximum", StringComparison.OrdinalIgnoreCase) >= 0
                || msg.IndexOf("costs", StringComparison.OrdinalIgnoreCase) >= 0
                || msg.IndexOf("Invalid", StringComparison.OrdinalIgnoreCase) >= 0
                || msg.IndexOf("unavailable", StringComparison.OrdinalIgnoreCase) >= 0
                || msg.IndexOf("already", StringComparison.OrdinalIgnoreCase) >= 0
                || msg.IndexOf("Undo", StringComparison.OrdinalIgnoreCase) >= 0
                || msg.IndexOf("Chưa", StringComparison.OrdinalIgnoreCase) >= 0
                || msg.IndexOf("Chọn", StringComparison.OrdinalIgnoreCase) >= 0
                || msg.IndexOf("Cần", StringComparison.OrdinalIgnoreCase) >= 0
                || msg.IndexOf("Màn này", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void EnsureSlicedToastSprites()
        {
            if (_slicedErrorToastSp == null)
            {
                var errSp = GodotThemeCatalog.LoadResourceSprite(ArtPrefix + "play_toast_error");
                if (errSp != null && errSp.texture != null && !errSp.packed)
                {
                    var t = errSp.texture;
                    _slicedErrorToastSp = Sprite.Create(t, new Rect(0f, 0f, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0u,
                        SpriteMeshType.FullRect, new Vector4(74f, 58f, 74f, 58f));
                }
                else
                {
                    _slicedErrorToastSp = errSp;
                }
            }
            if (_slicedInfoToastSp == null)
            {
                var infoSp = GodotThemeCatalog.LoadResourceSprite(ArtPrefix + "play_coin_pill");
                if (infoSp != null && infoSp.texture != null && !infoSp.packed)
                {
                    var t = infoSp.texture;
                    _slicedInfoToastSp = Sprite.Create(t, new Rect(0f, 0f, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0u,
                        SpriteMeshType.FullRect, new Vector4(68f, 40f, 68f, 40f));
                }
                else
                {
                    _slicedInfoToastSp = infoSp;
                }
            }
        }

        private void ApplyToastStyle(bool isWarning)
        {
            if (_toastBgImg == null) return;
            EnsureSlicedToastSprites();
            var sp = isWarning ? (_slicedErrorToastSp ?? _slicedInfoToastSp) : (_slicedInfoToastSp ?? _slicedErrorToastSp);
            if (sp != null)
            {
                _toastBgImg.sprite = sp;
                _toastBgImg.type = Image.Type.Sliced;
                _toastBgImg.fillCenter = true;
                _toastBgImg.pixelsPerUnitMultiplier = sp.rect.height / 76f;
                _toastBgImg.color = Color.white;
            }
            else
            {
                _toastBgImg.color = isWarning ? new Color(0.98f, 0.92f, 0.90f, 0.96f) : new Color(0.99f, 0.96f, 0.88f, 0.96f);
            }
            if (_toastText != null)
                _toastText.color = isWarning ? new Color32(156, 40, 26, 255) : InkDeepCocoa;
        }

        private void Update()
        {
            if (_root == null || !_root.gameObject.activeInHierarchy) return;
            ApplySafeAreaLayout();
            FitTutorialIntro();
            AnimateBoosterPointer();
            float dt = Time.unscaledDeltaTime;

            if (_progressBlingMat != null)
            {
                _blingAngle += dt * 1.4f;
                _progressBlingMat.SetFloat("_Angle", _blingAngle);
            }

            if (_quotaFill != null)
            {
                float next = Mathf.MoveTowards(_displayedQuotaFill, _targetQuotaFill, dt * 1.45f);
                if (!Mathf.Approximately(next, _displayedQuotaFill))
                {
                    _displayedQuotaFill = next;
                    ApplyQuotaFillWidth(_displayedQuotaFill);
                }
            }

            // Bounce the newly filled basket slot in the wooden tray when a pot lands!
            if (_quotaPunchTimer > 0f)
            {
                _quotaPunchTimer = Mathf.Max(0f, _quotaPunchTimer - dt);
                float u = 1f - _quotaPunchTimer / 0.28f;
                float s = 1f + 0.08f * Mathf.Sin(u * Mathf.PI);
                int idx = Mathf.Clamp(_lastBasketCollected - 1, 0, _basketSlots.Count - 1);
                if (idx >= 0 && idx < _basketSlots.Count && _basketSlots[idx] != null)
                    _basketSlots[idx].rectTransform.localScale = _quotaPunchTimer > 0f
                        ? new Vector3(Mathf.Min(s, ModernBoardView.MaxBasketWidthPulse), s, 1f) : Vector3.one;
            }

            // Both available recovery actions share the same two-second pulse.
            if (_undoGuide.Active || _ropeGuide.Active)
            {
                _rippleTime = Mathf.Repeat(_rippleTime + dt, 2f);
                float sc = 1f;
                float rotDeg = 0f;
                if (_rippleTime < 0.20f)
                    sc = Mathf.Lerp(1f, 1.24f, _rippleTime / 0.20f);
                else if (_rippleTime < 0.48f)
                {
                    sc = 1.24f;
                    rotDeg = Mathf.Sin(((_rippleTime - 0.20f) / 0.28f) * Mathf.PI * 2f) * 13f;
                }
                else if (_rippleTime < 0.62f)
                    sc = Mathf.Lerp(1.24f, 1f, (_rippleTime - 0.48f) / 0.14f);
                var rotation = Quaternion.Euler(0f, 0f, rotDeg);
                _undoGuide.Animate(_rippleTime, sc, rotation);
                _ropeGuide.Animate(_rippleTime, sc, rotation);
            }

            if (_toastTimer > 0f && _toastGroup != null)
            {
                _toastTimer -= dt;
                _toastAnimAge += dt;
                float enterU = Mathf.Clamp01(_toastAnimAge / 0.14f);
                float enterEase = 1f - (1f - enterU) * (1f - enterU);
                float fadeOut = Mathf.Clamp01(_toastTimer * 2.8f);
                _toastGroup.alpha = enterEase * fadeOut;
                if (_toastRt != null)
                    _toastRt.anchoredPosition = new Vector2(0f, Mathf.Lerp(246f, 264f, enterEase) + _lastBottomPad
                        + (_noMovesPanel.gameObject.activeSelf ? _noMovesPanel.rect.height : 0f));
            }

            if (_tutorialRt != null)
            {
                bool showTut = _tutorialVisible && _toastTimer <= 0.05f;
                if (_tutorialRt.gameObject.activeSelf != showTut)
                    _tutorialRt.gameObject.SetActive(showTut);
                if (showTut)
                {
                    float pulse = 1f + 0.015f * Mathf.Sin(Time.unscaledTime * 3.0f);
                    _tutorialRt.localScale = Vector3.one * pulse;
                }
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
                _rankCollectFloatText.rectTransform.anchoredPosition = new Vector2(-8f, -44f - u * 34f);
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
                    _cachedOutlineMat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.24f);
                    _cachedOutlineMat.SetColor(ShaderUtilities.ID_OutlineColor, new Color32(62, 30, 10, 245));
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

        /// <summary>
        /// Locked boosters show their unlock level. Once unlocked:
        /// 1. stock > 0 -> circular count badge
        /// 2. stock == 0 && coins >= price -> golden coin price pill
        /// 3. stock == 0 && coins < price -> green Video AD badge (+3 / +1)
        /// </summary>
        private void SyncBoosterBadge(Image countBg, TMP_Text countTxt, BoosterPillRefs pill, int stock,
            int coinPrice, int playerCoins, int adGrantAmount, int lockedUntil, bool freeLesson = false)
        {
            bool locked = lockedUntil > 0;
            bool hasStock = !locked && !freeLesson && stock > 0;
            if (countBg != null) countBg.gameObject.SetActive(hasStock);
            if (countTxt != null && hasStock) countTxt.text = stock.ToString();
            if (pill.Root != null) pill.Root.SetActive(!hasStock);
            if (hasStock || pill.Bg == null) return;

            pill.Bg.material = locked ? _disabledGrayMat : null;
            pill.Icon.gameObject.SetActive(!locked && !freeLesson);
            pill.Label.rectTransform.anchoredPosition = new Vector2(locked || freeLesson ? 0f : 20f, 1f);
            if (locked)
            {
                pill.Label.text = $"Lv. {lockedUntil}";
                return;
            }

            if (_pillOrangeSp == null)
                _pillOrangeSp = GodotThemeCatalog.LoadResourceSprite(ArtPrefix + "play_pill_orange")
                    ?? GodotThemeCatalog.GetGodotSprite("prop_btn_badge_bg_orange");
            if (_pillGreenSp == null)
                _pillGreenSp = GodotThemeCatalog.LoadResourceSprite(ArtPrefix + "play_pill_green")
                    ?? GodotThemeCatalog.GetGodotSprite("prop_btn_badge_bg_green");

            bool affordable = !freeLesson && playerCoins >= coinPrice;
            if (affordable)
            {
                if (_pillOrangeSp != null)
                {
                    pill.Bg.sprite = _pillOrangeSp;
                    pill.Bg.type = _pillOrangeSp.border.sqrMagnitude > 0.1f ? Image.Type.Sliced : Image.Type.Simple;
                    pill.Bg.color = Color.white;
                }
                else
                {
                    pill.Bg.color = new Color(0.99f, 0.48f, 0.12f, 1f);
                }
                if (pill.Icon != null && _coinIconSp != null) pill.Icon.sprite = _coinIconSp;
                if (pill.Label != null) pill.Label.text = coinPrice.ToString();
            }
            else
            {
                if (_pillGreenSp != null)
                {
                    pill.Bg.sprite = _pillGreenSp;
                    pill.Bg.type = _pillGreenSp.border.sqrMagnitude > 0.1f ? Image.Type.Sliced : Image.Type.Simple;
                    pill.Bg.color = Color.white;
                }
                else
                {
                    pill.Bg.color = new Color(0.18f, 0.78f, 0.28f, 1f);
                }
                if (freeLesson)
                {
                    pill.Label.text = GodotLocalization.IsVietnamese ? "Miễn phí" : "FREE";
                    return;
                }
                if (pill.Icon != null)
                {
                    if (_adPlayIconSp == null)
                        _adPlayIconSp = GodotThemeCatalog.LoadResourceSprite(ArtPrefix + "play_ic_ad_video")
                            ?? GodotThemeCatalog.GetGodotSprite("finishpage_ad_icon", "finish_ad_play_icon")
                            ?? _coinIconSp;
                    if (_adPlayIconSp != null) pill.Icon.sprite = _adPlayIconSp;
                }
                if (pill.Label != null) pill.Label.text = $"AD +{Mathf.Max(1, adGrantAmount)}";
            }
        }

        private BoosterPillRefs CreateBoosterCoinBadge(Transform btnParent, int price)
        {
            var go = new GameObject("CoinBadge", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(btnParent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, 10f);
            rt.sizeDelta = new Vector2(158f, 56f);
            var bgImg = go.GetComponent<Image>();
            if (_pillOrangeSp == null)
                _pillOrangeSp = GodotThemeCatalog.LoadResourceSprite(ArtPrefix + "play_pill_orange")
                    ?? GodotThemeCatalog.GetGodotSprite("prop_btn_badge_bg_orange");
            if (_pillOrangeSp != null)
            {
                bgImg.sprite = _pillOrangeSp;
                bgImg.type = _pillOrangeSp.border.sqrMagnitude > 0.1f ? Image.Type.Sliced : Image.Type.Simple;
                bgImg.fillCenter = true;
                bgImg.color = Color.white;
            }
            else
            {
                bgImg.color = new Color(0.99f, 0.48f, 0.12f, 1f);
            }
            bgImg.raycastTarget = false;

            if (_coinIconSp == null)
            {
                _coinIconSp = GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/UI/FruitHome/game_coin_icon")
                    ?? GodotThemeCatalog.GetGodotSprite("game_coin_icon");
            }
            var ic = CreateChildIcon("CoinIcon", rt, new Vector2(-47f, 0f), new Vector2(38f, 38f));
            GodotThemeCatalog.ApplySprite(ic, _coinIconSp, Color.white, true);

            var num = CreateTmp("Price", rt, new Vector2(20f, 1f), new Vector2(102f, 46f), price.ToString(), 28, TextAlignmentOptions.Center, Color.white, true);
            num.enableAutoSizing = true;
            num.fontSizeMin = 19f;
            num.fontSizeMax = 28f;
            go.SetActive(false);
            return new BoosterPillRefs { Root = go, Bg = bgImg, Icon = ic, Label = num };
        }

        private static GameObject CreateBoosterButton(string name, Transform parent, Vector2 centerBottomPos, string label, Action onClick, out Button btn, out TMP_Text badge, out Image iconImg, out Image badgeBgImg)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(CommonButtonMotion));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = centerBottomPos;
            rt.sizeDelta = new Vector2(180f, 180f);
            iconImg = go.GetComponent<Image>();
            iconImg.preserveAspect = true;
            btn = go.GetComponent<Button>();
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = Color.white;
            cb.pressedColor = new Color(0.92f, 0.92f, 0.92f, 1f);
            cb.selectedColor = Color.white;
            cb.disabledColor = new Color(0.84f, 0.88f, 0.93f, 1f); // 100% opaque - never transparent over grass!
            btn.colors = cb;
            btn.onClick.AddListener(() => onClick?.Invoke());

            var badgeBg = new GameObject("Badge", typeof(RectTransform), typeof(Image));
            badgeBg.transform.SetParent(go.transform, false);
            var brt = badgeBg.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(1f, 0f);
            brt.anchorMax = new Vector2(1f, 0f);
            brt.pivot = new Vector2(0.5f, 0.5f);
            brt.anchoredPosition = new Vector2(-12f, 14f);
            brt.sizeDelta = new Vector2(66f, 66f);
            badgeBgImg = badgeBg.GetComponent<Image>();
            badgeBgImg.preserveAspect = true;
            badgeBgImg.raycastTarget = false;
            badge = CreateTmp("Count", brt, new Vector2(0f, 1f), new Vector2(58f, 52f), "3", 28, TextAlignmentOptions.Center, Color.white, true);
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
