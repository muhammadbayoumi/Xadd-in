using System;
using System.Collections.Generic;
using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows.Forms.VisualStyles;

namespace mbiXaddin.Features.Redundancy
{
    /// <summary>
    /// High-performance redundant-relationship detector for P6 schedule networks.
    /// 
    /// Three-phase pipeline:
    ///   Phase 1 — Same-pair: multiple relations between same (Pred,Succ) → keep strongest
    ///   Phase 2 — Transitive: direct edge implied by indirect path → delete if indirect ≥ direct
    ///   Phase 3 — Calendar safety: un-flag deletions where mixed calendars exist on intermediate path
    ///
    /// Designed for 20K+ activities / 250K+ relations.
    /// All work is done on flat arrays — no LINQ, no heap allocations in hot loops.
    /// </summary>
    public sealed class RedundancyEngine
    {
        // ── Input data ──
        private Relation[] _relations;
        private ActivityInfo[] _activities;
        private int _activityCount;
        private int _relationCount;
        private string[] _calendarNames;   // small array (usually 2-5 entries)

        // ── Graph (CSR-like adjacency) ──
        // Forward: for each node, list of outgoing edges
        // Reverse: for each node, list of incoming edges
        private List<Edge>[] _fwd;
        private List<Edge>[] _rev;

        // ── Topological order ──
        private int[] _topoOrder;          // topoOrder[rank] = nodeIndex
        private int[] _topoPos;            // topoPos[nodeIndex] = rank

        // ── Results ──
        private int _samePairDeleted;
        private int _transitiveDeleted;
        private int _calendarReview;

        // ── Loop Handling ──
        private bool _hasCycle;
        private List<List<string>> _allLoops;

        // ── Cancellation ──
        private CancellationToken _ct;

        // ── Progress callback ──
        private Action<RedundancyProgress> _onProgress;

        // ═══════════════════════════════════════════════════════════
        //  PUBLIC API
        // ═══════════════════════════════════════════════════════════

        /// <summary>
        /// Run the full 3-phase analysis. Returns the Relation[] with Verdict set.
        /// Call from background thread.
        /// </summary>
        public RedundancyResult Execute(
            Relation[] relations,
            ActivityInfo[] activities,
            int activityCount,
            string[] calendarNames,
            Dictionary<string, int> activityIdToIndex,
            CancellationToken ct,
            Action<RedundancyProgress> onProgress = null)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();

            _relations = relations;
            _activities = activities;
            _activityCount = activityCount;
            _relationCount = relations.Length;
            _calendarNames = calendarNames;
            _ct = ct;
            _onProgress = onProgress;
            _samePairDeleted = 0;
            _transitiveDeleted = 0;
            _calendarReview = 0;
            _hasCycle = false;
            _allLoops = new List<List<string>>();

            // ── Phase 0: Compute effective weights ──
            Report("Phase 0", "Computing effective weights...", 5);
            ComputeEffectiveWeights();

            // ── Phase 1: Same-pair redundancy ──
            Report("Phase 1", "Detecting same-pair redundancies...", 10);
            Phase1_SamePairRedundancy();
            ct.ThrowIfCancellationRequested();

            // ── Build graph from surviving edges only ──
            Report("Phase 0", "Building directed graph...", 20);
            BuildGraph();
            ct.ThrowIfCancellationRequested();

            // ── Topological sort & Loop bypass ──
            Report("Phase 0", "Topological sort & Cycle detection...", 25);
            TopologicalSort(); // It will now bypass loops and finish sorting
            ct.ThrowIfCancellationRequested();

            // ── Phase 2: Transitive redundancy ──
            Report("Phase 2", "Analyzing transitive paths...", 30);
            Phase2_TransitiveRedundancy();
            ct.ThrowIfCancellationRequested();

            // ── Phase 3: Calendar safety ──
            Report("Phase 3", "Applying calendar safety filter...", 90);
            Phase3_CalendarSafety();

            sw.Stop();
            Report("Done", $"Complete in {sw.Elapsed.TotalSeconds:F1}s", 100);

            // Create flat list of loop activities for legacy support
            var flatLoopActivities = new List<string>();
            foreach (var loop in _allLoops) flatLoopActivities.AddRange(loop);

            return new RedundancyResult
            {
                TotalRelations = _relationCount,
                TotalActivities = _activityCount,
                SamePairDeleted = _samePairDeleted,
                TransitiveDeleted = _transitiveDeleted,
                CalendarReview = _calendarReview,
                Elapsed = sw.Elapsed,
                HasCycle = _hasCycle,
                CycleActivities = flatLoopActivities,
                AllLoops = _allLoops // Required for the detailed message
            };
        }

        // ═══════════════════════════════════════════════════════════
        //  EFFECTIVE WEIGHT
        // ═══════════════════════════════════════════════════════════

        private void ComputeEffectiveWeights()
        {
            for (int i = 0; i < _relationCount; i++)
            {
                ref Relation r = ref _relations[i];
                if (r.Verdict != DeleteVerdict.Keep) continue;

                double durPred = _activities[r.PredIdx].DurationDays;
                double durSucc = _activities[r.SuccIdx].DurationDays;

                r.EffectiveWeight = ComputeW(r.Type, r.LagDays, durPred, durSucc);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static double ComputeW(RelType type, double lag, double durPred, double durSucc)
        {
            switch (type)
            {
                case RelType.FS: return durPred + lag;
                case RelType.SS: return lag;
                case RelType.FF: return durPred + lag - durSucc;
                case RelType.SF: return lag - durSucc;
                default: return durPred + lag; // fallback to FS
            }
        }

        // ═══════════════════════════════════════════════════════════
        //  PHASE 1 — Same-Pair Redundancy
        // ═══════════════════════════════════════════════════════════

        private void Phase1_SamePairRedundancy()
        {
            // Group by (PredIdx, SuccIdx) using a dictionary.
            // Key = packed long: (pred << 32) | succ
            var groups = new Dictionary<long, List<int>>(_relationCount / 8);

            for (int i = 0; i < _relationCount; i++)
            {
                ref Relation r = ref _relations[i];
                long key = ((long)r.PredIdx << 32) | (uint)r.SuccIdx;

                if (!groups.TryGetValue(key, out var list))
                {
                    list = new List<int>(2); // most pairs have ≤2 relations
                    groups[key] = list;
                }
                list.Add(i);
            }

            foreach (var kvp in groups)
            {
                var indices = kvp.Value;
                if (indices.Count < 2) continue;

                // Find the one with max effective weight
                int bestIdx = indices[0];
                double bestW = _relations[bestIdx].EffectiveWeight;
                RelType bestType = _relations[bestIdx].Type;

                for (int k = 1; k < indices.Count; k++)
                {
                    int idx = indices[k];
                    double w = _relations[idx].EffectiveWeight;
                    RelType t = _relations[idx].Type;

                    // Higher W wins. Tie-break: FS > FF > SS > SF
                    if (w > bestW || (w == bestW && t < bestType))
                    {
                        bestW = w;
                        bestType = t;
                        bestIdx = idx;
                    }
                }

                // ── جديد: جلب أسماء الأنشطة (IDs) للعلاقة التي تم الإبقاء عليها ──
                string predId = _activities[_relations[bestIdx].PredIdx].Id;
                string succId = _activities[_relations[bestIdx].SuccIdx].Id;

                // Mark all except best as DELETE
                for (int k = 0; k < indices.Count; k++)
                {
                    int idx = indices[k];
                    if (idx != bestIdx)
                    {
                        _relations[idx].Verdict = DeleteVerdict.DeleteSamePair;

                        // تحديث النص ليعرض الأنشطة واسم العلاقة الأقوى
                        _relations[idx].ReasonText = $"Direct Duplicate: Kept stronger tie [{predId} ➔ {succId} ({bestType})]";

                        _samePairDeleted++;
                    }
                }
            }
        }
        // ═══════════════════════════════════════════════════════════
        //  GRAPH CONSTRUCTION (surviving edges only)
        // ═══════════════════════════════════════════════════════════

        private void BuildGraph()
        {
            _fwd = new List<Edge>[_activityCount];
            _rev = new List<Edge>[_activityCount];

            for (int i = 0; i < _activityCount; i++)
            {
                _fwd[i] = new List<Edge>(4);
                _rev[i] = new List<Edge>(4);
            }

            for (int i = 0; i < _relationCount; i++)
            {
                ref Relation r = ref _relations[i];
                if (r.Verdict != DeleteVerdict.Keep) continue;

                var edge = new Edge
                {
                    Target = r.SuccIdx,
                    Weight = r.EffectiveWeight,
                    RelationIdx = i
                };
                _fwd[r.PredIdx].Add(edge);

                var revEdge = new Edge
                {
                    Target = r.PredIdx,
                    Weight = r.EffectiveWeight,
                    RelationIdx = i
                };
                _rev[r.SuccIdx].Add(revEdge);
            }
        }

        // ═══════════════════════════════════════════════════════════
        //  TOPOLOGICAL SORT & LOOP BYPASS (Kahn's BFS)
        // ═══════════════════════════════════════════════════════════

        private void TopologicalSort()
        {
            int n = _activityCount;
            var inDeg = new int[n];

            for (int u = 0; u < n; u++)
            {
                var edges = _fwd[u];
                for (int e = 0; e < edges.Count; e++)
                    inDeg[edges[e].Target]++;
            }

            // Use a simple array-based queue
            var queue = new int[n];
            int qHead = 0, qTail = 0;

            for (int u = 0; u < n; u++)
            {
                if (inDeg[u] == 0)
                    queue[qTail++] = u;
            }

            _topoOrder = new int[n];
            _topoPos = new int[n];
            int count = 0;

            while (count < n)
            {
                // Standard Kahn's
                while (qHead < qTail)
                {
                    int u = queue[qHead++];
                    _topoOrder[count] = u;
                    _topoPos[u] = count;
                    count++;

                    var edges = _fwd[u];
                    for (int e = 0; e < edges.Count; e++)
                    {
                        int v = edges[e].Target;
                        if (--inDeg[v] == 0)
                            queue[qTail++] = v;
                    }
                }

                // If queue is empty but nodes remain -> Loop detected!
                if (count < n)
                {
                    _hasCycle = true;

                    int stuckNode = -1;
                    for (int i = 0; i < n; i++)
                    {
                        if (inDeg[i] > 0) { stuckNode = i; break; }
                    }

                    if (stuckNode != -1)
                    {
                        // 1. Trace the true cycle using a Dictionary to track positions
                        var path = new List<int>();
                        var visited = new Dictionary<int, int>();
                        int curr = stuckNode;

                        while (curr != -1 && !visited.ContainsKey(curr))
                        {
                            visited[curr] = path.Count;
                            path.Add(curr);

                            int next = -1;
                            var edges = _fwd[curr];
                            for (int e = 0; e < edges.Count; e++)
                            {
                                if (inDeg[edges[e].Target] > 0)
                                {
                                    next = edges[e].Target;
                                    break;
                                }
                            }
                            curr = next;
                        }

                        // 2. Extract only the loop portion 
                        if (curr != -1 && visited.ContainsKey(curr))
                        {
                            int startIdx = visited[curr];
                            var loopTaskIds = new List<string>();
                            for (int i = startIdx; i < path.Count; i++)
                            {
                                loopTaskIds.Add(_activities[path[i]].Id);
                            }
                            _allLoops.Add(loopTaskIds);

                            // Force break the cycle exactly at the loop start
                            inDeg[curr] = 0;
                            queue[qTail++] = curr;
                        }
                        else
                        {
                            // Fallback (Self-Loop or isolated edge)
                            _allLoops.Add(new List<string> { _activities[stuckNode].Id });
                            inDeg[stuckNode] = 0;
                            queue[qTail++] = stuckNode;
                        }
                    }
                }
            }
        }

        // ═══════════════════════════════════════════════════════════
        //  PHASE 2 — Transitive Redundancy (Reverse Longest-Path DP)
        // ═══════════════════════════════════════════════════════════

        private void Phase2_TransitiveRedundancy()
        {
            int n = _activityCount;

            // ── Step 1: Identify candidate edges ──
            var outDeg = new int[n];
            for (int u = 0; u < n; u++)
                outDeg[u] = _fwd[u].Count;

            var targetSet = new HashSet<int>();
            var candidateEdges = new List<int>();

            for (int i = 0; i < _relationCount; i++)
            {
                ref Relation r = ref _relations[i];
                if (r.Verdict != DeleteVerdict.Keep) continue;
                if (outDeg[r.PredIdx] >= 2)
                {
                    targetSet.Add(r.SuccIdx);
                    candidateEdges.Add(i);
                }
            }

            if (candidateEdges.Count == 0) return;

            // ── Group candidate edges by target ──
            var candidatesByTarget = new Dictionary<int, List<int>>(targetSet.Count);
            foreach (int ci in candidateEdges)
            {
                int t = _relations[ci].SuccIdx;
                if (!candidatesByTarget.TryGetValue(t, out var list))
                {
                    list = new List<int>(4);
                    candidatesByTarget[t] = list;
                }
                list.Add(ci);
            }

            // ── Step 2: For each target, compute longest paths & check ──
            double[] lp = new double[n]; // reused for each target
            int[] nextNode = new int[n]; // <--- جديد: مصفوفة لحفظ المسار الذي سلكته الخوارزمية

            int processed = 0;
            int totalTargets = candidatesByTarget.Count;

            foreach (var kvp in candidatesByTarget)
            {
                _ct.ThrowIfCancellationRequested();

                int t = kvp.Key;
                var edgesForTarget = kvp.Value;
                int tPos = _topoPos[t];

                // Initialize LP and nextNode
                for (int i = 0; i <= tPos; i++)
                {
                    lp[_topoOrder[i]] = double.NegativeInfinity;
                    nextNode[_topoOrder[i]] = -1; // تصفير المسار
                }
                lp[t] = 0.0;

                // Reverse pass: from tPos-1 down to 0
                for (int rank = tPos - 1; rank >= 0; rank--)
                {
                    int u = _topoOrder[rank];
                    double best = double.NegativeInfinity;
                    int bestNext = -1; // <--- جديد: لحفظ أفضل نشاط تالي

                    var edges = _fwd[u];
                    for (int e = 0; e < edges.Count; e++)
                    {
                        int v = edges[e].Target;
                        if (_topoPos[v] <= tPos)
                        {
                            double candidate = edges[e].Weight + lp[v];
                            if (candidate > best)
                            {
                                best = candidate;
                                bestNext = v; // حفظ النشاط الذي أعطانا أطول مسار
                            }
                        }
                    }

                    lp[u] = best;
                    nextNode[u] = bestNext; // تخزين النشاط في المصفوفة
                }

                // Check each candidate edge (s→t)
                for (int ci = 0; ci < edgesForTarget.Count; ci++)
                {
                    int relIdx = edgesForTarget[ci];
                    ref Relation r = ref _relations[relIdx];
                    int s = r.PredIdx;
                    double wDirect = r.EffectiveWeight;

                    // Find max indirect path: s → w → ... → t (w ≠ t)
                    double indirectMax = double.NegativeInfinity;
                    int bestW = -1; // <--- جديد: حفظ أول نشاط في المسار البديل الأقوى
                    var sEdges = _fwd[s];

                    for (int e = 0; e < sEdges.Count; e++)
                    {
                        int w = sEdges[e].Target;
                        if (w == t) continue; // skip the direct edge itself

                        if (lp[w] > double.NegativeInfinity)
                        {
                            double path = sEdges[e].Weight + lp[w];
                            if (path > indirectMax)
                            {
                                indirectMax = path;
                                bestW = w; // التقاط النشاط
                            }
                        }
                    }

                    if (indirectMax >= wDirect)
                    {
                        r.Verdict = DeleteVerdict.DeleteTransitive;

                        // ── بناء سلسلة الأنشطة التي تمثل المسار البديل ──
                        List<string> pathIds = new List<string>();
                        int curr = bestW;
                        int safeCounter = 0; // حماية إضافية من أي حلقات لا نهائية أثناء بناء النص

                        // تتبع المسار من النشاط البديل الأول وحتى نصل للهدف t
                        while (curr != -1 && curr != t && safeCounter < 15)
                        {
                            pathIds.Add(_activities[curr].Id);
                            curr = nextNode[curr];
                            safeCounter++;
                        }

                        if (curr != t && curr != -1) pathIds.Add("..."); // إذا كان المسار طويلاً جداً

                        string pathStr = string.Join(" ➔ ", pathIds);

                        // تحديث رسالة الإكسيل لتشمل المسار الدقيق
                        r.ReasonText = $"Transitive Redundancy: Covered by indirect path via [{pathStr}]";
                        _transitiveDeleted++;
                    }
                }

                // Progress
                processed++;
                if ((processed & 0xFF) == 0) // report every 256 targets
                {
                    int pct = 30 + (int)(60.0 * processed / totalTargets);
                    Report("Phase 2", $"Checked {processed:N0}/{totalTargets:N0} targets...", pct);
                }
            }
        }
        // ═══════════════════════════════════════════════════════════
        //  PHASE 3 — Calendar Safety Filter
        // ═══════════════════════════════════════════════════════════

        private void Phase3_CalendarSafety()
        {
            // Quick exit: if only 1 calendar in the entire project → nothing to check
            if (_calendarNames == null || _calendarNames.Length <= 1) return;

            int n = _activityCount;

            for (int i = 0; i < _relationCount; i++)
            {
                ref Relation r = ref _relations[i];
                if (r.Verdict != DeleteVerdict.DeleteTransitive) continue;

                int s = r.PredIdx;
                int t = r.SuccIdx;
                int calS = _activities[s].CalendarIdx;
                int calT = _activities[t].CalendarIdx;

                bool mixedCal = false;
                int sPos = _topoPos[s];
                int tPos = _topoPos[t];

                var stack = new Stack<int>(32);
                var visited = new HashSet<int>();

                // Push all successors of s (except t)
                var sEdges = _fwd[s];
                for (int e = 0; e < sEdges.Count; e++)
                {
                    int w = sEdges[e].Target;
                    if (w != t && _topoPos[w] < tPos)
                        stack.Push(w);
                }

                int conflictingNode = -1;

                while (stack.Count > 0 && !mixedCal)
                {
                    int node = stack.Pop();
                    if (!visited.Add(node)) continue;

                    int nodeCal = _activities[node].CalendarIdx;
                    if (nodeCal != calS || nodeCal != calT)
                    {
                        mixedCal = true;
                        conflictingNode = node;
                        break;
                    }

                    var edges = _fwd[node];
                    for (int e = 0; e < edges.Count; e++)
                    {
                        int next = edges[e].Target;
                        if (next == t) continue;
                        if (_topoPos[next] < tPos && !visited.Contains(next))
                            stack.Push(next);
                    }
                }

                if (mixedCal)
                {
                    r.Verdict = DeleteVerdict.Review;
                    r.ConflictingActivityIdx = conflictingNode;
                    r.ReasonText = $"Calendar Mismatch: Review indirect path via Activity ({_activities[conflictingNode].Id})";
                    _transitiveDeleted--;
                    _calendarReview++;
                }
            }
        }

        // ═══════════════════════════════════════════════════════════
        //  UTILITY
        // ═══════════════════════════════════════════════════════════

        /// <summary>
        /// Access the processed relations (with Verdict set).
        /// </summary>
        public Relation[] GetRelations() => _relations;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void Report(string phase, string msg, int pct)
        {
            _onProgress?.Invoke(new RedundancyProgress
            {
                Phase = phase,
                Message = msg,
                Percent = Math.Min(pct, 100)
            });
        }
    }
}