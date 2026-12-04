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
        string afterCollect = board.StateKey();
        Check(board.Undo() && board.StateKey() == before && board.Cups == 0 && board.Incoming == 1,
            "Undo restores the just-collected pot and returns the arrival to the queue");
        arrivals.Clear();
        Check(board.Execute(Move(0, 0, 1), arrivals) == VerifiedMoveStatus.Applied &&
            board.StateKey() == afterCollect && arrivals.SequenceEqual(new[] { 1 }),
            "Replaying after Undo draws the same arrival and reproduces the collected state");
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
        VerifiedBoard.SearchMetrics lockSearch;
        board.Solve(64, 0, out solution, out lockSearch);
        Check(!lockSearch.OutsideOrdinaryScope, "supported color lock can be searched");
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
        Check(board.Execute(Move(0, 0, 1)) == VerifiedMoveStatus.Applied && board.Get(2).Condition == VerifiedBoard.LockCondition.CollectCount, "count lock remains below threshold");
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

    static void VerifiedMechanicCoverage()
    {
        var arrival = new VerifiedBoard.Rope(6, 2, new[] { 1, 3, 2, 0, 2, 2 }, new[] { 1 });
        var first = new VerifiedBoard.Rope(6, -1, new[] { 2 }, null, VerifiedBoard.LockCondition.CollectType, 0, 1);
        var second = new VerifiedBoard.Rope(6, -1, new[] { 2 }, null, VerifiedBoard.LockCondition.CollectType, 1, 1);
        var board = new VerifiedBoard(3, new[] { Rope(-1, 0), Rope(0, 0, 0, 0, 0, 0), first, second }, arrival);
        string before = board.StateKey();
        var arrivals = new List<int>();
        Check(board.Inspect(Move(0, 0, 1)) == VerifiedMoveStatus.Applied &&
            board.Execute(Move(0, 0, 1), arrivals) == VerifiedMoveStatus.Applied, "POT-01 arrival");
        Check(board.Cups == 1 && board.Incoming == 0 && arrivals.SequenceEqual(new[] { 1 }) &&
            board.Get(1).IsCovered(1) && board.Get(1).At(1) == -1 && board.Get(1).Count == 6,
            "covered arrival placement and no collection");
        Check(board.Get(2).Condition == VerifiedBoard.LockCondition.None &&
            board.Get(3).Condition == VerifiedBoard.LockCondition.CollectType, "distinct lock resolution in same action");
        Check(board.ExportSnapshot().Ropes[1].Flowers[1] == 3 &&
            ActiveFlowers(board) + 6 == 14 && VerifiedBoard.FromSnapshot(board.ExportSnapshot()).StateKey() == board.StateKey(),
            "flower conservation and snapshot of the hidden arrival");
        var unsupported = Move(1, 1, 0);
        string after = board.StateKey();
        Check(board.Execute(unsupported) == VerifiedMoveStatus.Unsupported && board.StateKey() == after &&
            !board.MovesAvailable().Any(m => m.Source == 1 && m.StartIndex == 1), "direct covered cut remains guarded");
        Check(board.Undo() && board.StateKey() == before && board.Incoming == 1, "undo collection and placement");

        board = new VerifiedBoard(3, new[] { Rope(-1, 0), Rope(0, 0, 0, 0, 0, 0), first, first }, arrival);
        before = board.StateKey();
        Check(board.Execute(Move(0, 0, 1)) == VerifiedMoveStatus.Applied && board.Get(2).Condition == VerifiedBoard.LockCondition.None && board.Get(3).Condition == VerifiedBoard.LockCondition.None, "D10 same-color locks open");
        var unsupportedQueue = new VerifiedBoard.Rope(6, 2, new[] { 1, 3, 2, 0, 2, 2 }, new[] { 1, 3 });
        board = new VerifiedBoard(3, new[] { Rope(-1, 0), Rope(0, 0, 0, 0, 0, 0) }, unsupportedQueue);
        Check(board.Execute(Move(0, 0, 1)) == VerifiedMoveStatus.Applied && board.Get(1).IsCovered(1) && board.Get(1).IsCovered(3), "D08 multi-cover arrival preserved");
        board = VerifiedBoard.CreateEffectsPreview();
        List<Board.SegmentMove> witness;
        Check(board.Solve(128, out witness) == VerifiedSearchStatus.Solved &&
            witness.All(step => board.Execute(step) == VerifiedMoveStatus.Applied) && board.Won, "root reveal + lock Solver replay");
        board = VerifiedBoard.CreateCoveredArrivalPreview();
        before = board.StateKey();
        Check(board.Execute(Move(0, 0, 1)) == VerifiedMoveStatus.Applied &&
            board.Get(1).IsCovered(1) && board.Cups == 1, "covered arrival preview guide");
        Check(board.Execute(Move(2, 0, 3)) == VerifiedMoveStatus.Applied && board.Won &&
            board.Get(1).IsCovered(1), "covered arrival preview terminal");
        Check(board.Undo() && board.Undo() && board.StateKey() == before, "covered preview undo");
        var measured = VerifiedDifficulty.Measure(VerifiedBoard.CreateEffectsPreview(), 128, 0);
        Check(measured.UsesHiddenInformation && measured.WitnessLength.HasValue &&
            !measured.LegalOpeningCountExact, "full-information proof distinguished from unknown alternatives");
    }

    static void CoveredTransferProbes()
    {
        var source = VerifiedBoard.CreateMechanicProbe(VerifiedBoard.MechanicProbe.CoveredSource);
        string before = source.StateKey();
        Check(source.Execute(Move(0, 4, 1)) == VerifiedMoveStatus.Applied &&
            source.Cups == 1 && source.Get(0).Count == 4 && source.Get(0).IsCovered(2) &&
            source.Get(0).At(2) == -1 && source.ExportSnapshot().Ropes[0].Flowers[2] == 3,
            "IN-02 preserves non-root mask and stored color while collecting");
        Check(VerifiedBoard.FromSnapshot(source.ExportSnapshot()).StateKey() == source.StateKey() &&
            source.Undo() && source.StateKey() == before, "IN-02 snapshot and undo");

        var destination = VerifiedBoard.CreateMechanicProbe(VerifiedBoard.MechanicProbe.CoveredDestination);
        before = destination.StateKey();
        Check(destination.MovesAvailable().Any(m => m.Source == 0 && m.StartIndex == 0 && m.Destination == 1) &&
            destination.Execute(Move(0, 0, 1)) == VerifiedMoveStatus.Applied &&
            destination.Cups == 0 && destination.Get(1).Count == 6 && destination.Get(1).IsCovered(0),
            "IN-03 appends visible pair and retains the cover without auto-collection");
        Check(destination.Execute(Move(1, 1, 2)) == VerifiedMoveStatus.Applied &&
            destination.Get(1).Count == 1 && destination.Get(1).At(0) == 0 && destination.Cups == 0,
            "IN-03 followed by HF-01 reveal");
        Check(destination.Undo() && destination.Undo() && destination.StateKey() == before, "Undo both cover transitions");

        foreach (var probe in new[] { VerifiedBoard.MechanicProbe.QueuedLock })
        {
            var board = VerifiedBoard.CreateMechanicProbe(probe);
            before = board.StateKey();
            var move = Move(0, probe == VerifiedBoard.MechanicProbe.CoveredDrag ? 1 : 0, 1);
            Check(board.Inspect(move) == VerifiedMoveStatus.Unsupported &&
                board.Execute(move) == VerifiedMoveStatus.Unsupported &&
                board.StateKey() == before && board.Moves == 0, "guarded fixture " + probe);
        }

        var combined = VerifiedBoard.CreateMechanicProbe(VerifiedBoard.MechanicProbe.CollectionArrivalUnlock);
        var arrived = new List<int>();
        Check(combined.Execute(Move(0, 0, 1), arrived) == VerifiedMoveStatus.Applied &&
            combined.Cups == 1 && combined.Get(2).Condition == VerifiedBoard.LockCondition.None &&
            combined.Get(1).IsCovered(1) && arrived.SequenceEqual(new[] { 1 }), "POT-01 settled effect combination");
    }

    static void ApprovedHiddenAndLocks()
    {
        var board = new VerifiedBoard(2, new[] {
            new VerifiedBoard.Rope(6, -1, new[] { 4, 2, 3, 2, 2 }, new[] { 1, 3 }),
            Rope(-1), Rope(-1)
        });
        string initial = board.StateKey();
        Check(board.Execute(Move(0, 2, 1)) == VerifiedMoveStatus.Applied &&
            board.Get(0).At(1) == 2 && board.Get(1).At(1) == -1 &&
            board.ExportSnapshot().Ropes[1].Flowers[1] == 2 && ActiveFlowers(board) == 5,
            "D05-D07 source reveal and transferred independent mask");
        Check(board.Execute(Move(1, 2, 2)) == VerifiedMoveStatus.Applied && board.Get(1).At(1) == 2,
            "D06 reveal only the next exposed flower");
        Check(board.Undo() && board.Get(1).At(1) == -1 && board.Undo() && board.StateKey() == initial,
            "D05-D07 Undo restores both masks, order and colors");

        var count = new VerifiedBoard.Rope(2, -1, new int[0], null, VerifiedBoard.LockCondition.CollectCount, 0, 2);
        var type = new VerifiedBoard.Rope(2, -1, new int[0], null, VerifiedBoard.LockCondition.CollectType, 0, 2);
        board = new VerifiedBoard(3, new[] {
            new VerifiedBoard.Rope(3,-1,new[]{0,0,0}),
            new VerifiedBoard.Rope(1,0,new int[0]), new VerifiedBoard.Rope(1,0,new int[0]),
            new VerifiedBoard.Rope(1,0,new int[0]), count,type,type
        });
        Check(board.Execute(Move(0, 2, 1)) == VerifiedMoveStatus.Applied && board.Cups == 1 &&
            board.Get(4).Condition == VerifiedBoard.LockCondition.CollectCount &&
            board.Get(5).Condition == VerifiedBoard.LockCondition.CollectType, "D09/D10 below threshold");
        var snapshot = board.ExportSnapshot();
        var restored = VerifiedBoard.FromSnapshot(snapshot);
        Check(snapshot.ColorCollectionPairs.SequenceEqual(new[]{0,1}) && restored.StateKey()==board.StateKey(),
            "D10 snapshot ordered per-color counts");
        Check(restored.Execute(Move(0, 1, 2)) == VerifiedMoveStatus.Applied &&
            Enumerable.Range(4,3).All(i => restored.Get(i).Condition == VerifiedBoard.LockCondition.None) &&
            restored.Cups==2, "D09/D10 mixed lock conditions cross threshold together");
        Check(restored.Undo() && restored.StateKey()==board.StateKey() &&
            restored.Get(5).Condition==VerifiedBoard.LockCondition.CollectType, "D09/D10 undo counters and locks");
        List<Board.SegmentMove> path;
        Check(restored.Solve(256,out path)==VerifiedSearchStatus.Solved &&
            path.All(move=>restored.Execute(move)==VerifiedMoveStatus.Applied) && restored.Won,
            "D09/D10 Solver replay from saved state");
    }

    static void MixedCollectionLockThresholds()
    {
        var count = new VerifiedBoard.Rope(2, -1, new int[0], null, VerifiedBoard.LockCondition.CollectCount, 0, 2);
        var type = new VerifiedBoard.Rope(2, -1, new int[0], null, VerifiedBoard.LockCondition.CollectType, 0, 2);
        var board = new VerifiedBoard(3, new[] {
            new VerifiedBoard.Rope(3,-1,new[]{0,1,0}),
            new VerifiedBoard.Rope(1,0,new int[0]), new VerifiedBoard.Rope(1,1,new int[0]),
            new VerifiedBoard.Rope(1,0,new int[0]), count,type
        });
        Check(board.Execute(Move(0,2,1))==VerifiedMoveStatus.Applied &&
            board.Execute(Move(0,1,2))==VerifiedMoveStatus.Applied &&
            board.Get(4).Condition==VerifiedBoard.LockCondition.None &&
            board.Get(5).Condition==VerifiedBoard.LockCondition.CollectType,
            "D09 counts every cup while D10 counts its own color only");
        string before=board.StateKey();
        var aid=new VerifiedBoard.AddRopeSettings{UnlockLevel=5,UsageLimit=1,Cost=0};
        Check(board.AddRope(aid,2,5)==VerifiedMoveStatus.Applied &&
            board.ExportSnapshot().ColorCollectionPairs.SequenceEqual(new[]{0,1,1,1}) &&
            board.Execute(Move(0,0,3))==VerifiedMoveStatus.Applied && board.Get(5).Condition==VerifiedBoard.LockCondition.None,
            "D10 counter survives Add Rope");
        Check(board.Undo() && board.Undo() && board.StateKey()==before, "Undo restores aid and typed counter");
        board=new VerifiedBoard(2,new[]{Rope(-1,0),new VerifiedBoard.Rope(6,0,new[]{0},new[]{0})});
        before=board.StateKey();
        Check(board.Execute(Move(0,0,1))==VerifiedMoveStatus.Unsupported && board.StateKey()==before,
            "Matching an unrevealed boundary remains unknown");
    }

    static void VerifiedTerminalRecovery()
    {
        var playedIntoDeadlock = new VerifiedBoard(1, new[] {
            new VerifiedBoard.Rope(2, -1, new[] { 0, 1 }),
            new VerifiedBoard.Rope(2, -1, new[] { 1 })
        });
        string playableState = playedIntoDeadlock.StateKey();
        Check(playedIntoDeadlock.GetPositionStatus() == VerifiedPositionStatus.Playable &&
            playedIntoDeadlock.Execute(Move(0, 1, 1)) == VerifiedMoveStatus.Applied &&
            playedIntoDeadlock.GetPositionStatus() == VerifiedPositionStatus.NoLegalMove && playedIntoDeadlock.Cups == 0,
            "A legal non-collecting move can leave the board with no legal moves");
        Check(playedIntoDeadlock.Undo() && playedIntoDeadlock.StateKey() == playableState &&
            playedIntoDeadlock.GetPositionStatus() == VerifiedPositionStatus.Playable,
            "Undo restores playability after a deadlocking move");

        var board = new VerifiedBoard(2,new[]{
            new VerifiedBoard.Rope(2,0,new[]{0,1}),
            new VerifiedBoard.Rope(2,1,new[]{1,0})
        });
        var origin=board.ExportSnapshot();
        Check(board.GetPositionStatus()==VerifiedPositionStatus.NoLegalMove,"terminal classification deadlock");
        var settings=new VerifiedBoard.AddRopeSettings{UnlockLevel=5,UsageLimit=1,Cost=0};
        Check(board.AddRope(settings,1,5)==VerifiedMoveStatus.Applied &&
            board.GetPositionStatus()==VerifiedPositionStatus.Playable,"position resumes after Add Rope");
        List<Board.SegmentMove> path;
        Check(board.Solve(128,out path)==VerifiedSearchStatus.Solved &&
            path.All(m=>board.Execute(m)==VerifiedMoveStatus.Applied) &&
            board.GetPositionStatus()==VerifiedPositionStatus.Won,"position reaches win");
        Check(board.Undo() && board.GetPositionStatus()==VerifiedPositionStatus.Playable,
            "position reopens after undoing win");
        Check(VerifiedBoard.FromSnapshot(origin).GetPositionStatus()==VerifiedPositionStatus.NoLegalMove,
            "restart publishes original position");

        board=new VerifiedBoard(1,new[]{new VerifiedBoard.Rope(1,0,new[]{0}),
            new VerifiedBoard.Rope(1,0,new int[0])},Rope(-1));
        Check(board.GetPositionStatus()==VerifiedPositionStatus.Unknown,"only guarded transitions stay unknown");
        board=new VerifiedBoard(1,new[]{Rope(-1,0)},new VerifiedBoard.Rope[]{null});
        Check(board.GetPositionStatus()==VerifiedPositionStatus.InvalidConfig,"invalid position is not a deadlock");
    }

    static void Main25RecoveryAndEffects()
    {
        var recovery = VerifiedBoard.CreateMechanicProbe(VerifiedBoard.MechanicProbe.DeadlockRopeGrant);
        Check(recovery.GetPositionStatus() == VerifiedPositionStatus.NoLegalMove &&
            recovery.ApplyDeadlockRopeGrant(6) == VerifiedMoveStatus.Applied &&
            recovery.GetPositionStatus() == VerifiedPositionStatus.Playable, "M25 grant restores play");
        var extra = recovery.Get(2);
        Check(extra.Capacity == 6 && extra.Target == -1 && extra.Count == 0 && recovery.Cups == 0 &&
            recovery.Incoming == 0 && recovery.AddedRopes == 1, "M25 grant appends empty neutral without consuming queue");
        string rescued = recovery.StateKey();
        Check(recovery.ApplyDeadlockRopeGrant(6) == VerifiedMoveStatus.Rejected &&
            recovery.StateKey() == rescued, "M25 a grant is applied once");
        Board.SegmentMove hint;
        VerifiedBoard.MoveEffects effects;
        Check(recovery.TryGetVisibleMove(out hint) && recovery.Inspect(hint) == VerifiedMoveStatus.Applied &&
            recovery.ExecuteTracked(hint, out effects) == VerifiedMoveStatus.Applied && effects.CupsCollected == 0,
            "M25 recovered Validator, Hint and Executor see the grant");
        Check(recovery.CanUndo && recovery.Undo() && recovery.StateKey() == rescued,
            "M25 Undo works on moves made after the grant");
        List<Board.SegmentMove> solution;
        Check(recovery.Solve(128, out solution) == VerifiedSearchStatus.Solved &&
            solution.All(move => recovery.Execute(move) == VerifiedMoveStatus.Applied) && recovery.Won,
            "M25 awarded rope participates in Solver and terminal win");
        var blockedHistory = new VerifiedBoard(1, new[] {
            new VerifiedBoard.Rope(2, -1, new[] { 0, 1 }), new VerifiedBoard.Rope(2, -1, new[] { 1 })
        });
        Check(blockedHistory.Execute(Move(0, 1, 1)) == VerifiedMoveStatus.Applied &&
            blockedHistory.ApplyDeadlockRopeGrant(6) == VerifiedMoveStatus.Applied && blockedHistory.Moves == 1 &&
            !blockedHistory.CanUndo && !blockedHistory.Undo(), "M25 guard for unverified Undo across a grant");
        var guardedDeadlock = new VerifiedBoard(1, new[] {
            new VerifiedBoard.Rope(2, -1, new[] { 0, 1 }, new[] { 0 }),
            new VerifiedBoard.Rope(2, -1, new[] { 1, 0 })
        });
        Check(guardedDeadlock.GetPositionStatus() == VerifiedPositionStatus.Unknown &&
            guardedDeadlock.ApplyDeadlockRopeGrant(6) == VerifiedMoveStatus.Applied &&
            guardedDeadlock.GetPositionStatus() == VerifiedPositionStatus.Playable,
            "M25 an externally confirmed deadlock grant can recover an incomplete local profile");

        var locks = new VerifiedBoard(3, new[] {
            new VerifiedBoard.Rope(6, -1, new[] { 2, 3, 0 }, new[] { 1 }),
            Rope(0, 0, 0, 0, 0, 0), Rope(-1, 1), Rope(1, 1, 1, 1, 1, 1),
            new VerifiedBoard.Rope(6, 2, new[] { 2 }, null, VerifiedBoard.LockCondition.CollectType, 0, 1),
            new VerifiedBoard.Rope(6, 3, new[] { 3 }, null, VerifiedBoard.LockCondition.CollectCount, 0, 2)
        }, Rope(-1, 2, 3), Rope(-1, 3, 2));
        Check(locks.RemainingCollectionsForLock(4) == 1 && locks.RemainingCollectionsForLock(5) == 2,
            "M25 initial color and count locks");
        Check(locks.ExecuteTracked(Move(0, 2, 1), out effects) == VerifiedMoveStatus.Applied &&
            effects.CupsCollected == 1 && effects.ArrivalSlot == 1 && effects.LocksOpened == 1 &&
            effects.FlowerRevealed && locks.Get(0).At(1) == 3 &&
            locks.RemainingCollectionsForLock(4) == null && locks.RemainingCollectionsForLock(5) == 1,
            "M25 first matching collection opens color lock, decrements count, and draws one arrival");
        Check(locks.ExecuteTracked(Move(2, 0, 3), out effects) == VerifiedMoveStatus.Applied &&
            effects.CupsCollected == 1 && effects.ArrivalSlot == 3 && effects.LocksOpened == 1 &&
            locks.RemainingCollectionsForLock(5) == null && locks.Incoming == 0,
            "M25 different color at count threshold opens remaining lock and draws one arrival");
        Check(locks.Undo() && locks.RemainingCollectionsForLock(5) == 1 &&
            VerifiedBoard.FromSnapshot(locks.ExportSnapshot()).RemainingCollectionsForLock(5) == 1,
            "M25 count badge stays in sync with Undo and snapshot restore");

        var covers = new VerifiedBoard(2, new[] {
            new VerifiedBoard.Rope(6, -1, new[] { 2, 3, 1, 1 }, new[] { 0, 1 }), Rope(-1), Rope(-1)
        });
        Check(covers.ExecuteTracked(Move(0, 2, 1), out effects) == VerifiedMoveStatus.Applied &&
            effects.FlowerRevealed && covers.Get(0).At(1) == 3 && covers.Get(0).IsCovered(0),
            "M25 removing a visible suffix reveals the exposed non-root flower only");
        Check(covers.ExecuteTracked(Move(0, 1, 2), out effects) == VerifiedMoveStatus.Applied &&
            effects.FlowerRevealed && covers.Get(0).At(0) == 2,
            "M25 a later move reveals the covered root when it becomes the free end");
    }

    static void VisibleMoveAndSettledEffects()
    {
        var board = new VerifiedBoard(2, new[] {
            new VerifiedBoard.Rope(3,0,new[]{2,1},new[]{0}),
            new VerifiedBoard.Rope(3,-1,new[]{0}),
            new VerifiedBoard.Rope(3,-1,new[]{0})
        });
        string initial = board.StateKey();
        Board.SegmentMove hint, alternative;
        Check(board.TryGetVisibleMove(out hint) && hint.Source == 1 && hint.Destination == 2 &&
            board.Inspect(hint) == VerifiedMoveStatus.Applied && board.StateKey() == initial,
            "Visible-only hint is legal, excludes covered ropes and does not mutate");
        var snapshot = board.ExportSnapshot();
        snapshot.Ropes[0].Flowers[0] = 7;
        Check(VerifiedBoard.FromSnapshot(snapshot).TryGetVisibleMove(out alternative) &&
            alternative.Source == hint.Source && alternative.StartIndex == hint.StartIndex &&
            alternative.Destination == hint.Destination, "Visible hint independent of hidden pigment");

        board = VerifiedBoard.CreateMechanicProbe(VerifiedBoard.MechanicProbe.CollectionArrivalUnlock);
        initial = board.StateKey();
        var action = Move(0, 0, 1);
        VerifiedBoard.MoveEffects effects;
        Check(board.ExecuteTracked(action, out effects) == VerifiedMoveStatus.Applied &&
            effects.CupsCollected == 1 && effects.ArrivalSlot == 1 && effects.LocksOpened == 1 &&
            !effects.FlowerRevealed && board.Get(1).IsCovered(1), "Tracked collection, covered arrival and unlock");
        Check(board.Undo() && board.StateKey() == initial, "Tracked move is a single undo transaction");
        board = VerifiedBoard.CreateMechanicProbe(VerifiedBoard.MechanicProbe.CoveredDestination);
        Check(board.ExecuteTracked(action, out effects) == VerifiedMoveStatus.Applied &&
            effects.CupsCollected == 0 && effects.ArrivalSlot == -1 && !effects.FlowerRevealed,
            "Filling a masked target does not report collection");
        Check(board.ExecuteTracked(Move(1,1,2), out effects) == VerifiedMoveStatus.Applied &&
            effects.FlowerRevealed && effects.CupsCollected == 0, "Tracked source reveal without collection");

        board = new VerifiedBoard(1, new[] { new VerifiedBoard.Rope(1,0,new[]{0}),
            new VerifiedBoard.Rope(1,0,new int[0]) }, Rope(-1));
        initial = board.StateKey();
        Check(!board.TryGetVisibleMove(out hint) &&
            board.ExecuteTracked(Move(0,0,1), out effects) == VerifiedMoveStatus.Unsupported &&
            board.StateKey() == initial && effects.ArrivalSlot == -1 && effects.CupsCollected == 0 &&
            effects.LocksOpened == 0 && !effects.FlowerRevealed, "Guarded final arrival emits no success effects");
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
        VerifiedMechanicCoverage();
        CoveredTransferProbes();
        ApprovedHiddenAndLocks();
        MixedCollectionLockThresholds();
        VerifiedTerminalRecovery();
        Main25RecoveryAndEffects();
        VisibleMoveAndSettledEffects();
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
