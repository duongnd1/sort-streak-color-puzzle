using System;

namespace SortStreak
{
    internal sealed class RewardedSpin
    {
        private int sequence;
        internal bool Waiting { get; private set; }
        internal int OfferedCoins { get; private set; }
        internal bool Claimed { get; private set; }

        internal RewardedSpin(int roll)
        {
            OfferedCoins = PrizeForRoll(roll);
        }

        internal bool TryBegin(out int ticket)
        {
            ticket = 0;
            if (Waiting || Claimed) return false;
            Waiting = true;
            ticket = ++sequence;
            return true;
        }

        internal bool Complete(int ticket, bool earned)
        {
            if (!Waiting || ticket != sequence)
                return false;

            Claimed = earned;
            Waiting = false;
            return true;
        }

        internal static int PrizeForRoll(int roll)
        {
            if (roll < 0 || roll >= 100) throw new ArgumentOutOfRangeException("roll");
            return roll < 15 ? 5 : roll < 40 ? 10 : 25;
        }
    }
}
