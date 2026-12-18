using System;
using SortStreak.Polish;
using Spine.Unity;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SortStreak.Modern
{
    /// <summary>
    /// 1:1 port of Godot Home Page with real Godot & FruitSwipeArt backgrounds, pills, icons, and 25-piece Hex painting:
    /// - Full-screen Garden / Meadow Sky Background + gently bobbing Hot-Air Balloon
    /// - Game Logo Spine (effect_game_logo) + Top status bar (Coins, Streak, Theme Switch, Settings)
    /// - 25-Piece Outer-Loop Hex Painting (real chapter paintings + SortStreak/HexMaskReveal + home_hex_hex_mask + 25 cover cells)
    /// - Primary Play CTA with real green pill + SortStreak/HomeButtonSweep + Perimeter Rim Glow + WaveJumpEffectTMP + swinging x2 badge
    /// - Quick entry dock with real icons for Rank, Special Challenge, Daily Check-In, and Story Album.
    /// </summary>
    public sealed class ModernHomeView : MonoBehaviour
    {
        public event Action OnPlayClicked;
        public event Action OnRankClicked;
        public event Action OnSpecialClicked;
        public event Action OnDailyCheckInClicked;
        public event Action OnStoryAlbumClicked;
        public event Action OnSettingsClicked;
        public event Action OnThemeToggleClicked;

        private RectTransform _root;
        private Transform _worldFxParent;
        private BoardVisualTheme _theme = BoardVisualTheme.GodotFlower;

        private Image _bgImg;
        private RectTransform _balloonRt;
        private Image _coinPillImg;
        private Image _coinIconImg;
        private Image _streakPillImg;
        private Image _streakIconImg;
        private Image _themeBtnImg;
        private Image _themeIconImg;
        private Image _settingsBtnImg;
        private Image _playBtnImg;
        private Image _x2BadgeImg;
        private Image _rankBtnImg;
        private Image _specialBtnImg;
        private Image _checkInBtnImg;
        private Image _albumBtnImg;
        private Image _rankIconImg;
        private Image _specialIconImg;
        private Image _checkInIconImg;
        private Image _albumIconImg;
        private GameObject _checkInDot;

        private TMP_Text _coinsText;
        private TMP_Text _streakText;
        private TMP_Text _themeBtnText;
        private TMP_Text _chapterLabel;
        private TMP_Text _hexProgressLabel;
        private TMP_Text _playBtnLabel;
        private RectTransform _streakBadge;
        private TMP_Text _rankBtnLabel;
        private TMP_Text _specialBtnLabel;

        private Image _hexPicture;
        private Material _hexMaskMat;
        private readonly Image[] _hexCovers = new Image[25];
        private readonly float[] _hexRevealTimers = new float[25];
        private int _lastRevealedCount = -1;
        private int _lastChapterIndex = -1;
        private RectTransform _fruitLogoRt;
        private Image _fruitLogoImg;
        private static Material _cachedOutlineMat;

        private Material _playSweepMat;
        private Material _playRimMat;
        private float _elapsed;

        public void Build(Transform canvasParent, Transform worldFxParent)
        {
            if (_root != null) return;
            _worldFxParent = worldFxParent;
            var reg = PolishMaterialRegistry.Instance;

            var go = new GameObject("ModernHomeView", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(canvasParent, false);
            _root = go.GetComponent<RectTransform>();
            Stretch(_root);
            _bgImg = go.GetComponent<Image>();

            // Decorative floating hot-air balloon in sky
            var balloonSp = GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/Mascots/hot_air_balloon");
            if (balloonSp != null)
            {
                var bGo = new GameObject("SkyBalloon", typeof(RectTransform), typeof(Image));
                bGo.transform.SetParent(_root, false);
                _balloonRt = bGo.GetComponent<RectTransform>();
                _balloonRt.anchorMin = new Vector2(0.14f, 0.80f);
                _balloonRt.anchorMax = new Vector2(0.14f, 0.80f);
                _balloonRt.sizeDelta = new Vector2(150f, 185f);
                var bImg = bGo.GetComponent<Image>();
                bImg.sprite = balloonSp;
                bImg.preserveAspect = true;
                bImg.raycastTarget = false;
            }

            // Top Bar (Coins, WinStreak, Theme Switch, Settings)
            var topBar = CreateRect("HomeTopBar", _root, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -165f), Vector2.zero);

            var coinPill = CreatePill("CoinPill", topBar, new Vector2(28f, -34f), new Vector2(246f, 78f), out _coinPillImg);
            _coinIconImg = CreateChildIcon("CoinIcon", coinPill, new Vector2(-84f, 0f), new Vector2(54f, 54f));
            _coinsText = CreateTmp("Coins", coinPill, new Vector2(24f, 0f), new Vector2(160f, 64f), "0", 32, Color.white, true);

            var streakPill = CreatePill("StreakPill", topBar, new Vector2(288f, -34f), new Vector2(236f, 78f), out _streakPillImg);
            _streakIconImg = CreateChildIcon("StreakIcon", streakPill, new Vector2(-78f, 0f), new Vector2(46f, 46f));
            _streakText = CreateTmp("Streak", streakPill, new Vector2(22f, 0f), new Vector2(156f, 64f), "Streak 0", 26, Color.white, true);

            // Quick Theme Switch button right on Home Top Bar
            var themeBtnRt = CreatePill("BtnThemeSwitch", topBar, new Vector2(538f, -34f), new Vector2(364f, 78f), out _themeBtnImg);
            themeBtnRt.gameObject.AddComponent<Button>().onClick.AddListener(() => OnThemeToggleClicked?.Invoke());
            themeBtnRt.gameObject.AddComponent<CommonButtonMotion>();
            _themeIconImg = CreateChildIcon("ThemePreviewIcon", themeBtnRt, new Vector2(-132f, 0f), new Vector2(54f, 54f));
            _themeBtnText = CreateTmp("ThemeLbl", themeBtnRt, new Vector2(24f, 0f), new Vector2(268f, 64f), "Theme: Hoa", 25, Color.white, true);

            var setRt = CreatePill("BtnSettings", topBar, new Vector2(922f, -24f), new Vector2(114f, 114f), out _settingsBtnImg);
            setRt.gameObject.AddComponent<Button>().onClick.AddListener(() => OnSettingsClicked?.Invoke());
            setRt.gameObject.AddComponent<CommonButtonMotion>();

            // Hero Logo: Original "Fruit Streak · SWEET PICNIC" brand logo (FruitSwipeArt/Sprites/UI/game_logo.png)
            var logoGo = new GameObject("FruitStreakLogo", typeof(RectTransform), typeof(Image));
            logoGo.transform.SetParent(_root, false);
            _fruitLogoRt = logoGo.GetComponent<RectTransform>();
            _fruitLogoRt.anchorMin = new Vector2(0.5f, 0.5f);
            _fruitLogoRt.anchorMax = new Vector2(0.5f, 0.5f);
            _fruitLogoRt.anchoredPosition = new Vector2(0f, 650f);
            _fruitLogoRt.sizeDelta = new Vector2(650f, 322f);
            _fruitLogoImg = logoGo.GetComponent<Image>();
            _fruitLogoImg.raycastTarget = false;
            _fruitLogoImg.preserveAspect = true;
            var fruitLogoSp = GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/UI/game_logo");
            GodotThemeCatalog.ApplySprite(_fruitLogoImg, fruitLogoSp, Color.white, true);

            // 25-Piece Outer-Loop Hex Painting Board (exact 1024:1120 native ratio of home_hex_hex_frame!)
            var hexContainer = new GameObject("HexPaintingBoard", typeof(RectTransform), typeof(Button));
            hexContainer.transform.SetParent(_root, false);
            var hrt = hexContainer.GetComponent<RectTransform>();
            hrt.anchorMin = new Vector2(0.5f, 0.50f);
            hrt.anchorMax = new Vector2(0.5f, 0.50f);
            hrt.sizeDelta = new Vector2(680f, 744f);
            hexContainer.GetComponent<Button>().onClick.AddListener(() => OnStoryAlbumClicked?.Invoke());

            // Layer 1 (BACK): Opaque yellow/orange/green Hex Frame backing plate (MUST be behind HexPicture!)
            var frameSprite = reg != null ? reg.GetSprite("home_hex_hex_frame") : null;
            if (frameSprite != null)
            {
                var frameGo = new GameObject("HexFrame", typeof(RectTransform), typeof(Image));
                frameGo.transform.SetParent(hrt, false);
                Stretch(frameGo.GetComponent<RectTransform>());
                var fImg = frameGo.GetComponent<Image>();
                fImg.sprite = frameSprite;
                fImg.preserveAspect = true;
                fImg.raycastTarget = false;
            }

            // Inner hex cavity (exact 928:856 mask proportions nested cleanly inside the yellow hex border!)
            var cavityGo = new GameObject("HexCavity", typeof(RectTransform));
            cavityGo.transform.SetParent(hrt, false);
            var cavityRt = cavityGo.GetComponent<RectTransform>();
            cavityRt.anchorMin = new Vector2(0.5f, 0.5f);
            cavityRt.anchorMax = new Vector2(0.5f, 0.5f);
            cavityRt.anchoredPosition = new Vector2(0f, -22f);
            cavityRt.sizeDelta = new Vector2(604f, 558f);

            // Layer 2: Hex Picture with real Chapter Painting + SortStreak/HexMaskReveal
            var picGo = new GameObject("HexPicture", typeof(RectTransform), typeof(Image));
            picGo.transform.SetParent(cavityRt, false);
            Stretch(picGo.GetComponent<RectTransform>());
            _hexPicture = picGo.GetComponent<Image>();
            _hexPicture.sprite = GodotThemeCatalog.GetChapterPaintingSprite(0, _theme);
            _hexPicture.raycastTarget = false;
            var hexSh = reg != null ? reg.GetShader("SortStreak/HexMaskReveal") : Shader.Find("SortStreak/HexMaskReveal");
            if (hexSh != null)
            {
                _hexMaskMat = new Material(hexSh);
                var maskTex = reg != null ? (reg.GetTexture("home_hex_hex_mask") ?? reg.GetTexture("hex_soft")) : null;
                if (maskTex != null) _hexMaskMat.SetTexture("_MaskTex", maskTex);
                _hexPicture.material = _hexMaskMat;
            }

            // Layer 3: Subtle embossed 25-tile grid shadow over revealed painting
            var gridShadowSp = GodotThemeCatalog.GetGodotSprite("home_hex_hex_grid_shadow");
            if (gridShadowSp != null)
            {
                var gsGo = new GameObject("HexGridShadow", typeof(RectTransform), typeof(Image));
                gsGo.transform.SetParent(cavityRt, false);
                Stretch(gsGo.GetComponent<RectTransform>());
                var gsImg = gsGo.GetComponent<Image>();
                gsImg.sprite = gridShadowSp;
                gsImg.color = new Color(1f, 1f, 1f, 0.65f);
                gsImg.raycastTarget = false;
            }

            // Layer 4: 25 Hex Cover Cells inside the hex cavity (hiding only unrevealed pieces!)
            Build25HexCovers(cavityRt, reg);

            // Layer 5: Chapter title nested RIGHT INSIDE the top orange tab of home_hex_hex_frame!
            _chapterLabel = CreateTmp("ChapterTitle", hrt, new Vector2(0f, 294f), new Vector2(400f, 66f), "Tropical Coconut Picnic", 28, Color.white, true);

            // Layer 6: Progress counter nested RIGHT INSIDE the bottom green pill of home_hex_hex_frame!
            _hexProgressLabel = CreateTmp("HexProgress", hrt, new Vector2(0f, -334f), new Vector2(180f, 50f), "0 / 25", 28, Color.white, true);

            // Primary PLAY Button with HomeButtonSweep + Perimeter Rim Glow + WaveJumpEffectTMP
            var playRoot = new GameObject("PlayButtonRoot", typeof(RectTransform));
            playRoot.transform.SetParent(_root, false);
            var prt = playRoot.GetComponent<RectTransform>();
            prt.anchorMin = new Vector2(0.5f, 0.195f);
            prt.anchorMax = new Vector2(0.5f, 0.195f);
            prt.sizeDelta = new Vector2(680f, 178f);

            // Outer Perimeter Rim Glow
            var rimGo = new GameObject("RimGlow", typeof(RectTransform), typeof(Image));
            rimGo.transform.SetParent(playRoot.transform, false);
            var rrt = rimGo.GetComponent<RectTransform>();
            rrt.anchorMin = Vector2.zero;
            rrt.anchorMax = Vector2.one;
            rrt.offsetMin = new Vector2(-38f, -38f);
            rrt.offsetMax = new Vector2(38f, 38f);
            var rimImg = rimGo.GetComponent<Image>();
            rimImg.raycastTarget = false;
            var swSh = reg != null ? reg.GetShader("SortStreak/HomeButtonSweep") : Shader.Find("SortStreak/HomeButtonSweep");
            if (swSh != null)
            {
                _playRimMat = new Material(swSh);
                _playRimMat.SetFloat("_GlowMode", 1f);
                _playRimMat.SetVector("_ButtonSize", new Vector4(680f, 178f, 0f, 0f));
                _playRimMat.SetFloat("_Strength", 0.65f);
                rimImg.material = _playRimMat;
            }

            // Base Play Button with real green pill sprite
            var btnGo = new GameObject("BtnPlay", typeof(RectTransform), typeof(Image), typeof(Button), typeof(CommonButtonMotion));
            btnGo.transform.SetParent(playRoot.transform, false);
            Stretch(btnGo.GetComponent<RectTransform>());
            _playBtnImg = btnGo.GetComponent<Image>();
            btnGo.GetComponent<Button>().onClick.AddListener(() => OnPlayClicked?.Invoke());

            // Diagonal Sweep overlay
            var swGo = new GameObject("DiagonalSweep", typeof(RectTransform), typeof(Image));
            swGo.transform.SetParent(btnGo.transform, false);
            Stretch(swGo.GetComponent<RectTransform>());
            var swImg = swGo.GetComponent<Image>();
            swImg.raycastTarget = false;
            if (swSh != null)
            {
                _playSweepMat = new Material(swSh);
                _playSweepMat.SetVector("_ButtonSize", new Vector4(680f, 178f, 0f, 0f));
                _playSweepMat.SetFloat("_Strength", 0.52f);
                swImg.material = _playSweepMat;
            }

            _playBtnLabel = CreateTmp("PlayLabel", btnGo.transform, new Vector2(0f, 6f), new Vector2(620f, 140f), "PLAY LEVEL 1", 52, Color.white, true);
            _playBtnLabel.gameObject.AddComponent<WaveJumpEffectTMP>().jumpHeight = 16f;

            // Swinging x2 Streak Multiplier Badge (real common_btn_badge_x2 art!)
            var badgeGo = new GameObject("StreakX2Badge", typeof(RectTransform), typeof(Image));
            badgeGo.transform.SetParent(playRoot.transform, false);
            _streakBadge = badgeGo.GetComponent<RectTransform>();
            _streakBadge.anchoredPosition = new Vector2(310f, 76f);
            _streakBadge.sizeDelta = new Vector2(156f, 82f);
            _x2BadgeImg = badgeGo.GetComponent<Image>();
            _x2BadgeImg.raycastTarget = false;
            CreateTmp("X2", _streakBadge, Vector2.zero, new Vector2(130f, 66f), "x2", 36, Color.white, true);
            badgeGo.SetActive(false);

            // Bottom Navigation Dock (Rank, Special, Daily Check-In, Story Album)
            var navDock = CreateRect("NavDock", _root, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 34f), new Vector2(0f, 186f));
            _rankBtnLabel = CreateDockButton("BtnRank", navDock, new Vector2(36f, 0f), new Vector2(238f, 134f), "Rank #1", () => OnRankClicked?.Invoke(), out _rankBtnImg, out _rankIconImg);
            _specialBtnLabel = CreateDockButton("BtnSpecial", navDock, new Vector2(292f, 0f), new Vector2(238f, 134f), "Special", () => OnSpecialClicked?.Invoke(), out _specialBtnImg, out _specialIconImg);
            CreateDockButton("BtnCheckIn", navDock, new Vector2(548f, 0f), new Vector2(238f, 134f), "Check-In", () => OnDailyCheckInClicked?.Invoke(), out _checkInBtnImg, out _checkInIconImg);
            var dotGo = new GameObject("CheckInDot", typeof(RectTransform), typeof(Image));
            dotGo.transform.SetParent(_checkInBtnImg.transform, false);
            var drt = dotGo.GetComponent<RectTransform>();
            drt.anchorMin = new Vector2(1f, 1f);
            drt.anchorMax = new Vector2(1f, 1f);
            drt.anchoredPosition = new Vector2(-18f, -16f);
            drt.sizeDelta = new Vector2(28f, 28f);
            var dImg = dotGo.GetComponent<Image>();
            dImg.sprite = GodotThemeCatalog.GetGodotSprite("common_btn_close_red", "et_glow_601");
            dImg.color = new Color(1f, 0.22f, 0.22f, 1f);
            dImg.raycastTarget = false;
            _checkInDot = dotGo;
            CreateDockButton("BtnAlbum", navDock, new Vector2(804f, 0f), new Vector2(238f, 134f), "Album", () => OnStoryAlbumClicked?.Invoke(), out _albumBtnImg, out _albumIconImg);

            ApplyTheme(_theme);
            _root.gameObject.SetActive(false);
        }

        public void ApplyTheme(BoardVisualTheme theme)
        {
            _theme = theme;
            if (_root == null) return;

            GodotThemeCatalog.ApplySprite(_bgImg, GodotThemeCatalog.GetHomeBackgroundSprite(theme), new Color(0.90f, 0.88f, 0.80f, 1f), false);

            GodotThemeCatalog.ApplySprite(_coinPillImg,
                GodotThemeCatalog.GetThemeUiSprite(theme, "game_coin_pill_bg", "FruitSwipeArt/Sprites/UI/home_coin_pill"),
                new Color(0.96f, 0.74f, 0.18f, 1f), false);
            GodotThemeCatalog.ApplySprite(_coinIconImg,
                GodotThemeCatalog.GetThemeUiSprite(theme, "game_coin_icon", "FruitSwipeArt/Sprites/UI/coin"),
                Color.white, true);

            GodotThemeCatalog.ApplySprite(_streakPillImg,
                GodotThemeCatalog.GetThemeUiSprite(theme, "btn_primary_bg_orange", "FruitSwipeArt/Sprites/UI/btn_pill_orange"),
                new Color(0.92f, 0.42f, 0.20f, 1f), false);
            GodotThemeCatalog.ApplySprite(_streakIconImg,
                GodotThemeCatalog.GetGodotSprite("common_btn_fire_yellow", "common_btn_fire_white"),
                new Color(1f, 0.86f, 0.2f, 1f), true);

            GodotThemeCatalog.ApplySprite(_themeBtnImg,
                GodotThemeCatalog.GetThemeUiSprite(theme, "common_btn_bg_secondary", "FruitSwipeArt/Sprites/UI/btn_pill_green"),
                new Color(0.32f, 0.62f, 0.42f, 1f), false);
            GodotThemeCatalog.ApplySprite(_themeIconImg,
                GodotThemeCatalog.GetFlowerSprite(3, theme),
                Color.white, true);

            GodotThemeCatalog.ApplySprite(_settingsBtnImg,
                GodotThemeCatalog.GetThemeUiSprite(theme, "game_nav_settings", "FruitSwipeArt/Sprites/UI/home_settings_btn"),
                new Color(0.24f, 0.44f, 0.66f, 1f), true);

            GodotThemeCatalog.ApplySprite(_playBtnImg,
                GodotThemeCatalog.GetThemeUiSprite(theme, "common_btn_bg_primary", "FruitSwipeArt/Sprites/UI/btn_pill_green"),
                new Color(0.18f, 0.72f, 0.34f, 1f), false);

            GodotThemeCatalog.ApplySprite(_x2BadgeImg,
                GodotThemeCatalog.GetGodotSprite("common_btn_badge_x2", "btn_double_badge_bg"),
                new Color(0.98f, 0.44f, 0.14f, 1f), true);

            // Bottom Nav Dock sprites & icons
            GodotThemeCatalog.ApplySprite(_rankBtnImg,
                GodotThemeCatalog.GetThemeUiSprite(theme, "common_btn_bg_secondary", "FruitSwipeArt/Sprites/UI/btn_pill_blue"),
                new Color(0.32f, 0.48f, 0.84f, 1f), false);
            GodotThemeCatalog.ApplySprite(_rankIconImg,
                GodotThemeCatalog.GetGodotSprite("common_rank_ranks_detailpage_icon_top1", "common_rank_home_rank_subscript_level_1"),
                Color.white, true);

            GodotThemeCatalog.ApplySprite(_specialBtnImg,
                GodotThemeCatalog.GetThemeUiSprite(theme, "btn_primary_bg_orange", "FruitSwipeArt/Sprites/UI/btn_pill_orange"),
                new Color(0.86f, 0.54f, 0.16f, 1f), false);
            GodotThemeCatalog.ApplySprite(_specialIconImg,
                GodotThemeCatalog.GetGodotSprite("tower_entry_icon", "common_rank_ranks_gift_icon_1"),
                Color.white, true);

            GodotThemeCatalog.ApplySprite(_checkInBtnImg,
                GodotThemeCatalog.GetThemeUiSprite(theme, "btn_primary_bg_purple", "FruitSwipeArt/Sprites/UI/btn_pill_purple"),
                new Color(0.74f, 0.34f, 0.64f, 1f), false);
            GodotThemeCatalog.ApplySprite(_checkInIconImg,
                GodotThemeCatalog.GetGodotSprite("daily_checkin_reward_star", "daily_first_win_checkin_sun_cute"),
                Color.white, true);

            GodotThemeCatalog.ApplySprite(_albumBtnImg,
                GodotThemeCatalog.GetThemeUiSprite(theme, "common_btn_bg_tertiary", "FruitSwipeArt/Sprites/UI/btn_pill_pink"),
                new Color(0.24f, 0.62f, 0.56f, 1f), false);
            GodotThemeCatalog.ApplySprite(_albumIconImg,
                GodotThemeCatalog.GetFlowerSprite(1, theme),
                Color.white, true);

            SetThemeLabel(theme);
        }

        private void Build25HexCovers(RectTransform parent, PolishMaterialRegistry reg)
        {
            var coverSprite = reg != null ? (reg.GetSprite("home_hex_cover_circle") ?? reg.GetSprite("home_hex_cover_triangle")) : null;
            int idx = 0;

            CreateCoverCell(parent, idx++, Vector2.zero, 86f, coverSprite);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f * Mathf.Deg2Rad;
                CreateCoverCell(parent, idx++, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 102f, 84f, coverSprite);
            }
            for (int i = 0; i < 12; i++)
            {
                float a = (i * 30f + 15f) * Mathf.Deg2Rad;
                CreateCoverCell(parent, idx++, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 176f, 78f, coverSprite);
            }
            for (int i = 0; i < 6 && idx < 25; i++)
            {
                float a = (i * 60f + 30f) * Mathf.Deg2Rad;
                CreateCoverCell(parent, idx++, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 218f, 68f, coverSprite);
            }
        }

        private void CreateCoverCell(RectTransform parent, int index, Vector2 pos, float size, Sprite sp)
        {
            var go = new GameObject($"HexCover_{index}", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(size, size);
            var img = go.GetComponent<Image>();
            img.sprite = sp;
            img.color = new Color(0.95f, 0.91f, 0.80f, 0.92f);
            img.raycastTarget = false;
            _hexCovers[index] = img;
        }

        public void SetVisible(bool visible)
        {
            if (_root != null) _root.gameObject.SetActive(visible);
        }

        public void SetThemeLabel(BoardVisualTheme theme)
        {
            if (_themeBtnText != null)
                _themeBtnText.text = theme == BoardVisualTheme.GodotFlower ? "Theme: Hoa" : "Theme: Trái Cây";
        }

        public void Sync(HomeSnapshot snap)
        {
            if (_root == null || snap == null) return;
            _coinsText.text = snap.Coins.ToString();
            _streakText.text = $"Streak {snap.WinStreak}";
            _chapterLabel.text = string.IsNullOrEmpty(snap.ChapterTitle)
                ? $"Chapter {snap.ChapterIndex + 1} - Botanical Garden"
                : snap.ChapterTitle;
            _playBtnLabel.text = $"PLAY LEVEL {snap.CurrentLevel}";
            _hexProgressLabel.text = $"{snap.RevealedHexCount} / {snap.TotalHexCount}";
            _rankBtnLabel.text = $"Rank #{Mathf.Max(1, snap.RankPosition)}";
            _specialBtnLabel.text = snap.SpecialCanClaimReward
                ? "Special Gift!"
                : (snap.SpecialCompleted > 0 ? $"Special ({snap.SpecialCompleted})" : "Special");
            if (_checkInDot != null)
                _checkInDot.SetActive(snap.HasDailyCheckInReady);

            if (_lastChapterIndex != snap.ChapterIndex && _hexPicture != null)
            {
                _lastChapterIndex = snap.ChapterIndex;
                _hexPicture.sprite = GodotThemeCatalog.GetChapterPaintingSprite(snap.ChapterIndex, _theme);
            }

            if (_streakBadge != null)
                _streakBadge.gameObject.SetActive(snap.StreakMultiplier >= 2);

            int revealed = Mathf.Clamp(snap.RevealedHexCount, 0, 25);
            bool animateUnlock = _lastRevealedCount >= 0 && revealed > _lastRevealedCount;
            for (int i = 0; i < 25; i++)
            {
                if (_hexCovers[i] == null) continue;
                if (animateUnlock && i >= _lastRevealedCount && i < revealed)
                {
                    // Godot hex_reveal_effect.gd: keep newly unlocked piece visible for 0.30s flash-shrink & spawn sparkles AT THAT CELL!
                    _hexCovers[i].gameObject.SetActive(true);
                    _hexCovers[i].rectTransform.localScale = Vector3.one;
                    _hexCovers[i].color = new Color(1f, 0.96f, 0.72f, 1f);
                    _hexRevealTimers[i] = 0.32f;
                    if (_worldFxParent != null)
                    {
                        Vector3 localFx = _worldFxParent.InverseTransformPoint(_hexCovers[i].rectTransform.position);
                        localFx.z = 0f;
                        GodotVfxLibrary.SpawnHexCellReveal(_worldFxParent, localFx, 96);
                    }
                }
                else if (_hexRevealTimers[i] <= 0f)
                {
                    _hexCovers[i].gameObject.SetActive(i >= revealed);
                    _hexCovers[i].rectTransform.localScale = Vector3.one;
                    _hexCovers[i].color = new Color(0.95f, 0.91f, 0.80f, 0.92f);
                }
            }
            _lastRevealedCount = revealed;
        }

        private void Update()
        {
            if (_root == null || !_root.gameObject.activeInHierarchy) return;
            _elapsed += Time.unscaledDeltaTime;

            if (_fruitLogoRt != null)
            {
                float logoBob = 1f + 0.022f * Mathf.Sin(_elapsed * 2.2f);
                _fruitLogoRt.localScale = Vector3.one * logoBob;
                _fruitLogoRt.anchoredPosition = new Vector2(0f, 650f + Mathf.Sin(_elapsed * 1.6f) * 5f);
            }

            if (_balloonRt != null)
            {
                _balloonRt.anchoredPosition = new Vector2(Mathf.Sin(_elapsed * 0.7f) * 14f, Mathf.Sin(_elapsed * 1.15f) * 18f);
                _balloonRt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(_elapsed * 0.85f) * 4f);
            }

            float p = Mathf.Repeat(_elapsed * 0.62f, 2.0f) - 0.3f;
            float env = Mathf.Sin(Mathf.Clamp01((p + 0.25f) / 1.5f) * Mathf.PI);
            float breath = 0.5f + 0.5f * Mathf.Sin(_elapsed * 2.2f);

            if (_playSweepMat != null)
            {
                _playSweepMat.SetFloat("_Progress", p);
                _playSweepMat.SetFloat("_Envelope", env);
                _playSweepMat.SetFloat("_Breath", breath);
            }
            if (_playRimMat != null)
            {
                _playRimMat.SetFloat("_RimProgress", Mathf.Repeat(_elapsed * 0.35f, 1f));
                _playRimMat.SetFloat("_RimEnvelope", 0.92f);
                _playRimMat.SetFloat("_Breath", breath);
            }
            if (_streakBadge != null && _streakBadge.gameObject.activeSelf)
            {
                _streakBadge.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(_elapsed * 4.5f) * 9f);
            }

            // Step newly unlocked Hex cover dissolve animations (Godot COVER_HIDE_SEC = 0.30s)
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < 25; i++)
            {
                if (_hexRevealTimers[i] <= 0f || _hexCovers[i] == null) continue;
                _hexRevealTimers[i] = Mathf.Max(0f, _hexRevealTimers[i] - dt);
                float u = 1f - _hexRevealTimers[i] / 0.32f;
                float s = u < 0.25f ? Mathf.Lerp(1f, 1.18f, u / 0.25f) : Mathf.Lerp(1.18f, 0.05f, (u - 0.25f) / 0.75f);
                _hexCovers[i].rectTransform.localScale = Vector3.one * s;
                _hexCovers[i].color = new Color(1f, 0.96f, 0.72f, 1f - u);
                if (_hexRevealTimers[i] <= 0f)
                {
                    _hexCovers[i].gameObject.SetActive(false);
                    _hexCovers[i].rectTransform.localScale = Vector3.one;
                }
            }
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

        private static RectTransform CreatePill(string name, Transform parent, Vector2 topLeft, Vector2 size, out Image img)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = topLeft;
            rt.sizeDelta = size;
            img = go.GetComponent<Image>();
            return rt;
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

        private static TMP_Text CreateDockButton(string name, Transform parent, Vector2 bottomLeft, Vector2 size, string label, Action onClick, out Image bgImg, out Image iconImg)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(CommonButtonMotion));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = bottomLeft;
            rt.sizeDelta = size;
            bgImg = go.GetComponent<Image>();
            go.GetComponent<Button>().onClick.AddListener(() => onClick?.Invoke());
            iconImg = CreateChildIcon("Icon", rt, new Vector2(0f, 22f), new Vector2(56f, 56f));
            var tmp = CreateTmp("Lbl", rt, new Vector2(0f, -32f), new Vector2(size.x - 16f, 44f), label, 24, Color.white, true);
            return tmp;
        }

        private static TMP_Text CreateTmp(string name, Transform parent, Vector2 pos, Vector2 size, string text, float fontSize, Color color, bool outlined = false)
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
                    _cachedOutlineMat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.22f);
                    _cachedOutlineMat.SetColor(ShaderUtilities.ID_OutlineColor, new Color32(34, 20, 10, 240));
                    _cachedOutlineMat.SetFloat(ShaderUtilities.ID_FaceDilate, 0.06f);
                }
                tmp.fontSharedMaterial = _cachedOutlineMat;
            }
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
