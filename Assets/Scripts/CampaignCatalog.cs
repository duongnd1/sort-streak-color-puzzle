using System;
using System.Collections.Generic;
using static SortStreak.GameScreen;

namespace SortStreak
{
    public static class CampaignCatalog
    {
        public const int ChapterSize = 10;
        public static bool Valid(MainExpansionBank bank)
        {
            if (bank == null || bank.schemaVersion != 1 || bank.levels == null ||
                bank.levels.Length == 0 || bank.levels.Length % ChapterSize != 0) return false;
            for (int i = 0; i < bank.levels.Length; i++)
            {
                var l = bank.levels[i];
                if (l == null || l.id != i + 1 || l.chapter != i / ChapterSize + 1 ||
                    l.numberInChapter != i % ChapterSize + 1 || l.board == null ||
                    l.board.Ropes == null || l.board.Ropes.Length == 0) return false;
            }
            return true;
        }

        // Rank only visible features. Never score the resulting board or inspect a hidden color.
        public static bool VisibleHint(VerifiedBoard board, out Board.SegmentMove hint)
        {
            hint = default(Board.SegmentMove);
            int best = -1;
            foreach (var move in board.MovesAvailable())
            {
                var source = board.Get(move.Source);
                var target = board.Get(move.Destination);
                int cut = move.StartIndex;
                if (target.Count > 0 && target.IsCovered(target.Count - 1)) continue;
                bool hidden = false;
                for (int k = cut; k < source.Count; k++) hidden |= source.IsCovered(k);
                if (hidden) continue;
                int score = target.Count > 0 ? 2 : 0;
                if (cut > 0 && source.IsCovered(cut - 1)) score += 8;
                if (target.Count > 0 && target.IsIceCube(target.Count - 1)) score += 4;
                if (source.At(cut) == target.Target) score++;
                if (score <= best) continue;
                best = score;
                hint = move;
            }
            return best >= 0;
        }

        // Used by both the editor audit and the live hint cache.
        public static string Replay(VerifiedLevel level, Dictionary<string, Board.SegmentMove> steps)
        {
            steps.Clear();
            if (level.guide == null || level.guide.Length == 0) return "Missing";
            var board = VerifiedBoard.FromSnapshot(level.board);
            for (int i = 0; i < level.guide.Length; ++i)
            {
                var g = level.guide[i];
                string at = " step " + (i + 1);
                if (board.Won) return "Extra" + at;
                if (g == null || g.source < 0 || g.source >= board.Count || g.destination < 0 ||
                    g.destination >= board.Count || board.Get(g.source) == null) return "Invalid" + at;
                if (g.size > 0 && board.Get(g.source).Count - g.cut != g.size) return "Size" + at;
                string key = board.StateKey();
                if (steps.ContainsKey(key)) return "Loop" + at;
                if (board.Inspect(g.Move) != VerifiedMoveStatus.Applied ||
                    board.Execute(g.Move) != VerifiedMoveStatus.Applied)
                    return "Rejected" + at + " " + g.source + "/" + g.cut + "/" + g.destination;
                steps.Add(key, g.Move);
            }
            return board.Won ? "PASS" : "Incomplete";
        }
    }
}
