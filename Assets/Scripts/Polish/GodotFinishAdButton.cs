using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SortStreak.Polish
{
    /// <summary>
    /// 1:1 port of Godot finish_ad_button.gd:
    /// - Piecewise kinematic vertical slot-reel (RowA + RowB inside RectMask2D):
    ///   APPEAR (0.25s) -> HOLD (0.15s) -> SPIN_UP (0.20s) -> CRUISE (1.25s) -> BRAKE (0.70s) -> HOLD (0.05s)
    /// - Button inflate (1.0 -> 1.18 -> 1.0), rising NICE / GREAT / LUCKY badge with SortStreak/FinishAdBadgeFlash,
    ///   burst glow expand (0.2 -> 1.45 -> 1.99), continuous spinning TierRays (radiated_light_blue/purple/orange)
    ///   and pulsing TierGlow behind the button.
    /// - Never greys/browns out during roll (Button.colors.disabledColor = Color.white).
    /// </summary>
    public sealed class GodotFinishAdButton : MonoBehaviour
    {
        public event Action<string, int> OnClaimClicked;

        private const float AppearDur = 0.25f;
        private const float InitialHoldDur = 0.15f;
        private const float SpinUpDur = 0.20f;
        private const float CruiseDur = 1.25f;
        private const float BrakeDur = 0.70f;
        private const float RevealRecoverDur = 0.23f;
        private const float ResultHoldDur = 0.05f;
        private const float ScrollStart = AppearDur + InitialHoldDur; // 0.40s
        private const float ScrollDur = SpinUpDur + CruiseDur + BrakeDur; // 2.15s
        private const float RecoverEnd = ScrollStart + ScrollDur; // 2.55s
        private const float RollDuration = RecoverEnd + ResultHoldDur; // 2.60s
        private const int RollRows = 9;
        private const float RowHeight = 94f;
        private const float ScrollSpeed = RollRows / (SpinUpDur * 0.5f + CruiseDur + BrakeDur * 0.5f);

        private const float ButtonPeakTime = RecoverEnd - RevealRecoverDur; // 2.32s
        private const float UpgradeDur = 0.12f;
        private const float UpgradeStart = ButtonPeakTime - UpgradeDur;
        private const float ButtonInflateStart = ButtonPeakTime - 0.16f;
        private const float ButtonPeakScale = 1.16f;
        private const float BadgeAppearStart = UpgradeStart;
        private const float BadgeAppearEnd = BadgeAppearStart + 0.04f;
        private const float BadgePeakScale = 1.85f;
        private const float BadgeRise = 26f;
        private const float BadgeFlashHoldEnd = ButtonPeakTime + 0.04f;
        private const float GlowStart = 2.03f;
        private const float GlowEnd = 2.50f;
        private const float RaysSpinDegPerSec = 15f; // 24s / rev

        private static readonly int[] PreviewOrder = { 0, 1, 3, 6, 9, 2, 4, 7, 10 };

        private struct ReelRow
        {
            public RectTransform Rt;
            public CanvasGroup Cg;
            public Image Icon;
            public TMP_Text CountTxt;
        }

        private RectTransform _rt;
        private CanvasGroup _cg;
        private Button _btn;
        private Image _bgImg;
        private Image _raysImg;
        private Image _glowImg;
        private Image _burstGlowImg;
        private Image _adIconImg;
        private RectTransform _clipRt;
        private ReelRow _rowA;
        private ReelRow _rowB;
        private Image _tierBadgeImg;
        private Material _badgeFlashMat;
        private Vector2 _badgeBasePos;

        private FinishAdRewardEntry _reward;
        private bool _rolling;
        private bool _settled;
        private bool _claimed;
        private bool _rollSoundStarted;
        private float _rollElapsed;
        private float _idleElapsed;
        private Color _tierTint = new Color(1f, 0.8f, 0.25f, 1f);

        public bool IsSettled => _settled;

        public static GodotFinishAdButton Create(Transform parent, Vector2 anchoredPos, Vector2 size)
        {
            var go = new GameObject("GodotFinishAdButton", typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            var comp = go.AddComponent<GodotFinishAdButton>();
            comp.Build(rt);
            return comp;
        }

        private void Build(RectTransform rt)
        {
            _rt = rt;
            _cg = GetComponent<CanvasGroup>();
            var reg = PolishMaterialRegistry.Instance;

            // 1. Tier Rays & Subtle Tier Glow tucked cleanly behind badge/button (never collides with ClearProgress or Next!)
            _raysImg = CreateImg("TierRays", _rt, new Vector2(236f, 58f), new Vector2(286f, 286f),
                reg != null ? reg.GetSprite("radiated_light_orange") : null);
            _raysImg.color = new Color(1f, 1f, 1f, 0f);

            _glowImg = CreateImg("TierGlow", _rt, new Vector2(0f, 0f), new Vector2(680f, 148f),
                reg != null ? reg.GetSprite("reward_glow_core") : null);
            _glowImg.preserveAspect = false;
            _glowImg.color = new Color(1f, 0.85f, 0.30f, 0f);

            // 2. Clickable Button Shell (disabledColor = white so rolling NEVER looks muddy brown!)
            var btnGo = new GameObject("ButtonFace", typeof(RectTransform), typeof(Image), typeof(Button), typeof(CommonButtonMotion));
            btnGo.transform.SetParent(_rt, false);
            var brt = btnGo.GetComponent<RectTransform>();
            brt.anchorMin = Vector2.zero;
            brt.anchorMax = Vector2.one;
            brt.offsetMin = Vector2.zero;
            brt.offsetMax = Vector2.zero;
            _bgImg = btnGo.GetComponent<Image>();
            _btn = btnGo.GetComponent<Button>();
            var cb = _btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = Color.white;
            cb.pressedColor = new Color(0.92f, 0.92f, 0.92f, 1f);
            cb.selectedColor = Color.white;
            cb.disabledColor = Color.white;
            _btn.colors = cb;
            _btn.onClick.AddListener(() =>
            {
                if (!_settled || _claimed) return;
                AudioService.Instance.PlaySfx("coin_fly");
                HapticService.Instance.Trigger(HapticEvent.CoinFly);
                OnClaimClicked?.Invoke(_reward.Kind, _reward.Count);
            });

            // 3. Video Ad Icon (left of reel)
            _adIconImg = CreateImg("AdIcon", brt, new Vector2(-156f, 2f), new Vector2(68f, 58f),
                reg != null ? reg.GetSprite("finishpage_ad_icon") : null);

            // 4. Vertical Slot-Reel Clip Window (RectMask2D)
            var clipGo = new GameObject("RewardClip", typeof(RectTransform), typeof(RectMask2D));
            clipGo.transform.SetParent(brt, false);
            _clipRt = clipGo.GetComponent<RectTransform>();
            _clipRt.anchoredPosition = new Vector2(56f, 2f);
            _clipRt.sizeDelta = new Vector2(330f, RowHeight);

            _rowA = CreateReelRow("RowA", _clipRt, reg);
            _rowB = CreateReelRow("RowB", _clipRt, reg);

            // 5. Burst Glow flash on reveal peak
            _burstGlowImg = CreateImg("TierBurstGlow", _rt, new Vector2(236f, 58f), new Vector2(268f, 268f),
                reg != null ? reg.GetSprite("reward_glow_core") : null);
            _burstGlowImg.color = new Color(1f, 0.9f, 0.4f, 0f);

            // 6. NICE / GREAT / LUCKY Tier Badge (+30% larger: 280x114) with SortStreak/FinishAdBadgeFlash shader
            _badgeBasePos = new Vector2(246f, 62f);
            _tierBadgeImg = CreateImg("TierBadge", _rt, _badgeBasePos, new Vector2(280f, 114f),
                reg != null ? reg.GetSprite("lucky") : null);
            var flSh = reg != null ? reg.GetShader("SortStreak/FinishAdBadgeFlash") : Shader.Find("SortStreak/FinishAdBadgeFlash");
            if (flSh != null)
            {
                _badgeFlashMat = new Material(flSh);
                _tierBadgeImg.material = _badgeFlashMat;
            }
            _tierBadgeImg.gameObject.SetActive(false);

            ResetHidden();
        }

        public void ApplyTheme(BoardVisualTheme theme)
        {
            if (_bgImg == null) return;
            // Native 760x136 crisp Godot orange pill with uniform white border
            var sp = GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/UI/Finish/godot_btn_ad_orange")
                ?? (PolishMaterialRegistry.Instance != null ? PolishMaterialRegistry.Instance.GetSprite("btn_primary_bg_orange") : null);
            _bgImg.sprite = sp;
            _bgImg.color = Color.white;
            _bgImg.type = Image.Type.Simple;
        }

        public void ResetHidden()
        {
            _rolling = false;
            _settled = false;
            _claimed = false;
            _rollSoundStarted = false;
            _rollElapsed = 0f;
            _idleElapsed = 0f;
            if (_cg != null) _cg.alpha = 0f;
            if (_rt != null) _rt.localScale = Vector3.one;
            if (_btn != null) _btn.interactable = false;
            if (_raysImg != null) { _raysImg.color = new Color(1f, 1f, 1f, 0f); _raysImg.gameObject.SetActive(false); }
            if (_glowImg != null) { _glowImg.color = new Color(1f, 1f, 1f, 0f); _glowImg.gameObject.SetActive(false); }
            if (_burstGlowImg != null) { _burstGlowImg.color = new Color(1f, 1f, 1f, 0f); _burstGlowImg.gameObject.SetActive(false); }
            if (_tierBadgeImg != null)
            {
                _tierBadgeImg.gameObject.SetActive(false);
                _tierBadgeImg.rectTransform.anchoredPosition = _badgeBasePos;
                _tierBadgeImg.rectTransform.localScale = Vector3.one;
                if (_badgeFlashMat != null) _badgeFlashMat.SetFloat("_FlashStrength", 0f);
            }
            RestoreReelLayout();
            gameObject.SetActive(false);
        }

        private void RestoreReelLayout()
        {
            if (_adIconImg != null) _adIconImg.gameObject.SetActive(true);
            if (_clipRt != null)
            {
                _clipRt.anchoredPosition = new Vector2(56f, 2f);
                _clipRt.sizeDelta = new Vector2(330f, RowHeight);
            }
            if (_rowA.Rt != null)
            {
                _rowA.Rt.anchoredPosition = Vector2.zero;
                _rowA.Rt.sizeDelta = new Vector2(320f, RowHeight);
            }
            if (_rowA.Icon != null) _rowA.Icon.gameObject.SetActive(true);
            if (_rowA.CountTxt != null)
            {
                var trt = _rowA.CountTxt.rectTransform;
                trt.anchoredPosition = new Vector2(54f, 0f);
                trt.sizeDelta = new Vector2(210f, 72f);
                _rowA.CountTxt.alignment = TextAlignmentOptions.Left;
                _rowA.CountTxt.textWrappingMode = TextWrappingModes.NoWrap;
                _rowA.CountTxt.enableAutoSizing = true;
                _rowA.CountTxt.fontSizeMin = 24f;
                _rowA.CountTxt.fontSizeMax = 48f;
            }
        }

        public void StartRoll(FinishAdRewardEntry drawnReward)
        {
            ResetHidden();
            _reward = drawnReward;
            gameObject.SetActive(true);
            _rolling = true;
            _settled = false;
            _claimed = false;
            _rollElapsed = 0f;
            _idleElapsed = 0f;
            _rollSoundStarted = false;

            PrepareTierVisuals();
            ApplyPresentationTime(0f);
        }

        public void MarkClaimed()
        {
            _claimed = true;
            _rolling = false;
            if (_btn != null) _btn.interactable = false;
            if (_cg != null) _cg.alpha = 0.72f;
            if (_adIconImg != null) _adIconImg.gameObject.SetActive(false);
            if (_rowA.Icon != null) _rowA.Icon.gameObject.SetActive(false);
            if (_clipRt != null)
            {
                _clipRt.anchoredPosition = new Vector2(0f, 2f);
                _clipRt.sizeDelta = new Vector2(620f, RowHeight);
            }
            if (_rowA.Rt != null)
            {
                _rowA.Rt.anchoredPosition = Vector2.zero;
                _rowA.Rt.sizeDelta = new Vector2(600f, RowHeight);
                _rowA.Rt.localScale = Vector3.one;
            }
            if (_rowA.Cg != null) _rowA.Cg.alpha = 1f;
            if (_rowA.CountTxt != null)
            {
                var trt = _rowA.CountTxt.rectTransform;
                trt.anchoredPosition = Vector2.zero;
                trt.sizeDelta = new Vector2(560f, 72f);
                _rowA.CountTxt.alignment = TextAlignmentOptions.Center;
                _rowA.CountTxt.textWrappingMode = TextWrappingModes.NoWrap;
                _rowA.CountTxt.enableAutoSizing = true;
                _rowA.CountTxt.fontSizeMin = 24f;
                _rowA.CountTxt.fontSizeMax = 44f;
                _rowA.CountTxt.text = GodotLocalization.ClaimedLabel;
            }
            if (_rowB.Rt != null) _rowB.Rt.gameObject.SetActive(false);
            if (_raysImg != null) _raysImg.gameObject.SetActive(false);
            if (_glowImg != null) _glowImg.gameObject.SetActive(false);
        }

        public void SetInteractive(bool interactive)
        {
            if (_btn != null) _btn.interactable = interactive && _settled && !_claimed;
        }

        private void PrepareTierVisuals()
        {
            var reg = PolishMaterialRegistry.Instance;
            string tier = string.IsNullOrEmpty(_reward.Tier) ? "normal" : _reward.Tier;
            bool hasTier = tier != "normal";
            _tierTint = new Color(0.35f, 0.78f, 1.0f, 1f);
            string raysKey = "radiated_light_blue";

            if (tier == "great")
            {
                _tierTint = new Color(0.90f, 0.38f, 1.0f, 1f);
                raysKey = "radiated_light_purple";
            }
            else if (tier == "lucky")
            {
                _tierTint = new Color(1.0f, 0.80f, 0.25f, 1f);
                raysKey = "radiated_light_orange";
            }

            if (reg != null)
            {
                if (hasTier && _tierBadgeImg != null)
                    _tierBadgeImg.sprite = reg.GetSprite(tier);
                if (_raysImg != null)
                    _raysImg.sprite = reg.GetSprite(raysKey) ?? reg.GetSprite("radiated_light_orange");
            }
            if (_tierBadgeImg != null) _tierBadgeImg.gameObject.SetActive(hasTier);
            if (_glowImg != null) _glowImg.color = new Color(_tierTint.r, _tierTint.g, _tierTint.b, 0f);
            if (_burstGlowImg != null) _burstGlowImg.color = new Color(_tierTint.r, _tierTint.g, _tierTint.b, 0f);
        }

        private void Update()
        {
            if (!gameObject.activeInHierarchy) return;
            float dt = Mathf.Min(0.05f, Time.unscaledDeltaTime);

            if (_rolling)
            {
                _rollElapsed = Mathf.Min(RollDuration, _rollElapsed + dt);
                ApplyPresentationTime(_rollElapsed);
                if (_rollElapsed >= RollDuration)
                {
                    FinishRoll();
                }
            }
            else if (_settled && !_claimed && _reward.Tier != "normal")
            {
                _idleElapsed += dt;
                if (_raysImg != null && _raysImg.gameObject.activeSelf)
                {
                    float a = Mathf.Clamp01(_idleElapsed / 0.30f) * (_reward.Tier == "nice" ? 0.68f : 0.92f);
                    _raysImg.color = new Color(1f, 1f, 1f, a);
                    _raysImg.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -_idleElapsed * RaysSpinDegPerSec);
                }
                if (_glowImg != null && _glowImg.gameObject.activeSelf)
                {
                    float g = Mathf.Lerp(0.30f, 0.55f, 0.5f + 0.5f * Mathf.Sin(_idleElapsed * 4.2f));
                    _glowImg.color = new Color(_tierTint.r, _tierTint.g, _tierTint.b, g);
                }
            }
        }

        private void ApplyPresentationTime(float elapsed)
        {
            if (elapsed >= ScrollStart && elapsed < RecoverEnd && !_rollSoundStarted)
            {
                _rollSoundStarted = true;
                AudioService.Instance.PlaySfx("finish_ad_reward_btn");
            }

            _cg.alpha = SmoothStep(0f, AppearDur, elapsed);

            // Button inflate at reveal peak
            float inflate = RevealAttack(ButtonInflateStart, ButtonPeakTime, elapsed);
            float recover = RevealRecover(ButtonPeakTime, RecoverEnd, elapsed);
            float btnScale = Mathf.Lerp(1f, ButtonPeakScale, inflate * (1f - recover));
            _rt.localScale = Vector3.one * btnScale;

            // Tier badge pop + rise + white flash shader
            bool hasTier = _reward.Tier != "normal";
            if (hasTier && _tierBadgeImg != null)
            {
                float badgeGrow = RevealAttack(BadgeAppearStart, ButtonPeakTime, elapsed);
                float badgeScale = Mathf.Lerp(1f, 0.91f, SmoothStep(0f, BadgeAppearStart, elapsed));
                badgeScale = Mathf.Lerp(badgeScale, BadgePeakScale, badgeGrow);
                badgeScale = Mathf.Lerp(badgeScale, 1f, recover);
                float badgeAlpha = RevealAttack(BadgeAppearStart, BadgeAppearEnd, elapsed);
                float rise = BadgeRise * badgeGrow * (1f - recover);

                _tierBadgeImg.rectTransform.localScale = Vector3.one * (badgeScale / Mathf.Max(0.01f, btnScale));
                _tierBadgeImg.rectTransform.anchoredPosition = _badgeBasePos + new Vector2(0f, rise);
                _tierBadgeImg.color = new Color(1f, 1f, 1f, badgeAlpha);

                float flash = RevealAttack(BadgeAppearStart, ButtonPeakTime, elapsed)
                    * (1f - SmoothStep(BadgeFlashHoldEnd, RecoverEnd, elapsed));
                if (_badgeFlashMat != null) _badgeFlashMat.SetFloat("_FlashStrength", flash * 0.604f);

                // Burst glow expand (0.2 -> 1.45 -> 1.99)
                bool showBurst = elapsed >= GlowStart && elapsed < GlowEnd;
                _burstGlowImg.gameObject.SetActive(showBurst);
                if (showBurst)
                {
                    float expand = SmoothStep(GlowStart, ButtonPeakTime, elapsed);
                    float fade = SmoothStep(ButtonPeakTime, GlowEnd, elapsed);
                    float gs = Mathf.Lerp(Mathf.Lerp(0.2f, 1.45f, expand), 1.99f, fade);
                    _burstGlowImg.rectTransform.localScale = Vector3.one * gs;
                    _burstGlowImg.color = new Color(_tierTint.r, _tierTint.g, _tierTint.b, expand * (1f - fade) * 0.85f);
                }
            }

            // Vertical slot-reel scroll (RowA + RowB)
            float scrollPos = ScrollRowsAt(elapsed);
            ApplyReelPosition(scrollPos);
        }

        private void FinishRoll()
        {
            _rolling = false;
            _settled = true;
            _idleElapsed = 0f;
            ApplyPresentationTime(RollDuration);
            _rt.localScale = Vector3.one;
            if (_burstGlowImg != null) _burstGlowImg.gameObject.SetActive(false);
            if (_btn != null && !_claimed) _btn.interactable = true;

            if (_reward.Tier != "normal")
            {
                if (_raysImg != null) _raysImg.gameObject.SetActive(true);
                if (_glowImg != null) _glowImg.gameObject.SetActive(true);
            }
        }

        private float ScrollRowsAt(float elapsed)
        {
            if (elapsed >= RecoverEnd) return RollRows;
            float t = Mathf.Clamp(elapsed - ScrollStart, 0f, ScrollDur);
            if (t < SpinUpDur)
                return ScrollSpeed * t * t / (2f * SpinUpDur);
            float firstRows = ScrollSpeed * SpinUpDur * 0.5f;
            if (t < SpinUpDur + CruiseDur)
                return firstRows + ScrollSpeed * (t - SpinUpDur);
            float brakeT = t - SpinUpDur - CruiseDur;
            return Mathf.Min(RollRows, firstRows + ScrollSpeed * CruiseDur
                + ScrollSpeed * (brakeT - brakeT * brakeT / (2f * BrakeDur)));
        }

        private void ApplyReelPosition(float value)
        {
            if (value >= RollRows)
            {
                SetRowContent(_rowA, _reward);
                _rowA.Rt.anchoredPosition = Vector2.zero;
                SetRowDepth(_rowA, 1f);
                _rowB.Rt.gameObject.SetActive(false);
                return;
            }

            _rowB.Rt.gameObject.SetActive(true);
            int rowIndex = Mathf.Max(0, Mathf.FloorToInt(value));
            float frac = Mathf.Clamp01(value - rowIndex);
            float offset = frac * RowHeight;

            SetRowContent(_rowA, GetPreviewReward(rowIndex));
            SetRowContent(_rowB, GetPreviewReward(rowIndex + 1));

            // Scroll upward smoothly (RowA exits top, RowB enters from bottom)
            _rowA.Rt.anchoredPosition = new Vector2(0f, offset);
            _rowB.Rt.anchoredPosition = new Vector2(0f, offset - RowHeight);
            SetRowDepth(_rowA, 1f - frac);
            SetRowDepth(_rowB, frac);
        }

        private FinishAdRewardEntry GetPreviewReward(int rowIndex)
        {
            if (rowIndex >= RollRows) return _reward;
            var entries = GodotFinishRatings.AdRewardEntries;
            int pIdx = PreviewOrder[Mathf.Abs(rowIndex) % PreviewOrder.Length];
            return entries[Mathf.Abs(pIdx) % entries.Length];
        }

        private void SetRowContent(ReelRow row, FinishAdRewardEntry entry)
        {
            var reg = PolishMaterialRegistry.Instance;
            if (row.Icon != null)
            {
                if (entry.Kind == "coins")
                {
                    row.Icon.sprite = GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/UI/FruitHome/game_coin_icon")
                        ?? (reg != null ? reg.GetSprite("finish_ad_reward_coin") : null);
                }
                else
                {
                    string playHudPath = entry.Kind == "hint" ? "FruitSwipeArt/Sprites/UI/PlayHud/play_btn_hint"
                        : (entry.Kind == "undo" ? "FruitSwipeArt/Sprites/UI/PlayHud/play_btn_undo"
                        : "FruitSwipeArt/Sprites/UI/PlayHud/play_btn_rope");
                    string fallbackKey = entry.Kind == "hint" ? "finish_ad_reward_hint"
                        : (entry.Kind == "undo" ? "finish_ad_reward_undo" : "finish_ad_reward_rope");
                    row.Icon.sprite = GodotThemeCatalog.LoadResourceSprite(playHudPath)
                        ?? (reg != null ? reg.GetSprite(fallbackKey) : null);
                }
            }
            if (row.CountTxt != null)
                row.CountTxt.text = $"x{entry.Count}";
        }

        private static void SetRowDepth(ReelRow row, float centerWeight)
        {
            row.Rt.localScale = new Vector3(1f, Mathf.Lerp(0.84f, 1.0f, centerWeight), 1f);
            row.Cg.alpha = Mathf.Lerp(0.35f, 1.0f, centerWeight);
        }

        private static float RevealAttack(float start, float end, float elapsed)
        {
            float p = Mathf.Clamp01((elapsed - start) / Mathf.Max(0.0001f, end - start));
            return 1f - Mathf.Pow(1f - p, 3f);
        }

        private static float RevealRecover(float start, float end, float elapsed)
        {
            float p = Mathf.Clamp01((elapsed - start) / Mathf.Max(0.0001f, end - start));
            return (1f - Mathf.Cos(p * Mathf.PI)) * 0.5f;
        }

        private static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(0.0001f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static ReelRow CreateReelRow(string name, Transform parent, PolishMaterialRegistry reg)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(320f, RowHeight);

            var coinSp = GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/UI/FruitHome/game_coin_icon")
                ?? (reg != null ? reg.GetSprite("finish_ad_reward_coin") : null);
            var icon = CreateImg("Icon", rt, new Vector2(-92f, 0f), new Vector2(74f, 74f), coinSp);

            var tGo = new GameObject("Count", typeof(RectTransform), typeof(TextMeshProUGUI));
            tGo.transform.SetParent(rt, false);
            var trt = tGo.GetComponent<RectTransform>();
            trt.anchoredPosition = new Vector2(54f, 0f);
            trt.sizeDelta = new Vector2(210f, 72f);
            var tmp = tGo.GetComponent<TextMeshProUGUI>();
            if (reg != null && reg.primaryFont != null) tmp.font = reg.primaryFont;
            tmp.text = "x1500";
            tmp.fontSize = 48f;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 24f;
            tmp.fontSizeMax = 48f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Left;
            tmp.color = Color.white;
            tmp.outlineWidth = 0.24f;
            tmp.outlineColor = new Color32(72, 32, 8, 245);
            tmp.raycastTarget = false;

            return new ReelRow
            {
                Rt = rt,
                Cg = go.GetComponent<CanvasGroup>(),
                Icon = icon,
                CountTxt = tmp
            };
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
