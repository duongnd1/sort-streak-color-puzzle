#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
namespace SortStreak
{
    // Offline QA only. Vary ordering when the normal hint search reaches its budget.
    public sealed partial class VerifiedBoard
    {
        internal List<Board.SegmentMove> ProbeFillPath(int variant)
        {
            var rng=new System.Random(98+variant);
            var frontier=new SortedSet<SearchNode>(new SearchOrder());
            var visited=new HashSet<string>{StateKey()};
            frontier.Add(new SearchNode{Board=this});
            int seq=0;
            while(frontier.Count>0 && visited.Count<20000)
            {
                var node=frontier.Min;
                frontier.Remove(node);
                foreach(var move in node.Board.Candidates())
                {
                    var next=new VerifiedBoard(node.Board);
                    if(next.Execute(move,null,false,out _)!=VerifiedMoveStatus.Applied) continue;
                    if(next.Won) return PathTo(new SearchNode{Parent=node,Action=move});
                    if(!visited.Add(next.StateKey())) continue;
                    int score=rng.Next(variant%2==0?18:50);
                    foreach(var r in next.state.Ropes)
                    {
                        if(r==null) continue;
                        int prefix=0;
                        while(prefix<r.Count && r.At(prefix)==r.Target) prefix++;
                        score+=prefix*(variant%3==1?6:15);
                        if(r.Count==0) score+=variant%3==2?0:26;
                        for(int i=0;i<r.Count;i++)
                        {
                            if(r.IsIceCube(i)) score-=(variant%4)*12;
                            if(i>0 && r.At(i)!=r.At(i-1)) score-=12;
                        }
                    }
                    frontier.Add(new SearchNode{Board=next,Parent=node,Action=move,Score=score,
                        Sequence=++seq,Depth=node.Depth+1});
                }
            }
            return null;
        }
    }

    public sealed partial class GameScreen
    {
        static void CheckSave(bool pass,string what)
        {
            if(!pass) throw new Exception("Save probe: "+what);
        }

        public static void ProbeMechanics()
        {
            if(Application.productName!="SaveProbe" || Application.companyName!="SortStreakQA")
                throw new Exception("Isolated SaveProbe project required");
            int passed=0,filled=0,afterFill=0;
            var seen=new HashSet<string>();
            using(var filledFile=new System.IO.StreamWriter("AfterFill.tsv"))
            using(var file=new System.IO.StreamWriter("MechanicSolutions.tsv"))
            foreach(var item in new SkillBoardCatalog().Mechanics)
            {
                if(!seen.Add(item.uid)) continue;
                var b=VerifiedBoard.FromSnapshot(item.board);
                var order=new List<int>();
                for(int i=0;i<b.Count;i++) order.Add(i);
                string original=b.StateKey();
                var fill=b.ChooseFill(order,false,!string.IsNullOrEmpty(item.source));
                if(fill!=null)
                {
                    var hints=new Dictionary<string,Board.SegmentMove>();
                    CheckSave(ReadFillHints(item.uid,item.board,hints) && hints.ContainsKey(fill.result.StateKey()),"fill guide "+item.uid);
                    CheckSave(fill.result.Cups>0 && b.StateKey()==original && !fill.result.CanUndo,"fill integrity");
                    var replay=b.BuildFill(fill.slot,fill.reveal,fill.seed);
                    CheckSave(replay.result.StateKey()==fill.result.StateKey(),"seed replay");
                    filled++;
                    var result=fill.result.Solve(50000,800,out var rest,out _);
                    for(int trial=0;trial<8 && result!=VerifiedSearchStatus.Solved;trial++)
                    {
                        rest=fill.result.ProbeFillPath(trial);
                        if(rest!=null) result=VerifiedSearchStatus.Solved;
                    }
                    if(result==VerifiedSearchStatus.Solved)
                    {
                        foreach(var m in rest)
                            CheckSave(fill.result.Execute(m)==VerifiedMoveStatus.Applied,"after fill "+item.uid);
                        CheckSave(fill.result.Won,"finish after fill "+item.uid);
                        filledFile.WriteLine(item.uid+"\t"+fill.slot+"\t"+fill.seed+"\t"+fill.reveal+"\t"+
                            string.Join(";",rest.ConvertAll(m=>m.Source+","+m.StartIndex+","+m.Destination)));
                        filledFile.Flush();
                        afterFill++;
                    }
                    else Debug.Log("AFTER_FILL_UNVERIFIED "+item.level+" "+item.uid+" "+result);
                }
                var path=new List<Board.SegmentMove>();
                var status=VerifiedSearchStatus.Solved;
                if(item.guide!=null && item.guide.Length>0)
                    foreach(var step in item.guide) path.Add(step.Move);
                else status=b.Solve(150000,9000,out path,out _);
                var steps=new List<string>();
                if(status==VerifiedSearchStatus.Solved)
                {
                    foreach(var m in path)
                    {
                        string before=b.StateKey();
                        CheckSave(b.Execute(m)==VerifiedMoveStatus.Applied && b.Undo() && before==b.StateKey(),"undo "+item.uid);
                        CheckSave(b.Execute(m)==VerifiedMoveStatus.Applied,"move "+item.uid);
                        steps.Add(m.Source+","+m.StartIndex+","+m.Destination);
                    }
                    CheckSave(b.Won,item.uid);
                    passed++;
                }
                file.WriteLine(item.uid+"\t"+status+"\t"+string.Join(";",steps));
                file.Flush();
            }
            Debug.Log("MECHANICS_SOLVED="+passed+"/"+seen.Count+" FILL_OK="+filled+" AFTER_FILL="+afterFill);
            CheckSave(passed==240,"mechanics coverage");
        }

        public static void ProbeSpecialBoards()
        {
            if(Application.productName!="SaveProbe" || Application.companyName!="SortStreakQA")
                throw new Exception("Isolated SaveProbe project required");
            int solved=0;
            using(var file=new System.IO.StreamWriter("SpecialSolutions.tsv"))
            for(int bank=0;bank<2;bank++)
            {
                int number=0;
                foreach(var item in SkillBoardCatalog.SpecialBank(bank))
                {
                    number++;
                    var board=VerifiedBoard.FromSnapshot(item.board);
                    CheckSave(board.HasValidConfiguration(),item.uid);
                    var status=VerifiedSearchStatus.Solved;
                    List<Board.SegmentMove> path;
                    if(item.guide!=null && item.guide.Length>0)
                        path=new List<Board.SegmentMove>(Array.ConvertAll(item.guide,s=>new Board.SegmentMove(s.source,s.cut,s.destination)));
                    else status=board.Solve(100000,1500,out path,out _);
                    var moves=new List<string>();
                    if(status==VerifiedSearchStatus.Solved)
                    {
                        foreach(var move in path)
                        {
                            CheckSave(board.Execute(move)==VerifiedMoveStatus.Applied,item.uid);
                            moves.Add(move.Source+","+move.StartIndex+","+move.Destination);
                        }
                        CheckSave(board.Won,item.uid);
                        solved++;
                    }
                    file.WriteLine(bank+"\t"+number+"\t"+item.uid+"\t"+status+"\t"+string.Join(";",moves));
                    file.Flush();
                }
            }
            Debug.Log("SPECIAL_SOLVED="+solved+"/358");
            CheckSave(solved==358,"special boards");
        }

        public static void ProbeSaves()
        {
            if(Application.productName!="SaveProbe" || Application.companyName!="SortStreakQA")
                throw new Exception("Isolated SaveProbe project required");
            string all="{\"mode\":\"all\",\"every\":3,\"max_per_day\":4}";
            foreach(string raw in new[]{"default","","{}","[]","{bad}",all.Replace("all","normal"),
                all.Replace("3","0"),all.Replace("3","-1"),all.Replace("3","1.5"),all.Replace("3","true"),
                all.Replace("3","\"3\""),all.Replace("4","0"),"{\"mode\":\"all\",\"every\":3}",all.Replace("3","1e999")})
                CheckSave(CoinRule.Parse(raw).mode==null,"invalid "+raw);
            var custom=CoinRule.Parse(all.Replace("all","hard").Replace("3","7").Replace("4","9"));
            CheckSave(custom.mode=="hard" && custom.every==7 && custom.maxPerDay==9,"custom");
            var b=new CoinBonus();
            for(int i=1;i<=40;i++)
            {
                var a=b.Preview("A",i,"Normal",CoinRule.All);
                CheckSave(a.doubleCoins==(i==13 || i==17 || i==21 || i==25),"all "+i);
                b.Enter(a);b.Enter(a);
                b.Complete(i,true);b.Complete(i,true);
            }
            CheckSave(b.rewarded==4 && b.allCount==28,"all cap");
            b=default;
            for(int i=13;i<=32;i++)
            {
                var a=b.Preview("A",i,i%2==0?" Hard ":"super_hard",CoinRule.Hard);
                CheckSave(a.doubleCoins==(i==14 || i==20 || i==26),"hard "+i);
                b.Enter(a);b.Complete(i,true);
            }
            CheckSave(b.hardCount==10 && b.rewarded==3,"hard cap");
            var c=b.Preview("B",33,"normal",default,true);
            CheckSave(c.expose && !c.doubleCoins && !b.Preview("B",33,"normal",default).expose && b.date=="A","control");
            b.Enter(b.Preview("B",33,"normal",CoinRule.All));
            b.Day("C");
            var old=b.Preview("C",33,"hard",default);
            CheckSave(old.date=="B" && old.doubleCoins,"retained");
            b.Complete(33,true);
            CheckSave(b.rewarded==0 && b.lastClaimed==33,"midnight");
            b.last=new CoinAssignment{level=12,doubleCoins=true,date="C"};
            CheckSave(b.Preview("C",12,"normal",default).doubleCoins,"legacy");
            Debug.Log("COIN_RULE_PASS invalid=14 all hard control legacy midnight");
            PlayerPrefs.DeleteAll();
            PlayerPrefs.SetString(CoinRuleKey,all);
            PlayerPrefs.SetInt(RewardKey,1200);
            var screen=new GameObject().AddComponent<GameScreen>();
            screen.EnsureFlow();
            screen.EnsureUnifiedCampaignLoaded();
            var catalog=screen.SkillCatalog;
            var map=new Dictionary<string,Board.SegmentMove>();
            var tested=new HashSet<string>();
            for(int i=1;i<=125;i++)
            for(int lv=0;lv<=5;lv++)
            {
                var entry=catalog.Resolve(i,lv);
                var actual=catalog.Materialize(entry,screen.mainExpansion.levels[i-1]);
                if(tested.Add(entry.uid)) CheckSave(CampaignCatalog.Replay(actual,map)=="PASS","imported guide "+entry.uid);
            }
            CheckSave(tested.Count==392,"guide coverage");
            Debug.Log("GUIDE_PASS imported=392");
            PlayerPrefs.SetString("SortStreak.AB.special_level2.0","yes");
            foreach(bool reduced in new[]{false,true})
            {
                int coins=0,undos=0,hints=0,ropes=0;
                for(int roll=0;roll<100;roll++)
                {
                    var prize=SpecialChallenge.Roll(roll,reduced);
                    coins+=prize.coins;undos+=prize.undo;hints+=prize.hint;ropes+=prize.rope;
                }
                CheckSave(reduced ? coins==42000 && undos==45 && hints==50 && ropes==5 :
                    coins==12000 && undos==120 && hints==80 && ropes==20,"reward distribution");
            }
            var existing=new SpecialChallenge{offer=17};
            existing.Resolve(18,true,true);
            CheckSave(existing.phase==SpecialChallenge.Phase.Idle && existing.offer==0 && existing.nextSlot==0,"normal resume");
            for(int turn=0;turn<404;turn++)
            {
                existing.offer=17+5*turn;
                existing.Resolve(existing.offer+1,false,true);
                int expectedBank=turn%2;
                CheckSave(existing.bank==expectedBank && existing.number==1+turn/2%(expectedBank==0?200:158),"bank loop");
                existing.phase=SpecialChallenge.Phase.Idle;
                existing.completed++;
            }
            Debug.Log("SPECIAL_RULES_PASS rolls=200 turns=404");
            CheckSave(!SpecialChallenge.Anchor(16,"",false) && SpecialChallenge.Anchor(17,"",false) &&
                SpecialChallenge.Anchor(22,"garbage",false) && !SpecialChallenge.Anchor(22,"",true) &&
                SpecialChallenge.Anchor(27,"27_10",false) && !SpecialChallenge.Anchor(17,"27_10",false) &&
                SpecialChallenge.Anchor(12," 02_5 ",false),"special timing");
            for(int i=0;i<25;i++)
            {
                screen.LoadMainExpansion(i);
                CheckSave(screen.activeUid!=null && screen.TracksSkill,"active board "+i);
                if(i==7)
                {
                    string uid=screen.activeUid;
                    for(int restart=1;restart<=4;restart++)
                    {
                        screen.RestartCurrentVerifiedLevel();
                        CheckSave(screen.ledger.Current.skill.restarts==restart && screen.ledger.Current.skill.dirty,"restart");
                        if(restart<4) CheckSave(screen.activeUid==uid,"early downgrade");
                    }
                    var lower=catalog.Downgrade(8,screen.ledger.Current.skill.level);
                    CheckSave(lower!=null && screen.activeUid==lower.uid,"restart downgrade");
                    PlayerPrefs.SetInt(RewardKey,1200);
                    screen.OpenRibbonOffer();
                    screen.BuyRibbon(false);
                    CheckSave(screen.verifiedPreview.AddedRopes==1 && screen.Economy.Balance==0,"buy ribbon");
                    screen.ledger=CampaignLedger.Open();
                    screen.LoadMainExpansion(i);
                    CheckSave(screen.verifiedPreview.AddedRopes==1 && screen.ownedRibbons==1 && screen.Economy.Balance==0,"ribbon reload");
                    screen.UndoVerifiedMove();
                    CheckSave(screen.availableRibbons==1 && screen.ledger.Current.skill.ropes==1,"voucher after undo");
                    Debug.Log("RIBBON_PASS charge=1200 reload undo restart=4");
                }
                int id=i+1;
                bool doubled=id==13 || id==17 || id==21 || id==25;
                CheckSave(screen.coinRound.doubleCoins==doubled,"live bonus "+id);
                foreach(var step in screen.PlayingLevel.guide)
                {
                    screen.Launch(step.source,step.cut,step.destination,null);
                    screen.StepMotion(Time.unscaledTime+12);
                    screen.verifiedFlightEnd=0;
                }
                int expected=screen.verifiedPreview.Goal*(doubled ? 20 : 10)+(id%10==0?30:0)+(id==25?100:0);
                CheckSave(screen.verifiedPreview.Won && !screen.saveFault && screen.finishCoins==expected &&
                    screen.ledger.Current.skill.lastWon==id && screen.Progress.NextIndex==id,"win "+id);
                if(id==17 || id==22) CheckSpecial(screen,id);
                else CheckSave(!screen.HasSpecial(id+1),"unexpected special "+id);
            }
            CheckSave(screen.ledger.Current.bonus.rewarded==4,"live quota");
            Debug.Log("SAVE_FLOW_PASS levels=25 bonus=4");
            CheckSave(screen.Experiments.Tag("user_level_v1")==screen.ledger.Current.skill.Tag &&
                screen.Experiments.Tag("ztime_v1")==screen.ledger.Current.skill.ztime.ToString(),"local tags");
            CheckAdaptive(screen);
            PlayerPrefs.SetInt(RewardKey,400);
            PlayerPrefs.SetInt(RewardEconomy.UndoStock,3);
            var firstMove=screen.PlayingLevel.guide[0];
            for(int n=0;n<5;n++)
            {
                screen.Launch(firstMove.source,firstMove.cut,firstMove.destination,null);
                screen.StepMotion(Time.unscaledTime+12);
                screen.verifiedFlightEnd=0;
                screen.UndoVerifiedMove();
                screen.ledger=CampaignLedger.Open();
                screen.LoadMainExpansion(14);
                CheckSave(screen.Economy.Undos==Math.Max(2-n,0) && screen.Economy.Balance==(n<3 ? 400 : 0)
                    && screen.verifiedPreview.Moves==(n==4?1:0),"undo inventory "+n);
            }
            Debug.Log("UNDO_PASS stock=3 price=400 insufficient reload");
            CheckMechanicFlow(screen);
        }

        public static void ProbeGenerated()
        {
            if(Application.productName!="SaveProbe" || Application.companyName!="SortStreakQA")
                throw new Exception("Isolated SaveProbe required");
            var gen=new CampaignGenerator();
            var moves=new Dictionary<string,Board.SegmentMove>();
            var unique=new HashSet<string>();
            for(int i=201;i<=1201;i++)
            {
                int id=i==1201?999999:i;
                var lv=gen.Generate(id);
                int kind=CampaignGenerator.Kind(id);
                int steps=lv.guide.Length;
                CheckSave(kind==4 ? steps>=56 : kind==3 ? steps>=43 && steps<=55 : steps>=29 && steps<=42,"difficulty "+id);
                foreach(var r in lv.board.Queue)
                    CheckSave(r.Retire || new HashSet<int>(r.Flowers).Count>=2,"unmixed "+id);
                if(i<=300)
                {
                    var rng=new System.Random(id);
                    int wins=0;
                    for(int trial=0;trial<10;trial++)
                    {
                        var play=VerifiedBoard.FromSnapshot(lv.board);
                        for(int m=0;m<steps*2 && !play.Won;m++)
                        {
                            var options=new List<Board.SegmentMove>(play.MovesAvailable());
                            if(options.Count==0) break;
                            play.Execute(options[rng.Next(options.Count)]);
                        }
                        if(play.Won) wins++;
                    }
                    CheckSave(wins==0,"random clear "+id);
                }
                string result=CampaignCatalog.Replay(lv,moves);
                CheckSave(result=="PASS" && unique.Add(VerifiedBoard.FromSnapshot(lv.board).StateKey()),id+" "+result);
                if(i%25==1) CheckSave(JsonUtility.ToJson(lv)==JsonUtility.ToJson(gen.Generate(id)),"unstable "+id);
            }
            Debug.Log("GENERATED_REPLAY_PASS "+unique.Count);
            PlayerPrefs.DeleteAll();
            for(int i=1;i<200;i++) PlayerPrefs.SetInt(CampaignProgress.ClearKey(i),1);
            var g=new GameObject().AddComponent<GameScreen>();
            g.EnsureFlow();
            g.EnsureUnifiedCampaignLoaded();
            for(int id=200;id<=225;id++)
            {
                g.LoadMainExpansion(id-1);
                if(id>200) CheckSave(g.TryVerifiedGuide(out _) || CampaignCatalog.VisibleHint(g.verifiedPreview,out _),"hint "+id);
                int n=0;
                foreach(var step in g.PlayingLevel.guide)
                {
                    g.Launch(step.source,step.cut,step.destination,null);
                    g.StepMotion(Time.unscaledTime+12);
                    g.verifiedFlightEnd=0;
                    if(id==201 && ++n==4)
                    {
                        string key=g.verifiedPreview.StateKey();
                        g.ledger=CampaignLedger.Open();
                        g.LoadMainExpansion(id-1);
                        CheckSave(g.verifiedPreview.StateKey()==key,"generated restore");
                    }
                }
                CheckSave(g.verifiedPreview.Won && g.NextUnifiedLevelIndex()==id,"frontier "+id);
                if(id>200) CheckSave(!g.worldPrizePending && g.chapterCompleted==(id%10==0),"reward "+id);
            }
            int saved=g.Economy.Balance;
            g.LoadMainExpansion(200);
            g.verifiedEventColor=-1; // Isolate first-clear payout from recurring event gifts.
            foreach(var step in g.PlayingLevel.guide)
            {
                g.Launch(step.source,step.cut,step.destination,null);
                g.StepMotion(Time.unscaledTime+12);
                g.verifiedFlightEnd=0;
            }
            CheckSave(g.verifiedPreview.Won && g.Economy.Balance==saved && g.NextUnifiedLevelIndex()==225 && g.finishCoins==0,"replay won="+g.verifiedPreview.Won+" wallet="+saved+"/"+g.Economy.Balance+" frontier="+g.NextUnifiedLevelIndex()+" payout="+g.finishCoins);
            g.OpenTestPicker();
            foreach(int id in new[]{201,204,206,209,210})
            {
                g.LoadTestLevel(id);
                CheckSave(g.UseFill(),"generated Fill "+id);
            }
            CheckSave(g.Economy.Balance==saved && g.NextUnifiedLevelIndex()==225,"test isolation");
            Debug.Log("GENERATED_FLOW_PASS");
        }

        public static void ProbeMechanicFlow()
        {
            if(Application.productName!="SaveProbe" || Application.companyName!="SortStreakQA")
                throw new Exception("Isolated SaveProbe required");
            PlayerPrefs.DeleteAll();
            var screen=new GameObject().AddComponent<GameScreen>();
            screen.EnsureFlow();
            screen.EnsureUnifiedCampaignLoaded();
            CheckMechanicFlow(screen);
        }

        static void CheckMechanicFlow(GameScreen g)
        {
            CheckOriginalFillExamples();
            const string ab="SortStreak.AB.";
            void Load(int id,int skill,string prop)
            {
                for(int i=1;i<=200;i++) PlayerPrefs.SetInt(CampaignProgress.ClearKey(i),i<id?1:0);
                g.InvalidateProgressCache();
                PlayerPrefs.SetString(ab+"prop_replace",prop);
                g.ledger.Commit(new CampaignLedger.Snapshot{skill=new PlayerSkill{level=skill,lastWon=id-1}});
                g.LoadMainExpansion(id-1);
            }
            PlayerPrefs.SetString(ab+"frozen_gameplay","yes");
            PlayerPrefs.SetString(ab+"sunlight_gameplay","yes");
            PlayerPrefs.SetString(ab+"hard_up","no");
            PlayerPrefs.SetInt(DailyEaseKey,0);
            PlayerPrefs.SetInt(RewardKey,800);
            PlayerPrefs.SetInt(RewardEconomy.FillGranted,0);
            PlayerPrefs.SetInt(RewardEconomy.FillStock,0);
            Load(26,2,"hint");
            CheckSave(g.CountBoardIce()>0 && g.sunColor==-1 && g.Economy.Fills==1 && g.fillActive,"frozen entry");
            var first=g.PlayingLevel.guide[0];
            g.Launch(first.source,first.cut,first.destination,null);
            g.StepMotion(Time.unscaledTime+12);
            g.verifiedFlightEnd=0;
            CheckSave(g.UseFill() && g.Economy.Fills==0 && g.Economy.Balance==800 && !g.verifiedPreview.CanUndo &&
                g.ledger.Current.skill.dirty && g.ledger.Current.skill.fills==1,"first Fill");
            string after=g.verifiedPreview.StateKey();
            PlayerPrefs.SetString(ab+"frozen_gameplay","no");
            PlayerPrefs.SetString(ab+"prop_replace","no");
            g.ledger=CampaignLedger.Open();
            g.LoadMainExpansion(25);
            CheckSave(g.verifiedPreview.StateKey()==after && !g.verifiedPreview.CanUndo && g.replacedProp=="hint" &&
                g.Economy.Fills==0 && g.Economy.Balance==800,"fill restore");
            Load(41,3,"undo");
            CheckSave(g.sunColor==4 && g.sunIce && g.sunFruit && g.sunBasket,"Sunlight 41");
            CheckSave(g.UseFill() && g.Economy.Balance==0 && g.verifiedPreview.Cups>0,"paid fill");
            for(int i=0;i<g.verifiedPreview.Count;i++) CheckSave(g.verifiedPreview.Get(i)?.FrozenPot!=true,"thaw all");
            after=g.verifiedPreview.StateKey();
            g.ledger=CampaignLedger.Open();
            g.LoadMainExpansion(40);
            CheckSave(!g.UseFill() && g.verifiedPreview.StateKey()==after && g.Economy.Balance==0,"no funds");
            PlayerPrefs.SetString(ab+"frozen_gameplay","yes");
            Load(41,3,"no");
            CheckSave(g.sunColor==4 && !g.UseFill(),"sun priority");
            Load(41,1,"no");
            CheckSave(g.sunColor==-1 && g.variantUid!=null,"skipped sunlight falls through to frozen");
            Load(26,2,"hint");
            var level=g.PlayingLevel;
            foreach(var step in level.guide)
            {
                var plan=g.verifiedPreview.ChooseFill(g.verifiedOrder,false,false);
                if(plan!=null && plan.result.Won) break;
                g.Launch(step.source,step.cut,step.destination,null);
                g.StepMotion(Time.unscaledTime+12);
                g.verifiedFlightEnd=0;
            }
            PlayerPrefs.SetInt(RewardKey,800);
            CheckSave(g.UseFill() && g.verifiedPreview.Won && g.Progress.NextIndex==26 &&
                g.Economy.Balance==g.finishCoins && CampaignLedger.Open().Current.round.id==0,"final fill transaction");
            PlayerPrefs.SetInt(RewardEconomy.FillStock,1);
            Load(26,2,"undo");
            CheckSave(g.UseFill(),"first action fill");
            g.ledger=CampaignLedger.Open();
            g.LoadMainExpansion(25);
            int remaining=200;
            while(!g.verifiedPreview.Won && --remaining>0)
            {
                CheckSave(g.TryVerifiedGuide(out var m),"no hint after fill "+remaining);
                g.Launch(m.Source,m.StartIndex,m.Destination,null);
                g.StepMotion(Time.unscaledTime+12);
                g.verifiedFlightEnd=0;
            }
            CheckSave(g.verifiedPreview.Won && !g.saveFault && g.Progress.NextIndex==26,"finish via fill guides");
            Debug.Log("FILL_HINT_PASS restore to victory moves="+(200-remaining));
            Debug.Log("MECHANIC_FLOW_PASS Frozen Sunlight Fill free paid final resume A/B");
        }

        // Original cases from gameplay/juice_sort/core/_selftest_juice_complete_column.gd.
        static void CheckOriginalFillExamples()
        {
            VerifiedBoard.Rope R(int cap,int target,params int[] colors)=>new VerifiedBoard.Rope(cap,target,colors);
            var b=new VerifiedBoard(2,new[]{R(2,1,1),R(2,0,0,1),R(2,2,1,2),R(2,0,0,3)},R(2,1,1));
            var plan=b.ChooseFill(new List<int>{0,1,2,3},false,false);
            CheckSave(plan!=null && plan.slot!=0,"skip dead first column");
            b=new VerifiedBoard(2,new[]{new VerifiedBoard.Rope(2,1,new[]{1,1},new[]{0}),R(2,0,0)},R(2,0,0,0));
            plan=b.ChooseFill(new List<int>{0,1},false,false);
            CheckSave(plan!=null && plan.reveal && plan.slot==0 && plan.result.Won,"hidden fallback");
            b=new VerifiedBoard(2,new[]{R(3,0),R(3,1,0,0),new VerifiedBoard.Rope(3,1,new[]{0,0,2},new[]{0,1})},R(3,2,2,2,3));
            CheckSave(b.BuildFill(0,false,42)==null && b.BuildFill(0,true,42)?.result.Cups==1,"hidden external");
            b=new VerifiedBoard(8,new[]{R(2,0),R(2,1,0),new VerifiedBoard.Rope(2,1,new[]{0},new[]{0},
                VerifiedBoard.LockCondition.CollectCount,0,1)});
            CheckSave(b.BuildFill(0,true,42)==null && b.BuildFill(2,true,42)==null,"locked source and target");
            b=new VerifiedBoard(8,new[]{R(3,0,1,0,1),R(3,1,0,1,0)});
            CheckSave(b.BuildFill(0,false,42)?.result.Cups==2,"full exchange");
            b=new VerifiedBoard(2,new[]{R(2,1,1),R(2,0,0,1),R(2,2,2)},R(2,1,1));
            CheckSave(b.ChooseFill(new List<int>{0,1,2},false,false)?.slot==0,"dead fallback");
            b=new VerifiedBoard(8,new[]{new VerifiedBoard.Rope(3,0,new[]{0,0,1},iceIndices:new[]{2}),
                R(3,1,1,1,2),R(3,2,2,2,0),R(3,-1,1)});
            plan=b.BuildFill(0,false,42);
            CheckSave(plan!=null && plan.result.Cups>=1,"ice displacement");
            b=new VerifiedBoard(2,new[]{R(4,2,2,2,2),R(4,0,0,0,0),new VerifiedBoard.Rope(4,-1,new[]{2},iceIndices:new[]{0})});
            CheckSave(b.BuildFill(0,false,42)?.result.Cups==1,"ice source");
            Debug.Log("FILL_ORIGINAL_PASS examples=8");
        }

        static void CheckSpecial(GameScreen screen,int id)
        {
            int bank=id==17?0:1;
            CheckSave(screen.HasSpecial(id+1),"missing offer");
            string skill=JsonUtility.ToJson(screen.ledger.Current.skill);
            int coins=screen.Economy.Balance,hints=screen.Economy.Hints,vouchers=screen.Economy.Vouchers;
            int streak=PlayerPrefs.GetInt(WinStreakKey),undo=screen.Economy.Undos;
            void Reload()
            {
                screen.ledger=CampaignLedger.Open();
                screen.PlayNext(id);
                CheckSave(screen.SpecialPlaying && !screen.TracksSkill && screen.rankEvent==null &&
                    screen.ledger.Current.special.bank==bank && screen.ledger.Current.special.number==1,"bank "+bank);
            }
            Reload();
            int moves=0;
            foreach(var step in screen.PlayingLevel.guide)
            {
                screen.Launch(step.source,step.cut,step.destination,null);
                screen.StepMotion(Time.unscaledTime+12);
                screen.verifiedFlightEnd=0;
                if(++moves==3)
                {
                    Reload();
                    CheckSave(screen.verifiedPreview.Moves==3,"resume special");
                }
            }
            var s=screen.ledger.Current.special;
            CheckSave(s.phase==SpecialChallenge.Phase.WinPending && screen.verifiedPreview.Won &&
                screen.Economy.Balance==coins && screen.Progress.NextIndex==id,"special win "+id);
            Reload();
            CheckSave(screen.verifiedPreview.Won,"won board resume");
            screen.FinalizeSpecial();
            Reload();
            var p=s.prize;
            CheckSave(screen.ledger.Current.special.prize.Equals(p) && JsonUtility.ToJson(screen.ledger.Current.skill)==skill &&
                PlayerPrefs.GetInt(WinStreakKey)==streak+1,"frozen reward");
            screen.ClaimSpecial(s.instance,3);
            screen.ClaimSpecial("invalid",1);
            CheckSave(screen.SpecialPlaying,"invalid claim");
            if(bank==1)
            {
                screen.specialAd=s.instance;
                screen.FinishSpecialAd(s.instance,false);
                CheckSave(screen.SpecialPlaying,"cancelled");
                screen.specialAd=s.instance;
                screen.FinishSpecialAd(s.instance,true);
                screen.FinishSpecialAd(s.instance,true);
            }
            else screen.ClaimSpecial(s.instance,1);
            int m=bank+1;
            CheckSave(!screen.SpecialPlaying && screen.InCampaign && screen.Progress.NextIndex==id &&
                screen.Economy.Balance==coins+p.coins*m && screen.Economy.Hints==hints+p.hint*m &&
                screen.Economy.Vouchers==vouchers+p.rope*m && PlayerPrefs.GetInt(RewardEconomy.UndoStock)==undo+p.undo*m &&
                CampaignLedger.Open().Current.special.completed==m,"special claim "+id);
            Debug.Log("SPECIAL_FLOW_PASS after="+id+" bank="+bank+" x"+m);
        }

        static void CheckAdaptive(GameScreen screen)
        {
            for(int i=15;i<=25;i++) PlayerPrefs.SetInt(CampaignProgress.ClearKey(i),0);
            screen.InvalidateProgressCache();
            var catalog=screen.SkillCatalog;
            var rules=screen.Experiments;
            var start=catalog.Resolve(15,2);
            var easier=catalog.Downgrade(15,2);
            var harder=catalog.Upgrade(15,2,2);
            CheckSave(start!=null && easier!=null && harder!=null,"test candidates");
            void Fresh(int streak,int prop)
            {
                PlayerPrefs.SetInt(WinStreakKey,streak);
                screen.ledger.Commit(new CampaignLedger.Snapshot{skill=new PlayerSkill{
                    level=2,lastWon=14,lastProp=prop,dailyDate="yesterday",dailyRounds=18}});
                screen.LoadMainExpansion(14);
            }
            PlayerPrefs.SetInt(DailyEaseKey,1);
            PlayerPrefs.SetString("SortStreak.AB.hard_up","new3");
            Fresh(10,0);
            CheckSave(screen.activeUid==easier.uid && screen.ledger.Current.skill.dailyDowngrade==15 &&
                screen.ledger.Current.skill.dailyRounds==1,"daily priority");
            PlayerPrefs.SetInt(DailyEaseKey,0);
            PlayerPrefs.DeleteKey(CoinRuleKey);
            screen.ledger=CampaignLedger.Open();
            screen.LoadMainExpansion(14);
            CheckSave(screen.activeUid==easier.uid && screen.ledger.Current.skill.dailyRounds==1 &&
                screen.coinRound.doubleCoins,"freeze after group change");
            Fresh(9,0);
            CheckSave(screen.activeUid==start.uid,"streak before threshold");
            Fresh(10,14);
            CheckSave(screen.activeUid==harder.uid,"streak upgrade");
            PlayerPrefs.SetString("SortStreak.AB.hard_up","new2");
            Fresh(12,10);
            CheckSave(screen.activeUid==start.uid,"recent prop");
            Fresh(0,9);
            CheckSave(screen.activeUid==harder.uid,"outside five");
            var events=new List<string>();
            rules.OnExposure+=(k,v)=>events.Add(k);
            rules.Activate(new[]{
                new CampaignExperiments.Group{key="content_sg||level||1_2",value="group",candidates=new[]{
                    new CampaignExperiments.Patch{chapterIndex=1,levelIndex=15,levelUserTags="default",difficultyType="Normal"},
                    new CampaignExperiments.Patch{chapterIndex=1,levelIndex=15,levelUserTags="user_level_v1:lv2,lv3",levelUniqueId=harder.uid},
                    new CampaignExperiments.Patch{chapterIndex=1,levelIndex=26},
                    new CampaignExperiments.Patch{chapterIndex=3,levelIndex=1}}},
                new CampaignExperiments.Group{key="content_sg||level||1_1",value="group",candidates=new[]{
                    new CampaignExperiments.Patch{chapterIndex=1,levelIndex=15,levelUniqueId=easier.uid}}}
            });
            CheckSave(rules.patches.Count==1 && catalog.Resolve(15,2).uid==harder.uid &&
                catalog.Resolve(15,2).kind=="hard" && catalog.Resolve(15,1).kind=="normal" &&
                catalog.Resolve(15,1,true)==null && events.Count==0,"overlap patch and strict selection");
            rules.EnterChapter(1);
            rules.EnterChapter(1);
            CheckSave(events.Count==2 && events[0].EndsWith("1_1"),"exposure order");
            Debug.Log("ADAPTIVE_PASS daily priority resume hard_up patch tags exposure");
        }
    }
}
#endif
