using System;
using System.Collections;
using SortStreak.Ads;
using SortStreak.Polish;
using Spine.Unity;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Tone = SortStreak.Polish.PlayButtonStyle.Tone;

namespace SortStreak.Modern
{
    /// <summary>
    /// uGUI Popup stack skinned with real Godot & FruitSwipeArt dialog cards, ribbons, close icons & pill buttons:
    /// - Exact Godot PopupMotion (0.25s QuadOut appear, 0.28s QuadIn disappear) with safe coroutine cancellation
    /// - Settings (SFX, Music, Haptics, Theme Godot Flower vs FruitSwipeArt, Full-Juice toggle)
    /// - ConfirmRestart / KeepStreak
    /// - Special Challenge (Box_kk_merged Chest Spine + BannerClothWave + Play Special Level / Claim Chest Reward)
    /// - Daily First-Win Check-In (REAL 7-Day Calendar Grid with checkmarks, coins/rope vouchers & live claim)
    /// - World Story Album (REAL 8-Chapter Painting Gallery + Full-Size Preview).
    /// </summary>
    public sealed class ModernPopupsView : MonoBehaviour
    {
        public event Action OnClosePopup;
        public event Action<int> OnClaimSceneGift;
        public event Action OnConfirmRestart;
        public event Action OnKeepStreakRestart;
        public event Action OnPlaySpecialChallenge;
        public event Action OnClaimSpecial;
        public event Action OnClaimSpecialDouble;
        public event Action OnClaimDailyCheckIn;
        public event Action<bool> OnToggleSfx;
        public event Action<bool> OnToggleMusic;
        public event Action<bool> OnToggleHaptics;
#pragma warning disable CS0067
        public event Action<BoardVisualTheme> OnThemeChanged;
        public event Action<bool> OnFullJuiceChanged;
#pragma warning restore CS0067
        public event Action<string> OnLanguageChanged;

        private RectTransform _scrimRoot;
        public bool IsVisible => _scrimRoot && _scrimRoot.gameObject.activeInHierarchy;
        private CanvasGroup _scrimGroup;
        private RectTransform _modalCard;
        private Image _modalCardImg;
        private Image _closeBtnImg;
        private TMP_Text _modalTitle;
        private TMP_Text _modalBody;
        private RectTransform _contentRoot;
        private RectTransform _buttonsRoot;
        private RectTransform _spineMount;
        internal RectTransform CoinSource { get; private set; }
        private BoardVisualTheme _theme = BoardVisualTheme.FruitSwipeArt;

        private Image _bannerClothImg;
        private Material _bannerClothMat;
        private float _bannerElapsed = -1f;
        private ModernPopupKind _activeKind = ModernPopupKind.None;
        private Coroutine _animRoutine;
        private int _previewChapterIndex = -1;
        private float _albumScrollPosition = 1f;
        private bool _showingLanguagePicker;
        private float _cardFitScale = 1f;
        private Rect _lastSafeArea;
        private Vector2 _lastScreenSize;
        private CurveTextTMP _titleCurve;
        private NativeAdSlotView _nativeAdSlot;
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
            _nativeAdSlot = NativeAdSlotView.Create(_scrimRoot, new Vector2(0f, -805f), new Vector2(880f, 168f));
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

        public void Show(ModernPopupKind kind, HomeSnapshot home = null, BoardViewSnapshot board = null, BoardVisualTheme currentTheme = BoardVisualTheme.FruitSwipeArt, bool fullJuice = true)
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
            if (!isReopeningSame) _albumScrollPosition = 1f;
            if (kind != ModernPopupKind.StoryAlbum)
                _previewChapterIndex = -1;
            if (kind != ModernPopupKind.Settings)
                _showingLanguagePicker = false;

            ApplyTheme(currentTheme);
            _activeKind = kind;
            ClearChildren(_contentRoot);
            ClearChildren(_buttonsRoot);
            ClearChildren(_spineMount);
            _bannerElapsed = 0f;
            _scrimRoot.gameObject.SetActive(true);
            _scrimGroup.alpha = 1f;
            _modalCard.localScale = Vector3.one;

            _bannerClothImg.gameObject.SetActive(true);
            _bannerClothImg.enabled = true;
            _bannerClothImg.material = _bannerClothMat;
            // Restore default modal geometry before switching (custom popups override with exact art layout!)
            _modalCard.sizeDelta = new Vector2(920f, 1140f);
            _modalCardImg.type = Image.Type.Simple;
            _modalCardImg.material = null;
            _modalCardImg.pixelsPerUnitMultiplier = 1f;
            _bannerClothImg.rectTransform.anchoredPosition = new Vector2(0f, 520f);
            _bannerClothImg.rectTransform.sizeDelta = new Vector2(800f, 138f);
            _closeBtnImg.rectTransform.anchoredPosition = new Vector2(410f, 530f);
            _closeBtnImg.rectTransform.sizeDelta = new Vector2(100f, 100f);
            _modalTitle.rectTransform.anchoredPosition = new Vector2(0f, 4f);
            _modalTitle.rectTransform.sizeDelta = new Vector2(730f, 100f);
            _modalTitle.enableAutoSizing = false;
            _modalTitle.fontSize = 42f;
            if (_titleCurve != null) _titleCurve.enabled = false;
            _modalBody.rectTransform.anchoredPosition = new Vector2(0f, 390f);
            _modalBody.rectTransform.sizeDelta = new Vector2(820f, 90f);
            _modalBody.enableAutoSizing = false;
            _modalBody.fontSize = 28f;
            _modalBody.fontStyle = FontStyles.Bold;
            _modalBody.color = new Color(0.22f, 0.28f, 0.38f, 1f);
            _contentRoot.anchoredPosition = new Vector2(0f, 55f);
            _contentRoot.sizeDelta = new Vector2(840f, 560f);
            var vlg = _buttonsRoot.GetComponent<VerticalLayoutGroup>();
            if (vlg != null)
            {
                vlg.spacing = 14f;
                vlg.childControlWidth = true;
                vlg.childControlHeight = false;
                vlg.childForceExpandHeight = true;
            }

            // Default layout positioning
            _buttonsRoot.anchoredPosition = new Vector2(0f, -390f);
            _buttonsRoot.sizeDelta = new Vector2(720f, 210f);

            switch (kind)
            {
                case ModernPopupKind.RateUs:
                    BuildRateUsPopup();
                    break;
                case ModernPopupKind.Settings:
                    BuildSettingsPopup(home, board, currentTheme, fullJuice);
                    if (isReopeningSame)
                    {
                        // Switching language pages replaces buttons inside an already visible popup.
                        foreach (var motion in _modalCard.GetComponentsInChildren<CommonButtonMotion>())
                            motion.FinishEntrance();
                    }
                    break;
                case ModernPopupKind.ConfirmRestart:
                case ModernPopupKind.KeepStreak:
                    BuildRestartPopup(board != null && board.ShowFruitTreeStreak ? board.WinStreak : 0);
                    break;

                case ModernPopupKind.SpecialChallenge:
                    BuildSpecialChallengeContent(home);
                    break;

                case ModernPopupKind.DailyCheckIn:
                    if (!isReopeningSame) AudioService.Instance.PlaySfx("daily_win_checkin_appear");
                    BuildDailyCheckInCalendar(home);
                    break;

                case ModernPopupKind.StoryAlbum:
                    BuildStoryAlbumGallery(home, currentTheme, fullJuice);
                    break;
                case ModernPopupKind.SceneComplete:
                    BuildSceneComplete(home);
                    break;

                case ModernPopupKind.PropUnlock:
                    AudioService.Instance.PlaySfx("prop_reward_arrive");
                    _modalTitle.text = GodotLocalization.Tr("SPECIAL_CHALLENGE_REWARD_TITLE", "Reward Unlock!");
                    _modalBody.text = GodotLocalization.Tr("JUICE_UNLOCK_HINT_DESC", "You unlocked a new booster!");
                    AddModalButton(GodotLocalization.Tr("COMMON_GOT_IT", "Got it"), "green", () => OnClosePopup?.Invoke());
                    break;

                default:
                    _modalTitle.text = kind.ToString();
                    _modalBody.text = "";
                    AddModalButton(GodotLocalization.Tr("DAILY_CHECKIN_OK", "OK"), "green", () => OnClosePopup?.Invoke());
                    break;
            }

            ApplySafeAreaFit(true);
            RefreshNativeAdSlot(kind);
            if (!isReopeningSame)
                _animRoutine = StartCoroutine(AppearModalRoutine());
        }

        private System.Collections.IEnumerator AppearModalRoutine()
        {
            yield return UiMotion.AppearPopup(_modalCard, _scrimGroup);
            if (_modalCard != null) _modalCard.localScale = Vector3.one * _cardFitScale;
            _animRoutine = null;
        }

        private void ApplySafeAreaFit(bool force = false)
        {
            if (_scrimRoot == null || _modalCard == null) return;
            Vector2 curScreen = new Vector2(Screen.width, Screen.height);
            Rect curSafe = Screen.safeArea;
            if (!force && curScreen == _lastScreenSize && curSafe == _lastSafeArea) return;
            _lastScreenSize = curScreen;
            _lastSafeArea = curSafe;

            Vector2 sz = _modalCard.sizeDelta;
            bool insetHeader = _activeKind == ModernPopupKind.ConfirmRestart || _activeKind == ModernPopupKind.KeepStreak;
            Vector2 bounds = insetHeader ? sz : sz + new Vector2(40f, 130f);
            float fit = UiViewportMetrics.ComputeSafeFitScale(_scrimRoot, bounds.x, bounds.y,
                insetHeader ? .96f : .94f, out Vector2 offset);
            _cardFitScale = fit;
            _modalCard.anchoredPosition = offset;
            if (_nativeAdSlot != null)
            {
                UiViewportMetrics.GetSafeInsets(_scrimRoot, out _, out float height, out _, out float bottom, out _, out _);
                var ad = (RectTransform)_nativeAdSlot.transform;
                ad.anchoredPosition = new Vector2(0f, Mathf.Max(-805f, bottom + ad.rect.height * 0.5f - height * 0.5f));
            }
            if (_animRoutine == null)
                _modalCard.localScale = Vector3.one * _cardFitScale;
        }

        private const string SettingsArt = "ApkAssets/Sprites/";
        private const float SettingsButtonWidth = 612f * 0.9f;
        private const float SettingsButtonHeight = 148f;
        private const float SettingsButtonGap = 12f;
        private static Sprite _dialogFrame;

        private static void SetDialogFrame(Image image, float scale)
        {
            if (!_dialogFrame)
            {
                var tex = Resources.Load<Texture2D>(SettingsArt + "common_dialog_bg");
                if (tex == null) return;
                _dialogFrame = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height),
                    new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(128, 164, 128, 232));
            }
            image.sprite = _dialogFrame;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = scale;
            image.color = Color.white;
        }

        private const string RateUsKey = "FruitStreak.RateUs.Shown";
        private const string RateUsUrl = "https://play.google.com/store/apps/details?id=com.chp.fruitstreak";
        internal static bool RateUsShown => PlayerPrefs.GetInt(RateUsKey, 0) == 1;

        internal void DismissRateUs()
        {
            if (_activeKind == ModernPopupKind.RateUs) OnClosePopup?.Invoke();
        }

        private void BuildRateUsPopup()
        {
            bool vi = GodotLocalization.IsVietnamese;
            _modalCard.sizeDelta = new Vector2(800f, 722f);
            GodotThemeCatalog.ApplySprite(_modalCardImg,
                GodotThemeCatalog.LoadResourceSprite("RateUs/rate_us_letter_bg"), Color.white, true);
            _bannerClothImg.gameObject.SetActive(false);
            _modalBody.text = "";
            _closeBtnImg.rectTransform.anchoredPosition = new Vector2(335f, 295f);
            GodotThemeCatalog.ApplySprite(_closeBtnImg,
                GodotThemeCatalog.LoadResourceSprite(SettingsArt + "common_btn_close_red"), Color.white, true);
            _contentRoot.anchoredPosition = Vector2.zero;
            _contentRoot.sizeDelta = _modalCard.sizeDelta;
            var ink = new Color32(41, 62, 89, 255);
            CreateTmp("RateTitle", _contentRoot, new Vector2(0f, 262f), new Vector2(550f, 95f),
                vi ? "Đánh giá game" : "Rate Us", 58f, ink, false);
            var note = CreateTmp("RateNote", _contentRoot, new Vector2(0f, 153f), new Vector2(680f, 112f),
                vi ? "Bạn thấy Fruit Streak thế nào?" : "How do you like Fruit Streak?", 32f, ink, false);
            note.enableAutoSizing = true;
            note.fontSizeMin = 24f;
            note.fontSizeMax = 32f;

            var front = new GameObject("Envelope", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            front.rectTransform.SetParent(_contentRoot, false);
            front.rectTransform.sizeDelta = new Vector2(920f, 460f);
            front.rectTransform.anchoredPosition = new Vector2(0f, -163f);
            front.sprite = GodotThemeCatalog.LoadResourceSprite("RateUs/rate_us_envelope_front");
            front.raycastTarget = false;

            var off = GodotThemeCatalog.LoadResourceSprite("RateUs/rate_us_star_off");
            var on = GodotThemeCatalog.LoadResourceSprite("RateUs/rate_us_star_on");
            var stars = new Image[5];
            for (int i = 0; i < stars.Length; i++)
            {
                int index = i;
                var star = new GameObject("Star" + (i + 1), typeof(RectTransform), typeof(Image),
                    typeof(Button), typeof(CommonButtonMotion)).GetComponent<Image>();
                stars[i] = star;
                star.rectTransform.SetParent(_contentRoot, false);
                star.rectTransform.anchoredPosition = new Vector2((i - 2) * 132f, 24f);
                star.rectTransform.sizeDelta = Vector2.one * 128f;
                star.preserveAspect = true;
                star.sprite = on;
                var button = star.GetComponent<Button>();
                button.targetGraphic = star;
                button.onClick.AddListener(() =>
                {
                    for (int j = 0; j < stars.Length; j++)
                        stars[j].sprite = j <= index ? on : off;
                    note.text = vi ? "Chọn lại số sao trên Google Play\nđể gửi đánh giá của bạn."
                                   : "Select your stars again on Google Play\nto submit your review.";
                });
            }
            _buttonsRoot.anchoredPosition = new Vector2(0f, -234f);
            _buttonsRoot.sizeDelta = new Vector2(566f, 136f);
            var layout = _buttonsRoot.GetComponent<VerticalLayoutGroup>();
            layout.childControlHeight = true;
            layout.childForceExpandHeight = false;
            AddPlayAction(vi ? "Mở Google Play" : "Open Google Play", Tone.Green, () =>
            {
                DismissRateUs();
                Application.OpenURL(RateUsUrl);
            }, 136f, 46f);
            PlayerPrefs.SetInt(RateUsKey, 1);
            PlayerPrefs.Save();
        }

        private void BuildSettingsPopup(HomeSnapshot home, BoardViewSnapshot board, BoardVisualTheme currentTheme, bool fullJuice)
        {
            bool showRating = RateUsShown;
            float cardH = _showingLanguagePicker || showRating ? 1080f : 920f;
            float topOffset = (cardH - 1080f) * 0.5f;
            _modalCard.sizeDelta = new Vector2(820f, cardH);
            SetDialogFrame(_modalCardImg, 1.25f);

            // The title sits inside the blue header built into the card.
            _bannerClothImg.enabled = false;
            _bannerClothImg.material = null;
            _bannerClothImg.rectTransform.anchoredPosition = new Vector2(0f, 452f + topOffset);
            _bannerClothImg.rectTransform.sizeDelta = new Vector2(560f, 120f);
            _modalTitle.rectTransform.anchoredPosition = Vector2.zero;
            _modalTitle.rectTransform.sizeDelta = new Vector2(552f, 108f);
            _modalTitle.text = _showingLanguagePicker
                ? GodotLocalization.LanguageLabel
                : GodotLocalization.Tr("SETTINGS", "Settings");
            _modalTitle.enableAutoSizing = true;
            _modalTitle.fontSizeMin = 32f;
            _modalTitle.fontSizeMax = 66f;
            _closeBtnImg.rectTransform.anchoredPosition = new Vector2(314f, 452f + topOffset);
            _closeBtnImg.rectTransform.sizeDelta = new Vector2(108f, 108f);
            GodotThemeCatalog.ApplySprite(_closeBtnImg,
                GodotThemeCatalog.LoadResourceSprite(SettingsArt + "common_btn_close_red"), Color.white, true);

            var layout = _buttonsRoot.GetComponent<VerticalLayoutGroup>();
            layout.spacing = SettingsButtonGap;
            layout.childControlHeight = true;
            layout.childForceExpandHeight = false;
            layout.childAlignment = TextAnchor.MiddleCenter;
            if (_showingLanguagePicker)
            {
                BuildSettingsLanguagePicker(home, board, currentTheme, fullJuice);
                return;
            }

            _modalBody.text = $"v{Application.version}";
            _modalBody.fontSize = 24f;
            _modalBody.color = new Color32(119, 132, 143, 255);
            _modalBody.rectTransform.anchoredPosition = new Vector2(0f, -464f - topOffset);
            _modalBody.rectTransform.sizeDelta = new Vector2(680f, 68f);

            _contentRoot.anchoredPosition = new Vector2(0f, 232f + topOffset);
            _contentRoot.sizeDelta = new Vector2(720f, 180f);
            AddSettingsToggle(-236f, GodotLocalization.Tr("SETTINGS_MUSIC", "Music"),
                () => AudioService.Instance.MusicEnabled, value => OnToggleMusic?.Invoke(value),
                "FruitSwipeArt/Sprites/UI/ic_music");
            AddSettingsToggle(0f, GodotLocalization.Tr("SETTINGS_SOUND", "Sound"),
                () => AudioService.Instance.SfxEnabled, value => OnToggleSfx?.Invoke(value),
                SettingsArt + "ic_sounds_on", SettingsArt + "ic_sounds_off");
            AddSettingsToggle(236f, GodotLocalization.Tr("SETTINGS_VIBRATION", "Vibrate"),
                () => HapticService.Instance.Enabled, value => OnToggleHaptics?.Invoke(value),
                SettingsArt + "ic_vibration_on", SettingsArt + "ic_vibration_off");

            _buttonsRoot.anchoredPosition = new Vector2(0f, -182f);
            int rows = showRating ? 3 : 2;
            _buttonsRoot.sizeDelta = new Vector2(SettingsButtonWidth, SettingsButtonHeight * rows + SettingsButtonGap * (rows - 1));

            string language = $"{GodotLocalization.LanguageLabel}: {GodotLocalization.CurrentLocaleInfo.NativeName}";
            AddSettingsActionBtn(language, Tone.Blue, () =>
            {
                _showingLanguagePicker = true;
                Show(ModernPopupKind.Settings, home, board, currentTheme, fullJuice);
            });

            if (showRating)
                AddSettingsActionBtn(GodotLocalization.IsVietnamese ? "Đánh giá game" : "Rate Us",
                    Tone.Gold, () => Application.OpenURL(RateUsUrl));
            AddSettingsActionBtn(GodotLocalization.Tr("DAILY_CHECKIN_OK", "OK").ToUpperInvariant(),
                Tone.Green, () => OnClosePopup?.Invoke());
        }

        private void AddSettingsToggle(float x, string label, Func<bool> read, Action<bool> change,
            string onIcon, string offIcon = null)
        {
            var go = new GameObject("SettingsToggle_" + label, typeof(RectTransform), typeof(Image),
                typeof(Button), typeof(CommonButtonMotion));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(_contentRoot, false);
            rt.anchoredPosition = new Vector2(x, 0f);
            rt.sizeDelta = new Vector2(176f, 184f);
            var background = go.GetComponent<Image>();

            var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            icon.rectTransform.SetParent(rt, false);
            icon.rectTransform.sizeDelta = new Vector2(92f, 92f);
            icon.rectTransform.anchoredPosition = new Vector2(0f, 2f);
            icon.raycastTarget = false;
            void RefreshToggle()
            {
                bool isOn = read();
                var circle = isOn ? "common_btn_cricle_green" : "common_btn_cricle_grey";
                GodotThemeCatalog.ApplySprite(background,
                    GodotThemeCatalog.LoadResourceSprite(SettingsArt + circle), Color.white, true);
                GodotThemeCatalog.ApplySprite(icon,
                    GodotThemeCatalog.LoadResourceSprite(isOn ? onIcon : offIcon ?? onIcon), Color.white, true);
            }

            RefreshToggle();
            go.GetComponent<Button>().onClick.AddListener(() =>
            {
                change(!read());
                RefreshToggle();
            });

            var caption = CreateTmp("Label", rt, new Vector2(0f, -119f), new Vector2(222f, 64f),
                label, 36f, new Color32(100, 79, 73, 255), false);
            caption.textWrappingMode = TextWrappingModes.NoWrap;
            caption.enableAutoSizing = true;
            caption.fontSizeMin = 20f;
            caption.fontSizeMax = 36f;
        }

        private void AddSettingsActionBtn(string label, Tone tone, Action onClick)
        {
            AddPlayAction(label, tone, onClick, SettingsButtonHeight, 48f);
        }

        private void BuildSettingsLanguagePicker(HomeSnapshot home, BoardViewSnapshot board, BoardVisualTheme currentTheme, bool fullJuice)
        {
            var locales = GodotLocalization.SelectableLocales;
            _modalBody.text = $"{GodotLocalization.LanguageLabel} ({locales.Length})";
            _modalBody.fontSize = 30f;
            _modalBody.fontStyle = FontStyles.Bold;
            _modalBody.color = new Color32(100, 79, 73, 255);
            _modalBody.rectTransform.anchoredPosition = new Vector2(0f, 310f);
            _modalBody.rectTransform.sizeDelta = new Vector2(680f, 48f);

            _contentRoot.anchoredPosition = new Vector2(0f, 4f);
            _contentRoot.sizeDelta = new Vector2(704f, 516f);

            var scrollGo = new GameObject("LanguageScroll", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            scrollGo.transform.SetParent(_contentRoot, false);
            var srt = scrollGo.GetComponent<RectTransform>();
            srt.anchorMin = Vector2.zero;
            srt.anchorMax = Vector2.one;
            srt.offsetMin = Vector2.zero;
            srt.offsetMax = Vector2.zero;
            scrollGo.GetComponent<Image>().color = new Color32(237, 249, 255, 255);

            var gridGo = new GameObject("LangGrid", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
            gridGo.transform.SetParent(scrollGo.transform, false);
            var grt = gridGo.GetComponent<RectTransform>();
            grt.anchorMin = new Vector2(0f, 1f);
            grt.anchorMax = new Vector2(1f, 1f);
            grt.pivot = new Vector2(0.5f, 1f);
            grt.sizeDelta = new Vector2(0f, 516f);

            var glg = gridGo.GetComponent<GridLayoutGroup>();
            glg.cellSize = new Vector2(328f, 76f);
            glg.spacing = new Vector2(14f, 12f);
            glg.padding = new RectOffset(16, 16, 14, 14);
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 2;
            gridGo.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var sr = scrollGo.GetComponent<ScrollRect>();
            sr.content = grt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.scrollSensitivity = 42f;

            string activeCode = GodotLocalization.CurrentLocale;
            for (int i = 0; i < locales.Length; i++)
            {
                var info = locales[i];
                bool selected = string.Equals(info.Code, activeCode, StringComparison.OrdinalIgnoreCase);

                var itemGo = new GameObject("Lang_" + info.Code, typeof(RectTransform), typeof(Image), typeof(Button), typeof(CommonButtonMotion));
                itemGo.transform.SetParent(gridGo.transform, false);
                var bg = itemGo.GetComponent<Image>();
                PlayButtonStyle.Apply(bg, selected ? Tone.Green : Tone.Blue, glg.cellSize.y);

                string codeToSet = info.Code;
                itemGo.GetComponent<Button>().onClick.AddListener(() =>
                {
                    AudioService.Instance.PlaySfx("button");
                    GodotLocalization.SetLocale(codeToSet);
                    _showingLanguagePicker = false;
                    OnLanguageChanged?.Invoke(codeToSet);
                    Show(ModernPopupKind.Settings, home, board, currentTheme, fullJuice);
                });

                var txt = CreateTmp("Name", itemGo.transform, new Vector2(selected ? 12f : 0f, 4f), new Vector2(selected ? 252f : 292f, 54f), info.NativeName, 25, Color.white, true);
                txt.enableAutoSizing = true;
                txt.fontSizeMin = 16f;
                txt.fontSizeMax = 25f;

                if (selected)
                {
                    var tickSp = GodotThemeCatalog.GetThemeUiSprite(_theme, "daily_first_win_checkin_day_check", "FruitSwipeArt/Sprites/UI/mark_tick");
                    if (tickSp != null)
                    {
                        var tkGo = new GameObject("SelectedTick", typeof(RectTransform), typeof(Image));
                        tkGo.transform.SetParent(itemGo.transform, false);
                        var tkRt = tkGo.GetComponent<RectTransform>();
                        tkRt.anchoredPosition = new Vector2(-128f, 3f);
                        tkRt.sizeDelta = new Vector2(30f, 30f);
                        var tkImg = tkGo.GetComponent<Image>();
                        tkImg.sprite = tickSp;
                        tkImg.preserveAspect = true;
                        tkImg.color = Color.white;
                        tkImg.raycastTarget = false;
                    }
                }
            }

            // Back / OK button centered cleanly beneath the language grid
            _buttonsRoot.anchoredPosition = new Vector2(0f, -370f);
            _buttonsRoot.sizeDelta = new Vector2(380f, SettingsButtonHeight);
            AddSettingsActionBtn(GodotLocalization.Tr("DAILY_CHECKIN_OK", "OK").ToUpperInvariant(), Tone.Green, () =>
            {
                AudioService.Instance.PlaySfx("button");
                _showingLanguagePicker = false;
                Show(ModernPopupKind.Settings, home, board, currentTheme, fullJuice);
            });
        }

        private void BuildRestartPopup(int streak)
        {
            bool keep = _activeKind == ModernPopupKind.KeepStreak && streak > 0
                && GodotAdManager.Instance.CheckRewardAvailable(GodotAdManager.PosKeepStreak, true);
            bool vi = GodotLocalization.IsVietnamese;
            const float buttonWidth = 754f, buttonHeight = 202f, gap = 6f;
            float stackHeight = (keep ? 3 : 2) * (buttonHeight + gap) - gap;
            float height = 700f + stackHeight;
            float top = height * .5f;

            // The title, warning and actions share a single card, including its header.
            _modalCard.sizeDelta = new Vector2(1040f, height);
            SetDialogFrame(_modalCardImg, 1f);
            _modalCardImg.material = PlayButtonStyle.Surface(Tone.Header);
            _bannerClothImg.enabled = false;
            _bannerClothImg.material = null;
            _bannerClothImg.rectTransform.anchoredPosition = new Vector2(0f, top - 111f);
            _modalTitle.rectTransform.anchoredPosition = Vector2.zero;
            _modalTitle.rectTransform.sizeDelta = new Vector2(638f, 138f);
            _modalTitle.enableAutoSizing = true;
            _modalTitle.fontSizeMin = 31f;
            _modalTitle.fontSizeMax = 66f;
            _modalTitle.text = vi ? "Đặt lại màn chơi" : UiText.RestartConfirmTitle;
            _closeBtnImg.rectTransform.anchoredPosition = new Vector2(383f, top - 111f);
            _closeBtnImg.rectTransform.sizeDelta = Vector2.one * 122f;
            GodotThemeCatalog.ApplySprite(_closeBtnImg,
                GodotThemeCatalog.LoadResourceSprite(UiText.RestartArt + "close"), Color.white, true);

            _modalBody.rectTransform.anchoredPosition = new Vector2(0f, top - 379f);
            _modalBody.rectTransform.sizeDelta = new Vector2(828f, 272f);
            _modalBody.color = new Color32(35, 46, 59, 255);
            _modalBody.enableAutoSizing = true;
            _modalBody.fontSizeMin = 28f;
            _modalBody.fontSizeMax = 53f;
            string warning = vi && streak > 0
                ? $"Bạn đang có chuỗi {streak} trận thắng. Chơi lại sẽ làm mất chuỗi!"
                : UiText.RestartWarning(streak);
            _modalBody.text = streak > 0
                ? warning.Replace(streak.ToString(), $"<color=#823815>{streak}</color>")
                : warning;

            // Anchor from the bottom so the last button always clears the card's curved edge.
            _buttonsRoot.sizeDelta = new Vector2(buttonWidth, stackHeight);
            _buttonsRoot.anchoredPosition = new Vector2(0f, -top + 120f + stackHeight * .5f);
            var layout = _buttonsRoot.GetComponent<VerticalLayoutGroup>();
            layout.spacing = gap;
            layout.childControlHeight = true;
            layout.childForceExpandHeight = false;
            if (keep)
            {
                string keepLabel = vi ? "Giữ chuỗi & Chơi lại"
                    : GodotLocalization.Tr("JUICE_KEEP_STREAK_DIALOG_KEEP", "Keep Streak");
                AddPlayAction(keepLabel, Tone.Green, () => OnKeepStreakRestart?.Invoke(), buttonHeight, 61f, true);
            }
            AddPlayAction(vi ? "Khởi động lại" : UiText.Restart, Tone.Coral,
                () => OnConfirmRestart?.Invoke(), buttonHeight, 86f);
            AddPlayAction(vi ? "Hủy" : UiText.Cancel, Tone.Pink,
                () => OnClosePopup?.Invoke(), buttonHeight, 86f);
        }

        private void AddPlayAction(string label, Tone tone, Action onClick, float height, float fontSize, bool video = false)
        {
            var go = new GameObject("Btn_" + label, typeof(RectTransform), typeof(Image), typeof(Button),
                typeof(CommonButtonMotion), typeof(LayoutElement));
            go.transform.SetParent(_buttonsRoot, false);
            var image = go.GetComponent<Image>();
            image.rectTransform.sizeDelta = new Vector2(_buttonsRoot.sizeDelta.x, height);
            PlayButtonStyle.Apply(image, tone, height);
            var layout = go.GetComponent<LayoutElement>();
            layout.minHeight = layout.preferredHeight = height;
            var button = go.GetComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => onClick?.Invoke());

            float iconSpace = video ? height * .55f : 0f;
            if (video)
            {
                var icon = new GameObject("Video", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                icon.rectTransform.SetParent(go.transform, false);
                icon.rectTransform.sizeDelta = Vector2.one * (height * .42f);
                icon.rectTransform.anchoredPosition = new Vector2(-_buttonsRoot.sizeDelta.x * .5f + height * .6f, height * .04f);
                icon.sprite = GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/UI/Shop/shop_video_icon");
                icon.preserveAspect = true;
                icon.raycastTarget = false;
            }
            var text = CreateTmp("Text", go.transform, new Vector2(iconSpace * .5f, height * .04f),
                new Vector2(_buttonsRoot.sizeDelta.x - height * .74f - iconSpace, height * .74f),
                label, fontSize, Color.white, false);
            PlayButtonStyle.StyleLabel(text, tone);
            text.enableAutoSizing = true;
            text.fontSizeMin = Mathf.Min(24f, fontSize * .55f);
            text.fontSizeMax = fontSize;
        }

        private void BuildSpecialChallengeContent(HomeSnapshot home)
        {
            AudioService.Instance.PlaySfx("special_challenge_chest_open");
            _modalTitle.text = GodotLocalization.Tr("SPECIAL_CHALLENGE_BUTTON", "Special Level").ToUpperInvariant();

            int completed = home != null ? home.SpecialCompleted : 0;
            bool canClaim = home != null && home.SpecialCanClaimReward;
            string prizeSummary = home != null && !string.IsNullOrEmpty(home.SpecialPrizeSummary)
                ? home.SpecialPrizeSummary
                : "+300 Coins + Boosters";

            _modalBody.text = canClaim
                ? $"{GodotLocalization.Tr("SPECIAL_CHALLENGE_REWARD_TITLE", "Reward Unlock!")} {prizeSummary}"
                : $"{GodotLocalization.Tr("SPECIAL_CHALLENGE_TITLE", "Special")} ({completed})  |  {prizeSummary}";

            // Godot special_challenge_reward_dialog.gd: "Appear" once on track 0, then flags_idle (track 1) + halo_idle (track 2)!
            var chestSpine = GodotSpineHelper.SpawnUI("Box_kk_merged", _spineMount, new Vector2(0f, -35f), 0.56f, "Appear", false);
            CoinSource = chestSpine != null ? chestSpine.rectTransform : _spineMount;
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
                bool adReady = GodotAdManager.Instance.CheckRewardAvailable(GodotAdManager.PosSpecialChallenge, true);
                if (adReady)
                {
                    _buttonsRoot.sizeDelta = new Vector2(720f, 298f);
                    _buttonsRoot.anchoredPosition = new Vector2(0f, -352f);
                    AddModalButton($"[AD] x2 {GodotLocalization.Tr("SPECIAL_CHALLENGE_CLAIM", "Claim")}", "green", () => OnClaimSpecialDouble?.Invoke());
                }
                AddModalButton(GodotLocalization.Tr("SPECIAL_CHALLENGE_CLAIM", "Claim"), "orange", () => OnClaimSpecial?.Invoke());
            }
            else
            {
                AddModalButton(GodotLocalization.Tr("SPECIAL_CHALLENGE_BUTTON", "Special Level"), "green", () => OnPlaySpecialChallenge?.Invoke());
            }
            AddModalButton(GodotLocalization.Tr("COMMON_CANCEL", "Cancel"), "blue", () => OnClosePopup?.Invoke());
        }

        private void BuildDailyCheckInCalendar(HomeSnapshot home)
        {
            _modalTitle.text = GodotLocalization.Tr("DAILY_CHECKIN_STREAK_TITLE", "Daily Streak").ToUpperInvariant();
            int day = home != null ? Mathf.Clamp(home.DailyDay, 0, 6) : 0;
            bool canClaim = home != null && home.HasDailyCheckInReady;
            int marked = (!canClaim && day == 0) ? 7 : day;

            _modalBody.text = GodotLocalization.Tr($"DAILY_CHECKIN_DAY_{day + 1}_HINT",
                GodotLocalization.TrFmt("DAILY_CHECKIN_DAY_LABEL", day + 1));

            var coinSp = GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/UI/FruitHome/game_coin_icon")
                ?? GodotThemeCatalog.GetThemeUiSprite(_theme, "game_coin_icon", "FruitSwipeArt/Sprites/UI/coin");
            var ropeSp = GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/UI/PlayHud/play_btn_rope")
                ?? GodotThemeCatalog.GetThemeUiSprite(_theme, "prop_btn_rope", "FruitSwipeArt/Sprites/UI/booster_rope");
            var checkSp = GodotThemeCatalog.GetThemeUiSprite(_theme, "daily_first_win_checkin_day_check", "FruitSwipeArt/Sprites/UI/mark_tick");
            var tileSp = GodotThemeCatalog.GetGodotSprite("daily_first_win_checkin_day_idle", "common_dialog_card_bg_blue_9");

            // 7-day layout: Row 0 (Days 1-3), Row 1 (Days 4-6), Row 2 (Wide Day 7 Grand Prize)
            for (int i = 0; i < 7; i++)
            {
                bool isToday = (i == day && canClaim);
                bool isClaimed = i < marked;
                int prizeCoins = RewardEconomy.Prize(i);
                string rewardLabel = i == 4 ? "x1 " + GodotLocalization.Tr("JUICE_UNLOCK_ROPE_TITLE", "ROPE") : $"+{prizeCoins}";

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
                    GodotLocalization.TrFmt("DAILY_CHECKIN_DAY_LABEL", i + 1), i == 6 ? 34 : 26, isClaimed ? new Color(0.14f, 0.48f, 0.22f, 1f) : new Color(0.32f, 0.20f, 0.08f, 1f), false);

                var icGo = new GameObject("RewardIcon", typeof(RectTransform), typeof(Image));
                icGo.transform.SetParent(trt, false);
                var icRt = icGo.GetComponent<RectTransform>();
                if (isToday) CoinSource = icRt;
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
                AddModalButton(GodotLocalization.Tr("SPECIAL_CHALLENGE_CLAIM", "Claim"), "green", () =>
                {
                    AudioService.Instance.PlaySfx("daily_first_win_stamp");
                    HapticService.Instance.Trigger(HapticEvent.DailyFirstWinStamp);
                    var confSp = GodotSpineHelper.SpawnUI("celebration_confetti_only", _scrimRoot, new Vector2(0f, 120f), 0.85f, "celebrate_power", false);
                    if (confSp != null) Destroy(confSp.gameObject, 2.2f);
                    OnClaimDailyCheckIn?.Invoke();
                });
            }
            else
            {
                AddModalButton(GodotLocalization.Tr("DAILY_CHECKIN_OK", "OK"), "blue", () => OnClosePopup?.Invoke());
            }
        }

        private static Sprite _scenePanel;

        private void BuildSceneFrame(string title)
        {
            const string ui = "FruitSwipeArt/Sprites/UI/";
            // Keep the rounded edges intact as the panel grows vertically.
            if (_scenePanel == null)
            {
                var tex = GodotThemeCatalog.LoadResourceTexture(ui + "popup_card_cream_lime");
                if (tex != null)
                    _scenePanel = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height),
                        Vector2.one * .5f, 100f, 0, SpriteMeshType.FullRect, Vector4.one * 64f);
            }
            _modalCard.sizeDelta = new Vector2(940f, 1060f);
            GodotThemeCatalog.ApplySprite(_modalCardImg, _scenePanel, new Color32(255, 243, 213, 255));
            _modalCardImg.type = Image.Type.Sliced;
            _modalCardImg.pixelsPerUnitMultiplier = .48f;

            _bannerClothImg.material = null;
            GodotThemeCatalog.ApplySprite(_bannerClothImg,
                GodotThemeCatalog.LoadResourceSprite(ui + "NoMove/nomove_ribbon"), Color.red, true);
            _bannerClothImg.rectTransform.anchoredPosition = new Vector2(0f, 474f);
            _bannerClothImg.rectTransform.sizeDelta = new Vector2(780f, 264f);
            _modalTitle.rectTransform.anchoredPosition = new Vector2(0f, 38f);
            _modalTitle.rectTransform.sizeDelta = new Vector2(490f, 96f);
            _modalTitle.text = title;
            _modalTitle.enableAutoSizing = true;
            _modalTitle.fontSizeMin = 28f;
            _modalTitle.fontSizeMax = 48f;
            _titleCurve.archRadius = 1550f;
            _titleCurve.enabled = true;
            GodotThemeCatalog.ApplySprite(_closeBtnImg,
                GodotThemeCatalog.LoadResourceSprite(ui + "NoMove/nomove_close"), Color.red, true);
            _closeBtnImg.rectTransform.anchoredPosition = new Vector2(410f, 473f);
            _closeBtnImg.rectTransform.sizeDelta = new Vector2(124f, 124f);
            _modalBody.rectTransform.anchoredPosition = new Vector2(0f, 329f);
            _modalBody.enableAutoSizing = false;
            _modalBody.fontSize = 36f;
            _contentRoot.anchoredPosition = Vector2.zero;
            _buttonsRoot.anchoredPosition = new Vector2(0f, -354f);
            _buttonsRoot.sizeDelta = new Vector2(620f, 200f);
        }

        private void BuildSceneComplete(HomeSnapshot home)
        {
            BuildSceneFrame(GodotLocalization.IsVietnamese ? "HOÀN THÀNH!" : "SCENE COMPLETE!");
            int scene = home.ChapterIndex;
            ShowScenePainting(scene, home.RevealedHexCount, home.TotalHexCount, true);
            ShowSceneRewards();
            AddAlbumBlueButton("Claim", () => OnClaimSceneGift?.Invoke(scene), true);
        }

        private void BuildStoryAlbumGallery(HomeSnapshot home, BoardVisualTheme currentTheme, bool fullJuice)
        {
            BuildSceneFrame(GodotLocalization.Tr("RANK_TITLE_ELEMENT_PHOTO", "Colorful Pictures").ToUpperInvariant());
            var lockSp = GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/UI/Popups/album_lock")
                ?? GodotThemeCatalog.GetGodotSprite("common_rank_home_ranks_lock_icon", "prop_btn_locked");
            _buttonsRoot.anchoredPosition = new Vector2(0f, -365f);
            _buttonsRoot.sizeDelta = new Vector2(422f, 126f);
            _modalBody.rectTransform.anchoredPosition = new Vector2(0f, 311f);
            _modalBody.rectTransform.sizeDelta = new Vector2(774f, 68f);
            _modalBody.fontSize = 28f;
            _modalBody.enableAutoSizing = true;
            _modalBody.fontSizeMin = 19f;
            _modalBody.fontSizeMax = 28f;
            _modalBody.color = new Color32(91, 43, 14, 255);
            _contentRoot.sizeDelta = new Vector2(782f, 528f);
            ShowSceneFruit();
            var chapters = home?.Chapters;
            if (_previewChapterIndex >= 0 && chapters != null && _previewChapterIndex < chapters.Count)
            {
                var ch = chapters[_previewChapterIndex];
                ShowScenePainting(ch.Index, ch.UnlockedPieces, ch.TotalPieces, false);

                AddAlbumBlueButton(GodotLocalization.Tr("DAILY_CHECKIN_OK", "OK"), () =>
                {
                    _previewChapterIndex = -1;
                    Show(ModernPopupKind.StoryAlbum, home, null, currentTheme, fullJuice);
                });
                return;
            }

            _modalBody.text = GodotLocalization.IsVietnamese
                ? $"Mở quà mỗi tranh để nhận {RewardEconomy.WorldBonus} vàng và 3 trợ giúp!"
                : $"Open each gift for {RewardEconomy.WorldBonus} Gold and 3 boosters!";

            // Transparent ScrollRect directly over the clean cream card interior (ZERO box border!)
            var scrollGo = new GameObject("AlbumScroll", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            scrollGo.transform.SetParent(_contentRoot, false);
            var srt = scrollGo.GetComponent<RectTransform>();
            srt.anchorMin = Vector2.zero;
            srt.anchorMax = Vector2.one;
            srt.offsetMin = Vector2.zero;
            srt.offsetMax = Vector2.zero;
            scrollGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f);

            var gridGo = new GameObject("Grid", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
            gridGo.transform.SetParent(scrollGo.transform, false);
            var grt = gridGo.GetComponent<RectTransform>();
            grt.anchorMin = new Vector2(0f, 1f);
            grt.anchorMax = new Vector2(1f, 1f);
            grt.pivot = new Vector2(0.5f, 1f);
            grt.sizeDelta = new Vector2(0f, 520f);

            var glg = gridGo.GetComponent<GridLayoutGroup>();
            glg.cellSize = new Vector2(372f, 244f);
            glg.spacing = new Vector2(22f, 22f);
            glg.padding = new RectOffset(8, 8, 7, 11);
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 2;
            gridGo.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var sr = scrollGo.GetComponent<ScrollRect>();
            sr.content = grt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.scrollSensitivity = 36f;

            sr.movementType = ScrollRect.MovementType.Clamped;

            if (chapters != null)
            {
                for (int i = 0; i < chapters.Count; i++)
                {
                    var ch = chapters[i];
                    int chIdx = i;
                    var itemGo = new GameObject($"Chapter_{i + 1}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(CommonButtonMotion));
                    itemGo.transform.SetParent(gridGo.transform, false);
                    var itemImg = itemGo.GetComponent<Image>();
                    itemImg.color = ch.IsUnlocked ? new Color32(255, 198, 66, 255) : new Color32(231, 184, 112, 255);
                    var shadow = itemGo.AddComponent<Shadow>();
                    shadow.effectDistance = new Vector2(0, -5);
                    shadow.effectColor = new Color32(104, 60, 21, 70);
                    var irt = itemImg.rectTransform;
                    var thumbGo = new GameObject("Thumb", typeof(RectTransform), typeof(RawImage));
                    thumbGo.transform.SetParent(irt, false);
                    var thRt = thumbGo.GetComponent<RectTransform>();
                    thRt.anchoredPosition = new Vector2(0f, 24f);
                    thRt.sizeDelta = new Vector2(358f, 182f);
                    var thImg = thumbGo.GetComponent<RawImage>();
                    ModernHomeView.SetScenePainting(thImg, ch.Index, _theme, thRt.rect.width / thRt.rect.height);

                    if (!ch.IsUnlocked)
                    {
                        thImg.color = new Color(.56f, .56f, .60f, 1f);
                        var lkGo = new GameObject("Lock", typeof(RectTransform), typeof(Image));
                        lkGo.transform.SetParent(thRt, false);
                        var lkRt = lkGo.GetComponent<RectTransform>();
                        lkRt.anchoredPosition = new Vector2(0f, 2f);
                        lkRt.sizeDelta = new Vector2(58f, 64f);
                        var lkImg = lkGo.GetComponent<Image>();
                        lkImg.raycastTarget = false;
                        GodotThemeCatalog.ApplySprite(lkImg, lockSp, Color.white, true);
                    }

                    string caption = $"{GodotLocalization.TrFmt("OUTER_LOOP_SCENE", ch.Index + 1)} ({ch.UnlockedPieces}/{ch.TotalPieces})";
                    var cap = CreateTmp("Caption", irt, new Vector2(0f, -94f), new Vector2(350f, 50f), caption, 28,
                        new Color32(88, 43, 12, 255), false);
                    cap.enableAutoSizing = true;
                    cap.fontSizeMin = 16f;
                    cap.fontSizeMax = 28f;

                    var btn = itemGo.GetComponent<Button>();
                    btn.transition = Selectable.Transition.None;
                    btn.interactable = ch.IsUnlocked;
                    btn.onClick.AddListener(() =>
                    {
                        _albumScrollPosition = sr.verticalNormalizedPosition;
                        _previewChapterIndex = chIdx;
                        Show(ModernPopupKind.StoryAlbum, home, null, currentTheme, fullJuice);
                    });
                }
            }

            if (_albumScrollPosition < 1f)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(grt);
                sr.verticalNormalizedPosition = _albumScrollPosition;
            }
            AddAlbumBlueButton(GodotLocalization.Tr("DAILY_CHECKIN_OK", "OK"), () => OnClosePopup?.Invoke());
        }

        private void ShowScenePainting(int index, int unlocked, int total, bool celebrating)
        {
            _modalBody.text = $"{GodotLocalization.TrFmt("OUTER_LOOP_SCENE", index + 1)}   {unlocked}/{total}";
            _modalBody.color = new Color32(91, 43, 14, 255);
            var frame = new GameObject("FullPaintingFrame", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            frame.transform.SetParent(_contentRoot, false);
            frame.rectTransform.anchoredPosition = new Vector2(0f, celebrating ? 108f : 4f);
            frame.rectTransform.sizeDelta = Vector2.one * (celebrating ? 350f : 492f);
            frame.color = new Color32(244, 184, 54, 255);
            frame.raycastTarget = false;

            var painting = new GameObject("FullPainting", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            painting.transform.SetParent(frame.transform, false);
            painting.rectTransform.sizeDelta = Vector2.one * (celebrating ? 334f : 468f);
            ModernHomeView.SetScenePainting(painting, index, _theme);
        }

        private Image SceneIcon(string path, float x, float y, float size)
        {
            var icon = new GameObject(path, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            icon.transform.SetParent(_contentRoot, false);
            icon.rectTransform.sizeDelta = Vector2.one * size;
            icon.rectTransform.anchoredPosition = new Vector2(x, y);
            icon.sprite = GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/" + path);
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            return icon;
        }

        private void ShowSceneFruit()
        {
            SceneIcon("Fruits/fruit_3_green", -417f, -364f, 124f).transform.localRotation = Quaternion.Euler(0, 0, 26f);
            SceneIcon("Fruits/fruit_0_red", -377f, -437f, 142f).transform.localRotation = Quaternion.Euler(0, 0, -16f);
            SceneIcon("Fruits/fruit_5_orange", 412f, -365f, 122f);
            SceneIcon("Fruits/fruit_4_purple", 376f, -431f, 138f);
        }

        private void ShowSceneRewards()
        {
            ShowSceneFruit();
            string[] rewards = { "FruitHome/game_coin_icon", "PlayHud/play_btn_undo",
                "PlayHud/play_btn_hint", "PlayHud/play_btn_rope" };
            for (int i = 0; i < rewards.Length; i++)
            {
                var icon = SceneIcon("UI/" + rewards[i], (i - 1.5f) * 152, -149, 105);
                if (i == 0) CoinSource = icon.rectTransform;
                icon.gameObject.AddComponent<IconEntrance>();
                CreateTmp("Amount", icon.transform, new Vector2(0, -76), new Vector2(148, 48),
                    i == 0 ? $"+{RewardEconomy.WorldBonus}" : "+1", 36, new Color32(91, 43, 14, 255), false);
            }
        }

        private void AddAlbumBlueButton(string label, Action onClick, bool claim = false)
        {
            AddPlayAction(label, Tone.Blue, onClick, claim ? 200f : 126f, claim ? 68f : 54f);
        }

        private void RefreshNativeAdSlot(ModernPopupKind kind)
        {
            if (_nativeAdSlot == null) return;
            bool eligible = kind == ModernPopupKind.DailyCheckIn
                || kind == ModernPopupKind.SpecialChallenge
                || kind == ModernPopupKind.Settings;
            if (eligible && GodotAdManager.Instance.TryGetNativeAd(out var payload))
                _nativeAdSlot.Show(payload);
            else
                _nativeAdSlot.Hide();
        }

        public void Hide()
        {
            _activeKind = ModernPopupKind.None;
            _previewChapterIndex = -1;
            if (_nativeAdSlot != null) _nativeAdSlot.Hide();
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
            ApplySafeAreaFit();
            if (_bannerClothMat != null && _bannerElapsed >= 0f && _bannerElapsed < 0.85f)
            {
                _bannerElapsed += Time.unscaledDeltaTime;
                _bannerClothMat.SetFloat("_Elapsed", _bannerElapsed);
            }
        }

        private void AddModalButton(string label, string style, Action onClick)
        {
            var tone = style == "green" ? Tone.Green : style == "orange" ? Tone.Gold : Tone.Blue;
            AddPlayAction(label, tone, onClick, 90f, 38f);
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
            {
                var child = t.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
        }
    }
}
