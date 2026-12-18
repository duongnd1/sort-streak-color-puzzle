using System;

namespace SortStreak
{
    // IDs are one-based. NextIndex == Count is the completed sentinel.
    public sealed class CampaignProgress
    {
        readonly bool[] cleared;
        public int Count { get { return cleared.Length; } }
        public int Cleared { get; private set; }
        public int NextIndex { get; private set; }
        public bool Complete { get { return Count > 0 && NextIndex == Count; } }
        public static string ClearKey(int id) { return "SortStreak.MainExpansion.Clear." + id; }

        public CampaignProgress(int count, Func<string, int> read)
        {
            cleared = new bool[count];
            NextIndex = count;
            for (int i = 0; i < count; ++i)
            {
                cleared[i] = read(ClearKey(i + 1)) != 0;
                if (cleared[i]) Cleared++;
                else if (NextIndex == count) NextIndex = i;
            }
        }

        public bool IsCleared(int id)
        {
            return id > 0 && id <= Count && cleared[id - 1];
        }

        public static bool AwardFirstClear(string key, string wallet, Func<string, int> read,
            Action<string, int> write, Action save)
        {
            if (read(key) != 0) return false;
            int balance = read(wallet);
            write(key, 1);
            write(wallet, balance + 10);
            save();
            return true;
        }
    }
}
