using UnityEngine;

namespace SortStreak
{
    public sealed partial class GameScreen
    {
        private static readonly Color Cream = new Color32(255, 252, 246, 255);
        private static readonly Color Biscuit = new Color32(232, 220, 222, 255);
        private static readonly Color Cocoa = new Color32(57, 64, 91, 255);
        private static readonly Color Toast = new Color32(49, 164, 198, 255);
        private static readonly Color Honey = new Color32(255, 200, 70, 255);
        private static readonly Color Terracotta = new Color32(6, 120, 158, 255);
        private static readonly Color Shade = new Color32(60, 63, 87, 43);

        private Texture2D flowers;
        private Texture2D sky;
        private Texture2D gardenSky;

        private static readonly Color PlayBlue = new Color32(13, 117, 211, 255);
        private static readonly Color SkyBlue = new Color32(37, 164, 217, 255);
        private static readonly Color GoldEdge = new Color32(214, 143, 35, 255);

        private static Texture2D Gradient(Color bottom, Color middle, Color top)
        {
            var texture = new Texture2D(1, 96, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < texture.height; y++)
            {
                float t = y / (texture.height - 1f);
                texture.SetPixel(0, y, t < 0.5f ? Color.Lerp(bottom, middle, t * 2)
                    : Color.Lerp(middle, top, t * 2 - 1));
            }
            texture.Apply(false, true);
            return texture;
        }

        private void DrawPaper()
        {
            bool garden = flow.CurrentPage != Page.Board;
            if (garden && gardenSky == null)
                gardenSky = Gradient(new Color32(167, 213, 121, 255), new Color32(92, 211, 222, 255),
                    new Color32(29, 115, 203, 255));
            if (!garden && sky == null)
                sky = Gradient(new Color32(226, 220, 205, 255), new Color32(234, 230, 217, 255),
                    new Color32(249, 246, 233, 255));
            GUI.DrawTexture(new Rect(0, 0, Width, canvasHeight), garden ? gardenSky : sky,
                ScaleMode.StretchToFill, false);
        }

        private bool RoundAction(Rect rect, string glyph, Color face)
        {
            Surface(rect, Color.white, face, 28);
            Text(rect, glyph, 26, face == Cream ? PlayBlue : Color.white, true, TextAnchor.MiddleCenter);
            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        private bool ToolButton(Rect rect, string glyph, string title, bool enabled, bool primary = false)
        {
            Color face = primary ? PlayBlue : enabled ? Cream : (Color)new Color32(215, 225, 223, 255);
            Surface(rect, Color.white, face, 17);
            Color ink = primary ? Color.white : enabled ? PlayBlue : Muted;
            Text(new Rect(rect.x, rect.y + 4, rect.width, 31), glyph, 24, ink, true, TextAnchor.MiddleCenter);
            Text(new Rect(rect.x, rect.y + 34, rect.width, 22), title, 13, ink, true, TextAnchor.MiddleCenter);
            return enabled && GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        private void DrawWordmark(float y)
        {
            Surface(new Rect(50, y, 320, 82), Cream, PlayBlue, 34);
            Flower(new Rect(58, y + 24, 34, 34), 1);
            Flower(new Rect(328, y + 24, 34, 34), 3);
            Text(new Rect(86, y + 5, 248, 70), "Sort Streak", 39, Color.white, true, TextAnchor.MiddleCenter);
        }

        private void Flower(Rect rect, int color)
        {
            if (flowers == null)
            {
                Fill(rect, Colors[color], rect.width / 2);
                Text(rect, Symbols[color], 14, Cream, true, TextAnchor.MiddleCenter);
                return;
            }

            // The atlas starts at the upper left, while texture coordinates start at the lower left.
            const float gutter = 0.003f;
            var uv = new Rect(color % 2 * 0.5f + gutter, (1 - color / 2) * 0.5f + gutter,
                0.5f - 2 * gutter, 0.5f - 2 * gutter);
            GUI.DrawTextureWithTexCoords(rect, flowers, uv, true);
        }

        private void Pot(Rect rect, int target, bool badge)
        {
            Color color = target >= 0 ? Colors[target] : Biscuit;
            Color edge = Color.Lerp(color, Cocoa, 0.28f);
            float rim = rect.height * 0.23f;
            Rect body = new Rect(rect.x + rect.width * 0.09f, rect.y + rim * 0.65f, rect.width * 0.82f, rect.height - rim * 0.65f);
            Surface(body, edge, color, rect.width * 0.19f);
            Fill(new Rect(body.x + body.width * 0.13f, body.y + rim, body.width * 0.2f,
                body.height * 0.48f), Color.Lerp(color, Color.white, 0.46f), 4);
            Surface(new Rect(rect.x, rect.y, rect.width, rim), edge, Color.Lerp(color, Color.white, 0.28f), 5);
            if (target >= 0 && badge)
            {
                float size = rect.height * 0.68f;
                Flower(new Rect(rect.center.x - size * 0.5f, rect.y + rim * 1.05f, size, size), target);
            }
        }

        private void Surface(Rect rect, Color border, Color color, float radius)
        {
            Fill(new Rect(rect.x, rect.y + 3, rect.width, rect.height), Shade, radius);
            Fill(rect, border, radius);
            Fill(new Rect(rect.x + 2, rect.y + 2, rect.width - 4, rect.height - 4), color, radius - 1);
        }

        private void Fill(Rect rect, Color color, float radius)
        {
            radius = Mathf.Min(radius, Mathf.Min(rect.width, rect.height) * 0.5f);
            GUI.DrawTexture(rect, rounded, ScaleMode.StretchToFill, true, 0, color, 0, radius);
        }
    }
}
