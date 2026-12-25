using System;

namespace SortStreak
{
    public static class StoryProgress
    {
        public const int PiecesPerScene = 25;
        internal const string ShownPiecesKey = "SortStreak.Scene.ShownPieces";

        public static int SceneCount(int levels)
        {
            return (levels + PiecesPerScene - 1) / PiecesPerScene;
        }

        public static int CurrentScene(int levels, int cleared)
        {
            return Math.Min(SceneCount(levels) - 1, cleared / PiecesPerScene);
        }

        public static int PiecesInScene(int levels, int scene)
        {
            return Math.Min(PiecesPerScene, levels - scene * PiecesPerScene);
        }

        public static int Unlocked(int levels, int cleared, int scene)
        {
            return Math.Max(0, Math.Min(PiecesInScene(levels, scene), cleared - scene * PiecesPerScene));
        }

        public static int PieceAt(int scene, int count, int unlockIndex)
        {
            // 7 and 13 are prime, so a coprime step visits every tile once.
            int step = count % 7 == 0 ? 13 : 7;
            return (unlockIndex * step + 3 + scene * 11) % count;
        }
    }
}
