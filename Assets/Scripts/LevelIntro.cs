using System.Globalization;

namespace SortStreak
{
    internal static class LevelIntro
    {
        internal static bool HasHardTag(Mode mode, int index)
        {
            return mode == Mode.Advanced || (mode == Mode.Main && (index + 1) % 5 == 0);
        }

        internal static string FormatRate(int wins, int attempts)
        {
            if (attempts < 3 || wins < 0 || wins > attempts)
                return null;
            return (100.0 * wins / attempts).ToString("0.##", CultureInfo.GetCultureInfo("vi-VN")) + "%";
        }
    }
}
