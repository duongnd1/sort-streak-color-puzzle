using System;
using System.Collections.Generic;
using System.Linq;

namespace SortStreak
{
    internal sealed class RankRandom : Random
    {
        ulong state;
        public RankRandom(long seed) : base(0)
        {
            Word();
            state = unchecked(state + (ulong)seed);
            Word();
        }

        uint Word()
        {
            ulong old = state;
            state = unchecked(old * 6364136223846793005UL + (1442695040888963407UL * 2 + 1));
            uint x = (uint)(((old >> 18) ^ old) >> 27);
            int rot = (int)(old >> 59);
            return (x >> rot) | (x << (-rot & 31));
        }

        public override int Next(int min, int max)
        {
            if (min == max) return min;
            if (max < min) throw new ArgumentOutOfRangeException("max");
            uint bound = (uint)(max - min);
            uint threshold = unchecked(0U - bound) % bound;
            uint r;
            do { r = Word(); } while (r < threshold);
            return min + (int)(r % bound);
        }

        public override double NextDouble()
        {
            uint bits = Word();
            if (bits == 0) return 0;
            int power = -32;
            while ((bits & 0x80000000U) == 0) { bits <<= 1; power--; }
            return (float)((Word() | 0x80000001U) * Math.Pow(2, power));
        }

        internal void Shuffle(int[] values)
        {
            for (int i = values.Length - 1; i > 0; i--)
            {
                int j = Next(0, i + 1);
                int temp = values[j];
                values[j] = values[i];
                values[i] = temp;
            }
        }
    }

    internal sealed class RankBot
    {
        static readonly double[] Slopes = {0,2.3,3.55,4.8,6.55,8.3,10.15,12};
        static readonly int[] Weights = {4,8,8,13,11,0,3};
        readonly int seed, startLevel, first;
        readonly int[] column = {4,5,6};
        readonly int[] prefix = new int[7];
        internal readonly string Name;
        internal readonly int Avatar;
        internal readonly int OnlineMinutes;
        static readonly int[] OnlineWindows = {0,100,90,75,60,45,41,36};
        internal int BonusBudget { get; set; }
        int initial, delay, phase;
        double slope;
        bool head;
        internal int Seed { get { return seed; } }
        internal bool Expert { get { return head; } }
        internal int NextCost(int completed) { return Target(completed); }

        RankBot(int key, int tier, HashSet<string> used)
        {
            seed = key;
            OnlineMinutes = new RankRandom(key+23063+5381).Next(0,OnlineWindows[tier]+1);
            var rng = new RankRandom(key);
            if (rng.NextDouble() < .2) delay = (int)Math.Round((8 + 20*rng.NextDouble())*3600);
            double u = Math.Max(1e-5, rng.NextDouble());
            double normal = Math.Cos(2*Math.PI*rng.NextDouble()) * Math.Sqrt(-2*Math.Log(u));
            slope = Slopes[tier] * Math.Max(.1, 1 + .18*normal);
            Avatar = rng.Next(1,13);
            string[] pool = RankCatalog.Names[tier-1];
            int pick = rng.Next(0,pool.Length);
            while (!used.Add(pool[pick])) pick = (pick+1)%pool.Length;
            Name = pool[pick];
            var start = new RankRandom(key+262147);
            startLevel = start.Next(1,RankCatalog.Targets.Length+1);
            first = start.Next(9,13);
            new RankRandom(key+65537+786433).Shuffle(column);
        }

        internal static RankBot[] Generate(string id, int tier)
        {
            int key = int.Parse(new string(id.Where(char.IsDigit).ToArray())) + tier*7919;
            var used = new HashSet<string>();
            var bots = new RankBot[RankRules.BotCount];
            for (int i=0; i<bots.Length; i++) bots[i] = new RankBot(key+i*104729,tier,used);
            var order = Enumerable.Range(0,bots.Length).ToArray();
            var rng = new RankRandom(key+524287);
            rng.Shuffle(order);
            int slot = 0;
            for (int levels=0; levels<=Weights.Length; levels++)
            for (int j=0; j<(levels==0 ? 2 : Weights[levels-1]); j++)
            {
                var bot = bots[order[slot++]];
                for (int n=0; n<levels; n++) bot.initial += bot.Target(n);
                bot.initial += rng.Next(0,bot.Target(levels));
            }
            rng = new RankRandom(key+524287);
            int leaders = rng.Next(4,7);
            Array.Sort(order);
            rng.Shuffle(order);
            foreach (int i in order.OrderByDescending(x => bots[x].Score(0,false)))
                bots[i].Configure(leaders-- > 0,tier);
            return bots;
        }

        void Configure(bool contender, int tier)
        {
            head = contender;
            var rng = new RankRandom(seed+131071);
            if (head)
            {
                slope = Slopes[tier]*(.985+.03*rng.NextDouble());
                delay = 0;
            }
            slope = Math.Round(slope,6);
            int[] weights = head ? new[]{90,94,98,102,106,110} : new[]{45,65,85,115,135,155};
            rng.Shuffle(weights);
            for (int i=0;i<6;i++) prefix[i+1] = prefix[i]+weights[i];
            phase = rng.Next(0,86400);
        }

        double Integral(double hours)
        {
            double days = Math.Floor(hours/24);
            double rest = hours - days*24;
            int block = Math.Min(5,(int)(rest/4));
            return days*24 + prefix[block]*.04 + (rest-4*block)*(prefix[block+1]-prefix[block])*.01;
        }

        double Active(int seconds)
        {
            return Integral((seconds+phase)/3600.0) - Integral(phase/3600.0);
        }

        int duration, early, delaySeconds, final, opening;
        RankSeason.Schedule schedule;

        internal static void ConfigureUpdate(RankBot[] bots, int seconds, RankSeason.Schedule[] schedules)
        {
            var rng=new RankRandom(bots[0].seed+93871);
            int[] order=Enumerable.Range(0,bots.Length).ToArray();
            rng.Shuffle(order);
            int zeros=rng.Next(3,6), low=zeros+rng.Next(3,9);
            for (int slot=0;slot<order.Length;slot++)
            {
                int i=order[slot];
                var b=bots[i];
                int oldFinal=b.Budget(48*3600);
                b.opening=rng.Next(16,21);
                if (slot<low) b.opening=rng.Next(4,7);
                else if (slot<low+20) b.opening=rng.Next(10,13);
                b.initial=slot<zeros ? 0 : b.opening;
                b.duration=seconds;
                int early=rng.Next(55,67);
                if (slot<low) early=rng.Next(16,27);
                else if (slot<low+20) early=rng.Next(25,34);
                if (slot>=bots.Length-3) early=rng.Next(75,86);
                b.early=Math.Min(early,oldFinal);
                b.final=Math.Max(oldFinal,b.initial);
                b.delaySeconds=rng.Next(0,61);
                b.schedule=schedules[i] ?? (schedules[i]=new RankSeason.Schedule());
                b.schedule.floor=Math.Max(b.schedule.floor,b.initial);
            }
        }

        int Target(int completed)
        {
            if (opening==0) return OriginalTarget(completed);
            if (completed==0) return opening;
            int level=0, sum=0;
            do { sum+=OriginalTarget(level++); } while (sum<opening);
            if (sum==opening) return OriginalTarget(level+completed-1);
            return completed==1 ? sum-opening : OriginalTarget(level+completed-2);
        }

        int OriginalTarget(int completed)
        {
            if (completed==0) return first;
            int index = startLevel+completed-1;
            if (index<RankCatalog.Targets.Length) return RankCatalog.Targets[index];
            index -= RankCatalog.Targets.Length;
            int[] block = {10,11,12,13,14,15,16};
            new RankRandom((seed+65537+index/7*104729)&int.MaxValue).Shuffle(block);
            return block[index%7];
        }

        int Budget(int seconds)
        {
            if (duration>0)
            {
                int t=Math.Min(duration,Math.Max(0,seconds));
                int budget=t<900
                    ? initial+(int)((early-initial)*Math.Pow(Math.Max(0,t-delaySeconds)/(900.0-delaySeconds),.65))
                    : early+(int)((double)(final-early)*(t-900)/(duration-900));
                budget=Math.Max(budget,schedule.floor);
                if (t>=schedule.ready) budget=Math.Max(budget,schedule.pending);
                return Math.Min(final,budget);
            }
            double hours = Active(seconds)-Active(Math.Min(seconds,delay));
            if (head) hours += 1.5*Active(Math.Min(seconds,43200));
            return initial+BonusBudget+(int)(slope*hours);
        }

        internal void PlanGrowth(int seconds,int score,int delta,bool byColumn,RankRandom rng)
        {
            if (schedule.pending>0) return;
            int remainder;
            int levels=Progress(seconds,out remainder);
            int current=Score(seconds,byColumn);
            int cost=Target(levels);
            int next=current+(byColumn ? column[levels%3] : cost);
            int required=Budget(seconds)-remainder+cost;
            if (current>=score || score-current>delta || next>=score+delta || required>final) return;
            schedule.pending=required;
            schedule.ready=seconds+rng.Next(30,91);
        }

        internal int Progress(int seconds, out int remainder)
        {
            remainder = Budget(seconds);
            int completed = 0;
            for (;;)
            {
                int cost = Target(completed);
                if (cost>remainder) return completed;
                remainder -= cost;
                completed++;
            }
        }

        internal void CompleteLevels(int seconds, int levels)
        {
            if (levels<=0) return;
            int remainder;
            int current = Progress(seconds,out remainder);
            BonusBudget -= remainder;
            for (int i=0;i<levels;i++) BonusBudget += Target(current+i);
        }

        internal int Score(int seconds, bool columnCount)
        {
            int remainder;
            int completed = Progress(seconds,out remainder);
            if (!columnCount) return Budget(seconds)-remainder;
            int reward = completed/3*15;
            for (int i=0;i<completed%3;i++) reward+=column[i];
            return reward;
        }
    }
}
