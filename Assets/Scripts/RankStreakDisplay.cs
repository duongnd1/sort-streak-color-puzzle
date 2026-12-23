using System;
using System.Collections.Generic;

namespace SortStreak
{
    // Display streaks depend on completed levels, independent of the rank point multiplier.
    [Serializable]
    internal sealed class RankStreakDisplay
    {
        [Serializable]
        public sealed class Entry
        {
            public int initial, origin, capBase, capOrigin;
            public bool originFailed;
            internal int Cap(int level,int target)
            {
                return Math.Min(target,capBase+Math.Max(0,level-capOrigin));
            }
        }

        public Entry[] entries;
        public int record, targetCap;

        static int Failure(int seed,int block)
        {
            uint x=RankLikes.Mix(0x07f07c65,(uint)seed);
            uint vectorHash=RankLikes.FinalizeHash(RankLikes.Mix(x,(uint)(block+83171)));
            return block*8+(int)(vectorHash%8);
        }

        static bool Failed(RankBot bot,int completed,int remaining)
        {
            return Failure(bot.Seed,completed/8)==completed && remaining*2>=bot.NextCost(completed);
        }

        static int LastFailure(int seed,int completed)
        {
            if (completed<=0) return -1;
            int block=(completed-1)/8;
            int failure=Failure(seed,block);
            if (failure<completed) return failure;
            return block==0 ? -1 : Failure(seed,block-1);
        }

        static int Ceil(int basis,int tenths) { return (basis*tenths+9)/10; }

        internal bool Prepare(RankBot[] bots,int seconds,int current,int best)
        {
            int nextRecord=Math.Max(current,best);
            int cap=nextRecord+(current>0 ? 5 : 0);
            if (entries!=null && entries.Length==bots.Length)
            {
                if (nextRecord<=record) return false;
                record=nextRecord;
                if (cap<=targetCap) return true;
                for (int i=0;i<bots.Length;i++)
                {
                    if (!bots[i].Expert) continue;
                    int remainder;
                    int level=bots[i].Progress(seconds,out remainder);
                    entries[i].capBase=entries[i].Cap(level,targetCap);
                    entries[i].capOrigin=level;
                }
                targetCap=cap;
                return true;
            }
            record=nextRecord;
            targetCap=cap;
            entries=new Entry[bots.Length];
            var rng=new RankRandom(bots[0].Seed+729137);
            int basis=Math.Max(current,10);
            var nearby=new List<int[]>();
            for (int i=0;i<bots.Length;i++)
            {
                int low,high;
                if (bots[i].Expert)
                {
                    high=Math.Min(Ceil(basis,11),cap);
                    low=Math.Min(Ceil(basis,7),high);
                }
                else if (rng.Next(0,3)==0)
                {
                    low=Ceil(basis,3);
                    high=Ceil(basis,8);
                }
                else { low=0; high=Ceil(basis,5); }
                int remaining;
                int completed=bots[i].Progress(seconds,out remaining);
                entries[i]=new Entry {initial=rng.Next(low,high+1),origin=completed,
                    originFailed=Failed(bots[i],completed,remaining),capBase=cap,capOrigin=completed};
                low=Math.Max(low,Math.Max(1,current-2));
                high=Math.Min(high,current+2);
                if (low<=high) nearby.Add(new[]{i,low,high});
            }
            int count=Math.Min(nearby.Count,rng.Next(2,4));
            for(int i=0;i<count;i++)
            {
                int slot=rng.Next(0,nearby.Count);
                int[] choice=nearby[slot];
                nearby.RemoveAt(slot);
                entries[choice[0]].initial=rng.Next(choice[1],choice[2]+1);
            }
            return true;
        }

        internal int Read(RankBot bot,int index,int seconds)
        {
            Entry entry=entries[index];
            int remainder;
            int level=bot.Progress(seconds,out remainder);
            int streak=entry.initial;
            if (level>=entry.origin)
            {
                int failure=Failed(bot,level,remainder) ? level : LastFailure(bot.Seed,level);
                if (failure<entry.origin || (failure==entry.origin && entry.originFailed))
                    streak+=level-entry.origin;
                else streak=level-failure;
            }
            return bot.Expert ? Math.Min(streak,entry.Cap(level,targetCap)) : streak;
        }
    }
}
