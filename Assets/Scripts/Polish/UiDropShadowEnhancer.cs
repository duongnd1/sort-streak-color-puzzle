using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SortStreak.Polish
{
    /// <summary>
    /// Automatically applies soft, layered drop shadows (UnityEngine.UI.Shadow) to every UI element
    /// that sits over another UI layer (buttons, icons, badges, pills, cards, avatars, logos, trophies, gifts),
    /// including dynamically spawned rows/popups, while cleanly excluding full-screen backgrounds, scrims,
    /// masked hex tiles, glows/ripples/sweeps, custom-shader graphics, TMP texts, and Spine SkeletonGraphics.
    /// </summary>
    public sealed class UiDropShadowEnhancer : MonoBehaviour
    {
        private static readonly Color ButtonCardShadowColor = new Color(0.05f, 0.08f, 0.14f, 0.34f);
        private static readonly Color IconShadowColor = new Color(0.05f, 0.08f, 0.14f, 0.30f);
        private static readonly Color SmallBadgeShadowColor = new Color(0.04f, 0.07f, 0.12f, 0.28f);

        private static readonly string[] SkipNameTokens =
        {
            "shadow", "scrim", "backdrop", "background", "bg_picnic", "homepage_bg",
            "loadingbg", "listbg", "wallbg", "cloud", "glow", "ripple", "sweep",
            "flash", "halo", "ray", "rainbow", "sparkle", "star", "clip", "mask",
            "trough", "fill", "divider", "line", "fade", "cover", "frame_selected",
            "selection", "dockbg", "bottom_bg", "scroll", "viewport", "smoke", "fog",
            "grass", "ground", "sky", "hill", "curtain", "vignette", "shine", "glint"
        };

        private static readonly string[] CardOrButtonTokens =
        {
            "btn", "button", "card", "panel", "modal", "pill", "tray", "banner",
            "bar", "slot", "tooltip", "gift", "chest", "frame", "board", "toast",
            "tutorial", "dialog", "box", "badge", "chip", "dock", "footer", "header",
            "row", "cell", "item", "tab", "cta", "play", "next", "close", "ok"
        };

        private readonly HashSet<int> _processedIds = new HashSet<int>();
        private readonly List<Graphic> _scratchGraphics = new List<Graphic>(256);
        private float _nextScanAt;
        private int _lastTotalDescendantCount = -1;

        public void ApplyNow()
        {
            ScanAndEnhance(force: true);
        }

        private void OnEnable()
        {
            _nextScanAt = 0f;
            ScanAndEnhance(force: true);
        }

        private void LateUpdate()
        {
            if (Time.unscaledTime < _nextScanAt) return;
            _nextScanAt = Time.unscaledTime + 0.28f;

            // Fast cheap change detector: only walk all graphics when hierarchy count changes
            _scratchGraphics.Clear();
            GetComponentsInChildren(true, _scratchGraphics);
            if (_scratchGraphics.Count == _lastTotalDescendantCount) return;
            _lastTotalDescendantCount = _scratchGraphics.Count;
            ProcessGraphicsList(_scratchGraphics);
        }

        private void ScanAndEnhance(bool force)
        {
            _scratchGraphics.Clear();
            GetComponentsInChildren(true, _scratchGraphics);
            if (!force && _scratchGraphics.Count == _lastTotalDescendantCount) return;
            _lastTotalDescendantCount = _scratchGraphics.Count;
            ProcessGraphicsList(_scratchGraphics);
        }

        private void ProcessGraphicsList(List<Graphic> graphics)
        {
            UiViewportMetrics.GetCanvasSize(transform as RectTransform, out float canvasW, out float canvasH);

            for (int i = 0; i < graphics.Count; i++)
            {
                var g = graphics[i];
                if (g == null) continue;
                int id = g.GetInstanceID();
                if (_processedIds.Contains(id)) continue;
                _processedIds.Add(id);

                // Only enhance uGUI Image & RawImage (never TMP_Text or Spine SkeletonGraphic!)
                bool isImage = g is Image;
                bool isRawImage = !isImage && g is RawImage;
                if (!isImage && !isRawImage) continue;

                // Never duplicate existing Shadow/Outline BaseMeshEffects (e.g., hand-tuned shadows)
                if (g.GetComponent<Shadow>() != null) continue;

                if (!ShouldReceiveDropShadow(g, isImage, canvasW, canvasH, out Color shadowColor, out Vector2 shadowOffset))
                    continue;

                var sh = g.gameObject.AddComponent<Shadow>();
                sh.effectColor = shadowColor;
                sh.effectDistance = shadowOffset;
                sh.useGraphicAlpha = true;
            }
        }

        private static bool ShouldReceiveDropShadow(
            Graphic g,
            bool isImage,
            float canvasW,
            float canvasH,
            out Color shadowColor,
            out Vector2 shadowOffset)
        {
            shadowColor = IconShadowColor;
            shadowOffset = new Vector2(2f, -4f);

            var go = g.gameObject;
            var rt = g.rectTransform;
            if (rt == null) return false;

            // Skip completely invisible/transparent hitboxes & scrims
            if (g.color.a < 0.25f) return false;

            // Skip graphics with custom shaders (BannerClothWave, Sweep, Ripple, Rainbow, DisabledGray, etc.)
            if (g.material != null && g.material != g.defaultMaterial) return false;

            // Skip masks and anything directly clipped inside a puzzle/hex mask
            if (go.GetComponent<Mask>() != null || go.GetComponent<RectMask2D>() != null) return false;
            var parent = rt.parent;
            if (parent != null)
            {
                if (parent.GetComponent<Mask>() != null) return false;
                string pName = parent.name;
                if (pName.IndexOf("Mask", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    pName.IndexOf("Hex", StringComparison.OrdinalIgnoreCase) >= 0)
                    return false;
            }

            // Skip full-screen stretched root views / scrims / backgrounds
            bool isFullStretch = rt.anchorMin.x <= 0.02f && rt.anchorMin.y <= 0.02f &&
                                 rt.anchorMax.x >= 0.98f && rt.anchorMax.y >= 0.98f &&
                                 Mathf.Abs(rt.offsetMin.x) < 40f && Mathf.Abs(rt.offsetMax.x) < 40f;
            if (isFullStretch && go.GetComponent<Button>() == null) return false;

            Vector2 size = rt.rect.size;
            if (size.x < 1f || size.y < 1f) size = rt.sizeDelta;
            if (size.x >= canvasW * 0.88f && size.y >= canvasH * 0.60f && go.GetComponent<Button>() == null)
                return false;

            // Skip elements whose own name or sprite name explicitly marks them as non-shadowed FX/background
            string objName = go.name;
            if (ContainsAnyToken(objName, SkipNameTokens)) return false;

            if (isImage)
            {
                var img = (Image)g;
                if (img.sprite != null)
                {
                    string spName = img.sprite.name;
                    if (ContainsAnyToken(spName, SkipNameTokens)) return false;
                }
                else if (go.GetComponent<Button>() == null && !ContainsAnyToken(objName, CardOrButtonTokens))
                {
                    // Skip plain untextured helper rects unless they are explicit buttons/cards
                    return false;
                }
            }

            // Skip root-level view containers directly under Canvas (e.g., ModernHomeView, ModernFinishView)
            if (parent != null && parent.GetComponent<Canvas>() != null && go.GetComponent<Button>() == null)
                return false;

            // Classify shadow weight: Button/Card vs Standard Icon vs Small Badge
            bool isButtonOrCard = go.GetComponent<Button>() != null
                || go.GetComponent<CommonButtonMotion>() != null
                || ContainsAnyToken(objName, CardOrButtonTokens);

            float maxDim = Mathf.Max(Mathf.Abs(size.x), Mathf.Abs(size.y));
            if (maxDim > 0f && maxDim <= 64f)
            {
                shadowColor = SmallBadgeShadowColor;
                shadowOffset = new Vector2(1.5f, -2.5f);
            }
            else if (isButtonOrCard)
            {
                shadowColor = ButtonCardShadowColor;
                shadowOffset = new Vector2(0f, -6f);
            }
            else
            {
                shadowColor = IconShadowColor;
                shadowOffset = new Vector2(2f, -4f);
            }

            return true;
        }

        private static bool ContainsAnyToken(string text, string[] tokens)
        {
            if (string.IsNullOrEmpty(text)) return false;
            for (int i = 0; i < tokens.Length; i++)
            {
                if (text.IndexOf(tokens[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }
    }
}
