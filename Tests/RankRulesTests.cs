public static class RankRulesTests
{
    static void Check(bool ok, string name)
    {
        if (!ok) throw new System.Exception(name);
    }

    public static void Run()
    {
        CheckLikes();
        CheckBotStreaks();
        for (int t=1;t<=7;t++)
        {
            var roster = SortStreak.RankBot.Generate("local_20261214",t);
            var restored = SortStreak.RankBot.Generate("local_20261214",t);
            var names = new System.Collections.Generic.HashSet<string>();
            int zero=0;
            Check(roster.Length==49,"count");
            for(int b=0;b<49;b++)
            {
                var bot=roster[b];
                Check(names.Add(bot.Name) && bot.Name==restored[b].Name,"identity");
                int prev=bot.Score(0,false), col=bot.Score(0,true);
                if(prev==0) zero++;
                for(int h=1;h<=72;h++)
                {
                    int value=bot.Score(h*3600,false), c=bot.Score(h*3600,true);
                    Check(value>=prev && c>=col && value==restored[b].Score(h*3600,false),"growth");
                    prev=value;
                    col=c;
                }
            }
            Check(zero==2,"initial scores");
        }
        var local = new System.DateTimeOffset(2026,12,14,18,0,0,System.TimeSpan.FromHours(7));
        long now = local.ToUnixTimeMilliseconds();
        CheckBotRules(local,now);
        var today = System.DateTimeOffset.Now;
        var daily = SortStreak.RankSeason.CreateDaily(today,null);
        Check(System.DateTimeOffset.FromUnixTimeMilliseconds(daily.end).LocalDateTime == today.Date.AddDays(1), "daily midnight");
        Check(daily.Begin(today.ToUnixTimeMilliseconds(),SortStreak.RankSeason.Collect.ColumnCount,false) && daily.item==0,"daily reindeer");
        daily.finalPosition=10;
        daily.claimed=true;
        var tomorrow=System.DateTimeOffset.FromUnixTimeMilliseconds(daily.end).ToLocalTime();
        var promoted=SortStreak.RankSeason.CreateDaily(tomorrow,daily);
        Check(promoted.tier==2 && promoted.Begin(daily.end,SortStreak.RankSeason.Collect.ColumnCount,false) && promoted.item==0,"daily promotion");
        var s = SortStreak.RankSeason.Create(local, SortStreak.RankSeason.Timing.Local48, null);
        Check(s.id=="local_20261214" && s.end-now==30*3600000L && !s.Active(now),"local midnight");
        Check(s.Begin(now,SortStreak.RankSeason.Collect.ColumnCount,false) && s.item==0,"start");
        Check(s.BasePoints(8,5)==5 && s.BasePoints(8,0)==8,"capacity");
        Check(!s.Active(now-300001) && s.Active(now-300000),"clock");
        var bots = new int[49];
        var rng = new System.Random(1);
        var mode = SortStreak.RankRules.BreakMode.DecreaseOne;
        Check(s.Win(now,"old","r",5,mode,bots,rng)==0,"stale");
        for(int i=1;i<=6;i++){
            Check(s.Win(now,s.id,"r"+i,5,mode,bots,rng)==5*System.Math.Min(i,5),"streak");
            Check(s.Win(now,s.id,"r"+i,5,mode,bots,rng)==0,"duplicate");
        }
        Check(!s.FreezeResult(s.end-1,bots) && s.FreezeResult(s.end,bots),"deadline");
        Check(s.Win(s.end,s.id,"late",5,mode,bots,rng)==0,"expired");
        local = local.AddDays(2);
        Check(SortStreak.RankSeason.Create(local,SortStreak.RankSeason.Timing.Update24,s)==s,"pending claim");
        s.claimed=true;
        var next=SortStreak.RankSeason.Create(local,SortStreak.RankSeason.Timing.Update24,s);
        now=local.ToUnixTimeMilliseconds()+50000;
        Check(next.pending && next.Begin(now,SortStreak.RankSeason.Collect.Replace,true),"match");
        Check(next.item==1 && next.end-now==72*3600000L && next.BotSeconds(next.end+9999)==72*3600,"rotation");
        int[] amounts = {300,200,100,500,300,200,800,500,300,1000,600,400,1200,700,500,1500,900,600,2000,1200,800};
        for (int tier = 1; tier <= 7; tier++)
        for (int pos = 1; pos <= 50; pos++)
        {
            var r = SortStreak.RankRules.Settle(pos, tier, 50);
            Check(r.coins == (pos <= 3 ? amounts[(tier - 1)*3 + pos - 1] : 0), "coins");
            Check(r.hints == (pos == 1 ? 5 : pos == 2 ? 3 : pos == 3 ? 2 : 0), "hints");
            Check(r.nextTier == (pos <= 10 && tier < 7 ? tier+1 : pos >= 41 && tier > 1 ? tier-1 : tier), "tier");
        }
        Check(SortStreak.RankRules.PromoteThrough(20)==6 && SortStreak.RankRules.DemoteFrom(20)==17, "small");
        Check(SortStreak.RankRules.DemoteFrom(7)==7, "overlap");
        Check(string.Join(",", SortStreak.RankRules.Order(5, new int[]{5,8,5,1}))=="1,0,2,-1,3","tie");
        for (int pos = 1; pos <= 50; pos++)
        {
            var scores = new int[49];
            for (int i=0; i<49; i++) scores[i] = 100-i;
            var order = SortStreak.RankRules.Order(102-pos,scores);
            Check(order[pos-1]==-1,"position");
            SortStreak.RankRules.AdvanceStreakBots(order,scores,100,new System.Random(pos));
            int picks=0;
            for(int i=0;i<49;i++)
            {
                int gain=scores[i]-100+i;
                if(gain==0) continue;
                picks++;
                int p=System.Array.IndexOf(order,i)+1;
                Check(pos<=5 ? p<=5 && gain>=88 && gain<=104 :
                      pos<=15 ? p>=pos-5 && p<pos && gain>=80 && gain<=110 :
                      pos<=30 ? p>=pos-8 && p<pos && gain>=70 && gain<=100 :
                      p>=31 && gain>=5 && gain<=10,"bot choice");
            }
            Check(pos<=5 ? picks==4 : pos<=15 ? picks==2||picks==3 : pos<=30 ? picks==3||picks==4 : picks==7||picks==8,"picks");
        }
    }

    static void CheckBotStreaks()
    {
        for(int tier=1;tier<=7;tier++)
        {
            var bots=SortStreak.RankBot.Generate("local_20261214",tier);
            var d=new SortStreak.RankStreakDisplay();
            Check(d.Prepare(bots,0,10,12) && d.targetCap==17,"display initial");
            int near=0;
            for(int i=0;i<bots.Length;i++)
            {
                int value=d.Read(bots[i],i,0);
                Check(value==d.entries[i].initial,"initial streak");
                if(value>=8 && value<=12) near++;
                if(bots[i].Expert) Check(value>=7 && value<=11,"expert start");
            }
            Check(near>=2 && !d.Prepare(bots,60,8,12),"nearby");
            Check(d.Prepare(bots,600,20,20) && d.targetCap==25,"record");
            for(int i=0;i<bots.Length;i++)
            {
                int streak=d.Read(bots[i],i,600);
                Check(streak>=0 && (!bots[i].Expert || streak<=17),"no instant boost");
                for(int h=1;h<=72;h++)
                {
                    int next=d.Read(bots[i],i,3600*h);
                    Check(next>=0 && (!bots[i].Expert || next<=25),"limit");
                }
            }
        }
    }

    static void CheckLikes()
    {
        for(int pos=1;pos<=50;pos++)
        {
            var likes=new SortStreak.RankLikes();
            int[] order=new int[50];
            int next=0;
            for(int i=0;i<50;i++) order[i]=i==pos-1 ? -1 : next++;
            for(int pair=0;pair<8;pair++)
            {
                long previous=pair==0 ? 0 : likes.counts[0];
                long[] before=pair==0 ? new long[50] : (long[])likes.counts.Clone();
                for(int half=0;half<2;half++)
                {
                    string id="win"+(pair*2+half);
                    var senders=likes.Begin("local_20261214",id,order);
                    Check(new System.Collections.Generic.HashSet<int>(senders).Count==senders.Length,"unique senders");
                    Check(!likes.votes[0] && !likes.Toggle("old",-1) && !likes.Toggle(id,49),"vote bounds");
                    long count=likes.counts[0];
                    Check(likes.Toggle(id,-1) && likes.counts[0]==count+1,"own vote");
                    Check(likes.Begin("local_20261214",id,order).Length==0 && likes.votes[0],"same round");
                    Check(likes.Toggle(id,-1) && likes.counts[0]==count,"undo like");
                    Check(likes.counts[0]==previous+senders.Length,"arrival accounting");
                    previous=likes.counts[0];
                }
                for (int i=0;i<50;i++)
                {
                    int slot=order[i]+1;
                    long delta=likes.counts[slot]-before[slot];
                    int min=i<10 || (slot==0 && i<40) ? 1 : 0;
                    int max=slot==0 ? (i<10 ? 3 : 2) : i>=40 ? 1 : 2;
                    Check(delta>=min && delta<=max,"two finish allowance");
                }
            }
        }
    }

    static void CheckBotRules(System.DateTimeOffset local,long now)
    {
        foreach (SortStreak.RankSeason.Timing timing in System.Enum.GetValues(typeof(SortStreak.RankSeason.Timing)))
        {
            var s=SortStreak.RankSeason.Create(local,timing,null);
            s.Begin(now,SortStreak.RankSeason.Collect.Original,false);
            var bots=SortStreak.RankBot.Generate(s.id,1);
            s.RestoreBots(bots);
            int[] scores=new int[49],minutes=new int[49];
            int zeros=0;
            for (int i=0;i<49;i++)
            {
                scores[i]=bots[i].Score(0,false);
                if (scores[i]==0) zeros++;
            }
            int[] order=SortStreak.RankRules.Order(0,scores);
            s.OnlineStatus(bots,order,0,minutes);
            Check(minutes[order[48]]<30 || minutes[order[47]]<30,"online neighbor");
            if (timing==SortStreak.RankSeason.Timing.Local48)
            {
                Check(s.BotSeconds(now+100000)==0,"bot clock before first win");
                s.score=1000;
                var rng=new SortStreak.RankRandom(35);
                s.Win(now,s.id,"first",10,SortStreak.RankRules.BreakMode.Disabled,scores,rng);
                Check(s.BotSeconds(now+100000)==100,"bot clock after first win");
                s.CatchUp(bots,scores,1,10,0,rng);
                var wave=s.wave;
                Check(wave.Length>=2 && wave.Length<=3,"wave size");
                s.Win(now,s.id,"second",10,SortStreak.RankRules.BreakMode.Disabled,scores,rng);
                s.CatchUp(bots,scores,1,10,0,rng);
                Check(s.wave.Length==0,"wave expiry");
                var restored=SortStreak.RankBot.Generate(s.id,1);
                s.RestoreBots(restored);
                foreach (var member in wave)
                {
                    int remainder;
                    Check(restored[member.index].Progress(0,out remainder)==member.startLevel+member.target,"wave target");
                }
                continue;
            }
            Check(zeros>=3 && zeros<=5,"update zero count");
            int duration=(int)((s.end-s.start)/1000);
            for(int i=0;i<49;i++)
            {
                Check(minutes[i]==0,"online at join");
                int early=bots[i].Score(900,false);
                Check(early>=scores[i] && early<=bots[i].Score(duration,false),"early progress");
                Check(bots[i].Score(duration,true)==bots[i].Score(duration+999,true),"cap");
            }
            s.score=21;
            s.scoredRounds=3;
            order=SortStreak.RankRules.Order(s.score,scores);
            s.PrepareCompetition("a",20,0,bots,order,scores);
            Check(s.nextCompetition==5 || s.nextCompetition==6,"competition interval");
            s.scoredRounds=s.nextCompetition;
            s.PrepareCompetition("b",20,0,bots,order,scores);
            Check(s.competitors.Length>=1 && s.competitors.Length<=2,"competitors");
            int idx=s.competitors[0];
            var plan=s.schedules[idx];
            Check(plan.ready>=30 && plan.ready<=90,"delayed growth");
            int pending=plan.pending;
            s.Materialize(plan.ready,false);
            Check(plan.pending==0 && plan.floor>=pending,"growth applied");
        }
    }
}
