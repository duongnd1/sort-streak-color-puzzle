using System.Globalization;

namespace SortStreak
{
    internal static class LevelIntro
    {
        // One-based campaign milestone. Board tuning and skill variants use a separate scale.
        internal static int CampaignTier(int level)
        {
            if (level <= 0 || level % 5 != 0) return 0;
            return level % 10 == 0 ? 2 : 1;
        }

        internal static bool HasHardTag(Mode mode, int index)
        {
            return mode == Mode.Advanced || (mode == Mode.Main && CampaignTier(index + 1) > 0);
        }

        internal static string FormatRate(int wins, int attempts)
        {
            if (attempts < 3 || wins < 0 || wins > attempts)
                return null;
            return (100.0 * wins / attempts).ToString("0.##", CultureInfo.GetCultureInfo("vi-VN")) + "%";
        }
    }
}
