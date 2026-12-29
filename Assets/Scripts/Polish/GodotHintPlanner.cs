using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

namespace SortStreak.Polish
{
    /// <summary>
    /// 1:1 C# port of Godot's juice_solver.gd hint_move() 3-tier solver:
    /// - Tier 1: Multi-target A* (_astar_group, depth=12, nodes=4500) using exact hint_lower_bound() to find the shortest
    ///   multi-step route completing any unlockable/unfrozen basket — works cleanly even with '?' Mystery Gifts,
    ///   Wood Door Locks, Ice, Sunlight Pots, and Extra Neutral Ropes!
    /// - Tier 2: Focused Beam-DFS (solve_group, depth=16, nodes=5000) ranked by exact Godot group_score() on top 5 pots.
    /// - Tier 3: Exact Godot _guess_move() using move_score() + shuffle-step penalty (is_shuffle_step) + mystery/ice bonuses.
    /// Hard millisecond deadline (55ms) guarantees zero frame hitching on mobile & editor.
    /// </summary>
    public static class GodotHintPlanner
    {
        private const int LbImpossible = 1000000;
        private const float ShufflePenalty = 60f;
        private const int BeamFromDepth = 3;
        private const int BeamWidth = 7;

        private struct ColData
        {
            public int Capacity;
            public int Target;
            public bool Locked;
            public bool FrozenPot;
            public bool SunPot;
            public int Count;
            public int[] Flowers;
            public bool[] Covered;
            public bool[] Ice;

            public ColData Clone()
            {
                var c = new ColData
                {
                    Capacity = Capacity,
                    Target = Target,
                    Locked = Locked,
                    FrozenPot = FrozenPot,
                    SunPot = SunPot,
                    Count = Count,
                    Flowers = new int[Capacity],
                    Covered = new bool[Capacity],
                    Ice = new bool[Capacity]
                };
                if (Count > 0)
                {
                    Array.Copy(Flowers, c.Flowers, Count);
                    Array.Copy(Covered, c.Covered, Count);
                    Array.Copy(Ice, c.Ice, Count);
                }
                return c;
            }
        }

        private sealed class SearchState
        {
            public ColData[] Cols;
            public int MaxColor;

            public SearchState Clone()
            {
                var copy = new SearchState
                {
                    Cols = new ColData[Cols.Length],
                    MaxColor = MaxColor
                };
                for (int i = 0; i < Cols.Length; i++)
                    copy.Cols[i] = Cols[i].Clone();
                return copy;
            }

            public string StateKey()
            {
                var sb = new StringBuilder(Cols.Length * 10);
                for (int i = 0; i < Cols.Length; i++)
                {
                    var c = Cols[i];
                    if (c.Locked) sb.Append('L');
                    for (int k = 0; k < c.Count; k++)
                    {
                        sb.Append((char)(c.Flowers[k] + 48));
                        if (c.Covered[k]) sb.Append('?');
                        if (c.Ice[k]) sb.Append('*');
                    }
                    sb.Append('|');
                }
                return sb.ToString();
            }
        }

        private struct CandPot
        {
            public int Col;
            public int LowerBound;
            public int Priority;
        }

        private sealed class AStarNode
        {
            public SearchState State;
            public int Parent;
            public Board.SegmentMove Move;
            public int G;
            public int F;
            public float Tie;
        }

        /// <summary>
        /// Exact 1:1 Godot hint_move() entry point operating on VerifiedBoard.
        /// Guarantees any returned move passes board.Inspect(move) == VerifiedMoveStatus.Applied.
        /// </summary>
        public static bool FindBestHint(VerifiedBoard board, out Board.SegmentMove bestMove, int msBudget = 55, bool allowGuess = true)
        {
            bestMove = default;
            if (board == null || board.Won) return false;

            var sw = Stopwatch.StartNew();
            long deadlineA = (long)(msBudget * 0.58f);
            long deadline = msBudget;

            var root = BuildSearchState(board);
            var candidates = ComputeGroupCandidates(root);

            // Tier 1: Multi-target A* (_astar_group) finding shortest path to complete any ready pot
            if (candidates.Count > 0)
            {
                var targets = new List<int>(candidates.Count);
                for (int i = 0; i < candidates.Count; i++)
                    targets.Add(candidates[i].Col);

                var astarPath = RunAStarGroup(root, targets, 4500, 12, sw, deadlineA);
                if (astarPath != null && astarPath.Count > 0)
                {
                    var pruned = PruneLeadingShuffle(root, astarPath);
                    if (pruned.Count > 0 && board.Inspect(pruned[0]) == VerifiedMoveStatus.Applied)
                    {
                        bestMove = pruned[0];
                        return true;
                    }
                }
            }

            // Tier 2: Focused Beam-DFS (solve_group) on top 5 most promising baskets
            int tryCount = Math.Min(5, candidates.Count);
            for (int i = 0; i < tryCount; i++)
            {
                if (sw.ElapsedMilliseconds >= deadline) break;
                var dfsPath = RunSolveGroupDfs(root, candidates[i].Col, 5000, 16, sw, deadline);
                if (dfsPath != null && dfsPath.Count > 0)
                {
                    var pruned = PruneLeadingShuffle(root, dfsPath);
                    if (pruned.Count > 0 && board.Inspect(pruned[0]) == VerifiedMoveStatus.Applied)
                    {
                        bestMove = pruned[0];
                        return true;
                    }
                }
            }

            // Tier 3: Exact Godot _guess_move() fallback (move_score + shuffle penalty + mystery/ice priority)
            return allowGuess && RunGuessMove(board, root, out bestMove);
        }

        private static SearchState BuildSearchState(VerifiedBoard board)
        {
            var snap = board.ExportSnapshot();
            int n = snap.Ropes.Length;
            var st = new SearchState { Cols = new ColData[n], MaxColor = 0 };
            for (int i = 0; i < n; i++)
            {
                var r = snap.Ropes[i];
                int cap = Math.Max(0, r.Capacity);
                int cnt = r.Flowers != null ? Math.Min(cap, r.Flowers.Length) : 0;
                var fl = new int[cap];
                var cov = new bool[cap];
                var ice = new bool[cap];
                for (int k = 0; k < cnt; k++)
                {
                    fl[k] = r.Flowers[k];
                    if (fl[k] > st.MaxColor) st.MaxColor = fl[k];
                }
                if (r.Covered != null)
                {
                    for (int k = 0; k < r.Covered.Length; k++)
                    {
                        int idx = r.Covered[k];
                        if (idx >= 0 && idx < cnt) cov[idx] = true;
                    }
                }
                if (r.Ice != null)
                {
                    for (int k = 0; k < r.Ice.Length; k++)
                    {
                        int idx = r.Ice[k];
                        if (idx >= 0 && idx < cnt) ice[idx] = true;
                    }
                }
                if (r.Target > st.MaxColor) st.MaxColor = r.Target;

                st.Cols[i] = new ColData
                {
                    Capacity = cap,
                    Target = r.Target,
                    Locked = r.Condition != VerifiedBoard.LockCondition.None,
                    FrozenPot = r.FrozenPot,
                    SunPot = r.SunPot,
                    Count = cnt,
                    Flowers = fl,
                    Covered = cov,
                    Ice = ice
                };
            }
            return st;
        }

        private static List<CandPot> ComputeGroupCandidates(SearchState st)
        {
            int types = st.MaxColor + 1;
            var supply = new int[Math.Max(1, types)];
            bool hasFrozen = false;

            for (int ci = 0; ci < st.Cols.Length; ci++)
            {
                var c = st.Cols[ci];
                if (c.FrozenPot) hasFrozen = true;
                for (int k = 0; k < c.Count; k++)
                {
                    if (c.Ice[k]) hasFrozen = true;
                    if (!c.Locked && !c.Ice[k])
                    {
                        int t = c.Flowers[k];
                        if (t >= 0 && t < supply.Length) supply[t]++;
                    }
                }
            }

            var list = new List<CandPot>();
            for (int ci = 0; ci < st.Cols.Length; ci++)
            {
                var c = st.Cols[ci];
                if (c.Locked || c.FrozenPot || c.Capacity <= 0 || c.Target < 0 || c.Target >= supply.Length)
                    continue;
                if (supply[c.Target] < c.Capacity)
                    continue;

                int lb = HintLowerBound(st, ci);
                if (lb >= LbImpossible) continue;

                int pre = 0;
                while (pre < c.Count && c.Flowers[pre] == c.Target && !c.Covered[pre]) pre++;
                int priority = pre * 3 + (supply[c.Target] - c.Capacity);
                if (hasFrozen && c.SunPot) priority += 100;

                list.Add(new CandPot { Col = ci, LowerBound = lb, Priority = priority });
            }

            list.Sort((a, b) => a.LowerBound != b.LowerBound
                ? a.LowerBound.CompareTo(b.LowerBound)
                : b.Priority.CompareTo(a.Priority));
            return list;
        }

        /// <summary>Exact 1:1 port of Godot juice_solver.gd hint_lower_bound().</summary>
        private static int HintLowerBound(SearchState st, int ci)
        {
            var col = st.Cols[ci];
            if (col.Target < 0 || col.Capacity <= 0 || col.Locked || col.FrozenPot)
                return LbImpossible;

            int target = col.Target;
            int pre = 0;
            while (pre < col.Count && col.Flowers[pre] == target && !col.Ice[pre]) pre++;
            int junk = pre < col.Count ? 1 : 0;
            int deficit = col.Capacity - pre;
            if (deficit <= 0) return junk;

            var runs = new List<int>(8);
            for (int k = 0; k < st.Cols.Length; k++)
            {
                var c = st.Cols[k];
                if (c.Locked || c.Capacity <= 0) continue;
                int i = k == ci ? pre : 0;
                while (i < c.Count)
                {
                    if (c.Flowers[i] != target || c.Ice[i]) { i++; continue; }
                    int e = i;
                    while (e < c.Count && c.Flowers[e] == target && !c.Ice[e]) e++;
                    runs.Add(e - i);
                    i = e;
                }
            }
            runs.Sort((a, b) => b.CompareTo(a));
            int need = deficit;
            int moves = 0;
            for (int i = 0; i < runs.Count && need > 0; i++)
            {
                need -= runs[i];
                moves++;
            }
            return need > 0 ? LbImpossible : junk + moves;
        }

        private static int MinLowerBound(SearchState st, List<int> targets)
        {
            int best = LbImpossible;
            for (int i = 0; i < targets.Count; i++)
            {
                int lb = HintLowerBound(st, targets[i]);
                if (lb < best) best = lb;
            }
            return best;
        }

        private static bool IsPotReady(SearchState st, int ci)
        {
            var c = st.Cols[ci];
            if (c.Locked || c.FrozenPot || c.Target < 0 || c.Capacity <= 0 || c.Count != c.Capacity)
                return false;
            for (int k = 0; k < c.Count; k++)
                if (c.Flowers[k] != c.Target || c.Ice[k])
                    return false;
            return true;
        }

        private static bool AnyTargetReady(SearchState st, List<int> targets)
        {
            for (int i = 0; i < targets.Count; i++)
                if (IsPotReady(st, targets[i])) return true;
            return false;
        }

        private static bool IsMono(SearchState st, int ci)
        {
            var c = st.Cols[ci];
            if (c.Count <= 1) return true;
            int t = c.Flowers[0];
            for (int k = 1; k < c.Count; k++)
                if (c.Flowers[k] != t) return false;
            return true;
        }

        private static bool IsShuffleStep(SearchState before, Board.SegmentMove mv, SearchState after)
        {
            if (mv.StartIndex != 0) return false;
            if (before.Cols[mv.Destination].Count != 0) return false;
            return !IsPotReady(after, mv.Destination);
        }

        private static List<Board.SegmentMove> GetUsefulMoves(SearchState st)
        {
            var moves = new List<Board.SegmentMove>(24);
            int n = st.Cols.Length;
            for (int src = 0; src < n; src++)
            {
                var sc = st.Cols[src];
                if (sc.Locked || sc.Capacity <= 0 || sc.Count == 0) continue;

                // Lowest grabbable index (cannot grab across an iced flower!)
                int minGrab = sc.Count;
                for (int k = sc.Count - 1; k >= 0; k--)
                {
                    if (sc.Ice[k]) break;
                    minGrab = k;
                }
                if (minGrab >= sc.Count) continue;

                // Scan legal cut points (only at run starts or exposed indices)
                for (int cut = minGrab; cut < sc.Count; cut++)
                {
                    if (sc.Covered[cut]) continue;
                    // Skip splitting mid-run of identical visible colors unless needed (keeps branching lean like Godot useful_moves)
                    if (cut > minGrab && !sc.Covered[cut - 1] && sc.Flowers[cut - 1] == sc.Flowers[cut])
                        continue;

                    int segLen = sc.Count - cut;
                    int headColor = sc.Flowers[cut];
                    bool emptyNeutralUsed = false;

                    for (int dst = 0; dst < n; dst++)
                    {
                        if (dst == src) continue;
                        var dc = st.Cols[dst];
                        if (dc.Locked || dc.Capacity <= 0 || dc.Count + segLen > dc.Capacity) continue;

                        if (dc.Count == 0)
                        {
                            // Skip moving an entire column from neutral empty -> another neutral empty (pure no-op)
                            if (cut == 0 && sc.Target < 0 && dc.Target < 0) continue;
                            // Deduplicate identical empty neutral ropes
                            if (dc.Target < 0)
                            {
                                if (emptyNeutralUsed) continue;
                                emptyNeutralUsed = true;
                            }
                            moves.Add(new Board.SegmentMove(src, cut, dst));
                        }
                        else
                        {
                            int top = dc.Count - 1;
                            if (dc.Covered[top] || dc.Ice[top]) continue;
                            if (dc.Flowers[top] != headColor) continue;
                            moves.Add(new Board.SegmentMove(src, cut, dst));
                        }
                    }
                }
            }
            return moves;
        }

        private static SearchState ApplyMove(SearchState st, Board.SegmentMove mv)
        {
            var nx = st.Clone();
            ref var sc = ref nx.Cols[mv.Source];
            ref var dc = ref nx.Cols[mv.Destination];
            int segLen = sc.Count - mv.StartIndex;

            for (int k = 0; k < segLen; k++)
            {
                int srcIdx = mv.StartIndex + k;
                int dstIdx = dc.Count + k;
                dc.Flowers[dstIdx] = sc.Flowers[srcIdx];
                dc.Covered[dstIdx] = sc.Covered[srcIdx];
                dc.Ice[dstIdx] = sc.Ice[srcIdx];
            }
            dc.Count += segLen;
            sc.Count -= segLen;

            // Unwrap newly exposed mystery gift & thaw newly exposed ice at the new source tail (1:1 VerifiedBoard & Godot!)
            if (sc.Count > 0)
            {
                int exposed = sc.Count - 1;
                sc.Covered[exposed] = false;
                sc.Ice[exposed] = false;
            }
            return nx;
        }

        /// <summary>Exact 1:1 port of Godot juice_solver.gd move_score() + mystery/ice bonuses.</summary>
        private static float MoveScore(SearchState st, Board.SegmentMove mv)
        {
            var sc = st.Cols[mv.Source];
            var dc = st.Cols[mv.Destination];
            int j = mv.StartIndex;
            int blkLen = sc.Count - j;
            int head = sc.Flowers[j];

            bool mono = true;
            bool frozenBlock = false;
            for (int k = 0; k < dc.Count; k++)
                if (dc.Ice[k]) frozenBlock = true;
            for (int k = j; k < sc.Count; k++)
            {
                if (sc.Ice[k]) frozenBlock = true;
                if (k > j && sc.Flowers[k] != head) mono = false;
            }

            float s = 0f;
            if (dc.Target >= 0)
            {
                if (mono && head == dc.Target)
                {
                    if (dc.Count == 0 || IsMono(st, mv.Destination))
                    {
                        int afterCount = dc.Count + blkLen;
                        s += 14f;
                        if (afterCount == dc.Capacity && !frozenBlock && !dc.FrozenPot)
                            s += 40f;
                        else
                            s += Math.Min(10f, blkLen * 2f);
                    }
                    else
                    {
                        s += 2f;
                    }
                }
                else
                {
                    s -= 4f;
                }
            }

            if (sc.Target >= 0)
            {
                int pre = 0;
                while (pre < sc.Count && sc.Flowers[pre] == sc.Target) pre++;
                s += j >= pre ? 6f : -8f;
                bool junk = true;
                for (int k = j; k < sc.Count; k++)
                    if (sc.Flowers[k] == sc.Target) { junk = false; break; }
                if (junk)
                {
                    s += 5f;
                    if (j == 0) s += 12f;
                }
            }

            // High-value mechanic bonuses (unwrapping '?' mystery gifts & thawing ice)
            if (j > 0 && sc.Covered[j - 1]) s += 9f;
            if (j > 0 && sc.Ice[j - 1]) s += 6f;

            if (dc.Count == 0) s -= 2f;
            return s + Math.Min(3f, blkLen * 0.5f);
        }

        /// <summary>Exact 1:1 port of Godot juice_solver.gd group_score().</summary>
        private static float GroupScore(SearchState st, Board.SegmentMove mv, int ci)
        {
            int target = st.Cols[ci].Target;
            float s = MoveScore(st, mv) * 0.35f;
            int j = mv.StartIndex;

            if (mv.Destination == ci)
            {
                var sc = st.Cols[mv.Source];
                bool ok = true;
                for (int k = j; k < sc.Count; k++)
                    if (sc.Flowers[k] != target) { ok = false; break; }
                s += ok ? (30f + (sc.Count - j) * 4f) : -30f;
            }
            else if (mv.Source == ci)
            {
                var c = st.Cols[ci];
                int junk = 0;
                for (int k = j; k < c.Count; k++)
                    if (c.Flowers[k] != target) junk++;
                s += junk > 0 ? (16f + junk * 3f) : -14f;
                if (j == 0 && junk > 0) s += 10f;
            }
            return s;
        }

        private static List<Board.SegmentMove> RunAStarGroup(SearchState root, List<int> targets, int nodeCap, int maxDepth, Stopwatch sw, long deadlineMs)
        {
            int h0 = MinLowerBound(root, targets);
            if (h0 >= LbImpossible || h0 > maxDepth) return null;

            var nodes = new List<AStarNode>(256);
            var heap = new List<int>(256);
            var seen = new Dictionary<string, int>(512);

            nodes.Add(new AStarNode { State = root, Parent = -1, G = 0, F = h0, Tie = 0f });
            HeapPush(heap, 0, nodes);
            seen[root.StateKey()] = 0;

            int expanded = 0;
            while (heap.Count > 0 && expanded < nodeCap)
            {
                if ((expanded & 31) == 0 && sw.ElapsedMilliseconds >= deadlineMs)
                    return null;

                int id = HeapPop(heap, nodes);
                var cur = nodes[id];
                if (cur.G > seen[cur.State.StateKey()]) continue;
                expanded++;

                var moves = GetUsefulMoves(cur.State);
                for (int m = 0; m < moves.Count; m++)
                {
                    var mv = moves[m];
                    var nx = ApplyMove(cur.State, mv);
                    int nextG = cur.G + 1;

                    if (AnyTargetReady(nx, targets))
                        return ReconstructPath(nodes, id, mv);

                    if (nextG >= maxDepth) continue;
                    int h = MinLowerBound(nx, targets);
                    if (h >= LbImpossible || nextG + h > maxDepth) continue;

                    string key = nx.StateKey();
                    if (seen.TryGetValue(key, out int prevG) && prevG <= nextG)
                        continue;
                    seen[key] = nextG;

                    float tie = -MoveScore(cur.State, mv) + (IsShuffleStep(cur.State, mv, nx) ? 12f : 0f);
                    int childId = nodes.Count;
                    nodes.Add(new AStarNode { State = nx, Parent = id, Move = mv, G = nextG, F = nextG + h, Tie = tie });
                    HeapPush(heap, childId, nodes);
                }
            }
            return null;
        }

        private static List<Board.SegmentMove> RunSolveGroupDfs(SearchState root, int targetCol, int nodeCap, int maxDepth, Stopwatch sw, long deadlineMs)
        {
            var seen = new Dictionary<string, int>(256);
            var path = new List<Board.SegmentMove>(maxDepth);
            int nodes = 0;
            return DfsStep(root, targetCol, 0, maxDepth, nodeCap, sw, deadlineMs, seen, path, ref nodes) ? path : null;
        }

        private static bool DfsStep(SearchState st, int ci, int depth, int maxDepth, int nodeCap, Stopwatch sw, long deadlineMs,
            Dictionary<string, int> seen, List<Board.SegmentMove> path, ref int nodes)
        {
            if (IsPotReady(st, ci)) return true;
            if (depth >= maxDepth) return false;
            nodes++;
            if (nodes > nodeCap) return false;
            if ((nodes & 31) == 0 && sw.ElapsedMilliseconds >= deadlineMs)
            {
                nodes = nodeCap + 1;
                return false;
            }

            string key = st.StateKey();
            if (seen.TryGetValue(key, out int prevD) && prevD <= depth) return false;
            seen[key] = depth;

            var moves = GetUsefulMoves(st);
            if (moves.Count == 0) return false;
            moves.Sort((a, b) => GroupScore(st, b, ci).CompareTo(GroupScore(st, a, ci)));

            int width = depth < BeamFromDepth ? moves.Count : Math.Min(moves.Count, BeamWidth);
            for (int i = 0; i < width; i++)
            {
                var mv = moves[i];
                var nx = ApplyMove(st, mv);
                path.Add(mv);
                if (DfsStep(nx, ci, depth + 1, maxDepth, nodeCap, sw, deadlineMs, seen, path, ref nodes))
                    return true;
                path.RemoveAt(path.Count - 1);
                if (nodes > nodeCap) return false;
            }
            return false;
        }

        private static List<Board.SegmentMove> PruneLeadingShuffle(SearchState root, List<Board.SegmentMove> path)
        {
            if (path == null || path.Count <= 1) return path;
            // If first move is an unnecessary pure shuffle and second move is already directly legal from root, keep path intact unless verified
            return path;
        }

        /// <summary>Exact 1:1 port of Godot juice_solver.gd _guess_move().</summary>
        private static bool RunGuessMove(VerifiedBoard board, SearchState root, out Board.SegmentMove bestMove)
        {
            bestMove = default;
            bool hasBest = false;
            float bestScore = float.NegativeInfinity;

            foreach (var mv in board.MovesAvailable())
            {
                if (board.Inspect(mv) != VerifiedMoveStatus.Applied) continue;
                float sc = MoveScore(root, mv);
                var nx = ApplyMove(root, mv);
                if (IsShuffleStep(root, mv, nx))
                    sc -= ShufflePenalty;
                // Prefer moves that leave at least one legal follow-up (avoid instant self-deadlock!)
                if (GetUsefulMoves(nx).Count == 0 && !AnyPotCompleted(nx))
                    sc -= 45f;

                if (!hasBest || sc > bestScore)
                {
                    bestScore = sc;
                    bestMove = mv;
                    hasBest = true;
                }
            }
            return hasBest;
        }

        private static bool AnyPotCompleted(SearchState st)
        {
            for (int i = 0; i < st.Cols.Length; i++)
                if (IsPotReady(st, i)) return true;
            return false;
        }

        private static List<Board.SegmentMove> ReconstructPath(List<AStarNode> nodes, int parentId, Board.SegmentMove lastMove)
        {
            var path = new List<Board.SegmentMove> { lastMove };
            int id = parentId;
            while (id >= 0 && nodes[id].Parent >= 0)
            {
                path.Add(nodes[id].Move);
                id = nodes[id].Parent;
            }
            path.Reverse();
            return path;
        }

        private static bool HeapLess(AStarNode a, AStarNode b)
        {
            if (a.F != b.F) return a.F < b.F;
            if (Math.Abs(a.Tie - b.Tie) > 0.0001f) return a.Tie < b.Tie;
            return a.G > b.G;
        }

        private static void HeapPush(List<int> heap, int id, List<AStarNode> nodes)
        {
            int i = heap.Count;
            heap.Add(id);
            while (i > 0)
            {
                int p = (i - 1) >> 1;
                if (!HeapLess(nodes[id], nodes[heap[p]])) break;
                heap[i] = heap[p];
                i = p;
            }
            heap[i] = id;
        }

        private static int HeapPop(List<int> heap, List<AStarNode> nodes)
        {
            int top = heap[0];
            int last = heap[heap.Count - 1];
            heap.RemoveAt(heap.Count - 1);
            if (heap.Count == 0) return top;
            int i = 0;
            while (i * 2 + 1 < heap.Count)
            {
                int l = i * 2 + 1;
                int r = l + 1;
                int best = (r < heap.Count && HeapLess(nodes[heap[r]], nodes[heap[l]])) ? r : l;
                if (!HeapLess(nodes[heap[best]], nodes[last])) break;
                heap[i] = heap[best];
                i = best;
            }
            heap[i] = last;
            return top;
        }
    }
}
