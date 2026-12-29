using System;

using System.Collections.Generic;

namespace SortStreak
{
    internal sealed class IqRound
    {
        internal const int StartScore = 40;
        internal const int Maximum = 180;
        internal const int FirstLevel = 4;
        internal const int Genius = 140;
        internal static float Fill(int score)
        {
            if (score <= 0) return 0f;
            if (score <= Genius)
            {
                // Small rounded starting cap at 40, first divider at 90.
                if (score <= 90) return 0.04f + (1f / 3f - 0.04f) * Math.Max(0, score - StartScore) / 50f;
                return (1f + (score - 90) / 50f) / 3f;
            }
            return (2f + (Math.Min(Maximum, score) - Genius) / 40f) / 3f;
        }
        internal const string GuaranteeCounter = "SortStreak.Iq.RoundsSinceGuarantee";
        internal static int ComboBonus(int streak) => streak < 2 ? 0 : streak <= 3 ? 3 : 4;

        // Persist scoring independently of the reversible move list.
        [Serializable]
        internal sealed class Progress
        {
            public int goal, highWater, comboPoints, steps, streak, lastCupStep, lastCupMs, elapsedMs, lastMoveMs;
            public bool usedProp;
            public List<string> emptyRopes = new List<string>();
            public List<string> luckyCells = new List<string>();

            internal Progress Copy()
            {
                var copy = (Progress)MemberwiseClone();
                copy.emptyRopes = emptyRopes == null ? new List<string>() : new List<string>(emptyRopes);
                copy.luckyCells = luckyCells == null ? new List<string>() : new List<string>(luckyCells);
                return copy;
            }

            internal void AddCups(int cups, int[] combos)
            {
                // Only pay for new milestones, even when the player replays a move after Undo.
                int fresh = Math.Max(0, cups - highWater);
                highWater += fresh;
                for (int i = Math.Max(0, combos.Length - fresh); i < combos.Length; i++)
                    comboPoints += ComboBonus(combos[i]);
            }

            internal int Score => goal <= 0 ? 0 : Math.Min(Maximum,
                StartScore + BaseAward * highWater / goal + comboPoints +
                (highWater >= 1 ? 10 : 0) + (highWater >= 2 ? 5 : 0) +
                emptyRopes.Count * 10 + luckyCells.Count * 5);
        }
        private const int BaseAward = 60;
        private readonly Progress progress;
        private readonly VerifiedComboTracker tracker;
        internal IqRound(int goal, int rows = 1, int difficulty = 0)
        {
            progress = new Progress { goal = goal };
            tracker = new VerifiedComboTracker(rows, difficulty, 0, 0);
        }

        internal int Score => progress.Score;

        internal void RecordMove(int previousCups, int cups, float now)
        {
            tracker.SyncProgress(progress.steps, previousCups);
            progress.AddCups(cups, tracker.OnMove(++progress.steps, cups, (int)(now * 1000f)));
        }
    }
}
