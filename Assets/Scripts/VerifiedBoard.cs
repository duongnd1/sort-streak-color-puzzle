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

    internal sealed class VerifiedComboTracker
    {
        private const int TimeWindowMs = 15000;
        private readonly int stepWindow;
        private int lastStep, lastDone, lastCupStep = -1, lastCupTimeMs, streak;

        internal VerifiedComboTracker(int rows, int difficulty, int steps, int done)
        {
            stepWindow = rows + 5 + difficulty;
            SyncProgress(steps, done);
        }

        internal void SyncProgress(int steps, int done)
        {
            lastStep = steps;
            lastDone = done;
        }

        internal void Restore(int steps, int done, int count, int cupStep, int cupMs)
        {
            SyncProgress(steps, done);
            streak = count;
            lastCupStep = count > 0 ? cupStep : -1;
            lastCupTimeMs = cupMs;
        }

        internal int[] OnMove(int steps, int done, int elapsedMs)
        {
            if (steps <= lastStep || done < lastDone) return Array.Empty<int>();
            int newCups = done - lastDone;
            SyncProgress(steps, done);
            if (newCups == 0) return Array.Empty<int>();
            var milestones = new List<int>();
            for (int i = 0; i < newCups; i++)
            {
                streak = lastCupStep >= 0 &&
                    (steps - lastCupStep <= stepWindow || elapsedMs - lastCupTimeMs <= TimeWindowMs)
                    ? streak + 1 : 1;
                lastCupStep = steps;
                lastCupTimeMs = elapsedMs;
                if (streak >= 2) milestones.Add(streak);
            }
            return milestones.ToArray();
        }
    }

    // Separate profile. Existing boards and their two-coordinate witnesses retain legacy behavior.
    public sealed partial class VerifiedBoard
    {
        public enum LockCondition { None, CollectType, CollectCount, Unknown }

        public sealed class Rope
        {
            public static readonly Rope Retire = new Rope();
            public readonly int Capacity;
            public readonly bool FrozenPot,SunPot;
            public readonly int Target;
            public readonly LockCondition Condition;
            public readonly int LockValue;
            public readonly int Threshold;
            private readonly int[] flowers;
            private readonly HashSet<int> covered;
            private readonly int[] ice;
            private string searchKey;

            private Rope()
            {
                Target = -1;
                flowers = new int[0];
                covered = new HashSet<int>();
                ice = Array.Empty<int>();
            }

            public Rope(int capacity, int target, int[] flowers, int[] coveredIndices = null,
                LockCondition condition = LockCondition.None, int lockValue = 0, int threshold = 0,
                int[] iceIndices = null, bool frozenPot=false, bool sunPot=false)
            {
                if (flowers == null || capacity < 1 || flowers.Length > capacity || target < -1 ||
                    condition < LockCondition.None || condition > LockCondition.Unknown)
                    throw new ArgumentException("Invalid rope configuration.");
                Capacity = capacity;
                FrozenPot=frozenPot; SunPot=sunPot;
                Target = target;
                Condition = condition;
                LockValue = lockValue;
                Threshold = threshold;
                this.flowers = (int[])flowers.Clone();
                covered = new HashSet<int>(coveredIndices ?? new int[0]);
                foreach (int index in covered)
                    if (index < 0 || index >= flowers.Length)
                        throw new ArgumentOutOfRangeException("coveredIndices");
                ice = iceIndices == null || iceIndices.Length == 0 ? Array.Empty<int>() : (int[])iceIndices.Clone();
                if (ice.Length > 1) Array.Sort(ice);
                for (int i = 0; i < ice.Length; i++)
                    if (ice[i] < 0 || ice[i] >= flowers.Length || covered.Contains(ice[i]) || i > 0 && ice[i] == ice[i - 1])
                        throw new ArgumentException("Invalid ice cube position.", "iceIndices");
                for (int i = 0; i < flowers.Length; i++)
                    if (flowers[i] < -1 || (flowers[i] < 0 && !covered.Contains(i)))
                        throw new ArgumentException("A visible flower must have a color.");
            }

            public int Count { get { return flowers.Length; } }
            public int At(int index) { return IsCovered(index) ? -1 : flowers[index]; }
            public bool IsCovered(int index) { return covered.Contains(index); }
            public bool IsIceCube(int index) { return Array.BinarySearch(ice, index) >= 0; }
            internal bool CutContainsIce(int index) { return ice.Length > 0 && ice[ice.Length - 1] >= index; }
            internal int[] IceBefore(int index)
            {
                return ice.Length == 0 ? ice : Array.FindAll(ice, cell => cell < index);
            }
            internal bool HasMechanics { get { return FrozenPot || SunPot || covered.Count > 0 || ice.Length > 0 || Condition != LockCondition.None; } }
            internal bool HasCovered { get { return covered.Count > 0; } }
            internal int CoveredCount { get { return covered.Count; } }
            internal int ConfiguredColor(int index) { return flowers[index]; }
            internal Rope Unlocked() { return new Rope(Capacity, Target, flowers, new List<int>(covered).ToArray(), iceIndices: ice,frozenPot:FrozenPot,sunPot:SunPot); }
            internal Rope ThawedPot() => new Rope(Capacity,Target,flowers,new List<int>(covered).ToArray(),Condition,LockValue,Threshold,ice);
            internal Rope RevealTail()
            {
                var remaining = new List<int>(covered);
                remaining.Remove(Count - 1);
                return new Rope(Capacity, Target, flowers, remaining.ToArray(), Condition, LockValue, Threshold, ice,FrozenPot,SunPot);
            }
            internal Rope RevealAll()
            {
                return new Rope(Capacity, Target, flowers, null, Condition, LockValue, Threshold, ice,FrozenPot,SunPot);
            }
            internal RopeSnapshot Snapshot()
            {
                var indices = new List<int>(covered);
                indices.Sort();
                return new RopeSnapshot {
                    Capacity = Capacity, Target = Target, Flowers = (int[])flowers.Clone(),
                    Covered = indices.ToArray(), Condition = Condition, LockValue = LockValue, Threshold = Threshold,
                    Ice = ice.Length == 0 ? null : (int[])ice.Clone(),
                    Retire = this == Retire,FrozenPot=FrozenPot,SunPot=SunPot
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

        private readonly Stack<(State before, Board.SegmentMove move)> undo = new Stack<(State, Board.SegmentMove)>();
        internal Board.SegmentMove LastMove => undo.Peek().move;
        private readonly Rope[] incoming;
        private readonly bool revealFinalMysteries;
        private State state;
        private const int DepositPassLimit = 40;
        public readonly int Goal;

        public VerifiedBoard(int goal, Rope[] ropes, params Rope[] incoming)
            : this(goal, ropes, false, incoming)
        {
        }

        public VerifiedBoard(int goal, Rope[] ropes, bool revealFinalMysteries, params Rope[] incoming)
        {
            if (Array.IndexOf(ropes, Rope.Retire) >= 0)
                throw new ArgumentException("A retire entry belongs in the incoming queue.");
            Goal = goal;
            state = new State { Ropes = (Rope[])ropes.Clone() };
            this.incoming = (Rope[])incoming.Clone();
            this.revealFinalMysteries = revealFinalMysteries;
        }

        private VerifiedBoard(VerifiedBoard original)
        {
            Goal = original.Goal;
            incoming = original.incoming;
            revealFinalMysteries = original.revealFinalMysteries;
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
            CountLock, SameColorLocks, QueuedLock, CollectionArrivalUnlock, DeadlockRopeGrant, FinalMystery }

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
                    return new VerifiedBoard(2, new[] { new Rope(6, 1, new[] { 0, 1, 2, 3, -1, 0 }, new[] { 4 }), empty });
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
                case MechanicProbe.FinalMystery:
                    return new VerifiedBoard(2, new[] { one, pot, empty,
                        new Rope(6, 1, new[] { 1, 1, 1, 1, 1, 1 }, new[] { 0, 2 }) },
                        true, Rope.Retire);
                default:
                    throw new ArgumentOutOfRangeException("probe");
            }
        }

        public int Count { get { return state.Ropes.Length; } }
        public int Cups { get { return state.Cups; } }
        public int Moves { get { return undo.Count; } }
        public bool CanUndo { get { return undo.Count > 0; } }
        public int Incoming { get { return incoming.Length - state.Next; } }
        public bool Won { get { return Cups >= Goal; } }
#if UNITY_EDITOR || SORTSTREAK_QA_TEST
        public void ForceWinForQa()
        {
            if (state != null && state.Cups < Goal)
                state.Cups = Goal;
        }
#endif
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
                return UnlockLevel > 0 && clearedLevel >= UnlockLevel;
            }
        }

        public int AddedRopes { get { return state.AddedRopes; } }

        public VerifiedMoveStatus InspectAddRope(AddRopeSettings settings, int capacity, int clearedLevel)
        {
            if (!HasValidConfiguration() || settings == null || settings.UnlockLevel < 1 ||
                settings.UsageLimit < 1 || settings.Cost != 0 || capacity < 1)
                return VerifiedMoveStatus.InvalidConfig;
            return !Won && settings.IsUnlocked(clearedLevel) && AddedRopes == 0
                ? VerifiedMoveStatus.Applied : VerifiedMoveStatus.Rejected;
        }

        public VerifiedMoveStatus AddRope(AddRopeSettings settings, int capacity, int clearedLevel)
        {
            var result = InspectAddRope(settings, capacity, clearedLevel);
            if (result != VerifiedMoveStatus.Applied) return result;

            AddPersistentRope(capacity);
            return result;
        }

        // Older saved rounds can reference several purchased slots in later moves.
        // Replay only the recorded slots, without granting or charging a new booster.
        internal bool RestoreRecordedRope(int capacity)
        {
            if (Won || Count >= 10 || capacity < 1 || !HasValidConfiguration()) return false;
            AddPersistentRope(capacity);
            return true;
        }

        // Applies a fulfillment reported by the host after authorization. Currency handling belongs to that host.
        public VerifiedMoveStatus ApplyDeadlockRopeGrant(int capacity)
        {
            if (!HasValidConfiguration() || capacity < 1) return VerifiedMoveStatus.InvalidConfig;
            if (AddedRopes != 0) return VerifiedMoveStatus.Rejected;
            var position = GetPositionStatus();
            if (position != VerifiedPositionStatus.NoLegalMove &&
                position != VerifiedPositionStatus.Unknown &&
                !IsClosedDeadLoop())
                return VerifiedMoveStatus.Rejected;

            AddPersistentRope(capacity);
            return VerifiedMoveStatus.Applied;
        }

        // Only item moves consume an Undo step. Older positions also own the empty rope.
        private void AddPersistentRope(int capacity)
        {
            var grant = new Rope(capacity, -1, new int[0]);
            var previous = undo.ToArray();
            undo.Clear();
            for (int i = previous.Length - 1; i >= 0; i--)
                undo.Push((WithNeutralRope(previous[i].before, grant), previous[i].move));
            state = WithNeutralRope(state, grant);
        }

        private static State WithNeutralRope(State previous, Rope rope)
        {
            int count = previous.Ropes.Length;
            var ropes = new Rope[count + 1];
            Array.Copy(previous.Ropes, ropes, count);
            ropes[count] = rope;
            return new State { Ropes = ropes, Cups = previous.Cups, Next = previous.Next,
                AddedRopes = previous.AddedRopes + 1, ColorCollections = previous.ColorCollections };
        }

        [Serializable]
        public sealed class RopeSnapshot
        {
            public int Capacity, Target, LockValue, Threshold;
            public int[] Flowers, Covered, Ice;
            public LockCondition Condition;
            public bool Retire;
            public bool FrozenPot,SunPot;
        }

        [Serializable]
        public sealed class BoardSnapshot
        {
            public int Version = 1;
            public int Goal, Cups, QueueCursor, AddedRopes;
            public bool RevealFinalMysteries;
            public RopeSnapshot[] Ropes, Queue;
            public int[] ColorCollectionPairs;
        }

        // This is an engine snapshot containing covered color data, not a player-visible export.
        public BoardSnapshot ExportSnapshot()
        {
            return new BoardSnapshot {
                Goal = Goal, Cups = Cups, QueueCursor = state.Next, AddedRopes = AddedRopes,
                RevealFinalMysteries = revealFinalMysteries,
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
            var board = new VerifiedBoard(snapshot.Goal, Array.ConvertAll(snapshot.Ropes, RestoreRope),
                snapshot.RevealFinalMysteries, Array.ConvertAll(snapshot.Queue, RestoreRope));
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

        private static Rope RestoreRope(RopeSnapshot snapshot)
        {
            if (snapshot == null) return null;
            if (!snapshot.Retire)
                return new Rope(snapshot.Capacity, snapshot.Target, snapshot.Flowers, snapshot.Covered,
                    snapshot.Condition, snapshot.LockValue, snapshot.Threshold, snapshot.Ice,snapshot.FrozenPot,snapshot.SunPot);
            if (snapshot.Capacity != 0 || snapshot.Target != -1 || snapshot.Condition != LockCondition.None ||
                snapshot.LockValue != 0 || snapshot.Threshold != 0 ||
                (snapshot.Flowers != null && snapshot.Flowers.Length != 0) ||
                (snapshot.Covered != null && snapshot.Covered.Length != 0) ||
                (snapshot.Ice != null && snapshot.Ice.Length != 0))
                throw new ArgumentException("A retire entry cannot carry flowers or a lock.");
            return Rope.Retire;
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
            return !rope.FrozenPot && rope.Target >= 0 && rope.Count == rope.Capacity && UniformColor(rope) == rope.Target;
        }

        private VerifiedMoveStatus Plan(Board.SegmentMove move, List<CollectionStep> collections,
            out State next, out int unlocked, out int revealed, out VerifiedDependency dependency)
        {
            next = null;
            unlocked = revealed = 0;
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
            if (source.CutContainsIce(move.StartIndex))
                return VerifiedMoveStatus.Rejected;
            int size = source.Count - move.StartIndex;
            if (destination.Count > 0 && (source.IsCovered(move.StartIndex) ||
                destination.IsCovered(destination.Count - 1)))
                return VerifiedMoveStatus.Rejected;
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
                if (source.IsCovered(i)) sourceMask.Add(i);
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
            next = new State { Ropes = (Rope[])state.Ropes.Clone(), Cups = Cups, Next = state.Next,
                AddedRopes = AddedRopes, ColorCollections = state.ColorCollections };
            next.Ropes[move.Source] = new Rope(source.Capacity, source.Target, kept,
                sourceMask == null ? null : sourceMask.ToArray(), iceIndices: source.IceBefore(move.StartIndex),frozenPot:source.FrozenPot,sunPot:source.SunPot);
            // Any legal join onto an ice cube at the old tail matches its color and thaws it.
            next.Ropes[move.Destination] = new Rope(destination.Capacity, destination.Target, joined,
                targetMask == null ? null : targetMask.ToArray(), iceIndices: destination.IceBefore(destination.Count - 1),frozenPot:destination.FrozenPot,sunPot:destination.SunPot);
            dependency = Settle(next, collections, out unlocked, out revealed);
            if (dependency == VerifiedDependency.None && revealFinalMysteries && next.Cups == Goal - 1)
            {
                int finalRevealed;
                dependency = RevealFinalMysteries(next, out finalRevealed);
                if (dependency == VerifiedDependency.None && finalRevealed > 0)
                {
                    revealed += finalRevealed;
                    int finalUnlocked, ignored;
                    dependency = Settle(next, collections, out finalUnlocked, out ignored, false);
                    unlocked += finalUnlocked;
                }
            }
            return dependency == VerifiedDependency.None ? VerifiedMoveStatus.Applied : VerifiedMoveStatus.Unsupported;
        }

        private static VerifiedDependency RevealFinalMysteries(State next, out int revealed)
        {
            revealed = 0;
            for (int slot = 0; slot < next.Ropes.Length; slot++)
            {
                Rope rope = next.Ropes[slot];
                if (rope == null || !rope.HasCovered) continue;
                for (int index = 0; index < rope.Count; index++)
                    if (rope.IsCovered(index) && rope.ConfiguredColor(index) < 0)
                        return VerifiedDependency.UnknownColor;
                revealed += rope.CoveredCount;
                next.Ropes[slot] = rope.RevealAll();
            }
            return VerifiedDependency.None;
        }

        // Build 480 scans stable slots until no deposit remains. It then resolves locks
        // and reveals covered tails, without starting a new deposit pass.
        private VerifiedDependency Settle(State next, List<CollectionStep> collections,
            out int unlocked, out int revealed, bool revealTails = true)
        {
            unlocked = revealed = 0;
            HashSet<int> credited = null;
            bool collected;
            int passes = 0;
            do
            {
                passes++;
                collected = false;
                for (int slot = 0; slot < next.Ropes.Length; slot++)
                {
                    Rope pot = next.Ropes[slot];
                    if (pot == null || pot.Condition != LockCondition.None || !IsCollectible(pot))
                        continue;
                    if (next.Cups >= Goal)
                        return VerifiedDependency.OtherFullRope;
                    bool hasEntry = next.Next < incoming.Length;
                    if (hasEntry && next.Cups + 1 == Goal)
                        return VerifiedDependency.FinalWithArrival;
                    Rope entry = hasEntry ? incoming[next.Next] : null;
                    if (entry != null && !CanMaterializeArrival(entry))
                        return VerifiedDependency.SpecialArrival;
                    if (credited == null)
                    {
                        credited = new HashSet<int>();
                        if (next.ColorCollections != null || HasMultiColorThreshold())
                            next.ColorCollections = next.ColorCollections == null
                                ? new SortedDictionary<int, int>()
                                : new SortedDictionary<int, int>(next.ColorCollections);
                    }
                    if(pot.SunPot)
                        for(int i=0;i<next.Ropes.Length;i++)
                            if(next.Ropes[i]?.FrozenPot==true) next.Ropes[i]=next.Ropes[i].ThawedPot();
                    credited.Add(pot.Target);
                    if (next.ColorCollections != null)
                    {
                        int previous;
                        next.ColorCollections.TryGetValue(pot.Target, out previous);
                        next.ColorCollections[pot.Target] = previous + 1;
                    }
                    next.Cups++;
                    next.Ropes[slot] = entry == Rope.Retire ? null : entry;
                    if (collections != null)
                        collections.Add(new CollectionStep(slot, pot.Target, hasEntry ? next.Next : -1,
                            next.Ropes[slot] != null));
                    if (hasEntry) next.Next++;
                    collected = true;
                }
            } while (collected && passes < DepositPassLimit);
            if (collected && Array.Exists(next.Ropes,
                rope => rope != null && rope.Condition == LockCondition.None && IsCollectible(rope)))
                return VerifiedDependency.ImmediateArrivalCollection;

            if (credited != null)
                for (int slot = 0; slot < next.Ropes.Length; slot++)
                {
                    Rope rope = next.Ropes[slot];
                    if (rope == null || rope.Condition == LockCondition.None) continue;
                    if (!IsSupportedLock(rope)) return VerifiedDependency.LockResolution;
                    int matching = credited.Contains(rope.LockValue) ? 1 : 0;
                    if (next.ColorCollections != null)
                        next.ColorCollections.TryGetValue(rope.LockValue, out matching);
                    bool opens = rope.Condition == LockCondition.CollectCount
                        ? next.Cups >= rope.Threshold : matching >= rope.Threshold;
                    if (!opens) continue;
                    next.Ropes[slot] = rope.Unlocked();
                    unlocked++;
                }
            if (!revealTails) return VerifiedDependency.None;
            for (int slot = 0; slot < next.Ropes.Length; slot++)
            {
                Rope rope = next.Ropes[slot];
                if (rope == null || rope.Count == 0 || !rope.IsCovered(rope.Count - 1)) continue;
                if (rope.ConfiguredColor(rope.Count - 1) < 0) return VerifiedDependency.UnknownColor;
                next.Ropes[slot] = rope.RevealTail();
                revealed++;
            }
            return VerifiedDependency.None;
        }

        public VerifiedMoveStatus Inspect(Board.SegmentMove move)
        {
            VerifiedDependency dependency;
            return Inspect(move, out dependency);
        }

        public VerifiedMoveStatus Inspect(Board.SegmentMove move, out VerifiedDependency dependency)
        {
            State next;
            int unlocked, revealed;
            return Plan(move, null, out next, out unlocked, out revealed, out dependency);
        }

        public VerifiedMoveStatus Execute(Board.SegmentMove move, ICollection<int> arrivals = null)
        {
            VerifiedDependency dependency;
            return Execute(move, arrivals, true, out dependency);
        }

        public struct CollectionStep
        {
            public readonly int Slot, Color, QueueIndex;
            public readonly bool MaterializedRope;

            internal CollectionStep(int slot, int color, int queueIndex, bool materializedRope)
            {
                Slot = slot;
                Color = color;
                QueueIndex = queueIndex;
                MaterializedRope = materializedRope;
            }
        }

        public struct MoveEffects
        {
            public int CupsCollected, ArrivalSlot, LocksOpened, FlowersRevealed;
            public bool FlowerRevealed;
            public CollectionStep[] Collections;
            public int[] ArrivalSlots;
        }

        public VerifiedMoveStatus ExecuteTracked(Board.SegmentMove move, out MoveEffects effects)
        {
            effects = new MoveEffects { ArrivalSlot = -1, Collections = new CollectionStep[0], ArrivalSlots = new int[0] };
            State next;
            int unlocked, revealed;
            VerifiedDependency dependency;
            var collections = new List<CollectionStep>();
            var outcome = Plan(move, collections, out next, out unlocked, out revealed, out dependency);
            if (outcome != VerifiedMoveStatus.Applied) return outcome;

            effects.CupsCollected = next.Cups - Cups;
            effects.LocksOpened = unlocked;
            effects.FlowersRevealed = revealed;
            effects.FlowerRevealed = revealed > 0;
            effects.Collections = collections.ToArray();
            effects.ArrivalSlots = SettledArrivals(collections);
            if (effects.ArrivalSlots.Length > 0)
                effects.ArrivalSlot = effects.ArrivalSlots[0];
            undo.Push((state, move));
            state = next;
            return outcome;
        }

        private static int[] SettledArrivals(List<CollectionStep> collections)
        {
            var slots = new List<int>();
            var settled = new HashSet<int>();
            for (int i = collections.Count - 1; i >= 0; i--)
            {
                CollectionStep step = collections[i];
                if (settled.Add(step.Slot) && step.MaterializedRope)
                    slots.Add(step.Slot);
            }
            slots.Reverse();
            return slots.ToArray();
        }

        private VerifiedMoveStatus Execute(Board.SegmentMove move, ICollection<int> arrivals, bool retainHistory,
            out VerifiedDependency dependency)
        {
            State next;
            int unlocked, revealed;
            var collections = arrivals == null ? null : new List<CollectionStep>();
            var outcome = Plan(move, collections, out next, out unlocked, out revealed, out dependency);
            if (outcome != VerifiedMoveStatus.Applied) return outcome;
            if (arrivals != null)
                foreach (int slot in SettledArrivals(collections))
                    arrivals.Add(slot);
            if (retainHistory) undo.Push((state, move));
            state = next;
            return outcome;
        }

        public bool Undo()
        {
            if (!CanUndo)
                return false;
            state = undo.Pop().before;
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
                State next;
                int unlocked, revealed;
                VerifiedDependency dependency;
                if (Plan(move, null, out next, out unlocked, out revealed, out dependency) !=
                    VerifiedMoveStatus.Applied || next.Cups != Cups || revealed != 0) continue;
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

        private int TotalCoveredCount()
        {
            int n = 0;
            foreach (Rope r in state.Ropes)
                if (r != null) n += r.CoveredCount;
            return n;
        }

        // Matches APK JuiceDeathProbe LOOP check: detects when all reachable moves only cycle
        // back and forth without collecting any cup or revealing any hidden flower.
        public bool IsClosedDeadLoop(int maxStates = 64,int deadlineMs=0)
        {
            var clock=deadlineMs>0 ? System.Diagnostics.Stopwatch.StartNew() : null;
            if (Won || !HasValidConfiguration()) return false;
            int startCups = Cups;
            int startCovered = TotalCoveredCount();
            var visited = new HashSet<string>();
            var queue = new Queue<BoardSnapshot>();
            visited.Add(StateKey());
            queue.Enqueue(ExportSnapshot());

            int explored = 0;
            while (queue.Count > 0 && explored < maxStates)
            {
                if(clock!=null && clock.ElapsedMilliseconds>=deadlineMs) return false;
                var snap = queue.Dequeue();
                explored++;
                var board = FromSnapshot(snap);
                if (board == null) continue;
                foreach (var move in board.MovesAvailable())
                {
                    if (board.Execute(move) != VerifiedMoveStatus.Applied) continue;
                    if (board.Cups > startCups || board.TotalCoveredCount() < startCovered)
                        return false;
                    string key = board.StateKey();
                    if (visited.Add(key))
                        queue.Enqueue(board.ExportSnapshot());
                    board.Undo();
                }
            }
            return queue.Count == 0;
        }

        internal static VerifiedPositionStatus ClassifyOpenings(int legal, int unsupported)
        {
            if (legal > 0) return VerifiedPositionStatus.Playable;
            return unsupported > 0 ? VerifiedPositionStatus.Unknown : VerifiedPositionStatus.NoLegalMove;
        }

        internal string PreviousPositionKey() =>
            new VerifiedBoard(this) { state = undo.Peek().before }.StateKey();

        internal bool IsLuckyReveal(int slot, int index)
        {
            if (!CanUndo || !undo.Peek().before.Ropes[slot].IsCovered(index)) return false;
            int color = Get(slot).At(index);
            if (color < 0) return false;
            bool connects = false;
            for (int other = 0; other < Count && !connects; other++)
            {
                var rope = Get(other);
                if (other == slot || rope == null || rope.Count == 0) continue;
                if (rope.At(rope.Count - 1) == color)
                    for (int i = index; i >= 0 && Get(slot).At(i) == color; i--)
                        if (Inspect(new Board.SegmentMove(slot, i, other)) == VerifiedMoveStatus.Applied)
                        { connects = true; break; }
                for (int i = 0; !connects && i < rope.Count; i++)
                    connects = rope.At(i) == color &&
                        Inspect(new Board.SegmentMove(other, i, slot)) == VerifiedMoveStatus.Applied;
            }
            if (!connects) return false;

            // Explore only moves that reveal nothing. An incomplete search earns no bonus.
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var board = new VerifiedBoard(this) { state = undo.Peek().before };
            var seen = new HashSet<string> { board.StateKey() };
            var pending = new Stack<State>();
            pending.Push(board.state);
            while (pending.Count > 0)
            {
                board.state = pending.Pop();
                foreach (var move in board.Candidates())
                {
                    if (clock.ElapsedMilliseconds >= 5) return false;
                    if (board.Plan(move, null, out var next, out _, out int revealed, out _) != VerifiedMoveStatus.Applied ||
                        revealed != 0) continue;
                    if (next.Cups > board.Cups) return false;
                    var child = new VerifiedBoard(board) { state = next };
                    if (!seen.Add(child.StateKey())) continue;
                    if (seen.Count > 300) return false;
                    pending.Push(next);
                }
            }
            return true;
        }

        public string StateKey()
        {
            var key = new System.Text.StringBuilder().Append(Cups).Append('/').Append(state.Next).Append('/').Append(AddedRopes);
            if (revealFinalMysteries) key.Append("/mystery");
            if (state.ColorCollections != null)
                foreach (var entry in state.ColorCollections) key.Append(':').Append(entry.Key).Append('=').Append(entry.Value);
            foreach (Rope rope in state.Ropes)
            {
                key.Append('|');
                if (rope == null)
                    continue;
                if(rope.FrozenPot) key.Append('F');
                if(rope.SunPot) key.Append('S');
                key.Append(rope.Capacity).Append(':').Append(rope.Target).Append(':');
                key.Append((int)rope.Condition).Append(':').Append(rope.LockValue)
                    .Append(':').Append(rope.Threshold).Append(':');
                for (int i = 0; i < rope.Count; i++)
                {
                    if (rope.IsCovered(i))
                        key.Append('?');
                    else if (rope.IsIceCube(i))
                        key.Append('f');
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
                for(int j=0;j<rope.Count;j++)
                    if(rope.IsIceCube(j)) score-=24+4*(rope.Count-j-1);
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
