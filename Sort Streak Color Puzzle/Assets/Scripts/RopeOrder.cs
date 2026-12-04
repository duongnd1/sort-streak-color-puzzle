using System.Collections.Generic;

namespace SortStreak
{
    internal sealed class RopeOrder
    {
        private readonly Stack<int[]> history = new Stack<int[]>();
        private int[] current;
        private int[] previous;

        internal RopeOrder(Board board)
        {
            var active = new List<int>();
            for (int i = 0; i < board.Count; i++)
                if (board.Get(i) != null)
                    active.Add(i);
            current = active.ToArray();
            previous = current;
        }

        internal int Count { get { return current.Length; } }
        internal int At(int position) { return current[position]; }
        internal int PositionOf(int column) { return System.Array.IndexOf(current, column); }
        internal int PreviousPositionOf(int column) { return System.Array.IndexOf(previous, column); }
        internal bool IsChanging { get; private set; }

        internal void RecordMove(Board board, List<int> arrivals)
        {
            history.Push(current);
            previous = current;
            var ordered = new List<int>(current.Length);
            foreach (int column in current)
                if (board.Get(column) != null && !arrivals.Contains(column))
                    ordered.Add(column);
            ordered.AddRange(arrivals);
            current = ordered.ToArray();
            IsChanging = arrivals.Count > 0 || current.Length != previous.Length;
        }

        internal void RestoreAfterUndo()
        {
            if (history.Count > 0)
                current = history.Pop();
            previous = current;
            IsChanging = false;
        }

        internal void FinishTransition()
        {
            previous = current;
            IsChanging = false;
        }
    }
}
