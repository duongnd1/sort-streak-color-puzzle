using System;
using UnityEngine;
using UnityEngine.UI;

namespace SortStreak.Polish
{
    /// <summary>
    /// Custom Fruit-themed animated Finish Celebration Hero (100% Fruit Streak: Sweet Picnic theme, ZERO flowers).
    /// The cart stays parked while the baskets land, then rolls left on Next.
    /// </summary>
    public sealed class GodotFruitCartHero : MonoBehaviour
    {
        public const float AppearDuration = 2.6667f;
        public const float ExitDuration = 0.90f;

        private enum CartPhase { Hidden = 0, Appear = 1, Loop = 2, Disappear = 3 }

        private struct BasketSlot
        {
            public string ResourcePath;
            public Vector2 RestPos;
            public Vector2 Size;
            public float DropDelay;
            public float DropDuration;
            public RectTransform Rt;
            public Image Img;
            public Image ShadowImg;
            public bool Landed;
        }

        private RectTransform _root;
        private RectTransform _cartMover;
        private RectTransform _suspensionPivot;
        private RectTransform _wheelLeft;
        private RectTransform _wheelRight;
        private readonly Image[] _wheelDust = new Image[6];
        private CanvasGroup _cartFade;
        private Image _grassImg;
        private Image _bodyImg;
        private readonly Image[] _ambientSparkles = new Image[8];
        private readonly Vector2[] _sparkleBases =
        {
            new Vector2(-150f, 225f), new Vector2(150f, 235f), new Vector2(-215f, 95f),
            new Vector2(210f, 105f), new Vector2(0f, 180f), new Vector2(-135f, -45f),
            new Vector2(140f, -35f), new Vector2(12f, 275f)
        };

        private BasketSlot[] _slots;
        private CartPhase _phase = CartPhase.Hidden;
        private float _phaseTime;

        public Vector2 CurrentCartOffset => _cartMover != null ? _cartMover.anchoredPosition : Vector2.zero;
        public bool IsIdle => _phase == CartPhase.Loop;

        public static GodotFruitCartHero Create(Transform parent, Vector2 anchoredPos, float scale = 0.86f)
        {
            var go = new GameObject("GodotFruitCartHero", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(760f, 680f);
            rt.localScale = Vector3.one * scale;
            var hero = go.AddComponent<GodotFruitCartHero>();
            hero.Build(rt);
            return hero;
        }

        private void Build(RectTransform rt)
        {
            _root = rt;

            // 0. Lush Green Orchard Grass Mound beneath wheels (100% Fruit theme, ZERO flowers, matching Godot SortParad base!)
            var grassSp = GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/UI/Finish/fruit_cart_grass");
            CreateImg("OrchardGrass", _root, new Vector2(8f, -284f), new Vector2(860f, 232f), grassSp, out _grassImg);
            _grassImg.color = new Color(1f, 1f, 1f, 0f);

            var moverGo = new GameObject("CartMover", typeof(RectTransform));
            _cartFade = moverGo.AddComponent<CanvasGroup>();
            moverGo.transform.SetParent(_root, false);
            _cartMover = moverGo.GetComponent<RectTransform>();
            _cartMover.sizeDelta = _root.sizeDelta;

            // Wheel contact shadows resting on grass
            var wheelShadowSp = GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/UI/soft_radial_shadow");
            CreateImg("WheelShadowL", _cartMover, new Vector2(-186f, -306f), new Vector2(158f, 36f), wheelShadowSp, out var wsl);
            wsl.color = new Color(0.06f, 0.16f, 0.04f, 0.45f);
            CreateImg("WheelShadowR", _cartMover, new Vector2(182f, -306f), new Vector2(158f, 36f), wheelShadowSp, out var wsr);
            wsr.color = new Color(0.06f, 0.16f, 0.04f, 0.45f);

            var wheelSp = GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/UI/Finish/fruit_cart_wheel");
            _wheelLeft = CreateImg("WheelLeft", _cartMover, new Vector2(-186f, -236f), new Vector2(158f, 158f), wheelSp, out _);
            _wheelRight = CreateImg("WheelRight", _cartMover, new Vector2(182f, -236f), new Vector2(158f, 158f), wheelSp, out _);
            var suspGo = new GameObject("Suspension", typeof(RectTransform));
            suspGo.transform.SetParent(_cartMover, false);
            _suspensionPivot = suspGo.GetComponent<RectTransform>();
            _suspensionPivot.sizeDelta = _root.sizeDelta;
            _suspensionPivot.pivot = new Vector2(0.5f, 0.18f);
            _suspensionPivot.anchoredPosition = new Vector2(0f, -218f);

            // BodyHost sits at geometric center (0, 0) of _suspensionPivot (which is already aligned to _cartMover center)
            var bodyHost = new GameObject("BodyHost", typeof(RectTransform));
            bodyHost.transform.SetParent(_suspensionPivot, false);
            var bhRt = bodyHost.GetComponent<RectTransform>();
            bhRt.anchoredPosition = Vector2.zero;
            bhRt.sizeDelta = _root.sizeDelta;

            var bodySp = GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/UI/Finish/fruit_cart_body");
            CreateImg("CartBody", bhRt, new Vector2(24f, 30f), new Vector2(740f, 528f), bodySp, out _bodyImg);
            _bodyImg.preserveAspect = false;

            var reg = PolishMaterialRegistry.Instance;
            var dust = reg != null ? reg.GetSprite("ef_glow_001") ?? reg.GetSprite("et_glow_601") : null;
            if (dust != null)
                for (int i = 0; i < _wheelDust.Length; i++)
                    CreateImg("WheelDust_" + i, _cartMover, Vector2.zero, new Vector2(36f, 36f), dust, out _wheelDust[i]);

            // 3. 7 Heroic Fruit Baskets (+30% larger, exact Godot SortParad proportions, painter's Z-order Top -> Mid -> Bottom!)
            var shadowSp = GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/UI/soft_radial_shadow");
            _slots = new[]
            {
                // Top shelf (drawn first so middle hero basket sits cleanly in front, drops last)
                new BasketSlot { ResourcePath = "FruitSwipeArt/Sprites/Baskets/basket_full_2_blue",   RestPos = new Vector2( -98f,  282f), Size = new Vector2(160f, 184f), DropDelay = 1.28f, DropDuration = 0.36f },
                new BasketSlot { ResourcePath = "FruitSwipeArt/Sprites/Baskets/basket_full_6_cyan",   RestPos = new Vector2(  94f,  282f), Size = new Vector2(160f, 184f), DropDelay = 1.42f, DropDuration = 0.36f },
                // Middle shelf (left & right flanks, then proud center Strawberry Hero)
                new BasketSlot { ResourcePath = "FruitSwipeArt/Sprites/Baskets/basket_full_5_orange", RestPos = new Vector2(-156f,  134f), Size = new Vector2(154f, 177f), DropDelay = 0.84f, DropDuration = 0.35f },
                new BasketSlot { ResourcePath = "FruitSwipeArt/Sprites/Baskets/basket_full_4_purple", RestPos = new Vector2( 150f,  134f), Size = new Vector2(154f, 177f), DropDelay = 1.12f, DropDuration = 0.35f },
                new BasketSlot { ResourcePath = "FruitSwipeArt/Sprites/Baskets/basket_full_0_red",    RestPos = new Vector2(  -3f,  140f), Size = new Vector2(174f, 200f), DropDelay = 0.98f, DropDuration = 0.36f },
                // Bottom shelf (foreground, drops first onto the bottom deck!)
                new BasketSlot { ResourcePath = "FruitSwipeArt/Sprites/Baskets/basket_full_1_yellow", RestPos = new Vector2(-100f,  -14f), Size = new Vector2(164f, 189f), DropDelay = 0.52f, DropDuration = 0.34f },
                new BasketSlot { ResourcePath = "FruitSwipeArt/Sprites/Baskets/basket_full_3_green",  RestPos = new Vector2(  96f,  -14f), Size = new Vector2(164f, 189f), DropDelay = 0.66f, DropDuration = 0.34f },
            };

            for (int i = 0; i < _slots.Length; i++)
            {
                // Soft contact shadow directly on the wooden plank
                CreateImg("Shadow_" + i, bhRt, _slots[i].RestPos + new Vector2(0f, -_slots[i].Size.y * 0.44f),
                    new Vector2(_slots[i].Size.x * 0.88f, 26f), shadowSp, out var shImg);
                shImg.color = new Color(0.20f, 0.10f, 0.04f, 0f);
                _slots[i].ShadowImg = shImg;

                var bSp = GodotThemeCatalog.LoadResourceSprite(_slots[i].ResourcePath);
                var brt = CreateImg("Basket_" + i, bhRt, _slots[i].RestPos, _slots[i].Size, bSp, out var bImg);
                brt.pivot = new Vector2(0.5f, 0.12f); // bottom-grounded pivot for natural landing squash!
                _slots[i].Rt = brt;
                _slots[i].Img = bImg;
            }

            // 4. Ambient golden orchard sparkles floating around fruit baskets in idle
            Sprite spk = GodotThemeCatalog.LoadResourceSprite("FruitSwipeArt/Sprites/VFX/part_sparkle_4pt")
                ?? (reg != null ? reg.GetSprite("et_star_003") : null);
            for (int i = 0; i < _ambientSparkles.Length; i++)
            {
                CreateImg("Sparkle_" + i, bhRt, _sparkleBases[i], new Vector2(30f, 30f), spk, out var si);
                si.color = new Color(1f, 0.94f, 0.60f, 0f);
                _ambientSparkles[i] = si;
            }

            ResetHidden();
        }

        public Vector2 GetButterflyAnchorLocal(int index)
        {
            Vector2[] localAnchors =
            {
                new Vector2(-230f, 275f),
                new Vector2( 235f, 285f),
                new Vector2( 245f, 115f)
            };
            Vector2 basePt = localAnchors[Mathf.Clamp(index, 0, localAnchors.Length - 1)];
            float s = _root != null ? _root.localScale.x : 1f;
            Vector2 cartOff = _cartMover != null ? _cartMover.anchoredPosition * s : Vector2.zero;
            Vector2 rootPos = _root != null ? _root.anchoredPosition : Vector2.zero;
            return rootPos + cartOff + basePt * s;
        }

        public void ResetHidden()
        {
            _phase = CartPhase.Hidden;
            _phaseTime = 0f;
            _cartFade.alpha = 0f;
            if (_grassImg != null)
            {
                _grassImg.color = new Color(1f, 1f, 1f, 0f);
                _grassImg.rectTransform.localScale = Vector3.one * 0.82f;
            }
            SetAmbientSparklesAlpha(0f);
            gameObject.SetActive(false);
        }

        public void PlayAppear()
        {
            SetCartPose(0f, 0f);
            foreach (var puff in _wheelDust)
                if (puff != null) puff.color = Color.clear;
            gameObject.SetActive(true);
            _phase = CartPhase.Appear;
            _phaseTime = 0f;
            _cartFade.alpha = 0f;
            for (int i = 0; i < _slots.Length; i++)
            {
                _slots[i].Landed = false;
                if (_slots[i].Rt != null)
                {
                    _slots[i].Rt.anchoredPosition = GetBasketPivotRest(_slots[i]) + new Vector2(0f, 760f);
                    _slots[i].Rt.localScale = Vector3.one;
                    _slots[i].Rt.localRotation = Quaternion.identity;
                }
                if (_slots[i].Img != null) _slots[i].Img.color = new Color(1f, 1f, 1f, 0f);
                if (_slots[i].ShadowImg != null) _slots[i].ShadowImg.color = new Color(0.20f, 0.10f, 0.04f, 0f);
            }
            SetAmbientSparklesAlpha(0f);
        }

        private void Update()
        {
            if (_phase == CartPhase.Hidden || _phase == CartPhase.Disappear || _cartMover == null || _suspensionPivot == null || _slots == null) return;
            float dt = Mathf.Min(0.05f, Time.unscaledDeltaTime);
            _phaseTime += dt;

            if (_phase == CartPhase.Appear)
            {
                StepAppear();
                if (_phaseTime >= AppearDuration)
                {
                    _phase = CartPhase.Loop;
                    _phaseTime = 0f;
                }
            }
            else if (_phase == CartPhase.Loop)
            {
                StepLoop();
            }
        }

        private void StepAppear()
        {
            _cartFade.alpha = Mathf.SmoothStep(0f, 1f, _phaseTime / 0.3f);

            if (_grassImg != null)
            {
                float gu = Mathf.Clamp01(_phaseTime / 0.48f);
                float ge = 1f - Mathf.Pow(1f - gu, 3f);
                _grassImg.color = new Color(1f, 1f, 1f, ge);
                _grassImg.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.84f, 1.0f, ge);
            }

            // 2. Staggered fruit basket drops onto the 3 wooden shelves
            for (int i = 0; i < _slots.Length; i++)
            {
                var s = _slots[i];
                Vector2 rest = GetBasketPivotRest(s);
                float localT = _phaseTime - s.DropDelay;
                if (localT < 0f) continue;

                if (localT < s.DropDuration)
                {
                    float u = localT / s.DropDuration;
                    float fall = u * u; // accelerating gravity fall
                    s.Rt.anchoredPosition = rest + new Vector2(0f, Mathf.Lerp(700f, 0f, fall));
                    s.Rt.localScale = new Vector3(Mathf.Lerp(0.92f, 0.90f, u), Mathf.Lerp(1.08f, 1.14f, u), 1f);
                    s.Img.color = new Color(1f, 1f, 1f, Mathf.Clamp01(u * 3.8f));
                    s.ShadowImg.color = new Color(0.20f, 0.10f, 0.04f, Mathf.Lerp(0f, 0.34f, fall));
                }
                else
                {
                    if (!s.Landed)
                    {
                        s.Landed = true;
                        _slots[i] = s;
                        HapticService.Instance.Trigger(HapticEvent.MoveOk);
                    }
                    float postT = localT - s.DropDuration;
                    float squashDur = 0.26f;
                    s.Rt.anchoredPosition = rest;
                    s.Img.color = Color.white;
                    s.ShadowImg.color = new Color(0.20f, 0.10f, 0.04f, 0.36f);
                    if (postT < squashDur)
                    {
                        float p = postT / squashDur;
                        float wave = Mathf.Exp(-5.5f * p) * Mathf.Cos(p * Mathf.PI * 2.1f);
                        float sx = 1f + 0.20f * wave;
                        float sy = 1f - 0.18f * wave;
                        s.Rt.localScale = new Vector3(sx, sy, 1f);
                    }
                    else
                    {
                        s.Rt.localScale = Vector3.one;
                    }
                }
            }

            // Fade sparkles in near end of Appear
            if (_phaseTime > 1.85f)
            {
                float spAlpha = Mathf.Clamp01((_phaseTime - 1.85f) / 0.65f);
                UpdateAmbientSparkles(_phaseTime, spAlpha);
            }
        }

        private void StepLoop()
        {
            UpdateAmbientSparkles(_phaseTime + AppearDuration, 1f);
        }

        private void SetCartPose(float x, float tilt)
        {
            _cartMover.anchoredPosition = new Vector2(x, 0f);
            _suspensionPivot.localRotation = Quaternion.Euler(0f, 0f, tilt);
            var rotation = Quaternion.Euler(0f, 0f, -x / 77f * Mathf.Rad2Deg);
            _wheelLeft.localRotation = _wheelRight.localRotation = rotation;
        }

        // Share the popup's unscaled clock so a slow frame cannot cut the roll short.
        public void SetExitTime(float elapsed)
        {
            if (_phase == CartPhase.Hidden) return;
            _phase = CartPhase.Disappear;
            const float windUp = 0.14f;
            if (elapsed < windUp)
            {
                float rock = Mathf.Sin(elapsed / windUp * Mathf.PI * 0.5f);
                SetCartPose(38f * rock, -3.5f * rock);
            }
            else
            {
                float u = Mathf.Clamp01((elapsed - windUp) / (ExitDuration - windUp));
                SetCartPose(Mathf.Lerp(38f, -1380f, u * u * u), Mathf.Lerp(-3.5f, 5.5f, u * 2.2f));
            }

            float alpha = 1f - Mathf.Clamp01(elapsed / 0.30f);
            if (_grassImg != null) _grassImg.color = new Color(1f, 1f, 1f, alpha);
            UpdateAmbientSparkles(_phaseTime + AppearDuration + elapsed, alpha);
            if (elapsed <= 0.12f) return;
            for (int i = 0; i < _wheelDust.Length; i++)
            {
                var puff = _wheelDust[i];
                if (puff == null) continue;
                float cycle = Mathf.Repeat(elapsed * 2.8f + i * 0.19f, 1f);
                float wave = Mathf.Sin(cycle * Mathf.PI);
                float x = (i % 2 == 0 ? -170f : 166f) - (28f + cycle * 96f);
                puff.rectTransform.anchoredPosition = new Vector2(x, -304f + cycle * 42f + wave * 14f);
                puff.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.45f, 1.25f, cycle);
                puff.color = new Color(1f, 0.96f, 0.78f, wave * 0.9f * 0.72f);
            }
        }

        private void UpdateAmbientSparkles(float time, float masterAlpha)
        {
            for (int i = 0; i < _ambientSparkles.Length; i++)
            {
                var img = _ambientSparkles[i];
                if (img == null) continue;
                float cyc = Mathf.Repeat(time * (0.65f + (i % 3) * 0.15f) + i * 0.37f, 1f);
                float a = Mathf.Sin(cyc * Mathf.PI) * masterAlpha * 0.90f;
                float rise = cyc * 38f;
                float sc = Mathf.Lerp(0.45f, 1.05f, Mathf.Sin(cyc * Mathf.PI));
                img.rectTransform.anchoredPosition = _sparkleBases[i] + new Vector2(Mathf.Sin(time * 2f + i) * 8f, rise);
                img.rectTransform.localScale = Vector3.one * sc;
                img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, time * 45f * (i % 2 == 0 ? 1f : -1f));
                img.color = new Color(1f, 0.95f, 0.62f, a);
            }
        }

        private void SetAmbientSparklesAlpha(float a)
        {
            for (int i = 0; i < _ambientSparkles.Length; i++)
                if (_ambientSparkles[i] != null) _ambientSparkles[i].color = new Color(1f, 0.95f, 0.62f, a);
        }

        private static Vector2 GetBasketPivotRest(BasketSlot s)
        {
            // Pivot is at (0.5, 0.12), so offset Y down by (0.5 - 0.12) * height
            return s.RestPos + new Vector2(0f, -(0.5f - 0.12f) * s.Size.y);
        }

        private static RectTransform CreateImg(string name, Transform parent, Vector2 pos, Vector2 size, Sprite sprite, out Image img)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return rt;
        }
    }
}
