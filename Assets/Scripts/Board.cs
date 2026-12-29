using System;
using System.Collections.Generic;
using System.Text;

namespace SortStreak
{
    public sealed class Column
    {
        public readonly int Target;
        public readonly int Capacity;
        internal readonly List<int> Pieces;
        public int Count { get { return Pieces.Count; } }
        public int Top { get { return Pieces[Count - 1]; } }
        public int At(int index) { return Pieces[index]; }

        public Column(int target, int capacity, params int[] pieces)
        {
            if (capacity < 1 || pieces.Length > capacity)
                throw new ArgumentException("Invalid column capacity.");
            Target = target;
            Capacity = capacity;
            Pieces = new List<int>(pieces);
        }

        internal Column Copy() { return new Column(Target, Capacity, Pieces.ToArray()); }
    }

    public sealed class Level
    {
        public readonly string Name;
        public readonly int Goal;
        internal readonly Column[] Start;
        internal readonly Column[] Incoming;
        internal KeyValuePair<int, int>[] VerifiedMoves;
        internal readonly int MaxCapacity;

        public Level(string name, int goal, Column[] start, params Column[] incoming)
        {
            Name = name;
            Goal = goal;
            Start = start;
            Incoming = incoming;
            foreach (Column column in start)
                if (column != null)
                    MaxCapacity = Math.Max(MaxCapacity, column.Capacity);
            foreach (Column column in incoming)
                if (column != null)
                    MaxCapacity = Math.Max(MaxCapacity, column.Capacity);
        }

        public static Level[] Campaign()
        {
            return new[] {
                new Level("First Harvest", 2, new[] {
                    new Column(0, 3, 0, 0, 1), new Column(1, 3, 1, 1),
                    new Column(-1, 3, 0), new Column(-1, 3)
                }),
                new Level("Crossed Colors", 3, new[] {
                    new Column(0, 3, 0, 1, 2), new Column(1, 3, 1, 2, 0),
                    new Column(2, 3, 2, 0, 1), new Column(-1, 3), new Column(-1, 3)
                }),
                new Level("Second Harvest", 4, new[] {
                    new Column(0, 3, 0, 0, 1), new Column(1, 3, 1, 1),
                    new Column(-1, 3, 0), new Column(-1, 3), new Column(-1, 3)
                }, new Column(2, 4, 2, 2, 3), new Column(3, 3, 3, 3), new Column(-1, 3, 2, 2)),
                new Level("Color Relay", 4, new[] {
                    new Column(0, 4, 0, 0, 1, 2), new Column(1, 4, 1, 1, 2, 3),
                    new Column(2, 4, 2, 2, 3, 0), new Column(3, 4, 3, 3, 0, 1),
                    new Column(-1, 4), new Column(-1, 4)
                })
            };
        }
    }

    public sealed class Board
    {
        public struct SegmentMove
        {
            public readonly int Source;
            public readonly int StartIndex;
            public readonly int Destination;

            public SegmentMove(int source, int startIndex, int destination)
            {
                Source = source;
                StartIndex = startIndex;
                Destination = destination;
            }
        }

        private sealed class State
        {
            internal Column[] Columns;
            internal int Cups;
            internal int Next;
        }

        private readonly Level level;
        private readonly Stack<State> history = new Stack<State>();
        private State state;

        public Board(Level level)
        {
            this.level = level;
            state = new State { Columns = Copy(level.Start) };
        }

        private Board(Level level, State state)
        {
            this.level = level;
            this.state = state;
        }

        public int Count { get { return state.Columns.Length; } }
        public int Cups { get { return state.Cups; } }
        public int Goal { get { return level.Goal; } }
        public int Moves { get { return history.Count; } }
        internal bool HasExtraRope { get { return Count > level.Start.Length; } }

        internal bool TryAddRope(out int column)
        {
            column = -1;
            if (Won || HasExtraRope)
                return false;

            column = Count;
            AppendEmptyRope(state);
            foreach (var previous in history) AppendEmptyRope(previous);
            return true;
        }

        private void AppendEmptyRope(State position)
        {
            int slot = position.Columns.Length;
            Array.Resize(ref position.Columns, slot + 1);
            position.Columns[slot] = new Column(-1, Math.Max(1, level.MaxCapacity));
        }
        public int Incoming { get { return level.Incoming.Length - state.Next; } }
        public bool Won { get { return Cups >= Goal; } }
        public Column Get(int index) { return state.Columns[index]; }

        // The ordinary segment rule uses a zero-based index from the anchored root.
        // These previews do not resolve collection, hidden flowers, locks or tutorial effects.
        public int PreviewSegmentSize(SegmentMove move)
        {
            if (Won || move.Source == move.Destination ||
                move.Source < 0 || move.Source >= Count ||
                move.Destination < 0 || move.Destination >= Count)
                return 0;

            Column from = Get(move.Source), to = Get(move.Destination);
            if (from == null || to == null || move.StartIndex < 0 || move.StartIndex >= from.Count)
                return 0;

            int size = from.Count - move.StartIndex;
            if (!VerifiedBoard.FitsSegment(size, from.At(move.StartIndex), to.Capacity - to.Count,
                to.Count == 0 ? (int?)null : to.Top))
                return 0;

            return size;
        }

        public IEnumerable<SegmentMove> EnumerateSegmentMoves()
        {
            for (int source = 0; source < Count; source++)
            {
                Column from = Get(source);
                if (from == null)
                    continue;

                for (int startIndex = 0; startIndex < from.Count; startIndex++)
                    for (int destination = 0; destination < Count; destination++)
                    {
                        var move = new SegmentMove(source, startIndex, destination);
                        if (PreviewSegmentSize(move) > 0)
                            yield return move;
                    }
            }
        }

        public int MoveSize(int source, int destination)
        {
            if (Won || source == destination || source < 0 || source >= Count ||
                destination < 0 || destination >= Count)
                return 0;
            Column from = Get(source), to = Get(destination);
            if (from == null || to == null || from.Count == 0 || to.Count == to.Capacity)
                return 0;
            int color = from.Top;
            if (to.Count > 0 && to.Top != color)
                return 0;

            int run = 1;
            while (run < from.Count && from.At(from.Count - 1 - run) == color)
                run++;
            return Math.Min(run, to.Capacity - to.Count);
        }

        public bool HasMove()
        {
            for (int from = 0; from < Count; from++)
                for (int to = 0; to < Count; to++)
                    if (MoveSize(from, to) > 0)
                        return true;
            return false;
        }

        public bool TryMove(int source, int destination)
        {
            return TryMove(source, destination, null);
        }

        internal bool TryMove(int source, int destination, ICollection<int> refilled)
        {
            if (MoveSize(source, destination) == 0)
                return false;
            history.Push(CloneState());
            Apply(source, destination, refilled);
            return true;
        }

        private void Apply(int source, int destination, ICollection<int> refilled = null)
        {
            int amount = MoveSize(source, destination);
            Column from = Get(source), to = Get(destination);
            int start = from.Count - amount;
            for (int i = start; i < from.Count; i++)
                to.Pieces.Add(from.At(i));
            from.Pieces.RemoveRange(start, amount);

            // A collection can reveal an incoming column that is ready to collect.
            for (int i = 0; i < Count && !Won; i++)
            {
                bool replaced = false;
                while (!Won && Ready(Get(i)))
                {
                    state.Cups++;
                    state.Columns[i] = state.Next < level.Incoming.Length
                        ? level.Incoming[state.Next++].Copy() : null;
                    replaced = true;
                }
                if (replaced && Get(i) != null && refilled != null)
                    refilled.Add(i);
            }
        }

        private static bool Ready(Column column)
        {
            if (column == null || column.Target < 0 || column.Count != column.Capacity)
                return false;
            foreach (int piece in column.Pieces)
                if (piece != column.Target)
                    return false;
            return true;
        }

        public bool Undo()
        {
            if (history.Count == 0)
                return false;
            state = history.Pop();
            return true;
        }

        private static Column[] Copy(Column[] columns)
        {
            return Array.ConvertAll(columns, column => column == null ? null : column.Copy());
        }

        private State CloneState()
        {
            return new State { Columns = Copy(state.Columns), Cups = Cups, Next = state.Next };
        }

        private string Key(bool omitEmptyExtraRope = false)
        {
            var key = new StringBuilder().Append(Cups).Append('/').Append(state.Next);
            int columns = omitEmptyExtraRope && HasExtraRope && Get(Count - 1).Count == 0 ? Count - 1 : Count;
            for (int i = 0; i < columns; i++)
            {
                Column column = Get(i);
                key.Append('|');
                if (column == null)
                    continue;
                key.Append(column.Target).Append(':').Append(column.Capacity).Append(':');
                foreach (int piece in column.Pieces)
                    key.Append(piece).Append(',');
            }
            return key.ToString();
        }

        public bool FindHint(out int source, out int destination, int limit = 25000)
        {
            source = destination = -1;
            if (limit < 1 || Won)
                return false;

            string current = Key();
            if (level.VerifiedMoves != null)
            {
                string witnessState = Key(true);
                var replay = new Board(level);
                foreach (var move in level.VerifiedMoves)
                {
                    if (replay.MoveSize(move.Key, move.Value) == 0)
                        break;
                    if (replay.Key() == witnessState)
                    {
                        source = move.Key;
                        destination = move.Value;
                        return true;
                    }
                    replay.Apply(move.Key, move.Value);
                }
            }

            var queue = new Queue<SearchNode>();
            var visited = new HashSet<string> { current };
            queue.Enqueue(new SearchNode(this, -1, -1));
            while (queue.Count > 0)
            {
                SearchNode node = queue.Dequeue();
                Board board = node.Board;
                for (int from = 0; from < board.Count; from++)
                {
                    for (int to = 0; to < board.Count; to++)
                    {
                        if (board.MoveSize(from, to) == 0)
                            continue;
                        var next = new Board(level, board.CloneState());
                        next.Apply(from, to);
                        int firstFrom = node.Source < 0 ? from : node.Source;
                        int firstTo = node.Source < 0 ? to : node.Destination;
                        if (next.Won)
                        {
                            source = firstFrom;
                            destination = firstTo;
                            return true;
                        }
                        if (visited.Count < limit && visited.Add(next.Key()))
                            queue.Enqueue(new SearchNode(next, firstFrom, firstTo));
                    }
                }
            }
            return false;
        }

        private sealed class SearchNode
        {
            internal readonly Board Board;
            internal readonly int Source;
            internal readonly int Destination;

            internal SearchNode(Board board, int source, int destination)
            {
                Board = board;
                Source = source;
                Destination = destination;
            }
        }
    }
}
