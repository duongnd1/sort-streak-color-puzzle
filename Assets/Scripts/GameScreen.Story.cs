using UnityEngine;

namespace SortStreak
{
    public sealed partial class GameScreen
    {
        private static readonly string[] StoryTitles = {
            "Snowlight Village", "Lighthouse Cove", "Amber Woods", "Moon Garden",
            "Orchid House", "Rose Pavilion", "Coral Garden", "Lavender Terraces",
            "Bamboo Falls", "Tulip Hill", "Alpine Springs", "Desert Bloom",
            "Sky Island", "Glow Grove", "Vineyard Village", "Glass Palace"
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
                    mainClears = 0;
                    for (int i = 0; i < flow.MainCount; i++)
                        if (IsMainComplete(i))
                            mainClears++;
                }
                return mainClears;
            }
        }

        private Texture2D bakedHexTex;
        private int bakedHexScene = -1;
        private int bakedHexUnlocked = -1;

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
            Object.Destroy(tmp);
            return px;
        }

        private Texture2D GetBakedHexScene(int scene, int unlocked, int count)
        {
            if (bakedHexTex != null && bakedHexScene == scene && bakedHexUnlocked == unlocked)
                return bakedHexTex;

            if (storyAtlasA == null) storyAtlasA = Resources.Load<Texture2D>("Art/StoryScenesA");
            if (storyAtlasB == null) storyAtlasB = Resources.Load<Texture2D>("Art/StoryScenesB");
            Texture2D src = (scene % 2 == 0) ? storyAtlasA : storyAtlasB;
            if (src == null || apkHexMask == null) return null;

            const int w = 256;
            const int h = 236;
            Color32[] maskPx = ReadTexPixels(apkHexMask, w, h);
            Color32[] scenePx = ReadTexPixels(src, w, h);
            var outPx = new Color32[w * h];
            var cream = new Color32(252, 240, 221, 255);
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

        private void DrawStoryCard(float height)
        {
            EnsureApkArt();
            int active = StoryProgress.CurrentScene(flow.MainCount, MainClears);
            int unlocked = StoryProgress.Unlocked(flow.MainCount, MainClears, active);
            int count = StoryProgress.PiecesInScene(flow.MainCount, active);
            Rect frame = new Rect(30, 206, 360, height);

            if (apkHexFrame != null)
            {
                float hexH = Mathf.Min(356, height + 32);
                float hexW = hexH * (1024f / 1120f);
                Rect hexRect = new Rect((Width - hexW) * 0.5f, frame.y - 6, hexW, hexH);
                GUI.DrawTexture(hexRect, apkHexFrame, ScaleMode.ScaleToFit, true);

                float gridW = hexW * 0.875f;
                float gridH = gridW * (856f / 928f);
                Rect gridRect = new Rect(hexRect.center.x - gridW * 0.5f, hexRect.y + hexH * 0.190f, gridW, gridH);

                Texture2D hexScene = GetBakedHexScene(active, unlocked, count);
                if (hexScene != null)
                    GUI.DrawTexture(gridRect, hexScene, ScaleMode.StretchToFill, true);
                if (apkHexGrid != null)
                    GUI.DrawTexture(gridRect, apkHexGrid, ScaleMode.ScaleToFit, true);

                ShadowText(new Rect(hexRect.x, hexRect.y + hexH * 0.068f, hexRect.width, hexH * 0.11f),
                    "Scene " + (active + 1), 22, Color.white);
                ShadowText(new Rect(hexRect.x, hexRect.y + hexH * 0.858f, hexRect.width, hexH * 0.085f),
                    unlocked + "/" + count, 15, Color.white);
            }
            else
            {
                Surface(frame, GoldEdge, Honey, 24);
                Text(new Rect(50, 220, 320, 39), StoryTitle(active), 22, Ink, true, TextAnchor.MiddleCenter);
                float size = Mathf.Min(280, height - 111);
                DrawStoryMosaic(new Rect((Width - size) / 2, 267, size, size), active);
                Text(new Rect(42, frame.yMax - 44, 336, 36), unlocked + "/" + count + " pieces   ·   View album",
                    16, Ink, true, TextAnchor.MiddleCenter);
            }

            if (GUI.Button(frame, GUIContent.none, GUIStyle.none))
            {
                galleryScene = active;
                overlay = Overlay.StoryAlbum;
            }
        }

        private static string StoryTitle(int scene)
        {
            return scene + 1 + "  ·  " + StoryTitles[scene % StoryTitles.Length];
        }

        private void DrawStoryAlbum()
        {
            int count = StoryProgress.SceneCount(flow.MainCount);
            PanelTitle("Scene Album", StoryTitle(galleryScene));
            DrawStoryMosaic(new Rect(91, 250, 238, 238), galleryScene);
            int unlocked = StoryProgress.Unlocked(flow.MainCount, MainClears, galleryScene);
            int pieces = StoryProgress.PiecesInScene(flow.MainCount, galleryScene);
            Text(new Rect(42, 496, 336, 36), unlocked + "/" + pieces + " pieces", 19, Ink, true,
                TextAnchor.MiddleCenter);
            if (Button(new Rect(46, 548, 92, 48), "‹ Prev", galleryScene > 0))
                galleryScene--;
            Text(new Rect(142, 548, 136, 48), (galleryScene + 1) + "/" + count,
                17, Ink, true, TextAnchor.MiddleCenter);
            if (Button(new Rect(282, 548, 92, 48), "Next ›", galleryScene + 1 < count))
                galleryScene++;
            if (Secondary("Close"))
                overlay = Overlay.None;
        }

        private void DrawStoryMosaic(Rect area, int scene)
        {
            if (storyAtlasA == null) storyAtlasA = Resources.Load<Texture2D>("Art/StoryScenesA");
            if (storyAtlasB == null) storyAtlasB = Resources.Load<Texture2D>("Art/StoryScenesB");
            int artIndex = scene % StoryTitles.Length;
            Texture2D atlas = artIndex < 4 ? storyAtlasA : storyAtlasB;
            int columns = artIndex < 4 ? 2 : 4;
            int rows = artIndex < 4 ? 2 : 3;
            if (artIndex >= 4) artIndex -= 4;
            float atlasX = (float)(artIndex % columns) / columns;
            float atlasY = (float)(rows - 1 - artIndex / columns) / rows;

            int count = StoryProgress.PiecesInScene(flow.MainCount, scene);
            int unlocked = StoryProgress.Unlocked(flow.MainCount, MainClears, scene);
            int gridRows = Mathf.CeilToInt(Mathf.Sqrt(count));
            int piece = 0;
            Surface(new Rect(area.x - 5, area.y - 5, area.width + 10, area.height + 10), GoldEdge, Cream, 12);
            for (int row = 0; row < gridRows; row++)
            {
                int inRow = count / gridRows + (row < count % gridRows ? 1 : 0);
                for (int col = 0; col < inRow; col++, piece++)
                {
                    float w = area.width / inRow;
                    float h = area.height / gridRows;
                    var tile = new Rect(area.x + col * w + 1, area.y + row * h + 1, w - 2, h - 2);
                    bool visible = false;
                    for (int i = 0; i < unlocked && !visible; i++)
                        visible = StoryProgress.PieceAt(scene, count, i) == piece;

                    if (visible && atlas != null)
                    {
                        var uv = new Rect(atlasX + (float)col / inRow / columns,
                            atlasY + (float)(gridRows - 1 - row) / gridRows / rows,
                            1f / inRow / columns, 1f / gridRows / rows);
                        GUI.DrawTextureWithTexCoords(tile, atlas, uv, false);
                    }
                    else
                        Fill(tile, visible ? Honey : (Color)new Color32(240, 222, 187, 255), 6);
                }
            }
        }
    }
}


