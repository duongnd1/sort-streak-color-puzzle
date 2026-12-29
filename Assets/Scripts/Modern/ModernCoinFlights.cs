using System.Collections.Generic;
using SortStreak.Polish;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SortStreak.Modern
{
    // Rewards are already saved. Only the displayed balance waits for the coins.
    public sealed class ModernCoinFlights : MonoBehaviour
    {
        private sealed class Flight
        {
            public Image Coin;
            public readonly Image[] Trail = new Image[8];
            public Vector2 Start, Scatter, Bend;
            public float Age, Speed, Duration, Phase;
            public int Value;
        }

        private readonly List<Flight> _pool = new List<Flight>();
        private readonly System.Random _random = new System.Random();
        private ModernShellController _shell;
        private RectTransform _layer, _overlay;
        private Image _overlayIcon, _pulsing;
        private TMP_Text _overlayText;
        private int _win, _tree, _inFlight;
        private float _pulse;
        private const float Pop = .45f, Punch = .18f, Diameter = 70.4f;
        private int _lastShown = -1;
        private string _balanceText;

        internal void Build(ModernShellController shell)
        {
            _shell = shell;
            _layer = new GameObject("CoinFlights", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
            _layer.SetParent(shell.uiCanvas.transform, false);
            _layer.anchorMin = Vector2.zero;
            _layer.anchorMax = Vector2.one;
            _layer.offsetMin = _layer.offsetMax = Vector2.zero;
            _layer.GetComponent<CanvasGroup>().blocksRaycasts = false;
            _overlay = ModernHudView.CreateCoinPill(_layer, null, out var bg, out _overlayIcon, out _overlayText);
            ModernHudView.ApplyCoinArt(bg, _overlayIcon, BoardVisualTheme.FruitSwipeArt);
            _layer.gameObject.SetActive(false);
        }

        internal void HoldWin(int amount) => _win = Mathf.Max(0, amount);
        internal void HoldTree(int amount) => _tree = Mathf.Max(0, amount);
        internal void ClearHeld() => _win = _tree = 0;
        internal int DisplayBalance(int wallet) => Mathf.Max(0, wallet - _win - _tree - _inFlight);

        internal void PlayWin(RectTransform button)
        {
            // Fit the last arrival inside the cart's existing 0.9 second exit.
            Play(_win, button, speed: 2f);
            _win = 0;
        }

        internal void PlayTree(RectTransform prize)
        {
            Play(_tree, prize, speed: 1.35f);
            _tree = 0;
        }

        private float Range(float min, float max) => Mathf.Lerp(min, max, (float)_random.NextDouble());

        internal void Play(int amount, RectTransform source, int count = 0, float speed = 1f, bool sound = true)
        {
            if (amount <= 0 || !isActiveAndEnabled) return;
            if (sound) AudioService.Instance.PlaySfx("coin_fly");
            _layer.gameObject.SetActive(true);
            _layer.SetAsLastSibling();
            Vector2 start = source != null
                ? _layer.InverseTransformPoint(source.TransformPoint(source.rect.center)) : Vector3.zero;
            if (!_layer.rect.Contains(start)) start = Vector2.zero;
            count = Mathf.Min(amount, count > 0 ? count : Mathf.Clamp(amount / 10, 1, 5));
            for (int i = 0; i < count; i++)
            {
                var f = Acquire();
                f.Value = amount / count + (i < amount % count ? 1 : 0);
                _inFlight += f.Value;
                f.Start = start;
                float angle = Range(0f, Mathf.PI * 2f);
                f.Scatter = start + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Range(80f, 200f);
                var bounds = _layer.rect;
                f.Scatter.x = Mathf.Clamp(f.Scatter.x, bounds.xMin + 44f, bounds.xMax - 44f);
                f.Scatter.y = Mathf.Clamp(f.Scatter.y, bounds.yMin + 44f, bounds.yMax - 44f);
                f.Bend = new Vector2((i - (count - 1) * .5f) * 25f, 180f * Range(.61f, 1.39f));
                f.Age = -i * .1f;
                f.Speed = speed;
                f.Duration = .55f * Range(.7f, 1.3f);
                f.Phase = Range(0, Mathf.PI * 2f);
            }
        }

        private Flight Acquire()
        {
            foreach (var item in _pool)
                if (item.Value == 0) return item;
            var f = new Flight();
            var reg = PolishMaterialRegistry.Instance;
            var point = reg != null ? reg.GetSprite("ef_point_004") : null;
            if (point != null)
                for (int i = 0; i < f.Trail.Length; i++)
                    f.Trail[i] = ImageAt("Trail", point, 32f);
            f.Coin = ImageAt("FlyingGold", _overlayIcon.sprite, Diameter);
            f.Coin.preserveAspect = true;
            _pool.Add(f);
            return f;
        }

        private Image ImageAt(string key, Sprite sprite, float size)
        {
            var img = new GameObject(key, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            img.rectTransform.SetParent(_layer, false);
            img.rectTransform.sizeDelta = Vector2.one * size;
            img.raycastTarget = false;
            img.sprite = sprite;
            img.gameObject.SetActive(false);
            return img;
        }

        private void LateUpdate()
        {
            if (_layer == null || !_layer.gameObject.activeSelf) return;
            var target = _shell.ShopView.IsOpen ? _shell.ShopView.CoinTarget :
                _shell.ActiveScreen == ModernScreenKind.Home ? _shell.HomeView.CoinTarget : _shell.HudView.CoinTarget;
            bool covered = !_shell.ShopView.IsOpen && (_shell.PopupsView.IsVisible || _shell.TowerView.IsVisible ||
                _shell.ActiveScreen == ModernScreenKind.Finish || _shell.ActiveScreen == ModernScreenKind.Rank);
            _overlay.gameObject.SetActive(covered);
            if (covered)
            {
                if (target.icon.isActiveAndEnabled)
                    _overlay.position = target.icon.transform.parent.position;
                else
                {
                    UiViewportMetrics.GetSafeInsets(_layer, out _, out float h, out float top, out _, out _, out float right);
                    _overlay.anchoredPosition = new Vector2(-42f - right, -ModernHudView.HeaderInset(top, h));
                }
            }
            var icon = covered ? _overlayIcon : target.icon;
            Vector2 end = _layer.InverseTransformPoint(icon.rectTransform.TransformPoint(icon.rectTransform.rect.center));
            _pulse = Mathf.Max(0f, _pulse - Time.unscaledDeltaTime);
            foreach (var f in _pool)
            {
                if (f.Value == 0) continue;
                f.Age += Time.unscaledDeltaTime * f.Speed;
                if (f.Age < 0) continue;
                if (f.Age >= Pop + f.Duration)
                {
                    _inFlight -= f.Value;
                    if (_inFlight == 0) AudioService.Instance.PlaySfx("bonus_coin_impact", .65f);
                    Hide(f);
                    _pulse = Punch;
                }
                else Draw(f, end, icon.overrideSprite);
            }
            if (_pulsing != null && _pulsing != icon) _pulsing.rectTransform.localScale = Vector3.one;
            _pulsing = icon;
            icon.rectTransform.localScale = Vector3.one * (1f + .2f * Mathf.Sin(Mathf.PI * _pulse / Punch));
            int shown = DisplayBalance(PlayerPrefs.GetInt(RewardEconomy.Wallet, 0));
            if (shown != _lastShown)
            {
                _lastShown = shown;
                _balanceText = shown.ToString();
            }
            target.label.text = _balanceText;
            if (covered) _overlayText.text = _balanceText;
            if (_inFlight == 0 && _pulse <= 0f) _layer.gameObject.SetActive(false);
        }

        private static Vector2 Arc(Flight f, Vector2 end, float time)
        {
            float u = Mathf.Clamp01(time / f.Duration);
            float t = u < .5f ? 2f * u * u : 1f - 2f * (1f - u) * (1f - u);
            return Vector2.Lerp(f.Scatter, end, t) + 2f * t * (1f - t) * f.Bend;
        }

        private static void Draw(Flight f, Vector2 end, Sprite gold)
        {
            float time = f.Age - Pop;
            float u = Mathf.Clamp01(time / f.Duration);
            if (gold != null && f.Coin.sprite != gold) f.Coin.sprite = gold;
            var root = f.Coin.rectTransform;
            root.gameObject.SetActive(true);
            root.anchoredPosition = time < 0
                ? Vector2.Lerp(f.Start, f.Scatter, 1f - Mathf.Pow(1f - f.Age / Pop, 6f))
                : Arc(f, end, time);
            root.localScale = Vector3.one * Mathf.Lerp(1.25f, .85f, u);
            // Keep the apple visible and settle upright at the balance icon.
            float tilt = 16f * Mathf.Sin(f.Age * 17f + f.Phase) * (1f - u);
            root.localRotation = Quaternion.Euler(0f, 0f, tilt);
            for (int i = 0; i < f.Trail.Length; i++)
            {
                var dot = f.Trail[i];
                float sample = time - (i + 1) * .05f;
                if (dot == null || sample < 0f) break;
                dot.gameObject.SetActive(true);
                dot.rectTransform.anchoredPosition = Arc(f, end, sample);
                float weight = 1f - i / 8f;
                dot.rectTransform.localScale = Vector3.one * weight;
                dot.color = new Color(1f, .82f, .27f, weight * Mathf.Clamp01((1f - u) * 5f));
            }
        }

        private static void Hide(Flight f)
        {
            f.Value = 0;
            f.Coin.gameObject.SetActive(false);
            foreach (var dot in f.Trail)
                if (dot != null) dot.gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            ClearHeld();
            foreach (var f in _pool) Hide(f);
            _inFlight = 0;
            _pulse = 0;
            if (_pulsing != null) _pulsing.rectTransform.localScale = Vector3.one;
            if (_layer != null) _layer.gameObject.SetActive(false);
        }

    }
}
