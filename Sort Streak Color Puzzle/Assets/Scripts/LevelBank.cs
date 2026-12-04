using System;
using System.Collections.Generic;
using System.Globalization;

namespace SortStreak
{
    internal sealed class LevelBank
    {
        private readonly Level[][] groups;

        private LevelBank(Level[][] groups)
        {
            this.groups = groups;
        }

        internal Level[] Get(Mode mode)
        {
            return groups[(int)(mode == Mode.Timed ? Mode.Advanced : mode)];
        }

        internal static LevelBank Parse(string text)
        {
            int[] expected = { 386, 426, 358, 92 };
            var lists = Array.ConvertAll(expected, count => new List<Level>(count));
            foreach (string line in text.Split('\n'))
            {
                string row = line.Trim();
                if (row.Length == 0 || row[0] == '#')
                    continue;

                string[] fields = row.Split('|');
                Mode mode;
                if (fields.Length != 6 || !Enum.TryParse(fields[0], out mode) ||
                    (int)mode < 0 || (int)mode >= lists.Length)
                    throw new FormatException("Invalid level bank row: " + row);

                int goal = ParseInt(fields[2]);
                Column[] start = ParseColumns(fields[3]);
                Column[] incoming = ParseColumns(fields[4]);
                if (goal < 1 || start.Length < 2)
                    throw new FormatException("Invalid goal or starting columns: " + fields[1]);
                var level = new Level(fields[1], goal, start, incoming);
                level.VerifiedMoves = Array.ConvertAll(fields[5].Split(','), move =>
                {
                    string[] pair = move.Split('>');
                    if (pair.Length != 2)
                        throw new FormatException("Invalid verified move: " + move);
                    int from = ParseInt(pair[0]);
                    int to = ParseInt(pair[1]);
                    if (from < 0 || from >= start.Length || to < 0 || to >= start.Length || from == to)
                        throw new FormatException("Out of range verified move: " + move);
                    return new KeyValuePair<int, int>(from, to);
                });
                lists[(int)mode].Add(level);
            }

            for (int i = 0; i < expected.Length; i++)
                if (lists[i].Count != expected[i])
                    throw new FormatException((Mode)i + " level count: " + lists[i].Count + ", expected " + expected[i]);

            return new LevelBank(Array.ConvertAll(lists, list => list.ToArray()));
        }

        private static Column[] ParseColumns(string data)
        {
            if (data.Length == 0)
                return new Column[0];

            return Array.ConvertAll(data.Split(';'), column =>
            {
                string[] parts = column.Split(':');
                if (parts.Length != 3)
                    throw new FormatException("Invalid level column: " + column);
                int target = ParseInt(parts[0]);
                int capacity = ParseInt(parts[1]);
                if (target < -1 || target > 3 || capacity < 1)
                    throw new FormatException("Invalid target or capacity: " + column);

                var pieces = new int[parts[2].Length];
                for (int i = 0; i < pieces.Length; i++)
                {
                    pieces[i] = parts[2][i] - '0';
                    if (pieces[i] < 0 || pieces[i] > 3)
                        throw new FormatException("Invalid piece color: " + column);
                }
                return new Column(target, capacity, pieces);
            });
        }

        private static int ParseInt(string value)
        {
            return int.Parse(value, CultureInfo.InvariantCulture);
        }
    }
}
