using System;
using System.Collections.Generic;

namespace SortStreak
{
    public enum VerifiedMoveStatus { Applied, Rejected, Unsupported, InvalidConfig }
    public enum VerifiedSearchStatus { Solved, NoLegalMove, Exhausted, LimitReached, Unsupported, Timeout, InvalidConfig }

    public enum VerifiedPositionStatus { Playable, Won, NoLegalMove, Unknown, InvalidConfig }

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
            internal int CoveredCount { get { return covered.Count; } }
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
            internal SortedDictionary<int, int> ColorCollections;
        }

        private readonly Stack<State> undo = new Stack<State>();
        private readonly Rope[] incoming;
        private State state;
        private int undoFloor;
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

        internal static VerifiedBoard CreateCoveredArrivalPreview()
        {
            return new VerifiedBoard(2, new[] {
                new Rope(6, -1, new[] { 0 }),
                new Rope(6, 0, new[] { 0, 0, 0, 0, 0 }),
                new Rope(6, -1, new[] { 1 }),
                new Rope(6, 1, new[] { 1, 1, 1, 1, 1 })
            }, new Rope(6, 2, new[] { 1, 3, 2, 0, 2, 2 }, new[] { 1 }));
        }

        internal enum MechanicProbe { CoveredSource, CoveredDestination, MultipleCovers, CoveredDrag,
            CountLock, SameColorLocks, QueuedLock, CollectionArrivalUnlock, DeadlockRopeGrant }

        internal static VerifiedBoard CreateMechanicProbe(MechanicProbe probe)
        {
            var one = new Rope(6, -1, new[] { 0 });
            var pot = new Rope(6, 0, new[] { 0, 0, 0, 0, 0 });
            var empty = new Rope(6, -1, new int[0]);
            var colorLock = new Rope(6, 2, new[] { 2 }, null, LockCondition.CollectType, 0, 1);
            switch (probe)
            {
                case MechanicProbe.CoveredSource:
                    return new VerifiedBoard(2, new[] { new Rope(6, -1, new[] { 1, 2, 3, 1, 0 }, new[] { 2 }), pot, empty });
                case MechanicProbe.CoveredDestination:
                    return new VerifiedBoard(2, new[] { new Rope(6, -1, new[] { 0, 0 }),
                        new Rope(6, 0, new[] { 0, 0, 0, 0 }, new[] { 0 }), empty });
                case MechanicProbe.MultipleCovers:
                    return new VerifiedBoard(2, new[] { new Rope(6, 0, new[] { 0, 1, 2, 0, 0, 0 }, new[] { 0, 2 }), empty });
                case MechanicProbe.CoveredDrag:
                    return new VerifiedBoard(2, new[] { new Rope(6, 0, new[] { 0, 1, 0, 1, 0, 0 }, new[] { 2 }), empty });
                case MechanicProbe.CountLock:
                    return new VerifiedBoard(2, new[] { one, pot, new Rope(6, 2, new[] { 2 }, null, LockCondition.CollectCount, 0, 2) });
                case MechanicProbe.SameColorLocks:
                    return new VerifiedBoard(2, new[] { one, pot, colorLock, colorLock });
                case MechanicProbe.QueuedLock:
                    return new VerifiedBoard(2, new[] { one, pot, empty }, colorLock);
                case MechanicProbe.CollectionArrivalUnlock:
                    return new VerifiedBoard(2, new[] { one, pot, colorLock },
                        new Rope(6, 2, new[] { 1, 3, 2, 0, 2, 2 }, new[] { 1 }));
                case MechanicProbe.DeadlockRopeGrant:
                    return new VerifiedBoard(2, new[] {
                        new Rope(6, 0, new[] { 0, 0, 0, 0, 0, 1 }),
                        new Rope(6, 1, new[] { 1, 1, 1, 1, 1, 0 })
                    });
                default:
                    throw new ArgumentOutOfRangeException("probe");
            }
        }

        public int Count { get { return state.Ropes.Length; } }
        public int Cups { get { return state.Cups; } }
        public int Moves { get { return undo.Count; } }
        public bool CanUndo { get { return undo.Count > undoFloor; } }
        public int Incoming { get { return incoming.Length - state.Next; } }
        public bool Won { get { return Cups >= Goal; } }
        public Rope Get(int index) { return state.Ropes[index]; }

        public int? RemainingCollectionsForLock(int index)
        {
            Rope rope = Get(index);
            if (rope == null || rope.Threshold < 1) return null;
            if (rope.Condition == LockCondition.CollectCount) return Math.Max(0, rope.Threshold - Cups);
            if (rope.Condition != LockCondition.CollectType || rope.LockValue < 0) return null;
            int matching = 0;
            if (state.ColorCollections != null)
                state.ColorCollections.TryGetValue(rope.LockValue, out matching);
            return Math.Max(0, rope.Threshold - matching);
        }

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

            undo.Push(state);
            AppendNeutralRope(capacity);
            return result;
        }

        // Applies a fulfillment reported by the host after authorization. Currency handling belongs to that host.
        public VerifiedMoveStatus ApplyDeadlockRopeGrant(int capacity)
        {
            if (!HasValidConfiguration() || capacity < 1) return VerifiedMoveStatus.InvalidConfig;
            if (AddedRopes != 0) return VerifiedMoveStatus.Rejected;
            var position = GetPositionStatus();
            if (position != VerifiedPositionStatus.NoLegalMove && position != VerifiedPositionStatus.Unknown)
                return VerifiedMoveStatus.Rejected;

            // The host may have confirmed a deadlock with boundaries this profile treats as unknown.
            AppendNeutralRope(capacity);
            // The reference does not establish what Undo does across a paid grant.
            undoFloor = undo.Count;
            return VerifiedMoveStatus.Applied;
        }

        private void AppendNeutralRope(int capacity)
        {
            var ropes = new Rope[Count + 1];
            Array.Copy(state.Ropes, ropes, Count);
            ropes[Count] = new Rope(capacity, -1, new int[0]);
            state = new State { Ropes = ropes, Cups = Cups, Next = state.Next, AddedRopes = AddedRopes + 1,
                ColorCollections = state.ColorCollections };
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
            public int[] ColorCollectionPairs;
        }

        // This is an engine snapshot containing covered color data, not a player-visible export.
        public BoardSnapshot ExportSnapshot()
        {
            return new BoardSnapshot {
                Goal = Goal, Cups = Cups, QueueCursor = state.Next, AddedRopes = AddedRopes,
                ColorCollectionPairs = CollectionPairs(),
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
            var pairs = snapshot.ColorCollectionPairs;
            if (pairs != null && pairs.Length > 0)
            {
                if (pairs.Length % 2 != 0) throw new ArgumentException("Invalid color collection counters.");
                board.state.ColorCollections = new SortedDictionary<int, int>();
                int total = 0;
                for (int i = 0; i < pairs.Length; i += 2)
                {
                    if (pairs[i] < 0 || pairs[i + 1] <= 0 || pairs[i + 1] > snapshot.Cups - total)
                        throw new ArgumentException("Invalid color collection counters.");
                    board.state.ColorCollections.Add(pairs[i], pairs[i + 1]);
                    total += pairs[i + 1];
                }
                if (total != snapshot.Cups) throw new ArgumentException("Incomplete color collection counters.");
            }
            if (snapshot.Cups > 0 && board.HasMultiColorThreshold() && board.state.ColorCollections == null)
                throw new ArgumentException("Missing color collection counters.");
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

        private static bool CanMaterializeArrival(Rope rope)
        {
            return rope.Condition == LockCondition.None; // D08; locked arrivals remain outside this profile.
        }

        private bool HasMultiColorThreshold()
        {
            foreach (var rope in state.Ropes)
                if (rope != null && rope.Condition == LockCondition.CollectType && rope.Threshold > 1) return true;
            return false;
        }

        private int[] CollectionPairs()
        {
            if (state.ColorCollections == null) return null;
            var pairs = new int[state.ColorCollections.Count * 2];
            int i = 0;
            foreach (var entry in state.ColorCollections)
            {
                pairs[i++] = entry.Key;
                pairs[i++] = entry.Value;
            }
            return pairs;
        }

        private static bool IsSupportedLock(Rope rope)
        {
            return rope.Condition == LockCondition.None || rope.Threshold > 0 &&
                (rope.Condition == LockCondition.CollectCount ||
                rope.Condition == LockCondition.CollectType && rope.LockValue >= 0);
        }

        internal bool SupportsDifficultySearch()
        {
            return HasValidConfiguration() && SupportsVerifiedSearch();
        }

        internal bool ContainsCoveredFlowers()
        {
            foreach (Rope rope in state.Ropes)
                if (rope != null && rope.HasCovered) return true;
            for (int i = state.Next; i < incoming.Length; i++)
                if (incoming[i] != null && incoming[i].HasCovered) return true;
            return false;
        }

        private bool SupportsVerifiedSearch()
        {
            for (int i = 0; i < Count; i++)
            {
                Rope rope = Get(i);
                if (rope == null) continue;
                if (!IsSupportedLock(rope)) return false;
            }
            for (int i = state.Next; i < incoming.Length; i++)
                if (!CanMaterializeArrival(incoming[i])) return false;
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
            if (source.IsCovered(move.StartIndex)) dependency |= VerifiedDependency.HiddenInteraction;
            if (destination.Count > 0 && destination.IsCovered(destination.Count - 1))
                dependency |= VerifiedDependency.CoveredDestination;
            int exposed = move.StartIndex - 1;
            if (exposed >= 0 && source.IsCovered(exposed) && source.ConfiguredColor(exposed) < 0)
                dependency |= VerifiedDependency.UnknownColor;
            if (dependency != VerifiedDependency.None) return VerifiedMoveStatus.Unsupported;

            if (!FitsSegment(size, source.At(move.StartIndex), destination.Capacity - destination.Count,
                destination.Count == 0 ? (int?)null : destination.At(destination.Count - 1)))
                return VerifiedMoveStatus.Rejected;

            var kept = new int[move.StartIndex];
            var joined = new int[destination.Count + size];
            List<int> sourceMask = source.HasCovered ? new List<int>() : null;
            List<int> targetMask = source.HasCovered || destination.HasCovered ? new List<int>() : null;
            for (int i = 0; i < kept.Length; i++)
            {
                kept[i] = source.ConfiguredColor(i);
                // D05/D06: expose only the flower newly left at the free end.
                if (i != exposed && source.IsCovered(i)) sourceMask.Add(i);
            }
            for (int i = 0; i < destination.Count; i++)
            {
                joined[i] = destination.ConfiguredColor(i);
                if (destination.IsCovered(i)) targetMask.Add(i);
            }
            for (int i = 0; i < size; i++)
            {
                joined[destination.Count + i] = source.ConfiguredColor(move.StartIndex + i);
                if (source.IsCovered(move.StartIndex + i)) targetMask.Add(destination.Count + i);
            }
            sourceAfter = new Rope(source.Capacity, source.Target, kept, sourceMask == null ? null : sourceMask.ToArray());
            destinationAfter = new Rope(destination.Capacity, destination.Target, joined, targetMask == null ? null : targetMask.ToArray());
            if (!IsCollectible(destinationAfter))
                return VerifiedMoveStatus.Applied;



            for (int i = 0; i < Count; i++)
            {
                Rope rope = Get(i);
                if (rope == null)
                    continue;
                if (rope.Condition != LockCondition.None)
                {
                    if (!IsSupportedLock(rope)) dependency |= VerifiedDependency.LockResolution;
                }
                else if (i != move.Source && i != move.Destination && IsCollectible(rope))
                    dependency |= VerifiedDependency.OtherFullRope;
            }
            if (Incoming > 0)
            {
                Rope next = incoming[state.Next];
                if (!CanMaterializeArrival(next)) dependency |= VerifiedDependency.SpecialArrival;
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

        public struct MoveEffects
        {
            public int CupsCollected, ArrivalSlot, LocksOpened;
            public bool FlowerRevealed;
        }

        // Reports the committed transaction without exposing colors or imposing an animation order.
        public VerifiedMoveStatus ExecuteTracked(Board.SegmentMove move, out MoveEffects effects)
        {
            var previous = state;
            effects = new MoveEffects { ArrivalSlot = -1 };
            var result = Execute(move);
            if (result != VerifiedMoveStatus.Applied) return result;

            effects.CupsCollected = state.Cups - previous.Cups;
            if (state.Next > previous.Next) effects.ArrivalSlot = move.Destination;
            int exposed = move.StartIndex - 1;
            effects.FlowerRevealed = exposed >= 0 && previous.Ropes[move.Source].IsCovered(exposed) &&
                !state.Ropes[move.Source].IsCovered(exposed);
            if (effects.CupsCollected > 0)
                for (int i = 0; i < previous.Ropes.Length; i++)
                    if (previous.Ropes[i] != null && previous.Ropes[i].Condition != LockCondition.None &&
                        state.Ropes[i] != null && state.Ropes[i].Condition == LockCondition.None)
                        effects.LocksOpened++;
            return result;
        }

        private VerifiedMoveStatus Execute(Board.SegmentMove move, ICollection<int> arrivals, bool retainHistory, out VerifiedDependency dependency)
        {
            Rope source, destination;
            bool collection;
            var outcome = Plan(move, out source, out destination, out collection, out dependency);
            if (outcome != VerifiedMoveStatus.Applied)
                return outcome;
            var next = new State { Ropes = (Rope[])state.Ropes.Clone(), Cups = Cups, Next = state.Next, AddedRopes = AddedRopes,
                ColorCollections = state.ColorCollections };
            next.Ropes[move.Source] = source;
            next.Ropes[move.Destination] = destination;
            if (collection)
            {
                next.Cups++;
                int matchingCollections = 1;
                if (state.ColorCollections != null || HasMultiColorThreshold())
                {
                    next.ColorCollections = state.ColorCollections == null ? new SortedDictionary<int, int>() :
                        new SortedDictionary<int, int>(state.ColorCollections);
                    int previous;
                    next.ColorCollections.TryGetValue(destination.Target, out previous);
                    matchingCollections = previous + 1;
                    next.ColorCollections[destination.Target] = matchingCollections;
                }
                next.Ropes[move.Destination] = Incoming == 0 ? null : incoming[next.Next++];
                if (next.Ropes[move.Destination] != null && arrivals != null)
                    arrivals.Add(move.Destination);
                for (int i = 0; i < next.Ropes.Length; i++)
                {
                    Rope rope = next.Ropes[i];
                    if (rope == null) continue;
                    bool countReached = rope.Condition == LockCondition.CollectCount && next.Cups >= rope.Threshold;
                    bool typeReached = rope.Condition == LockCondition.CollectType && rope.LockValue == destination.Target &&
                        matchingCollections >= rope.Threshold;
                    if (countReached || typeReached) next.Ropes[i] = rope.Unlocked();
                }
            }
            if (retainHistory) undo.Push(state);
            state = next;
            return outcome;
        }

        public bool Undo()
        {
            if (!CanUndo)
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

        // Suggest an observed legal move without consulting a covered color or searching
        // for a win. A visible-only hint cannot promise progress towards the goal.
        public bool TryGetVisibleMove(out Board.SegmentMove hint)
        {
            hint = default(Board.SegmentMove);
            foreach (var move in Candidates())
            {
                var source = Get(move.Source);
                var destination = Get(move.Destination);
                if (destination == null || source.HasCovered || destination.HasCovered) continue;
                Rope sourceAfter, destinationAfter;
                bool collection;
                VerifiedDependency dependency;
                if (Plan(move, out sourceAfter, out destinationAfter, out collection, out dependency) !=
                    VerifiedMoveStatus.Applied || collection) continue;
                hint = move;
                return true;
            }
            return false;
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

        public VerifiedPositionStatus GetPositionStatus()
        {
            if (!HasValidConfiguration()) return VerifiedPositionStatus.InvalidConfig;
            if (Won) return VerifiedPositionStatus.Won;
            int unsupported;
            int legal = CountOpenings(out unsupported);
            return ClassifyOpenings(legal, unsupported);
        }

        internal static VerifiedPositionStatus ClassifyOpenings(int legal, int unsupported)
        {
            if (legal > 0) return VerifiedPositionStatus.Playable;
            return unsupported > 0 ? VerifiedPositionStatus.Unknown : VerifiedPositionStatus.NoLegalMove;
        }

        public string StateKey()
        {
            var key = new System.Text.StringBuilder().Append(Cups).Append('/').Append(state.Next).Append('/').Append(AddedRopes);
            if (state.ColorCollections != null)
                foreach (var entry in state.ColorCollections) key.Append(':').Append(entry.Key).Append('=').Append(entry.Value);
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
            bool ordinary = SupportsOrdinarySearch();
            if (!ordinary && !SupportsVerifiedSearch())
            {
                metrics.OutsideOrdinaryScope = true;
                return VerifiedSearchStatus.Unsupported;
            }
            if (limit < 1)
                return VerifiedSearchStatus.LimitReached;

            var pending = new SortedSet<SearchNode>(new SearchOrder());
            // Ordinary transitions do not read display order. Equivalent permutations
            // have the same successors up to permutation and keep the same queue cursor.
            var seen = new HashSet<string>(StringComparer.Ordinal) { ordinary ? CanonicalSearchKey() : StateKey() };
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
                    if (target == null || (!source.HasMechanics && !target.HasMechanics &&
                        !FitsSegment(source.Count - action.StartIndex,
                        source.At(action.StartIndex), target.Capacity - target.Count,
                        target.Count == 0 ? (int?)null : target.At(target.Count - 1))))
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
                    string key = ordinary ? next.CanonicalSearchKey() : next.StateKey();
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
