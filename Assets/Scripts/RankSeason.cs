using System;
using System.Globalization;
using System.Linq;

namespace SortStreak
{
    [Serializable]
    internal sealed class RankSeason
    {
        internal const string ParrotIcon = "parrot";
        internal enum Timing { Local48, Update24, Update48 }
        internal enum Collect { Original, Replace, ColumnCount }

        public string id, lastRound;
        public long start, end, botStart, watermark;
        public int tier, score, wins, multiplier = 1, cycle = -1, item = -1;
        public bool pending, guided, matched, claimed;
        public Collect collect;
        public int[] streakScores;
        public int finalPosition;
        public RankLikes likes = new RankLikes();
        public RankStreakDisplay streakDisplay = new RankStreakDisplay();
        public string country="";
        public string[] profileCodes=new string[0], profileNames=new string[0];
        public int scoredRounds, waveStart;
        public Timing timing;
        public int[] bonusBudget = new int[RankRules.BotCount];
        public int[] lastGrowth = new int[RankRules.BotCount];
        [Serializable]
        internal sealed class Pursuer
        {
            public int index, startLevel, observed, first, target;
        }
        public Pursuer[] wave = new Pursuer[0];
        [Serializable]
        internal sealed class Schedule
        {
            public int floor, pending, ready;
        }
        public Schedule[] schedules;
        public int nextCompetition, competitionStart, stalled, lastFinish;
        public int[] competitors = new int[0];
        public string preparedRound;

        const long Hour = 3600000;

        internal static RankSeason Create(DateTimeOffset local, Timing timing, RankSeason previous)
        {
            long now = local.ToUnixTimeMilliseconds();
            if (previous != null && (!previous.claimed || previous.pending || now < previous.end))
                return previous;
            long start = timing == Timing.Local48
                ? new DateTimeOffset(local.Date, local.Offset).ToUnixTimeMilliseconds() : now;
            return new RankSeason {
                id = "local_" + local.ToString("yyyyMMdd", CultureInfo.InvariantCulture),
                start = start, botStart = timing == Timing.Local48 ? 0 : start, watermark = now,
                timing = timing,
                end = start + (timing == Timing.Update24 ? 24 : 48) * Hour,
                pending = timing != Timing.Local48,
                tier = previous == null ? 1 : previous.Reward().nextTier,
                cycle = previous == null ? -1 : previous.cycle
            };
        }

        internal static long NextMidnight(DateTimeOffset local)
        {
            var tomorrow = local.Date.AddDays(1);
            return new DateTimeOffset(tomorrow, TimeZoneInfo.Local.GetUtcOffset(tomorrow)).ToUnixTimeMilliseconds();
        }

        internal static RankSeason CreateDaily(DateTimeOffset local, RankSeason previous)
        {
            var daily = Create(local, Timing.Local48, previous);
            if (daily == previous) return daily;
            daily.end = NextMidnight(local);
            daily.cycle = -1; // Begin selects the parrot every day.
            return daily;
        }

        internal bool ClockValid(long now)
        {
            if (now < watermark - 300000) return false;
            watermark = Math.Max(now, watermark);
            return true;
        }

        internal bool Begin(long now, Collect mode, bool match)
        {
            if (guided || claimed || !ClockValid(now) || (!pending && now >= end)) return false;
            if (pending)
            {
                end = now + (end - start);
                start = botStart = now;
                pending = false;
            }
            if (match)
            {
                start = now;
                end = now + 72 * Hour;
                matched = true;
            }
            collect = mode;
            if (mode != Collect.Original) item = cycle = (cycle + 1) % 5;
            guided = true;
            return true;
        }

        internal int BotSeconds(long now)
        {
            return pending || botStart<=0 ? 0 : (int)(Math.Max(0L, Math.Min(now, end) - botStart) / 1000);
        }

        internal bool Active(long now)
        {
            return ClockValid(now) && guided && !pending && !claimed && now < end;
        }

        internal int BasePoints(int groups, int eligibleCapacity)
        {
            return collect == Collect.ColumnCount && item >= 0 && eligibleCapacity > 0
                ? eligibleCapacity : groups;
        }

        internal int Win(long now, string season, string round, int points,
            RankRules.BreakMode mode, int[] botScores, Random rng)
        {
            if (season != id || string.IsNullOrEmpty(round) || round == lastRound ||
                points <= 0 || !Active(now)) return 0;
            wins++;
            scoredRounds++;
            if (botStart==0 && mode==RankRules.BreakMode.Disabled) botStart=now;
            multiplier = RankRules.Multiplier(multiplier, wins, mode);
            int award = points * multiplier;
            if (mode != RankRules.BreakMode.Disabled)
            {
                if (streakScores == null || streakScores.Length != botScores.Length) streakScores = (int[])botScores.Clone();
                RankRules.AdvanceStreakBots(RankRules.Order(score, streakScores), streakScores, award, rng);
            }
            lastRound = round;
            score += award;
            return award;
        }

        internal void RestoreBots(RankBot[] bots)
        {
            if (bonusBudget == null || bonusBudget.Length != bots.Length) bonusBudget = new int[bots.Length];
            if (lastGrowth == null || lastGrowth.Length != bots.Length) lastGrowth = new int[bots.Length];
            if (wave == null) wave = new Pursuer[0];
            for (int i=0;i<bots.Length;i++) bots[i].BonusBudget=bonusBudget[i];
            if (timing!=Timing.Local48)
            {
                if (schedules==null || schedules.Length!=bots.Length) schedules=new Schedule[bots.Length];
                if (competitors==null) competitors=new int[0];
                RankBot.ConfigureUpdate(bots,(timing==Timing.Update24 ? 24 : 48)*3600,schedules);
            }
        }

        internal void Materialize(int seconds,bool finished)
        {
            if (timing==Timing.Local48 || streakScores!=null) return;
            foreach (var plan in schedules)
            {
                if (plan.pending==0) continue;
                if (seconds>=plan.ready) plan.floor=Math.Max(plan.floor,plan.pending);
                else if (!finished) continue;
                plan.pending=plan.ready=0;
            }
        }

        internal void PrepareCompetition(string round,int delta,int seconds,RankBot[] bots,int[] rows,int[] scores)
        {
            if (timing==Timing.Local48 || streakScores!=null || string.IsNullOrEmpty(round) || round==preparedRound) return;
            Materialize(seconds,false);
            preparedRound=round;
            int pos=Array.IndexOf(rows,-1)+1;
            if (scoredRounds<3 || pos<1 || pos>15) return;
            uint seed=5381;
            foreach (char ch in id+":competition:"+scoredRounds) seed=unchecked(seed*33+ch);
            var rng=new RankRandom(seed);
            if (nextCompetition==0)
            {
                competitionStart=scoredRounds;
                nextCompetition=scoredRounds+rng.Next(2,4);
            }
            if (scoredRounds<nextCompetition) return;
            nextCompetition=scoredRounds+rng.Next(2,4);
            if (stalled>0) return;
            if (competitors.Length==0 || scoredRounds-competitionStart>=5)
            {
                competitors=rows.Where(i=>i>=0 && scores[i]<score && score-scores[i]<=delta)
                    .Take(rng.Next(1,3)).ToArray();
                competitionStart=scoredRounds;
            }
            foreach (int i in competitors)
                bots[i].PlanGrowth(seconds,score,delta,collect==Collect.ColumnCount,rng);
        }

        internal void RecordFinish(int before,int after)
        {
            if (timing==Timing.Local48 || streakScores!=null) return;
            stalled=after>=(lastFinish>0 ? lastFinish : before) ? stalled+1 : 0;
            lastFinish=after;
        }

        // Legacy season: choose the nearest bots behind the pre-win score.
        // Natural growth during the two-round window counts toward their target.
        internal void CatchUp(RankBot[] bots,int[] scores,int before,int delta,int seconds,RankRandom rng)
        {
            if (streakScores != null || timing != Timing.Local48 || delta<=0) return;
            if (wave.Length==0)
            {
                int[] rows=RankRules.Order(score,scores);
                if ((before<1 || before>5) && Array.IndexOf(rows,-1)>=5) return;
                int[] candidates=rows.Where(i=>i>=0 && scores[i]<score-delta).ToArray();
                rng.Shuffle(candidates);
                candidates=candidates.OrderByDescending(i=>scores[i]).Take(3).ToArray();
                rng.Shuffle(candidates);
                wave=new Pursuer[Math.Min(candidates.Length,rng.Next(2,4))];
                waveStart=scoredRounds;
                for (int k=0;k<wave.Length;k++)
                {
                    int i=candidates[k], remainder;
                    int level=bots[i].Progress(seconds,out remainder);
                    var member=new Pursuer {index=i,startLevel=level,observed=level,
                        target=rng.NextDouble()<.75 ? 1 : 2, first=rng.Next(0,2)};
                    if (lastGrowth[i]>0 && scoredRounds-lastGrowth[i]>=2) member.first=1;
                    wave[k]=member;
                }
            }
            bool deadline=scoredRounds>waveStart;
            foreach (var member in wave)
            {
                int i=member.index, remainder;
                int level=bots[i].Progress(seconds,out remainder);
                int missing=Math.Max(0,(deadline ? member.target : member.first)-Math.Max(0,level-member.startLevel));
                if (level>member.observed || missing>0) lastGrowth[i]=scoredRounds;
                member.observed=level+missing;
                bots[i].CompleteLevels(seconds,missing);
                bonusBudget[i]=bots[i].BonusBudget;
            }
            if (deadline) wave=new Pursuer[0];
        }

        internal void OnlineStatus(RankBot[] bots,int[] order,int seconds,int[] minutes)
        {
            int me=Array.IndexOf(order,-1);
            int start=Math.Max(0,me-2), end=Math.Min(order.Length-1,me+2);
            bool online=false;
            for (int pos=0;pos<order.Length;pos++)
            {
                int i=order[pos];
                if (i<0) continue;
                int age=bots[i].BonusBudget>0 ? 0 : bots[i].OnlineMinutes;
                if (timing!=Timing.Local48) age=Math.Min(age,seconds/60);
                minutes[i]=age;
                if (pos>=start && pos<=end && age<30) online=true;
            }
            if (!online && end>start)
            {
                int pos=new RankRandom(me+1).Next(start,end);
                minutes[order[pos>=me ? pos+1 : pos]]=0;
            }
        }

        internal bool FreezeResult(long now, int[] finalBotScores)
        {
            if (!ClockValid(now) || pending || claimed || now < end) return false;
            if (finalPosition == 0)
            {
                var order = RankRules.Order(score, streakScores ?? finalBotScores);
                finalPosition = Array.IndexOf(order, -1) + 1;
            }
            return true;
        }

        internal RankRules.Result Reward()
        {
            return RankRules.Settle(finalPosition, tier, RankRules.BotCount + 1);
        }
    }
}
