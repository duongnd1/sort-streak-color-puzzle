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

        private void DrawStoryCard(float height)
        {
            int active = StoryProgress.CurrentScene(flow.MainCount, MainClears);
            Rect frame = new Rect(30, 214, 360, height);
            Surface(frame, GoldEdge, Honey, 24);
            Text(new Rect(50, 220, 320, 39), StoryTitle(active), 22, Ink, true, TextAnchor.MiddleCenter);

            float size = Mathf.Min(280, height - 111);
            DrawStoryMosaic(new Rect((Width - size) / 2, 267, size, size), active);
            int unlocked = StoryProgress.Unlocked(flow.MainCount, MainClears, active);
            int count = StoryProgress.PiecesInScene(flow.MainCount, active);
            Text(new Rect(42, frame.yMax - 44, 336, 36), unlocked + "/" + count + " pieces   ·   View album",
                16, Ink, true, TextAnchor.MiddleCenter);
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


