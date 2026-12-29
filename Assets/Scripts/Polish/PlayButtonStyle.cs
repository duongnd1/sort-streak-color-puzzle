using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SortStreak.Polish
{
    internal static class PlayButtonStyle
    {
        internal enum Tone { Blue, Green, Gold, Coral, Pink, Gray, Header }

        private const string PlayPath = "FruitSwipeArt/Sprites/UI/FruitHome/common_btn_bg_secondary";
        private static readonly Dictionary<Tone, Material> Surfaces = new();
        private static Sprite _play;
        private static readonly Dictionary<(TMP_FontAsset, Tone), Material> Outlines = new();

        internal static void StyleLabel(TMP_Text label, Tone tone)
        {
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.fontStyle = FontStyles.Normal;
            label.color = Color.white;
            if (!label.font || !label.font.material) return;
            var key = (label.font, tone);
            if (!Outlines.TryGetValue(key, out var outline) || !outline)
            {
                Color32 edge = tone switch
                {
                    Tone.Green => new Color32(21, 101, 39, 255),
                    Tone.Gold => new Color32(147, 78, 6, 255),
                    Tone.Coral => new Color32(148, 50, 39, 255),
                    Tone.Pink => new Color32(142, 88, 85, 255),
                    _ => new Color32(22, 69, 124, 255)
                };
                outline = new Material(label.font.material);
                outline.EnableKeyword("OUTLINE_ON");
                outline.SetColor(ShaderUtilities.ID_OutlineColor, edge);
                outline.SetFloat(ShaderUtilities.ID_OutlineWidth, .29f);
                outline.SetFloat(ShaderUtilities.ID_FaceDilate, .10f);
                Outlines[key] = outline;
            }
            label.fontSharedMaterial = outline;
        }

        internal static Material Surface(Tone tone)
        {
            if (tone == Tone.Blue) return null;
            if (Surfaces.TryGetValue(tone, out var surface) && surface) return surface;
            var shader = Resources.Load<Shader>("PlaySurface");
            if (!shader || !shader.isSupported) return null;
            Color32 face = tone switch
            {
                Tone.Green => new Color32(37, 201, 49, 255),
                Tone.Gold => new Color32(255, 174, 15, 255),
                Tone.Coral => new Color32(255, 101, 89, 255),
                Tone.Pink => new Color32(255, 221, 216, 255),
                Tone.Header => new Color32(255, 132, 106, 255),
                _ => new Color32(164, 172, 183, 255)
            };
            surface = new Material(shader) { name = "Play " + tone };
            surface.SetColor("_Face", face);
            Surfaces[tone] = surface;
            return surface;
        }

        internal static void Apply(Image image, Tone tone, float height)
        {
            // Load the imported sprite directly. Creating a sprite from just its texture loses the borders.
            if (!_play) _play = Resources.Load<Sprite>(PlayPath);
            image.sprite = _play;
            image.type = Image.Type.Sliced;
            image.preserveAspect = false;
            image.fillCenter = true;
            image.pixelsPerUnitMultiplier = 2.15f * 120f / Mathf.Max(1f, height);
            image.color = Color.white;
            image.material = Surface(tone);
        }
    }
}
