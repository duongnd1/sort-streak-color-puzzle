using System;
using System.Collections.Generic;
using System.Globalization;

namespace SortStreak
{
    internal struct RoundRanks
    {
        internal int Samples;
        internal int Time;
        internal int Moves;
        internal int Streak;
    }

    internal static class RoundRanking
    {
        internal const int HistoryLimit = 50;

        internal static string Record(string stored, int seconds, int moves, int streak, out RoundRanks ranks)
        {
            var rows = new List<string>();
            ranks = new RoundRanks { Samples = 1, Time = 1, Moves = 1, Streak = 1 };

            foreach (string row in stored.Split(';'))
            {
                string[] fields = row.Split(',');
                int pastSeconds, pastMoves, pastStreak;
                if (fields.Length != 3 || !TryRead(fields[0], out pastSeconds) ||
                    !TryRead(fields[1], out pastMoves) || !TryRead(fields[2], out pastStreak))
                    continue;

                if (pastSeconds < seconds) ranks.Time++;
                if (pastMoves < moves) ranks.Moves++;
                if (pastStreak > streak) ranks.Streak++;
                ranks.Samples++;
                rows.Add(row);
                if (rows.Count == HistoryLimit - 1)
                    break;
            }

            rows.Insert(0, string.Format(CultureInfo.InvariantCulture, "{0},{1},{2}", seconds, moves, streak));
            return string.Join(";", rows);
        }

        private static bool TryRead(string field, out int value)
        {
            return int.TryParse(field, NumberStyles.None, CultureInfo.InvariantCulture, out value);
        }
    }
}
