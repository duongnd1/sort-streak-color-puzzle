using System;

namespace SortStreak
{
    internal static class StoryProgress
    {
        internal const int PiecesPerScene = 25;

        internal static int SceneCount(int levels)
        {
            return (levels + PiecesPerScene - 1) / PiecesPerScene;
        }

        internal static int CurrentScene(int levels, int cleared)
        {
            return Math.Min(SceneCount(levels) - 1, cleared / PiecesPerScene);
        }

        internal static int PiecesInScene(int levels, int scene)
        {
            return Math.Min(PiecesPerScene, levels - scene * PiecesPerScene);
        }

        internal static int Unlocked(int levels, int cleared, int scene)
        {
            return Math.Max(0, Math.Min(PiecesInScene(levels, scene), cleared - scene * PiecesPerScene));
        }

        internal static int PieceAt(int scene, int count, int unlockIndex)
        {
            // 7 and 13 are prime, so a coprime step visits every tile once.
            int step = count % 7 == 0 ? 13 : 7;
            return (unlockIndex * step + 3 + scene * 11) % count;
        }
    }
}
