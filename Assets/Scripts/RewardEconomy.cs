using System;
using System.Globalization;

namespace SortStreak
{
    public sealed class RewardEconomy
    {
        public const int RopePrice = 1200, InitialVouchers = 1, RopeUnlockLevel = 5;
        public const string FillStock="SortStreak.Inventory.FillPot",FillGranted="SortStreak.Inventory.FillGranted";
        public const int FillPrice=800;
        public int Fills => Math.Max(0,read(FillStock));
        public bool ChargeFill() => Charge(FillStock,Fills,FillPrice);
        public const int HintPrice = 400, InitialHints = 2, HintUnlockLevel = 3;
        public const int UndoPrice = 400, InitialUndos = 2, UndoUnlockLevel = 2;
        public const string HintStock = "SortStreak.Inventory.Hint";
        public const int WorldBonus = 100, ChapterBonus = 30;
        public const string Wallet = "SortStreak.RewardCoins";
        const string LastClaim = "SortStreak.Daily.Last", Days = "SortStreak.Daily.Count";
        internal const string Tickets = "SortStreak.Inventory.Ribbon", UndoStock="SortStreak.Inventory.Undo";
        internal static int InitialStock(string key) => key == UndoStock ? InitialUndos :
            key == HintStock ? InitialHints : key == Tickets ? InitialVouchers : 0;
        static readonly int[] DailyCoins = {20,30,40,50,0,80,150};
        readonly Func<string,int> read;
        readonly Action<string,int> write;
        readonly Action save;

        public RewardEconomy(Func<string,int> read, Action<string,int> write, Action save)
        {
            this.read = read;
            this.write = write;
            this.save = save;
        }

        public int Balance => read(Wallet);
        public int Hints => Math.Max(0,read(HintStock));
        public int Undos => Math.Max(0,read(UndoStock));

        // Call only after a legal hint was found. A failed search is always free.
        public bool ChargeHint() => Charge(HintStock,Hints,HintPrice);
        public bool ChargeUndo() => Charge(UndoStock,Undos,UndoPrice);
        bool Charge(string stock,int count,int price)
        {
            if (count>0) write(stock,count-1);
            else
            {
                int balance = Balance;
                if (balance<price) return false;
                write(Wallet,balance-price);
            }
            save();
            return true;
        }
        public int Vouchers => read(Tickets);
        public int Day => read(Days) % 7;
        public static int Prize(int index) => DailyCoins[index];
        internal static string RibbonKey(int id) => "SortStreak.Ribbon.Level." + id;
        public int Purchased(int id) => Math.Max(0,read(RibbonKey(id)));

        public bool CanClaim(DateTime date)
        {
            return read(LastClaim) < date.Date.Ticks / TimeSpan.TicksPerDay &&
                read("SortStreak.CheckIn." + date.ToString("yyyyMMdd",CultureInfo.InvariantCulture)) == 0;
        }

        public bool Claim(DateTime date)
        {
            if (!CanClaim(date)) return false;
            int amount = Prize(Day);
            if (amount == 0) write(Tickets,Vouchers + 1);
            else write(Wallet,Balance + amount);
            write(LastClaim,(int)(date.Date.Ticks / TimeSpan.TicksPerDay));
            write(Days,read(Days) + 1);
            write("SortStreak.CheckIn." + date.ToString("yyyyMMdd",CultureInfo.InvariantCulture),1);
            save();
            return true;
        }

        // Recheck the displayed offer at confirmation. No payment on cancellation or failed grant.
        public bool Purchase(int id, int expected, bool voucher, Func<bool> grant)
        {
            if (id <= 0 || expected != 0 || Purchased(id) != 0 || (voucher && Vouchers < 1) ||
                (!voucher && Balance < RopePrice) || !grant()) return false;
            if (voucher) write(Tickets,Vouchers - 1);
            else write(Wallet,Balance - RopePrice);
            SaveLevelRope(id);
            return true;
        }

        // The lesson uses the level's one extra slot, never the player's inventory.
        internal bool GrantTutorialRope(int id, Func<bool> grant)
        {
            if (id != RopeUnlockLevel || Purchased(id) != 0 || !grant()) return false;
            SaveLevelRope(id);
            return true;
        }

        private void SaveLevelRope(int id)
        {
            write(RibbonKey(id),1);
            save();
        }

        internal static string SceneGiftKey(int scene) => "SortStreak.SceneGift.Pending." + scene;

        public int Finish(int id, int clearedBefore, out bool chapter, out bool world, int cups=1, bool doubled=false,
            bool deferSceneGift=false)
        {
            chapter = world = false;
            string key = CampaignProgress.ClearKey(id);
            int reward = 0;
            if (read(key) == 0)
            {
                write(key,1);
                reward = checked(Math.Max(1,cups)*10*(doubled ? 2 : 1));
                int first = (id - 1) / CampaignCatalog.ChapterSize * CampaignCatalog.ChapterSize + 1;
                chapter = true;
                for (int i = first; i < first + CampaignCatalog.ChapterSize; ++i)
                    if (read(CampaignProgress.ClearKey(i)) == 0) chapter = false;
                world = (clearedBefore + 1) % StoryProgress.PiecesPerScene == 0;
                if (chapter) reward += ChapterBonus;
                if (world && deferSceneGift)
                {
                    // Record eligibility with the first clear. Older saves already received their gold.
                    write(SceneGiftKey(clearedBefore / StoryProgress.PiecesPerScene), 1);
                    world = false;
                }
                if (world) reward += WorldBonus;
                write(Wallet,Balance + reward);
            }
            if (Purchased(id) > 0) write(RibbonKey(id),0);
            save();
            return reward;
        }
    }
}
