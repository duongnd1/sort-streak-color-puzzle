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
        private Texture2D apkHomeBg;
        private Texture2D apkBoardBg;
        private Texture2D apkBoardLeafShadow;
        private Texture2D[] apkFlowers;
        private Texture2D[] apkPots;
        private Texture2D[] apkRopeTop;
        private Texture2D[] apkRopeMid;
        private Texture2D[] apkRopeBot;
        private Texture2D apkPotPark;
        private Texture2D apkRopeParkTop, apkRopeParkMid, apkRopeParkBot;
        private Texture2D apkMysteryFlower;
        private Texture2D apkIceCube;
        private Texture2D apkWoodLockFrame;
        private Texture2D apkWoodLockLeft;
        private Texture2D apkWoodLockRight;
        private Texture2D apkWoodLockClasp;
        private Texture2D apkShelfBoard;
        private Texture2D apkQuotaBarBg;
        private Texture2D apkQuotaSlotEmpty;
        private Texture2D apkQuotaCountTab;
        private Texture2D apkBackIcon;
        private Texture2D apkBtnUndo, apkBtnUndoDis;
        private Texture2D apkBtnHint, apkBtnHintDis;
        private Texture2D apkBtnRope, apkBtnRopeDis;
        private Texture2D apkResetBg, apkResetIcon;
        private Texture2D apkBtnPrimary;
        private Texture2D apkBtnSecondary;
        private Texture2D apkBtnOrange;
        private Texture2D apkBtnRed;
        private Texture2D apkBtnClose;
        private Texture2D apkDialogBg;
        private Texture2D apkCircleGreen, apkCircleGrey;
        private Texture2D apkSoundOn, apkSoundOff;
        private Texture2D apkVibOn, apkVibOff;
        private Texture2D apkNameBg;
        private Texture2D[] apkAvatars;
        private Texture2D apkFireIcon;
        private Texture2D apkLogo;
        private Texture2D apkNavRoundBg;
        private Texture2D apkSettingsIcon;
        private Texture2D apkAvatar;
        private Texture2D apkAvatarFrame;
        private Texture2D apkCoinPill;
        private Texture2D apkCoinIcon;
        private Texture2D apkHexFrame;
        private Texture2D apkHexGrid;
        private Texture2D apkHexMask;
        private bool apkArtLoaded;

        private static readonly string[] ApkColorNames = {
            "red", "yellow", "blue", "green", "purple",
            "orange", "cyan", "pink", "lavender", "teal"
        };

        private static Texture2D LoadApkTex(string relPath)
        {
            var tex = Resources.Load<Texture2D>("ApkAssets/Sprites/" + relPath);
#if UNITY_EDITOR
            if (tex == null)
                tex = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/ApkAssets/Sprites/" + relPath + ".png");
#endif
            if (tex == null)
                Debug.LogWarning("[ApkArt] Missing texture: " + relPath);
            return tex;
        }

        private void EnsureApkArt()
        {
            if (apkArtLoaded) return;
            apkArtLoaded = true;
            apkHomeBg = LoadApkTex("common_homepage_bg");
            apkBoardBg = LoadApkTex("juice_sort/new_background/warm_gradient");
            if (apkBoardBg == null) apkBoardBg = LoadApkTex("juice_sort/board");
            apkBoardLeafShadow = LoadApkTex("juice_sort/gamepage_bg_leaf_shadow");
            apkBackIcon = LoadApkTex("juice_sort/ic_back");
            apkShelfBoard = LoadApkTex("juice_sort/progress_pot_board");
            apkQuotaBarBg = LoadApkTex("juice_sort/quota_bar_bg");
            apkQuotaSlotEmpty = LoadApkTex("juice_sort/quota_slot_empty");
            apkQuotaCountTab = LoadApkTex("juice_sort/quota_count_tab");
            apkPotPark = LoadApkTex("juice_sort/pot_park");
            apkRopeParkTop = LoadApkTex("juice_sort/rope_park_top");
            apkRopeParkMid = LoadApkTex("juice_sort/rope_park_mid");
            apkRopeParkBot = LoadApkTex("juice_sort/rope_park_bottom");
            apkMysteryFlower = LoadApkTex("juice_sort/gp_flower_question");
            apkIceCube = LoadApkTex("juice_sort/frozen_ice_cube");
            apkWoodLockFrame = LoadApkTex("juice_sort/wood_door/frame");
            apkWoodLockLeft = LoadApkTex("juice_sort/wood_door/left_front");
            apkWoodLockRight = LoadApkTex("juice_sort/wood_door/right_front");
            apkWoodLockClasp = LoadApkTex("juice_sort/wood_door/clasp");
            apkBtnUndo = LoadApkTex("prop_btn_undo");
            apkBtnUndoDis = LoadApkTex("prop_btn_undo_disabled");
            apkBtnHint = LoadApkTex("prop_btn_hint");
            apkBtnHintDis = LoadApkTex("prop_btn_hint_disabled");
            apkBtnRope = LoadApkTex("prop_btn_rope");
            apkBtnRopeDis = LoadApkTex("prop_btn_rope_disabled");
            apkResetBg = LoadApkTex("juice_sort/reset_icon_bg");
            apkResetIcon = LoadApkTex("juice_sort/common_ic_reset");
            apkBtnPrimary = LoadApkTex("common_btn_bg_primary");
            apkBtnSecondary = LoadApkTex("common_btn_bg_secondary");
            apkBtnOrange = LoadApkTex("btn_primary_bg_orange");
            apkBtnRed = LoadApkTex("btn_red_bg");
            if (apkBtnRed == null) apkBtnRed = LoadApkTex("common_btn_bg_red");
            apkBtnClose = LoadApkTex("common_btn_close_red");
            apkDialogBg = LoadApkTex("common_dialog_bg");
            apkCircleGreen = LoadApkTex("common_btn_cricle_green");
            apkCircleGrey = LoadApkTex("common_btn_cricle_grey");
            apkSoundOn = LoadApkTex("ic_sounds_on");
            apkSoundOff = LoadApkTex("ic_sounds_off");
            apkVibOn = LoadApkTex("ic_vibration_on");
            apkVibOff = LoadApkTex("ic_vibration_off");
            apkNameBg = LoadApkTex("avatar_select_name_bg");
            apkFireIcon = LoadApkTex("common_btn_fire_white");
            apkLogo = LoadApkTex("splash_logo");
            apkNavRoundBg = LoadApkTex("common_nav_round_bg");
            apkSettingsIcon = LoadApkTex("common_setting");
            apkAvatarFrame = LoadApkTex("common_rank_avatar_frame_current");
            apkAvatars = new Texture2D[12];
            for (int a = 0; a < 10; a++)
                apkAvatars[a] = LoadApkTex(string.Format("common_rank_avatar_new_qstyle_{0:00}", a + 1));
            apkAvatars[10] = LoadApkTex("common_rank_avatar_animal_01");
            apkAvatars[11] = LoadApkTex("common_rank_avatar_animal_02");
            int savedAvatar = Mathf.Clamp(PlayerPrefs.GetInt("SortStreak.AvatarIdx", 10), 0, 11);
            apkAvatar = apkAvatars[savedAvatar] != null ? apkAvatars[savedAvatar] : apkAvatars[10];
            apkCoinPill = LoadApkTex("game_coin_pill_bg");
            apkCoinIcon = LoadApkTex("game_coin_icon");
            apkHexFrame = LoadApkTex("home_hex_hex_frame");
            apkHexGrid = LoadApkTex("home_hex_hex_grid_shadow");
            apkHexMask = LoadApkTex("home_hex_hex_mask");
            apkFlowers = new Texture2D[ApkColorNames.Length];
            apkPots = new Texture2D[ApkColorNames.Length];
            apkRopeTop = new Texture2D[ApkColorNames.Length];
            apkRopeMid = new Texture2D[ApkColorNames.Length];
            apkRopeBot = new Texture2D[ApkColorNames.Length];
            for (int i = 0; i < ApkColorNames.Length; i++)
            {
                string c = ApkColorNames[i];
                apkFlowers[i] = LoadApkTex("juice_sort/flower_" + c);
                apkPots[i] = LoadApkTex("juice_sort/pot_" + c);
                apkRopeTop[i] = LoadApkTex("juice_sort/rope_" + c + "_top");
                apkRopeMid[i] = LoadApkTex("juice_sort/rope_" + c + "_mid");
                apkRopeBot[i] = LoadApkTex("juice_sort/rope_" + c + "_bottom");
            }
        }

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
            EnsureApkArt();
            bool garden = flow.CurrentPage != Page.Board && verifiedPreview == null;
            Texture2D bg = garden ? apkHomeBg : apkBoardBg;
            if (bg != null)
            {
                GUI.DrawTexture(new Rect(0, 0, Width, canvasHeight), bg, ScaleMode.ScaleAndCrop, true);
                if (!garden && apkBoardLeafShadow != null)
                    GUI.DrawTexture(new Rect(0, 0, Width, 140), apkBoardLeafShadow, ScaleMode.StretchToFill, true);
                return;
            }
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
            EnsureApkArt();
            Texture2D iconTex = null;
            if (title == "Undo") iconTex = enabled ? apkBtnUndo : apkBtnUndoDis;
            else if (title == "Hint") iconTex = enabled ? apkBtnHint : apkBtnHintDis;
            else if (title == "Add rope") iconTex = enabled ? apkBtnRope : apkBtnRopeDis;
            if (iconTex != null)
            {
                Surface(rect, Biscuit, Cream, 16);
                GUI.DrawTexture(new Rect(rect.x + 10, rect.y + 8, rect.width - 20, rect.height - 16),
                    iconTex, ScaleMode.ScaleToFit, true);
                Rect badge = new Rect(rect.xMax - 24, rect.yMax - 20, 24, 20);
                Fill(badge, enabled ? SkyBlue : Muted, 10);
                Text(badge, title == "Add rope" ? "1" : "∞", 11, Color.white, true, TextAnchor.MiddleCenter);
                return enabled && GUI.Button(rect, GUIContent.none, GUIStyle.none);
            }
            if (title == "Restart" && apkResetBg != null)
            {
                GUI.DrawTexture(rect, apkResetBg, ScaleMode.ScaleToFit, true);
                if (apkResetIcon != null)
                    GUI.DrawTexture(new Rect(rect.x + rect.width * 0.22f, rect.y + rect.height * 0.16f,
                        rect.width * 0.56f, rect.height * 0.56f), apkResetIcon, ScaleMode.ScaleToFit, true);
                if (apkBtnOrange != null)
                {
                    Rect tag = new Rect(rect.x - 2, rect.yMax - 19, rect.width + 4, 21);
                    DrawNineSlicePill(tag, apkBtnOrange);
                    ShadowText(tag, "Restart", 11, Color.white);
                }
                return enabled && GUI.Button(rect, GUIContent.none, GUIStyle.none);
            }
            if (primary && apkBtnPrimary != null)
            {
                GUI.DrawTexture(rect, apkBtnPrimary, ScaleMode.StretchToFill, true);
                Text(new Rect(rect.x, rect.y + 4, rect.width, 31), glyph, 24, Color.white, true, TextAnchor.MiddleCenter);
                Text(new Rect(rect.x, rect.y + 34, rect.width, 22), title, 13, Color.white, true, TextAnchor.MiddleCenter);
                return enabled && GUI.Button(rect, GUIContent.none, GUIStyle.none);
            }
            Color face = primary ? PlayBlue : enabled ? Cream : (Color)new Color32(215, 225, 223, 255);
            Surface(rect, Color.white, face, 17);
            Color ink = primary ? Color.white : enabled ? PlayBlue : Muted;
            Text(new Rect(rect.x, rect.y + 4, rect.width, 31), glyph, 24, ink, true, TextAnchor.MiddleCenter);
            Text(new Rect(rect.x, rect.y + 34, rect.width, 22), title, 13, ink, true, TextAnchor.MiddleCenter);
            return enabled && GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        private void DrawWordmark(float y)
        {
            EnsureApkArt();
            if (apkLogo != null)
            {
                GUI.DrawTexture(new Rect(55, y - 12, 310, 128), apkLogo, ScaleMode.ScaleToFit, true);
                return;
            }
            Surface(new Rect(50, y, 320, 82), Cream, PlayBlue, 34);
            Flower(new Rect(58, y + 24, 34, 34), 1);
            Flower(new Rect(328, y + 24, 34, 34), 3);
            Text(new Rect(86, y + 5, 248, 70), "Sort Streak", 39, Color.white, true, TextAnchor.MiddleCenter);
        }

        private bool DrawApkAvatarButton(Rect rect)
        {
            EnsureApkArt();
            if (apkAvatar != null)
            {
                GUI.DrawTexture(rect, apkAvatar, ScaleMode.ScaleToFit, true);
                if (apkAvatarFrame != null)
                    GUI.DrawTexture(rect, apkAvatarFrame, ScaleMode.ScaleToFit, true);
                return GUI.Button(rect, GUIContent.none, GUIStyle.none);
            }
            return Button(rect, "Rank", true);
        }

        private bool DrawApkBackButton(Rect rect)
        {
            EnsureApkArt();
            if (apkNavRoundBg != null)
                GUI.DrawTexture(rect, apkNavRoundBg, ScaleMode.ScaleToFit, true);
            else
                Surface(rect, Color.white, Cream, rect.width * 0.5f);
            if (apkBackIcon != null)
            {
                Rect iconRect = new Rect(rect.x + rect.width * 0.24f, rect.y + rect.height * 0.24f,
                    rect.width * 0.52f, rect.height * 0.52f);
                GUI.DrawTexture(iconRect, apkBackIcon, ScaleMode.ScaleToFit, true);
            }
            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        private bool DrawApkSettingsButton(Rect rect)
        {
            EnsureApkArt();
            if (apkNavRoundBg != null)
                GUI.DrawTexture(rect, apkNavRoundBg, ScaleMode.ScaleToFit, true);
            else
                Surface(rect, Color.white, Cream, rect.width * 0.5f);
            if (apkSettingsIcon != null)
            {
                Rect iconRect = new Rect(rect.x + rect.width * 0.2f, rect.y + rect.height * 0.2f,
                    rect.width * 0.6f, rect.height * 0.6f);
                GUI.DrawTexture(iconRect, apkSettingsIcon, ScaleMode.ScaleToFit, true);
            }
            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        private static void DrawNineSlicePill(Rect rect, Texture2D tex)
        {
            if (tex == null) return;
            tex.wrapMode = TextureWrapMode.Clamp;
            float u = 0.45f;
            float v = 0.45f;
            float capX = Mathf.Min(rect.width * 0.48f, rect.height * 0.48f);
            float capY = rect.height * 0.45f;

            float[] sx = { rect.x, rect.x + capX, rect.xMax - capX, rect.xMax };
            float[] sy = { rect.y, rect.y + capY, rect.yMax - capY, rect.yMax };
            float[] ux = { 0f, u, 1f - u, 1f };
            float[] vy = { 1f, 1f - v, v, 0f };

            for (int row = 0; row < 3; row++)
            {
                float h = sy[row + 1] - sy[row];
                float vh = vy[row] - vy[row + 1];
                if (h <= 0.1f) continue;
                float drawH = h + (row < 2 ? 0.9f : 0f);
                for (int col = 0; col < 3; col++)
                {
                    float w = sx[col + 1] - sx[col];
                    float uw = ux[col + 1] - ux[col];
                    if (w <= 0.1f) continue;
                    float drawW = w + (col < 2 ? 0.9f : 0f);
                    GUI.DrawTextureWithTexCoords(
                        new Rect(sx[col], sy[row], drawW, drawH),
                        tex,
                        new Rect(ux[col], vy[row + 1], uw, vh),
                        true);
                }
            }
        }

        private static void DrawNineSliceBox(Rect rect, Texture2D tex, float pad = 28f)
        {
            if (tex == null) return;
            tex.wrapMode = TextureWrapMode.Clamp;
            float u = 0.28f;
            float v = 0.28f;
            float cx = Mathf.Min(pad, rect.width * 0.42f);
            float cy = Mathf.Min(pad, rect.height * 0.42f);

            float[] sx = { rect.x, rect.x + cx, rect.xMax - cx, rect.xMax };
            float[] sy = { rect.y, rect.y + cy, rect.yMax - cy, rect.yMax };
            float[] ux = { 0f, u, 1f - u, 1f };
            float[] vy = { 1f, 1f - v, v, 0f };

            for (int row = 0; row < 3; row++)
            {
                float h = sy[row + 1] - sy[row];
                float vh = vy[row] - vy[row + 1];
                if (h <= 0.1f) continue;
                float drawH = h + (row < 2 ? 0.9f : 0f);
                for (int col = 0; col < 3; col++)
                {
                    float w = sx[col + 1] - sx[col];
                    float uw = ux[col + 1] - ux[col];
                    if (w <= 0.1f) continue;
                    float drawW = w + (col < 2 ? 0.9f : 0f);
                    GUI.DrawTextureWithTexCoords(
                        new Rect(sx[col], sy[row], drawW, drawH),
                        tex,
                        new Rect(ux[col], vy[row + 1], uw, vh),
                        true);
                }
            }
        }

        private void ShadowText(Rect rect, string text, int size, Color color, TextAnchor align = TextAnchor.MiddleCenter)
        {
            Text(new Rect(rect.x, rect.y + 1.5f, rect.width, rect.height), text, size,
                new Color(0f, 0f, 0f, 0.35f), true, align);
            Text(rect, text, size, color, true, align);
        }

        private bool DrawApkPlayButton(Rect rect, string title, string subtitle, bool isHard)
        {
            EnsureApkArt();
            Texture2D bg = isHard && apkBtnRed != null ? apkBtnRed : apkBtnPrimary;
            if (bg != null)
            {
                DrawNineSlicePill(rect, bg);
                if (!string.IsNullOrEmpty(subtitle))
                {
                    ShadowText(new Rect(rect.x, rect.y + 7, rect.width, 34), title, 25, Color.white);
                    if (isHard && apkFireIcon != null)
                        GUI.DrawTexture(new Rect(rect.center.x - 38, rect.y + 42, 16, 17), apkFireIcon, ScaleMode.ScaleToFit, true);
                    ShadowText(new Rect(rect.x + (isHard && apkFireIcon != null ? 10 : 0), rect.y + 39, rect.width, 22),
                        subtitle, 15, Color.white);
                }
                else
                {
                    ShadowText(rect, title, 27, Color.white);
                }
                return GUI.Button(rect, GUIContent.none, GUIStyle.none);
            }
            return Button(rect, title, true, true);
        }

        private bool DrawApkSecondaryButton(Rect rect, string title)
        {
            EnsureApkArt();
            if (apkBtnSecondary != null)
            {
                DrawNineSlicePill(rect, apkBtnSecondary);
                ShadowText(rect, title, 18, Color.white);
                return GUI.Button(rect, GUIContent.none, GUIStyle.none);
            }
            return Button(rect, title, true);
        }

        private void Flower(Rect rect, int color)
        {
            EnsureApkArt();
            if (color >= 0 && apkFlowers != null)
            {
                Texture2D tex = apkFlowers[color % apkFlowers.Length];
                if (tex != null)
                {
                    GUI.DrawTexture(rect, tex, ScaleMode.ScaleToFit, true);
                    return;
                }
            }
            if (flowers == null || color < 0 || color >= Colors.Length)
            {
                Color c = color >= 0 && color < Colors.Length ? Colors[color] : VerifiedColor(color);
                Fill(rect, c, rect.width / 2);
                if (color >= 0 && color < Symbols.Length)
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
            EnsureApkArt();
            if (target < 0 && apkPotPark != null)
            {
                GUI.DrawTexture(rect, apkPotPark, ScaleMode.ScaleToFit, true);
                return;
            }
            if (target >= 0 && apkPots != null)
            {
                Texture2D potTex = apkPots[target % apkPots.Length];
                if (potTex != null)
                {
                    GUI.DrawTexture(rect, potTex, ScaleMode.ScaleToFit, true);
                    return;
                }
            }
            Color color = target >= 0 ? VerifiedColor(target) : Biscuit;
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
