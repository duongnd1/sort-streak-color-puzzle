#if UNITY_EDITOR
using System;
using UnityEngine;
namespace SortStreak
{
    public sealed partial class GameScreen
    {
        static void AssertRank(bool pass,string detail)
        {
            if (!pass) throw new Exception("Rank probe: "+detail);
        }

        public static void ProbeRankCampaign()
        {
            ProbeRank();
            var screen=new GameObject().AddComponent<GameScreen>();
            screen.EnsureFlow();
            screen.EnsureUnifiedCampaignLoaded();
            screen.EnsureSeason();
            PlayerPrefs.SetInt("SortStreak.Rank.Streak",0);
            int totalMoves=0,totalRounds=0;
            foreach (RankSeason.Collect mode in Enum.GetValues(typeof(RankSeason.Collect)))
            {
                for(int i=21;i<=200;i++) PlayerPrefs.SetInt(CampaignProgress.ClearKey(i),0);
                screen.ledger.Commit(new CampaignLedger.Snapshot{skill=new PlayerSkill{level=2,lastWon=20}});
                screen.InvalidateProgressCache();
                screen.season=RankSeason.Create(DateTimeOffset.Now,RankSeason.Timing.Local48,null);
                screen.opponents=null;
                screen.season.Begin(RankNow,mode,false);
                int totalPoints=0, fallback=0;
                for (int idx=20;idx<screen.mainExpansion.levels.Length;idx++)
                {
                    screen.LoadMainExpansion(idx);
                    var level=screen.PlayingLevel;
                    AssertRank((screen.activeUid!=null)==(idx<125),"variant boundary "+idx);
                    AssertRank(!screen.saveFault && screen.Progress.NextIndex==idx,"progress "+idx);
                    int expected=level.board.Goal;
                    if (mode==RankSeason.Collect.ColumnCount && screen.rankColor>=0)
                    {
                        int capacity=0;
                        foreach (var columns in new[]{level.board.Ropes,level.board.Queue})
                        {
                            if (columns==null) continue;
                            foreach (var column in columns)
                                if (column!=null && column.Target==screen.rankColor) capacity+=column.Capacity;
                        }
                        AssertRank(capacity>0 && screen.rankColor!=screen.verifiedEventColor,"column "+level.id);
                        expected=capacity;
                    }
                    else if (mode==RankSeason.Collect.ColumnCount) fallback++;
                    foreach (var step in level.guide)
                    {
                        AssertRank(screen.season.score==totalPoints,"early score "+level.id);
                        screen.Launch(step.source,step.cut,step.destination,null);
                        screen.StepMotion(Time.unscaledTime+12);
                        screen.verifiedFlightEnd=0;
                        totalMoves++;
                    }
                    totalRounds++;
                    totalPoints+=expected;
                    AssertRank(screen.verifiedPreview.Won && screen.rankAward==expected &&
                        screen.season.score==totalPoints && screen.deliveries.Count==0,"win "+level.id+" "+mode);
                    screen.CommitRankWin();
                    AssertRank(screen.season.score==totalPoints,"duplicate "+level.id);
                }
                Debug.Log("RANK_MODE_PASS "+mode+" score="+totalPoints+" fallback="+fallback);
            }
            Debug.Log("RANK_ALL_PASS rounds="+totalRounds+" moves="+totalMoves);
        }

        public static void ProbeRank()
        {
            if (Application.productName!="RankProbe" || Application.companyName!="SortStreakQA")
                throw new Exception("Requires isolated RankProbe project.");
            CheckCampaignStorage();
            foreach(string group in new[]{"prop_replace","prop_unlock","frozen_gameplay","sunlight_gameplay"})
                PlayerPrefs.DeleteKey("SortStreak.AB."+group);
            PlayerPrefs.DeleteKey(RewardEconomy.UndoStock);
            // Start an isolated campaign for each run, even after an interrupted probe.
            PlayerPrefs.SetString("SortStreak.Save.Key.1",Convert.ToBase64String(new byte[64]));
            var clean=CampaignLedger.Open();
            clean.Commit(new CampaignLedger.Snapshot());
            PlayerPrefs.DeleteKey(SeasonKey);
            PlayerPrefs.SetInt(WinStreakKey,0);
            PlayerPrefs.SetInt(RecordKey,0);
            PlayerPrefs.DeleteKey(CountrySetting);
            PlayerPrefs.SetInt(CountryGroup,1);
            PlayerPrefs.SetString("SortStreak.Rank.DeviceCountry","TW");
            AssertRank(PlayerCountry()=="","excluded country");
            PlayerPrefs.SetString("SortStreak.Rank.DeviceCountry","VN");
            AssertRank(PlayerCountry()=="VN" && NormalizeCountry(" xc ")=="CG","canonical country");
            for (int tier=1;tier<=7;tier++)
            {
                var rosterData=new RankSeason { id="local_20261214",tier=tier };
                AssertRank(SelectCountryRoster(rosterData,"VN"),"country roster");
                int same=Array.FindAll(rosterData.profileCodes,c=>c=="VN").Length;
                var pool=JsonUtility.FromJson<CountryPools>(Resources.Load<TextAsset>("Rank/Country/bots_"+tier).text);
                int capacity=Array.Find(pool.groups,g=>g.code=="VN").names.Length;
                AssertRank(same>=Math.Min(25,capacity) && same<=31,"same country quota");
                var names=rosterData.profileNames;
                SelectCountryRoster(rosterData,"VN");
                for (int i=0;i<49;i++)
                    AssertRank(names[i]==rosterData.profileNames[i] && !string.IsNullOrEmpty(names[i]),"stable roster");
            }
            Debug.Log("RANK_COUNTRY_PASS tiers=7");
            PlayerPrefs.DeleteKey(RankEverPlayed);
            PlayerPrefs.SetInt("SortStreak.Rank.Match",0);
            PlayerPrefs.SetInt("SortStreak.Rank.Collect",2);
            PlayerPrefs.SetInt("SortStreak.Rank.Streak",0);
            PlayerPrefs.SetInt(CampaignProgress.ClearKey(21),0);
            PlayerPrefs.SetInt("SortStreak.EventGifts",0);
            PlayerPrefs.DeleteKey("SortStreak.Rank.Unlocked");
            PlayerPrefs.SetInt(RewardKey,77);
            PlayerPrefs.DeleteKey(RankHints);
            for (int i=1;i<=20;i++) PlayerPrefs.SetInt(CampaignProgress.ClearKey(i),i==20?0:1);
            var screen = new GameObject().AddComponent<GameScreen>();
            screen.EnsureFlow();
            screen.EnsureUnifiedCampaignLoaded();
            PlayerPrefs.DeleteKey(RankUnlockConfig.OverrideKey);
            AssertRank(RankUnlockConfig.Level==20 && RankUnlockConfig.ParseLocal("{")==20 &&
                RankUnlockConfig.ParseLocal(null)==20,"default rank timing");
            foreach (int gate in new[]{10,15,20})
            {
                string timing=gate==20 ? "old" : "level_"+gate;
                AssertRank(RankUnlockConfig.ParseLocal("{\"rank_unlock_timing\":\""+timing+"\"}")==gate,"local timing");
                RankUnlockConfig.SetRemoteTiming(timing);
                PlayerPrefs.DeleteKey("SortStreak.Rank.Unlocked");
                PlayerPrefs.SetInt(CampaignProgress.ClearKey(gate),0);
                screen.InvalidateProgressCache();
                AssertRank(!screen.RankUnlocked,"before gate "+gate);
                PlayerPrefs.SetInt(CampaignProgress.ClearKey(gate),1);
                screen.InvalidateProgressCache();
                AssertRank(screen.RankUnlocked,"after gate "+gate);
                RankUnlockConfig.SetRemoteTiming("old");
                AssertRank(screen.RankUnlocked,"retained unlock "+gate);
            }
            RankUnlockConfig.SetRemoteTiming("invalid");
            AssertRank(RankUnlockConfig.Level==20,"invalid timing");
            RankUnlockConfig.SetRemoteTiming(null);
            PlayerPrefs.DeleteKey("SortStreak.Rank.Unlocked");
            PlayerPrefs.SetInt(CampaignProgress.ClearKey(20),0);
            screen.InvalidateProgressCache();
            Debug.Log("RANK_UNLOCK_PASS gates=10,15,20");
            AssertRank(screen.Economy.Hints==3,"initial hints");
            screen.LoadMainExpansion(0);
            screen.TriggerVerifiedHint();
            AssertRank(screen.verifiedHint<0 && screen.Economy.Hints==3,"locked hints");
            screen.LoadMainExpansion(2);
            for (int left=2;left>=0;left--)
            {
                screen.ClearVerifiedSelection();
                screen.TriggerVerifiedHint();
                AssertRank(screen.verifiedHint>=0 && screen.Economy.Hints==left && screen.Economy.Balance==77,"stock first");
            }
            screen.ClearVerifiedSelection();
            PlayerPrefs.SetInt(RewardKey,399);
            screen.TriggerVerifiedHint();
            AssertRank(screen.verifiedHint<0 && screen.Economy.Balance==399,"insufficient hint");
            PlayerPrefs.SetInt(RewardKey,400);
            screen.TriggerVerifiedHint();
            AssertRank(screen.verifiedHint>=0 && screen.Economy.Balance==0,"paid hint");
            PlayerPrefs.SetInt(RewardKey,77);
            AssertRank(!screen.EnsureSeason(),"early unlock");
            PlayerPrefs.SetInt(CampaignProgress.ClearKey(20),1);
            screen.InvalidateProgressCache();
            AssertRank(screen.EnsureSeason(),"unlock");
            screen.OpenSeason();
            AssertRank(screen.rankIntroduction && screen.rankAnnouncement && screen.season.guided,"first guide");
            screen.CompleteIntroduction();
            screen.CloseAnnouncement(false,true);
            AssertRank(screen.flow.CurrentPage==Page.Rank && !screen.RankSessionPending,"open after intro");
            screen.LoadMainExpansion(20);
            AssertRank(screen.rankBase>0 && screen.rankEvent!=null,"bind");
            var level=screen.PlayingLevel;
            int moves=0;
            foreach (var step in level.guide)
            {
                AssertRank(!screen.verifiedPreview.Won && screen.season.score==0,"early points");
                screen.Launch(step.source,step.cut,step.destination,null);
                screen.StepMotion(Time.unscaledTime+12);
                screen.verifiedFlightEnd=0;
                AssertRank(screen.verifiedPreview.Moves==++moves,"move rejected "+moves);
                if(moves==4)
                {
                    string before=JsonUtility.ToJson(screen.verifiedPreview.ExportSnapshot());
                    string order=string.Join(",",screen.verifiedOrder);
                    int wallet=screen.Economy.Balance, gifts=PlayerPrefs.GetInt(GiftKey);
                    string round=screen.rankRound;
                    screen.ledger=CampaignLedger.Open();
                    screen.LoadMainExpansion(20);
                    AssertRank(before==JsonUtility.ToJson(screen.verifiedPreview.ExportSnapshot()) &&
                        order==string.Join(",",screen.verifiedOrder) && screen.verifiedPreview.Moves==4 &&
                        screen.rankRound==round && screen.Economy.Balance==wallet &&
                        PlayerPrefs.GetInt(GiftKey)==gifts,"restore board, reward and rank identity");
                    screen.UndoVerifiedMove();
                    AssertRank(screen.verifiedPreview.Moves==3 && screen.ledger.Current.skill.undos==1 &&
                        !screen.ledger.Current.skill.dirty,"undo after restore");
                    screen.ledger=CampaignLedger.Open();
                    screen.LoadMainExpansion(20);
                    screen.Launch(step.source,step.cut,step.destination,null);
                    screen.StepMotion(Time.unscaledTime+12);
                    screen.verifiedFlightEnd=0;
                    AssertRank(before==JsonUtility.ToJson(screen.verifiedPreview.ExportSnapshot()),"replay after undo");
                    Debug.Log("ROUND_SAVE_PASS level=21 moves=4 undo replay");
                }
            }
            AssertRank(screen.verifiedPreview.Won && screen.Progress.IsCleared(21),"campaign win");
            AssertRank(screen.ledger.Current.round.id==0 && screen.ledger.Current.skill.lastWon==21 &&
                screen.ledger.Current.skill.level==2,"skill settle and clear checkpoint");
            AssertRank(PlayerPrefs.GetInt(WinStreakKey)==1 && PlayerPrefs.GetInt(RecordKey)==1,"campaign streak");
            PlayerPrefs.SetInt("SortStreak.Rank.OpponentStreak",1);
            screen.RefreshDisplayStreaks();
            PlayerPrefs.SetInt("SortStreak.Rank.OpponentStreak",0);
            AssertRank(screen.rankAward==screen.rankBase && screen.season.score==screen.rankBase,"round scoring");
            AssertRank(screen.deliveries.Count==0 && screen.shownCups==screen.verifiedPreview.Goal,"deliveries");
            Debug.Log("RANK_CAMPAIGN_PASS level=21 moves="+moves+" score="+screen.rankAward);
            int score = screen.season.score;
            screen.CommitRankWin();
            AssertRank(score>0 && score==screen.season.score,"win twice");
            PlayerPrefs.SetInt("SortStreak.Rank.Like",0);
            screen.PrepareRankLikes();
            AssertRank(!screen.showRankLikes && !screen.VoteRank(0),"control");
            PlayerPrefs.SetInt("SortStreak.Rank.Like",1);
            screen.PrepareRankLikes();
            AssertRank(screen.showRankLikes && !screen.VoteRank(0),"before landing");
            screen.rankLanded=true;
            long original=screen.season.likes.counts[1];
            AssertRank(screen.VoteRank(0) && screen.season.likes.counts[1]==original+1,"vote");
            screen.PrepareRankLikes();
            AssertRank(screen.pendingHearts==0 && screen.season.likes.finishes==1,"no repeated messages");
            PlayerPrefs.SetInt("SortStreak.Rank.Like",0);
            var other = new GameObject().AddComponent<GameScreen>();
            other.EnsureFlow();
            other.EnsureUnifiedCampaignLoaded();
            AssertRank(other.EnsureSeason() && other.season.score==score &&
                other.season.lastRound==screen.rankRound,"reload");
            other.season.score=99999;
            AssertRank(other.season.streakDisplay.entries.Length==49 && other.season.streakDisplay.record==1,"streak restore");
            for(int i=0;i<49;i++)
                AssertRank(other.season.profileNames[i]==screen.season.profileNames[i] &&
                    other.season.profileCodes[i]==screen.season.profileCodes[i],"country reload");
            PlayerPrefs.SetInt(CountryGroup,0);
            AssertRank(other.season.likes.votes[1] && other.season.likes.counts[1]==original+1,"persisted vote");
            Debug.Log("RANK_LIKE_PASS");
            other.season.end=RankNow-1;
            AssertRank(other.EnsureSeason() && other.season.finalPosition==1,"settlement");
            int initialBalance=other.Economy.Balance;
            other.ClaimSeason();
            other.ClaimSeason();
            AssertRank(other.season.tier==2 && other.Economy.Balance==initialBalance+300 &&
                PlayerPrefs.GetInt(RankHints)==5,"single grant");
            other.LoadMainExpansion(2);
            other.TriggerVerifiedHint();
            AssertRank(other.verifiedHint>=0 && other.Economy.Hints==4 && other.Economy.Balance==initialBalance+300,"use rank hint");
            Debug.Log("RANK_HINT_PASS stock=3 price=400 award=5 remaining=4");
            other.OpenSeason();
            AssertRank(!other.rankIntroduction && other.rankAnnouncement,"no repeat guide");
            other.CloseAnnouncement(false,false);
            AssertRank(!other.RankSessionPending,"dismiss announcement");
            PlayerPrefs.SetInt("SortStreak.Rank.Match",1);
            PlayerPrefs.DeleteKey(RankEverPlayed);
            other.season=RankSeason.Create(DateTimeOffset.Now,RankSeason.Timing.Local48,null);
            other.OpenSeason();
            AssertRank(other.rankIntroduction && !other.season.guided && other.radarStart<0,"guide before match");
            other.CompleteIntroduction();
            AssertRank(other.radarStart>=0 && other.season.matched && !other.rankAnnouncement,"match replaces dialog");
            other.FinishRadar(false);
            AssertRank(other.flow.CurrentPage==Page.Rank && !other.RankSessionPending,"match to rank");
            PlayerPrefs.SetInt("SortStreak.Rank.Match",0);
            foreach (string item in RankItems)
                AssertRank(Resources.Load<Texture2D>("Rank/"+item) && Resources.Load<Texture2D>("Rank/gift_"+item),item);
            AssertRank(Resources.Load<AudioClip>("Rank/rank_collect"),"sound");
            foreach (var soundName in new[]{"rankfinish_rise_begin","rankfinish_rise_down","rank_level_up","rank_level_down","rank_level_unchange"})
            {
                var clip=Resources.Load<AudioClip>("Rank/"+soundName);
                AssertRank(clip && clip.samples>0,soundName);
            }
            foreach (RankSeason.Timing timing in Enum.GetValues(typeof(RankSeason.Timing)))
            {
                var data=RankSeason.Create(DateTimeOffset.Now,timing,null);
                data.Begin(RankNow,RankSeason.Collect.ColumnCount,false);
                var bots=RankBot.Generate(data.id,1);
                data.RestoreBots(bots);
                var scores=Array.ConvertAll(bots,b=>b.Score(0,true));
                data.score=1000;
                data.scoredRounds=4;
                if (timing==RankSeason.Timing.Local48)
                    data.CatchUp(bots,scores,1,4,0,new RankRandom(42));
                else
                    bots[0].PlanGrowth(0,scores[0]+4,10,true,new RankRandom(42));
                var loaded=JsonUtility.FromJson<RankSeason>(JsonUtility.ToJson(data));
                var roster=RankBot.Generate(loaded.id,loaded.tier);
                loaded.RestoreBots(roster);
                if (timing==RankSeason.Timing.Local48)
                    AssertRank(loaded.wave.Length>=2 && loaded.wave[0].index==data.wave[0].index,"wave persistence");
                else
                    AssertRank(loaded.schedules[0].ready>=30 && loaded.schedules[0].ready==data.schedules[0].ready,"schedule persistence");
                foreach (int time in new[]{0,30,90,900,86400,172800})
                    for(int i=0;i<49;i++)
                        AssertRank(bots[i].Score(time,true)==roster[i].Score(time,true),"reload bot "+i);
            }
            Debug.Log("RANK_PROBE_PASS score="+score+" goal="+screen.verifiedPreview.Goal+" color="+screen.rankColor);
        }
    }
}
#endif
