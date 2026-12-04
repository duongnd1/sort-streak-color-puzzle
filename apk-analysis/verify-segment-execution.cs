using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SortStreak;

static class VerifySegmentExecution
{
    static int checks;
    static void Check(bool condition, string label)
    {
        checks++;
        if (!condition) throw new InvalidOperationException(label);
    }

    static VerifiedBoard.Rope Rope(int target, params int[] flowers)
    {
        return new VerifiedBoard.Rope(6, target, flowers);
    }

    static Board.SegmentMove Move(int from, int cut, int to)
    {
        return new Board.SegmentMove(from, cut, to);
    }

    static int[] Flowers(VerifiedBoard.Rope rope)
    {
        return Enumerable.Range(0, rope.Count).Select(rope.At).ToArray();
    }

    static void Golden()
    {
        var board = new VerifiedBoard(1, new[] { Rope(-1, 7, 7, 1, 2, 3, 1), Rope(-1, 1, 7, 3, 4, 1) });
        string before = board.StateKey();
        Check(board.Execute(Move(0, 2, 1)) == VerifiedMoveStatus.Rejected, "CV01 overflow");
        Check(board.StateKey() == before && board.Moves == 0, "CV01 unchanged");
        var move = Move(0, 5, 1);
        Check(board.Inspect(move) == VerifiedMoveStatus.Applied && board.MovesAvailable().Any(
            m => m.Source == 0 && m.StartIndex == 5 && m.Destination == 1), "CV02 enumerate and inspect");
        Check(board.Execute(move) == VerifiedMoveStatus.Applied, "CV02 shorter input");
        Check(Flowers(board.Get(0)).SequenceEqual(new[] { 7, 7, 1, 2, 3 }) &&
            Flowers(board.Get(1)).SequenceEqual(new[] { 1, 7, 3, 4, 1, 1 }), "CV02 exact state");
        Check(board.Undo() && board.StateKey() == before, "CV02 undo");

        board = new VerifiedBoard(1, new[] { Rope(-1, 1, 7, 3, 4, 1, 1), Rope(-1, 3, 3) });
        Check(board.Execute(Move(0, 2, 1)) == VerifiedMoveStatus.Applied, "CV03 mixed");
        Check(Flowers(board.Get(0)).SequenceEqual(new[] { 1, 7 }) &&
            Flowers(board.Get(1)).SequenceEqual(new[] { 3, 3, 3, 4, 1, 1 }), "CV03 order and conservation");
        board = new VerifiedBoard(1, new[] { Rope(-1, 7, 7, 1, 2, 3), Rope(-1, 3, 3, 3) });
        before = board.StateKey();
        Check(board.Execute(Move(0, 2, 1)) == VerifiedMoveStatus.Rejected && board.StateKey() == before, "CV04 color");

        var start = new[] { Rope(-1, 0), Rope(0, 0, 0, 0, 0, 0), Rope(1, 1, 1, 1, 1, 1) };
        var incoming = Rope(-1, 1);
        board = new VerifiedBoard(2, start, incoming);
        before = board.StateKey();
        var arrivals = new List<int>();
        Check(board.Execute(Move(0, 0, 1), arrivals) == VerifiedMoveStatus.Applied, "POT collect");
        Check(board.Cups == 1 && board.Get(0).Count == 0 && board.Incoming == 0 &&
            arrivals.SequenceEqual(new[] { 1 }) && Flowers(board.Get(1)).SequenceEqual(new[] { 1 }), "POT replace and retain source");
        Check(board.Execute(Move(1, 0, 2)) == VerifiedMoveStatus.Applied && board.Won && board.Get(2) == null, "final retire");
        Check(board.Undo() && board.Undo() && board.StateKey() == before, "restore queue and cups");
        List<Board.SegmentMove> solution;
        Check(board.Solve(64, out solution) == VerifiedSearchStatus.Solved && solution.Count == 2, "solver");
        Check(board.StateKey() == before && board.Moves == 0, "solver cannot mutate input");
        foreach (var step in solution)
            Check(board.Execute(step) == VerifiedMoveStatus.Applied, "solution replay");
        Check(board.Won, "replay won");
        board = new VerifiedBoard(2, start, incoming);
        Check(board.Solve(1, out solution) == VerifiedSearchStatus.LimitReached, "bounded search");
        board = new VerifiedBoard(1, new[] { Rope(0, 0), Rope(1, 1) });
        Check(board.Solve(10, out solution) == VerifiedSearchStatus.NoLegalMove, "ordinary no legal move");

        var hidden = new VerifiedBoard.Rope(6, 0, new[] { 0, 0, 0, 0, 0, 0 }, new[] { 0 });
        board = new VerifiedBoard(1, new[] { hidden, Rope(-1) });
        before = board.StateKey();
        Check(board.Get(0).At(0) == -1 && board.Execute(Move(0, 0, 1)) == VerifiedMoveStatus.Unsupported,
            "hidden start unsupported");
        Check(board.Execute(Move(0, 1, 1)) == VerifiedMoveStatus.Applied &&
            board.Get(0).At(0) == 0 && board.Get(1).Count == 5 && board.Cups == 0, "HF-01 exposure");
        Check(board.Undo() && board.StateKey() == before && board.Get(0).At(0) == -1, "reveal undo");
        var snapshot = board.ExportSnapshot();
        var restored = VerifiedBoard.FromSnapshot(snapshot);
        Check(restored.StateKey() == before && restored.Get(0).At(0) == -1, "snapshot preserves hidden state");
        snapshot.Ropes[0].Flowers[0] = 3;
        Check(restored.StateKey() == before && board.StateKey() == before, "snapshot arrays do not alias");
        snapshot.Ropes[0].Flowers[1] = -1;
        try
        {
            VerifiedBoard.FromSnapshot(snapshot);
            throw new InvalidOperationException("invalid snapshot accepted");
        }
        catch (ArgumentException) { checks++; }

        var locked = new VerifiedBoard.Rope(6, -1, new[] { 2 }, null, VerifiedBoard.LockCondition.CollectType, 0, 1);
        board = new VerifiedBoard(2, new[] { start[0], start[1], locked });
        Check(board.Execute(Move(2, 0, 0)) == VerifiedMoveStatus.Rejected &&
            board.Execute(Move(0, 0, 2)) == VerifiedMoveStatus.Rejected, "lock endpoints");
        Check(board.Solve(64, out solution) == VerifiedSearchStatus.Unsupported, "solver special scope");
        Check(board.Execute(Move(0, 0, 1)) == VerifiedMoveStatus.Applied &&
            board.Get(2).Condition == VerifiedBoard.LockCondition.None, "collect_type one match");
        Check(board.Undo() && board.Get(2).Condition == VerifiedBoard.LockCondition.CollectType, "lock undo");
        var otherLock = new VerifiedBoard.Rope(6, -1, new[] { 2 }, null, VerifiedBoard.LockCondition.CollectType, 1, 1);
        board = new VerifiedBoard(2, new[] { start[0], start[1], otherLock });
        Check(board.Execute(Move(0, 0, 1)) == VerifiedMoveStatus.Applied &&
            board.Get(2).Condition == VerifiedBoard.LockCondition.CollectType, "wrong-color lock remains");
        var countLock = new VerifiedBoard.Rope(6, -1, new[] { 2 }, null, VerifiedBoard.LockCondition.CollectCount, 0, 2);
        board = new VerifiedBoard(2, new[] { start[0], start[1], countLock });
        before = board.StateKey();
        Check(board.Execute(Move(0, 0, 1)) == VerifiedMoveStatus.Unsupported && board.StateKey() == before, "count lock unresolved");
        board = new VerifiedBoard(2, start, Rope(1, 1, 1, 1, 1, 1, 1));
        before = board.StateKey();
        Check(board.Execute(Move(0, 0, 1)) == VerifiedMoveStatus.Unsupported && board.StateKey() == before, "cascade unresolved");
        board = VerifiedBoard.CreatePreview();
        Check(board.Solve(4000, out solution) == VerifiedSearchStatus.Solved, "preview hint pipeline");
        foreach (var step in solution)
            Check(board.Execute(step) == VerifiedMoveStatus.Applied, "preview hint replay");
        Check(board.Won, "preview reaches completion");
        Check(VerifiedBoard.FromSnapshot(board.ExportSnapshot()).StateKey() == board.StateKey(),
            "snapshot preserves completed board and queue cursor");
        var effects = VerifiedBoard.CreateEffectsPreview();
        before = effects.StateKey();
        Check(effects.Execute(Move(3, 0, 1)) == VerifiedMoveStatus.Rejected &&
            effects.Execute(Move(2, 0, 3)) == VerifiedMoveStatus.Rejected && effects.StateKey() == before,
            "effects preview locks both endpoints");
        Check(effects.Execute(Move(0, 1, 1)) == VerifiedMoveStatus.Applied &&
            effects.Get(0).At(0) == 0 && effects.Get(1).Count == 5 && effects.Cups == 0,
            "effects preview reveals the root without collection");
        Check(effects.Execute(Move(1, 0, 2)) == VerifiedMoveStatus.Applied && effects.Won &&
            effects.Get(3).Condition == VerifiedBoard.LockCondition.None, "effects preview collects and unlocks");
        Check(effects.Undo() && effects.Undo() && effects.StateKey() == before, "effects preview rewind");
        var measured = VerifiedDifficulty.Measure(new VerifiedBoard(2, start, incoming), 128, 700);
        Check(measured.WitnessLength == 2 && measured.WitnessFirstCollectionDepth == 1 &&
            measured.ProvenWinningOpenings > 0 && measured.IncomingOccupiedSlots == 1, "difficulty measures replay-backed depth");
    }


    static int ActiveFlowers(VerifiedBoard board)
    {
        return Enumerable.Range(0, board.Count).Sum(i => board.Get(i) == null ? 0 : board.Get(i).Count);
    }

    static void ApprovedDesign()
    {
        foreach (int target in new[] { -1, 1 })
        {
            var board = new VerifiedBoard(2, new[] { Rope(-1, 0), new VerifiedBoard.Rope(2, target, new[] { 0 }), Rope(-1) }, Rope(1));
            string before = board.StateKey();
            var action = Move(0, 0, 1);
            Check(board.MovesAvailable().Any(m => m.Source == 0 && m.StartIndex == 0 && m.Destination == 1) &&
                board.Inspect(action) == VerifiedMoveStatus.Applied && board.Execute(action) == VerifiedMoveStatus.Applied,
                "full neutral or wrong target legal in generator, inspect and execution");
            Check(board.Cups == 0 && board.Incoming == 1 && board.Get(1).Count == 2 && ActiveFlowers(board) == 2,
                "noncollectible full column retained without progress");
            Check(board.Execute(Move(1, 0, 2)) == VerifiedMoveStatus.Applied && board.Get(2).Count == 2,
                "full noncollectible column remains movable");
            Check(board.Undo() && board.Undo() && board.StateKey() == before, "noncollection undo");
        }

        foreach (int capacity in new[] { 2, 3, 4 })
        {
            var arrival = new VerifiedBoard.Rope(capacity, 1, new[] { 1 });
            var board = new VerifiedBoard(2, new[] { Rope(-1, 0), new VerifiedBoard.Rope(3, 0, new[] { 0, 0 }),
                Rope(-1, 1, 1, 1, 1) }, arrival);
            string before = board.StateKey();
            var arrivals = new List<int>();
            Check(board.Execute(Move(0, 0, 1), arrivals) == VerifiedMoveStatus.Applied && board.Cups == 1 &&
                board.Incoming == 0 && board.Get(1).Capacity == capacity && arrivals.SequenceEqual(new[] { 1 }),
                "matching full pot collects and arrival keeps capacity " + capacity);
            Check(ActiveFlowers(board) + 3 == 8, "active plus harvested equals original plus arrival");
            string after = board.StateKey();
            Check(board.Execute(Move(2, 4 - capacity, 1)) == VerifiedMoveStatus.Rejected && board.StateKey() == after,
                "arrival overflow atomic reject");
            Check(board.Execute(Move(2, 5 - capacity, 1)) == VerifiedMoveStatus.Applied && board.Won,
                "arrival exact fit collects");
            Check(board.Undo() && board.StateKey() == after && board.Undo() && board.StateKey() == before,
                "restore capacity, queue and progress");
        }

        var invalid = new VerifiedBoard(2, new[] { Rope(-1, 0), Rope(0, 0, 0, 0, 0, 0) },
            new VerifiedBoard.Rope[] { null });
        string invalidBefore = invalid.StateKey();
        List<Board.SegmentMove> path;
        Check(invalid.Execute(Move(0, 0, 1)) == VerifiedMoveStatus.InvalidConfig &&
            invalid.Solve(128, out path) == VerifiedSearchStatus.InvalidConfig &&
            !invalid.MovesAvailable().Any() && invalid.StateKey() == invalidBefore, "missing arrival is invalid and atomic");
    }

    static void VerifyAddRope()
    {
        var settings = new VerifiedBoard.AddRopeSettings { UnlockLevel = 5, UsageLimit = 1, Cost = 0 };
        var board = new VerifiedBoard(2, new[] {
            new VerifiedBoard.Rope(2, 0, new[] { 0, 1 }),
            new VerifiedBoard.Rope(2, 1, new[] { 1, 0 })
        });
        string before = board.StateKey();
        List<Board.SegmentMove> path;
        Check(board.Solve(128, out path) == VerifiedSearchStatus.NoLegalMove, "confirmed local deadlock");
        Check(board.AddRope(settings, 1, 4) == VerifiedMoveStatus.Rejected &&
            board.AddRope(settings, 1, 6) == VerifiedMoveStatus.Rejected &&
            board.StateKey() == before, "only clearing configured level unlocks Pilot");
        Check(board.AddRope(settings, 0, 5) == VerifiedMoveStatus.InvalidConfig &&
            board.StateKey() == before, "missing rope capacity rejected atomically");
        Check(board.AddRope(settings, 1, 5) == VerifiedMoveStatus.Applied && board.Count == 3 &&
            board.Get(2).Capacity == 1 && board.Get(2).Target == -1 && board.Get(2).Count == 0 &&
            board.AddedRopes == 1, "append configured neutral rope");
        string after = board.StateKey();
        var snapshot = board.ExportSnapshot();
        var restored = VerifiedBoard.FromSnapshot(snapshot);
        Check(restored.StateKey() == after && restored.AddRope(settings, 1, 5) == VerifiedMoveStatus.Rejected &&
            board.AddRope(settings, 1, 5) == VerifiedMoveStatus.Rejected && board.StateKey() == after,
            "usage limit and snapshot");
        Check(board.MovesAvailable().Count() == 2 &&
            board.MovesAvailable().All(move => move.Destination == 2), "generator recognizes appended rope");
        Check(board.Solve(128, out path) == VerifiedSearchStatus.Solved &&
            path[0].Destination == 2 && path.All(step => restored.Execute(step) == VerifiedMoveStatus.Applied) &&
            restored.Won, "Hint solves genuine local deadlock after Add Rope");
        Check(board.Execute(path[0]) == VerifiedMoveStatus.Applied && board.Get(2).Count == 1 &&
            board.Cups == 0 && board.AddedRopes == 1, "full neutral even after Add Rope");
        Check(board.Undo() && board.StateKey() == after && board.Undo() &&
            board.StateKey() == before && board.AddedRopes == 0, "Undo restores board and Add Rope charge");
        Check(board.AddRope(settings, 1, 5) == VerifiedMoveStatus.Applied && board.StateKey() == after,
            "mixed action replay deterministic");

        var effects = VerifiedBoard.CreateEffectsPreview();
        string effectsBefore = effects.StateKey();
        Check(effects.AddRope(settings, 6, 5) == VerifiedMoveStatus.Applied &&
            effects.Execute(Move(3, 0, 4)) == VerifiedMoveStatus.Rejected, "locked source still rejected");
        Check(effects.Execute(Move(0, 1, 4)) == VerifiedMoveStatus.Applied &&
            effects.Get(0).At(0) == 0 && effects.Get(4).Count == 5, "hidden root reveal to new rope");
        Check(effects.Execute(Move(4, 0, 2)) == VerifiedMoveStatus.Applied && effects.Won &&
            effects.Get(3).Condition == VerifiedBoard.LockCondition.None && effects.AddedRopes == 1,
            "collection and lock release with new rope");
        Check(effects.Undo() && effects.Undo() && effects.Undo() && effects.StateKey() == effectsBefore,
            "Undo restores effects and rope usage");

        var queued = VerifiedBoard.CreatePreview();
        var pristine = queued.ExportSnapshot();
        Check(queued.AddRope(settings, 3, 5) == VerifiedMoveStatus.Applied &&
            queued.Execute(Move(0, 1, 1)) == VerifiedMoveStatus.Applied && queued.Incoming == 0 &&
            queued.Cups == 1 && queued.Get(queued.Count - 1).Capacity == 3 && queued.AddedRopes == 1,
            "collection arrival does not replace extra slot or reset usage");
        Check(VerifiedBoard.FromSnapshot(pristine).AddedRopes == 0 &&
            VerifiedBoard.FromSnapshot(pristine).InspectAddRope(settings, 3, 5) == VerifiedMoveStatus.Applied,
            "Restart from original board resets usage");
    }

    static void Difficulty()
    {
        var board = new VerifiedBoard(1, new[] { new VerifiedBoard.Rope(2, 1, new[] { 1, 0 }), Rope(0, 0, 0, 0, 0, 0) });
        string before = board.StateKey();
        var exact = VerifiedDifficulty.Measure(board, 128, 0);
        Check(exact.LegalOpeningCountExact && exact.LegalOpenings == 1, "one legal opening");
        Check(exact.WinningOpeningCountExact && exact.ProvenWinningOpenings == 1, "one winning opening");
        Check(exact.DeadlockKnown && !exact.DeadlockInProfile && exact.WitnessForcedMoves == 1, "forced win");
        Check(exact.WitnessFirstCollectionDepth == 1 && exact.WitnessLength == 1 &&
            exact.WitnessMeanBranching == 1 && !exact.WitnessBranchingIsLowerBound, "exact replay witness");
        Check(exact.FreeSlots == 1 && exact.OccupiedSlots == 7 && exact.EmptyRopes == 0 && board.StateKey() == before,
            "storage measurement and nonmutation");

        board = new VerifiedBoard(1, new[] { Rope(0, 0), Rope(1, 1), Rope(2) });
        var bounded = VerifiedDifficulty.Measure(board, 0, 0);
        Check(bounded.LegalOpeningCountExact && bounded.LegalOpenings == 2 &&
            bounded.UnresolvedOpenings == 2 && !bounded.WinningOpeningCountExact && !bounded.WitnessLength.HasValue,
            "bounded openings stay unknown");

        board = new VerifiedBoard(1, new[] { Rope(0, 0), Rope(1, 1) });
        var dead = VerifiedDifficulty.Measure(board, 128, 0);
        Check(dead.DeadlockKnown && dead.DeadlockInProfile && dead.LegalOpenings == 0, "local no-move state");

        var source = new VerifiedBoard.Rope(1, 0, new[] { 0 });
        var neutral = new VerifiedBoard.Rope(1, 0, new int[0]);
        board = new VerifiedBoard(1, new[] { source, neutral }, Rope(-1));
        var unknown = VerifiedDifficulty.Measure(board, 128, 0);
        Check(!unknown.DeadlockKnown && !unknown.DeadlockInProfile && unknown.UnsupportedOpenings == 1 &&
            !unknown.LegalOpeningCountExact && !unknown.WinningOpeningCountExact, "guarded opening is unknown");
        List<Board.SegmentMove> witness;
        VerifiedBoard.SearchMetrics search;
        Check(board.Solve(128, 0, out witness, out search) == VerifiedSearchStatus.Unsupported &&
            search.Dependencies == VerifiedDependency.FinalWithArrival && search.UnsupportedTransitions == 1 &&
            search.Frontier == 0, "guarded exhaustion reports actual cause");

        var locked = new VerifiedBoard.Rope(1, 0, new int[0], null, VerifiedBoard.LockCondition.Unknown);
        unknown = VerifiedDifficulty.Measure(new VerifiedBoard(1, new[] { source, locked }), 128, 0);
        Check(!unknown.Supported && !unknown.DeadlockKnown && !unknown.LegalOpeningCountExact, "special scope unknown");
    }

    static bool SameBoard(Board legacy, VerifiedBoard verified)
    {
        if (legacy.Cups != verified.Cups || legacy.Incoming != verified.Incoming || legacy.Count != verified.Count)
            return false;
        for (int i = 0; i < legacy.Count; i++)
        {
            Column a = legacy.Get(i);
            var b = verified.Get(i);
            if (a == null || b == null)
            {
                if (a != null || b != null) return false;
                continue;
            }
            if (a.Target != b.Target || a.Capacity != b.Capacity || a.Count != b.Count)
                return false;
            for (int j = 0; j < a.Count; j++)
                if (a.At(j) != b.At(j)) return false;
        }
        return true;
    }

    static void Main(string[] args)
    {
        Golden();
        ApprovedDesign();
        VerifyAddRope();
        Difficulty();
        Console.WriteLine("PASS Verified execution: " + checks + " assertions");
        if (args.Length == 0) return;
        var bank = LevelBank.Parse(File.ReadAllText(args[0]));
        var totals = new Dictionary<string, int>();
        using (var output = new StreamWriter(args[1]))
        {
            output.WriteLine("mode,level,legacyReplay,newRuleReplay,prototype,dependency,rootCauseCategory,prototypeBudget,solution,searchExplored,searchFrontier,searchUnsupportedTransitions,searchDependencies,searchOutsideOrdinaryScope");
            foreach (Mode mode in args.Length > 2 ? new[] { Mode.Main } : new[] { Mode.Main, Mode.Daily, Mode.Advanced, Mode.Bonus })
            {
                Level[] levels = bank.Get(mode);
                for (int i = args.Length > 2 ? int.Parse(args[2]) - 1 : 0;
                    i < (args.Length > 3 ? int.Parse(args[3]) : levels.Length); i++)
                {
                    Level level = levels[i];
                    var legacy = new Board(level);
                    var verified = VerifiedBoard.FromLevel(level);
                    string result = "New Rule Replay PASS";
                    VerifiedDependency dependency = VerifiedDependency.None;
                    foreach (var action in level.VerifiedMoves)
                    {
                        int amount = legacy.MoveSize(action.Key, action.Value);
                        Check(amount > 0, "legacy witness must be valid");
                        int cut = legacy.Get(action.Key).Count - amount;
                        if (result == "New Rule Replay PASS")
                        {
                            var move = Move(action.Key, cut, action.Value);
                            verified.Inspect(move, out dependency);
                            var status = verified.Execute(move);
                            if (status != VerifiedMoveStatus.Applied)
                                result = status == VerifiedMoveStatus.Unsupported ? "Unsupported Mechanic" : "Old Solution Incompatible";
                        }
                        legacy.TryMove(action.Key, action.Value);
                        if (result == "New Rule Replay PASS" && !SameBoard(legacy, verified))
                            result = "Old Solution Incompatible";
                        if (legacy.Won) break;
                    }
                    Check(legacy.Won, "legacy witness must win");
                    if (result == "New Rule Replay PASS" && !verified.Won)
                        result = "Old Solution Incompatible";
                    string prototype = "Not run";
                    string verifiedPath = "";
                    int budget = 0;
                    VerifiedBoard.SearchMetrics metrics = null;
                    if (result != "New Rule Replay PASS")
                    {
                        var search = VerifiedBoard.FromLevel(level);
                        List<Board.SegmentMove> solution;

                        budget = 1000;
                        var status = search.Solve(budget, 80, out solution, out metrics);
                        if (status == VerifiedSearchStatus.LimitReached || status == VerifiedSearchStatus.Timeout)
                        {
                            budget = 10000;
                            status = search.Solve(budget, 100, out solution, out metrics);
                        }
                        prototype = status == VerifiedSearchStatus.LimitReached ? "SEARCH_LIMIT" : status == VerifiedSearchStatus.InvalidConfig ? "INVALID_CONFIG" :
                            status == VerifiedSearchStatus.Timeout ? "SEARCH_LIMIT" : status.ToString().ToUpperInvariant();
                        if (status == VerifiedSearchStatus.Solved)
                        {
                            foreach (var step in solution)
                                Check(search.Execute(step) == VerifiedMoveStatus.Applied, "prototype replay");
                            Check(search.Won, "prototype replay wins");
                            verifiedPath = string.Join("/", solution.Select(step =>
                                step.Source + ":" + step.StartIndex + ":" + step.Destination).ToArray());
                        }
                    }
                    string categories = "";
                    if ((dependency & (VerifiedDependency.NeutralFull | VerifiedDependency.WrongTargetFull | VerifiedDependency.OtherFullRope |
                        VerifiedDependency.ImmediateArrivalCollection | VerifiedDependency.FinalWithArrival)) != 0)
                        categories = "Unknown Rule Dependency";
                    if ((dependency & VerifiedDependency.VariableArrivalCapacity) != 0)
                        categories += (categories.Length == 0 ? "" : " + ") + "Unsupported Guard";
                    if ((dependency & VerifiedDependency.MissingArrival) != 0)
                        categories += (categories.Length == 0 ? "" : " + ") + "Missing Configuration";
                    if (result == "Unsupported Mechanic" && categories.Length == 0)
                        categories = "Unsupported Mechanic";
                    output.WriteLine("{0},{1},Legacy Replay PASS,{2},{3},\"{4}\",{5},{6},{7},{8},{9},{10},\"{11}\",{12}",
                        mode, i + 1, result, prototype, dependency, categories, budget, verifiedPath, metrics == null ? null : (object)metrics.Explored,
                        metrics == null ? null : (object)metrics.Frontier, metrics == null ? null : (object)metrics.UnsupportedTransitions,
                        metrics == null ? null : (object)metrics.Dependencies, metrics == null ? null : (object)metrics.OutsideOrdinaryScope);
                    int count;
                    totals.TryGetValue(result, out count);
                    totals[result] = count + 1;
                }
            }
        }
        foreach (var entry in totals)
            Console.WriteLine(entry.Key + ": " + entry.Value);
    }
}
