using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using SortStreak;

static class BuildMainPilot
{
    static Board.SegmentMove Move(int from, int cut, int to)
    {
        return new Board.SegmentMove(from, cut, to);
    }

    static string LayoutKey(VerifiedBoard.BoardSnapshot board)
    {
        Func<VerifiedBoard.RopeSnapshot, string> key = rope => rope.Capacity + ":" + rope.Target + ":" +
            string.Join(",", rope.Flowers.Select(color => color.ToString()).ToArray());
        return board.Goal + "|" + string.Join(";", board.Ropes.Select(key).OrderBy(x => x, StringComparer.Ordinal).ToArray()) +
            "|" + string.Join(";", board.Queue.Select(key).ToArray());
    }

    static List<Board.SegmentMove> LegacyWitness(Level level)
    {
        var legacy = new Board(level);
        var result = new List<Board.SegmentMove>();
        foreach (var step in level.VerifiedMoves)
        {
            int size = legacy.MoveSize(step.Key, step.Value);
            result.Add(Move(step.Key, legacy.Get(step.Key).Count - size, step.Value));
            legacy.TryMove(step.Key, step.Value);
            if (legacy.Won) break;
        }
        return result;
    }

    static VerifiedBoard Mutate(VerifiedBoard seed, HashSet<string> used, int offset,
        out Board.SegmentMove reverse)
    {
        var actions = seed.MovesAvailable().ToArray();
        for (int i = 0; i < actions.Length; i++)
        {
            var action = actions[(i + offset) % actions.Length];
            var board = VerifiedBoard.FromSnapshot(seed.ExportSnapshot());
            reverse = Move(action.Destination, board.Get(action.Destination).Count, action.Source);
            if (board.Execute(action) != VerifiedMoveStatus.Applied || board.Cups != 0) continue;
            if (used.Contains(LayoutKey(board.ExportSnapshot()))) continue;
            var check = VerifiedBoard.FromSnapshot(board.ExportSnapshot());
            if (check.Execute(reverse) == VerifiedMoveStatus.Applied && check.StateKey() == seed.StateKey())
                return board;
        }
        reverse = default(Board.SegmentMove);
        throw new InvalidOperationException("No unique reversible candidate for seed " + offset);
    }

    static VerifiedBoard Tutorial()
    {
        return new VerifiedBoard(3, new[] {
            new VerifiedBoard.Rope(3, -1, new[] { 2, 1, 0 }),
            new VerifiedBoard.Rope(2, 0, new[] { 0 }),
            new VerifiedBoard.Rope(2, 1, new[] { 1 })
        }, new VerifiedBoard.Rope(2, 2, new[] { 2 }));
    }

    static string Target(int id)
    {
        if (id == 1) return "Tutorial";
        if (id % 5 == 0) return "Hard";
        return id == 3 || id == 2 || id % 5 == 1 ? "Easy" : "Normal";
    }

    static VerifiedBoard Generate(VerifiedBoard seed, Random rng, bool reserve)
    {
        var state = seed.ExportSnapshot();
        var flowers = state.Ropes.SelectMany(r => r.Flowers).ToArray();
        for (int i = flowers.Length - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            int piece = flowers[i];
            flowers[i] = flowers[j];
            flowers[j] = piece;
        }
        var buckets = state.Ropes.Select(r => new List<int>()).ToArray();
        int empty = reserve ? rng.Next(buckets.Length) : -1;
        foreach (int flower in flowers)
        {
            var slots = Enumerable.Range(0, buckets.Length)
                .Where(i => i != empty && buckets[i].Count < state.Ropes[i].Capacity).ToArray();
            if (slots.Length == 0) return null;
            buckets[slots[rng.Next(slots.Length)]].Add(flower);
        }
        for (int i = 0; i < buckets.Length; i++) state.Ropes[i].Flowers = buckets[i].ToArray();
        return VerifiedBoard.FromSnapshot(state);
    }

    static int Score(VerifiedBoard board, IList<Board.SegmentMove> path, string target)
    {
        var replay = VerifiedBoard.FromSnapshot(board.ExportSnapshot());
        int first = 0, narrow = 0, pressure = 0;
        int emptyStart = Enumerable.Range(0, board.Count).Count(i => board.Get(i).Count == 0);
        foreach (var step in path)
        {
            int unknown;
            if (replay.CountOpenings(out unknown) <= 3 && unknown == 0) narrow++;
            if (replay.Incoming > 0 && !Enumerable.Range(0, replay.Count).Any(i =>
                replay.Get(i) != null && replay.Get(i).Count == 0)) pressure++;
            if (replay.Execute(step) != VerifiedMoveStatus.Applied) throw new InvalidOperationException("Scoring replay failed");
            if (first == 0 && replay.Cups > 0) first = replay.Moves;
        }
        if (!replay.Won) throw new InvalidOperationException("Scoring replay did not win");
        if (target == "Hard") return 8 * narrow + 3 * pressure + first - 8 * emptyStart;
        if (target == "Easy") return 10 * emptyStart - 5 * first - 4 * narrow;
        return -4 * Math.Abs(first - 4) - 7 * Math.Abs(emptyStart - 1) + Math.Min(narrow, 2);
    }

    static object Sample(VerifiedBoard board, IList<Board.SegmentMove> witness, int seed)
    {
        var rng = new Random(seed);
        var visited = new HashSet<string>(StringComparer.Ordinal);
        int dead = 0, tight = 0, wins = 0, unknown = 0, closed = 0, maxUndo = 0;
        int? critical = null;
        for (int trial = 0; trial < 18; trial++)
        {
            var run = VerifiedBoard.FromSnapshot(board.ExportSnapshot());
            int prefix = trial % Math.Min(5, witness.Count);
            for (int i = 0; i < prefix; i++)
                if (run.Execute(witness[i]) != VerifiedMoveStatus.Applied) throw new InvalidOperationException("Sample prefix failed");
            for (int depth = 0; depth <= 12 && !run.Won; depth++)
            {
                var actions = run.MovesAvailable().ToArray();
                int unresolved;
                run.CountOpenings(out unresolved);
                if (visited.Add(run.StateKey()))
                {
                    if (actions.Length <= 1 && unresolved == 0) tight++;
                    if (actions.Length == 0 && unresolved == 0) dead++;
                    List<Board.SegmentMove> recovery;
                    var status = run.Solve(128, out recovery);
                    if (status == VerifiedSearchStatus.Solved)
                    {
                        var proof = VerifiedBoard.FromSnapshot(run.ExportSnapshot());
                        if (!recovery.All(step => proof.Execute(step) == VerifiedMoveStatus.Applied) || !proof.Won)
                            throw new InvalidOperationException("Recovery replay failed");
                        wins++;
                    }
                    else if (status == VerifiedSearchStatus.NoLegalMove || status == VerifiedSearchStatus.Exhausted)
                        closed++;
                    else unknown++;
                }
                if (actions.Length <= 1 && unresolved == 0)
                {
                    critical = Math.Min(critical ?? run.Moves, run.Moves);
                    if (actions.Length == 0) maxUndo = Math.Max(maxUndo, depth);
                }
                if (actions.Length == 0 || depth == 12) break;
                // Bias half the traces toward consuming a free rope, then keep exploring.
                var costly = actions.Where(a => run.Get(a.Destination).Count == 0 && a.StartIndex > 0).ToArray();
                var pool = trial % 2 == 0 && costly.Length > 0 ? costly : actions;
                if (run.Execute(pool[rng.Next(pool.Length)]) != VerifiedMoveStatus.Applied)
                    throw new InvalidOperationException("Sample transition failed");
            }
            while (run.Undo()) { }
            if (run.StateKey() != board.StateKey()) throw new InvalidOperationException("Sample Undo failed");
        }
        return new { sampled = visited.Count, horizon = 12, trials = 18, localDeadlocks = dead,
            zeroOrOneMoveStates = tight, solved = wins, unknown, exhaustedWithinProfile = closed,
            firstObservedCriticalDepth = critical, undoToWinningPrefixUpperBound = maxUndo, addRope = "BLOCKED" };
    }


    static object Measure(VerifiedBoard board, IList<Board.SegmentMove> witness)
    {
        var snapshot = board.ExportSnapshot();
        var replay = VerifiedBoard.FromSnapshot(snapshot);
        int firstCollection = 0, forced = 0, shortBranches = 0, deadEnds = 0, branching = 0, constrained = 0, queuePressure = 0;
        int? firstNarrow = null;
        var checkedStates = new HashSet<string>(StringComparer.Ordinal);
        foreach (var step in witness)
        {
            int unknown;
            int choices = replay.CountOpenings(out unknown);
            branching += choices;
            if (choices <= 3 && unknown == 0)
            {
                constrained++;
                if (!firstNarrow.HasValue) firstNarrow = replay.Moves;
            }
            if (replay.Incoming > 0 && !Enumerable.Range(0, replay.Count).Any(i =>
                replay.Get(i) != null && replay.Get(i).Count == 0)) queuePressure++;
            if (choices == 1 && unknown == 0) forced++;
            List<Board.SegmentMove> hint;
            if (replay.Solve(4000, out hint) != VerifiedSearchStatus.Solved || hint.Count == 0 ||
                replay.Inspect(hint[0]) != VerifiedMoveStatus.Applied)
                throw new InvalidOperationException("Hint unavailable along accepted witness");
            foreach (var action in replay.MovesAvailable())
            {
                var branch = VerifiedBoard.FromSnapshot(replay.ExportSnapshot());
                if (branch.Execute(action) != VerifiedMoveStatus.Applied) throw new InvalidOperationException("Illegal branch");
                if (branch.Won || !checkedStates.Add(branch.StateKey())) continue;
                int nextUnknown;
                int nextChoices = branch.CountOpenings(out nextUnknown);
                if (nextUnknown == 0 && nextChoices <= 1) shortBranches++;
                if (nextUnknown == 0 && nextChoices == 0) deadEnds++;
            }
            if (replay.Execute(step) != VerifiedMoveStatus.Applied) throw new InvalidOperationException("Witness failed");
            if (firstCollection == 0 && replay.Cups > 0) firstCollection = replay.Moves;
        }
        if (!replay.Won) throw new InvalidOperationException("Witness did not win");
        while (replay.Undo()) { }
        if (replay.StateKey() != board.StateKey()) throw new InvalidOperationException("Undo did not restore initial state");
        var metrics = VerifiedDifficulty.Measure(board, 1024, 0);
        return new {
            colors = snapshot.Ropes.Concat(snapshot.Queue).SelectMany(r => r.Flowers).Distinct().Count(),
            ropes = snapshot.Ropes.Length, emptyRopes = metrics.EmptyRopes,
            capacities = snapshot.Ropes.Select(r => r.Capacity).ToArray(),
            arrivalCapacities = snapshot.Queue.Select(r => r.Capacity).ToArray(),
            metrics.FreeSlots, metrics.LegalOpenings, metrics.LegalOpeningCountExact, metrics.UnsupportedOpenings,
            metrics.ProvenWinningOpenings, metrics.UnresolvedOpenings, metrics.WinningOpeningCountExact,
                        firstCollectionDepthOnWitness = firstCollection, forcedMovesOnWitnessLowerBound = forced,
            forcedMoveRatioLowerBound = (double)forced / witness.Count,
            winningOpeningRatioLowerBound = metrics.LegalOpenings + metrics.UnsupportedOpenings == 0 ? 0 :
                (double)metrics.ProvenWinningOpenings / (metrics.LegalOpenings + metrics.UnsupportedOpenings),
            branchingOnWitnessLowerBound = (double)branching / witness.Count,
            constrainedWitnessStates = constrained, firstNarrowWitnessDepth = firstNarrow,
            witnessStatesWithoutEmptyRopeWhileQueuePending = queuePressure,
            checkedOneStepDeviations = checkedStates.Count, zeroOrOneMoveDeviations = shortBranches,
            deadEndDeviations = deadEnds, incomingCount = metrics.IncomingCount,
            incomingFlowers = metrics.IncomingOccupiedSlots, hidden = 0, locked = 0,
            solutionLength = witness.Count, minimumDepth = "UNKNOWN", undo = "PASS", extraRope = "NOT_SUPPORTED"
        };
    }

    sealed class SerializedBank
    {
        public int schemaVersion { get; set; }
        public SerializedLevel[] levels { get; set; }
        public VerifiedBoard.AddRopeSettings addRope { get; set; }
    }

    sealed class SerializedLevel
    {
        public int id { get; set; }
        public int addRopeCapacity { get; set; }
        public string configHash { get; set; }
        public VerifiedBoard.BoardSnapshot board { get; set; }
        public int[][] replay { get; set; }
    }

    static VerifiedBoard.AddRopeSettings PilotSettings()
    {
        return new VerifiedBoard.AddRopeSettings { UnlockLevel = 5, UsageLimit = 1, Cost = 0 };
    }

    static string ConfigHash(JavaScriptSerializer json, VerifiedBoard.BoardSnapshot board,
        VerifiedBoard.AddRopeSettings addRope, int addRopeCapacity)
    {
        string payload;
        if (addRope == null) payload = json.Serialize(board);
        else
        {
            Func<VerifiedBoard.RopeSnapshot, string> ropeKey = rope => rope == null ? "-" :
                rope.Capacity + ":" + rope.Target + ":" + (int)rope.Condition + ":" + rope.LockValue + ":" +
                rope.Threshold + ":" + string.Join(",", rope.Flowers) + ":" + string.Join(",", rope.Covered);
            payload = board.Version + "/" + board.Goal + "/" + board.Cups + "/" + board.QueueCursor + "/" +
                board.AddedRopes + "|" + string.Join(";", board.Ropes.Select(ropeKey)) + "|" +
                string.Join(";", board.Queue.Select(ropeKey)) + "|" + addRope.UnlockLevel + ":" +
                addRope.UsageLimit + ":" + addRope.Cost + ":" + addRopeCapacity;
        }
        using (var sha = System.Security.Cryptography.SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(payload))).Replace("-", "");
    }

    static void UpdateAddRope(string path)
    {
        var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        var raw = json.Deserialize<Dictionary<string, object>>(File.ReadAllText(path));
        var bank = json.Deserialize<SerializedBank>(File.ReadAllText(path));
        var settings = PilotSettings();
        raw["addRope"] = settings;
        var rawLevels = ((System.Collections.IEnumerable)raw["levels"]).Cast<Dictionary<string, object>>().ToArray();
        for (int i = 0; i < bank.levels.Length; i++)
        {
            var board = bank.levels[i].board;
            int capacity = board.Ropes.Min(rope => rope.Capacity);
            rawLevels[i]["addRopeCapacity"] = capacity;
            rawLevels[i]["ruleVersion"] = "DESIGN-D01-D04";
            rawLevels[i]["configHash"] = ConfigHash(json, board, settings, capacity);
            rawLevels[i]["board"] = board;
            ((Dictionary<string, object>)rawLevels[i]["metrics"])["extraRope"] = "SUPPORTED_OPTIONAL";
            ((Dictionary<string, object>)rawLevels[i]["sample"])["addRope"] = "NOT_USED_IN_BASE_SAMPLE";
        }
        using (var writer = new StreamWriter(path))
        {
            writer.WriteLine("{\"schemaVersion\":1,\"status\":\"PROVISIONAL\",\"addRope\":" + json.Serialize(settings) + ",\"levels\":[");
            writer.WriteLine(string.Join("," + Environment.NewLine, rawLevels.Select(level => json.Serialize(level)).ToArray()));
            writer.WriteLine("]}");
        }
    }

    static object TargetedRecovery(SerializedLevel level, VerifiedBoard.AddRopeSettings settings)
    {
        var rng = new Random(53000 + level.id);
        var examined = new HashSet<string>(StringComparer.Ordinal);
        var buckets = new Dictionary<string, int>();
        int solved = 0, limited = 0, unsupported = 0, exhausted = 0, deadlocks = 0;
        int addRopeSolvedFromUnknown = 0, addRopeSolvedFromDeadlock = 0, addRopeSolvedFromExhausted = 0;
        for (int trial = 0; trial < 14; trial++)
        {
            var game = VerifiedBoard.FromSnapshot(level.board);
            bool afterArrival = false;
            for (int depth = 0; depth < 16 && !game.Won; depth++)
            {
                var actions = game.MovesAvailable().ToArray();
                int unknown;
                game.CountOpenings(out unknown);
                bool noEmpty = !Enumerable.Range(0, game.Count).Any(i => game.Get(i) != null && game.Get(i).Count == 0);
                string kind = actions.Length <= 1 && unknown == 0 ? "zeroOrOne" :
                    afterArrival ? "afterArrival" : game.Incoming > 0 && actions.Any(a =>
                    {
                        var copy = VerifiedBoard.FromSnapshot(game.ExportSnapshot());
                        return copy.Execute(a) == VerifiedMoveStatus.Applied && copy.Incoming < game.Incoming;
                    }) ? "beforeArrival" : noEmpty ? "noEmpty" : null;
                int count;
                if (kind != null && (!buckets.TryGetValue(kind, out count) || count < 6) && examined.Add(game.StateKey()))
                {
                    buckets[kind] = (buckets.ContainsKey(kind) ? buckets[kind] : 0) + 1;
                    List<Board.SegmentMove> path;
                    var status = game.Solve(768, out path);
                    if (status == VerifiedSearchStatus.Solved)
                    {
                        var proof = VerifiedBoard.FromSnapshot(game.ExportSnapshot());
                        if (!path.All(a => proof.Execute(a) == VerifiedMoveStatus.Applied) || !proof.Won)
                            throw new InvalidOperationException("Targeted base replay failed");
                        solved++;
                    }
                    else
                    {
                        if (status == VerifiedSearchStatus.NoLegalMove) deadlocks++;
                        else if (status == VerifiedSearchStatus.Exhausted) exhausted++;
                        else if (status == VerifiedSearchStatus.Unsupported) unsupported++;
                        else limited++;
                        var trialBoard = VerifiedBoard.FromSnapshot(game.ExportSnapshot());
                        if (trialBoard.AddRope(settings, level.addRopeCapacity, settings.UnlockLevel) == VerifiedMoveStatus.Applied &&
                            trialBoard.Solve(768, out path) == VerifiedSearchStatus.Solved)
                        {
                            if (!path.All(a => trialBoard.Execute(a) == VerifiedMoveStatus.Applied) || !trialBoard.Won)
                                throw new InvalidOperationException("Targeted Add Rope replay failed");
                            if (status == VerifiedSearchStatus.NoLegalMove) addRopeSolvedFromDeadlock++;
                            else if (status == VerifiedSearchStatus.Exhausted) addRopeSolvedFromExhausted++;
                            else if (status == VerifiedSearchStatus.LimitReached || status == VerifiedSearchStatus.Unsupported)
                                addRopeSolvedFromUnknown++;
                        }
                    }
                }
                if (actions.Length == 0) break;
                int incomingBefore = game.Incoming;
                var costly = actions.Where(a => game.Get(a.Destination).Count == 0 && a.StartIndex > 0).ToArray();
                var pick = trial % 2 == 0 && costly.Length > 0 ? costly : actions;
                if (game.Execute(pick[rng.Next(pick.Length)]) != VerifiedMoveStatus.Applied)
                    throw new InvalidOperationException("Targeted sampling action failed");
                afterArrival = game.Incoming < incomingBefore;
            }
        }
        return new { id = level.id, states = examined.Count, buckets, solved, limited, unsupported, exhausted,
            localDeadlocks = deadlocks, addRopeSolvedFromUnknown, addRopeSolvedFromDeadlock, addRopeSolvedFromExhausted };
    }

    static void VerifyAddRopeAsset(string path, string report)
    {
        var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        var bank = json.Deserialize<SerializedBank>(File.ReadAllText(path));
        var settings = bank.addRope;
        var results = new List<object>();
        foreach (var level in bank.levels)
        {
            var board = VerifiedBoard.FromSnapshot(level.board);
            string before = board.StateKey();
            if (board.AddRope(settings, level.addRopeCapacity, settings.UnlockLevel - 1) != VerifiedMoveStatus.Rejected ||
                board.AddRope(settings, level.addRopeCapacity, settings.UnlockLevel) != VerifiedMoveStatus.Applied ||
                board.Get(board.Count - 1).Capacity != level.addRopeCapacity ||
                board.AddRope(settings, level.addRopeCapacity, settings.UnlockLevel) != VerifiedMoveStatus.Rejected)
                throw new InvalidOperationException("Add Rope failed for Pilot " + level.id);
            var restored = VerifiedBoard.FromSnapshot(board.ExportSnapshot());
            if (restored.StateKey() != board.StateKey() || restored.AddedRopes != 1 ||
                !board.Undo() || board.StateKey() != before || board.AddedRopes != 0)
                throw new InvalidOperationException("Add Rope undo or snapshot failed for Pilot " + level.id);
            restored = VerifiedBoard.FromSnapshot(restored.ExportSnapshot());
            List<Board.SegmentMove> hint;
            var hintStatus = restored.Solve(4000, out hint);
            if (hintStatus == VerifiedSearchStatus.Unsupported && level.board.Ropes.Any(rope =>
                rope.Covered.Length > 0 || rope.Condition != VerifiedBoard.LockCondition.None))
                hint = level.replay.Select(step => Move(step[0], step[1], step[2])).ToList();
            if (hint == null || !hint.All(a => restored.Execute(a) == VerifiedMoveStatus.Applied) || !restored.Won)
                throw new InvalidOperationException("Add Rope Hint failed for Pilot " + level.id);
            if (board.AddRope(settings, level.addRopeCapacity, settings.UnlockLevel) != VerifiedMoveStatus.Applied ||
                !hint.All(a => board.Execute(a) == VerifiedMoveStatus.Applied) || !board.Won)
                throw new InvalidOperationException("Combined Add Rope and segment replay failed");
            while (board.Undo()) { }
            if (board.StateKey() != before || board.AddedRopes != 0)
                throw new InvalidOperationException("Combined replay undo failed");
            if (new[] { 1, 2, 5, 6, 8, 10, 15, 20, 25 }.Contains(level.id))
                results.Add(TargetedRecovery(level, settings));
        }
        File.WriteAllText(report, json.Serialize(results));
        Console.WriteLine("PASS: Add Rope transition, snapshot, Undo and Hint replay on all 25 levels.");
    }

    static void VerifyAsset(string path, int first = 1)
    {
        var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        var bank = json.Deserialize<SerializedBank>(File.ReadAllText(path));
        if (bank.schemaVersion != 1 || bank.levels.Length != 25) throw new InvalidOperationException("Pilot schema mismatch");
        var unique = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < bank.levels.Length; i++)
        {
            var level = bank.levels[i];
            string hash = ConfigHash(json, level.board, bank.addRope, level.addRopeCapacity);
            if (level.id != i + first || hash != level.configHash || !unique.Add(LayoutKey(level.board)))
                throw new InvalidOperationException("Invalid serialized Pilot level " + level.id + ": expected " + level.configHash + ", computed " + hash);
            var board = VerifiedBoard.FromSnapshot(level.board);
            string start = board.StateKey();
            foreach (var step in level.replay)
                if (step.Length != 3 || board.Execute(Move(step[0], step[1], step[2])) != VerifiedMoveStatus.Applied)
                    throw new InvalidOperationException("Serialized replay failed for Pilot " + level.id);
            if (!board.Won) throw new InvalidOperationException("Serialized replay did not win");
            while (board.Undo()) { }
            if (board.StateKey() != start) throw new InvalidOperationException("Serialized Undo did not restore state");
        }
        Console.WriteLine("PASS: all 25 serialized Pilot levels, config hashes, unique layout keys, replay and Undo.");
    }

    static List<Board.SegmentMove> SeedWitness(Level level)
    {
        var board = VerifiedBoard.FromLevel(level);
        var replay = VerifiedBoard.FromSnapshot(board.ExportSnapshot());
        var path = LegacyWitness(level);
        if (path.All(step => replay.Execute(step) == VerifiedMoveStatus.Applied) && replay.Won)
            return path;
        if (board.Solve(10000, out path) != VerifiedSearchStatus.Solved)
            throw new InvalidOperationException("No base witness for " + level.Name);
        replay = VerifiedBoard.FromSnapshot(board.ExportSnapshot());
        if (!path.All(step => replay.Execute(step) == VerifiedMoveStatus.Applied) || !replay.Won)
            throw new InvalidOperationException("Seed witness replay failed for " + level.Name);
        return path;
    }

    static readonly int[] MainBatchStarts = { 26, 51, 76, 101 };

    static void CheckMainBatchInputs(string bankPath, string pilotPath)
    {
        VerifyAsset(pilotPath);
        var bank = LevelBank.Parse(File.ReadAllText(bankPath));
        foreach (int start in MainBatchStarts)
        {
            for (int id = start; id < start + 25; id++)
                SeedWitness(bank.Get(Mode.Main)[id - 1]);
            Console.WriteLine("PASS: input witnesses Main " + start + "-" + (start + 24));
        }
    }

    static VerifiedBoard.Rope PreparedPot(int color)
    {
        return new VerifiedBoard.Rope(6, color, Enumerable.Repeat(color, 5).ToArray());
    }

    static VerifiedBoard PlaytestMechanics(out List<Board.SegmentMove> path)
    {
        int[] queueColors = { 2, 3, 4, 5, 2, 4, 3, 0 };
        var board = new VerifiedBoard(10, new[] {
            new VerifiedBoard.Rope(6, -1, new[] { 0, 0, 0, 0, 0, 0 }, new[] { 0 }),
            new VerifiedBoard.Rope(6, -1, new int[0]),
            new VerifiedBoard.Rope(6, 0, new[] { 0 }),
            new VerifiedBoard.Rope(6, 1, new[] { 1, 1, 1, 1, 1 }, null, VerifiedBoard.LockCondition.CollectType, 0, 1),
            new VerifiedBoard.Rope(6, -1, new[] { 2, 4, 3, 1 }),
            new VerifiedBoard.Rope(6, -1, new[] { 3, 4, 5, 2 })
        }, queueColors.Select(PreparedPot).ToArray());
        var replay = VerifiedBoard.FromSnapshot(board.ExportSnapshot());
        path = new List<Board.SegmentMove> { Move(0, 1, 1), Move(1, 0, 2) };
        foreach (var step in path)
            if (replay.Execute(step) != VerifiedMoveStatus.Applied) throw new InvalidOperationException("Special intro failed");
        int[] order = { 2, 1, 3, 4, 5, 2, 4, 3, 0 };
        foreach (int color in order)
        {
            int destination = Enumerable.Range(0, replay.Count).First(i => replay.Get(i) != null &&
                replay.Get(i).Target == color && replay.Get(i).Count == 5);
            int source = Enumerable.Range(0, replay.Count).First(i => i != destination && replay.Get(i) != null &&
                replay.Get(i).Target == -1 && replay.Get(i).Count > 0 &&
                replay.Get(i).At(replay.Get(i).Count - 1) == color);
            var step = Move(source, replay.Get(source).Count - 1, destination);
            if (replay.Execute(step) != VerifiedMoveStatus.Applied) throw new InvalidOperationException("Special queue failed");
            path.Add(step);
        }
        if (!replay.Won) throw new InvalidOperationException("Special level failed");
        return board;
    }

    static VerifiedBoard PlaytestHard(int id, int goal, out List<Board.SegmentMove> solution)
    {
        var rng = new Random(20261204 + id);
        const int colors = 6;
        int capacity = id == 5 ? 3 : 4;
        int queueLength = goal - colors;
        var queue = new VerifiedBoard.Rope[queueLength];
        for (int i = 0; i < queueLength; i++)
        {
            int color = (id + i) % colors;
            int next = (id + (i + 1) % queueLength) % colors;
            if (next == color)
                queue[i] = new VerifiedBoard.Rope(capacity, color, Enumerable.Repeat(color, capacity - 1).ToArray());
            else
                queue[i] = new VerifiedBoard.Rope(capacity, color, Enumerable.Repeat(color, capacity - 1).Concat(new[] { next }).ToArray());
        }

        // Rotate the final offset if it would make an immediately complete arrival.
        if (queue[queueLength - 1].Count < capacity)
        {
            int color = queue[queueLength - 1].Target;
            int next = (color + 1) % colors;
            queue[queueLength - 1] = new VerifiedBoard.Rope(capacity, color,
                Enumerable.Repeat(color, capacity - 1).Concat(new[] { next }).ToArray());
        }
        var balance = Enumerable.Repeat(capacity, colors).ToArray();
        foreach (var rope in queue)
        {
            balance[rope.Target] += rope.Capacity;
            for (int i = 0; i < rope.Count; i++) balance[rope.At(i)]--;
        }
        var flowers = Enumerable.Range(0, colors).SelectMany(color => Enumerable.Repeat(color, balance[color])).ToArray();
        VerifiedBoard best = null;
        solution = null;
        int bestScore = int.MinValue;
        for (int attempt = 0; attempt < 96; attempt++)
        {
            for (int i = flowers.Length - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                int swap = flowers[i];
                flowers[i] = flowers[j];
                flowers[j] = swap;
            }
            var ropes = new VerifiedBoard.Rope[7];
            for (int i = 0; i < colors; i++)
                ropes[i] = new VerifiedBoard.Rope(capacity, (id + i) % colors, flowers.Skip(i * capacity).Take(capacity).ToArray());
            ropes[6] = new VerifiedBoard.Rope(capacity, -1, new int[0]);
            var candidate = new VerifiedBoard(goal, ropes, queue);
            List<Board.SegmentMove> path;
            if (candidate.Solve(7500, out path) != VerifiedSearchStatus.Solved || path.Count < 22) continue;
            var opening = VerifiedBoard.FromSnapshot(candidate.ExportSnapshot());
            foreach (var move in path.Take(4)) opening.Execute(move);
            if (opening.Cups != 0) continue;
            int score = Score(candidate, path, "Hard");
            if (score <= bestScore) continue;
            bestScore = score;
            best = candidate;
            solution = path;
            if (score >= 85) break;
        }
        if (best == null) throw new InvalidOperationException("No Hard candidate found for " + id);
        return best;
    }

    static void ReworkPlaytest(string path)
    {
        var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        var raw = json.Deserialize<Dictionary<string, object>>(File.ReadAllText(path));
        var bank = json.Deserialize<SerializedBank>(File.ReadAllText(path));
        var rawLevels = ((System.Collections.IEnumerable)raw["levels"]).Cast<Dictionary<string, object>>().ToArray();
        foreach (int id in new[] { 5, 6, 10, 15, 25 })
        {
            var prior = bank.levels[id - 1];
            List<Board.SegmentMove> route;
            var board = id == 6 ? PlaytestMechanics(out route) : PlaytestHard(id, prior.board.Goal, out route);
            var row = rawLevels[id - 1];
            row["board"] = board.ExportSnapshot();
            row["replay"] = route.Select(step => new[] { step.Source, step.StartIndex, step.Destination }).ToArray();
            row["metrics"] = id == 6 ? (object)new { extraRope = "SUPPORTED_OPTIONAL", hidden = 1, locked = 1, colors = 6,
                solutionLength = route.Count, minDepth = "UNKNOWN", openingClassification = "PARTIAL_SPECIAL_PROFILE" } : Measure(board, route);
            row["sample"] = id == 6 ? (object)new { addRope = "NOT_USED_IN_BASE_SAMPLE" } : Sample(board, route, id + 20261204);
            if (id == 6)
            {
                row["guide"] = route.Select(step => new { source = step.Source, cut = step.StartIndex, destination = step.Destination }).ToArray();
                row["hintStatus"] = "GUIDED_WITNESS_ONLY_BEFORE_REVEAL_AND_UNLOCK";
                row["introduction"] = "HIDDEN_ROOT_AND_MATCHING_COLLECTION_LOCK";
            }
            row["integration"] = "RETEST_REQUIRED";
            Console.WriteLine("Reworked Pilot " + id + ", solution " + route.Count + " moves");
        }
        using (var writer = new StreamWriter(path))
        {
            writer.WriteLine("{\"schemaVersion\":1,\"status\":\"PROVISIONAL\",\"addRope\":" + json.Serialize(bank.addRope) + ",\"levels\":[");
            writer.WriteLine(string.Join("," + Environment.NewLine, rawLevels.Select(level => json.Serialize(level)).ToArray()));
            writer.WriteLine("]}");
        }
        UpdateAddRope(path);
        VerifyAsset(path);
    }

    static void Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "--rework-playtest")
        {
            ReworkPlaytest(args[1]);
            return;
        }
        if (args.Length == 3 && args[0] == "--add-rope")
        {
            UpdateAddRope(args[1]);
            VerifyAsset(args[1]);
            VerifyAddRopeAsset(args[1], args[2]);
            return;
        }
        if (args.Length == 2 && args[0] == "--verify")
        {
            VerifyAsset(args[1]);
            return;
        }
        if (args.Length == 3 && args[0] == "--check-main-batches")
        {
            CheckMainBatchInputs(args[1], args[2]);
            return;
        }
        bool batch = args.Length > 0 && args[0] == "--provisional-batch";
        if (batch && args.Length < 6)
            throw new ArgumentException("Pass batch start, seed bank, output, target profile and preceding banks.");
        int first = batch ? int.Parse(args[1]) : 1;
        if (batch && !MainBatchStarts.Contains(first))
            throw new ArgumentException("Use start 26, 51, 76 or 101.");
        if (batch && args.Length != 6 + Array.IndexOf(MainBatchStarts, first))
            throw new ArgumentException("Pass the balanced Pilot asset and each preceding batch output.");
        string bankPath = batch ? args[2] : args[0];
        string outputPath = batch ? args[3] : args[1];
        string profilePath = batch ? args[4] : args.Length > 2 ? args[2] : null;
        if (batch && (string.Equals(Path.GetFullPath(outputPath), Path.GetFullPath(bankPath), StringComparison.OrdinalIgnoreCase) ||
            args.Skip(5).Any(path => string.Equals(Path.GetFullPath(outputPath), Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase))))
            throw new ArgumentException("Batch output must be separate from all inputs.");
        var bank = LevelBank.Parse(File.ReadAllText(bankPath));
        var existing = new HashSet<string>(bank.Get(Mode.Main)
            .Select(level => LayoutKey(VerifiedBoard.FromLevel(level).ExportSnapshot())), StringComparer.Ordinal);
        if (batch)
        {
            var inputJson = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var produced = new HashSet<string>(StringComparer.Ordinal);
            int expectedId = 1;
            foreach (string inputPath in args.Skip(5))
            {
                var prior = inputJson.Deserialize<SerializedBank>(File.ReadAllText(inputPath));
                if (prior.schemaVersion != 1 || prior.levels.Length != 25)
                    throw new InvalidOperationException("Invalid preceding level bank.");
                foreach (var level in prior.levels)
                {
                    var key = LayoutKey(level.board);
                    if (level.id != expectedId++ || !produced.Add(key))
                        throw new InvalidOperationException("Earlier level order or duplicate layout.");
                    existing.Add(key);
                }
            }
        }
        var candidates = new List<object>();
        var profiles = new List<object>();
        int randomSeed = 74124 + first;
        var random = new Random(randomSeed);
        int generated = 0, redesigned = 0;
        for (int index = first - 1; index < first + 24; index++)
        {
            var level = bank.Get(Mode.Main)[index];
            VerifiedBoard board;
            List<Board.SegmentMove> witness;
            if (index == 0)
            {
                board = Tutorial();
                witness = new List<Board.SegmentMove> { Move(0, 2, 1), Move(0, 1, 2), Move(0, 0, 1) };
            }
            else
            {
                var seed = VerifiedBoard.FromLevel(level);
                Board.SegmentMove reverse;
                board = Mutate(seed, existing, index, out reverse);
                witness = SeedWitness(level);
                witness.Insert(0, reverse);
                string target = Target(index + 1);
                int best = Score(board, witness, target);
                var attempted = new HashSet<string>(StringComparer.Ordinal);
                bool changed = false;
                for (int attempt = 0; attempt < 48; attempt++)
                {
                    generated++;
                    var proposal = Generate(seed, random, target == "Easy");
                    if (proposal == null) continue;
                    var key = LayoutKey(proposal.ExportSnapshot());
                    if (!attempted.Add(key) || existing.Contains(key) || !proposal.MovesAvailable().Any()) continue;
                    List<Board.SegmentMove> path;
                    if (proposal.Solve(1200, out path) != VerifiedSearchStatus.Solved) continue;
                    int score = Score(proposal, path, target);
                    if (score <= best) continue;
                    best = score;
                    board = proposal;
                    witness = path;
                    changed = true;
                }
                if (changed) redesigned++;

            }
            var snapshot = board.ExportSnapshot();
            if (!existing.Add(LayoutKey(snapshot))) throw new InvalidOperationException("Duplicate candidate");
            var serializer = new JavaScriptSerializer();
            string configHash;
            using (var sha = System.Security.Cryptography.SHA256.Create())
                configHash = BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(serializer.Serialize(snapshot)))).Replace("-", "");
            List<Board.SegmentMove> hint;
            if (board.Solve(4000, out hint) != VerifiedSearchStatus.Solved || hint.Count == 0)
                throw new InvalidOperationException("Initial Hint unavailable");
            var hintReplay = VerifiedBoard.FromSnapshot(snapshot);
            if (!hint.All(step => hintReplay.Execute(step) == VerifiedMoveStatus.Applied) || !hintReplay.Won)
                throw new InvalidOperationException("Hint replay failed");
            profiles.Add(new { id = index + 1, difficulty = Target(index + 1), goal = snapshot.Goal,
                queue = snapshot.Queue.Length, source = "DESIGN_TARGET_WITH_UNITY_WORKING_GOAL" });

            candidates.Add(new {
                id = index + 1, target = Target(index + 1), status = "PROVISIONAL", workingGoal = snapshot.Goal,
                configHash, ruleVersion = "DESIGN-D01-D03", replayStatus = "PASS", undoStatus = "PASS", hintStatus = "PASS_WITNESS_STATES",
                solvability = "SOLVABILITY_PASS", integration = "NOT_TESTED", structuralDiversity = "DISTINCT_MODULO_ROPE_ORDER",
                introduction = index == 0 ? "ONE_OPENING_UI_NOT_TESTED" : "ORDINARY_ONLY",
                board = snapshot, replay = witness.Select(step => new[] { step.Source, step.StartIndex, step.Destination }),
                metrics = Measure(board, witness), sample = Sample(board, witness, 74126 + index) });
        }
        var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        using (var writer = new StreamWriter(outputPath))
        {
            writer.WriteLine("{\"schemaVersion\":1,\"status\":\"PROVISIONAL\",\"levels\":[");
            writer.WriteLine(string.Join("," + Environment.NewLine, candidates.Select(candidate => json.Serialize(candidate)).ToArray()));
            writer.WriteLine("]}");
        }
        UpdateAddRope(outputPath);
        VerifyAsset(outputPath, first);
        if (profilePath != null) File.WriteAllText(profilePath, json.Serialize(new { seed = randomSeed, generated, rejected = generated - redesigned, redesigned, retained = 25 - redesigned, profiles }));
        Console.WriteLine("PASS: 25 candidate solutions, Hint along each witness, complete Undo and multi-step samples.");
    }
}