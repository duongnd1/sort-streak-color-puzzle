using UnityEngine;

namespace SortStreak
{
    public sealed partial class GameScreen
    {
        private static readonly string[] StoryTitles = {
            "Sunny Meadow", "Coconut Beach", "Strawberry Town", "Lavender Peaks",
            "Rainbow Lagoon", "Emerald Forest", "Picnic Orchard", "Berry Cove",
            "Honey Mill", "Candy Hills", "Frosty Pines", "Starlight Falls",
            "Breeze Island", "Sweet Harbor", "Golden Valley", "Crystal Summit"
        };

        private Texture2D storyAtlasA;
        private Texture2D storyAtlasB;
        private int galleryScene;
        private int mainClears = -1;

        private static bool IsMainComplete(int index)
        {
            return PlayerPrefs.GetInt("SortStreak.Completed.Main." + index, 0) != 0 ||
                index < PlayerPrefs.GetInt("SortStreak.Stage", 0);
        }

        private int MainClears
        {
            get
            {
                if (mainClears < 0)
                {
                    int legacy = 0;
                    int stage = PlayerPrefs.GetInt("SortStreak.Stage", 0);
                    for (int i = 0; i < flow.MainCount; i++)
                        if (i < stage || PlayerPrefs.GetInt("SortStreak.Completed.Main." + i, 0) != 0)
                            legacy++;

                    mainClears = legacy;
                }
                return mainClears;
            }
        }

        private CampaignProgress campaignProgress;
        private CampaignProgress Progress
        {
            get
            {
                if (campaignProgress == null)
                {
                    var bank = LoadCachedExpansionBank(0);
                    campaignProgress = new CampaignProgress(bank == null ? 0 : bank.levels.Length, PlayerPrefs.GetInt);
                }
                return campaignProgress;
            }
        }

        private Texture2D bakedHexTex;
        private int bakedHexScene = -1;
        private int bakedHexUnlocked = -1;
        private int cachedLabelScene = -1;
        private int cachedLabelUnlocked = -1;
        private string cachedSceneLabel;
        private string cachedSceneCountLabel;

        private static Color32[] ReadTexPixels(Texture2D src, int w, int h)
        {
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(src, rt);
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            Texture2D tmp = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tmp.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tmp.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            Color32[] px = tmp.GetPixels32();
            if (Application.isPlaying) Object.Destroy(tmp);
            else Object.DestroyImmediate(tmp);
            return px;
        }

        private Texture2D GetSagaWorldTexture(int scene)
        {
            EnsureApkArt();
            if (fsSagaWorlds != null && fsSagaWorlds.Length > 0)
            {
                Texture2D world = fsSagaWorlds[Mathf.Abs(scene) % fsSagaWorlds.Length];
                if (world != null) return world;
            }
            if (storyAtlasA == null)
                storyAtlasA = Resources.Load<Texture2D>("BotanicalArt/Sprites/story_garden_A");
            return storyAtlasA;
        }

        private Texture2D GetBakedHexScene(int scene, int unlocked, int count)
        {
            if (bakedHexTex != null && bakedHexScene == scene && bakedHexUnlocked == unlocked)
                return bakedHexTex;

            Texture2D src = GetSagaWorldTexture(scene);
            if (src == null || apkHexMask == null) return null;

            const int w = 256;
            const int h = 236;
            Color32[] maskPx = ReadTexPixels(apkHexMask, w, h);
            Color32[] scenePx = ReadTexPixels(src, w, h);
            var outPx = new Color32[w * h];
            var cream = new Color32(252, 246, 227, 255);
            float cx = w * 0.5f;
            float cy = h * 0.5f;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    byte ma = maskPx[i].a;
                    if (ma < 8)
                    {
                        outPx[i] = new Color32(0, 0, 0, 0);
                        continue;
                    }
                    // Map pixel to 1 of 25 puzzle pieces (center circle + 4 rows of equilateral triangles)
                    float dx = x - cx;
                    float dy = y - cy;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    int pieceIdx;
                    if (dist < w * 0.125f)
                    {
                        pieceIdx = count - 1;
                    }
                    else
                    {
                        float ny = 1f - (float)y / h; // 0=top .. 1=bottom
                        float nx = (float)x / w;      // 0=left .. 1=right
                        int row = Mathf.Clamp(Mathf.FloorToInt(ny * 4f), 0, 3);
                        float rowFrac = ny * 4f - row;
                        float colShift = (row % 2 == 0) ? rowFrac * 0.5f : (1f - rowFrac) * 0.5f;
                        int colIdx = Mathf.Clamp(Mathf.FloorToInt(nx * 6f + colShift), 0, 5);
                        pieceIdx = (row * 6 + colIdx) % Mathf.Max(1, count - 1);
                    }
                    // Deterministic spread so unlocked triangles appear across the hexagon
                    int order = (pieceIdx * 7 + 3) % count;
                    Color32 col = order < unlocked ? scenePx[i] : cream;
                    col.a = ma;
                    outPx[i] = col;
                }
            }

            if (bakedHexTex == null)
                bakedHexTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            bakedHexTex.SetPixels32(outPx);
            bakedHexTex.Apply();
            bakedHexScene = scene;
            bakedHexUnlocked = unlocked;
            return bakedHexTex;
        }

        private void DrawStoryCardAt(float topY, float availHeight, out bool openChapters)
        {
            openChapters = false;
            if (Progress.Count == 0) return;
            EnsureApkArt();
            int active = StoryProgress.CurrentScene(Progress.Count, Progress.Cleared);
            int unlocked = StoryProgress.Unlocked(Progress.Count, Progress.Cleared, active);
            int count = StoryProgress.PiecesInScene(Progress.Count, active);

            string sceneTitle = UiText.SceneTitle(active + 1);
            if (cachedSceneLabel == null || cachedLabelScene != active || cachedLabelUnlocked != unlocked ||
                cachedSceneLabel != sceneTitle)
            {
                cachedLabelScene = active;
                cachedLabelUnlocked = unlocked;
                cachedSceneLabel = sceneTitle;
                cachedSceneCountLabel = unlocked + "/" + count;
            }

            if (homeSheet && count == 25 && active < HomeNames.Length)
            {
                Rect card = DrawHomePainting(active,unlocked,topY,availHeight);
                if (ClickButton(card))
                {
                    galleryScene = -1;
                    overlay = Overlay.StoryAlbum;
                }
                return;
            }

            // Fallback multi-piece card if unified card is absent
            float cardSide = Mathf.Round(Mathf.Min(canvasWidth * 0.86f, availHeight));
            float cardYFallback = Mathf.Round(topY + Mathf.Max(0f, (availHeight - cardSide) * 0.25f));
            Rect cardRect = new Rect(
                Mathf.Round((canvasWidth - cardSide) * 0.5f),
                cardYFallback,
                cardSide,
                cardSide);

            // Gold-cornered Green+Cream Square Puzzle Frame
            if (fsHomePuzzleFrame != null)
            {
                GUI.DrawTexture(cardRect, fsHomePuzzleFrame, ScaleMode.StretchToFill, true);
            }
            else
            {
                Fill(new Rect(cardRect.x + 3f, cardRect.y + 8f, cardRect.width - 6f, cardRect.height),
                    new Color(0.10f, 0.18f, 0.08f, 0.24f), 26f);
                if (apkDialogBg != null) DrawNineSliceBox(cardRect, apkDialogBg, 28f);
                else Surface(cardRect, GoldEdge, Cream, 24f);
            }

            // Crisp 5x5 World Album Scenic Mosaic inside card
            float pad = Mathf.Round(cardSide * 0.105f);
            Rect mosaicRect = new Rect(
                Mathf.Round(cardRect.x + pad),
                Mathf.Round(cardRect.y + pad),
                Mathf.Round(cardRect.width - pad * 2f),
                Mathf.Round(cardRect.height - pad * 2f));
            DrawStoryMosaic(mosaicRect, active);

            // World Header: 66% W attached cleanly to top edge of Puzzle Frame (both gold rivets unobstructed, text 100% centered!)
            float headerW = Mathf.Round(canvasWidth * 0.66f);
            float headerH = fsHomeWorldHeader != null
                ? Mathf.Clamp(Mathf.Round(headerW * ((float)fsHomeWorldHeader.height / Mathf.Max(1, fsHomeWorldHeader.width))), 44f, 62f)
                : 42f;
            Rect topPill = new Rect(Mathf.Round(cardRect.center.x - headerW * 0.5f), Mathf.Round(cardRect.y - headerH * 0.48f), headerW, headerH);
            if (fsHomeWorldHeader != null)
                GUI.DrawTexture(topPill, fsHomeWorldHeader, ScaleMode.StretchToFill, true);
            else if (apkBtnOrange != null)
                DrawNineSlicePill(topPill, apkBtnOrange);
            else
                Surface(topPill, Color.white, Terracotta, 20f);
            OutlinedText(topPill, cachedSceneLabel, 19, Color.white, new Color32(142, 48, 12, 235));

            // Progress 6/25 Pill: 28% W at exact native 580:171 aspect ratio, hugging bottom edge of Puzzle Frame!
            float progW = Mathf.Round(canvasWidth * 0.28f);
            float progH = apkBtnPrimary != null
                ? Mathf.Clamp(Mathf.Round(progW * ((float)apkBtnPrimary.height / Mathf.Max(1, apkBtnPrimary.width))), 32f, 40f)
                : 34f;
            Rect botPill = new Rect(Mathf.Round(cardRect.center.x - progW * 0.5f), Mathf.Round(cardRect.yMax - progH * 0.68f), progW, progH);
            if (apkBtnPrimary != null)
                GUI.DrawTexture(botPill, apkBtnPrimary, ScaleMode.StretchToFill, true);
            else
                Surface(botPill, Color.white, Toast, 17f);
            OutlinedText(botPill, cachedSceneCountLabel, 15, Color.white, new Color32(22, 96, 12, 235));

            if (ClickButton(cardRect))
            {
                galleryScene = -1;
                overlay = Overlay.StoryAlbum;
            }
        }

        private static string StoryTitle(int scene)
        {
            return scene + 1 + "  ·  " + StoryTitles[scene % StoryTitles.Length];
        }

        private void DrawStoryMosaic(Rect area, int scene)
        {
            Texture2D worldTex = GetSagaWorldTexture(scene);
            int count = StoryProgress.PiecesInScene(Progress.Count, scene);
            int unlocked = StoryProgress.Unlocked(Progress.Count, Progress.Cleared, scene);
            int gridRows = Mathf.CeilToInt(Mathf.Sqrt(count));
            int piece = 0;
            Rect innerGrid = area;
            if (fsHomePuzzleGridBg != null)
            {
                GUI.DrawTexture(area, fsHomePuzzleGridBg, ScaleMode.StretchToFill, true);
                // Exact pixel-measured bounds of the 5x5 beveled cells inside home_puzzle_grid_bg.png
                innerGrid = new Rect(
                    area.x + area.width * 0.044f,
                    area.y + area.height * 0.018f,
                    area.width * 0.901f,
                    area.height * 0.907f);
            }
            else
            {
                Surface(new Rect(area.x - 6, area.y - 6, area.width + 12, area.height + 12), GoldEdge, Cream, 14);
            }
            for (int row = 0; row < gridRows; row++)
            {
                int inRow = count / gridRows + (row < count % gridRows ? 1 : 0);
                for (int col = 0; col < inRow; col++, piece++)
                {
                    float w = innerGrid.width / inRow;
                    float h = innerGrid.height / gridRows;
                    float inset = fsHomePuzzleGridBg != null ? 3.5f : 2f;
                    var tile = new Rect(innerGrid.x + col * w + inset, innerGrid.y + row * h + inset, w - inset * 2f, h - inset * 2f);
                    bool visible = false;
                    for (int i = 0; i < unlocked && !visible; i++)
                        visible = StoryProgress.PieceAt(scene, count, i) == piece;

                    if (visible && worldTex != null)
                    {
                        var uv = new Rect((float)col / inRow,
                            (float)(gridRows - 1 - row) / gridRows,
                            1f / inRow, 1f / gridRows);
                        GUI.DrawTextureWithTexCoords(tile, worldTex, uv, false);
                    }
                    else if (fsHomePuzzleGridBg == null)
                    {
                        Fill(tile, visible ? Honey : (Color)new Color32(238, 224, 196, 255), 6);
                    }
                }
            }
            // Top rounded-cell 3D overlay mask: rounds all 4 corners of every unlocked piece cleanly inside its 3D beveled cell!
            if (fsHomePuzzleGridOverlay != null)
                GUI.DrawTexture(area, fsHomePuzzleGridOverlay, ScaleMode.StretchToFill, true);
        }
    }
}


