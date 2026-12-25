using System;
using System.Collections;
using SortStreak.Ads;
using SortStreak.Polish;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace SortStreak.Modern
{
    /// <summary>
    /// Full-screen Splash / Loading Screen & Flash Ad (AOA) Backdrop:
    /// - Uses loading_bg.png (Gemini_Generated_Image_54c2acd7ce270e98.png) edge-to-edge on ALL aspect ratios (21:9..4:3).
    /// - Displays floating Fruit Streak logo in the sky, smooth glossy loading bar, and localized sleep tip
    ///   ("Dành 30 phút chơi mỗi ngày sẽ giúp bạn có giấc ngủ ngon và sâu hơn" in active language).
    /// - Coordinates with GodotAdManager App Open (Flash) Ads on launch & resume so flash ads always sit cleanly on this loading art.
    /// </summary>
    public sealed class ModernLoadingView : MonoBehaviour
    {
        public const string LoadingBgResourcePath = GodotThemeCatalog.LoadingBackgroundPath;
        private const string LogoResourcePath = "FruitSwipeArt/Sprites/UI/game_logo";
        private const string CardBgResourcePath = "FruitSwipeArt/Sprites/UI/Loading/loading_card_bg";
        private const string BarTrackResourcePath = "FruitSwipeArt/Sprites/UI/Loading/loading_bar_track";
        private const string BarFillResourcePath = "FruitSwipeArt/Sprites/UI/Loading/loading_bar_fill";

        private RectTransform _root;
        private CanvasGroup _group;
        private Image _bgImg;
        private AspectRatioFitter _bgFitter;
        private RectTransform _logoRt;
        private RectTransform _bottomContainer;
        private RectTransform _barFillRt;
        private TMP_Text _loadingText;
        private TMP_Text _tipText;
        private GameObject _progressGroupGo;

        private Coroutine _bootRoutine;
        private Coroutine _fadeRoutine;
        private bool _isBooting;
        private bool _flashBackdropActive;
        private float _elapsed;
        private float _progress;
        private Rect _lastSafeArea;
        private Vector2 _lastScreenSize;
        private Vector2 _lastCanvasSize;
        private static Material _cachedTipOutlineMat;

        public bool IsVisible => _root != null && _root.gameObject.activeSelf;

        public void Build(Transform canvasParent)
        {
            if (_root != null) return;

            var go = new GameObject("ModernLoadingView", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            go.transform.SetParent(canvasParent, false);
            _root = go.GetComponent<RectTransform>();
            _root.anchorMin = Vector2.zero;
            _root.anchorMax = Vector2.one;
            _root.offsetMin = Vector2.zero;
            _root.offsetMax = Vector2.zero;
            _group = go.GetComponent<CanvasGroup>();
            _group.blocksRaycasts = true;
            // Sky-blue fallback matches top of loading_bg so there is never a black flash
            var rootBg = go.GetComponent<Image>();
            rootBg.color = new Color(0.23f, 0.65f, 0.96f, 1f);
            rootBg.raycastTarget = true;

            // 1. Full-bleed edge-to-edge loading art (AspectRatioFitter EnvelopeParent -> zero stretching or black bars!)
            var bgGo = new GameObject("LoadingBgArt", typeof(RectTransform), typeof(Image), typeof(AspectRatioFitter));
            bgGo.transform.SetParent(_root, false);
            var bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            _bgImg = bgGo.GetComponent<Image>();
            _bgImg.raycastTarget = false;
            var bgSp = GodotThemeCatalog.LoadResourceSprite(LoadingBgResourcePath);
            if (bgSp != null)
            {
                _bgImg.sprite = bgSp;
                _bgImg.color = Color.white;
            }
            else
            {
                _bgImg.color = new Color(0.23f, 0.65f, 0.96f, 1f);
            }
            _bgFitter = bgGo.GetComponent<AspectRatioFitter>();
            _bgFitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            _bgFitter.aspectRatio = bgSp != null && bgSp.rect.height > 1f ? (bgSp.rect.width / bgSp.rect.height) : (9f / 16f);

            // 2. Game Logo floating heroically in the clear blue sky
            var logoGo = new GameObject("LoadingLogo", typeof(RectTransform), typeof(Image));
            logoGo.transform.SetParent(_root, false);
            _logoRt = logoGo.GetComponent<RectTransform>();
            _logoRt.anchorMin = new Vector2(0.5f, 1f);
            _logoRt.anchorMax = new Vector2(0.5f, 1f);
            _logoRt.pivot = new Vector2(0.5f, 1f);
            _logoRt.anchoredPosition = new Vector2(0f, -120f);
            _logoRt.sizeDelta = new Vector2(820f, 530f);
            var logoImg = logoGo.GetComponent<Image>();
            logoImg.raycastTarget = false;
            logoImg.preserveAspect = true;
            var logoSp = GodotThemeCatalog.LoadResourceSprite(LogoResourcePath);
            if (logoSp != null)
            {
                logoImg.sprite = logoSp;
                logoImg.color = Color.white;
            }
            else
            {
                logoGo.SetActive(false);
            }

            // 3. Bottom Loading Bar + Localized Sleep Tip (resting cleanly over the sunny grass with SafeArea clearance)
            var botGo = new GameObject("BottomCluster", typeof(RectTransform));
            botGo.transform.SetParent(_root, false);
            _bottomContainer = botGo.GetComponent<RectTransform>();
            _bottomContainer.anchorMin = new Vector2(0.5f, 0f);
            _bottomContainer.anchorMax = new Vector2(0.5f, 0f);
            _bottomContainer.pivot = new Vector2(0.5f, 0f);
            _bottomContainer.anchoredPosition = new Vector2(0f, 88f);
            _bottomContainer.sizeDelta = new Vector2(960f, 290f);

            // Rounded 3D gold-rimmed glass card behind tip + progress bar
            var cardGo = new GameObject("TipCardBg", typeof(RectTransform), typeof(Image));
            cardGo.transform.SetParent(_bottomContainer, false);
            var cardRt = cardGo.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0f);
            cardRt.anchorMax = new Vector2(0.5f, 0f);
            cardRt.pivot = new Vector2(0.5f, 0f);
            cardRt.anchoredPosition = new Vector2(0f, 10f);
            cardRt.sizeDelta = new Vector2(920f, 260f);
            var cardImg = cardGo.GetComponent<Image>();
            var cardSp = GodotThemeCatalog.LoadResourceSprite(CardBgResourcePath);
            if (cardSp != null)
            {
                cardImg.sprite = cardSp;
                cardImg.type = Image.Type.Sliced;
                cardImg.fillCenter = true;
                cardImg.color = Color.white;
            }
            else
            {
                cardImg.color = new Color(0.11f, 0.22f, 0.08f, 0.56f);
            }
            cardImg.raycastTarget = false;

            // Progress bar cluster
            _progressGroupGo = new GameObject("ProgressGroup", typeof(RectTransform));
            _progressGroupGo.transform.SetParent(cardRt, false);
            var pgRt = _progressGroupGo.GetComponent<RectTransform>();
            pgRt.anchorMin = new Vector2(0.5f, 1f);
            pgRt.anchorMax = new Vector2(0.5f, 1f);
            pgRt.pivot = new Vector2(0.5f, 1f);
            pgRt.anchoredPosition = new Vector2(0f, -18f);
            pgRt.sizeDelta = new Vector2(780f, 104f);

            _loadingText = CreateTmp("LoadingLabel", pgRt, new Vector2(0f, 28f), new Vector2(720f, 40f),
                GodotLocalization.LoadingLabel, 28, new Color(1f, 0.98f, 0.88f, 1f), true);

            // Outer 3D gold-rimmed gently-rounded rectangular bar track (760x56)
            var barBgGo = new GameObject("BarTrack", typeof(RectTransform), typeof(Image));
            barBgGo.transform.SetParent(pgRt, false);
            var barBgRt = barBgGo.GetComponent<RectTransform>();
            barBgRt.anchorMin = new Vector2(0.5f, 0f);
            barBgRt.anchorMax = new Vector2(0.5f, 0f);
            barBgRt.pivot = new Vector2(0.5f, 0f);
            barBgRt.anchoredPosition = new Vector2(0f, 2f);
            barBgRt.sizeDelta = new Vector2(760f, 56f);
            var barBgImg = barBgGo.GetComponent<Image>();
            var trackTex = Resources.Load<Texture2D>(BarTrackResourcePath);
            if (trackTex != null)
            {
                barBgImg.sprite = Sprite.Create(trackTex, new Rect(0, 0, trackTex.width, trackTex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(18, 18, 18, 18));
                barBgImg.type = Image.Type.Sliced;
                barBgImg.fillCenter = true;
                barBgImg.color = Color.white;
            }
            else
            {
                barBgImg.color = new Color(0.24f, 0.14f, 0.05f, 0.88f);
            }
            barBgImg.raycastTarget = false;

            // Inner flush fill area snug right inside the 4px gold rim (752x48 -> ZERO gap!)
            var clipGo = new GameObject("BarClip", typeof(RectTransform));
            clipGo.transform.SetParent(barBgRt, false);
            var clipRt = clipGo.GetComponent<RectTransform>();
            clipRt.anchorMin = Vector2.zero;
            clipRt.anchorMax = Vector2.one;
            clipRt.offsetMin = new Vector2(4f, 4f);
            clipRt.offsetMax = new Vector2(-4f, -4f);

            var fillGo = new GameObject("BarFill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(clipRt, false);
            _barFillRt = fillGo.GetComponent<RectTransform>();
            _barFillRt.anchorMin = new Vector2(0f, 0f);
            _barFillRt.anchorMax = new Vector2(0.08f, 1f);
            _barFillRt.offsetMin = Vector2.zero;
            _barFillRt.offsetMax = Vector2.zero;
            var fillImg = fillGo.GetComponent<Image>();
            fillImg.raycastTarget = false;
            var fillTex = Resources.Load<Texture2D>(BarFillResourcePath);
            if (fillTex != null)
            {
                fillImg.sprite = Sprite.Create(fillTex, new Rect(0, 0, fillTex.width, fillTex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(14, 14, 14, 14));
                fillImg.type = Image.Type.Sliced;
                fillImg.fillCenter = true;
                fillImg.pixelsPerUnitMultiplier = 1f;
                fillImg.color = Color.white;
            }
            else
            {
                fillImg.color = new Color(0.32f, 0.86f, 0.24f, 1f);
            }

            // Localized Sleep Tip text ("Dành 30 phút chơi mỗi ngày sẽ giúp bạn có giấc ngủ ngon và sâu hơn")
            _tipText = CreateTmp("SleepTipText", cardRt, new Vector2(0f, -58f), new Vector2(850f, 108f),
                GodotLocalization.LoadingSleepTip, 30, Color.white, true);
            _tipText.textWrappingMode = TextWrappingModes.Normal;
            _tipText.enableAutoSizing = true;
            _tipText.fontSizeMin = 21f;
            _tipText.fontSizeMax = 32f;

            GodotLocalization.OnLocaleChanged += HandleLocaleChanged;
            ApplySafeAreaLayout(true);
            _root.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            GodotLocalization.OnLocaleChanged -= HandleLocaleChanged;
        }

        private void HandleLocaleChanged(string _)
        {
            RefreshLocalizedTexts();
        }

        public void RefreshLocalizedTexts()
        {
            if (_tipText != null) _tipText.text = GodotLocalization.LoadingSleepTip;
            if (_loadingText != null) _loadingText.text = GodotLocalization.LoadingLabel;
        }

        /// <summary>
        /// Runs the startup Loading Screen & coordinates with AdMob App Open (Flash) Ad before revealing Home.
        /// </summary>
        public void RunBootSequence(int currentLevel, Action onFinished = null)
        {
            if (_root == null)
            {
                onFinished?.Invoke();
                return;
            }
            if (_bootRoutine != null) StopCoroutine(_bootRoutine);
            if (_fadeRoutine != null) StopCoroutine(_fadeRoutine);

            _isBooting = true;
            _progress = 0.05f;
            RefreshLocalizedTexts();
            ApplySafeAreaLayout(true);
            _root.SetAsLastSibling();
            _root.gameObject.SetActive(true);
            _group.alpha = 1f;
            _group.blocksRaycasts = true;
            if (_progressGroupGo != null) _progressGroupGo.SetActive(true);
            SetBarProgress(_progress);

            _bootRoutine = StartCoroutine(BootAndFlashAdRoutine(currentLevel, onFinished));
        }

        /// <summary>
        /// Called by GodotAdManager.OnAoaBackdropRequested so Flash Ads (launch or resume)
        /// ALWAYS appear backed by this loading art (flash ads = loading image).
        /// </summary>
        public void SetFlashBackdropVisible(bool visible)
        {
            if (_root == null) return;
            _flashBackdropActive = visible;
            if (_isBooting) return; // Boot routine already controls visibility

            if (visible)
            {
                if (_fadeRoutine != null) { StopCoroutine(_fadeRoutine); _fadeRoutine = null; }
                RefreshLocalizedTexts();
                ApplySafeAreaLayout(true);
                _root.SetAsLastSibling();
                _root.gameObject.SetActive(true);
                _group.alpha = 1f;
                _group.blocksRaycasts = true;
                if (_progressGroupGo != null) _progressGroupGo.SetActive(false);
            }
            else if (_root.gameObject.activeSelf)
            {
                if (_fadeRoutine != null) StopCoroutine(_fadeRoutine);
                _fadeRoutine = StartCoroutine(FadeOutAndHide(0.24f));
            }
        }

        private IEnumerator BootAndFlashAdRoutine(int currentLevel, Action onFinished)
        {
            // Wait until Unity's engine splash screen has completely finished before starting the visible bar!
            // Without this, Unity Personal's ~1.5s splash eats Phase 1 & half of Phase 2 while hidden behind the splash.
            _progress = 0.08f;
            SetBarProgress(_progress);
            float splashGuard = 0f;
            while (!SplashScreen.isFinished && splashGuard < 4.5f)
            {
                splashGuard += Mathf.Min(0.05f, Time.unscaledDeltaTime);
                yield return null;
            }
            // Wait 1 clean frame after splash handoff so first-frame delta spike never jumps the bar
            yield return null;

            // Smooth visible 2.50s scripted curve (0.65s snappy burst -> 1.60s gradual decelerating creep -> 0.25s finish):
            // Phase 1: Fast snappy burst 8% -> 75% (0.65s, Cubic Out)
            const float burstDur = 0.65f;
            float t = 0f;
            while (t < burstDur)
            {
                t += Mathf.Min(0.033f, Time.unscaledDeltaTime);
                float u = Mathf.Clamp01(t / burstDur);
                float ease = 1f - Mathf.Pow(1f - u, 3f);
                _progress = Mathf.Lerp(0.08f, 0.75f, ease);
                SetBarProgress(_progress);
                yield return null;
            }
            _progress = 0.75f;
            SetBarProgress(_progress);

            // Phase 2: Gradual decelerating climb 75% -> 99% (1.60s) while Firebase + AdMob finish warming up
            const float creepDur = 1.60f;
            t = 0f;
            while (t < creepDur)
            {
                t += Mathf.Min(0.033f, Time.unscaledDeltaTime);
                float u = Mathf.Clamp01(t / creepDur);
                float ease = 1f - Mathf.Pow(1f - u, 2.4f);
                _progress = Mathf.Lerp(0.75f, 0.99f, ease);
                SetBarProgress(_progress);
                yield return null;
            }
            _progress = 0.99f;
            SetBarProgress(_progress);

            // Phase 2b: Coordinate App Open Flash Ad per Ads/ads.txt Section 1 (returns immediately if skipped)
            bool flashAdDone = false;
            GodotAdManager.Instance.TryShowAppOpenOnLaunch(currentLevel, () => flashAdDone = true, maxWaitSec: 3.5f);
            while (!flashAdDone)
                yield return null;

            // Phase 3: Crisp snap 99% -> 100% (0.25s -> total 2.50s visible) and fade smoothly into game
            const float finishDur = 0.25f;
            t = 0f;
            while (t < finishDur)
            {
                t += Mathf.Min(0.033f, Time.unscaledDeltaTime);
                SetBarProgress(Mathf.Lerp(0.99f, 1f, Mathf.Clamp01(t / finishDur)));
                yield return null;
            }
            SetBarProgress(1f);

            _isBooting = false;
            _bootRoutine = null;
            onFinished?.Invoke();
            if (!_flashBackdropActive)
                yield return FadeOutAndHide(0.28f);
        }

        private IEnumerator FadeOutAndHide(float dur)
        {
            if (_group == null || _root == null) yield break;
            float startAlpha = _group.alpha;
            float t = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                _group.alpha = Mathf.Lerp(startAlpha, 0f, Mathf.Clamp01(t / dur));
                yield return null;
            }
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _root.gameObject.SetActive(false);
            _fadeRoutine = null;
        }

        private void SetBarProgress(float p)
        {
            if (_barFillRt == null) return;
            float clamped = Mathf.Clamp(p, 0.08f, 1f);
            _barFillRt.anchorMax = new Vector2(clamped, 1f);
            if (_loadingText != null)
            {
                int pct = Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(p) * 100f), 0, 100);
                _loadingText.text = $"{GodotLocalization.LoadingLabel} {pct}%";
            }
        }

        private void ApplySafeAreaLayout(bool force = false)
        {
            if (_root == null) return;
            Vector2 curScreen = new Vector2(Screen.width, Screen.height);
            Vector2 curCanvas = _root.rect.size;
            Rect curSafe = Screen.safeArea;
            if (!force && curScreen == _lastScreenSize && curCanvas == _lastCanvasSize && curSafe == _lastSafeArea) return;
            _lastScreenSize = curScreen;
            _lastCanvasSize = curCanvas;
            _lastSafeArea = curSafe;

            UiViewportMetrics.GetSafeInsets(_root, out float cw, out _, out float topSafe, out float botSafe, out _, out _);
            if (_logoRt != null)
            {
                // Always size heroically relative to logical canvas width (>= 1080), matching exact 1024x663 logo aspect!
                float refW = Mathf.Max(UiViewportMetrics.ReferenceWidth, cw);
                float logoW = Mathf.Clamp(refW * 0.78f, 740f, 880f);
                _logoRt.sizeDelta = new Vector2(logoW, logoW * (663f / 1024f));
                _logoRt.anchoredPosition = new Vector2(0f, -110f - topSafe);
            }
            if (_bottomContainer != null)
            {
                float clusterW = Mathf.Min(960f, Mathf.Max(UiViewportMetrics.ReferenceWidth, cw) - 48f);
                _bottomContainer.sizeDelta = new Vector2(clusterW, 280f);
                _bottomContainer.anchoredPosition = new Vector2(0f, 16f + botSafe);
            }
        }

        private void Update()
        {
            if (_root == null || !_root.gameObject.activeInHierarchy) return;
            ApplySafeAreaLayout();
            _elapsed += Time.unscaledDeltaTime;
            if (_logoRt != null && _logoRt.gameObject.activeSelf)
            {
                UiViewportMetrics.GetSafeInsets(_root, out _, out _, out float topSafe, out _, out _, out _);
                _logoRt.anchoredPosition = new Vector2(0f, -110f - topSafe + Mathf.Sin(_elapsed * 1.8f) * 8f);
            }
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
                if (_cachedTipOutlineMat == null)
                {
                    _cachedTipOutlineMat = new Material(tmp.font.material);
                    _cachedTipOutlineMat.EnableKeyword("OUTLINE_ON");
                    _cachedTipOutlineMat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.22f);
                    _cachedTipOutlineMat.SetColor(ShaderUtilities.ID_OutlineColor, new Color32(24, 42, 14, 245));
                    _cachedTipOutlineMat.SetFloat(ShaderUtilities.ID_FaceDilate, 0.05f);
                }
                tmp.fontSharedMaterial = _cachedTipOutlineMat;
            }
            return tmp;
        }
    }
}
