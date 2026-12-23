using System;

namespace SortStreak
{
    internal sealed class IqRound
    {
        internal const int StartScore = 40;
        internal const int Maximum = 180;
        internal const int FirstLevel = 4;
        private const int BaseAward = 60;
        private const int MoveWindow = 5;
        private const float SecondsWindow = 15;

        private readonly int goal;
        private int highWater;
        private int comboPoints;
        private int streak;
        private int move;
        private int lastCupMove;
        private float lastCupTime;

        internal IqRound(int goal) { this.goal = goal; }

        internal int Score
        {
            get { return (int)Math.Min(Maximum, Math.Round(StartScore + BaseAward * (double)highWater / goal + comboPoints)); }
        }

        internal void RecordMove(int previousCups, int cups, float now)
        {
            move++;
            if (cups <= previousCups)
                return;

            highWater = Math.Max(highWater, Math.Min(goal, cups));
            for (int i = previousCups; i < cups; i++)
            {
                bool linked = streak > 0 && (move - lastCupMove <= MoveWindow || now - lastCupTime <= SecondsWindow);
                streak = linked ? streak + 1 : 1;
                comboPoints += Math.Min(24, (streak - 1) * 8);
                lastCupMove = move;
                lastCupTime = now;
            }
        }
    }
}
