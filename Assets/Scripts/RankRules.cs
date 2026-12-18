using System;
using System.Collections.Generic;

namespace SortStreak
{
    // The player's index is -1. Bot indices remain stable across leaderboard refreshes.
    internal static class RankRules
    {
        internal const int BotCount = 49;
        static readonly int[,] Coins = {
            {300,200,100}, {500,300,200}, {800,500,300}, {1000,600,400},
            {1200,700,500}, {1500,900,600}, {2000,1200,800}
        };
        static readonly int[] Hints = {5,3,2};

        internal struct Result
        {
            public int position, tier, nextTier, coins, hints;
        }

        internal static int PromoteThrough(int count)
        {
            return Math.Min(Math.Max(1, count), count <= 20 ? 6 : 15);
        }

        internal static int DemoteFrom(int count)
        {
            return Math.Max(PromoteThrough(count) + 1, count - (count <= 20 ? 4 : 10) + 1);
        }

        internal static Result Settle(int position, int tier, int count)
        {
            tier = Math.Max(1, Math.Min(7, tier));
            var result = new Result { position = position, tier = tier, nextTier = tier };
            if (position < 1) return result;
            if (position <= PromoteThrough(count)) result.nextTier = Math.Min(7, tier + 1);
            else if (position >= DemoteFrom(count)) result.nextTier = Math.Max(1, tier - 1);
            if (position <= 3)
            {
                result.coins = Coins[tier - 1, position - 1];
                result.hints = Hints[position - 1];
            }
            return result;
        }

        internal static int[] Order(int score, int[] botScores)
        {
            var order = new int[botScores.Length + 1];
            for (int i = 0; i < order.Length; i++) order[i] = i - 1;
            score = Math.Max(0, score);
            Array.Sort(order, (a, b) => {
                int left = a == -1 ? score : botScores[a];
                int right = b == -1 ? score : botScores[b];
                if (left != right) return right.CompareTo(left);
                if (a == b) return 0;
                if (a == -1) return 1;
                if (b == -1) return -1;
                return a.CompareTo(b);
            });
            return order;
        }

        internal enum BreakMode { Disabled, DecreaseOne, ResetToOne }

        internal static int Multiplier(int previous, int wins, BreakMode mode)
        {
            if (mode == BreakMode.Disabled) return 1;
            previous = Math.Max(1, Math.Min(5, previous));
            if (wins >= 2) return Math.Min(5, previous + 1);
            return mode == BreakMode.DecreaseOne ? Math.Max(1, previous - 1) : 1;
        }

        // rank_streak_rule.gd uses the order immediately before crediting the win.
        internal static void AdvanceStreakBots(int[] order, int[] scores, int award, Random rng)
        {
            int rank = Array.IndexOf(order, -1) + 1;
            if (rank < 1 || rank > 50 || award <= 0) return;
            int first = rank <= 5 ? 1 : rank <= 15 ? rank - 5 : rank <= 30 ? rank - 8 : 31;
            int last = rank <= 5 ? 5 : rank <= 30 ? rank - 1 : 50;
            var pool = new List<int>();
            for (int pos = first; pos <= Math.Min(last, order.Length); pos++)
                if (order[pos - 1] >= 0) pool.Add(order[pos - 1]);
            int picks = rank <= 5 ? pool.Count : rank <= 15 ? rng.Next(2,4)
                : rank <= 30 ? rng.Next(3,5) : rng.Next(7,9);
            picks = Math.Min(picks, pool.Count);
            if (rank > 5)
                for (int i = 0; i < picks; i++)
                {
                    int j = rng.Next(i, pool.Count);
                    int temp = pool[i];
                    pool[i] = pool[j];
                    pool[j] = temp;
                }
            double low = rank <= 5 ? .88 : rank <= 15 ? .8 : .7;
            double high = rank <= 5 ? 1.04 : rank <= 15 ? 1.1 : 1;
            for (int i = 0; i < picks; i++)
                scores[pool[i]] += rank > 30 ? rng.Next(5,11) :
                    Math.Max(1, (int)Math.Round(award * (low + rng.NextDouble() * (high - low)), MidpointRounding.AwayFromZero));
        }
    }
}
