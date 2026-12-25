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
    /// - Displays a localized tip signed with the Fruit Streak logo above the orchard
    ///   ("Dành 30 phút chơi mỗi ngày sẽ giúp bạn có giấc ngủ ngon và sâu hơn" in active language).
    /// - Coordinates with GodotAdManager App Open (Flash) Ads on launch & resume so flash ads always sit cleanly on this loading art.
    /// </summary>
    public sealed class ModernLoadingView : MonoBehaviour
    {
        public const string LoadingBgResourcePath = GodotThemeCatalog.LoadingBackgroundPath;
        private const string LogoResourcePath = "FruitSwipeArt/Sprites/UI/game_logo";
        private const int BarHeight = 76;
        private const int Rim = 10;

        private RectTransform _root;
        private CanvasGroup _group;
        private Image _bgImg;
        private AspectRatioFitter _bgFitter;
        private RectTransform _quoteRt;
        private RectTransform _bottomContainer;
        private RectTransform _barFillRt;
        private Sprite _trackSprite, _fillSprite;
        private TMP_Text _tipText;

        private Coroutine _bootRoutine;
        private Coroutine _fadeRoutine;
        private bool _isBooting;
        private bool _flashBackdropActive;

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

            // Keep the localized message and its signature together in the sky.
            _quoteRt = new GameObject("LoadingQuote", typeof(RectTransform)).GetComponent<RectTransform>();
            _quoteRt.SetParent(_root, false);
            _quoteRt.anchorMin = _quoteRt.anchorMax = _quoteRt.pivot = new Vector2(.5f, 1f);
            _tipText = CreateTmp("SleepTipText", _quoteRt, Vector2.zero, Vector2.zero,
                GodotLocalization.LoadingSleepTip, 50, Color.white, true);
            _tipText.rectTransform.anchorMin = Vector2.zero;
            _tipText.rectTransform.anchorMax = Vector2.one;
            _tipText.alignment = TextAlignmentOptions.BottomLeft;
            _tipText.textWrappingMode = TextWrappingModes.Normal;
            _tipText.enableAutoSizing = true;
            _tipText.fontSizeMin = 22f;
            _tipText.fontSizeMax = 50f;
            _tipText.lineSpacing = 8f;

            var logoSp = GodotThemeCatalog.LoadResourceSprite(LogoResourcePath);
            if (logoSp != null)
            {
                var logo = new GameObject("LoadingLogo", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                logo.transform.SetParent(_quoteRt, false);
                logo.sprite = logoSp;
                logo.raycastTarget = false;
                logo.preserveAspect = true;
                var rt = logo.rectTransform;
                rt.anchorMin = rt.anchorMax = Vector2.right;
                rt.pivot = Vector2.one;
                rt.anchoredPosition = new Vector2(0f, -24f);
                rt.sizeDelta = new Vector2(262f, 170f);
                var dash = CreateTmp("SignatureDash", rt, Vector2.zero, new Vector2(52f, 62f), "–", 46f, Color.white, true);
                dash.rectTransform.anchorMin = dash.rectTransform.anchorMax = new Vector2(0f, .5f);
                dash.rectTransform.anchoredPosition = new Vector2(-40f, 0f);
            }

            var progress = new GameObject("ProgressGroup", typeof(RectTransform), typeof(Image));
            _bottomContainer = progress.GetComponent<RectTransform>();
            _bottomContainer.SetParent(_root, false);
            _bottomContainer.anchorMin = _bottomContainer.anchorMax = _bottomContainer.pivot = new Vector2(.5f, 0f);
            var track = progress.GetComponent<Image>();
            _trackSprite = CreateBarSprite(BarHeight, Rim, new Color32(40, 63, 94, 255), new Color32(30, 46, 73, 255));
            track.sprite = _trackSprite;
            track.type = Image.Type.Sliced;
            track.raycastTarget = false;
            var shadow = progress.AddComponent<Shadow>();
            shadow.effectColor = new Color32(39, 47, 44, 68);
            shadow.effectDistance = new Vector2(0f, -5f);

            var inner = new GameObject("BarInterior", typeof(RectTransform)).GetComponent<RectTransform>();
            inner.SetParent(_bottomContainer, false);
            inner.anchorMin = Vector2.zero;
            inner.anchorMax = Vector2.one;
            inner.offsetMin = Vector2.one * Rim;
            inner.offsetMax = -inner.offsetMin;
            var fill = new GameObject("BarFill", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            _barFillRt = fill.rectTransform;
            _barFillRt.SetParent(inner, false);
            _barFillRt.anchorMin = Vector2.zero;
            _barFillRt.anchorMax = Vector2.one;
            _barFillRt.sizeDelta = Vector2.zero;
            _fillSprite = CreateBarSprite(BarHeight - 2 * Rim, 0, new Color32(0, 170, 23, 255), new Color32(27, 226, 42, 255));
            fill.sprite = _fillSprite;
            fill.type = Image.Type.Sliced;
            fill.raycastTarget = false;
            GodotLocalization.OnLocaleChanged += HandleLocaleChanged;
            ApplySafeAreaLayout(true);
            _root.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            GodotLocalization.OnLocaleChanged -= HandleLocaleChanged;
            foreach (var sprite in new[] { _trackSprite, _fillSprite })
            {
                if (sprite == null) continue;
                Destroy(sprite.texture);
                Destroy(sprite);
            }
        }

        private void HandleLocaleChanged(string _)
        {
            RefreshLocalizedTexts();
        }

        public void RefreshLocalizedTexts()
        {
            if (_tipText != null) _tipText.text = GodotLocalization.LoadingSleepTip;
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
            _bottomContainer.gameObject.SetActive(true);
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
                _bottomContainer.gameObject.SetActive(false);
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
        }

        // Only the middle strip stretches, so both ends stay round as progress advances.
        internal static Sprite CreateBarSprite(int height, int rim, Color bottom, Color top)
        {
            int width = height + 2;
            float radius = height * .5f;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                Color row = Color.Lerp(bottom, top, Mathf.InverseLerp(rim, height - rim, y + .5f));
                for (int x = 0; x < width; x++)
                {
                    float dx = Mathf.Max(0, Mathf.Abs(x + .5f - width * .5f) - 1f);
                    float dy = y + .5f - radius;
                    float inside = radius - Mathf.Sqrt(dx * dx + dy * dy);
                    Color color = rim > 0 ? Color.Lerp(Color.white, row, inside - rim + .5f) : row;
                    color.a = Mathf.Clamp01(inside + .5f);
                    pixels[y * width + x] = color;
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, width, height), Vector2.one * .5f,
                100f, 0, SpriteMeshType.FullRect, new Vector4(radius, 0, radius, 0));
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

            UiViewportMetrics.GetSafeInsets(_root, out float cw, out float ch, out float topSafe,
                out float botSafe, out float leftSafe, out float rightSafe);
            float center = (leftSafe - rightSafe) * .5f;
            float usableWidth = cw - leftSafe - rightSafe;
            _quoteRt.sizeDelta = new Vector2(Mathf.Min(960f, usableWidth * .86f), 166f);
            _quoteRt.anchoredPosition = new Vector2(center, -Mathf.Max(topSafe + 32f, ch * .092f));
            // Follow the lawn in the centered artwork when EnvelopeParent crops it on tablets.
            float artHeight = Mathf.Max(ch, cw / _bgFitter.aspectRatio);
            float lawnY = ch * .5f - artHeight * .325f;
            _bottomContainer.sizeDelta = new Vector2(Mathf.Min(1020f, usableWidth * .865f), BarHeight);
            _bottomContainer.anchoredPosition = new Vector2(center, Mathf.Max(botSafe + 16f, lawnY - BarHeight * .5f));
        }

        private void Update()
        {
            if (_root != null && _root.gameObject.activeInHierarchy) ApplySafeAreaLayout();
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
                    _cachedTipOutlineMat.EnableKeyword("UNDERLAY_ON");
                    _cachedTipOutlineMat.SetColor(ShaderUtilities.ID_UnderlayColor, new Color32(15, 60, 109, 180));
                    _cachedTipOutlineMat.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -.65f);
                    _cachedTipOutlineMat.SetFloat(ShaderUtilities.ID_UnderlaySoftness, .35f);
                    _cachedTipOutlineMat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.16f);
                    _cachedTipOutlineMat.SetColor(ShaderUtilities.ID_OutlineColor, new Color32(26, 83, 132, 230));
                    _cachedTipOutlineMat.SetFloat(ShaderUtilities.ID_FaceDilate, 0.05f);
                }
                tmp.fontSharedMaterial = _cachedTipOutlineMat;
            }
            return tmp;
        }
    }
}
