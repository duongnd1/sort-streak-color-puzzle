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
    /// 1:1 port of Godot Finish Celebration Dialog with real modal card, header ribbon, icon buttons & Spine:
    /// - finish_flower_cart (SortParad) Spine + iq_genius Spine
    /// - FireworkShow + ConfettiRain (ConfettiFlip 3-axis shader)
    /// - SortStreak/FinishRainbowSweep + SortStreak/FinishRadiatedLight
    /// - Stats (Time, Moves, Win Streak, IQ) + CoinBonus x2 / Ad Reward + Next Level CTA (HomeButtonSweep + WaveJumpEffectTMP).
    /// </summary>
    public sealed class ModernFinishView : MonoBehaviour
    {
        public event Action OnNextClicked;
        public event Action OnAdRewardClicked;
        public event Action OnHomeClicked;

        private RectTransform _root;
        private CanvasGroup _group;
        private RectTransform _card;
        private BoardVisualTheme _theme = BoardVisualTheme.GodotFlower;

        private Image _cardImg;
        private Image _ribbonImg;
        private Image _adBtnImg;
        private Image _nextBtnImg;
        private Image _homeBgImg;
        private Image _homeIconImg;
        private Image _rewardCoinImg;
        private GameObject _rankBannerGo;
        private Image _rankIconImg;
        private TMP_Text _rankBannerText;

        private TMP_Text _titleText;
        private TMP_Text _statsText;
        private TMP_Text _rewardText;
        private Button _adBtn;
        private TMP_Text _adBtnText;

        private Image _radiatedLight;
        private Image _rainbowImg;
        private Material _rainbowMat;
        private Material _sweepMat;
        private SkeletonGraphic _cartSpine;
        private SkeletonGraphic _iqSpine;
        private readonly SkeletonGraphic[] _butterflies = new SkeletonGraphic[3];
        private readonly Vector2[] _butterflyBases =
        {
            new Vector2(-285f, 365f),
            new Vector2(275f, 395f),
            new Vector2(180f, 220f)
        };
        private Transform _worldFxParent;
        private Coroutine _fireworkRoutine;
        private float _elapsed;
        private int _targetBaseCoins;
        private int _targetStreakCoins;
        private float _coinCountElapsed;

        public void Build(Transform canvasParent, Transform worldFxParent)
        {
            if (_root != null) return;
            _worldFxParent = worldFxParent;
            var reg = PolishMaterialRegistry.Instance;

            var go = new GameObject("ModernFinishView", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            go.transform.SetParent(canvasParent, false);
            _root = go.GetComponent<RectTransform>();
            _root.anchorMin = Vector2.zero;
            _root.anchorMax = Vector2.one;
            _root.offsetMin = Vector2.zero;
            _root.offsetMax = Vector2.zero;
            _group = go.GetComponent<CanvasGroup>();
            go.GetComponent<Image>().color = new Color(0.06f, 0.11f, 0.18f, 0.86f);

            // Rotating FinishRadiatedLight behind cart
            var lightGo = new GameObject("RadiatedLight", typeof(RectTransform), typeof(Image));
            lightGo.transform.SetParent(_root, false);
            var lrt = lightGo.GetComponent<RectTransform>();
            lrt.anchorMin = new Vector2(0.5f, 0.65f);
            lrt.anchorMax = new Vector2(0.5f, 0.65f);
            lrt.sizeDelta = new Vector2(960f, 960f);
            _radiatedLight = lightGo.GetComponent<Image>();
            _radiatedLight.raycastTarget = false;
            _radiatedLight.sprite = reg != null ? reg.GetSprite("radiated_light_orange") : null;
            var radSh = reg != null ? reg.GetShader("SortStreak/FinishRadiatedLight") : Shader.Find("SortStreak/FinishRadiatedLight");
            if (radSh != null) _radiatedLight.material = new Material(radSh);

            // FinishRainbowSweep arch
            var rbGo = new GameObject("FinishRainbow", typeof(RectTransform), typeof(Image));
            rbGo.transform.SetParent(_root, false);
            var rbrt = rbGo.GetComponent<RectTransform>();
            rbrt.anchorMin = new Vector2(0.5f, 0.72f);
            rbrt.anchorMax = new Vector2(0.5f, 0.72f);
            rbrt.sizeDelta = new Vector2(880f, 440f);
            _rainbowImg = rbGo.GetComponent<Image>();
            _rainbowImg.raycastTarget = false;
            _rainbowImg.sprite = reg != null ? reg.GetSprite("rainbow") : null;
            var rbSh = reg != null ? reg.GetShader("SortStreak/FinishRainbowSweep") : Shader.Find("SortStreak/FinishRainbowSweep");
            if (rbSh != null)
            {
                _rainbowMat = new Material(rbSh);
                _rainbowImg.material = _rainbowMat;
            }

            // Spine Flower Cart (SortParad) in UI: Appear -> Loop (exact Godot reward_layer.gd!)
            _cartSpine = GodotSpineHelper.SpawnUI("SortParad", _root, new Vector2(0f, 160f), 0.62f, "Appear", false, null, "Loop", true);
            // 3 hovering Godot celebration butterflies around the cart
            string[] bfKeys = { "effect_butterfly_oringe", "effect_butterfly_red", "effect_butterfly_green" };
            for (int b = 0; b < 3; b++)
                _butterflies[b] = GodotSpineHelper.SpawnUI(bfKeys[b], _root, _butterflyBases[b], 0.16f, "animation", true);

            // Main Celebration Card
            var cardGo = new GameObject("FinishCard", typeof(RectTransform), typeof(Image));
            cardGo.transform.SetParent(_root, false);
            _card = cardGo.GetComponent<RectTransform>();
            _card.anchorMin = new Vector2(0.5f, 0.30f);
            _card.anchorMax = new Vector2(0.5f, 0.30f);
            _card.sizeDelta = new Vector2(880f, 580f);
            _cardImg = cardGo.GetComponent<Image>();

            // Header Ribbon
            var ribGo = new GameObject("HeaderRibbon", typeof(RectTransform), typeof(Image));
            ribGo.transform.SetParent(_card, false);
            var ribRt = ribGo.GetComponent<RectTransform>();
            ribRt.anchoredPosition = new Vector2(0f, 245f);
            ribRt.sizeDelta = new Vector2(760f, 128f);
            _ribbonImg = ribGo.GetComponent<Image>();
            _ribbonImg.raycastTarget = false;

            _titleText = CreateTmp("Title", ribRt, new Vector2(0f, 6f), new Vector2(700f, 90f), "LEVEL COMPLETE!", 48, Color.white, true);
            _statsText = CreateTmp("Stats", _card, new Vector2(0f, 98f), new Vector2(800f, 70f), "Time 00:32  |  Moves 14  |  Streak 3  |  IQ 118", 30, new Color(0.24f, 0.30f, 0.40f, 1f), false);

            var coinGo = new GameObject("RewardCoin", typeof(RectTransform), typeof(Image));
            coinGo.transform.SetParent(_card, false);
            var crt = coinGo.GetComponent<RectTransform>();
            crt.anchoredPosition = new Vector2(-230f, 12f);
            crt.sizeDelta = new Vector2(68f, 68f);
            _rewardCoinImg = coinGo.GetComponent<Image>();
            _rewardCoinImg.preserveAspect = true;
            _rewardCoinImg.raycastTarget = false;

            _rewardText = CreateTmp("Reward", _card, new Vector2(30f, 12f), new Vector2(620f, 70f), "+20 Coins (x2 Streak)", 38, new Color(0.78f, 0.44f, 0.04f, 1f), false);

            // Rank Collect Award Pill (shown when Rank points were earned this level)
            _rankBannerGo = new GameObject("RankAwardBanner", typeof(RectTransform), typeof(Image));
            _rankBannerGo.transform.SetParent(_card, false);
            var rbPillRt = _rankBannerGo.GetComponent<RectTransform>();
            rbPillRt.anchoredPosition = new Vector2(0f, -54f);
            rbPillRt.sizeDelta = new Vector2(540f, 62f);
            _rankBannerGo.GetComponent<Image>().color = new Color(0.36f, 0.22f, 0.62f, 0.94f);

            var rIcGo = new GameObject("RankIcon", typeof(RectTransform), typeof(Image));
            rIcGo.transform.SetParent(rbPillRt, false);
            var rIcRt = rIcGo.GetComponent<RectTransform>();
            rIcRt.anchoredPosition = new Vector2(-225f, 0f);
            rIcRt.sizeDelta = new Vector2(48f, 48f);
            _rankIconImg = rIcGo.GetComponent<Image>();
            _rankIconImg.raycastTarget = false;
            _rankBannerText = CreateTmp("RankAwardTxt", rbPillRt, new Vector2(22f, 0f), new Vector2(440f, 52f), "+5  |  #50 -> #42", 28, Color.white, true);
            _rankBannerGo.SetActive(false);

            // Ad x2 Bonus Button
            CreateActionButton("BtnAdReward", _card, new Vector2(-200f, -155f), new Vector2(360f, 124f), "Watch Ad +20", () =>
            {
                AudioService.Instance.PlaySfx("finish_ad_reward_btn");
                HapticService.Instance.Trigger(HapticEvent.CoinFly);
                OnAdRewardClicked?.Invoke();
            }, out _adBtn, out _adBtnText, out _adBtnImg);

            // Primary Next Level Button with HomeButtonSweep + WaveJumpEffectTMP
            var nextGo = CreateActionButton("BtnNext", _card, new Vector2(200f, -155f), new Vector2(380f, 124f), "NEXT LEVEL", () =>
            {
                if (_cartSpine != null)
                    GodotSpineHelper.ReplayUI(_cartSpine, "Disappear", false);
                AudioService.Instance.PlaySfx("finish_cart_exit");
                OnNextClicked?.Invoke();
            }, out _, out var nextTxt, out _nextBtnImg);
            nextTxt.gameObject.AddComponent<WaveJumpEffectTMP>().jumpHeight = 14f;

            var sweepGo = new GameObject("Sweep", typeof(RectTransform), typeof(Image));
            sweepGo.transform.SetParent(nextGo.transform, false);
            var srt = sweepGo.GetComponent<RectTransform>();
            srt.anchorMin = Vector2.zero;
            srt.anchorMax = Vector2.one;
            srt.offsetMin = Vector2.zero;
            srt.offsetMax = Vector2.zero;
            var sweepImg = sweepGo.GetComponent<Image>();
            sweepImg.raycastTarget = false;
            var swSh = reg != null ? reg.GetShader("SortStreak/HomeButtonSweep") : Shader.Find("SortStreak/HomeButtonSweep");
            if (swSh != null)
            {
                _sweepMat = new Material(swSh);
                _sweepMat.SetVector("_ButtonSize", new Vector4(380f, 124f, 0f, 0f));
                _sweepMat.SetFloat("_Strength", 0.52f);
                sweepImg.material = _sweepMat;
            }

            // Top-left Home round icon button
            var homeGo = new GameObject("BtnHome", typeof(RectTransform), typeof(Image), typeof(Button), typeof(CommonButtonMotion));
            homeGo.transform.SetParent(_root, false);
            var hrt = homeGo.GetComponent<RectTransform>();
            hrt.anchorMin = new Vector2(0f, 1f);
            hrt.anchorMax = new Vector2(0f, 1f);
            hrt.pivot = new Vector2(0f, 1f);
            hrt.anchoredPosition = new Vector2(36f, -32f);
            hrt.sizeDelta = new Vector2(114f, 114f);
            _homeBgImg = homeGo.GetComponent<Image>();
            homeGo.GetComponent<Button>().onClick.AddListener(() => OnHomeClicked?.Invoke());

            var hIconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            hIconGo.transform.SetParent(hrt, false);
            var hirt = hIconGo.GetComponent<RectTransform>();
            hirt.sizeDelta = new Vector2(60f, 60f);
            _homeIconImg = hIconGo.GetComponent<Image>();
            _homeIconImg.raycastTarget = false;

            // IQ Genius Spine badge (Godot iq_genius_feedback.gd: "enter" animation)
            _iqSpine = GodotSpineHelper.SpawnUI("iq_genius", _root, new Vector2(290f, 460f), 0.48f, "enter", false);
            if (_iqSpine != null) _iqSpine.gameObject.SetActive(false);

            ApplyTheme(_theme);
            _root.gameObject.SetActive(false);
        }

        public void ApplyTheme(BoardVisualTheme theme)
        {
            _theme = theme;
            if (_root == null) return;

            GodotThemeCatalog.ApplySprite(_cardImg,
                GodotThemeCatalog.GetThemeUiSprite(theme, "common_dialog_bg", "FruitSwipeArt/Sprites/UI/popup_card_cream_lime"),
                new Color(0.97f, 0.94f, 0.87f, 0.98f), false);
            GodotThemeCatalog.ApplySprite(_ribbonImg,
                GodotThemeCatalog.GetThemeUiSprite(theme, "gamedata_bg_normal", "FruitSwipeArt/Sprites/UI/popup_header_ribbon", "common_btn_bg_secondary"),
                new Color(0.20f, 0.62f, 0.40f, 1f), false);
            GodotThemeCatalog.ApplySprite(_rewardCoinImg,
                GodotThemeCatalog.GetThemeUiSprite(theme, "finish_ad_reward_coin", "FruitSwipeArt/Sprites/UI/coin_stack", "game_coin_icon"),
                Color.white, true);
            GodotThemeCatalog.ApplySprite(_adBtnImg,
                GodotThemeCatalog.GetThemeUiSprite(theme, "btn_primary_bg_orange", "FruitSwipeArt/Sprites/UI/btn_pill_orange"),
                new Color(0.95f, 0.62f, 0.12f, 1f), false);
            GodotThemeCatalog.ApplySprite(_nextBtnImg,
                GodotThemeCatalog.GetThemeUiSprite(theme, "common_btn_bg_primary", "FruitSwipeArt/Sprites/UI/btn_pill_green"),
                new Color(0.20f, 0.72f, 0.36f, 1f), false);
            GodotThemeCatalog.ApplySprite(_homeBgImg,
                GodotThemeCatalog.GetThemeUiSprite(theme, "common_nav_round_bg", "FruitSwipeArt/Sprites/UI/btn_round_blue"),
                new Color(0.24f, 0.38f, 0.54f, 1f), true);
            GodotThemeCatalog.ApplySprite(_homeIconImg,
                GodotThemeCatalog.GetThemeUiSprite(theme, "Sprites/juice_sort/ic_back", "FruitSwipeArt/Sprites/UI/ic_back_arrow", "ic_back"),
                Color.white, true);
        }

        public void Show(FinishSnapshot snap)
        {
            if (_root == null || snap == null) return;
            _elapsed = 0f;
            _root.gameObject.SetActive(true);

            _titleText.text = snap.IsCoinBonusLevel ? "COIN BONUS CLEAR!" : $"LEVEL {snap.LevelId} CLEAR!";
            int mins = snap.Seconds / 60;
            int secs = snap.Seconds % 60;
            _statsText.text = $"Time {mins:00}:{secs:00}  |  Moves {snap.Moves}  |  Streak {snap.StreakCount}  |  IQ {snap.IqScore}";
            _targetBaseCoins = snap.BaseCoins;
            _targetStreakCoins = snap.StreakBonusCoins;
            _coinCountElapsed = 0f;
            _rewardText.text = "+0 Coins";

            // Replay SortParad flower cart Appear -> Loop cleanly on every level finish!
            if (_cartSpine != null)
                GodotSpineHelper.ReplayUI(_cartSpine, "Appear", false, "Loop", true);

            if (_rankBannerGo != null)
            {
                bool hasRank = snap.RankAward > 0;
                _rankBannerGo.SetActive(hasRank);
                if (hasRank)
                {
                    GodotThemeCatalog.ApplySprite(_rankIconImg, GodotThemeCatalog.GetRankCollectSprite(snap.RankCollectIcon), Color.white, true);
                    string multStr = snap.RankMultiplier > 1 ? $" (x{snap.RankMultiplier})" : "";
                    _rankBannerText.text = $"+{snap.RankAward}{multStr}   |   #{snap.RankBefore} -> #{snap.RankAfter}";
                }
            }

            if (_adBtn != null)
            {
                _adBtn.interactable = snap.CanClaimAdReward && !snap.AdRewardClaimed;
                _adBtnText.text = snap.AdRewardClaimed ? "Claimed!" : $"Claim +{snap.AdBonusCoins}";
            }

            if (_iqSpine != null)
            {
                bool showIq = snap.IqScore >= 110;
                _iqSpine.gameObject.SetActive(showIq);
                if (showIq)
                {
                    GodotSpineHelper.ReplayUI(_iqSpine, "enter", false);
                    AudioService.Instance.PlaySfx("iq_genius_feedback");
                    HapticService.Instance.Trigger(HapticEvent.IqScorePop);
                }
            }

            AudioService.Instance.PlaySfx("level_complete_rich");
            AudioService.Instance.PlaySfx("finish_cart_appear_iterated");
            HapticService.Instance.Trigger(HapticEvent.FinishPotDrop);

            StartCoroutine(UiMotion.AppearPopup(_card, _group));

            if (_worldFxParent != null)
            {
                GodotVfxLibrary.SpawnConfettiRain(_worldFxParent, new Vector3(0f, 5.8f, 0f), 6.8f, 80, 3.8f, 110);
                if (_fireworkRoutine != null) StopCoroutine(_fireworkRoutine);
                _fireworkRoutine = StartCoroutine(GodotVfxLibrary.PlayFireworkShowRoutine(_worldFxParent, new Vector3(0f, 2.2f, 0f), 4.8f, 3.0f, 6, 112));
            }
        }

        public void Hide()
        {
            if (_fireworkRoutine != null)
            {
                StopCoroutine(_fireworkRoutine);
                _fireworkRoutine = null;
            }
            if (_root != null) _root.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (_root == null || !_root.gameObject.activeInHierarchy) return;
            _elapsed += Time.unscaledDeltaTime;

            // Godot reward_layer.gd: RAYS_SPIN_PERIOD = 24s (15 deg/s), RAINBOW_SWEEP_DUR = 0.85s + 4.0s gap
            if (_radiatedLight != null)
                _radiatedLight.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -_elapsed * 15f);
            if (_rainbowMat != null)
            {
                float cyc = Mathf.Repeat(_elapsed, 4.85f);
                float sp = cyc <= 0.85f ? (cyc / 0.85f) : -1f;
                _rainbowMat.SetFloat("_SweepProgress", sp);
            }
            if (_sweepMat != null)
            {
                float cyc = Mathf.Repeat(_elapsed, 3.3f);
                float p = cyc <= 0.95f ? Mathf.Lerp(-0.25f, 1.25f, cyc / 0.95f) : -0.30f;
                float env = cyc <= 0.95f ? Mathf.Sin((cyc / 0.95f) * Mathf.PI) : 0f;
                _sweepMat.SetFloat("_Progress", p);
                _sweepMat.SetFloat("_Envelope", env);
                _sweepMat.SetFloat("_Breath", 0.5f + 0.5f * Mathf.Sin(_elapsed * 2.4f));
            }

            // Gentle hovering butterflies around the flower cart (BUTTERFLY_HOVER_RISE = 24px)
            for (int b = 0; b < _butterflies.Length; b++)
            {
                if (_butterflies[b] == null) continue;
                float phase = _elapsed * (1.8f + b * 0.35f) + b * 2.1f;
                _butterflies[b].rectTransform.anchoredPosition = _butterflyBases[b] +
                    new Vector2(Mathf.Sin(phase * 0.7f) * 18f, Mathf.Sin(phase) * 24f);
            }

            // Smooth reward coin count-up over 0.55s
            if (_coinCountElapsed < 0.55f && _rewardText != null)
            {
                _coinCountElapsed = Mathf.Min(0.55f, _coinCountElapsed + Time.unscaledDeltaTime);
                float u = 1f - Mathf.Pow(1f - _coinCountElapsed / 0.55f, 3f);
                int total = _targetBaseCoins + _targetStreakCoins;
                int shown = Mathf.RoundToInt(total * u);
                _rewardText.text = (_coinCountElapsed >= 0.55f && _targetStreakCoins > 0)
                    ? $"+{total} Coins (Base {_targetBaseCoins} + Streak {_targetStreakCoins})"
                    : $"+{shown} Coins";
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
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = color;
            tmp.raycastTarget = false;
            if (outlined)
            {
                tmp.outlineWidth = 0.22f;
                tmp.outlineColor = new Color32(34, 24, 16, 235);
            }
            return tmp;
        }

        private static GameObject CreateActionButton(string name, Transform parent, Vector2 pos, Vector2 size, string label, Action onClick, out Button btn, out TMP_Text txt, out Image bgImg)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(CommonButtonMotion));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            bgImg = go.GetComponent<Image>();
            btn = go.GetComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            txt = CreateTmp("Label", rt, new Vector2(0f, 4f), size, label, 34, Color.white, true);
            return go;
        }
    }
}
