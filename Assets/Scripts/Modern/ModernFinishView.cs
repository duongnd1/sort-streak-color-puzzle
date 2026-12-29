using System;
using System.Collections;
using SortStreak.Ads;
using SortStreak.Polish;
using Spine.Unity;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SortStreak.Modern
{
    /// <summary>
    /// 1:1 port of Godot Finish Celebration Dialog (finish_dialog.gd + reward_layer.gd + game_data_layer.gd
    /// + result_badge.gd + finish_ad_button.gd + clear_progress_reward_view.gd + iq_genius_feedback.gd):
    /// - Translucent charcoal scrim (rgba 0,0,0,0.80) directly over dimmed gameplay Board & HUD (no duplicate top bar!).
    /// - Dedicated Pre-Finish IQ GENIUS! phase (2.2s, NEVER overlaps the cart!):
    ///   custom Strawberry Scholar mascot on Fruit theme / Godot iq_genius Spine on Flower theme.
    /// - Huge curved arch Praise Title + FinishRainbowSweep + GlowRays/GlowCore
    ///   + Fruit cart with seven dropping baskets that rolls left on Next
    ///   on Fruit theme / SortParad Spine on Flower theme + 3 hovering butterflies carried out on Disappear.
    /// - 3 GameData Cards (Time / Moves-or-IQ / Streak) with Normal/Hard/SuperHard backgrounds,
    ///   centered headers, and S/A/B/Rise badges stamped at BOTTOM-RIGHT (exact Godot reference!).
    /// - Clean 2-line Encouragement text (#F19E15 highlight, no clutter coin box)
    ///   + 9-cell Godot ClearProgressReward track with clickable Gift & Tooltip.
    /// - Authentic 9-sliced Godot FinishAdButton (btn_primary_bg_orange + vertical reel + LUCKY/GREAT/NICE flash)
    ///   + Godot NextButton (common_btn_bg_secondary bright blue with white border + steady crisp NEXT text).
    /// - Authentic Godot 0.90s Cart Disappear exit sequence before advancing to next level.
    /// </summary>
    public sealed partial class ModernFinishView : MonoBehaviour
    {
        public event Action OnNextClicked;
        public event Action<FinishSnapshot> OnFinishPresented;
        public event Action<string, int> OnAdRewardClicked;
        public event Action OnHomeClicked;
        public event Action OnPreviewRerollClicked;
        public event Action OnPreviewCloseClicked;
        internal bool IsShowingFinish => _root != null && _root.gameObject.activeSelf;

        private const float ExitUiFadeDur = 0.18f;
        private const float CartExitDur = GodotFruitCartHero.ExitDuration;
        private const int ProgressCellCount = 9;

        private struct DataCardSlot
        {
            public RectTransform Root;
            public CanvasGroup Group;
            public Image BgImg;
            public TMP_Text TitleTmp;
            public TMP_Text ValueTmp;
            public GodotResultBadgeView Badge;
            public int TargetValue;
            public bool IsTime;
        }

        private RectTransform _root;
        private CanvasGroup _mainGroup;
        private RectTransform _mainContainer;
        private CanvasGroup _uiFadeGroup;
        private BoardVisualTheme _theme = BoardVisualTheme.FruitSwipeArt;

        // RewardLayer (Hero)
        private CanvasGroup _rewardGroup;
        private Image _glowRays;
        private Image _glowCore;
        private Image _rainbowImg;
        private Material _rainbowMat;
        private RectTransform _praiseTitleRt;
        private TMP_Text _praiseTitleTmp;
        private GodotCurvedTitleTMP _praiseCurve;

        // Dual-theme Cart Hero (Fruit animated cart on grass vs Godot Flower SortParad Spine)
        private GodotFruitCartHero _fruitCart;
        private SkeletonGraphic _flowerCartSpine;

        // 3 Hovering Butterflies
        private readonly SkeletonGraphic[] _butterflies = new SkeletonGraphic[3];
        private readonly Vector2[] _flowerButterflyBases =
        {
            new Vector2(-265f, 495f),
            new Vector2( 260f, 510f),
            new Vector2( 195f, 345f)
        };
        private bool _butterfliesVisible;
        private float _butterflyAge;
        private bool _butterfliesCarryOut;
        private float _butterflyCarryElapsed;
        private readonly Vector2[] _butterflyCarryStart = new Vector2[3];

        // GameDataLayer (3 cards: Time / Steps-or-IQ / Streak)
        private RectTransform _dataRowRt;
        private readonly DataCardSlot[] _cards = new DataCardSlot[3];

        // Encouragement + 9-cell ClearProgressReward & Tooltip
        private CanvasGroup _encourageGroup;
        private TMP_Text _encourageTmp;

        private RectTransform _clearProgressRt;
        private Image _cpTrackImg;
        private Image _cpGiftImg;
        private Button _cpGiftBtn;
        private GameObject _cpTooltipGo;
        private readonly Image[] _cpFillImgs = new Image[ProgressCellCount];
        private TMP_Text _cpLabelTmp;

        // Bottom CTAs: GodotFinishAdButton (9-sliced orange) & NextButton (9-sliced blue)
        private GodotFinishAdButton _adButton;
        internal RectTransform AdCoinSource => _adButton != null ? _adButton.RewardIcon : null;
        private FinishAdRewardEntry _drawnAdReward;
        private bool _adClaimed;
        private bool _canShowAdButton;
        private bool _finishAdBusy;

        private RectTransform _nextBtnRt;
        private CanvasGroup _nextBtnGroup;
        private Button _nextBtn;
        private Image _nextBtnBg;
        private TMP_Text _nextBtnText;
        private Material _nextSweepMat;

        // Dedicated Pre-Finish IQ GENIUS! Overlay (NEVER overlaps cart!)
        private GodotIqGeniusOverlay _iqOverlay;

        // QA Preview Bar (ONLY shown when FinishSnapshot.IsPreviewMode == true)
        private GameObject _qaBarGo;
        private TMP_Text _qaLabelTmp;

        // Runtime state
        private Transform _worldFxParent;
        private FinishSnapshot _activeSnap;
        private FinishEvaluation _activeEval;
        private Coroutine _sequenceRoutine;
        private Coroutine _fireworkRoutine;
        private Coroutine _exitRoutine;
        private float _elapsed;
        private float _glowElapsed;
        private bool _glowActive;
        private bool _nextRequested;
        private bool _entranceDone;
        private Rect _lastSafeArea;
        private Vector2 _lastFinishSize;
        private Vector2 _lastScreenSize;

        public void Build(Transform canvasParent, Transform worldFxParent)
        {
            if (_root != null) return;
            _worldFxParent = worldFxParent;
            var reg = PolishMaterialRegistry.Instance;

            // Root translucent charcoal scrim directly over dimmed gameplay Board & HUD (exact Godot DialogBg!)
            var go = new GameObject("ModernFinishView", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(canvasParent, false);
            _root = go.GetComponent<RectTransform>();
            _root.anchorMin = Vector2.zero;
            _root.anchorMax = Vector2.one;
            _root.offsetMin = Vector2.zero;
            _root.offsetMax = Vector2.zero;
            var scrim = go.GetComponent<Image>();
            scrim.color = new Color(0.02f, 0.02f, 0.03f, 0.80f);
            scrim.raycastTarget = true;

            // Main Finish container (hidden while IQ GENIUS! pre-finish overlay plays)
            var mainGo = new GameObject("FinishMainContent", typeof(RectTransform), typeof(CanvasGroup));
            mainGo.transform.SetParent(_root, false);
            _mainContainer = mainGo.GetComponent<RectTransform>();
            _mainContainer.anchorMin = Vector2.zero;
            _mainContainer.anchorMax = Vector2.one;
            _mainContainer.offsetMin = Vector2.zero;
            _mainContainer.offsetMax = Vector2.zero;
            _mainGroup = mainGo.GetComponent<CanvasGroup>();

            BuildRewardLayer(reg);
            BuildUiSection(reg);

            // Dedicated Pre-Finish IQ GENIUS! Overlay on top of everything
            _iqOverlay = GodotIqGeniusOverlay.Create(_root);

            // Compact QA Preview Control Bar at top edge (strictly hidden in real gameplay!)
            BuildQaPreviewBar();

            ApplyTheme(_theme);
            _root.gameObject.SetActive(false);
        }

        private void BuildQaPreviewBar()
        {
            _qaBarGo = new GameObject("QaPreviewBar", typeof(RectTransform), typeof(Image));
            _qaBarGo.transform.SetParent(_root, false);
            var barRt = _qaBarGo.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0f, 1f);
            barRt.anchorMax = new Vector2(1f, 1f);
            barRt.pivot = new Vector2(0.5f, 1f);
            barRt.anchoredPosition = new Vector2(0f, -14f);
            barRt.sizeDelta = new Vector2(-32f, 76f);
            var barBg = _qaBarGo.GetComponent<Image>();
            barBg.color = new Color(0.08f, 0.12f, 0.20f, 0.92f);
            barBg.raycastTarget = true;

            _qaLabelTmp = CreateTmp("QaLabel", barRt, new Vector2(-130f, 0f), new Vector2(540f, 64f),
                "QA 1/6: Normal + IQ Genius", 26, new Color(1f, 0.94f, 0.65f, 1f), true);
            _qaLabelTmp.alignment = TextAlignmentOptions.MidlineLeft;
            _qaLabelTmp.enableAutoSizing = true;
            _qaLabelTmp.fontSizeMin = 18;
            _qaLabelTmp.fontSizeMax = 26;

            CreateQaChipButton("BtnQaReroll", barRt, new Vector2(265f, 0f), new Vector2(188f, 56f),
                new Color(0.16f, 0.56f, 0.92f, 1f), "RESET / NEW", () =>
                {
                    AudioService.Instance.PlaySfx("button");
                    OnPreviewRerollClicked?.Invoke();
                });

            CreateQaChipButton("BtnQaClose", barRt, new Vector2(436f, 0f), new Vector2(126f, 56f),
                new Color(0.84f, 0.24f, 0.26f, 1f), "CLOSE", () =>
                {
                    AudioService.Instance.PlaySfx("button");
                    OnPreviewCloseClicked?.Invoke();
                });

            _qaBarGo.SetActive(false);
        }

        private void CreateQaChipButton(string name, Transform parent, Vector2 pos, Vector2 size, Color bgColor, string label, Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(CommonButtonMotion));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            go.GetComponent<Image>().color = bgColor;
            go.GetComponent<Button>().onClick.AddListener(() => onClick?.Invoke());
            var txt = CreateTmp("Label", rt, Vector2.zero, size, label, 24, Color.white, true);
            txt.fontStyle = FontStyles.Bold;
        }

        private void BuildRewardLayer(PolishMaterialRegistry reg)
        {
            var rGo = new GameObject("RewardLayer", typeof(RectTransform), typeof(CanvasGroup));
            rGo.transform.SetParent(_mainContainer, false);
            var rrt = rGo.GetComponent<RectTransform>();
            rrt.anchorMin = Vector2.zero;
            rrt.anchorMax = Vector2.one;
            rrt.offsetMin = Vector2.zero;
            rrt.offsetMax = Vector2.zero;
            _rewardGroup = rGo.GetComponent<CanvasGroup>();

            // 1. GlowRays (spins 24s/rev behind cart) & GlowCore (breathes 0.94..1.06)
            _glowRays = CreateImg("GlowRays", rrt, new Vector2(0f, 365f), new Vector2(1020f, 1020f),
                reg != null ? (reg.GetSprite("reward_glow_rays") ?? reg.GetSprite("radiated_light_orange")) : null);
            _glowRays.color = new Color(1f, 0.94f, 0.72f, 0f);

            _glowCore = CreateImg("GlowCore", rrt, new Vector2(0f, 365f), new Vector2(700f, 700f),
                reg != null ? reg.GetSprite("reward_glow_core") : null);
            _glowCore.color = new Color(1f, 0.96f, 0.80f, 0f);

            // 2. Rainbow arch framing Curved Praise Title & top fruit baskets with FinishRainbowSweep shader
            _rainbowImg = CreateImg("Rainbow", rrt, new Vector2(0f, 680f), new Vector2(960f, 470f),
                reg != null ? reg.GetSprite("rainbow") : null);
            var rbSh = reg != null ? reg.GetShader("SortStreak/FinishRainbowSweep") : Shader.Find("SortStreak/FinishRainbowSweep");
            if (rbSh != null)
            {
                _rainbowMat = new Material(rbSh);
                _rainbowImg.material = _rainbowMat;
            }
            _rainbowImg.color = new Color(1f, 1f, 1f, 0f);

            // 3. Large Bold Curved Praise Title (exact Godot FinishTitleLabel arch spanning top above cart!)
            _praiseTitleTmp = CreateTmp("PraiseTitle", rrt, new Vector2(0f, 754f), new Vector2(930f, 196f), "PERFECT!", 132, Color.white, false);
            _praiseTitleTmp.fontStyle = FontStyles.Bold;
            _praiseTitleTmp.enableAutoSizing = true;
            _praiseTitleTmp.textWrappingMode = TextWrappingModes.NoWrap;
            _praiseTitleTmp.fontSizeMin = 58;
            _praiseTitleTmp.fontSizeMax = 132;
            _praiseTitleTmp.characterSpacing = 1.5f;
            _praiseTitleTmp.enableVertexGradient = false;
            // Instance the SDF material so only the victory headline gets the raised blue edge.
            var praiseMat = _praiseTitleTmp.fontMaterial;
            if (praiseMat != null)
            {
                praiseMat.EnableKeyword("OUTLINE_ON");
                praiseMat.EnableKeyword("UNDERLAY_ON");
                praiseMat.SetColor(ShaderUtilities.ID_OutlineColor, new Color32(52, 151, 255, 255));
                praiseMat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.36f);
                praiseMat.SetFloat(ShaderUtilities.ID_FaceDilate, 0.08f);
                praiseMat.SetColor(ShaderUtilities.ID_UnderlayColor, new Color32(28, 81, 191, 255));
                praiseMat.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.65f);
                praiseMat.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.32f);
                praiseMat.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.06f);
                _praiseTitleTmp.UpdateMeshPadding();
            }
            _praiseTitleRt = _praiseTitleTmp.rectTransform;
            _praiseCurve = _praiseTitleTmp.gameObject.AddComponent<GodotCurvedTitleTMP>();
            _praiseCurve.arcHeight = 26f;
            _praiseCurve.maxHalfSpan = 465f;

            // 4. Fruit Cart Hero (grounded on Orchard Grass with clean breathing gap above the 3 cards; Flower theme hidden):
            _fruitCart = GodotFruitCartHero.Create(rrt, new Vector2(0f, 355f), 0.87f);
            _flowerCartSpine = null;

            // 5. 3 Hovering Celebration Butterflies (arrive after cart settles, carried out on Disappear)
            string[] bfKeys = { "effect_butterfly_oringe", "effect_butterfly_red", "effect_butterfly_green" };
            for (int b = 0; b < 3; b++)
            {
                _butterflies[b] = GodotSpineHelper.SpawnUI(bfKeys[b], rrt, _flowerButterflyBases[b], 0.145f, "animation", true);
                if (_butterflies[b] != null)
                {
                    if (b == 2) _butterflies[b].rectTransform.localScale = new Vector3(-0.145f, 0.145f, 0.145f);
                    _butterflies[b].gameObject.SetActive(false);
                }
            }
        }

        private void BuildUiSection(PolishMaterialRegistry reg)
        {
            var uiGo = new GameObject("FinishUiFadeGroup", typeof(RectTransform), typeof(CanvasGroup));
            uiGo.transform.SetParent(_mainContainer, false);
            var uirt = uiGo.GetComponent<RectTransform>();
            uirt.anchorMin = Vector2.zero;
            uirt.anchorMax = Vector2.one;
            uirt.offsetMin = Vector2.zero;
            uirt.offsetMax = Vector2.zero;
            _uiFadeGroup = uiGo.GetComponent<CanvasGroup>();

            // 1. GameDataLayer: 3 horizontal cards (Time / Moves-or-IQ / Streak)
            //    Exact Godot reference: centered header + S/A/B/Rise badge stamped at BOTTOM-RIGHT corner!
            var rowGo = new GameObject("GameDataLayer", typeof(RectTransform));
            rowGo.transform.SetParent(uirt, false);
            _dataRowRt = rowGo.GetComponent<RectTransform>();
            _dataRowRt.anchoredPosition = new Vector2(0f, -138f);
            _dataRowRt.sizeDelta = new Vector2(920f, 266f);

            string[] titles = { "TIME", "MOVES", "STREAK" };
            float[] xs = { -294f, 0f, 294f };
            for (int i = 0; i < 3; i++)
            {
                var cGo = new GameObject("Card_" + i, typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
                cGo.transform.SetParent(_dataRowRt, false);
                var crt = cGo.GetComponent<RectTransform>();
                crt.anchoredPosition = new Vector2(xs[i], 0f);
                crt.sizeDelta = new Vector2(264f, 252f);

                var bg = cGo.GetComponent<Image>();
                bg.sprite = reg != null ? reg.GetSprite("gamedata_bg_normal") : null;
                bg.preserveAspect = false;
                bg.raycastTarget = false;

                // All three 300px card backgrounds have their header between rows 28 and 110.
                float headerY = crt.sizeDelta.y * (0.5f - 69f / 300f);
                var titleTmp = CreateTmp("Title", crt, new Vector2(0f, headerY), new Vector2(236f, 58f), titles[i], 37, Color.white, true);
                titleTmp.fontStyle = FontStyles.Bold;
                titleTmp.enableAutoSizing = true;
                titleTmp.fontSizeMin = 19;
                titleTmp.fontSizeMax = 37;
                titleTmp.textWrappingMode = TextWrappingModes.NoWrap;

                // Crisp dark metric value centered cleanly inside white card body
                var valTmp = CreateTmp("Value", crt, new Vector2(0f, -40f), new Vector2(234f, 110f), "0", 60, new Color(0.18f, 0.22f, 0.30f, 1f), false);
                valTmp.fontStyle = FontStyles.Bold;
                valTmp.enableAutoSizing = true;
                valTmp.fontSizeMin = 36;
                valTmp.fontSizeMax = 62;

                // S / A / B / Rise stamp badge at BOTTOM-RIGHT corner (100% matching Godot reference screenshot!)
                var badge = GodotResultBadgeView.Create(crt, new Vector2(102f, -100f), new Vector2(88f, 88f));

                _cards[i] = new DataCardSlot
                {
                    Root = crt,
                    Group = cGo.GetComponent<CanvasGroup>(),
                    BgImg = bg,
                    TitleTmp = titleTmp,
                    ValueTmp = valTmp,
                    Badge = badge,
                    IsTime = (i == 0)
                };
            }

            // 2. Large Bold 2-line Encouragement Text (exact Godot: directly below cards, NO extra navy coin box!)
            var encGo = new GameObject("Encouragement", typeof(RectTransform), typeof(CanvasGroup));
            encGo.transform.SetParent(uirt, false);
            var encRt = encGo.GetComponent<RectTransform>();
            encRt.anchoredPosition = new Vector2(0f, -348f);
            encRt.sizeDelta = new Vector2(890f, 128f);
            _encourageGroup = encGo.GetComponent<CanvasGroup>();
            _encourageTmp = CreateTmp("Text", encRt, Vector2.zero, new Vector2(880f, 128f),
                "You found your rhythm!\nYour streak beats <color=#F19E15>92%</color> of players!", 46, Color.white, true);
            _encourageTmp.fontStyle = FontStyles.Bold;
            _encourageTmp.textWrappingMode = TextWrappingModes.Normal;
            _encourageTmp.enableAutoSizing = true;
            _encourageTmp.fontSizeMin = 30;
            _encourageTmp.fontSizeMax = 48;

            // 3. 9-cell Godot ClearProgressReward Track (exact Godot proportions: 9 square cells + right-end Gift!)
            var cpGo = new GameObject("ClearProgressReward", typeof(RectTransform));
            cpGo.transform.SetParent(uirt, false);
            _clearProgressRt = cpGo.GetComponent<RectTransform>();
            _clearProgressRt.anchoredPosition = new Vector2(0f, -498f);
            _clearProgressRt.sizeDelta = new Vector2(820f, 120f);

            var trackSp = Resources.Load<Sprite>("FruitSwipeArt/Sprites/UI/Finish/clear_progress_track")
                ?? (reg != null ? reg.GetSprite("clear_progress_track") : null);
            _cpTrackImg = CreateImg("Track", _clearProgressRt, new Vector2(-28f, 18f), new Vector2(654f, 70f), trackSp);
            _cpTrackImg.preserveAspect = false;
            _cpTrackImg.color = new Color(1f, 1f, 1f, 0.92f);
            if (_cpTrackImg.sprite != null && _cpTrackImg.sprite.border.sqrMagnitude > 0.1f)
                _cpTrackImg.type = Image.Type.Sliced;

            var emptySp = reg != null ? reg.GetSprite("clear_progress_empty") : null;
            var fillSp = reg != null ? reg.GetSprite("clear_progress_fill") : null;
            float cellSize = 52f;
            float cellPitch = 63f;
            float startX = -28f - ((ProgressCellCount - 1) * 0.5f) * cellPitch - 24f;
            for (int c = 0; c < ProgressCellCount; c++)
            {
                float cx = startX + c * cellPitch;
                var emp = CreateImg("CellEmpty_" + c, _clearProgressRt, new Vector2(cx, 18f), new Vector2(cellSize, cellSize), emptySp);
                emp.preserveAspect = false;
                var fl = CreateImg("CellFill_" + c, emp.rectTransform, Vector2.zero, new Vector2(cellSize, cellSize + 2f), fillSp);
                fl.preserveAspect = false;
                fl.type = Image.Type.Filled;
                fl.fillMethod = Image.FillMethod.Horizontal;
                fl.fillAmount = 0f;
                _cpFillImgs[c] = fl;
            }

            // Clickable Gift Box sitting on right cap of the track -> toggles Godot clear_progress_tooltip_bg
            var giftGo = new GameObject("Gift", typeof(RectTransform), typeof(Image), typeof(Button), typeof(CommonButtonMotion));
            giftGo.transform.SetParent(_clearProgressRt, false);
            var grt = giftGo.GetComponent<RectTransform>();
            grt.anchoredPosition = new Vector2(314f, 24f);
            grt.sizeDelta = new Vector2(108f, 108f);
            _cpGiftImg = giftGo.GetComponent<Image>();
            _cpGiftImg.sprite = reg != null ? reg.GetSprite("clear_progress_gift") : null;
            _cpGiftImg.preserveAspect = true;
            _cpGiftBtn = giftGo.GetComponent<Button>();
            _cpGiftBtn.onClick.AddListener(() =>
            {
                if (_cpTooltipGo == null) return;
                AudioService.Instance.PlaySfx("button");
                _cpTooltipGo.SetActive(!_cpTooltipGo.activeSelf);
            });

            // Godot ClearProgress Tooltip bubble
            _cpTooltipGo = new GameObject("GiftTooltip", typeof(RectTransform), typeof(Image));
            _cpTooltipGo.transform.SetParent(_clearProgressRt, false);
            var ttRt = _cpTooltipGo.GetComponent<RectTransform>();
            ttRt.anchoredPosition = new Vector2(215f, 148f);
            ttRt.sizeDelta = new Vector2(360f, 152f);
            var ttBg = _cpTooltipGo.GetComponent<Image>();
            ttBg.sprite = reg != null ? reg.GetSprite("clear_progress_tooltip_bg") : null;
            ttBg.raycastTarget = false;

            var fruitCoinSp = GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/UI/FruitHome/game_coin_icon")
                ?? (reg != null ? reg.GetSprite("clear_progress_reward_coin") : null);
            var fruitHintSp = GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/UI/PlayHud/play_btn_hint")
                ?? (reg != null ? reg.GetSprite("clear_progress_reward_hint") : null);
            var fruitUndoSp = GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/UI/PlayHud/play_btn_undo")
                ?? (reg != null ? reg.GetSprite("finish_ad_reward_undo") : null);
            CreateTooltipItem(ttRt, -102f, fruitCoinSp, "x150");
            CreateTooltipItem(ttRt,    0f, fruitHintSp, "x1");
            CreateTooltipItem(ttRt,  102f, fruitUndoSp, "x1");
            _cpTooltipGo.SetActive(false);

            _cpLabelTmp = CreateTmp("ProgressText", _clearProgressRt, new Vector2(0f, -40f), new Vector2(760f, 44f),
                "Clear 3 more levels", 31, new Color(0.84f, 0.86f, 0.90f, 0.94f), true);

            // 4. Authentic 9-sliced Godot FinishAdButton (btn_primary_bg_orange + vertical slot-reel + LUCKY/GREAT/NICE!)
            _adButton = GodotFinishAdButton.Create(uirt, new Vector2(0f, -642f), new Vector2(760f, 136f));
            _adButton.OnClaimClicked += (kind, count) =>
            {
                if (!_entranceDone || _finishAdBusy || _adClaimed || _nextRequested) return;
                OnAdRewardClicked?.Invoke(kind, count);
            };

            // 5. Authentic 9-sliced Godot NEXT Button (common_btn_bg_secondary bright sky-blue with thick white border!)
            var nextGo = new GameObject("NextButton", typeof(RectTransform), typeof(CanvasGroup), typeof(Image), typeof(Button), typeof(CommonButtonMotion));
            nextGo.transform.SetParent(uirt, false);
            _nextBtnRt = nextGo.GetComponent<RectTransform>();
            _nextBtnRt.anchoredPosition = new Vector2(0f, -808f);
            _nextBtnRt.sizeDelta = new Vector2(760f, 156f);
            _nextBtnGroup = nextGo.GetComponent<CanvasGroup>();
            _nextBtnBg = nextGo.GetComponent<Image>();
            _nextBtn = nextGo.GetComponent<Button>();
            var ncb = _nextBtn.colors;
            ncb.normalColor = Color.white;
            ncb.highlightedColor = Color.white;
            ncb.pressedColor = new Color(0.92f, 0.92f, 0.92f, 1f);
            ncb.selectedColor = Color.white;
            ncb.disabledColor = Color.white;
            _nextBtn.colors = ncb;
            _nextBtn.onClick.AddListener(HandleNextClicked);

            _nextBtnText = CreateTmp("Label", _nextBtnRt, new Vector2(0f, 8f), new Vector2(680f, 108f), NextLevelLabel, 64, Color.white, true);
            _nextBtnText.fontStyle = FontStyles.Bold;
            _nextBtnText.enableAutoSizing = true;
            _nextBtnText.fontSizeMin = 34f;
            _nextBtnText.fontSizeMax = 64f;
            _nextBtnText.outlineWidth = 0.16f;
            _nextBtnText.outlineColor = new Color32(12, 62, 136, 220);

            var swGo = new GameObject("Sweep", typeof(RectTransform), typeof(Image));
            swGo.transform.SetParent(_nextBtnRt, false);
            var swRt = swGo.GetComponent<RectTransform>();
            swRt.anchorMin = Vector2.zero;
            swRt.anchorMax = Vector2.one;
            swRt.offsetMin = Vector2.zero;
            swRt.offsetMax = Vector2.zero;
            var swImg = swGo.GetComponent<Image>();
            swImg.raycastTarget = false;
            var swSh = reg != null ? reg.GetShader("SortStreak/HomeButtonSweep") : Shader.Find("SortStreak/HomeButtonSweep");
            if (swSh != null)
            {
                _nextSweepMat = new Material(swSh);
                _nextSweepMat.SetVector("_ButtonSize", new Vector4(760f, 154f, 0f, 0f));
                _nextSweepMat.SetFloat("_Strength", 0.36f);
                swImg.material = _nextSweepMat;
            }
        }

        private void CreateTooltipItem(Transform parent, float x, Sprite iconSp, string countLabel)
        {
            CreateImg("TipIcon_" + countLabel, parent, new Vector2(x, 22f), new Vector2(64f, 64f), iconSp);
            var t = CreateTmp("TipCnt_" + countLabel, parent, new Vector2(x, -28f), new Vector2(96f, 40f),
                countLabel, 26, new Color32(76, 40, 14, 255), false);
            t.fontStyle = FontStyles.Bold;
        }

        public void ApplyTheme(BoardVisualTheme theme)
        {
            _theme = theme;
            if (_root == null) return;

            if (_nextBtnBg != null)
                PlayButtonStyle.Apply(_nextBtnBg, PlayButtonStyle.Tone.Blue, _nextBtnRt.sizeDelta.y);

            if (_adButton != null) _adButton.ApplyTheme(theme);
            if (_iqOverlay != null) _iqOverlay.ApplyTheme(theme);
        }

        private static string NextLevelLabel => GodotLocalization.CurrentLocale switch
        {
            "en" => "Next level",
            "vi" => "Màn tiếp theo",
            _ => GodotLocalization.Tr("NEXT", "Next level")
        };

        public void Show(FinishSnapshot snap)
        {
            if (_root == null || snap == null) return;

            StopAllActiveRoutines();
            _activeSnap = snap;
            _elapsed = 0f;
            _glowElapsed = 0f;
            _glowActive = false;
            _nextRequested = false;
            _entranceDone = false;
            _adClaimed = snap.AdRewardClaimed;
            _finishAdBusy = false;
            _butterfliesVisible = false;
            _butterfliesCarryOut = false;

            _root.gameObject.SetActive(true);
            ApplySafeAreaFit(true);

            // Evaluate exact Godot percentiles, personal-best Rise flags, praise title, and encouragement copy
            _activeEval = GodotFinishRatings.Evaluate(
                snap.LevelId,
                snap.TargetBaskets > 0 ? snap.TargetBaskets : 8,
                snap.Seconds,
                snap.Moves,
                snap.StreakCount,
                snap.IsCoinBonusLevel ? 0 : snap.IqScore,
                _theme,
                snap.IsPreviewMode,
                snap.ForceRiseBadge, snap.InitialItemCount);
            _drawnAdReward = GodotFinishRatings.DrawAdReward(snap.LevelId);

            // Exact Godot finish_ad_reward2.0 AB flag + reward availability check
            if (snap.IsPreviewMode)
            {
                _canShowAdButton = snap.CanClaimAdReward;
            }
            else
            {
                var ads = GodotAdManager.Instance;
                bool abOn = ads.Config != null && ads.Config.IsFinishAdRewardEnabled;
                bool diffOk = ads.Config == null || !ads.Config.finish_ad_only_hard_or_endless || snap.Difficulty >= 1;
                _canShowAdButton = snap.CanClaimAdReward && abOn && diffOk
                    && ads.CheckRewardAvailable(GodotAdManager.PosFinishAdReward, true);
            }

            if (_qaBarGo != null)
            {
                _qaBarGo.SetActive(snap.IsPreviewMode);
                if (snap.IsPreviewMode && _qaLabelTmp != null)
                    _qaLabelTmp.text = string.IsNullOrEmpty(snap.PreviewLabel) ? "QA FINISH PREVIEW" : snap.PreviewLabel;
            }

            PrepareMainFinishVisuals(snap);
            if (snap.FruitTreeReward.Threshold > 0 && !snap.IsPreviewMode)
            {
                _mainContainer.gameObject.SetActive(false);
                _iqOverlay?.HideImmediate();
                StartCoroutine(PlayFruitTreeReward(snap));
                return;
            }
            ShowFinishIntro(snap);
        }

        private void ShowFinishIntro(FinishSnapshot snap)
        {
            // Separate Pre-Finish IQ GENIUS! celebration phase (Godot iq_genius_feedback_step.gd):
            // The IQ phase finishes before the cart appears.
            bool triggerIqGenius = !snap.IsCoinBonusLevel && snap.IqScore >= IqRound.Genius;
            if (triggerIqGenius && _iqOverlay != null)
            {
                _mainContainer.gameObject.SetActive(false);
                _iqOverlay.Present(snap.IqScore, _theme, () =>
                {
                    if (_root != null && _root.gameObject.activeInHierarchy)
                        ShowWinStandings(snap);
                });
            }
            else
            {
                if (_iqOverlay != null) _iqOverlay.HideImmediate();
                ShowWinStandings(snap);
            }
        }

        /// <summary>
        /// Locks Next & Ad buttons while a Finish Rewarded Ad is in flight (exact Godot finish_dialog.gd).
        /// </summary>
        public void SetFinishAdBusy(bool busy)
        {
            _finishAdBusy = busy;
            if (_nextBtn != null) _nextBtn.interactable = !busy && _entranceDone && !_nextRequested;
            if (_adButton != null) _adButton.SetInteractive(!busy && !_adClaimed && !_nextRequested);
        }

        /// <summary>
        /// Smoothly marks the Ad Reward button as claimed WITHOUT replaying the Finish entrance animation.
        /// </summary>
        public void MarkAdRewardClaimed(int newTotalCoins)
        {
            _adClaimed = true;
            _finishAdBusy = false;
            if (_adButton != null) _adButton.MarkClaimed();
            if (_nextBtn != null) _nextBtn.interactable = _entranceDone && !_nextRequested;
            AudioService.Instance.PlaySfx("finish_reward");
        }

        public void Hide()
        {
            StopAllActiveRoutines();
            if (_iqOverlay != null) _iqOverlay.HideImmediate();
            if (_fruitCart != null) _fruitCart.ResetHidden();
            if (_flowerCartSpine != null) _flowerCartSpine.gameObject.SetActive(false);
            if (_adButton != null) _adButton.ResetHidden();
            if (_cpTooltipGo != null) _cpTooltipGo.SetActive(false);
            if (_root != null) _root.gameObject.SetActive(false);
        }

        private void PrepareMainFinishVisuals(FinishSnapshot snap)
        {
            var reg = PolishMaterialRegistry.Instance;
            bool isHard = snap.Difficulty == 1;
            bool isSuperHard = snap.Difficulty >= 2;

            // Keep the same headline treatment across difficulty tiers.
            _praiseTitleTmp.text = snap.IsCoinBonusLevel
                ? GodotLocalization.Tr("BONUS_LEVEL_TITLE", "Bonus Level").ToUpperInvariant()
                : _activeEval.PraiseTitle;
            _praiseTitleRt.localScale = Vector3.one * 0.62f;
            _praiseTitleTmp.alpha = 0f;
            if (_praiseCurve != null) _praiseCurve.MarkDirty();

            // Reset glow & rainbow
            _glowRays.color = new Color(1f, 0.94f, 0.72f, 0f);
            _glowCore.color = new Color(1f, 0.96f, 0.80f, 0f);
            _rainbowImg.color = new Color(1f, 1f, 1f, 0f);
            if (_rainbowMat != null) _rainbowMat.SetFloat("_SweepProgress", -1f);

            // Reset butterflies
            for (int b = 0; b < 3; b++)
                if (_butterflies[b] != null) _butterflies[b].gameObject.SetActive(false);

            // Configure 3 GameData cards with Godot difficulty background & bottom-right S/A/B/Rise badges
            string cardBgKey = isSuperHard ? "gamedata_bg_superhard" : (isHard ? "gamedata_bg_hard" : "gamedata_bg_normal");
            Sprite cardBgSp = reg != null ? reg.GetSprite(cardBgKey) : null;

            _cards[0].TitleTmp.text = GodotLocalization.Tr("FINISH_DATA_TIME", "Time");
            _cards[0].TargetValue = Mathf.Max(1, snap.Seconds);
            _cards[0].IsTime = true;
            _cards[0].Badge.Configure(_activeEval.TimeBadge);

            _cards[1].TitleTmp.text = _activeEval.ReplaceStepsWithIq
                ? GodotLocalization.Tr("FINISH_DATA_IQ", "IQ")
                : GodotLocalization.Tr("FINISH_DATA_STEPS", "Steps");
            _cards[1].TargetValue = _activeEval.ReplaceStepsWithIq ? Mathf.Max(60, snap.IqScore) : Mathf.Max(1, snap.Moves);
            _cards[1].IsTime = false;
            _cards[1].Badge.Configure(_activeEval.SecondBadge);

            bool showTree = snap.FruitTreeProgress > 0;
            _cards[2].TitleTmp.text = showTree ? "Fruit Tree" : GodotLocalization.Tr("FINISH_DATA_STREAK", "Win Streak");
            _cards[2].TargetValue = showTree ? snap.FruitTreeProgress : Mathf.Max(1, snap.StreakCount);
            _cards[2].IsTime = false;
            _cards[2].Badge.Configure(_activeEval.StreakBadge);

            if (_nextBtnText != null)
                _nextBtnText.text = NextLevelLabel;

            for (int i = 0; i < 3; i++)
            {
                if (cardBgSp != null) _cards[i].BgImg.sprite = cardBgSp;
                _cards[i].Group.alpha = 0f;
                _cards[i].Root.localScale = Vector3.one * 0.5f;
                _cards[i].ValueTmp.text = _cards[i].IsTime ? "00:00" : "0";
            }

            // Encouragement text (clean 2-line Godot layout, no coin box clutter!)
            _encourageTmp.text = _activeEval.EncouragementRichText;
            _encourageGroup.alpha = 0f;

            // 9-cell Clear Progress bar (exact Godot ClearProgressRewardView!)
            int maxP = ProgressCellCount;
            int curP = snap.ClearProgressCurrent > 0
                ? Mathf.Clamp(snap.ClearProgressCurrent, 1, maxP)
                : (((snap.LevelId - 1) % maxP) + 1);
            int prevP = Mathf.Max(0, curP - 1);
            for (int c = 0; c < ProgressCellCount; c++)
                if (_cpFillImgs[c] != null) _cpFillImgs[c].fillAmount = c < prevP ? 1f : 0f;
            int rem = Mathf.Max(0, maxP - curP);
            _cpLabelTmp.text = rem == 0
                ? GodotLocalization.Tr("SPECIAL_CHALLENGE_REWARD_TITLE", "Reward Unlock!")
                : GodotLocalization.TrFmt("FINISH_CLEAR_PROGRESS_REMAINING", rem);
            if (_cpTooltipGo != null) _cpTooltipGo.SetActive(false);

            // Bottom buttons hidden until entrance completes
            if (_adButton != null) _adButton.ResetHidden();
            _nextBtnGroup.alpha = 0f;
            _nextBtn.interactable = false;

            _rewardGroup.alpha = 1f;
            _uiFadeGroup.alpha = 1f;
            _mainGroup.alpha = 1f;
        }

        private void BeginMainFinishSequence()
        {
            _mainContainer.gameObject.SetActive(true);
            ApplySafeAreaFit(true);
            _elapsed = 0f;

            // Activate theme-appropriate Cart Hero (Fruit animated cart on grass vs Flower SortParad Spine)
            bool useFruitCart = _theme == BoardVisualTheme.FruitSwipeArt || _flowerCartSpine == null;
            if (_fruitCart != null)
            {
                if (useFruitCart) _fruitCart.PlayAppear();
                else _fruitCart.ResetHidden();
            }
            if (_flowerCartSpine != null)
            {
                _flowerCartSpine.gameObject.SetActive(!useFruitCart);
                if (!useFruitCart) GodotSpineHelper.ReplayUI(_flowerCartSpine, "Appear", false, "Loop", true);
            }

            var audio = AudioService.Instance;
            audio.PlaySfx(AudioService.WinSound(_activeSnap.Difficulty), _activeSnap.FirstWinToday ? .5f : .72f);
            audio.PlaySfx(_activeSnap.Difficulty > 0 ? "finish_cart_appear_hard" : "finish_cart_appear", .52f);
            if (_activeSnap.FirstWinToday) audio.PlaySfx("daily_first_win_praise_v2", .9f);
            HapticService.Instance.Trigger(HapticEvent.FinishPotDrop);

            // Spawn Godot Fireworks + Side Confetti Cannons immediately (at Z=-5.4 in front of Canvas plane)
            if (_worldFxParent != null)
            {
                GodotVfxLibrary.SpawnFinishSideConfetti(_worldFxParent, false, new Vector3(-3.3f, 0.2f, -5.4f), 34, 111);
                GodotVfxLibrary.SpawnFinishSideConfetti(_worldFxParent, true, new Vector3(3.3f, 0.2f, -5.4f), 34, 111);
                if (_fireworkRoutine != null) StopCoroutine(_fireworkRoutine);
                _fireworkRoutine = StartCoroutine(GodotVfxLibrary.PlayFireworkShowRoutine(_worldFxParent, new Vector3(0f, 2.4f, -5.4f), 4.8f, 2.6f, 6, 112));
            }

            _sequenceRoutine = StartCoroutine(PlayFullGodotTimeline());
        }

        private IEnumerator PlayFullGodotTimeline()
        {
            // T = 0.10s: Rainbow fade-in (0.35s)
            StartCoroutine(RevealRainbowRoutine());

            // T = 1.00s: Top ConfettiFall rain (Godot _CONFETTI_DELAY = 1.0s)
            StartCoroutine(DelayedConfettiFall(1.00f));

            // Wait until cart baskets finish landing & settle
            yield return new WaitForSecondsRealtime(1.75f);

            // Activate GlowRays (spin 24s) + GlowCore (breath 1.3s) + 3 Butterflies arriving
            _glowActive = true;
            _glowElapsed = 0f;
            StartButterfliesArrival();

            // Animate ClearProgress fill smoothly
            StartCoroutine(AnimateClearProgressFill());

            // GameDataLayer: 3 cards staggered by 0.45s (exact Godot POP_STAGGER = 0.45s)
            string[] cardSfx = { "finish_data_time", "finish_data_steps", "finish_data_streak" };
            Color[] burstTints =
            {
                new Color(0.38f, 0.84f, 1.00f, 1f),
                new Color(1.00f, 0.86f, 0.30f, 1f),
                new Color(1.00f, 0.56f, 0.28f, 1f)
            };

            for (int i = 0; i < 3; i++)
            {
                StartCoroutine(PlayCardEntrance(i, cardSfx[i], burstTints[i]));
                if (i < 2) yield return new WaitForSecondsRealtime(0.45f);
            }

            // One announcement for the whole set of badges, after the first-win voice.
            if (_activeEval.TimeBadge == FinishBadgeKind.Rise || _activeEval.SecondBadge == FinishBadgeKind.Rise ||
                _activeEval.StreakBadge == FinishBadgeKind.Rise)
                AudioService.Instance.PlaySfx("record_break_praise", .9f);

            // Wait for last card stamp to impact (~0.55s)
            yield return new WaitForSecondsRealtime(0.55f);

            // Fade in Encouragement (0.60s) + NextButton (0.25s) + start GodotFinishAdButton vertical slot-reel!
            StartCoroutine(FadeCanvasGroup(_encourageGroup, 0f, 1f, 0.60f));
            StartCoroutine(FadeCanvasGroup(_nextBtnGroup, 0f, 1f, 0.25f));
            if (_canShowAdButton && !_adClaimed && _adButton != null)
            {
                _adButton.StartRoll(_drawnAdReward);
            }

            yield return new WaitForSecondsRealtime(0.25f);
            _entranceDone = true;
            if (!_nextRequested && !_finishAdBusy)
            {
                _nextBtn.interactable = true;
                OnFinishPresented?.Invoke(_activeSnap);
            }
        }

        private IEnumerator RevealRainbowRoutine()
        {
            yield return new WaitForSecondsRealtime(0.10f);
            float t = 0f;
            while (t < 0.35f)
            {
                t += Time.unscaledDeltaTime;
                float a = Mathf.Sin(Mathf.Clamp01(t / 0.35f) * Mathf.PI * 0.5f);
                _rainbowImg.color = new Color(1f, 1f, 1f, a);
                yield return null;
            }
            _rainbowImg.color = Color.white;
        }

        private IEnumerator DelayedConfettiFall(float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            if (!_nextRequested && _worldFxParent != null)
                GodotVfxLibrary.SpawnConfettiRain(_worldFxParent, new Vector3(0f, 5.8f, -5.4f), 6.8f, 84, 3.6f, 110);
        }

        private IEnumerator PlayCardEntrance(int index, string sfxKey, Color burstTint)
        {
            var card = _cards[index];
            const float popDur = 0.14f;
            const float countDur = 0.30f;
            float t = 0f;

            while (t < countDur)
            {
                t += Time.unscaledDeltaTime;
                float pu = Mathf.Clamp01(t / popDur);
                float pe = (1f - Mathf.Cos(pu * Mathf.PI)) * 0.5f;
                card.Group.alpha = pe;
                card.Root.localScale = Vector3.one * Mathf.Lerp(0.50f, 1.02f, pe);

                float cu = Mathf.Clamp01(t / countDur);
                float ce = Mathf.Sin(cu * Mathf.PI * 0.5f);
                int val = Mathf.FloorToInt(card.TargetValue * ce);
                card.ValueTmp.text = card.IsTime ? $"{val / 60:00}:{val % 60:00}" : val.ToString();
                yield return null;
            }

            card.Group.alpha = 1f;
            card.Root.localScale = Vector3.one * 1.02f;
            card.ValueTmp.text = card.IsTime
                ? $"{card.TargetValue / 60:00}:{card.TargetValue % 60:00}"
                : card.TargetValue.ToString();

            // Stamp S / A / B / Rise badge at BOTTOM-RIGHT with card punch + burst particles + Godot SFX!
            if (card.Badge.HasBadge)
            {
                card.Badge.PlayStamp(() =>
                {
                    AudioService.Instance.PlaySfx(sfxKey);
                    HapticService.Instance.Trigger(HapticEvent.IqScorePop);
                    StartCoroutine(PunchCardScale(card.Root));
                    if (_worldFxParent != null)
                    {
                        float wx = (index - 1) * 1.60f;
                        GodotVfxLibrary.SpawnFinishCardBurst(_worldFxParent, new Vector3(wx, -0.72f, -5.4f), burstTint, 114);
                    }
                });
            }
            else
            {
                AudioService.Instance.PlaySfx(sfxKey);
            }
        }

        private IEnumerator PunchCardScale(RectTransform cardRt)
        {
            float t = 0f;
            while (t < 0.05f)
            {
                t += Time.unscaledDeltaTime;
                float u = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.05f), 3f);
                cardRt.localScale = Vector3.one * Mathf.Lerp(1.02f, 1.12f, u);
                yield return null;
            }
            t = 0f;
            while (t < 0.10f)
            {
                t += Time.unscaledDeltaTime;
                float u = (1f - Mathf.Cos(Mathf.Clamp01(t / 0.10f) * Mathf.PI)) * 0.5f;
                cardRt.localScale = Vector3.one * Mathf.Lerp(1.12f, 1.02f, u);
                yield return null;
            }
            cardRt.localScale = Vector3.one * 1.02f;
        }

        private IEnumerator AnimateClearProgressFill()
        {
            if (_activeSnap == null) yield break;
            int maxP = ProgressCellCount;
            int curP = _activeSnap.ClearProgressCurrent > 0
                ? Mathf.Clamp(_activeSnap.ClearProgressCurrent, 1, maxP)
                : (((_activeSnap.LevelId - 1) % maxP) + 1);
            int idx = Mathf.Clamp(curP - 1, 0, ProgressCellCount - 1);
            var fillImg = _cpFillImgs[idx];
            if (fillImg == null) yield break;

            float t = 0f;
            while (t < 0.42f)
            {
                t += Time.unscaledDeltaTime;
                float u = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.42f), 3f);
                fillImg.fillAmount = u;
                yield return null;
            }
            fillImg.fillAmount = 1f;

            if (curP >= maxP)
            {
                AudioService.Instance.PlaySfx("special_challenge_chest_open");
                if (_worldFxParent != null)
                    GodotVfxLibrary.SpawnFinishCardBurst(_worldFxParent, new Vector3(1.5f, -2.5f, -5.4f), new Color(1f, 0.86f, 0.30f, 1f), 115);
            }

            if (_cpGiftImg != null)
            {
                t = 0f;
                while (t < 0.30f)
                {
                    t += Time.unscaledDeltaTime;
                    float s = 1f + Mathf.Sin(Mathf.Clamp01(t / 0.30f) * Mathf.PI) * (curP >= maxP ? 0.28f : 0.16f);
                    _cpGiftImg.rectTransform.localScale = Vector3.one * s;
                    yield return null;
                }
                _cpGiftImg.rectTransform.localScale = Vector3.one;
            }
        }

        private void StartButterfliesArrival()
        {
            _butterfliesVisible = true;
            _butterflyAge = 0f;
            _butterfliesCarryOut = false;
            for (int b = 0; b < 3; b++)
            {
                if (_butterflies[b] == null) continue;
                _butterflies[b].canvasRenderer.SetAlpha(1f);
                _butterflies[b].gameObject.SetActive(true);
                GodotSpineHelper.ReplayUI(_butterflies[b], "animation", true);
            }
        }

        private void HandleNextClicked()
        {
            if (_nextRequested || !_entranceDone || _finishAdBusy) return;
            _nextRequested = true;
            _nextBtn.interactable = false;
            if (_adButton != null) _adButton.SetInteractive(false);
            if (_cpTooltipGo != null) _cpTooltipGo.SetActive(false);
            AudioService.Instance.PlaySfx("button");
            AudioService.Instance.PlaySfx("finish_cart_exit");
            if (_activeSnap != null && !_activeSnap.IsPreviewMode)
                GetComponent<ModernCoinFlights>()?.PlayWin(_nextBtnRt);
            if (_exitRoutine != null) StopCoroutine(_exitRoutine);
            _exitRoutine = StartCoroutine(PlayGodotExitAndAdvance());
        }

        private IEnumerator PlayGodotExitAndAdvance()
        {
            bool useFruitCart = _theme == BoardVisualTheme.FruitSwipeArt || _flowerCartSpine == null;
            if (!useFruitCart && _flowerCartSpine != null)
                GodotSpineHelper.ReplayUI(_flowerCartSpine, "Disappear", false);

            _butterfliesCarryOut = true;
            _butterflyCarryElapsed = 0f;
            for (int b = 0; b < 3; b++)
                if (_butterflies[b] != null) _butterflyCarryStart[b] = _butterflies[b].rectTransform.anchoredPosition;

            float t = 0f;
            while (t < CartExitDur)
            {
                t += Time.unscaledDeltaTime;
                _uiFadeGroup.alpha = 1f - Mathf.Clamp01(t / ExitUiFadeDur);
                float decoA = 1f - Mathf.Clamp01(t / 0.30f);
                if (useFruitCart)
                {
                    if (_fruitCart != null) _fruitCart.SetExitTime(t);
                    foreach (var butterfly in _butterflies)
                        if (butterfly != null) butterfly.canvasRenderer.SetAlpha(1f - Mathf.Clamp01(t / CartExitDur));
                }
                _rainbowImg.color = new Color(1f, 1f, 1f, decoA);
                _praiseTitleTmp.alpha = decoA;
                _glowRays.color = new Color(1f, 0.94f, 0.72f, decoA * 0.78f);
                _glowCore.color = new Color(1f, 0.96f, 0.80f, decoA * 0.85f);
                yield return null;
            }

            if (_activeSnap != null && _activeSnap.IsPreviewMode)
                OnPreviewRerollClicked?.Invoke();
            else
                OnNextClicked?.Invoke();
        }

        private void ApplySafeAreaFit(bool force = false)
        {
            if (_root == null || _mainContainer == null) return;
            Vector2 curScreen = new Vector2(Screen.width, Screen.height);
            Rect curSafe = Screen.safeArea;
            Vector2 layoutSize = _root.rect.size;
            if (layoutSize.x <= 0 || layoutSize.y <= 0) return;
            if (!force && curScreen == _lastScreenSize && curSafe == _lastSafeArea && layoutSize == _lastFinishSize) return;
            _lastFinishSize = layoutSize;
            _lastScreenSize = curScreen;
            _lastSafeArea = curSafe;

            // Fit the entire result in one coordinate space, from the arched title
            // to the Next button's shadow. The gameplay banner is hidden on Finish.
            UiViewportMetrics.GetSafeInsets(_root, out float width, out float height,
                out float topSafe, out float bottom, out float left, out float right);
            float top = topSafe + (_activeSnap != null && _activeSnap.IsPreviewMode ? 100f : 0f);
            const float titleTop = 884f, buttonBottom = 900f, contentWidth = 1000f;
            float fitScale = Mathf.Min((width - left - right) / contentWidth,
                (height - top - bottom) / (titleTop + buttonBottom));
            if (fitScale <= 0f) return;
            var centerOffset = new Vector2((left - right) * .5f,
                (bottom - top + (buttonBottom - titleTop) * fitScale) * .5f);
            _mainContainer.localScale = Vector3.one * fitScale;
            _mainContainer.anchoredPosition = centerOffset;

            if (_qaBarGo != null)
            {
                var barRt = _qaBarGo.GetComponent<RectTransform>();
                if (barRt != null) barRt.anchoredPosition = new Vector2(0f, -14f - topSafe);
            }
        }

        private void Update()
        {
            if (_root == null || !_root.gameObject.activeInHierarchy) return;
            ApplySafeAreaFit();
            if (_iqOverlay != null && _iqOverlay.IsPlaying) return;
            if (!_mainContainer.gameObject.activeSelf) return;

            if (_entranceDone && !_nextRequested && !_finishAdBusy && Input.GetKeyDown(KeyCode.Escape))
            {
                var shell = GetComponent<ModernShellController>();
                if (shell != null && shell.ActivePopup == ModernPopupKind.RateUs)
                {
                    shell.PopupsView.DismissRateUs();
                    return;
                }
                AudioService.Instance.PlaySfx("button");
                if (_activeSnap != null && _activeSnap.IsPreviewMode)
                    OnPreviewCloseClicked?.Invoke();
                else
                    OnHomeClicked?.Invoke();
                return;
            }

            float dt = Mathf.Min(0.05f, Time.unscaledDeltaTime);
            _elapsed += dt;

            // Praise title pop at T = 0.20s over 0.44s BackOut (exact Godot TITLE_APPEAR_DELAY / TITLE_POP_DUR)
            if (!_nextRequested && _elapsed >= 0.20f && _elapsed <= 0.72f)
            {
                float u = Mathf.Clamp01((_elapsed - 0.20f) / 0.44f);
                const float c1 = 1.70158f;
                const float c3 = c1 + 1f;
                float um1 = u - 1f;
                float back = 1f + c3 * um1 * um1 * um1 + c1 * um1 * um1;
                _praiseTitleRt.localScale = Vector3.one * Mathf.LerpUnclamped(0.62f, 1.0f, back);
                _praiseTitleTmp.alpha = Mathf.Clamp01(u * 2.2f);
            }
            else if (!_nextRequested && _elapsed > 0.72f)
            {
                _praiseTitleRt.localScale = Vector3.one;
                _praiseTitleTmp.alpha = 1f;
            }

            // GlowRays (24s/rev = 15 deg/s) & GlowCore breathing (0.94..1.06, 1.3s)
            if (_glowActive && !_nextRequested)
            {
                _glowElapsed += dt;
                float fadeIn = Mathf.Clamp01(_glowElapsed / 0.30f);
                _glowRays.color = new Color(1f, 0.94f, 0.72f, fadeIn * 0.72f);
                _glowCore.color = new Color(1f, 0.96f, 0.80f, fadeIn * 0.84f);
                _glowRays.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -_glowElapsed * 15f);
                float breath = Mathf.Lerp(0.94f, 1.06f, 0.5f + 0.5f * Mathf.Sin(_glowElapsed * Mathf.PI / 1.3f));
                _glowCore.rectTransform.localScale = Vector3.one * breath;
            }

            // Rainbow sweep: 0.85s sweep + 4.0s gap
            if (_rainbowMat != null && !_nextRequested && _elapsed >= 0.45f)
            {
                float cyc = Mathf.Repeat(_elapsed - 0.45f, 4.85f);
                _rainbowMat.SetFloat("_SweepProgress", cyc <= 0.85f ? (cyc / 0.85f) : -1f);
            }

            // Subtle NextButton sheen
            if (_nextSweepMat != null && _entranceDone && !_nextRequested)
            {
                float cyc = Mathf.Repeat(_elapsed, 3.6f);
                float p = cyc <= 0.92f ? Mathf.Lerp(-0.25f, 1.25f, cyc / 0.92f) : -0.30f;
                float env = cyc <= 0.92f ? Mathf.Sin((cyc / 0.92f) * Mathf.PI) : 0f;
                _nextSweepMat.SetFloat("_Progress", p);
                _nextSweepMat.SetFloat("_Envelope", env);
                _nextSweepMat.SetFloat("_Breath", 0.5f + 0.5f * Mathf.Sin(_elapsed * 2.4f));
            }

            // Butterflies arrival (0.85s), hover, or carry-out with cart during Disappear
            if (_butterfliesVisible)
            {
                bool useFruit = _theme == BoardVisualTheme.FruitSwipeArt || _flowerCartSpine == null;
                if (_butterfliesCarryOut)
                {
                    _butterflyCarryElapsed += dt;
                    for (int b = 0; b < 3; b++)
                    {
                        if (_butterflies[b] == null) continue;
                        if (useFruit && _fruitCart != null)
                        {
                            _butterflies[b].rectTransform.anchoredPosition = _fruitCart.GetButterflyAnchorLocal(b);
                        }
                        else
                        {
                            float u = Mathf.Clamp01(_butterflyCarryElapsed / CartExitDur);
                            _butterflies[b].rectTransform.anchoredPosition = _butterflyCarryStart[b] + new Vector2(-1150f * u * u, 30f * u);
                        }
                    }
                }
                else
                {
                    _butterflyAge += dt;
                    float arr = Mathf.Clamp01(_butterflyAge / 0.85f);
                    float eased = 1f - Mathf.Pow(1f - arr, 3f);
                    for (int b = 0; b < 3; b++)
                    {
                        if (_butterflies[b] == null) continue;
                        Vector2 target = (useFruit && _fruitCart != null)
                            ? _fruitCart.GetButterflyAnchorLocal(b)
                            : _flowerButterflyBases[b];
                        float side = b == 2 ? 1f : -1f;
                        Vector2 start = target + new Vector2(side * 160f, 120f);
                        float phase = _butterflyAge * (2.1f + b * 0.35f) + b * 1.9f;
                        Vector2 hover = new Vector2(Mathf.Sin(phase * 0.7f) * 14f, Mathf.Sin(phase) * 20f) * eased;
                        _butterflies[b].rectTransform.anchoredPosition = Vector2.Lerp(start, target, eased) + hover;
                    }
                }
            }
        }

        private void StopAllActiveRoutines()
        {
            if (IsShowingFinish && _activeSnap != null)
            {
                var audio = AudioService.Instance;
                audio.StopSfx(AudioService.WinSound(_activeSnap.Difficulty));
                audio.StopSfx("daily_first_win_praise_v2");
                audio.StopSfx("record_break_praise");
                audio.StopSfx(_activeSnap.Difficulty > 0 ? "finish_cart_appear_hard" : "finish_cart_appear");
            }
            StopAllCoroutines();
            ClearTreeNotice();
            ClearWinStandings();
            _sequenceRoutine = null;
            _fireworkRoutine = null;
            _exitRoutine = null;
        }

        private static IEnumerator FadeCanvasGroup(CanvasGroup cg, float from, float to, float dur)
        {
            if (cg == null) yield break;
            float t = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float u = (1f - Mathf.Cos(Mathf.Clamp01(t / dur) * Mathf.PI)) * 0.5f;
                cg.alpha = Mathf.Lerp(from, to, u);
                yield return null;
            }
            cg.alpha = to;
        }

        private static Image CreateImg(string name, Transform parent, Vector2 pos, Vector2 size, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        private static TMP_Text CreateTmp(string name, Transform parent, Vector2 pos, Vector2 size, string text, float fontSize, Color color, bool outlined)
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
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = color;
            tmp.raycastTarget = false;
            if (outlined)
            {
                tmp.outlineWidth = 0.22f;
                tmp.outlineColor = new Color32(28, 20, 14, 240);
            }
            return tmp;
        }
    }
}
