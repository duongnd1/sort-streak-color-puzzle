using System;
using System.Collections.Generic;

namespace SortStreak
{
    public enum VerifiedMoveStatus { Applied, Rejected, Unsupported, InvalidConfig }
    public enum VerifiedSearchStatus { Solved, NoLegalMove, Exhausted, LimitReached, Unsupported, Timeout, InvalidConfig }

    [Flags]
    public enum VerifiedDependency
    {
        None = 0, UnknownLock = 1, CoveredDestination = 2, HiddenInteraction = 4,
        UnknownColor = 8, WrongTargetFull = 16, LockResolution = 32,
        MultipleUnlocks = 64, OtherFullRope = 128, MissingArrival = 256,
        SpecialArrival = 512, VariableArrivalCapacity = 1024, ImmediateArrivalCollection = 2048,
        FinalWithArrival = 4096, NeutralFull = 8192
    }

    // Separate profile. Existing boards and their two-coordinate witnesses retain legacy behavior.
    public sealed class VerifiedBoard
    {
        public enum LockCondition { None, CollectType, CollectCount, Unknown }

        public sealed class Rope
        {
            public readonly int Capacity;
            public readonly int Target;
            public readonly LockCondition Condition;
            public readonly int LockValue;
            public readonly int Threshold;
            private readonly int[] flowers;
            private readonly HashSet<int> covered;
            private string searchKey;

            public Rope(int capacity, int target, int[] flowers, int[] coveredIndices = null,
                LockCondition condition = LockCondition.None, int lockValue = 0, int threshold = 0)
            {
                if (flowers == null || capacity < 1 || flowers.Length > capacity || target < -1 ||
                    condition < LockCondition.None || condition > LockCondition.Unknown)
                    throw new ArgumentException("Invalid rope configuration.");
                Capacity = capacity;
                Target = target;
                Condition = condition;
                LockValue = lockValue;
                Threshold = threshold;
                this.flowers = (int[])flowers.Clone();
                covered = new HashSet<int>(coveredIndices ?? new int[0]);
                foreach (int index in covered)
                    if (index < 0 || index >= flowers.Length)
                        throw new ArgumentOutOfRangeException("coveredIndices");
                for (int i = 0; i < flowers.Length; i++)
                    if (flowers[i] < -1 || (flowers[i] < 0 && !covered.Contains(i)))
                        throw new ArgumentException("A visible flower must have a color.");
            }

            public int Count { get { return flowers.Length; } }
            public int At(int index) { return IsCovered(index) ? -1 : flowers[index]; }
            public bool IsCovered(int index) { return covered.Contains(index); }
            internal bool HasMechanics { get { return covered.Count > 0 || Condition != LockCondition.None; } }
            internal bool HasCovered { get { return covered.Count > 0; } }
            internal int ConfiguredColor(int index) { return flowers[index]; }
            internal Rope Unlocked() { return new Rope(Capacity, Target, flowers, new List<int>(covered).ToArray()); }
            internal RopeSnapshot Snapshot()
            {
                var indices = new List<int>(covered);
                indices.Sort();
                return new RopeSnapshot {
                    Capacity = Capacity, Target = Target, Flowers = (int[])flowers.Clone(),
                    Covered = indices.ToArray(), Condition = Condition, LockValue = LockValue, Threshold = Threshold
                };
            }

            internal string SearchKey()
            {
                if (searchKey != null) return searchKey;
                var key = new System.Text.StringBuilder().Append(Capacity).Append(':').Append(Target).Append(':');
                foreach (int flower in flowers) key.Append(flower).Append(',');
                searchKey = key.ToString();
                return searchKey;
            }
        }

        private sealed class State
        {
            internal Rope[] Ropes;
            internal int Cups;
            internal int Next;
            internal int AddedRopes;
        }

        private readonly Stack<State> undo = new Stack<State>();
        private readonly Rope[] incoming;
        private State state;
        public readonly int Goal;

        public VerifiedBoard(int goal, Rope[] ropes, params Rope[] incoming)
        {
            Goal = goal;
            state = new State { Ropes = (Rope[])ropes.Clone() };
            this.incoming = (Rope[])incoming.Clone();
        }

        private VerifiedBoard(VerifiedBoard original)
        {
            Goal = original.Goal;
            incoming = original.incoming;
            state = original.state;
        }

        public static VerifiedBoard FromLevel(Level level)
        {
            Converter<Column, Rope> convert = column => column == null ? null :
                new Rope(column.Capacity, column.Target, column.Pieces.ToArray());
            return new VerifiedBoard(level.Goal, Array.ConvertAll(level.Start, convert),
                Array.ConvertAll(level.Incoming, convert));
        }

        internal static VerifiedBoard CreatePreview()
        {
            return new VerifiedBoard(2, new[] {
                new Rope(6, -1, new[] { 1, 0 }),
                new Rope(6, 0, new[] { 0, 0, 0, 0, 0 }),
                new Rope(6, 1, new[] { 1, 1, 1, 1 }),
                new Rope(6, -1, new[] { 2, 3 }),
                new Rope(6, -1, new int[0])
            }, new Rope(6, -1, new[] { 1 }));
        }

        internal static VerifiedBoard CreateEffectsPreview()
        {
            return new VerifiedBoard(1, new[] {
                new Rope(6, 0, new[] { 0, 0, 0, 0, 0, 0 }, new[] { 0 }),
                new Rope(6, -1, new int[0]),
                new Rope(6, 0, new[] { 0 }),
                new Rope(6, 1, new[] { 1 }, null, LockCondition.CollectType, 0, 1)
            });
        }

        public int Count { get { return state.Ropes.Length; } }
        public int Cups { get { return state.Cups; } }
        public int Moves { get { return undo.Count; } }
        public int Incoming { get { return incoming.Length - state.Next; } }
        public bool Won { get { return Cups >= Goal; } }
        public Rope Get(int index) { return state.Ropes[index]; }

        [Serializable]
        public sealed class AddRopeSettings
        {
            public int UnlockLevel, UsageLimit, Cost;

            public bool IsUnlocked(int clearedLevel)
            {
                return UnlockLevel > 0 && clearedLevel == UnlockLevel;
            }
        }

        public int AddedRopes { get { return state.AddedRopes; } }

        public VerifiedMoveStatus InspectAddRope(AddRopeSettings settings, int capacity, int clearedLevel)
        {
            if (!HasValidConfiguration() || settings == null || settings.UnlockLevel < 1 ||
                settings.UsageLimit < 1 || settings.Cost != 0 || capacity < 1)
                return VerifiedMoveStatus.InvalidConfig;
            return !Won && settings.IsUnlocked(clearedLevel) && AddedRopes < settings.UsageLimit
                ? VerifiedMoveStatus.Applied : VerifiedMoveStatus.Rejected;
        }

        public VerifiedMoveStatus AddRope(AddRopeSettings settings, int capacity, int clearedLevel)
        {
            var result = InspectAddRope(settings, capacity, clearedLevel);
            if (result != VerifiedMoveStatus.Applied) return result;

            var ropes = new Rope[Count + 1];
            Array.Copy(state.Ropes, ropes, Count);
            ropes[Count] = new Rope(capacity, -1, new int[0]);
            undo.Push(state);
            state = new State { Ropes = ropes, Cups = Cups, Next = state.Next, AddedRopes = AddedRopes + 1 };
            return result;
        }

        [Serializable]
        public sealed class RopeSnapshot
        {
            public int Capacity, Target, LockValue, Threshold;
            public int[] Flowers, Covered;
            public LockCondition Condition;
        }

        [Serializable]
        public sealed class BoardSnapshot
        {
            public int Version = 1;
            public int Goal, Cups, QueueCursor, AddedRopes;
            public RopeSnapshot[] Ropes, Queue;
        }

        // This is an engine snapshot containing covered color data, not a player-visible export.
        public BoardSnapshot ExportSnapshot()
        {
            return new BoardSnapshot {
                Goal = Goal, Cups = Cups, QueueCursor = state.Next, AddedRopes = AddedRopes,
                Ropes = Array.ConvertAll(state.Ropes, r => r == null ? null : r.Snapshot()),
                Queue = Array.ConvertAll(incoming, r => r == null ? null : r.Snapshot())
            };
        }

        public static VerifiedBoard FromSnapshot(BoardSnapshot snapshot)
        {
            if (snapshot == null || snapshot.Version != 1 || snapshot.Goal < 1 || snapshot.Cups < 0 ||
                snapshot.Cups > snapshot.Goal || snapshot.Ropes == null || snapshot.Ropes.Length == 0 ||
                snapshot.AddedRopes < 0 || snapshot.AddedRopes >= snapshot.Ropes.Length ||
                snapshot.Queue == null || snapshot.QueueCursor < 0 || snapshot.QueueCursor > snapshot.Queue.Length)
                throw new ArgumentException("Invalid verified board snapshot.");
            Converter<RopeSnapshot, Rope> restore = r => r == null ? null :
                new Rope(r.Capacity, r.Target, r.Flowers, r.Covered, r.Condition, r.LockValue, r.Threshold);
            var board = new VerifiedBoard(snapshot.Goal, Array.ConvertAll(snapshot.Ropes, restore),
                Array.ConvertAll(snapshot.Queue, restore));
            board.state.Cups = snapshot.Cups;
            board.state.Next = snapshot.QueueCursor;
            board.state.AddedRopes = snapshot.AddedRopes;
            return board;
        }

        internal static bool FitsSegment(int size, int boundaryColor, int freeSlots, int? targetEnd)
        {
            return size <= freeSlots && (!targetEnd.HasValue || targetEnd.Value == boundaryColor);
        }

        private bool HasSpecialMechanics()
        {
            foreach (Rope rope in state.Ropes)
                if (rope != null && rope.HasMechanics)
                    return true;
            return false;
        }

        internal bool HasValidConfiguration()
        {
            if (Goal < 1 || Count == 0) return false;
            for (int i = state.Next; i < incoming.Length; i++)
                if (incoming[i] == null) return false;
            return true;
        }

        internal bool SupportsOrdinarySearch()
        {
            if (!HasValidConfiguration() || HasSpecialMechanics())
                return false;
            for (int i = state.Next; i < incoming.Length; i++)
                if (incoming[i].HasMechanics)
                    return false;
            return true;
        }

        private static int UniformColor(Rope rope)
        {
            if (rope.Count == 0)
                return -1;
            int color = rope.At(0);
            for (int i = 1; i < rope.Count; i++)
                if (rope.At(i) != color)
                    return -1;
            return color;
        }

        // DESIGN_APPROVED: a full column can collect only if it has a matching target.
        private static bool IsCollectible(Rope rope)
        {
            return rope.Target >= 0 && rope.Count == rope.Capacity && UniformColor(rope) == rope.Target;
        }

        private VerifiedMoveStatus Plan(Board.SegmentMove move, out Rope sourceAfter,
            out Rope destinationAfter, out bool collection, out VerifiedDependency dependency)
        {
            sourceAfter = destinationAfter = null;
            collection = false;
            dependency = VerifiedDependency.None;
            if (!HasValidConfiguration())
                return VerifiedMoveStatus.InvalidConfig;
            if (Won || move.Source == move.Destination || move.Source < 0 || move.Source >= Count ||
                move.Destination < 0 || move.Destination >= Count)
                return VerifiedMoveStatus.Rejected;

            Rope source = Get(move.Source), destination = Get(move.Destination);
            if (source == null || destination == null || move.StartIndex < 0 || move.StartIndex >= source.Count)
                return VerifiedMoveStatus.Rejected;
            if (source.Condition == LockCondition.Unknown || destination.Condition == LockCondition.Unknown)
                dependency |= VerifiedDependency.UnknownLock;
            if (dependency != VerifiedDependency.None)
                return VerifiedMoveStatus.Unsupported;
            if (source.Condition != LockCondition.None || destination.Condition != LockCondition.None)
                return VerifiedMoveStatus.Rejected;
            int size = source.Count - move.StartIndex;
            if (destination.HasCovered)
                dependency |= VerifiedDependency.CoveredDestination;
            bool reveal = source.HasCovered;
            if (reveal && (source.Capacity != 6 || destination.Capacity != 6 || source.Count != 6 ||
                move.StartIndex != 1 || destination.Count != 0 || !source.IsCovered(0) ||
                source.ConfiguredColor(0) < 0))
                dependency |= VerifiedDependency.HiddenInteraction;
            for (int i = move.StartIndex; i < source.Count; i++)
                if (source.At(i) < 0 || (reveal && source.At(i) != source.At(move.StartIndex)))
                    dependency |= VerifiedDependency.UnknownColor;
            if (dependency != VerifiedDependency.None)
                return VerifiedMoveStatus.Unsupported;

            if (!FitsSegment(size, source.At(move.StartIndex), destination.Capacity - destination.Count,
                destination.Count == 0 ? (int?)null : destination.At(destination.Count - 1)))
                return VerifiedMoveStatus.Rejected;

            var kept = new int[move.StartIndex];
            var joined = new int[destination.Count + size];
            for (int i = 0; i < kept.Length; i++)
                kept[i] = source.ConfiguredColor(i);
            for (int i = 0; i < destination.Count; i++)
                joined[i] = destination.At(i);
            for (int i = 0; i < size; i++)
                joined[destination.Count + i] = source.At(move.StartIndex + i);
            sourceAfter = new Rope(source.Capacity, source.Target, kept);
            destinationAfter = new Rope(destination.Capacity, destination.Target, joined);
            if (!IsCollectible(destinationAfter))
                return VerifiedMoveStatus.Applied;

            int color = destinationAfter.Target;
            int matchingLocks = 0;
            for (int i = 0; i < Count; i++)
            {
                Rope rope = Get(i);
                if (rope == null)
                    continue;
                if (rope.Condition != LockCondition.None)
                {
                    if (rope.Condition != LockCondition.CollectType || rope.Threshold != 1)
                        dependency |= VerifiedDependency.LockResolution;
                    if (rope.LockValue == color && ++matchingLocks > 1)
                        dependency |= VerifiedDependency.MultipleUnlocks;
                }
                else if (i != move.Source && i != move.Destination && IsCollectible(rope))
                    dependency |= VerifiedDependency.OtherFullRope;
            }
            if (Incoming > 0)
            {
                Rope next = incoming[state.Next];
                if (next.HasMechanics) dependency |= VerifiedDependency.SpecialArrival;
                // DESIGN_APPROVED: each arrival keeps its own declared capacity.
                if (IsCollectible(next)) dependency |= VerifiedDependency.ImmediateArrivalCollection;
                if (Cups + 1 >= Goal) dependency |= VerifiedDependency.FinalWithArrival;
            }
            if (dependency != VerifiedDependency.None)
                return VerifiedMoveStatus.Unsupported;
            collection = true;
            return VerifiedMoveStatus.Applied;
        }

        public VerifiedMoveStatus Inspect(Board.SegmentMove move)
        {
            VerifiedDependency dependency;
            return Inspect(move, out dependency);
        }

        public VerifiedMoveStatus Inspect(Board.SegmentMove move, out VerifiedDependency dependency)
        {
            Rope source, destination;
            bool collection;
            return Plan(move, out source, out destination, out collection, out dependency);
        }

        public VerifiedMoveStatus Execute(Board.SegmentMove move, ICollection<int> arrivals = null)
        {
            VerifiedDependency ignored;
            return Execute(move, arrivals, true, out ignored);
        }

        private VerifiedMoveStatus Execute(Board.SegmentMove move, ICollection<int> arrivals, bool retainHistory, out VerifiedDependency dependency)
        {
            Rope source, destination;
            bool collection;
            var outcome = Plan(move, out source, out destination, out collection, out dependency);
            if (outcome != VerifiedMoveStatus.Applied)
                return outcome;
            var next = new State { Ropes = (Rope[])state.Ropes.Clone(), Cups = Cups, Next = state.Next, AddedRopes = AddedRopes };
            next.Ropes[move.Source] = source;
            next.Ropes[move.Destination] = destination;
            if (collection)
            {
                next.Cups++;
                next.Ropes[move.Destination] = Incoming == 0 ? null : incoming[next.Next++];
                if (next.Ropes[move.Destination] != null && arrivals != null)
                    arrivals.Add(move.Destination);
                for (int i = 0; i < next.Ropes.Length; i++)
                {
                    Rope rope = next.Ropes[i];
                    if (rope != null && rope.Condition == LockCondition.CollectType &&
                        rope.LockValue == destination.Target)
                        next.Ropes[i] = rope.Unlocked();
                }
            }
            if (retainHistory) undo.Push(state);
            state = next;
            return outcome;
        }

        public bool Undo()
        {
            if (undo.Count == 0)
                return false;
            state = undo.Pop();
            return true;
        }

        private IEnumerable<Board.SegmentMove> Candidates()
        {
            for (int from = 0; from < Count; from++)
            {
                Rope rope = Get(from);
                if (rope == null)
                    continue;
                for (int cut = 0; cut < rope.Count; cut++)
                    for (int to = 0; to < Count; to++)
                        if (from != to)
                            yield return new Board.SegmentMove(from, cut, to);
            }
        }

        public IEnumerable<Board.SegmentMove> MovesAvailable()
        {
            foreach (var move in Candidates())
                if (Inspect(move) == VerifiedMoveStatus.Applied)
                    yield return move;
        }

        internal int CountOpenings(out int unsupported)
        {
            int legal = 0;
            unsupported = 0;
            foreach (var move in Candidates())
            {
                var status = Inspect(move);
                if (status == VerifiedMoveStatus.Applied) legal++;
                if (status == VerifiedMoveStatus.Unsupported) unsupported++;
            }
            return legal;
        }

        public string StateKey()
        {
            var key = new System.Text.StringBuilder().Append(Cups).Append('/').Append(state.Next).Append('/').Append(AddedRopes);
            foreach (Rope rope in state.Ropes)
            {
                key.Append('|');
                if (rope == null)
                    continue;
                key.Append(rope.Capacity).Append(':').Append(rope.Target).Append(':');
                key.Append((int)rope.Condition).Append(':').Append(rope.LockValue)
                    .Append(':').Append(rope.Threshold).Append(':');
                for (int i = 0; i < rope.Count; i++)
                {
                    if (rope.IsCovered(i))
                        key.Append('?');
                    key.Append(rope.ConfiguredColor(i)).Append(',');
                }
            }
            return key.ToString();
        }

        private sealed class SearchNode
        {
            internal VerifiedBoard Board;
            internal SearchNode Parent;
            internal Board.SegmentMove Action;
            internal int Score, Depth, Sequence;
        }

        private sealed class SearchOrder : IComparer<SearchNode>
        {
            public int Compare(SearchNode a, SearchNode b)
            {
                int compare = b.Board.Cups.CompareTo(a.Board.Cups);
                if (compare == 0) compare = b.Score.CompareTo(a.Score);
                if (compare == 0) compare = a.Depth.CompareTo(b.Depth);
                return compare == 0 ? a.Sequence.CompareTo(b.Sequence) : compare;
            }
        }

        private string CanonicalSearchKey()
        {
            var keys = new string[Count];
            for (int i = 0; i < keys.Length; i++)
                keys[i] = Get(i) == null ? "" : Get(i).SearchKey();
            Array.Sort(keys, StringComparer.Ordinal);
            return Cups + "/" + state.Next + "/" + AddedRopes + "|" + string.Join("|", keys);
        }

        private int SearchScore()
        {
            int score = 0;
            foreach (Rope rope in state.Ropes)
            {
                if (rope == null) continue;
                if (rope.Count == 0)
                {
                    score += 8;
                    continue;
                }
                if (rope.Target < 0) continue;
                int prefix = 0;
                while (prefix < rope.Count && rope.At(prefix) == rope.Target)
                    prefix++;
                score += prefix * prefix * 4 - (rope.Count - prefix);
            }
            return score;
        }

        private static List<Board.SegmentMove> PathTo(SearchNode node)
        {
            var path = new List<Board.SegmentMove>();
            for (; node.Parent != null; node = node.Parent)
                path.Add(node.Action);
            path.Reverse();
            return path;
        }

        public sealed class SearchMetrics
        {
            public int Explored, Unique, Duplicates, UnsupportedTransitions, Frontier;
            public VerifiedDependency Dependencies;
            public bool OutsideOrdinaryScope;
            public long PeakManagedBytes;
        }

        public VerifiedSearchStatus Solve(int limit, out List<Board.SegmentMove> solution)
        {
            SearchMetrics metrics;
            return Solve(limit, 0, out solution, out metrics);
        }

        public VerifiedSearchStatus Solve(int limit, int milliseconds, out List<Board.SegmentMove> solution,
            out SearchMetrics metrics)
        {
            metrics = new SearchMetrics();
            var timer = System.Diagnostics.Stopwatch.StartNew();
            long heapStart = GC.GetTotalMemory(false);
            solution = null;
            if (!HasValidConfiguration())
                return VerifiedSearchStatus.InvalidConfig;
            if (!SupportsOrdinarySearch())
            {
                metrics.OutsideOrdinaryScope = true;
                return VerifiedSearchStatus.Unsupported;
            }
            if (limit < 1)
                return VerifiedSearchStatus.LimitReached;

            var pending = new SortedSet<SearchNode>(new SearchOrder());
            // Ordinary transitions do not read display order. Equivalent permutations
            // have the same successors up to permutation and keep the same queue cursor.
            var seen = new HashSet<string>(StringComparer.Ordinal) { CanonicalSearchKey() };
            metrics.Unique = 1;
            pending.Add(new SearchNode { Board = this, Score = SearchScore() });
            int sequence = 0;
            bool firstHasMove = false, unsupported = false, truncated = false;
            while (pending.Count > 0)
            {
                metrics.Frontier = pending.Count;
                if (milliseconds > 0 && timer.ElapsedMilliseconds >= milliseconds)
                    return VerifiedSearchStatus.Timeout;
                SearchNode node = pending.Min;
                pending.Remove(node);
                metrics.Explored++;
                if ((metrics.Explored & 63) == 1)
                {
                    long heap = GC.GetTotalMemory(false);
                    metrics.PeakManagedBytes = Math.Max(metrics.PeakManagedBytes, heap);
                    if (heap - heapStart > 128L * 1024 * 1024)
                        return VerifiedSearchStatus.LimitReached;
                }
                if (node.Board.Won)
                {
                    solution = PathTo(node);
                    return VerifiedSearchStatus.Solved;
                }
                foreach (var action in node.Board.Candidates())
                {
                    Rope source = node.Board.Get(action.Source), target = node.Board.Get(action.Destination);
                    // Cheap necessary conditions before allocating a candidate board.
                    if (target == null || !FitsSegment(source.Count - action.StartIndex,
                        source.At(action.StartIndex), target.Capacity - target.Count,
                        target.Count == 0 ? (int?)null : target.At(target.Count - 1)))
                        continue;
                    var next = new VerifiedBoard(node.Board);
                    VerifiedDependency dependency;
                    var status = next.Execute(action, null, false, out dependency);
                    if (status == VerifiedMoveStatus.Unsupported)
                    {
                        unsupported = true;
                        metrics.UnsupportedTransitions++;
                        metrics.Dependencies |= dependency;
                    }
                    if (status != VerifiedMoveStatus.Applied)
                        continue;
                    firstHasMove |= node.Parent == null;
                    string key = next.CanonicalSearchKey();
                    if (next.Won)
                    {
                        metrics.Unique++;
                        solution = PathTo(new SearchNode { Parent = node, Action = action });
                        return VerifiedSearchStatus.Solved;
                    }
                    if (seen.Count >= limit)
                    {
                        if (seen.Contains(key)) metrics.Duplicates++;
                        else truncated = true;
                        continue;
                    }
                    if (!seen.Add(key))
                    {
                        metrics.Duplicates++;
                        continue;
                    }
                    metrics.Unique++;
                    pending.Add(new SearchNode { Board = next, Parent = node, Action = action,
                        Depth = node.Depth + 1, Score = next.SearchScore(), Sequence = ++sequence });
                }
            }
            metrics.Frontier = 0;
            if (truncated)
                return VerifiedSearchStatus.LimitReached;
            if (unsupported)
                return VerifiedSearchStatus.Unsupported;
            return firstHasMove ? VerifiedSearchStatus.Exhausted : VerifiedSearchStatus.NoLegalMove;
        }
    }
}
