using System;
using System.Collections;
using SortStreak.Polish;
using Spine.Unity;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SortStreak.Modern
{
    /// <summary>
    /// uGUI Popup stack skinned with real Godot & FruitSwipeArt dialog cards, ribbons, close icons & pill buttons:
    /// - Exact Godot PopupMotion (0.25s QuadOut appear, 0.28s QuadIn disappear) with safe coroutine cancellation
    /// - Settings (SFX, Music, Haptics, Theme Godot Flower vs FruitSwipeArt, Full-Juice toggle)
    /// - ConfirmRestart / KeepStreak
    /// - GameDeadToast (Undo / +Rope / Restart)
    /// - Special Challenge (Box_kk_merged Chest Spine + BannerClothWave + Play Special Level / Claim Chest Reward)
    /// - Daily First-Win Check-In (REAL 7-Day Calendar Grid with checkmarks, coins/rope vouchers & live claim)
    /// - World Story Album (REAL 8-Chapter Painting Gallery + Full-Size Preview).
    /// </summary>
    public sealed class ModernPopupsView : MonoBehaviour
    {
        public event Action OnClosePopup;
        public event Action OnConfirmRestart;
        public event Action OnDeadUndo;
        public event Action OnDeadAddRope;
        public event Action OnPlaySpecialChallenge;
        public event Action OnClaimSpecial;
        public event Action OnClaimDailyCheckIn;
        public event Action<bool> OnToggleSfx;
        public event Action<bool> OnToggleMusic;
        public event Action<bool> OnToggleHaptics;
        public event Action<BoardVisualTheme> OnThemeChanged;
        public event Action<bool> OnFullJuiceChanged;

        private RectTransform _scrimRoot;
        private CanvasGroup _scrimGroup;
        private RectTransform _modalCard;
        private Image _modalCardImg;
        private Image _closeBtnImg;
        private TMP_Text _modalTitle;
        private TMP_Text _modalBody;
        private RectTransform _contentRoot;
        private RectTransform _buttonsRoot;
        private RectTransform _spineMount;
        private BoardVisualTheme _theme = BoardVisualTheme.GodotFlower;

        private Image _bannerClothImg;
        private Material _bannerClothMat;
        private float _bannerElapsed = -1f;
        private ModernPopupKind _activeKind = ModernPopupKind.None;
        private Coroutine _animRoutine;
        private int _previewChapterIndex = -1;
        private RectTransform _deadMascotRt;
        private CurveTextTMP _titleCurve;
        private static Material _cachedOutlineMat;

        public void Build(Transform canvasParent)
        {
            if (_scrimRoot != null) return;
            var reg = PolishMaterialRegistry.Instance;

            var scrimGo = new GameObject("ModernPopupsScrim", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            scrimGo.transform.SetParent(canvasParent, false);
            _scrimRoot = scrimGo.GetComponent<RectTransform>();
            _scrimRoot.anchorMin = Vector2.zero;
            _scrimRoot.anchorMax = Vector2.one;
            _scrimRoot.offsetMin = Vector2.zero;
            _scrimRoot.offsetMax = Vector2.zero;
            _scrimGroup = scrimGo.GetComponent<CanvasGroup>();
            scrimGo.GetComponent<Image>().color = new Color(0.04f, 0.07f, 0.12f, 0.74f);

            // Modal Card with real dialog card art
            var cardGo = new GameObject("ModalCard", typeof(RectTransform), typeof(Image));
            cardGo.transform.SetParent(_scrimRoot, false);
            _modalCard = cardGo.GetComponent<RectTransform>();
            _modalCard.anchorMin = new Vector2(0.5f, 0.5f);
            _modalCard.anchorMax = new Vector2(0.5f, 0.5f);
            _modalCard.sizeDelta = new Vector2(920f, 1140f);
            _modalCardImg = cardGo.GetComponent<Image>();

            // Cloth Wave Header Banner (SortStreak/BannerClothWave + 24x2 SubdividedUiMesh for true Godot wave!)
            var bannerGo = new GameObject("ClothBanner", typeof(RectTransform), typeof(Image));
            bannerGo.transform.SetParent(_modalCard, false);
            var brt = bannerGo.GetComponent<RectTransform>();
            brt.anchoredPosition = new Vector2(0f, 520f);
            brt.sizeDelta = new Vector2(800f, 138f);
            _bannerClothImg = bannerGo.GetComponent<Image>();
            var subMesh = bannerGo.AddComponent<SubdividedUiMesh>();
            subMesh.horizontalSegments = 24;
            subMesh.verticalSegments = 2;
            var clothSh = reg != null ? reg.GetShader("SortStreak/BannerClothWave") : Shader.Find("SortStreak/BannerClothWave");
            if (clothSh != null)
            {
                _bannerClothMat = new Material(clothSh);
                _bannerClothMat.SetFloat("_HalfWidth", 400f);
                _bannerClothImg.material = _bannerClothMat;
            }

            // Top-right Close X button
            var closeGo = new GameObject("BtnCloseX", typeof(RectTransform), typeof(Image), typeof(Button), typeof(CommonButtonMotion));
            closeGo.transform.SetParent(_modalCard, false);
            var crt = closeGo.GetComponent<RectTransform>();
            crt.anchoredPosition = new Vector2(410f, 530f);
            crt.sizeDelta = new Vector2(100f, 100f);
            _closeBtnImg = closeGo.GetComponent<Image>();
            closeGo.GetComponent<Button>().onClick.AddListener(() => OnClosePopup?.Invoke());

            _modalTitle = CreateTmp("Title", brt, new Vector2(0f, 4f), new Vector2(730f, 100f), "Popup", 42, Color.white, true);
            _titleCurve = _modalTitle.gameObject.AddComponent<CurveTextTMP>();
            _titleCurve.archRadius = 1550f;
            _titleCurve.enabled = false;
            _modalBody = CreateTmp("Body", _modalCard, new Vector2(0f, 390f), new Vector2(820f, 90f), "", 28, new Color(0.22f, 0.28f, 0.38f, 1f), false);

            // Middle dynamic content area (7-Day Calendar / Story Album Gallery / Spine)
            var contentGo = new GameObject("ContentRoot", typeof(RectTransform));
            contentGo.transform.SetParent(_modalCard, false);
            _contentRoot = contentGo.GetComponent<RectTransform>();
            _contentRoot.anchoredPosition = new Vector2(0f, 55f);
            _contentRoot.sizeDelta = new Vector2(840f, 560f);

            var spineGo = new GameObject("SpineMount", typeof(RectTransform));
            spineGo.transform.SetParent(_modalCard, false);
            _spineMount = spineGo.GetComponent<RectTransform>();
            _spineMount.anchoredPosition = new Vector2(0f, 80f);
            _spineMount.sizeDelta = new Vector2(460f, 260f);

            var btnsGo = new GameObject("Buttons", typeof(RectTransform), typeof(VerticalLayoutGroup));
            btnsGo.transform.SetParent(_modalCard, false);
            _buttonsRoot = btnsGo.GetComponent<RectTransform>();
            _buttonsRoot.anchoredPosition = new Vector2(0f, -365f);
            _buttonsRoot.sizeDelta = new Vector2(720f, 260f);
            var vlg = btnsGo.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 14f;
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;

            ApplyTheme(_theme);
            _scrimRoot.gameObject.SetActive(false);
        }

        public void ApplyTheme(BoardVisualTheme theme)
        {
            _theme = theme;
            if (_scrimRoot == null) return;
            GodotThemeCatalog.ApplySprite(_modalCardImg,
                GodotThemeCatalog.GetThemeUiSprite(theme, "common_dialog_bg", "FruitSwipeArt/Sprites/UI/popup_card_cream_lime"),
                new Color(0.97f, 0.94f, 0.87f, 1f), false);
            GodotThemeCatalog.ApplySprite(_bannerClothImg,
                GodotThemeCatalog.GetThemeUiSprite(theme, "gamedata_bg_normal", "FruitSwipeArt/Sprites/UI/popup_header_ribbon", "common_btn_bg_primary"),
                new Color(0.20f, 0.58f, 0.42f, 1f), false);
            GodotThemeCatalog.ApplySprite(_closeBtnImg,
                GodotThemeCatalog.GetThemeUiSprite(theme, "common_btn_close_red", "FruitSwipeArt/Sprites/UI/btn_round_close", "common_btn_close"),
                new Color(0.84f, 0.28f, 0.28f, 1f), true);
        }

        public void Show(ModernPopupKind kind, HomeSnapshot home = null, BoardViewSnapshot board = null, BoardVisualTheme currentTheme = BoardVisualTheme.GodotFlower, bool fullJuice = true)
        {
            if (_scrimRoot == null) return;
            if (kind == ModernPopupKind.None)
            {
                Hide();
                return;
            }

            if (_animRoutine != null)
            {
                StopCoroutine(_animRoutine);
                _animRoutine = null;
            }

            bool isReopeningSame = _activeKind == kind && _scrimRoot.gameObject.activeSelf;
            if (kind != ModernPopupKind.StoryAlbum)
                _previewChapterIndex = -1;

            ApplyTheme(currentTheme);
            _activeKind = kind;
            _deadMascotRt = null;
            ClearChildren(_contentRoot);
            ClearChildren(_buttonsRoot);
            ClearChildren(_spineMount);
            _bannerElapsed = 0f;
            _scrimRoot.gameObject.SetActive(true);
            _scrimGroup.alpha = 1f;
            _modalCard.localScale = Vector3.one;

            // Restore default modal geometry before switching (GameDeadToast overrides with exact custom art layout!)
            _modalCard.sizeDelta = new Vector2(920f, 1140f);
            _bannerClothImg.rectTransform.anchoredPosition = new Vector2(0f, 520f);
            _bannerClothImg.rectTransform.sizeDelta = new Vector2(800f, 138f);
            _closeBtnImg.rectTransform.anchoredPosition = new Vector2(410f, 530f);
            _closeBtnImg.rectTransform.sizeDelta = new Vector2(100f, 100f);
            _modalTitle.rectTransform.anchoredPosition = new Vector2(0f, 4f);
            _modalTitle.fontSize = 42f;
            if (_titleCurve != null) _titleCurve.enabled = false;
            _modalBody.rectTransform.anchoredPosition = new Vector2(0f, 390f);
            _modalBody.rectTransform.sizeDelta = new Vector2(820f, 90f);
            _modalBody.fontSize = 28f;
            _modalBody.color = new Color(0.22f, 0.28f, 0.38f, 1f);
            var vlg = _buttonsRoot.GetComponent<VerticalLayoutGroup>();
            if (vlg != null) vlg.spacing = 14f;

            // Default layout positioning (Settings uses taller buttons area; Calendar/Album use large content area)
            bool tallButtons = kind == ModernPopupKind.Settings;
            _buttonsRoot.anchoredPosition = tallButtons ? new Vector2(0f, -100f) : new Vector2(0f, -390f);
            _buttonsRoot.sizeDelta = tallButtons ? new Vector2(720f, 520f) : new Vector2(720f, 210f);

            switch (kind)
            {
                case ModernPopupKind.Settings:
                {
                    _modalTitle.text = "SETTINGS";
                    _modalBody.text = "Audio, Haptics & Visual Theme (100% Godot Parity)";
                    bool sfx = AudioService.Instance.SfxEnabled;
                    bool bgm = AudioService.Instance.MusicEnabled;
                    bool hap = HapticService.Instance.Enabled;
                    AddModalButton($"Sound FX: {(sfx ? "ON" : "OFF")}", "blue", () => { OnToggleSfx?.Invoke(!sfx); Show(kind, home, board, currentTheme, fullJuice); });
                    AddModalButton($"Music: {(bgm ? "ON" : "OFF")}", "blue", () => { OnToggleMusic?.Invoke(!bgm); Show(kind, home, board, currentTheme, fullJuice); });
                    AddModalButton($"Haptics (AHAP): {(hap ? "ON" : "OFF")}", "blue", () => { OnToggleHaptics?.Invoke(!hap); Show(kind, home, board, currentTheme, fullJuice); });
                    var nextTheme = currentTheme == BoardVisualTheme.GodotFlower ? BoardVisualTheme.FruitSwipeArt : BoardVisualTheme.GodotFlower;
                    AddModalButton($"Theme: {(currentTheme == BoardVisualTheme.GodotFlower ? "Godot Hoa (Default)" : "FruitSwipe Trái Cây")}", "green", () => { OnThemeChanged?.Invoke(nextTheme); Show(kind, home, board, nextTheme, fullJuice); });
                    AddModalButton($"FX Mode: {(fullJuice ? "Full-Juice" : "Control")}", "purple", () => { OnFullJuiceChanged?.Invoke(!fullJuice); Show(kind, home, board, currentTheme, !fullJuice); });
                    break;
                }
                case ModernPopupKind.ConfirmRestart:
                case ModernPopupKind.KeepStreak:
                    _modalTitle.text = kind == ModernPopupKind.KeepStreak ? "KEEP YOUR STREAK?" : "RESTART LEVEL?";
                    _modalBody.text = "Restarting resets the current board state to move 0.";
                    AddModalButton("Restart Level", "red", () => OnConfirmRestart?.Invoke());
                    AddModalButton("Continue Playing", "green", () => OnClosePopup?.Invoke());
                    break;

                case ModernPopupKind.GameDeadToast:
                    BuildNoMovesLeftPopup();
                    break;

                case ModernPopupKind.SpecialChallenge:
                    BuildSpecialChallengeContent(home);
                    break;

                case ModernPopupKind.DailyCheckIn:
                    BuildDailyCheckInCalendar(home);
                    break;

                case ModernPopupKind.StoryAlbum:
                    BuildStoryAlbumGallery(home, currentTheme, fullJuice);
                    break;

                case ModernPopupKind.PropUnlock:
                    AudioService.Instance.PlaySfx("prop_reward_arrive");
                    _modalTitle.text = "NEW BOOSTER UNLOCKED!";
                    _modalBody.text = "You unlocked a new booster to help clear hard levels!";
                    AddModalButton("Awesome!", "green", () => OnClosePopup?.Invoke());
                    break;

                default:
                    _modalTitle.text = kind.ToString();
                    _modalBody.text = "";
                    AddModalButton("OK", "green", () => OnClosePopup?.Invoke());
                    break;
            }

            if (!isReopeningSame)
                _animRoutine = StartCoroutine(UiMotion.AppearPopup(_modalCard, _scrimGroup));
        }

        private void BuildNoMovesLeftPopup()
        {
            AudioService.Instance.PlaySfx("juice_dead");

            // Exact 1:1 custom art from FruitSwipeArt/Sprites/UI/NoMove/ matching reference mockup!
            const string P = "FruitSwipeArt/Sprites/UI/NoMove/";
            var cardSp = GodotThemeCatalog.LoadResourceSprite(P + "nomove_card");
            var ribbonSp = GodotThemeCatalog.LoadResourceSprite(P + "nomove_ribbon");
            var closeSp = GodotThemeCatalog.LoadResourceSprite(P + "nomove_close");
            var mascotSp = GodotThemeCatalog.LoadResourceSprite(P + "nomove_strawberry");

            // Wooden-bordered cream card (native ratio 1185x1364 -> 920x1060)
            _modalCard.sizeDelta = new Vector2(920f, 1060f);
            if (cardSp != null) GodotThemeCatalog.ApplySprite(_modalCardImg, cardSp, Color.white, false);

            // Top arched orange ribbon overlapping wooden top rim
            _bannerClothImg.rectTransform.anchoredPosition = new Vector2(0f, 476f);
            _bannerClothImg.rectTransform.sizeDelta = new Vector2(780f, 222f);
            if (ribbonSp != null) GodotThemeCatalog.ApplySprite(_bannerClothImg, ribbonSp, Color.white, false);
            if (_bannerClothMat != null) _bannerClothMat.SetFloat("_HalfWidth", 390f);

            // Curved bold white title inside ribbon
            _modalTitle.text = "NO MOVES LEFT!";
            _modalTitle.fontSize = 50f;
            _modalTitle.rectTransform.anchoredPosition = new Vector2(0f, 20f);
            if (_titleCurve != null)
            {
                _titleCurve.archRadius = 1550f;
                _titleCurve.enabled = true;
            }

            // Red glossy Close X button overlapping top-right corner
            _closeBtnImg.rectTransform.anchoredPosition = new Vector2(416f, 478f);
            _closeBtnImg.rectTransform.sizeDelta = new Vector2(118f, 118f);
            if (closeSp != null) GodotThemeCatalog.ApplySprite(_closeBtnImg, closeSp, Color.white, true);

            // Panicked cute strawberry mascot holding tangled rope centered in upper cream area
            if (mascotSp != null)
            {
                var masGo = new GameObject("StrawberryMascot", typeof(RectTransform), typeof(Image));
                masGo.transform.SetParent(_contentRoot, false);
                _deadMascotRt = masGo.GetComponent<RectTransform>();
                _deadMascotRt.anchoredPosition = new Vector2(0f, 165f);
                _deadMascotRt.sizeDelta = new Vector2(310f, 360f);
                var masImg = masGo.GetComponent<Image>();
                masImg.sprite = mascotSp;
                masImg.preserveAspect = true;
                masImg.raycastTarget = false;
            }

            // Warm chocolate-brown bold 2-line subtitle directly beneath the strawberry
            _modalBody.text = "Use Undo, add an extra Rope,\nor restart the board.";
            _modalBody.fontSize = 36f;
            _modalBody.fontStyle = FontStyles.Bold;
            _modalBody.color = new Color(0.31f, 0.15f, 0.06f, 1f);
            _modalBody.rectTransform.anchoredPosition = new Vector2(0f, -22f);
            _modalBody.rectTransform.sizeDelta = new Vector2(720f, 112f);

            // 3 glossy gold-bordered action buttons with left 3D white icons
            _buttonsRoot.anchoredPosition = new Vector2(0f, -280f);
            _buttonsRoot.sizeDelta = new Vector2(700f, 396f);
            var vlg = _buttonsRoot.GetComponent<VerticalLayoutGroup>();
            if (vlg != null) vlg.spacing = 18f;

            AddNoMoveActionButton("Undo Last Move", P + "nomove_btn_blue", P + "nomove_ic_undo",
                new Color(0.16f, 0.56f, 0.90f, 1f), () => OnDeadUndo?.Invoke());
            AddNoMoveActionButton("Add Extra Rope", P + "nomove_btn_green", P + "nomove_ic_plus",
                new Color(0.28f, 0.76f, 0.18f, 1f), () => OnDeadAddRope?.Invoke());
            AddNoMoveActionButton("Restart", P + "nomove_btn_red", P + "nomove_ic_restart",
                new Color(0.94f, 0.28f, 0.30f, 1f), () => OnConfirmRestart?.Invoke());
        }

        private void AddNoMoveActionButton(string label, string btnResPath, string iconResPath, Color fallbackColor, Action onClick)
        {
            var go = new GameObject("NoMoveBtn_" + label, typeof(RectTransform), typeof(Image), typeof(Button), typeof(CommonButtonMotion), typeof(LayoutElement));
            go.transform.SetParent(_buttonsRoot, false);

            var bgImg = go.GetComponent<Image>();
            var btnSp = GodotThemeCatalog.LoadResourceSprite(btnResPath);
            GodotThemeCatalog.ApplySprite(bgImg, btnSp, fallbackColor, false);

            var le = go.GetComponent<LayoutElement>();
            le.preferredHeight = 116f;
            le.minHeight = 108f;

            go.GetComponent<Button>().onClick.AddListener(() => onClick?.Invoke());

            // Left glossy white 3D icon with subtle dark drop-shadow for crisp contrast against colored button
            var iconSp = GodotThemeCatalog.LoadResourceSprite(iconResPath);
            if (iconSp != null)
            {
                var shGo = new GameObject("IconShadow", typeof(RectTransform), typeof(Image));
                shGo.transform.SetParent(go.transform, false);
                var shRt = shGo.GetComponent<RectTransform>();
                shRt.anchoredPosition = new Vector2(-264f, -3f);
                shRt.sizeDelta = new Vector2(68f, 68f);
                var shImg = shGo.GetComponent<Image>();
                shImg.sprite = iconSp;
                shImg.preserveAspect = true;
                shImg.color = new Color(0.08f, 0.14f, 0.22f, 0.45f);
                shImg.raycastTarget = false;

                var icGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                icGo.transform.SetParent(go.transform, false);
                var icRt = icGo.GetComponent<RectTransform>();
                icRt.anchoredPosition = new Vector2(-266f, 1f);
                icRt.sizeDelta = new Vector2(66f, 66f);
                var icImg = icGo.GetComponent<Image>();
                icImg.sprite = iconSp;
                icImg.preserveAspect = true;
                icImg.color = Color.white;
                icImg.raycastTarget = false;
            }

            // Bold crisp white text centered on pill
            var txt = CreateTmp("Text", go.transform, new Vector2(18f, 2f), new Vector2(540f, 84f), label, 38, Color.white, true);
            txt.fontStyle = FontStyles.Bold;
        }

        private void BuildSpecialChallengeContent(HomeSnapshot home)
        {
            AudioService.Instance.PlaySfx("special_challenge_chest_open");
            _modalTitle.text = "SPECIAL CHALLENGE";

            int completed = home != null ? home.SpecialCompleted : 0;
            bool canClaim = home != null && home.SpecialCanClaimReward;
            string prizeSummary = home != null && !string.IsNullOrEmpty(home.SpecialPrizeSummary)
                ? home.SpecialPrizeSummary
                : "+300 Coins + Boosters";

            _modalBody.text = canClaim
                ? $"Special Challenge Cleared! Reward ready: {prizeSummary}"
                : $"Completed: {completed}  |  Win a bonus puzzle to unlock the Treasure Chest ({prizeSummary})!";

            // Godot special_challenge_reward_dialog.gd: "Appear" once on track 0, then flags_idle (track 1) + halo_idle (track 2)!
            var chestSpine = GodotSpineHelper.SpawnUI("Box_kk_merged", _spineMount, new Vector2(0f, -35f), 0.56f, "Appear", false);
            if (chestSpine != null && chestSpine.AnimationState != null && chestSpine.SkeletonData != null)
            {
                chestSpine.AnimationState.Complete += entry =>
                {
                    if (chestSpine == null || entry == null || entry.Animation == null) return;
                    if (entry.Animation.Name == "Appear" && chestSpine.AnimationState != null)
                    {
                        if (chestSpine.SkeletonData.FindAnimation("flags_idle") != null)
                            chestSpine.AnimationState.SetAnimation(1, "flags_idle", true);
                        if (chestSpine.SkeletonData.FindAnimation("halo_idle") != null)
                            chestSpine.AnimationState.SetAnimation(2, "halo_idle", true);
                    }
                };
            }

            if (canClaim)
            {
                AddModalButton("Claim Chest Reward!", "orange", () => OnClaimSpecial?.Invoke());
            }
            else
            {
                AddModalButton("PLAY SPECIAL LEVEL", "green", () => OnPlaySpecialChallenge?.Invoke());
            }
            AddModalButton("Close", "blue", () => OnClosePopup?.Invoke());
        }

        private void BuildDailyCheckInCalendar(HomeSnapshot home)
        {
            _modalTitle.text = "DAILY CHECK-IN";
            int day = home != null ? Mathf.Clamp(home.DailyDay, 0, 6) : 0;
            bool canClaim = home != null && home.HasDailyCheckInReady;
            int vouchers = home != null ? home.DailyVouchers : 0;
            int marked = (!canClaim && day == 0) ? 7 : day;

            _modalBody.text = canClaim
                ? $"Day {day + 1} gift is ready!   |   Rope Vouchers: {vouchers}"
                : $"Already claimed today! Come back tomorrow.   |   Rope Vouchers: {vouchers}";

            var coinSp = GodotThemeCatalog.GetThemeUiSprite(_theme, "game_coin_icon", "FruitSwipeArt/Sprites/UI/coin");
            var ropeSp = GodotThemeCatalog.GetThemeUiSprite(_theme, "prop_btn_rope", "FruitSwipeArt/Sprites/UI/booster_rope");
            var checkSp = GodotThemeCatalog.GetThemeUiSprite(_theme, "daily_first_win_checkin_day_check", "FruitSwipeArt/Sprites/UI/mark_tick");
            var tileSp = GodotThemeCatalog.GetGodotSprite("daily_first_win_checkin_day_idle", "common_dialog_card_bg_blue_9");

            // 7-day layout: Row 0 (Days 1-3), Row 1 (Days 4-6), Row 2 (Wide Day 7 Grand Prize)
            for (int i = 0; i < 7; i++)
            {
                bool isToday = (i == day && canClaim);
                bool isClaimed = i < marked;
                int prizeCoins = RewardEconomy.Prize(i);
                string rewardLabel = i == 4 ? "1 Rope" : $"+{prizeCoins}";

                var tileGo = new GameObject($"DayTile_{i + 1}", typeof(RectTransform), typeof(Image));
                tileGo.transform.SetParent(_contentRoot, false);
                var trt = tileGo.GetComponent<RectTransform>();
                if (i < 6)
                {
                    int col = i % 3;
                    int row = i / 3;
                    trt.anchoredPosition = new Vector2((col - 1) * 268f, 175f - row * 185f);
                    trt.sizeDelta = new Vector2(246f, 168f);
                }
                else
                {
                    trt.anchoredPosition = new Vector2(0f, -195f);
                    trt.sizeDelta = new Vector2(782f, 152f);
                }

                var tImg = tileGo.GetComponent<Image>();
                tImg.sprite = tileSp;
                tImg.color = isToday
                    ? new Color(1.00f, 0.88f, 0.42f, 1f)
                    : (isClaimed ? new Color(0.74f, 0.94f, 0.72f, 1f) : new Color(0.96f, 0.94f, 0.88f, 1f));

                CreateTmp("DayNum", trt, new Vector2(i == 6 ? -260f : 0f, i == 6 ? 0f : 56f), new Vector2(210f, 40f),
                    $"Day {i + 1}", i == 6 ? 34 : 26, isClaimed ? new Color(0.14f, 0.48f, 0.22f, 1f) : new Color(0.32f, 0.20f, 0.08f, 1f), false);

                var icGo = new GameObject("RewardIcon", typeof(RectTransform), typeof(Image));
                icGo.transform.SetParent(trt, false);
                var icRt = icGo.GetComponent<RectTransform>();
                icRt.anchoredPosition = i == 6 ? new Vector2(-35f, 0f) : new Vector2(0f, 4f);
                icRt.sizeDelta = i == 6 ? new Vector2(88f, 88f) : new Vector2(68f, 68f);
                GodotThemeCatalog.ApplySprite(icGo.GetComponent<Image>(), i == 4 ? ropeSp : coinSp, Color.white, true);

                CreateTmp("RewardLbl", trt, i == 6 ? new Vector2(140f, 0f) : new Vector2(0f, -54f), new Vector2(220f, 44f),
                    rewardLabel, i == 6 ? 38 : 28, new Color(0.68f, 0.34f, 0.04f, 1f), false);

                if (isClaimed)
                {
                    var ckGo = new GameObject("CheckMark", typeof(RectTransform), typeof(Image));
                    ckGo.transform.SetParent(trt, false);
                    var ckRt = ckGo.GetComponent<RectTransform>();
                    ckRt.anchoredPosition = i == 6 ? new Vector2(330f, 0f) : new Vector2(88f, 52f);
                    ckRt.sizeDelta = new Vector2(48f, 48f);
                    GodotThemeCatalog.ApplySprite(ckGo.GetComponent<Image>(), checkSp, new Color(0.18f, 0.72f, 0.34f, 1f), true);
                }
            }

            if (canClaim)
            {
                AddModalButton($"Claim Day {day + 1} Gift!", "green", () =>
                {
                    AudioService.Instance.PlaySfx("daily_first_win_stamp");
                    HapticService.Instance.Trigger(HapticEvent.DailyFirstWinStamp);
                    // Spawn Godot daily check-in celebration confetti & spinning clover coin Spine right over modal!
                    var confSp = GodotSpineHelper.SpawnUI("celebration_confetti_only", _scrimRoot, new Vector2(0f, 120f), 0.85f, "celebrate_power", false);
                    if (confSp != null) Destroy(confSp.gameObject, 2.2f);
                    var coinSp = GodotSpineHelper.SpawnUI("effect_coin_clover", _scrimRoot, new Vector2(0f, 80f), 0.42f, "animation", true);
                    if (coinSp != null) Destroy(coinSp.gameObject, 1.4f);
                    OnClaimDailyCheckIn?.Invoke();
                });
            }
            else
            {
                AddModalButton("Claimed Today - Close", "blue", () => OnClosePopup?.Invoke());
            }
        }

        private void BuildStoryAlbumGallery(HomeSnapshot home, BoardVisualTheme currentTheme, bool fullJuice)
        {
            _modalTitle.text = "WORLD STORY ALBUM";
            var chapters = home != null ? home.Chapters : null;
            int totalCh = chapters != null ? chapters.Count : 0;
            int completedCh = 0;
            if (chapters != null)
            {
                for (int i = 0; i < chapters.Count; i++)
                    if (chapters[i].UnlockedPieces >= chapters[i].TotalPieces) completedCh++;
            }

            // Full-size painting preview mode when a chapter tile was clicked
            if (_previewChapterIndex >= 0 && chapters != null && _previewChapterIndex < chapters.Count)
            {
                var ch = chapters[_previewChapterIndex];
                _modalBody.text = $"Chapter {ch.Index + 1}: {ch.Title}   ({ch.UnlockedPieces} / {ch.TotalPieces} pieces)";

                var frameGo = new GameObject("FullPainting", typeof(RectTransform), typeof(Image));
                frameGo.transform.SetParent(_contentRoot, false);
                var frt = frameGo.GetComponent<RectTransform>();
                frt.anchoredPosition = Vector2.zero;
                frt.sizeDelta = new Vector2(540f, 540f);
                GodotThemeCatalog.ApplySprite(frameGo.GetComponent<Image>(),
                    GodotThemeCatalog.GetChapterPaintingSprite(ch.Index, _theme),
                    new Color(0.85f, 0.82f, 0.74f, 1f), true);

                AddModalButton("Back to Album", "blue", () =>
                {
                    _previewChapterIndex = -1;
                    Show(ModernPopupKind.StoryAlbum, home, null, currentTheme, fullJuice);
                });
                AddModalButton("Close", "green", () => OnClosePopup?.Invoke());
                return;
            }

            _modalBody.text = $"Completed Paintings: {completedCh} / {Mathf.Max(1, totalCh)}   |   Tap any unlocked chapter to view!";

            // Scrollable 2-column chapter grid inside _contentRoot
            var scrollGo = new GameObject("AlbumScroll", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            scrollGo.transform.SetParent(_contentRoot, false);
            var srt = scrollGo.GetComponent<RectTransform>();
            srt.anchorMin = Vector2.zero;
            srt.anchorMax = Vector2.one;
            srt.offsetMin = Vector2.zero;
            srt.offsetMax = Vector2.zero;
            scrollGo.GetComponent<Image>().color = new Color(0.92f, 0.88f, 0.78f, 0.55f);

            var gridGo = new GameObject("Grid", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
            gridGo.transform.SetParent(scrollGo.transform, false);
            var grt = gridGo.GetComponent<RectTransform>();
            grt.anchorMin = new Vector2(0f, 1f);
            grt.anchorMax = new Vector2(1f, 1f);
            grt.pivot = new Vector2(0.5f, 1f);
            grt.sizeDelta = new Vector2(0f, 600f);

            var glg = gridGo.GetComponent<GridLayoutGroup>();
            glg.cellSize = new Vector2(382f, 250f);
            glg.spacing = new Vector2(20f, 20f);
            glg.padding = new RectOffset(24, 24, 20, 24);
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 2;
            gridGo.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var sr = scrollGo.GetComponent<ScrollRect>();
            sr.content = grt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.scrollSensitivity = 36f;

            var cardSp = GodotThemeCatalog.GetGodotSprite("common_dialog_card_bg_blue_9");
            var lockSp = GodotThemeCatalog.GetGodotSprite("common_rank_home_ranks_lock_icon", "prop_btn_locked");

            if (chapters != null)
            {
                for (int i = 0; i < chapters.Count; i++)
                {
                    var ch = chapters[i];
                    int chIdx = i;
                    var itemGo = new GameObject($"Chapter_{i + 1}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(CommonButtonMotion));
                    itemGo.transform.SetParent(gridGo.transform, false);
                    var itemImg = itemGo.GetComponent<Image>();
                    itemImg.sprite = cardSp;
                    itemImg.color = ch.IsCurrent
                        ? new Color(1.00f, 0.92f, 0.64f, 1f)
                        : (ch.IsUnlocked ? new Color(0.98f, 0.97f, 0.92f, 1f) : new Color(0.82f, 0.80f, 0.76f, 0.92f));

                    var irt = itemGo.GetComponent<RectTransform>();

                    // Painting Thumbnail
                    var thumbGo = new GameObject("Thumb", typeof(RectTransform), typeof(Image));
                    thumbGo.transform.SetParent(irt, false);
                    var thRt = thumbGo.GetComponent<RectTransform>();
                    thRt.anchoredPosition = new Vector2(0f, 28f);
                    thRt.sizeDelta = new Vector2(168f, 168f);
                    var thImg = thumbGo.GetComponent<Image>();
                    thImg.raycastTarget = false;
                    GodotThemeCatalog.ApplySprite(thImg, GodotThemeCatalog.GetChapterPaintingSprite(ch.Index, _theme), new Color(0.75f, 0.75f, 0.75f, 1f), true);
                    if (!ch.IsUnlocked)
                    {
                        thImg.color = new Color(0.35f, 0.35f, 0.35f, 0.75f);
                        var lkGo = new GameObject("Lock", typeof(RectTransform), typeof(Image));
                        lkGo.transform.SetParent(thRt, false);
                        lkGo.GetComponent<RectTransform>().sizeDelta = new Vector2(64f, 64f);
                        GodotThemeCatalog.ApplySprite(lkGo.GetComponent<Image>(), lockSp, Color.white, true);
                    }

                    string caption = ch.IsUnlocked
                        ? $"{ch.Index + 1}. {ch.Title} ({ch.UnlockedPieces}/{ch.TotalPieces})"
                        : $"{ch.Index + 1}. Locked (Lv {ch.Index * 25 + 1})";
                    CreateTmp("Caption", irt, new Vector2(0f, -86f), new Vector2(360f, 44f), caption, 22,
                        ch.IsUnlocked ? new Color(0.18f, 0.34f, 0.22f, 1f) : new Color(0.42f, 0.42f, 0.44f, 1f), false);

                    var btn = itemGo.GetComponent<Button>();
                    btn.interactable = ch.IsUnlocked;
                    btn.onClick.AddListener(() =>
                    {
                        _previewChapterIndex = chIdx;
                        Show(ModernPopupKind.StoryAlbum, home, null, currentTheme, fullJuice);
                    });
                }
            }

            AddModalButton("Close", "blue", () => OnClosePopup?.Invoke());
        }

        public void Hide()
        {
            _activeKind = ModernPopupKind.None;
            _previewChapterIndex = -1;
            if (_animRoutine != null)
            {
                StopCoroutine(_animRoutine);
                _animRoutine = null;
            }
            if (_scrimRoot != null && _scrimRoot.gameObject.activeSelf)
                _animRoutine = StartCoroutine(UiMotion.DisappearPopup(_modalCard, _scrimGroup, UiMotion.PopupOutDuration, () =>
                {
                    _animRoutine = null;
                    if (_scrimRoot != null) _scrimRoot.gameObject.SetActive(false);
                }));
        }

        private void Update()
        {
            if (_scrimRoot == null || !_scrimRoot.gameObject.activeInHierarchy) return;
            if (_bannerClothMat != null && _bannerElapsed >= 0f && _bannerElapsed < 0.85f)
            {
                _bannerElapsed += Time.unscaledDeltaTime;
                _bannerClothMat.SetFloat("_Elapsed", _bannerElapsed);
            }
            // Cute lively nervous tremble + gentle breathing on the panicked strawberry mascot
            if (_deadMascotRt != null && _activeKind == ModernPopupKind.GameDeadToast)
            {
                float t = Time.unscaledTime;
                float shiver = Mathf.Sin(t * 9.5f) * 1.8f;
                float bobY = Mathf.Sin(t * 3.2f) * 4.5f;
                float breath = 1f + 0.018f * Mathf.Sin(t * 3.2f);
                _deadMascotRt.anchoredPosition = new Vector2(0f, 165f + bobY);
                _deadMascotRt.localRotation = Quaternion.Euler(0f, 0f, shiver);
                _deadMascotRt.localScale = Vector3.one * breath;
            }
        }

        private void AddModalButton(string label, string style, Action onClick)
        {
            var go = new GameObject("Btn_" + label, typeof(RectTransform), typeof(Image), typeof(Button), typeof(CommonButtonMotion), typeof(LayoutElement));
            go.transform.SetParent(_buttonsRoot, false);

            Sprite sp;
            Color fallback;
            switch (style)
            {
                case "green":
                    sp = GodotThemeCatalog.GetThemeUiSprite(_theme, "common_btn_bg_primary", "FruitSwipeArt/Sprites/UI/btn_pill_green");
                    fallback = new Color(0.22f, 0.70f, 0.38f, 1f);
                    break;
                case "orange":
                    sp = GodotThemeCatalog.GetThemeUiSprite(_theme, "btn_primary_bg_orange", "FruitSwipeArt/Sprites/UI/btn_pill_orange");
                    fallback = new Color(0.92f, 0.60f, 0.14f, 1f);
                    break;
                case "red":
                    sp = GodotThemeCatalog.GetThemeUiSprite(_theme, "btn_red_bg", "FruitSwipeArt/Sprites/UI/btn_pill_red", "common_btn_bg_red");
                    fallback = new Color(0.84f, 0.32f, 0.32f, 1f);
                    break;
                case "purple":
                    sp = GodotThemeCatalog.GetThemeUiSprite(_theme, "btn_primary_bg_purple", "FruitSwipeArt/Sprites/UI/btn_pill_purple");
                    fallback = new Color(0.56f, 0.42f, 0.80f, 1f);
                    break;
                default:
                    sp = GodotThemeCatalog.GetThemeUiSprite(_theme, "common_btn_bg_secondary", "FruitSwipeArt/Sprites/UI/btn_pill_blue");
                    fallback = new Color(0.24f, 0.52f, 0.78f, 1f);
                    break;
            }

            GodotThemeCatalog.ApplySprite(go.GetComponent<Image>(), sp, fallback, false);

            var le = go.GetComponent<LayoutElement>();
            le.preferredHeight = 82f;
            le.minHeight = 72f;
            go.GetComponent<Button>().onClick.AddListener(() => onClick?.Invoke());
            var txt = CreateTmp("Text", go.transform, Vector2.zero, new Vector2(680f, 70f), label, 30, Color.white, true);
            txt.rectTransform.anchorMin = Vector2.zero;
            txt.rectTransform.anchorMax = Vector2.one;
            txt.rectTransform.offsetMin = Vector2.zero;
            txt.rectTransform.offsetMax = Vector2.zero;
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
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = color;
            tmp.raycastTarget = false;
            if (outlined && tmp.font != null && tmp.font.material != null)
            {
                if (_cachedOutlineMat == null)
                {
                    _cachedOutlineMat = new Material(tmp.font.material);
                    _cachedOutlineMat.EnableKeyword("OUTLINE_ON");
                    _cachedOutlineMat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.24f);
                    _cachedOutlineMat.SetColor(ShaderUtilities.ID_OutlineColor, new Color32(46, 20, 8, 245));
                    _cachedOutlineMat.SetFloat(ShaderUtilities.ID_FaceDilate, 0.06f);
                }
                tmp.fontSharedMaterial = _cachedOutlineMat;
            }
            return tmp;
        }

        private static void ClearChildren(Transform t)
        {
            if (t == null) return;
            for (int i = t.childCount - 1; i >= 0; i--)
                Destroy(t.GetChild(i).gameObject);
        }
    }
}
