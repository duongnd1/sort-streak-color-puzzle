using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Web.Script.Serialization;
using SortStreak;

static class DifficultyAudit
{
    static readonly BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
    static readonly MethodInfo Clone = typeof(Board).GetMethod("CloneState", Private);
    static readonly MethodInfo Key = typeof(Board).GetMethod("Key", Private);
    static readonly ConstructorInfo Copy = typeof(Board).GetConstructor(Private, null,
        new[]{typeof(Level), typeof(Board).GetNestedType("State", BindingFlags.NonPublic)}, null);
    static readonly object[] ExactKey = { false };
    static readonly int[] ReferenceMain = {1,2,4,5,6,11,21};
    static int replayedSteps, openingProofs;

    sealed class Edge
    {
        internal int From, To, Target;
    }

    sealed class Node
    {
        internal Board Board;
        internal List<Edge> Edges = new List<Edge>();
        internal List<int> Parents = new List<int>();
        internal int Depth;
        internal bool HasOmittedSuccessor, Unknown;
        internal int WinningDistance = -1;
    }

    static void Check(bool condition, string detail)
    {
        if (!condition) throw new InvalidOperationException(detail);
    }

    static string Identity(Board board) { return (string)Key.Invoke(board, ExactKey); }

    static Board Fork(Level level, Board board)
    {
        return (Board)Copy.Invoke(new[]{level, Clone.Invoke(board,null)});
    }

    static IEnumerable<Edge> Actions(Board board)
    {
        for (int from=0; from<board.Count; from++)
            for (int to=0; to<board.Count; to++)
                if (board.MoveSize(from,to)>0)
                    yield return new Edge{From=from,To=to,Target=-1};
    }

    static int Free(Board board)
    {
        int free=0;
        for (int i=0;i<board.Count;i++)
        {
            Column c=board.Get(i);
            if(c!=null)free+=c.Capacity-c.Count;
        }
        return free;
    }

    static int Empty(Board board)
    {
        int count=0;
        for(int i=0;i<board.Count;i++)
            if(board.Get(i)!=null && board.Get(i).Count==0)count++;
        return count;
    }

    static int RopeCount(Board board)
    {
        int count=0;
        for(int i=0;i<board.Count;i++)if(board.Get(i)!=null)count++;
        return count;
    }

    static string Status(Node node)
    {
        if (node.Board.Won) return "won";
        if (node.Edges.Count==0) return "no_legal_move";
        if (node.WinningDistance>=0) return "has_verified_winning_route";
        return node.Unknown ? "unknown_search_limit" : "proven_no_winning_route";
    }

    static List<Node> Graph(Level level, int limit)
    {
        var nodes = new List<Node>{new Node{Board=new Board(level)}};
        var indices = new Dictionary<string,int>(StringComparer.Ordinal){{Identity(nodes[0].Board),0}};
        for (int i=0;i<nodes.Count;i++)
        {
            Node node=nodes[i];
            foreach (Edge edge in Actions(node.Board))
            {
                Board next=Fork(level,node.Board);
                Check(next.TryMove(edge.From,edge.To),"Graph transition refused by Board");
                string id=Identity(next);
                int index;
                if (!indices.TryGetValue(id,out index))
                {
                    if(nodes.Count==limit)
                    {
                        node.HasOmittedSuccessor=true;
                        node.Edges.Add(edge);
                        continue;
                    }
                    index=nodes.Count;
                    indices.Add(id,index);
                    nodes.Add(new Node{Board=next,Depth=node.Depth+1});
                }
                edge.Target=index;
                node.Edges.Add(edge);
                nodes[index].Parents.Add(i);
            }
        }

        var queue=new Queue<int>();
        for(int i=0;i<nodes.Count;i++)
            if(nodes[i].Board.Won){nodes[i].WinningDistance=0;queue.Enqueue(i);}
        while(queue.Count>0)
        {
            Node node=nodes[queue.Dequeue()];
            foreach(int parent in node.Parents)
                if(nodes[parent].WinningDistance<0)
                {
                    nodes[parent].WinningDistance=node.WinningDistance+1;
                    queue.Enqueue(parent);
                }
        }

        // Only a region with no path to a winner or to an unexpanded successor can be proved losing.
        for(int i=0;i<nodes.Count;i++)
            if(nodes[i].HasOmittedSuccessor){nodes[i].Unknown=true;queue.Enqueue(i);}
        while(queue.Count>0)
            foreach(int parent in nodes[queue.Dequeue()].Parents)
                if(!nodes[parent].Unknown){nodes[parent].Unknown=true;queue.Enqueue(parent);}
        return nodes;
    }

    static int[][] VerifyOpeningPath(Level level, List<Node> graph, Edge opening)
    {
        var board=new Board(level);
        var path=new List<int[]>();
        Edge move=opening;
        while(true)
        {
            Check(board.TryMove(move.From,move.To),"Opening witness rejected");
            path.Add(new[]{move.From,move.To});
            Node target=graph[move.Target];
            Check(Identity(board)==Identity(target.Board),"Replay and graph diverged");
            if(board.Won)break;
            move=target.Edges.First(e=>e.Target>=0 && graph[e.Target].WinningDistance==target.WinningDistance-1);
        }
        openingProofs++;
        return path.ToArray();
    }

    static object Measure(Level level, Mode mode, int position, int limit)
    {
        var graph=Graph(level,limit);
        var board=new Board(level);
        int? firstCup=null, firstEmpty=null, firstRetired=null;
        var states=new List<object>();
        var rewind=new Stack<string>();
        var expected=level.VerifiedMoves;
        var initial=new[]{board.Cups, board.Incoming, Actions(board).Count(), Free(board), Empty(board)};
        int step=0;
        int refillSteps=0;
        foreach(var action in expected)
        {
            rewind.Push(Identity(board));
            var arrivals=new List<int>();
            int priorCups=board.Cups, priorQueue=board.Incoming, priorRopes=RopeCount(board);
            int beforeChoices=Actions(board).Count();
            Column sourceColumn=board.Get(action.Key);
            Check(board.TryMove(action.Key,action.Value,arrivals),"Shipped witness rejected: "+level.Name);
            step++;
            replayedSteps++;
            if(board.Cups>priorCups && !firstCup.HasValue)firstCup=step;
            if(ReferenceEquals(sourceColumn,board.Get(action.Key)) && sourceColumn.Count==0 && !firstEmpty.HasValue)firstEmpty=step;
            if(RopeCount(board)<priorRopes && !firstRetired.HasValue)firstRetired=step;
            if(board.Incoming<priorQueue)refillSteps++;
            states.Add(new { step, move=new[]{action.Key,action.Value}, cups=board.Cups, choices=Actions(board).Count(),
                free=Free(board), empty=Empty(board), incoming=board.Incoming, consumed=priorQueue-board.Incoming,
                refilled=arrivals.ToArray(), choicesBefore=beforeChoices, won=board.Won, verifiedWinningRoute=true });
        }
        Check(board.Won,"Shipped witness did not win: "+level.Name);
        while(rewind.Count>0)
            Check(board.Undo() && Identity(board)==rewind.Pop(),"Undo failed: "+level.Name);

        var supported=new Board(level);
        int extra;
        Check(supported.TryAddRope(out extra),"Unable to add rope to fresh board");
        foreach(var action in expected)
            Check(supported.TryMove(action.Key,action.Value),"Witness with unused rope failed");
        Check(supported.Won,"Witness with unused rope did not win");

        var opening=new List<object>();
        int verifiedOpenings=0, unknownOpenings=0, losingOpenings=0;
        foreach(var action in graph[0].Edges)
        {
            int[][] proof=null;
            string status;
            if(action.From==expected[0].Key && action.To==expected[0].Value)
            {
                status="has_verified_winning_route";
                proof=expected.Select(x=>new[]{x.Key,x.Value}).ToArray();
            }
            else if(action.Target>=0 && graph[action.Target].WinningDistance>=0)
            {
                status="has_verified_winning_route";
                proof=VerifyOpeningPath(level,graph,action);
            }
            else if(action.Target<0 || graph[action.Target].Unknown)
                status="unknown_search_limit";
            else
                status="proven_no_winning_route";

            if(status=="has_verified_winning_route")verifiedOpenings++;
            else if(status=="unknown_search_limit")unknownOpenings++;
            else losingOpenings++;
            opening.Add(new { from=action.From,to=action.To,status,proof });
        }

        int provenDead=0, noMove=0, unknown=0, tightSolvable=0, tightTotal=0, recovery=0;
        var explored=new List<object>();
        foreach(Node node in graph)
        {
            string status=Status(node);
            bool tight=!node.Board.Won && node.Edges.Count<=1;
            if(tight)tightTotal++;
            if(tight && node.WinningDistance>=0)tightSolvable++;
            if(status=="proven_no_winning_route")provenDead++;
            if(status=="unknown_search_limit")unknown++;
            bool ropeRestoresLegal=false;
            if(status=="no_legal_move")
            {
                noMove++;
                var rescue=Fork(level,node.Board);
                ropeRestoresLegal=rescue.TryAddRope(out extra) && rescue.HasMove();
                if(ropeRestoresLegal)recovery++;
            }
            // Compact state row. Columns are documented in the output header.
            explored.Add(new object[]{node.Depth,node.Board.Cups,node.Edges.Count,Free(node.Board),
                Empty(node.Board),node.Board.Incoming,status,node.HasOmittedSuccessor,ropeRestoresLegal});
        }
        return new {
            mode=mode.ToString(), position, level.Name, goal=level.Goal,
            initial=new{cups=initial[0],incoming=initial[1],choices=initial[2],free=initial[3],empty=initial[4]},
            witness=new{status="replayed_win", optimality="not_claimed", steps=step, firstCup, firstEmpty, firstRetired,
                refillSteps, undoComplete=true, extraRopeUnusedReplay=true, trace=states },
            graph=new{limit,states=graph.Count,omitted=graph.Any(x=>x.HasOmittedSuccessor),
                openingVerified=verifiedOpenings,openingUnknown=unknownOpenings,openingProvenLosing=losingOpenings,
                tightTotal,tightSolvable,noMove,provenDead,unknown,ropeRestoresLegal=recovery,opening,explored},
            advancedMechanics=new{ hidden="not implemented in current Unity Board", locks="not implemented in current Unity Board" }
        };
    }

    static void VerifyClassification()
    {
        var cycle = new Level("Cycle without a target", 1, new[]{
            new Column(-1,1,0),new Column(-1,1)
        });
        var full = Graph(cycle, 2);
        Check(full.Count == 2 && full.All(n=>n.Edges.Count == 1 &&
            Status(n) == "proven_no_winning_route"),"Finite closed cycle with legal moves");
        var capped = Graph(cycle, 1);
        Check(Status(capped[0]) == "unknown_search_limit","Truncated cycle must remain unknown");

        var goal = new Level("One valid choice", 1, new[]{
            new Column(-1,1,0),new Column(0,1)
        });
        var win = Graph(goal, 2);
        Check(win[0].Edges.Count == 1 && Status(win[0]) == "has_verified_winning_route",
            "One choice is not deadlock");
        VerifyOpeningPath(goal,win,win[0].Edges[0]);
        openingProofs--; // The fixture is not part of the shipped-bank opening count.
        var dead = new Level("No moves", 1, new[]{
            new Column(1,1,0),new Column(0,1,1)
        });
        Check(Status(Graph(dead, 2)[0]) == "no_legal_move","No moves before victory");
        Console.WriteLine("PASS fixtures: closed cycle, truncated cycle, one-choice win and no-move state.");
    }

    static void Main(string[] args)
    {
        VerifyClassification();
        LevelBank bank=LevelBank.Parse(File.ReadAllText(args[0]));
        var serializer=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};
        int count=0;
        using(var output=new StreamWriter(args[1]))
        {
            const char q = (char)34;
            output.WriteLine("{" + q + "schema" + q + ":" + q + "unity-difficulty-audit/1" + q + "," +
                q + "stateRow" + q + ":" + serializer.Serialize(new[]{"depth","cups","legalChoices","freeSlots","emptyRopes",
                    "incoming","status","omittedSuccessor","extraRopeRestoresLegalMove"}) + "," + q + "levels" + q + ":[");
            foreach(Mode mode in new[]{Mode.Main,Mode.Daily,Mode.Advanced,Mode.Bonus})
            {
                Level[] levels=bank.Get(mode);
                for(int i=0;i<levels.Length;i++)
                {
                    int position=i+1;
                    int cap=mode==Mode.Main && ReferenceMain.Contains(position) ? 2200 : 112;
                    if(count++>0)output.WriteLine(",");
                    output.Write(serializer.Serialize(Measure(levels[i],mode,position,cap)));
                }
                Console.WriteLine(mode+" measured="+levels.Length);
            }
            output.WriteLine();
            output.WriteLine("]," + q + "totals" + q + ":" + serializer.Serialize(new {
                levels=count,witnessMoves=replayedSteps,additionalOpeningProofsReplayed=openingProofs }) + "}");
        }
        Console.WriteLine("PASS levels="+count+" replayed_witness_steps="+replayedSteps+" additional_opening_proofs="+openingProofs);
    }
}
