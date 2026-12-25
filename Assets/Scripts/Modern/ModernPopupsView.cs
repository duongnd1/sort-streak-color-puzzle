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
        public event Action OnRequestRestart;
        public event Action OnConfirmRestart;
        public event Action OnKeepStreakRestart;
        public event Action OnDeadUndo;
        public event Action OnDeadAddRope;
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
        private CanvasGroup _scrimGroup;
        private RectTransform _modalCard;
        private Image _modalCardImg;
        private Image _closeBtnImg;
        private TMP_Text _modalTitle;
        private TMP_Text _modalBody;
        private RectTransform _contentRoot;
        private RectTransform _buttonsRoot;
        private RectTransform _spineMount;
        private BoardVisualTheme _theme = BoardVisualTheme.FruitSwipeArt;

        private Image _bannerClothImg;
        private Material _bannerClothMat;
        private float _bannerElapsed = -1f;
        private ModernPopupKind _activeKind = ModernPopupKind.None;
        private Coroutine _animRoutine;
        private int _previewChapterIndex = -1;
        private bool _showingLanguagePicker;
        private float _cardFitScale = 1f;
        private Rect _lastSafeArea;
        private Vector2 _lastScreenSize;
        private RectTransform _deadMascotRt;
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
            if (kind != ModernPopupKind.StoryAlbum)
                _previewChapterIndex = -1;
            if (kind != ModernPopupKind.Settings)
                _showingLanguagePicker = false;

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

            _bannerClothImg.gameObject.SetActive(true);
            _bannerClothImg.enabled = true;
            _bannerClothImg.material = _bannerClothMat;
            // Restore default modal geometry before switching (custom popups override with exact art layout!)
            _modalCard.sizeDelta = new Vector2(920f, 1140f);
            _modalCardImg.type = Image.Type.Simple;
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
            }

            // Default layout positioning
            _buttonsRoot.anchoredPosition = new Vector2(0f, -390f);
            _buttonsRoot.sizeDelta = new Vector2(720f, 210f);

            switch (kind)
            {
                case ModernPopupKind.Settings:
                    BuildSettingsPopup(home, board, currentTheme, fullJuice);
                    break;
                case ModernPopupKind.ConfirmRestart:
                case ModernPopupKind.KeepStreak:
                    BuildRestartPopup(board?.RestartStreakAtRisk ?? 0);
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
            // Include extra top overhang for arched ribbons/close buttons (~110px)
            float fit = UiViewportMetrics.ComputeSafeFitScale(_scrimRoot, sz.x + 40f, sz.y + 130f, 0.94f, out Vector2 offset);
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

        private static Sprite LoadKitSliced(string name, Vector4 border)
        {
            var tex = Resources.Load<Texture2D>("FruitSwipeArt/Sprites/UI/Kit/" + name);
            if (tex == null) return GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/UI/Kit/" + name);
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }

        private const string SettingsArt = "ApkAssets/Sprites/";
        private const string SettingsBlue = "common_btn_bg_secondary";
        private const string SettingsGreen = "common_btn_bg_primary";
        private const float SettingsButtonWidth = 612f * 0.9f;
        private const float SettingsButtonHeight = 148f;
        private const float SettingsButtonGap = 12f;
        private static readonly System.Collections.Generic.Dictionary<string, Sprite> SettingsSlices = new();

        // Preserve the rounded corners and bottom shadows as the card and buttons resize.
        private static void SetSettingsSurface(Image image, string name, float scale)
        {
            if (!SettingsSlices.TryGetValue(name, out var sprite) || sprite == null)
            {
                var tex = Resources.Load<Texture2D>(SettingsArt + name);
                if (tex == null) return;
                var border = name == "common_dialog_bg"
                    ? new Vector4(128, 164, 128, 232)
                    : new Vector4(88, 96, 88, 86);
                sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height),
                    new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
                SettingsSlices[name] = sprite;
            }
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = scale;
            image.color = Color.white;
        }

        private void BuildSettingsPopup(HomeSnapshot home, BoardViewSnapshot board, BoardVisualTheme currentTheme, bool fullJuice)
        {
            float cardH = _showingLanguagePicker ? 1080f : 920f;
            float topOffset = (cardH - 1080f) * 0.5f;
            _modalCard.sizeDelta = new Vector2(820f, cardH);
            SetSettingsSurface(_modalCardImg, "common_dialog_bg", 1.25f);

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
            _modalBody.rectTransform.anchoredPosition = new Vector2(0f, -384f);
            _modalBody.rectTransform.sizeDelta = new Vector2(680f, 68f);

            _contentRoot.anchoredPosition = new Vector2(0f, 152f);
            _contentRoot.sizeDelta = new Vector2(720f, 180f);
            bool music = AudioService.Instance.MusicEnabled;
            bool sound = AudioService.Instance.SfxEnabled;
            bool vibrate = HapticService.Instance.Enabled;
            void Toggle(Action<bool> change, bool current)
            {
                change?.Invoke(!current);
                Show(ModernPopupKind.Settings, home, board, currentTheme, fullJuice);
            }
            AddSettingsToggle(-236f, "FruitSwipeArt/Sprites/UI/ic_music",
                GodotLocalization.Tr("SETTINGS_MUSIC", "Music"), music, () => Toggle(OnToggleMusic, music));
            AddSettingsToggle(0f, SettingsArt + (sound ? "ic_sounds_on" : "ic_sounds_off"),
                GodotLocalization.Tr("SETTINGS_SOUND", "Sound"), sound, () => Toggle(OnToggleSfx, sound));
            AddSettingsToggle(236f, SettingsArt + (vibrate ? "ic_vibration_on" : "ic_vibration_off"),
                GodotLocalization.Tr("SETTINGS_VIBRATION", "Vibrate"), vibrate, () => Toggle(OnToggleHaptics, vibrate));

            _buttonsRoot.anchoredPosition = new Vector2(0f, -182f);
            _buttonsRoot.sizeDelta = new Vector2(SettingsButtonWidth, SettingsButtonHeight * 2f + SettingsButtonGap);

            string language = $"{GodotLocalization.LanguageLabel}: {GodotLocalization.CurrentLocaleInfo.NativeName}";
            AddSettingsActionBtn(language, SettingsBlue, () =>
            {
                _showingLanguagePicker = true;
                Show(ModernPopupKind.Settings, home, board, currentTheme, fullJuice);
            });

            AddSettingsActionBtn(GodotLocalization.Tr("DAILY_CHECKIN_OK", "OK").ToUpperInvariant(),
                SettingsGreen, () => OnClosePopup?.Invoke());
        }

        private void AddSettingsToggle(float x, string iconPath, string label, bool isOn, Action onClick)
        {
            var go = new GameObject("SettingsToggle_" + label, typeof(RectTransform), typeof(Image),
                typeof(Button), typeof(CommonButtonMotion));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(_contentRoot, false);
            rt.anchoredPosition = new Vector2(x, 0f);
            rt.sizeDelta = new Vector2(176f, 184f);
            var circle = isOn ? "common_btn_cricle_green" : "common_btn_cricle_grey";
            GodotThemeCatalog.ApplySprite(go.GetComponent<Image>(),
                GodotThemeCatalog.LoadResourceSprite(SettingsArt + circle), Color.white, true);
            go.GetComponent<Button>().onClick.AddListener(() => onClick?.Invoke());

            var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            icon.rectTransform.SetParent(rt, false);
            icon.rectTransform.sizeDelta = new Vector2(92f, 92f);
            icon.rectTransform.anchoredPosition = new Vector2(0f, 2f);
            icon.raycastTarget = false;
            GodotThemeCatalog.ApplySprite(icon, GodotThemeCatalog.LoadResourceSprite(iconPath), Color.white, true);

            var caption = CreateTmp("Label", rt, new Vector2(0f, -119f), new Vector2(222f, 64f),
                label, 36f, new Color32(100, 79, 73, 255), false);
            caption.textWrappingMode = TextWrappingModes.NoWrap;
            caption.enableAutoSizing = true;
            caption.fontSizeMin = 20f;
            caption.fontSizeMax = 36f;
        }

        private void AddSettingsActionBtn(string label, string skin, Action onClick)
        {
            var go = new GameObject("SettingsBtn_" + skin, typeof(RectTransform), typeof(Image), typeof(Button),
                typeof(CommonButtonMotion), typeof(LayoutElement));
            go.transform.SetParent(_buttonsRoot, false);
            var layout = go.GetComponent<LayoutElement>();
            layout.preferredHeight = SettingsButtonHeight;
            layout.flexibleHeight = 0f;
            SetSettingsSurface(go.GetComponent<Image>(), skin, 1.55f);
            go.GetComponent<Button>().onClick.AddListener(() => onClick?.Invoke());
            var txt = CreateTmp("Lbl", go.transform, new Vector2(0f, 8f),
                new Vector2(_buttonsRoot.sizeDelta.x - 60f, 98f), label, 48f, Color.white, true);
            txt.textWrappingMode = TextWrappingModes.NoWrap;
            txt.enableAutoSizing = true;
            txt.fontSizeMin = 24f;
            txt.fontSizeMax = 48f;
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
                SetSettingsSurface(bg, selected ? SettingsGreen : SettingsBlue, 2.65f);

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
            AddSettingsActionBtn(GodotLocalization.Tr("DAILY_CHECKIN_OK", "OK").ToUpperInvariant(), SettingsGreen, () =>
            {
                AudioService.Instance.PlaySfx("button");
                _showingLanguagePicker = false;
                Show(ModernPopupKind.Settings, home, board, currentTheme, fullJuice);
            });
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

            // Curved bold white title inside ribbon (localized from Godot TIMED_CHALLENGE_DEAD_END)
            _modalTitle.text = GodotLocalization.Tr("TIMED_CHALLENGE_DEAD_END", "No Moves Left").ToUpperInvariant();
            _modalTitle.fontSize = 46f;
            _modalTitle.enableAutoSizing = true;
            _modalTitle.fontSizeMin = 28f;
            _modalTitle.fontSizeMax = 46f;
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

            // Warm chocolate-brown bold 2-line subtitle directly beneath the strawberry (Godot JUICE_DEAD_BOOSTER_HINT)
            string deadHint = GodotLocalization.Tr("JUICE_DEAD_BOOSTER_HINT", "Use a booster to continue or reset")
                .Replace("%1", "").Replace("%2", "");
            _modalBody.text = deadHint;
            _modalBody.fontSize = 33f;
            _modalBody.enableAutoSizing = true;
            _modalBody.fontSizeMin = 22f;
            _modalBody.fontSizeMax = 33f;
            _modalBody.fontStyle = FontStyles.Bold;
            _modalBody.color = new Color(0.31f, 0.15f, 0.06f, 1f);
            _modalBody.rectTransform.anchoredPosition = new Vector2(0f, -6f);
            _modalBody.rectTransform.sizeDelta = new Vector2(680f, 104f);

            // 3 glossy gold-bordered action buttons sized neatly inside the inner cream frame
            _buttonsRoot.anchoredPosition = new Vector2(0f, -252f);
            _buttonsRoot.sizeDelta = new Vector2(640f, 360f);
            var vlg = _buttonsRoot.GetComponent<VerticalLayoutGroup>();
            if (vlg != null) vlg.spacing = 14f;

            string undoTxt = GodotLocalization.Tr("JUICE_UNLOCK_UNDO_TITLE", "UNDO");
            string ropeTxt = GodotLocalization.Tr("JUICE_UNLOCK_ROPE_TITLE", "ROPE");
            string resetTxt = GodotLocalization.Tr("JUICE_RESET_BADGE", "Reset");

            AddNoMoveActionButton(undoTxt, P + "nomove_btn_blue", P + "nomove_ic_undo",
                new Color(0.16f, 0.56f, 0.90f, 1f), () => OnDeadUndo?.Invoke());
            AddNoMoveActionButton("+1 " + ropeTxt, P + "nomove_btn_green", P + "nomove_ic_plus",
                new Color(0.28f, 0.76f, 0.18f, 1f), () => OnDeadAddRope?.Invoke());
            AddNoMoveActionButton(resetTxt, P + "nomove_btn_red", P + "nomove_ic_restart",
                new Color(0.94f, 0.28f, 0.30f, 1f), () => OnRequestRestart?.Invoke());
        }

        private void BuildRestartPopup(int streak)
        {
            const float scale = 0.8f;
            Vector2 Scaled(float x, float y) => new Vector2(x, y) * scale;
            Sprite Art(string part) => GodotThemeCatalog.LoadResourceSprite(UiText.RestartArt + part);
            bool showKeepStreakAd = streak > 0
                && GodotAdManager.Instance.CheckRewardAvailable(GodotAdManager.PosKeepStreak, true);

            float cardDesignH = showKeepStreakAd ? 1060f : 880f;
            float topShift = (cardDesignH - 880f) * 0.5f;
            _modalCard.sizeDelta = Scaled(960f, cardDesignH);
            GodotThemeCatalog.ApplySprite(_modalCardImg, Art("card"), Color.white);
            _bannerClothImg.material = null;

            bool useBakedViButtons = GodotLocalization.IsVietnamese;
            if (useBakedViButtons)
            {
                _modalTitle.text = "";
                _bannerClothImg.rectTransform.anchoredPosition = Scaled(0f, 416f + topShift);
                _bannerClothImg.rectTransform.sizeDelta = Scaled(826f, 170f);
                GodotThemeCatalog.ApplySprite(_bannerClothImg, Art("title"), Color.white);
            }
            else
            {
                _bannerClothImg.rectTransform.anchoredPosition = Scaled(0f, 414f + topShift);
                _bannerClothImg.rectTransform.sizeDelta = Scaled(796f, 218f);
                GodotThemeCatalog.ApplySprite(_bannerClothImg,
                    GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/UI/NoMove/nomove_ribbon"),
                    new Color(0.95f, 0.54f, 0.14f, 1f), false);
                _modalTitle.text = GodotLocalization.Tr("JUICE_RESET_DIALOG_TITLE", "Level Reset");
                _modalTitle.fontSize = 44f;
                _modalTitle.enableAutoSizing = true;
                _modalTitle.fontSizeMin = 28f;
                _modalTitle.fontSizeMax = 48f;
                _modalTitle.rectTransform.sizeDelta = Scaled(540f, 102f);
                _modalTitle.rectTransform.anchoredPosition = Scaled(0f, 20f);
            }

            _closeBtnImg.rectTransform.anchoredPosition = Scaled(430f, 432f + topShift);
            _closeBtnImg.rectTransform.sizeDelta = Scaled(112f, 115f);
            GodotThemeCatalog.ApplySprite(_closeBtnImg, Art("close"), Color.white);

            _modalBody.rectTransform.anchoredPosition = Scaled(0f, showKeepStreakAd ? 266f : 168f);
            _modalBody.rectTransform.sizeDelta = Scaled(804f, showKeepStreakAd ? 200f : 220f);
            _modalBody.fontSize = 46f * scale;
            _modalBody.enableAutoSizing = true;
            _modalBody.fontSizeMin = 24f;
            _modalBody.fontSizeMax = 44f;
            _modalBody.fontStyle = FontStyles.Bold;
            _modalBody.color = new Color32(35, 46, 59, 255);
            string warning = UiText.RestartWarning(streak);
            _modalBody.text = streak > 0
                ? warning.Replace(streak.ToString(), $"<color=#823815>{streak}</color>")
                : warning;

            float buttonHeight = showKeepStreakAd ? 148f : 170f;
            float gap = showKeepStreakAd ? 20f : 26f;
            int btnCount = showKeepStreakAd ? 3 : 2;
            _buttonsRoot.anchoredPosition = Scaled(0f, showKeepStreakAd ? -156f : -152f);
            _buttonsRoot.sizeDelta = Scaled(716f, buttonHeight * btnCount + gap * (btnCount - 1));
            var layout = _buttonsRoot.GetComponent<VerticalLayoutGroup>();
            layout.spacing = gap * scale;
            layout.childControlHeight = true;
            layout.childForceExpandHeight = false;

            if (showKeepStreakAd)
            {
                string keepAdLabel = GodotLocalization.IsVietnamese
                    ? "Giữ chuỗi & Chơi lại"
                    : GodotLocalization.Tr("JUICE_KEEP_STREAK_DIALOG_KEEP", "Keep Streak");
                AddNoMoveActionButton(keepAdLabel, "FruitSwipeArt/Sprites/UI/NoMove/nomove_btn_green",
                    "FruitSwipeArt/Sprites/UI/Shop/shop_video_icon",
                    new Color(0.24f, 0.74f, 0.20f, 1f), () => OnKeepStreakRestart?.Invoke(), buttonHeight * scale);
            }

            if (useBakedViButtons)
            {
                AddAction("restart", () => OnConfirmRestart?.Invoke());
                AddAction("cancel", () => OnClosePopup?.Invoke());
            }
            else
            {
                string resetLabel = GodotLocalization.Tr("JUICE_RESET_BADGE", "Reset");
                string cancelLabel = GodotLocalization.Tr("COMMON_CANCEL", "Cancel");
                AddNoMoveActionButton(resetLabel, "FruitSwipeArt/Sprites/UI/NoMove/nomove_btn_red", null,
                    new Color(0.92f, 0.28f, 0.28f, 1f), () => OnConfirmRestart?.Invoke(), buttonHeight * scale);
                AddNoMoveActionButton(cancelLabel,
                    showKeepStreakAd ? "FruitSwipeArt/Sprites/UI/NoMove/nomove_btn_blue" : "FruitSwipeArt/Sprites/UI/NoMove/nomove_btn_green",
                    null,
                    showKeepStreakAd ? new Color(0.18f, 0.56f, 0.90f, 1f) : new Color(0.24f, 0.74f, 0.20f, 1f),
                    () => OnClosePopup?.Invoke(), buttonHeight * scale);
            }

            void AddAction(string part, Action click)
            {
                var go = new GameObject(part, typeof(RectTransform), typeof(Image), typeof(Button),
                    typeof(CommonButtonMotion), typeof(LayoutElement));
                go.transform.SetParent(_buttonsRoot, false);
                var image = go.GetComponent<Image>();
                image.rectTransform.sizeDelta = Scaled(716f, buttonHeight);
                image.sprite = Art(part);
                image.preserveAspect = false;
                var le = go.GetComponent<LayoutElement>();
                le.preferredHeight = buttonHeight * scale;
                le.minHeight = buttonHeight * scale;
                go.GetComponent<Button>().onClick.AddListener(() => click());
            }
        }

        private void AddNoMoveActionButton(string label, string btnResPath, string iconResPath, Color fallbackColor, Action onClick, float height = 0f)
        {
            var go = new GameObject("NoMoveBtn_" + label, typeof(RectTransform), typeof(Image), typeof(Button), typeof(CommonButtonMotion), typeof(LayoutElement));
            go.transform.SetParent(_buttonsRoot, false);

            var bgImg = go.GetComponent<Image>();
            float resolvedH = height > 0f ? height : 106f;
            bgImg.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, resolvedH);
            var btnSp = GodotThemeCatalog.LoadResourceSprite(btnResPath);
            GodotThemeCatalog.ApplySprite(bgImg, btnSp, fallbackColor, false);

            var le = go.GetComponent<LayoutElement>();
            le.preferredHeight = resolvedH;
            le.minHeight = Mathf.Min(98f, resolvedH);

            go.GetComponent<Button>().onClick.AddListener(() => onClick?.Invoke());

            // Left glossy white 3D icon sized cleanly inside the glossy pill interior (never touching the gold rim!)
            var iconSp = string.IsNullOrEmpty(iconResPath) ? null : GodotThemeCatalog.LoadResourceSprite(iconResPath);
            if (iconSp != null)
            {
                var shGo = new GameObject("IconShadow", typeof(RectTransform), typeof(Image));
                shGo.transform.SetParent(go.transform, false);
                var shRt = shGo.GetComponent<RectTransform>();
                shRt.anchoredPosition = new Vector2(-214f, -2f);
                shRt.sizeDelta = new Vector2(48f, 48f);
                var shImg = shGo.GetComponent<Image>();
                shImg.sprite = iconSp;
                shImg.preserveAspect = true;
                shImg.color = new Color(0.08f, 0.14f, 0.22f, 0.45f);
                shImg.raycastTarget = false;

                var icGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                icGo.transform.SetParent(go.transform, false);
                var icRt = icGo.GetComponent<RectTransform>();
                icRt.anchoredPosition = new Vector2(-216f, 1f);
                icRt.sizeDelta = new Vector2(47f, 47f);
                var icImg = icGo.GetComponent<Image>();
                icImg.sprite = iconSp;
                icImg.preserveAspect = true;
                icImg.color = Color.white;
                icImg.raycastTarget = false;
            }

            // Bold crisp white text centered on pill
            var txt = CreateTmp("Text", go.transform,
                new Vector2(iconSp != null ? 26f : 0f, 2f),
                new Vector2(iconSp != null ? 410f : 480f, 76f),
                label, 34, Color.white, true);
            txt.fontStyle = FontStyles.Bold;
            txt.enableAutoSizing = true;
            txt.fontSizeMin = 20f;
            txt.fontSizeMax = height > 0f ? (iconSp != null ? 38f : 52f) : 34f;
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
                    var coinSp = GodotSpineHelper.SpawnUI("effect_coin_clover", _scrimRoot, new Vector2(0f, 80f), 0.42f, "animation", true);
                    if (coinSp != null) Destroy(coinSp.gameObject, 1.4f);
                    OnClaimDailyCheckIn?.Invoke();
                });
            }
            else
            {
                AddModalButton(GodotLocalization.Tr("DAILY_CHECKIN_OK", "OK"), "blue", () => OnClosePopup?.Invoke());
            }
        }

        private void BuildStoryAlbumGallery(HomeSnapshot home, BoardVisualTheme currentTheme, bool fullJuice)
        {
            const string P = "FruitSwipeArt/Sprites/UI/Popups/";
            var cardSp = GodotThemeCatalog.LoadResourceSprite(P + "album_card");
            var closeSp = GodotThemeCatalog.LoadResourceSprite(P + "album_close");
            var slotUnlockedSp = GodotThemeCatalog.LoadResourceSprite(P + "album_slot_unlocked");
            var slotLockedSp = GodotThemeCatalog.LoadResourceSprite(P + "album_slot_locked");
            var lockSp = GodotThemeCatalog.LoadResourceSprite(P + "album_lock")
                ?? GodotThemeCatalog.GetGodotSprite("common_rank_home_ranks_lock_icon", "prop_btn_locked");
            var btnCloseSp = GodotThemeCatalog.LoadResourceSprite(P + "album_btn_close");

            // Exact 1082x1234 native aspect -> 980x1118 in 1080 portrait canvas (scale = 0.9057)
            _modalCard.sizeDelta = new Vector2(980f, 1118f);
            string albumTitle = GodotLocalization.Tr("RANK_TITLE_ELEMENT_PHOTO", "Colorful Pictures").ToUpperInvariant();
            if (cardSp != null)
            {
                GodotThemeCatalog.ApplySprite(_modalCardImg, cardSp, Color.white, false);
                // album_card now has a spotless blank red ribbon -> render live localized arched title on top!
                _bannerClothImg.enabled = false;
                _bannerClothImg.rectTransform.anchoredPosition = new Vector2(0f, 389f);
                _bannerClothImg.rectTransform.sizeDelta = new Vector2(610f, 76f);
                _modalTitle.rectTransform.anchoredPosition = new Vector2(0f, 2f);
                _modalTitle.rectTransform.sizeDelta = new Vector2(560f, 70f);
                _modalTitle.text = albumTitle;
                _modalTitle.enableAutoSizing = true;
                _modalTitle.fontSizeMin = 22f;
                _modalTitle.fontSizeMax = 42f;
                if (_titleCurve != null)
                {
                    _titleCurve.archRadius = 1950f;
                    _titleCurve.enabled = true;
                }
            }
            else
            {
                _modalTitle.text = albumTitle;
            }

            // Glossy red Close X button at exact top-right corner
            _closeBtnImg.rectTransform.anchoredPosition = new Vector2(399f, 385f);
            _closeBtnImg.rectTransform.sizeDelta = new Vector2(114f, 114f);
            if (closeSp != null)
                GodotThemeCatalog.ApplySprite(_closeBtnImg, closeSp, Color.white, true);

            // Warm chocolate-brown 2-line subtitle matching reference artwork
            _modalBody.rectTransform.anchoredPosition = new Vector2(0f, 241f);
            _modalBody.rectTransform.sizeDelta = new Vector2(740f, 84f);
            _modalBody.fontSize = 29f;
            _modalBody.fontStyle = FontStyles.Bold;
            _modalBody.color = new Color32(91, 43, 14, 255);

            // Middle gallery area cleanly framed inside the cream interior (above Close button, below subtitle)
            _contentRoot.anchoredPosition = new Vector2(0f, -62f);
            _contentRoot.sizeDelta = new Vector2(806f, 528f);

            // Bottom glossy blue Close button sitting snugly between strawberry and grapes
            _buttonsRoot.anchoredPosition = new Vector2(0f, -412f);
            _buttonsRoot.sizeDelta = new Vector2(620f, 142f);
            var vlg = _buttonsRoot.GetComponent<VerticalLayoutGroup>();
            if (vlg != null) vlg.spacing = 10f;

            var chapters = home != null ? home.Chapters : null;
            int totalCh = chapters != null ? chapters.Count : 0;
            int completedCh = 0;
            if (chapters != null)
            {
                for (int i = 0; i < chapters.Count; i++)
                    if (chapters[i].UnlockedPieces >= chapters[i].TotalPieces) completedCh++;
            }

            // Full-size painting preview mode when an unlocked chapter tile was clicked
            if (_previewChapterIndex >= 0 && chapters != null && _previewChapterIndex < chapters.Count)
            {
                var ch = chapters[_previewChapterIndex];
                _modalBody.text = $"{GodotLocalization.TrFmt("OUTER_LOOP_SCENE", ch.Index + 1)}: {ch.Title}\n({ch.UnlockedPieces} / {ch.TotalPieces})";

                var frameGo = new GameObject("FullPaintingFrame", typeof(RectTransform), typeof(Image));
                frameGo.transform.SetParent(_contentRoot, false);
                var frt = frameGo.GetComponent<RectTransform>();
                frt.anchoredPosition = new Vector2(0f, 4f);
                frt.sizeDelta = new Vector2(492f, 492f);
                var fImg = frameGo.GetComponent<Image>();
                fImg.color = new Color32(244, 184, 54, 255);
                fImg.raycastTarget = false;

                var paintGo = new GameObject("FullPainting", typeof(RectTransform), typeof(Image));
                paintGo.transform.SetParent(frt, false);
                var prt = paintGo.GetComponent<RectTransform>();
                prt.anchoredPosition = Vector2.zero;
                prt.sizeDelta = new Vector2(468f, 468f);
                GodotThemeCatalog.ApplySprite(paintGo.GetComponent<Image>(),
                    GodotThemeCatalog.GetChapterPaintingSprite(ch.Index, _theme),
                    new Color(0.85f, 0.82f, 0.74f, 1f), true);

                AddAlbumBlueButton(GodotLocalization.Tr("DAILY_CHECKIN_OK", "OK"), btnCloseSp, () =>
                {
                    _previewChapterIndex = -1;
                    Show(ModernPopupKind.StoryAlbum, home, null, currentTheme, fullJuice);
                });
                return;
            }

            _modalBody.text = $"{GodotLocalization.Tr("RANK_TITLE_ELEMENT_PHOTO", "Colorful Pictures")}: {completedCh} / {Mathf.Max(1, totalCh)}";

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
            glg.cellSize = new Vector2(378f, 246f);
            glg.spacing = new Vector2(24f, 14f);
            glg.padding = new RectOffset(13, 13, 6, 12);
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 2;
            gridGo.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var sr = scrollGo.GetComponent<ScrollRect>();
            sr.content = grt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.scrollSensitivity = 36f;

            var fallbackCardSp = GodotThemeCatalog.GetGodotSprite("common_dialog_card_bg_blue_9");

            if (chapters != null)
            {
                for (int i = 0; i < chapters.Count; i++)
                {
                    var ch = chapters[i];
                    int chIdx = i;
                    var itemGo = new GameObject($"Chapter_{i + 1}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(CommonButtonMotion));
                    itemGo.transform.SetParent(gridGo.transform, false);
                    var itemImg = itemGo.GetComponent<Image>();
                    var targetSlotSp = ch.IsUnlocked ? slotUnlockedSp : slotLockedSp;
                    if (targetSlotSp != null)
                    {
                        itemImg.sprite = targetSlotSp;
                        itemImg.type = Image.Type.Simple;
                        itemImg.preserveAspect = false;
                        itemImg.color = Color.white;
                    }
                    else
                    {
                        itemImg.sprite = fallbackCardSp;
                        itemImg.color = ch.IsUnlocked ? new Color(0.98f, 0.94f, 0.72f, 1f) : new Color(0.82f, 0.80f, 0.76f, 0.95f);
                    }

                    var irt = itemGo.GetComponent<RectTransform>();

                    // Painting Thumbnail fitted snugly inside the arched top window
                    var thumbGo = new GameObject("Thumb", typeof(RectTransform), typeof(Image));
                    thumbGo.transform.SetParent(irt, false);
                    var thRt = thumbGo.GetComponent<RectTransform>();
                    thRt.anchoredPosition = new Vector2(0f, 27f);
                    thRt.sizeDelta = new Vector2(162f, 152f);
                    var thImg = thumbGo.GetComponent<Image>();
                    thImg.raycastTarget = false;
                    GodotThemeCatalog.ApplySprite(thImg, GodotThemeCatalog.GetChapterPaintingSprite(ch.Index, _theme), new Color(0.75f, 0.75f, 0.75f, 1f), true);

                    if (!ch.IsUnlocked)
                    {
                        thImg.color = new Color(0.46f, 0.46f, 0.48f, 0.86f);
                        var lkGo = new GameObject("Lock", typeof(RectTransform), typeof(Image));
                        lkGo.transform.SetParent(thRt, false);
                        var lkRt = lkGo.GetComponent<RectTransform>();
                        lkRt.anchoredPosition = new Vector2(0f, 2f);
                        lkRt.sizeDelta = new Vector2(58f, 64f);
                        var lkImg = lkGo.GetComponent<Image>();
                        lkImg.raycastTarget = false;
                        GodotThemeCatalog.ApplySprite(lkImg, lockSp, Color.white, true);
                    }

                    string caption = ch.IsUnlocked
                        ? $"{GodotLocalization.TrFmt("OUTER_LOOP_SCENE", ch.Index + 1)} ({ch.UnlockedPieces}/{ch.TotalPieces})"
                        : GodotLocalization.Tr("JUICE_PROP_UNLOCK_LEVEL_TOAST", "Unlocks at level {N}").Replace("{N}", (ch.Index * 25 + 1).ToString());
                    var cap = CreateTmp("Caption", irt, new Vector2(0f, -77f), new Vector2(334f, 38f), caption, 22,
                        new Color32(88, 43, 12, 255), false);
                    cap.enableAutoSizing = true;
                    cap.fontSizeMin = 16f;
                    cap.fontSizeMax = 22f;

                    var btn = itemGo.GetComponent<Button>();
                    btn.interactable = ch.IsUnlocked;
                    btn.onClick.AddListener(() =>
                    {
                        _previewChapterIndex = chIdx;
                        Show(ModernPopupKind.StoryAlbum, home, null, currentTheme, fullJuice);
                    });
                }
            }

            AddAlbumBlueButton(GodotLocalization.Tr("DAILY_CHECKIN_OK", "OK"), btnCloseSp, () => OnClosePopup?.Invoke());
        }

        private void AddAlbumBlueButton(string label, Sprite btnSp, Action onClick)
        {
            var go = new GameObject("AlbumBtn_" + label, typeof(RectTransform), typeof(Image), typeof(Button), typeof(CommonButtonMotion), typeof(LayoutElement));
            go.transform.SetParent(_buttonsRoot, false);
            var img = go.GetComponent<Image>();
            if (btnSp != null)
            {
                img.sprite = btnSp;
                img.type = Image.Type.Simple;
                img.preserveAspect = false;
                img.color = Color.white;
            }
            else
            {
                GodotThemeCatalog.ApplySprite(img, GodotThemeCatalog.GetThemeUiSprite(_theme, "common_btn_bg_secondary", "FruitSwipeArt/Sprites/UI/btn_pill_blue"),
                    new Color(0.10f, 0.56f, 0.96f, 1f), false);
            }

            var le = go.GetComponent<LayoutElement>();
            le.preferredHeight = 136f;
            le.minHeight = 128f;
            go.GetComponent<Button>().onClick.AddListener(() => onClick?.Invoke());

            var txt = CreateTmp("Text", go.transform, new Vector2(0f, 3f), new Vector2(540f, 84f), label, 46, Color.white, true);
            txt.fontStyle = FontStyles.Bold;
        }

        private void RefreshNativeAdSlot(ModernPopupKind kind)
        {
            if (_nativeAdSlot == null) return;
            bool eligible = kind == ModernPopupKind.GameDeadToast
                || kind == ModernPopupKind.DailyCheckIn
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
            // Unified gently-rounded cream-rimmed rectangular 3D buttons across all modals
            Vector4 kitBorder = new Vector4(28, 26, 28, 28);
            switch (style)
            {
                case "green":
                    sp = LoadKitSliced("ui_btn_green", kitBorder) ?? GodotThemeCatalog.GetThemeUiSprite(_theme, "common_btn_bg_primary", "FruitSwipeArt/Sprites/UI/btn_pill_green");
                    fallback = new Color(0.22f, 0.70f, 0.38f, 1f);
                    break;
                case "orange":
                    sp = LoadKitSliced("ui_btn_orange", kitBorder) ?? GodotThemeCatalog.GetThemeUiSprite(_theme, "btn_primary_bg_orange", "FruitSwipeArt/Sprites/UI/btn_pill_orange");
                    fallback = new Color(0.92f, 0.60f, 0.14f, 1f);
                    break;
                case "red":
                    sp = LoadKitSliced("ui_btn_red", kitBorder) ?? GodotThemeCatalog.GetThemeUiSprite(_theme, "btn_red_bg", "FruitSwipeArt/Sprites/UI/btn_pill_red", "common_btn_bg_red");
                    fallback = new Color(0.84f, 0.32f, 0.32f, 1f);
                    break;
                case "purple":
                    sp = LoadKitSliced("ui_btn_purple", kitBorder) ?? GodotThemeCatalog.GetThemeUiSprite(_theme, "btn_primary_bg_purple", "FruitSwipeArt/Sprites/UI/btn_pill_purple");
                    fallback = new Color(0.56f, 0.42f, 0.80f, 1f);
                    break;
                default:
                    sp = LoadKitSliced("ui_btn_blue", kitBorder) ?? GodotThemeCatalog.GetThemeUiSprite(_theme, "common_btn_bg_secondary", "FruitSwipeArt/Sprites/UI/btn_pill_blue");
                    fallback = new Color(0.24f, 0.52f, 0.78f, 1f);
                    break;
            }

            var btnImg = go.GetComponent<Image>();
            GodotThemeCatalog.ApplySprite(btnImg, sp, fallback, false);
            if (sp != null && sp.border != Vector4.zero) btnImg.type = Image.Type.Sliced;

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
