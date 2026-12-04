using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using SortStreak;

static class Task02Mechanics
{
    static readonly List<object> cases = new List<object>();
    static int assertions;
    static void Assert(bool ok, string name)
    {
        assertions++;
        if (!ok) throw new InvalidOperationException(name);
    }

    static object Snapshot(Board board, RopeOrder ropes)
    {
        return new {
            cups = board.Cups, goal = board.Goal, incoming = board.Incoming, moves = board.Moves,
            won = board.Won, hasMove = board.HasMove(), extraRope = board.HasExtraRope,
            displayOrder = Enumerable.Range(0, ropes.Count).Select(ropes.At).ToArray(),
            columns = Enumerable.Range(0, board.Count).Select(index => {
                Column c = board.Get(index);
                return c == null ? null : new { target = c.Target, capacity = c.Capacity,
                    flowers = Enumerable.Range(0,c.Count).Select(c.At).ToArray() };
            }).ToArray()
        };
    }

    static string StateKey(object snapshot) { return new JavaScriptSerializer().Serialize(snapshot); }

    static void Log(int level, string id, string rule, string action, object before, object after, object result)
    {
        cases.Add(new { levelId = level, testCaseId = id, rule, action, before, after, unityResult = result,
            unityStatus = "PASS_HEADLESS", apkObserved = (string)null, apkStatus = "BLOCKED_NO_ANDROID_TARGET",
            comparisonStatus = "NOT_VALIDATED", evidence = "unity-transitions.json#" + id });
    }

    static void Move(int level, string id, string rule, Board board, RopeOrder ropes,
        int from, int to, int? expected = null)
    {
        object before = Snapshot(board, ropes);
        int amount = board.MoveSize(from, to);
        if (expected.HasValue) Assert(amount == expected.Value, id + " unexpected size");
        var arrivals = new List<int>();
        int oldMoves = board.Moves;
        int oldCups = board.Cups;
        int oldIncoming = board.Incoming;
        int expectedColor = amount > 0 ? board.Get(from).Top : -1;
        bool accepted = board.TryMove(from, to, arrivals);
        Assert(accepted == (amount > 0), id + " acceptance");
        if (accepted)
        {
            ropes.RecordMove(board, arrivals);
            Assert(board.Moves == oldMoves + 1, id + " move count");
            if (board.Cups == oldCups)
            {
                var destination = board.Get(to);
                Assert(Enumerable.Range(destination.Count - amount, amount).All(i => destination.At(i)==expectedColor),
                    id + " moved flower identity");
                Assert(board.Incoming == oldIncoming && arrivals.Count == 0, id + " spurious arrival");
            }
        }
        object after = Snapshot(board, ropes);
        if (!accepted) Assert(StateKey(before) == StateKey(after), id + " rejected move changed state");
        Log(level,id,rule,"move "+from+">"+to,before,after,
            new { accepted, amount, color = expectedColor, arrivals = arrivals.ToArray() });
    }

    static void Undo(int level, string id, Board board, RopeOrder ropes, object expected)
    {
        var before = Snapshot(board, ropes);
        Assert(board.Undo(), id);
        ropes.RestoreAfterUndo();
        var after = Snapshot(board, ropes);
        Assert(StateKey(after) == StateKey(expected), id + " restored state");
        Log(level,id,"R14","undo",before,after,new { restored = true });
    }

    static void Rope(int level, string id, Board board, RopeOrder ropes, bool expected)
    {
        var before = Snapshot(board, ropes);
        int oldCount = board.Count, slot;
        bool applied = board.TryAddRope(out slot);
        Assert(applied == expected,id + " rope acceptance");
        if (applied)
        {
            ropes.RecordMove(board,new List<int>{slot});
            Assert(board.Count==oldCount+1 && slot==oldCount && ropes.At(ropes.Count-1)==slot &&
                   board.Get(slot).Target==-1 && board.Get(slot).Count==0,id + " empty rightmost rope");
        }
        var after = Snapshot(board, ropes);
        if (!applied) Assert(StateKey(before)==StateKey(after),id + " denied tool changed state");
        Log(level,id,"R15","add rope (Board API; progression gate not driven)",before,after,new { applied, slot });
    }

    static void Main(string[] args)
    {
        LevelBank bank = LevelBank.Parse(File.ReadAllText(args[0]));
        var main = bank.Get(Mode.Main);
        foreach (int level in new[]{1,2,4,5,6,11,21})
        {
            Level data = main[level-1];
            var board = new Board(data);
            var ropes = new RopeOrder(board);
            var starting = Snapshot(board, ropes);
            string prefix = "L"+level.ToString("00");
            // Each opening pair is tried on a fresh board, so one test cannot affect another.
            for (int i = 0; i < board.Count; i++)
                for (int j = 0; j < board.Count; j++)
                {
                    if (i == j) continue;
                    var attempt = new Board(data);
                    Move(level,prefix+"-OPEN-"+i+"-"+j,"R01–R05",attempt,new RopeOrder(attempt),i,j);
                }
            Move(level,prefix+"-SAME","R02",board,ropes,0,0,0);
            Move(level,prefix+"-OOB","R02",board,ropes,-1,board.Count,0);
            int step = 0;
            var checkpoints = new Stack<object>();
            foreach(var proof in data.VerifiedMoves)
            {
                checkpoints.Push(Snapshot(board, ropes));
                int amount = board.MoveSize(proof.Key,proof.Value);
                Assert(amount > 0, prefix+" witness move");
                Move(level,prefix+"-W-"+(++step).ToString("00"),"R01–R09,R12–R13",board,ropes,proof.Key,proof.Value,amount);
            }
            Assert(board.Won && !board.HasMove(),prefix+" terminal");
            Move(level,prefix+"-AFTER-WIN","R13",board,ropes,0,1,0);
            Rope(level,prefix+"-AFTER-WIN-ROPE",board,ropes,false);
            int undo = 0;
            while (checkpoints.Count > 0)
                Undo(level,prefix+"-U-"+(++undo).ToString("00"),board,ropes,checkpoints.Pop());
            Assert(StateKey(Snapshot(board,ropes))==StateKey(starting),prefix+" full rewind");
            Rope(level,prefix+"-ROPE",board,ropes,true);
            Rope(level,prefix+"-ROPE-DUPLICATE",board,ropes,false);
            Undo(level,prefix+"-UNDO-ROPE",board,ropes,starting);
            Console.WriteLine(prefix+" witness_moves="+step+" full_rewind="+undo);
        }

        var bounded = new Board(new Level("Boundary: mixed source and partial capacity", 4, new[]{
            new Column(-1,4,2,1,1,1),new Column(-1,3,1,1),new Column(-1,3,0),new Column(-1,3)
        }));
        var br = new RopeOrder(bounded);
        Move(4,"FX-L04-DIFFERENT","R02",bounded,br,0,2,0);
        var old = Snapshot(bounded,br);
        Move(4,"FX-L04-PARTIAL","R01,R03–R05",bounded,br,0,1,1);
        Assert(bounded.Get(0).Count==3 && bounded.Get(0).At(0)==2 && bounded.Get(1).Count==3,"partial state");
        Move(4,"FX-L04-FULL","R05",bounded,br,0,1,0);
        Undo(4,"FX-L04-PARTIAL-UNDO",bounded,br,old);
        Move(4,"FX-L04-GROUP","R01,R03,R04",bounded,br,0,3,3);
        Assert(bounded.Get(0).Top==2 && bounded.Get(3).Count==3,"trailing color block");
        Assert(bounded.Cups==0,"full neutral rope must not score");

        var cascade=new Board(new Level("Boundary: two fills and incoming cascade",4,new[]{
            new Column(-1,2,1),new Column(1,2,1),new Column(2,2,2,2)
        },new Column(0,1,0),new Column(3,1),new Column(2,1)));
        var cr=new RopeOrder(cascade);
        Move(5,"FX-L05-CASCADE","R06–R09,R12",cascade,cr,0,1,1);
        Assert(cascade.Cups==3 && cascade.Incoming==0 && cascade.Get(1).Target==3 && cascade.Get(2).Target==2,
            "cascade settles first logical column before second");

        var retired=new Board(new Level("Boundary: retire without replacement",2,new[]{
            new Column(-1,2,1),new Column(1,2,1),new Column(-1,2)
        }));
        var rr=new RopeOrder(retired);
        Move(5,"FX-L05-RETIRE","R06–R09",retired,rr,0,1,1);
        Assert(retired.Cups==1 && retired.Get(1)==null && rr.PositionOf(1)<0,"retire with empty queue");

        var dead=new Board(new Level("Boundary: blocked but not won",1,new[]{
            new Column(1,2,0,1),new Column(0,2,1,1),new Column(-1,1)
        }));
        var dr=new RopeOrder(dead);
        Move(21,"FX-L21-DEAD-END","R13",dead,dr,0,2,1);
        Assert(!dead.Won && !dead.HasMove(),"dead without victory");
        var deadBefore=Snapshot(dead,dr);
        Rope(21,"FX-L21-RESCUE",dead,dr,true);
        Assert(dead.HasMove(),"extra rope restores a legal move");
        Undo(21,"FX-L21-RESCUE-UNDO",dead,dr,deadBefore);

        var serializer=new JavaScriptSerializer { MaxJsonLength=int.MaxValue };
        File.WriteAllText(args[1],serializer.Serialize(new { assertions, cases }));
        Console.WriteLine("PASS Unity headless: " + cases.Count + " transitions, " + assertions + " assertions.");
    }
}
