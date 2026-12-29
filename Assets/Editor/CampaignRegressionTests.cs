using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SortStreak
{
    [InitializeOnLoad]
    public static class CampaignRegressionTests
    {
        const string Smoke = "SortStreak.CampaignSmoke";
        static CampaignRegressionTests()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Smoke, false)) return;
                SessionState.SetBool(Smoke, false);
                EditorApplication.delayCall += RunScene;
            };
        }

        static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        [MenuItem("Tools/Sort Streak/Campaign/Run Regression Tests")]
        public static void Validate()
        {
            CampaignGuideAudit.Validate();
            TestEconomy();
            var bank = JsonUtility.FromJson<GameScreen.MainExpansionBank>(
                Resources.Load<TextAsset>("Levels/UnifiedCampaign").text);
            Require(CampaignCatalog.Valid(bank) && bank.levels.Length == 200, "Imported bank");
            var steps = new Dictionary<string, Board.SegmentMove>();
            foreach (var level in bank.levels)
            {
                Require(CampaignCatalog.Replay(level, steps) == "PASS", "Imported guide " + level.id);
                var b = VerifiedBoard.FromSnapshot(level.board);
                string key = b.StateKey();
                Require(b.Execute(level.guide[0].Move) == VerifiedMoveStatus.Applied && b.Undo() &&
                    b.StateKey() == key, "Undo " + level.id);
                foreach (var g in level.guide)
                    Require(b.ExecuteTracked(g.Move, out _) == VerifiedMoveStatus.Applied, "Tracked " + level.id);
                Require(b.Won, "Win " + level.id);
            }
            var stuck = new VerifiedBoard(2, new[] {
                new VerifiedBoard.Rope(2, 1, new[] { 0, 1 }),
                new VerifiedBoard.Rope(2, 0, new[] { 1 })
            });
            Require(stuck.Execute(new Board.SegmentMove(0, 1, 1)) == VerifiedMoveStatus.Applied &&
                stuck.ApplyDeadlockRopeGrant(4) == VerifiedMoveStatus.Applied &&
                stuck.Undo() && stuck.Count == 3 && stuck.AddedRopes == 1, "Persistent deadlock grant");
            Board.SegmentMove? first = null;
            foreach (int hidden in new[] { 1, 2 })
            {
                var masked = new VerifiedBoard(2, new[] {
                    new VerifiedBoard.Rope(3, 0, new[] { hidden, 0 }, new[] { 0 }),
                    new VerifiedBoard.Rope(3, 1, new[] { 0 }),
                    new VerifiedBoard.Rope(3, 2, new int[0]) });
                Require(CampaignCatalog.VisibleHint(masked, out var candidate), "Visible move");
                Require(!first.HasValue || first.Value.Equals(candidate), "Hidden color changed hint");
                first = candidate;
            }
            bank.levels[1].id = 1;
            Require(!CampaignCatalog.Valid(bank), "Duplicate ID");
            // Never touch real PlayerPrefs during regression tests.
            var data = new Dictionary<string, int> { {"SortStreak.Stage", 386},
                {"SortStreak.Completed.Main.0", 1}, {"wallet", 190}, {"gift", 5} };
            Func<string, int> read = k => data.TryGetValue(k, out var n) ? n : 0;
            int saves = 0;
            Func<int, bool> win = id => CampaignProgress.AwardFirstClear(CampaignProgress.ClearKey(id),
                "wallet", read, (k, v) => data[k] = v, () => saves++);
            for (int i = 0; i <= 200; i++)
            {
                var progress = new CampaignProgress(200, read);
                Require(progress.Cleared == i && progress.NextIndex == i &&
                    progress.Complete == (i == 200), "Progress " + i);
                int scene = StoryProgress.CurrentScene(200, i);
                Require(scene == Math.Min(7, i / 25) && StoryProgress.Unlocked(200, i, scene) ==
                    (i == 200 ? 25 : i % 25), "World " + i);
                if (i < 200) Require(win(i + 1) && !win(i + 1), "Replay " + i);
            }
            Require(saves == 200 && read("wallet") == 2190 && read("gift") == 5 &&
                read("SortStreak.Stage") == 386, "Rewards or legacy data");
            data.Remove(CampaignProgress.ClearKey(3));
            var gap = new CampaignProgress(200, read);
            Require(!gap.Complete && gap.NextIndex == 2 && gap.Cleared == 199, "Gap");
            Debug.Log("[Campaign] PASS imported guides, tracked wins, Undo, progression 0..200, gaps, replay and coins");
        }

        static void TestEconomy()
        {
            var data = new Dictionary<string,int>();
            var e = new RewardEconomy(k=>data.TryGetValue(k,out var v)?v:0,(k,v)=>data[k]=v,()=>{});
            data[RewardEconomy.HintStock]=RewardEconomy.InitialHints;
            data[RewardEconomy.Wallet]=400;
            for (int count=RewardEconomy.InitialHints-1;count>=0;count--)
                Require(e.ChargeHint() && e.Hints==count && e.Balance==400,"Hint stock first");
            Require(e.ChargeHint() && e.Balance==0 && e.Hints==0,"Exact hint price");
            data[RewardEconomy.Wallet]=399;
            Require(!e.ChargeHint() && e.Balance==399 && e.Hints==0,"Insufficient hint funds");
            data[RewardEconomy.Wallet] = 1199;
            int grants = 0;
            Func<bool> grant = () => { grants++; return true; };
            Require(!e.Purchase(1,0,false,grant) && grants==0 && e.Balance==1199,"Insufficient funds");
            data[RewardEconomy.Wallet] = 1200;
            Require(!e.Purchase(1,0,false,()=>false) && e.Balance==1200,"Failed grant");
            Require(e.Purchase(1,0,false,grant) && grants==1 && e.Balance==0 && e.Purchased(1)==1,"Exact price");
            data[RewardEconomy.Wallet] = 1200;
            Require(!e.Purchase(1,0,false,grant) && grants==1 && e.Balance==1200,"Duplicate confirmation");
            Require(!e.Purchase(1,1,false,grant) && e.Balance==1200 && grants==1,"One rope per level");
            Require(e.Purchase(3,0,false,grant) && e.Balance==0 && grants==2,"Another level can add a rope");
            var start = new DateTime(2026,12,29);
            for (int i=0;i<7;i++)
            {
                var date = start.AddDays(2*i);
                Require(e.Claim(date) && !e.Claim(date) && !e.Claim(date.AddDays(-1)), "Daily day "+i);
            }
            Require(e.Day==0 && e.Vouchers==1 && e.Balance==370,"7-day cycle");
            Require(!e.Purchase(1,1,true,grant) && e.Vouchers==1 && grants==2,"An owned rope cannot spend a voucher");
            Require(e.Purchase(2,0,true,grant) && e.Balance==370 && e.Vouchers==0 &&
                !e.Purchase(2,1,true,grant),"Voucher");
            int worlds=0,chapters=0;
            for (int i=1;i<=200;i++)
            {
                Require(e.Finish(i,i-1,out bool chapter,out bool world)>0,"First clear");
                if (world) worlds++;
                if (chapter) chapters++;
                Require(e.Finish(i,i,out _,out _)==0 && e.Purchased(i)==0,"Replay");
            }
            Require(worlds==8 && chapters==20 && e.Balance==3770,"Milestone totals");
            var textures = new HashSet<Texture2D>();
            for (int i=0;i<8;i++)
            {
                var tex = Resources.Load<Texture2D>("FruitSwipeArt/Sprites/UI/saga_world_"+i);
                Require(tex != null && textures.Add(tex),"Missing or repeated world");
            }
            Debug.Log("[Economy] PASS 1199/1200, duplicate, failed grant, second purchase, 7 days, voucher, 20 chapters, 8 worlds, 3400 campaign coins");
        }

        static void TestPurchase(GameScreen screen)
        {
            var data = new Dictionary<string,int> { {RewardEconomy.Wallet,2400} };
            var e = new RewardEconomy(k=>data.TryGetValue(k,out var v)?v:0,(k,v)=>data[k]=v,()=>{});
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var type=typeof(GameScreen);
            void Call(string name,params object[] args) => type.GetMethod(name,flags).Invoke(screen,args);
            type.GetField("economy",flags).SetValue(screen,e);
            Call("LoadMainExpansion",RewardEconomy.RopeUnlockLevel-1);
            var board=(VerifiedBoard)type.GetField("verifiedPreview",flags).GetValue(screen);
            Call("OpenRibbonOffer");
            Call("LeaveOverlay");
            Call("BuyRibbon",false);
            Require(e.Balance==2400 && board.AddedRopes==0,"Cancel");
            Call("OpenRibbonOffer");
            Call("BuyRibbon",false);
            Call("BuyRibbon",false);
            Require(e.Balance==1200 && board.AddedRopes==1,"First purchase");
            type.GetField("verifiedFlightEnd",flags).SetValue(screen,0f);
            Call("UndoVerifiedMove");
            Require(board.AddedRopes==1 && !board.CanUndo && e.Balance==1200,"Rope purchase is not an Undo step");
            Call("RestartCurrentVerifiedLevel");
            board=(VerifiedBoard)type.GetField("verifiedPreview",flags).GetValue(screen);
            Require(board.AddedRopes==1 && e.Balance==1200,"Retained after restart");
            Call("LoadMainExpansion",RewardEconomy.RopeUnlockLevel);
            board=(VerifiedBoard)type.GetField("verifiedPreview",flags).GetValue(screen);
            Require(board.AddedRopes==0 && e.Balance==1200,"Other level");
            Debug.Log("[Economy] Play Mode PASS cancel, first purchase, Undo, Restart, level isolation");
        }

        public static void StartBatchSmoke()
        {
            Validate();
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            SessionState.SetBool(Smoke, true);
            EditorApplication.isPlaying = true;
        }

        // Test presentation separately from the pure board replay, without writing player progress.
        static void TestMotion(GameScreen screen, GameScreen.MainExpansionBank bank)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var type = typeof(GameScreen);
            object Field(string name) => type.GetField(name, flags).GetValue(screen);
            void Call(string name, params object[] args) => type.GetMethod(name, flags).Invoke(screen, args);
            float Now() => Time.unscaledTime;
            var report = new System.Text.StringBuilder("level,step,slot,color,queue,refill,cascade,won\n");
            int collections = 0, cascades = 0, unlocks = 0, reveals = 0;
            foreach (var level in bank.levels)
            {
                Call("LoadMainExpansion", level.id - 1);
                var board = (VerifiedBoard)Field("verifiedPreview");
                var reference = VerifiedBoard.FromSnapshot(level.board);
                int index = 0;
                foreach (var g in level.guide)
                {
                    index++;
                    Require(reference.ExecuteTracked(g.Move, out var effects) == VerifiedMoveStatus.Applied, "Fixture");
                    Call("AttemptVerified",g.source,g.cut,g.destination);
                    Require(board.StateKey() == reference.StateKey(), "Motion state " + level.id);
                    if (effects.Collections.Length > 1) cascades++;
                    unlocks += effects.LocksOpened;
                    reveals += effects.FlowersRevealed;
                    var colors = (List<int>)Field("quotaColors");
                    foreach (var c in effects.Collections)
                    {
                        report.AppendLine(string.Join(",",level.id,index,c.Slot,c.Color,c.QueueIndex,
                            c.MaterializedRope,effects.Collections.Length > 1,board.Won));
                        collections++;
                    }
                    for (int k = 0; k < effects.Collections.Length; k++)
                        Require(colors[colors.Count - effects.Collections.Length + k] == effects.Collections[k].Color,
                            "Wrong basket " + level.id);
                    if (board.Won) Require((bool)Field("victoryPending"), "Early victory");
                    Call("StepMotion", Now() + 1f);
                    Require((int)Field("shownCups") == board.Cups && !(bool)Field("victoryPending"),
                        "Quota or victory " + level.id);
                }
                Require(board.Won, "Win " + level.id);
            }
            System.IO.Directory.CreateDirectory("Builds/QA130");
            System.IO.File.WriteAllText("Builds/QA130/collections.csv", report.ToString());
            foreach (int hz in new[] {60,120})
            {
                for (int k = 0; k < 50; ++k)
                {
                    Call("LoadMainExpansion",k);
                    var board = (VerifiedBoard)Field("verifiedPreview");
                    var steps = bank.levels[k].guide;
                    var first = steps[0];
                    var second = steps[1];
                    Call("AttemptVerified",first.source,first.cut,first.destination);
                    Call("RequestMove",second.source,second.cut,second.destination,null);
                    Require((bool)Field("pendingAction") && board.Moves == 1,"Buffer");
                    float end = (float)Field("verifiedFlightEnd");
                    Call("StepMotion",end - 1f/hz);
                    Require(board.Moves == 1,"Early move");
                    Call("StepMotion",end + 1f/hz);
                    Require(board.Moves == 2 && !(bool)Field("pendingAction"),"Move lost " + k);
                    Call("StepMotion",Now()+1f);
                    Call("UndoVerifiedMove");
                    Require(board.Moves == 1 && (int)Field("shownCups") == board.Cups, "Undo");
                    Call("RestartCurrentVerifiedLevel");
                    Require((int)Field("shownCups") == 0 && !(bool)Field("pendingAction"), "Restart");
                }
            }
            Call("LoadMainExpansion",0);
            var start = (VerifiedBoard)Field("verifiedPreview");
            Call("RequestMove",0,0,1,(Vector2?)new Vector2(20,100));
            Require(start.Moves == 0 && (bool)Field("returning"), "Rejected drag");
            Call("RequestMove",0,2,2,null);
            Call("OnApplicationFocus",false);
            Call("StepMotion",Now()+1f);
            Require(start.Moves == 0 && !(bool)Field("pendingAction"), "Focus cancellation");
            Debug.Log("[Motion] PASS 200 wins, 100 buffered pairs (simulated), Undo, restart, cancel. Baskets=" +
                collections + " cascades=" + cascades + " unlocked=" + unlocks + " revealed=" + reveals);
        }

        static void RunScene()
        {
            try
            {
                var screen = UnityEngine.Object.FindFirstObjectByType<GameScreen>();
                Require(screen != null, "Main scene");
                screen.PreviewWithoutRewards = true;
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var type = typeof(GameScreen);
                type.GetMethod("EnsureUnifiedCampaignLoaded", flags).Invoke(screen, null);
                var bank = (GameScreen.MainExpansionBank)type.GetField("mainExpansion", flags).GetValue(screen);
                int hints = 0, visible = 0, unavailable = 0, deviations = 0, suggested = 0;
                foreach (var level in bank.levels)
                {
                    type.GetMethod("LoadMainExpansion", flags).Invoke(screen, new object[] { level.id - 1 });
                    var board = (VerifiedBoard)type.GetField("verifiedPreview", flags).GetValue(screen);
                    string initial = board.StateKey();
                    foreach (var alternative in board.MovesAvailable())
                    {
                        if (alternative.Equals(level.guide[0].Move)) continue;
                        Require(board.Execute(alternative) == VerifiedMoveStatus.Applied, "Deviation");
                        if (!board.Won)
                        {
                            deviations++;
                            string deviated = board.StateKey();
                            type.GetMethod("ClearVerifiedSelection", flags).Invoke(screen, null);
                            type.GetMethod("TriggerVerifiedHint", flags).Invoke(screen, null);
                            int destination = (int)type.GetField("verifiedHint", flags).GetValue(screen);
                            if (destination >= 0)
                            {
                                int source = (int)type.GetField("verifiedSource", flags).GetValue(screen);
                                int cut = (int)type.GetField("verifiedCut", flags).GetValue(screen);
                                Require(board.Inspect(new Board.SegmentMove(source, cut, destination)) ==
                                    VerifiedMoveStatus.Applied, "Off-path hint " + level.id);
                                suggested++;
                            }
                            Require(board.StateKey() == deviated, "Hint modified board");
                        }
                        Require(board.Undo() && board.StateKey() == initial, "Deviation undo");
                        break;
                    }
                    var boosted = VerifiedBoard.FromSnapshot(board.ExportSnapshot());
                    Require(boosted.Execute(level.guide[0].Move) == VerifiedMoveStatus.Applied, "Pre-booster");
                    if (!boosted.Won)
                    {
                        var settings = new VerifiedBoard.AddRopeSettings { UnlockLevel=1, UsageLimit=1 };
                        var expected = VerifiedBoard.FromSnapshot(board.ExportSnapshot());
                        Require(expected.AddRope(settings,5,1) == VerifiedMoveStatus.Applied && !expected.CanUndo,
                            "Empty rope alone cannot be undone " + level.id);
                        Require(boosted.AddRope(settings,5,1) == VerifiedMoveStatus.Applied &&
                            boosted.Moves == 1 && boosted.Undo() && boosted.StateKey() == expected.StateKey() &&
                            !boosted.CanUndo, "Undo item move retains extra rope " + level.id);
                    }
                    foreach (var g in level.guide)
                    {
                        object[] args = { null };
                        string key = board.StateKey();
                        bool found = (bool)type.GetMethod("TryVerifiedGuide", flags).Invoke(screen, args);
                        var move = (Board.SegmentMove)args[0];
                        if (found) hints++;
                        else if (CampaignCatalog.VisibleHint(board, out move)) { found = true; visible++; }
                        else unavailable++;
                        Require(board.StateKey() == key && (!found || board.Inspect(move) == VerifiedMoveStatus.Applied),
                            "Hint " + level.id);
                        Require(board.Execute(g.Move) == VerifiedMoveStatus.Applied, "Play " + level.id);
                    }
                    Require(board.Won, "Scene win " + level.id);
                }
                TestPurchase(screen);
                TestMotion(screen, bank);
                Debug.Log("[Campaign] Off-path suggestions=" + suggested + "/" + deviations);
                Debug.Log("[Campaign] Play Mode PASS 200 wins. Guide hints=" + hints +
                    " visible=" + visible + " unavailable=" + unavailable);
                EditorApplication.Exit(0);
            }
            catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
        }
    }
}
