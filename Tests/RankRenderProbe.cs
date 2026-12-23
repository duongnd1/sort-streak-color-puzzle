#if UNITY_EDITOR
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
namespace SortStreak
{
    public sealed partial class GameScreen
    {
        public static void RenderRank()
        {
            if (Application.productName!="RankProbe" || Application.companyName!="SortStreakQA")
                throw new System.Exception("Requires isolated RankProbe project.");
            ProbeRank();
            var screen=new GameObject().AddComponent<GameScreen>();
            screen.EnsureFlow();
            screen.EnsureUnifiedCampaignLoaded();
            screen.EnsureSeason();
            screen.season=RankSeason.Create(System.DateTimeOffset.Now,RankSeason.Timing.Local48,null);
            screen.opponents=null;
            screen.flow.OpenRank();
            screen.startupDone=true;
            var owner=ScriptableObject.CreateInstance<EditorWindow>();
            Directory.CreateDirectory("Renders");
            var target=new RenderTexture(432,768,24,RenderTextureFormat.ARGB32);
            target.Create();
            OverrideViewport=OverrideSafeArea=new Rect(0,0,432,768);
            screen.canvasWidth=432;
            screen.canvasHeight=768;
            UiText.PreviewVietnamese=true;
            void Shot(string name,System.Action draw)
            {
                const BindingFlags flags=BindingFlags.Static|BindingFlags.NonPublic;
                var utility=typeof(GUIUtility);
                var prev=RenderTexture.active;
                RenderTexture.active=target;
                GL.Viewport(OverrideViewport);
                GL.Clear(true,true,Color.white);
                utility.GetMethod("BeginContainerFromOwner",flags).Invoke(null,new object[]{owner});
                utility.GetMethod("BeginGUI",flags,null,new[]{typeof(int),typeof(int),typeof(int)},null)
                    .Invoke(null,new object[]{(int)EventType.Repaint,owner.GetInstanceID(),0});
                GL.PushMatrix();
                try
                {
                    Event.current=new Event {type=EventType.Repaint,mousePosition=new Vector2(-100,-100)};
                    GL.LoadPixelMatrix(0,432,768,0);
                    GUI.matrix=Matrix4x4.identity;
                    GUI.color=Color.white;
                    if (screen.label==null) screen.CreateStyles();
                    screen.EnsureApkArt();
                    draw();
                    var snap=new Texture2D(432,768,TextureFormat.RGBA32,false);
                    snap.ReadPixels(new Rect(0,0,432,768),0,0);
                    snap.Apply();
                    if (!name.StartsWith("warm"))
                    {
                        var pixels=snap.GetPixels32();
                        AssertRank(System.Array.Exists(pixels,p=>!p.Equals(pixels[0])),"blank frame "+name);
                    }
                    File.WriteAllBytes("Renders/"+name+".png",snap.EncodeToPNG());
                    DestroyImmediate(snap);
                }
                finally
                {
                    GL.PopMatrix();
                    try { utility.GetMethod("EndGUI",flags).Invoke(null,new object[]{0}); } catch(TargetInvocationException) {}
                    utility.GetMethod("EndContainer",flags).Invoke(null,null);
                    RenderTexture.active=prev;
                }
            }
            PlayerPrefs.DeleteKey(RankEverPlayed);
            PlayerPrefs.SetInt("SortStreak.Rank.Collect",0);
            Shot("warm",()=>screen.DrawSeasonPage());
            screen.introShownAt=Time.unscaledTime-2;
            Shot("introduction",()=>screen.DrawSeasonPage());
            screen.CompleteIntroduction();
            Shot("warmJoin",()=>screen.DrawSeasonPage());
            Shot("join",()=>screen.DrawSeasonPage());
            screen.CloseAnnouncement(false,true);
            screen.season=RankSeason.Create(System.DateTimeOffset.Now,RankSeason.Timing.Local48,null);
            screen.season.Begin(RankNow,RankSeason.Collect.Replace,true);
            screen.StartRadar();
            void Radar()
            {
                screen.Fill(new Rect(0,0,432,768),new Color32(69,40,136,255),0);
                screen.DrawRadar(false,2.65f);
            }
            Shot("warmRadar",Radar);
            Shot("match",Radar);
            screen.radarStart=-1;
            Shot("list",()=>screen.DrawSeasonPage());
            AssertRank(SelectCountryRoster(screen.season,"VN"),"country names");
            Shot("countries",()=>screen.DrawSeasonPage());
            screen.rankEvent=screen.season.id;
            screen.rankAward=30;
            screen.season.score=110;
            Shot("enter",()=>screen.DrawRoundStanding());
            screen.finishStart=0;
            screen.rankLanded=true;
            Shot("finish",()=>screen.DrawRoundStanding(6));
            PlayerPrefs.SetInt("SortStreak.Rank.Like",1);
            screen.rankRound=screen.season.lastRound="like-probe";
            screen.PrepareRankLikes();
            AssertRank(screen.VoteRank(-1),"self vote");
            screen.pulseTime=-1;
            Shot("likes",()=>screen.DrawRoundStanding(9));
            if (screen.cheeringBots.Length==0)
            {
                screen.rankRound=screen.season.lastRound="like-probe-2";
                screen.PrepareRankLikes();
            }
            AssertRank(screen.cheeringBots.Length>0,"paired senders");
            Shot("cheer",()=>screen.DrawRoundStanding(2.6f));
            screen.finishScroll=41*56;
            Shot("bottom",()=>screen.DrawRoundStanding(10));
            PlayerPrefs.SetInt("SortStreak.Rank.OpponentStreak",1);
            PlayerPrefs.SetInt(WinStreakKey,11);
            screen.RefreshScores(RankNow,true);
            screen.RefreshDisplayStreaks();
            screen.finishScroll=0;
            Shot("streaks",()=>screen.DrawRoundStanding(10));
            PlayerPrefs.SetInt(PicnicAvatarKey,19);
            Shot("profileRank",()=>screen.DrawRoundStanding(10));
            PlayerPrefs.SetInt("SortStreak.Rank.OpponentStreak",0);
            PlayerPrefs.SetInt("SortStreak.Rank.Like",0);
            screen.showRankLikes=false;
            screen.rankAnimation=2;
            screen.rankLanded=false;
            Shot("skip",()=>screen.DrawRoundStanding(.52f));
            screen.LoadMainExpansion(20);
            screen.rankBase=11;
            screen.rankAward=11;
            screen.rankAnimation=1;
            screen.rankFlightStart=1;
            var pf=screen.CurrentPlayfield();
            Shot("fastFlight",()=>AssertRank(screen.DrawRankFlight(pf,1.8f),"fast in flight"));
            AssertRank(!screen.DrawRankFlight(pf,2.49f),"fast completion");
            screen.rankAnimation=0;
            Shot("normalFlight",()=>AssertRank(screen.DrawRankFlight(pf,2.49f),"normal in flight"));
            AssertRank(!screen.DrawRankFlight(pf,3.66f),"normal completion");
            screen.season.end=RankNow-1;
            screen.season.finalPosition=1;
            screen.changeEvent=screen.season.id;
            screen.changeStart=Time.unscaledTime-8;
            Shot("promotion",()=>screen.DrawSeasonPage());
            for(int n=0;n<=9;n++)
            {
                UiText.PreviewVietnamese=n!=6;
                int pieces=n==8 ? 0 : n==9 ? 6 : 25;
                screen.cachedSceneCountLabel=pieces+"/25";
                Shot("painting"+n,()=>{
                    if(screen.apkHomeBg) GUI.DrawTexture(new Rect(0,0,432,768),screen.apkHomeBg,ScaleMode.ScaleAndCrop);
                    screen.DrawHomePainting(n%8,pieces,238,412);
                    AssertRank(screen.painting && screen.homeSheet,"painting "+n);
                });
            }
            PlayerPrefs.DeleteKey("SortStreak.Rank.Unlocked");
            for(int level=1;level<=200;level++) PlayerPrefs.SetInt(CampaignProgress.ClearKey(level),level<=6?1:0);
            screen.InvalidateProgressCache();
            AssertRank(screen.picnicAvatars,"picnic atlas");
            PlayerPrefs.SetInt(PicnicAvatarKey,19);
            PlayerPrefs.SetInt("SortStreak.EventGifts",5);
            UiText.PreviewVietnamese=false;
            Shot("warmHome",()=>{screen.DrawPaper();screen.DrawHome();});
            Shot("homeWorld",()=>{screen.DrawPaper();screen.DrawHome();});
            Shot("warmProfile",()=>screen.DrawProfile());
            Shot("profile",()=>screen.DrawProfile());
            Shot("warmGifts",()=>{screen.DrawPaper();screen.DrawHome();});
            foreach(int count in new[]{0,1,2,3,6,12})
            {
                PlayerPrefs.SetInt("SortStreak.EventGifts",count);
                Shot("gift"+count,()=>{screen.DrawPaper();screen.DrawHome();});
            }
            UiText.PreviewVietnamese=true;
            PlayerPrefs.SetInt("SortStreak.EventGifts",11);
            Shot("homeVi",()=>{screen.DrawPaper();screen.DrawHome();});
            for(int level=7;level<=12;level++) PlayerPrefs.SetInt(CampaignProgress.ClearKey(level),1);
            PlayerPrefs.SetString(CoinRuleKey,"{\"mode\":\"all\",\"every\":3,\"max_per_day\":4}");
            screen.ledger.Commit(new CampaignLedger.Snapshot{skill=new PlayerSkill{level=3,lastWon=12}});
            screen.InvalidateProgressCache();
            Shot("warmCoinHome",()=>{screen.DrawPaper();screen.DrawHome();});
            Shot("coinHome",()=>{screen.DrawPaper();screen.DrawHome();});
            Debug.Log("COIN_HOME preview="+screen.PreviewCoins(13,"Normal").doubleCoins+
                " loaded="+Resources.Load("SkillBoards/btn_double_badge_bg")+" texture="+screen.coinTag);
            AssertRank(screen.coinTag,"Home bonus texture");
            screen.LoadMainExpansion(12);
            AssertRank(screen.coinRound.doubleCoins && screen.activeUid!=null,"x2 board");
            Shot("warmCoinBoard",()=>{screen.DrawPaper();screen.DrawVerifiedPreview();});
            Shot("coinBoard",()=>{screen.DrawPaper();screen.DrawVerifiedPreview();});
            foreach(var step in screen.PlayingLevel.guide)
            {
                screen.Launch(step.source,step.cut,step.destination,null);
                screen.StepMotion(Time.unscaledTime+12);
                screen.verifiedFlightEnd=0;
            }
            AssertRank(screen.verifiedPreview.Won,"bonus win");
            screen.BeginCoinWin(Time.unscaledTime);
            Shot("coinWin",()=>{screen.DrawPaper();screen.DrawVerifiedPreview();});
            Shot("coinArrival",()=>{
                screen.DrawPaper();
                var wallet=screen.CurrentPlayfield().CoinPill;
                screen.DrawCoins(wallet);
                AssertRank(screen.DrawCoinWin(wallet,.55f+screen.coinDurations[0]),"bonus flight");
                AssertRank(screen.coinBadge,"bonus text");
            });
            PlayerPrefs.DeleteKey(CoinRuleKey);
            for(int level=14;level<=17;level++) PlayerPrefs.SetInt(CampaignProgress.ClearKey(level),1);
            screen.InvalidateProgressCache();
            screen.ledger.Commit(new CampaignLedger.Snapshot{special=new SpecialChallenge{offer=17}});
            Shot("specialHome",()=>{screen.DrawPaper();screen.DrawHome();});
            screen.PlayNext(17);
            AssertRank(screen.SpecialPlaying,"special entry");
            Shot("specialBoard",()=>{screen.DrawPaper();screen.DrawVerifiedPreview();});
            foreach(var step in screen.PlayingLevel.guide)
            {
                screen.Launch(step.source,step.cut,step.destination,null);
                screen.StepMotion(Time.unscaledTime+12);
                screen.verifiedFlightEnd=0;
            }
            AssertRank(screen.verifiedPreview.Won,"special win");
            Shot("specialPrize",()=>{screen.DrawPaper();screen.DrawSpecialPrize();});
            PlayerPrefs.SetString("SortStreak.AB.frozen_gameplay","yes");
            PlayerPrefs.SetString("SortStreak.AB.sunlight_gameplay","yes");
            PlayerPrefs.SetString("SortStreak.AB.prop_replace","undo");
            screen.season=RankSeason.Create(System.DateTimeOffset.Now,RankSeason.Timing.Local48,null);
            screen.season.guided=true;
            screen.opponents=null;
            screen.radarStart=-1;
            screen.rankIntroduction=screen.rankAnnouncement=false;
            foreach(int id in new[]{26,41})
            {
                for(int level=1;level<id;level++) PlayerPrefs.SetInt(CampaignProgress.ClearKey(level),1);
                screen.InvalidateProgressCache();
                screen.ledger.Commit(new CampaignLedger.Snapshot{skill=new PlayerSkill{level=3,lastWon=id-1}});
                screen.LoadMainExpansion(id-1);
                AssertRank(screen.variantUid!=null && screen.fillActive,"variant entry");
                screen.guideStart=Time.realtimeSinceStartup-.5f;
                Shot("guide"+id,()=>{screen.DrawPaper();screen.DrawVerifiedPreview();});
                screen.mechanicGuide=null;
                Shot("mechanic"+id,()=>{screen.DrawPaper();screen.DrawVerifiedPreview();});
            }
            AssertRank(screen.UseFill(),"fill render");
            screen.fillStart=Time.unscaledTime-.2f;
            Shot("fillFlight",()=>{screen.DrawPaper();screen.DrawVerifiedPreview();});
            var transaction=screen.ledger.Current.transaction;
            int frontier=screen.Progress.NextIndex;
            int wallet=screen.Economy.Balance,stock=screen.Economy.Fills;
            screen.OpenTestPicker();
            Shot("testPicker",()=>{screen.DrawPaper();screen.DrawMainExpansionPicker();});
            AssertRank(!screen.LoadTestLevel(0) && !screen.LoadTestLevel(TestMax+1),"bounds");
            for(int id=1;id<=200;id++)
                AssertRank(screen.LoadTestLevel(id) && screen.CurrentLevelId==id && screen.TestingLevel &&
                    !screen.InCampaign && !screen.AllowRewards && screen.verifiedPreview.HasValidConfiguration(),"test entry "+id);
            screen.LoadTestLevel(41);
            AssertRank(screen.sunColor>=0 && screen.UseFill(),"test fill");
            screen.RestartCurrentVerifiedLevel();
            AssertRank(screen.TestingLevel && screen.sunColor>=0 && screen.verifiedPreview.Cups==0,"restart test");
            screen.testGroup=2;
            screen.LoadTestLevel(41);
            AssertRank(screen.sunColor<0 && screen.CountBoardIce()>0,"overlap");
            screen.testGroup=0;
            screen.LoadTestLevel(26);
            Shot("testBoard",()=>{screen.DrawPaper();screen.DrawVerifiedPreview();});
            foreach(var step in screen.PlayingLevel.guide)
            {
                screen.Launch(step.source,step.cut,step.destination,null);
                screen.StepMotion(Time.unscaledTime+12);
                screen.verifiedFlightEnd=0;
            }
            AssertRank(screen.verifiedPreview.Won && screen.Economy.Fills==stock && screen.Economy.Balance==wallet &&
                screen.ledger.Current.transaction==transaction && screen.Progress.NextIndex==frontier &&
                !screen.Progress.IsCleared(200),"isolated victory");
            screen.OpenTestPicker();
            AssertRank(screen.mainExpansionPage==1 && !screen.TestingLevel,"back to picker");
            Shot("testPicker2",()=>{screen.DrawPaper();screen.DrawMainExpansionPicker();});
            foreach(int id in new[]{205,206,209,210,1001,999999,201})
                AssertRank(screen.LoadTestLevel(id) && screen.verifiedPreview.HasValidConfiguration() &&
                    screen.CurrentLevelId==id && !screen.AllowRewards,"generated "+id);
            Shot("generatedBoard",()=>{screen.DrawPaper();screen.DrawVerifiedPreview();});
            screen.LoadTestLevel(210);
            Shot("generatedBoss",()=>{screen.DrawPaper();screen.DrawVerifiedPreview();});
            screen.OpenTestPicker();
            Shot("generatedPicker",()=>{screen.DrawPaper();screen.DrawMainExpansionPicker();});
            Debug.Log("LEVEL_PICKER_PASS generated + 1..200 fill restart overlap win no cost");
            target.Release();
            Debug.Log("RANK_RENDER_PASS");
        }
    }
}
#endif
