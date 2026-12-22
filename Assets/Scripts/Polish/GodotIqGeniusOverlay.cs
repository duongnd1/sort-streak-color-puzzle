using System;
using Spine.Unity;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SortStreak.Polish
{
    /// <summary>
    /// 1:1 port of Godot iq_genius_feedback.gd:
    /// Plays as its OWN dedicated pre-finish celebration step (TOTAL_SECONDS = 2.2s, fade 2.0s..2.2s)
    /// so IQ GENIUS NEVER overlaps the Finish Cart!
    /// - FruitSwipeArt theme: custom glossy 3D Strawberry Scholar mascot (iq_genius_fruit.png, ZERO flowers)
    ///   with glowing golden rays, lightbulb pulse, sparkles, and bold golden IQ GENIUS! title.
    /// - GodotFlower theme: authentic Godot iq_genius Spine ("enter" animation).
    /// </summary>
    public sealed class GodotIqGeniusOverlay : MonoBehaviour
    {
        public const float TotalSeconds = 2.20f;
        public const float FadeStartSeconds = 1.96f;
        public const float FadeSeconds = TotalSeconds - FadeStartSeconds;

        private RectTransform _root;
        private CanvasGroup _cg;
        private Image _raysImg;
        private Image _coreImg;
        private RectTransform _fruitContentRt;
        private Image _fruitMascotImg;
        private Image _bulbAuraImg;
        private RectTransform _titleRt;
        private TMP_Text _titleTmp;
        private TMP_Text _scoreBadgeTmp;
        private SkeletonGraphic _flowerIqSpine;
        private readonly Image[] _stars = new Image[6];
        private readonly Vector2[] _starDirs =
        {
            new Vector2(-260f,  195f), new Vector2( 255f,  210f),
            new Vector2(-290f,  -45f), new Vector2( 290f,  -35f),
            new Vector2(-180f,  270f), new Vector2( 195f,  265f)
        };

        private BoardVisualTheme _theme = BoardVisualTheme.FruitSwipeArt;
        private bool _playing;
        private float _elapsed;
        private Action _onCompleted;

        public bool IsPlaying => _playing;

        public static GodotIqGeniusOverlay Create(Transform parent)
        {
            var go = new GameObject("GodotIqGeniusOverlay", typeof(RectTransform), typeof(CanvasGroup), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var ov = go.AddComponent<GodotIqGeniusOverlay>();
            ov.Build(rt);
            return ov;
        }

        private void Build(RectTransform rt)
        {
            _root = rt;
            _cg = GetComponent<CanvasGroup>();
            var dim = GetComponent<Image>();
            dim.color = new Color(0.05f, 0.09f, 0.16f, 0.84f);

            // Allow quick tap-to-skip after 0.55s so impatient players never feel blocked
            var btn = GetComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() =>
            {
                if (_playing && _elapsed >= 0.55f && _elapsed < FadeStartSeconds)
                    _elapsed = FadeStartSeconds;
            });

            var reg = PolishMaterialRegistry.Instance;

            // Spinning golden rays + breathing warm core behind mascot
            _raysImg = CreateImg("Rays", _root, new Vector2(0f, 65f), new Vector2(860f, 860f),
                reg != null ? reg.GetSprite("reward_glow_rays") : null);
            _raysImg.color = new Color(1f, 0.90f, 0.55f, 0.72f);

            _coreImg = CreateImg("Core", _root, new Vector2(0f, 65f), new Vector2(560f, 560f),
                reg != null ? reg.GetSprite("reward_glow_core") : null);
            _coreImg.color = new Color(1f, 0.94f, 0.72f, 0.85f);

            // Fruit theme mascot container (Strawberry Scholar in woven basket, ZERO flowers!)
            var fcGo = new GameObject("FruitMascotGroup", typeof(RectTransform));
            fcGo.transform.SetParent(_root, false);
            _fruitContentRt = fcGo.GetComponent<RectTransform>();
            _fruitContentRt.anchoredPosition = new Vector2(0f, 75f);
            _fruitContentRt.sizeDelta = new Vector2(640f, 680f);

            _bulbAuraImg = CreateImg("BulbAura", _fruitContentRt, new Vector2(-148f, 185f), new Vector2(210f, 210f),
                reg != null ? reg.GetSprite("reward_glow_core") : null);
            _bulbAuraImg.color = new Color(1f, 0.88f, 0.35f, 0.78f);

            var mascotSp = GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/UI/Finish/iq_genius_fruit");
            _fruitMascotImg = CreateImg("StrawberryScholar", _fruitContentRt, Vector2.zero, new Vector2(580f, 640f), mascotSp);

            // Orbiting celebration stars
            Sprite starSp = GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/VFX/part_sparkle_4pt")
                ?? (reg != null ? reg.GetSprite("et_star_003") : null);
            for (int i = 0; i < _stars.Length; i++)
            {
                _stars[i] = CreateImg("Star_" + i, _fruitContentRt, _starDirs[i], new Vector2(44f, 44f), starSp);
                _stars[i].color = new Color(1f, 0.94f, 0.50f, 0f);
            }

            // Flower theme Spine (original Godot iq_genius)
            _flowerIqSpine = GodotSpineHelper.SpawnUI("iq_genius", _root, new Vector2(0f, 40f), 0.92f, "enter", false);
            if (_flowerIqSpine != null) _flowerIqSpine.gameObject.SetActive(false);

            // Bold Golden "IQ GENIUS!" Title cleanly positioned below the pedestal
            var tGo = new GameObject("IqTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
            tGo.transform.SetParent(_root, false);
            _titleRt = tGo.GetComponent<RectTransform>();
            _titleRt.anchoredPosition = new Vector2(0f, -260f);
            _titleRt.sizeDelta = new Vector2(880f, 140f);
            _titleTmp = tGo.GetComponent<TextMeshProUGUI>();
            if (reg != null && reg.primaryFont != null) _titleTmp.font = reg.primaryFont;
            _titleTmp.text = "IQ GENIUS!";
            _titleTmp.fontSize = 92f;
            _titleTmp.fontStyle = FontStyles.Bold;
            _titleTmp.alignment = TextAlignmentOptions.Center;
            _titleTmp.enableVertexGradient = true;
            _titleTmp.colorGradient = new VertexGradient(
                new Color(1.00f, 0.98f, 0.68f, 1f),
                new Color(1.00f, 0.98f, 0.68f, 1f),
                new Color(1.00f, 0.66f, 0.08f, 1f),
                new Color(1.00f, 0.66f, 0.08f, 1f));
            _titleTmp.outlineWidth = 0.28f;
            _titleTmp.outlineColor = new Color32(102, 42, 6, 255);
            _titleTmp.raycastTarget = false;
            var iqCurve = tGo.AddComponent<GodotCurvedTitleTMP>();
            iqCurve.arcHeight = 20f;
            iqCurve.maxHalfSpan = 340f;

            // Round IQ pill subtitle
            var sGo = new GameObject("IqScoreBadge", typeof(RectTransform), typeof(TextMeshProUGUI));
            sGo.transform.SetParent(_titleRt, false);
            var srt = sGo.GetComponent<RectTransform>();
            srt.anchoredPosition = new Vector2(0f, -76f);
            srt.sizeDelta = new Vector2(460f, 64f);
            _scoreBadgeTmp = sGo.GetComponent<TextMeshProUGUI>();
            if (reg != null && reg.primaryFont != null) _scoreBadgeTmp.font = reg.primaryFont;
            _scoreBadgeTmp.text = "ROUND IQ 145";
            _scoreBadgeTmp.fontSize = 40f;
            _scoreBadgeTmp.alignment = TextAlignmentOptions.Center;
            _scoreBadgeTmp.color = new Color(1f, 0.96f, 0.80f, 1f);
            _scoreBadgeTmp.outlineWidth = 0.20f;
            _scoreBadgeTmp.outlineColor = new Color32(48, 28, 12, 240);
            _scoreBadgeTmp.raycastTarget = false;

            HideImmediate();
        }

        public void ApplyTheme(BoardVisualTheme theme)
        {
            _theme = theme;
        }

        public void Present(int iqScore, BoardVisualTheme theme, Action onCompleted)
        {
            _theme = theme;
            _onCompleted = onCompleted;
            _elapsed = 0f;
            _playing = true;
            gameObject.SetActive(true);
            _cg.alpha = 1f;

            bool useFruit = _theme == BoardVisualTheme.FruitSwipeArt || _flowerIqSpine == null;
            if (_fruitContentRt != null) _fruitContentRt.gameObject.SetActive(useFruit);
            if (_flowerIqSpine != null)
            {
                _flowerIqSpine.gameObject.SetActive(!useFruit);
                if (!useFruit) GodotSpineHelper.ReplayUI(_flowerIqSpine, "enter", false);
            }
            if (_raysImg != null) _raysImg.gameObject.SetActive(useFruit);
            if (_coreImg != null) _coreImg.gameObject.SetActive(useFruit);
            if (_titleRt != null) _titleRt.gameObject.SetActive(true);

            if (_titleTmp != null)
                _titleTmp.text = GodotLocalization.Tr("GAME_IQ_GENIUS_TITLE", "IQ GENIUS!");
            if (_scoreBadgeTmp != null)
                _scoreBadgeTmp.text = $"{GodotLocalization.Tr("FINISH_DATA_IQ", "IQ")} {iqScore}";

            if (_fruitContentRt != null) _fruitContentRt.localScale = Vector3.one * 0.2f;
            if (_titleRt != null) _titleRt.localScale = Vector3.one * 0.2f;

            AudioService.Instance.PlaySfx("iq_genius_feedback");
            HapticService.Instance.Trigger(HapticEvent.IqScorePop);
        }

        public void HideImmediate()
        {
            _playing = false;
            _elapsed = 0f;
            _onCompleted = null;
            if (_cg != null) _cg.alpha = 0f;
            gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!_playing) return;
            _elapsed += Mathf.Min(0.05f, Time.unscaledDeltaTime);

            // Spin rays & pulse core/lightbulb
            if (_raysImg != null)
            {
                _raysImg.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -_elapsed * 22f);
                float ra = Mathf.Clamp01(_elapsed / 0.28f) * 0.72f;
                _raysImg.color = new Color(1f, 0.90f, 0.55f, ra);
            }
            if (_coreImg != null)
            {
                float breath = 0.94f + 0.08f * Mathf.Sin(_elapsed * 4.5f);
                _coreImg.rectTransform.localScale = Vector3.one * breath;
            }
            if (_bulbAuraImg != null)
            {
                float bp = 0.85f + 0.22f * Mathf.Sin(_elapsed * 7.5f);
                _bulbAuraImg.rectTransform.localScale = Vector3.one * bp;
                _bulbAuraImg.color = new Color(1f, 0.88f, 0.35f, 0.55f + 0.30f * Mathf.Sin(_elapsed * 7.5f));
            }

            // Fruit mascot pop-in (0..0.44s BackOut) then gentle joyful bob
            if (_fruitContentRt != null && _fruitContentRt.gameObject.activeSelf)
            {
                if (_elapsed < 0.44f)
                {
                    float u = _elapsed / 0.44f;
                    float s = EaseOutBack(u);
                    _fruitContentRt.localScale = Vector3.one * Mathf.LerpUnclamped(0.20f, 1.0f, s);
                    _fruitContentRt.anchoredPosition = new Vector2(0f, Mathf.Lerp(15f, 75f, Mathf.Sin(u * Mathf.PI * 0.5f)));
                }
                else
                {
                    float t = _elapsed - 0.44f;
                    float bob = Mathf.Sin(t * 3.8f) * 9f;
                    float tilt = Mathf.Sin(t * 2.6f) * 2.2f;
                    _fruitContentRt.localScale = Vector3.one * (1f + Mathf.Sin(t * 3.8f) * 0.025f);
                    _fruitContentRt.anchoredPosition = new Vector2(0f, 75f + bob);
                    _fruitContentRt.localRotation = Quaternion.Euler(0f, 0f, tilt);
                }
            }

            // Title bounce-in (0.18..0.58s BackOut)
            if (_titleRt != null)
            {
                float tu = Mathf.Clamp01((_elapsed - 0.18f) / 0.38f);
                float ts = tu <= 0f ? 0f : EaseOutBack(tu);
                _titleRt.localScale = Vector3.one * Mathf.Max(0.001f, ts);
            }

            // Orbiting sparkles
            for (int i = 0; i < _stars.Length; i++)
            {
                var st = _stars[i];
                if (st == null) continue;
                float su = Mathf.Clamp01((_elapsed - 0.15f - i * 0.05f) / 0.35f);
                float tw = 0.55f + 0.45f * Mathf.Sin(_elapsed * (5.2f + i * 0.7f) + i);
                st.color = new Color(1f, 0.94f, 0.50f, su * tw);
                st.rectTransform.localScale = Vector3.one * (0.65f + 0.45f * tw) * su;
                st.rectTransform.localRotation = Quaternion.Euler(0f, 0f, _elapsed * (i % 2 == 0 ? 55f : -55f));
            }

            // Fade out cleanly from 1.96s..2.20s (matching Godot FADE_START_SECONDS -> TOTAL_SECONDS)
            if (_elapsed >= FadeStartSeconds)
            {
                float fu = Mathf.Clamp01((_elapsed - FadeStartSeconds) / FadeSeconds);
                _cg.alpha = 1f - fu;
            }
            else
            {
                _cg.alpha = Mathf.Clamp01(_elapsed / 0.14f);
            }

            if (_elapsed >= TotalSeconds)
            {
                var cb = _onCompleted;
                HideImmediate();
                cb?.Invoke();
            }
        }

        private static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float xm1 = x - 1f;
            return 1f + c3 * xm1 * xm1 * xm1 + c1 * xm1 * xm1;
        }

        private static Image CreateImg(string name, Transform parent, Vector2 pos, Vector2 size, Sprite sp)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.sprite = sp;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }
    }
}
