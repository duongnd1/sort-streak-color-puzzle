using System;
using System.Collections.Generic;

namespace SortStreak
{
    public static class VerifiedDifficulty
    {
        public sealed class Metrics
        {
            public int LegalOpenings, UnsupportedOpenings, ProvenWinningOpenings, UnresolvedOpenings;
            public int EmptyRopes, FreeSlots, OccupiedSlots, IncomingCount, IncomingOccupiedSlots;
            public int? WitnessLength, WitnessFirstCollectionDepth, WitnessForcedMoves;
            public double? WitnessMeanBranching;
            public bool Supported, DeadlockInProfile, WitnessBranchingIsLowerBound, UsesHiddenInformation;
            public bool DeadlockKnown { get { return Supported && (LegalOpenings > 0 || UnsupportedOpenings == 0); } }
            public bool LegalOpeningCountExact { get { return Supported && UnsupportedOpenings == 0; } }
            public bool WinningOpeningCountExact { get { return LegalOpeningCountExact && UnresolvedOpenings == 0; } }
        }

        // Exact counts describe this profile only; path metrics describe the found witness.
        public static Metrics Measure(VerifiedBoard board, int statesPerSearch, int millisecondsPerSearch)
        {
            var snapshot = board.ExportSnapshot();
            var result = new Metrics { IncomingCount = board.Incoming, Supported = board.SupportsDifficultySearch(),
                UsesHiddenInformation = board.ContainsCoveredFlowers() };
            if (!result.Supported) return result;
            for (int i = 0; i < board.Count; i++)
            {
                var rope = board.Get(i);
                if (rope == null) continue;
                result.OccupiedSlots += rope.Count;
                if (rope.Condition != VerifiedBoard.LockCondition.None) continue;
                if (rope.Count == 0) result.EmptyRopes++;
                result.FreeSlots += rope.Capacity - rope.Count;
            }
            for (int i = snapshot.QueueCursor; i < snapshot.Queue.Length; i++)
                if (snapshot.Queue[i] != null)
                    result.IncomingOccupiedSlots += snapshot.Queue[i].Flowers.Length;

            result.LegalOpenings = board.CountOpenings(out result.UnsupportedOpenings);
            result.DeadlockInProfile = !board.Won && VerifiedBoard.ClassifyOpenings(result.LegalOpenings,
                result.UnsupportedOpenings) == VerifiedPositionStatus.NoLegalMove;
            foreach (var action in board.MovesAvailable())
            {
                var child = VerifiedBoard.FromSnapshot(snapshot);
                if (child.Execute(action) != VerifiedMoveStatus.Applied)
                    throw new InvalidOperationException("Opening failed executor replay.");
                List<Board.SegmentMove> path;
                VerifiedBoard.SearchMetrics ignored;
                var status = child.Solve(statesPerSearch, millisecondsPerSearch, out path, out ignored);
                if (status == VerifiedSearchStatus.Solved)
                {
                    foreach (var step in path)
                        if (child.Execute(step) != VerifiedMoveStatus.Applied)
                            throw new InvalidOperationException("Winning opening failed executor replay.");
                    if (!child.Won) throw new InvalidOperationException("Winning opening replay did not win.");
                    result.ProvenWinningOpenings++;
                }
                else if (status != VerifiedSearchStatus.NoLegalMove && status != VerifiedSearchStatus.Exhausted)
                    result.UnresolvedOpenings++;
            }

            List<Board.SegmentMove> witness;
            VerifiedBoard.SearchMetrics search;
            if (board.Solve(statesPerSearch, millisecondsPerSearch, out witness, out search) != VerifiedSearchStatus.Solved)
                return result;
            result.WitnessLength = witness.Count;
            var playback = VerifiedBoard.FromSnapshot(snapshot);
            int branching = 0, forced = 0;
            for (int i = 0; i < witness.Count; i++)
            {
                int unknown;
                int choices = playback.CountOpenings(out unknown);
                branching += choices;
                result.WitnessBranchingIsLowerBound |= unknown > 0;
                if (choices == 1 && unknown == 0) forced++;
                if (playback.Execute(witness[i]) != VerifiedMoveStatus.Applied)
                    throw new InvalidOperationException("Difficulty witness failed executor replay.");
                if (!result.WitnessFirstCollectionDepth.HasValue && playback.Cups > board.Cups)
                    result.WitnessFirstCollectionDepth = i + 1;
            }
            if (!playback.Won) throw new InvalidOperationException("Difficulty witness did not win.");
            result.WitnessForcedMoves = forced;
            if (witness.Count > 0) result.WitnessMeanBranching = (double)branching / witness.Count;
            return result;
        }
    }
}
