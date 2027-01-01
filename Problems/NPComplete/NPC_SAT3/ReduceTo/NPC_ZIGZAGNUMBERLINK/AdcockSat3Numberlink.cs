using System.Text;
using System.Text.Json.Serialization;
using API.Interfaces;
using API.Problems.NPComplete.NPC_ZIGZAGNUMBERLINK;

namespace API.Problems.NPComplete.NPC_SAT3.ReduceTo.NPC_ZIGZAGNUMBERLINK;

// 3SAT -> Zig-Zag Numberlink.
//
// Construction:
//   [P1] Ordering step. Every variable occurring with both signs is replaced by three rows A, Abar, B. Negative occurrences
//        use A, positive occurrences use B, and two extra clauses (!Abar | !B) and (A | Abar) tie them together. Clauses are
//        laid out as: all (!Abar | !B) clauses, then the original clauses, then all (A | Abar) clauses. Afterwards, for every
//        row, all negative occurrences come before all positive ones.
//   [P2] Grid. One 22 x 24 gadget per (row, literal slot); a crossover gadget by default, a "prevent false" gadget where the
//        slot holds a positive literal of that row's variable, a "prevent true" gadget where it holds a negative literal.
//        Two-way splits (exit distance 8) on the left and right of every row, three-way splits (exit distance 24) above and
//        below every clause, and domino tilings of the remaining margin cells.
//   [P3] Solutions. A satisfying assignment fixes the lane (false = top, true = bottom) of every row and one satisfied slot of
//        every clause; each tile then has a precomputed complete cover that is stitched together along the lane cells.
class AdcockSat3Numberlink : IReduction<SAT3, ZIGZAGNUMBERLINK> {

    // --- Fields ---
    public string reductionName { get; } = "Adcock's Numberlink Reduction";
    public string reductionDefinition { get; } = "Follows the gadget reduction sketched by Adcock et al.: every variable becomes a row of crossover gadgets whose path pieces run along a top (false) or bottom (true) lane, every clause becomes a vertical path that a three-way split sends through one of three columns, and obstacle pairs force every other cell to be covered. Because the published sketch does not keep a variable consistent across its row, literals are first renamed so that each row sees all its negative occurrences before all its positive ones (two extra rows and two extra clauses per mixed variable). The prevent-true gadget uses a different obstacle position from the figure in the paper, because the figure's position makes the true setting unsolvable even when the clause path is absent.";
    public string source { get; } = "Adcock, Aaron, Erik D. Demaine, Martin L. Demaine, Michael P. O'Brien, Felix Reidl, Fernando Sanchez Villaamil, and Blair D. Sullivan. \"Zig-Zag Numberlink is NP-Complete.\" Journal of Information Processing 23.3 (2015): 239-245.";
    public string sourceLink { get; } = "https://arxiv.org/abs/1410.5845";
    public string[] contributors { get; } = { "Andrija Sevaljevic", "Brayden Peck", "Charles Johnson" };
    // Declared, not derived. The grid has 22 * rows + 10 lines and 72 * clauses + 10 columns, where rows <= 3 * variables and
    // clauses <= clauses + 2 * variables, so the output size is O(variables * clauses), quadratic in the input size.
    public ReductionCost cost { get; } = ReductionCost.Quadratic;
    // Declared, not derived. Gadgets are designed to interact: lanes, clause columns, splits and obstacle pairs jointly
    // enforce the satisfiability constraint.
    public ReductionType reductionType { get; } = ReductionType.ComponentDesign;
    // Declared, not derived. Every output cell is produced in O(1) time, so the running time equals the output size.
    public ReductionComplexityBucket complexityBucket { get; } = ReductionComplexityBucket.Polynomial;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? complexity { get; set; } = "O(v * c), v = variables and c = clauses of the 3SAT input";
    private Dictionary<Object, Object> _gadgetMap = new Dictionary<Object, Object>();

    private SAT3 _reductionFrom;
    private ZIGZAGNUMBERLINK _reductionTo = null!;
    private Plan _plan = null!;
    private Layout _layout = null!;

    public string sourceFile { get; } = SourceFile.Path();

    // --- Constants (grid geometry) ---
    private const int GR = 22, GC = 24;                    // gadget size
    private const int Ht = 5, Hb = 5, Lw = 5, Rw = 5;      // margin sizes
    private const int LaneTop = 6, LaneBottom = 14;        // lane rows inside a gadget (false = top, true = bottom)
    private const int ClauseCol = 9;                       // column of the vertical clause lane inside a gadget
    private const int KindX = 0, KindPF = 1, KindPT = 2;   // crossover, prevent-false (positive literal), prevent-true (negative literal)

    // --- Properties ---
    public Dictionary<Object, Object> gadgetMap {
        get {
            return _gadgetMap;
        }
        set {
            _gadgetMap = value;
        }
    }
    public SAT3 reductionFrom {
        get {
            return _reductionFrom;
        }
        set {
            _reductionFrom = value;
        }
    }
    public ZIGZAGNUMBERLINK reductionTo {
        get {
            return _reductionTo;
        }
        set {
            _reductionTo = value;
        }
    }

    /// <summary>Number of variable rows of gadgets in the produced grid (after the ordering step).</summary>
    internal int rowCount => _layout.Rows;
    /// <summary>Number of clause slots (columns of gadgets) in the produced grid, three per clause.</summary>
    internal int columnCount => _layout.Cols;

    // --- Methods Including Constructors ---
    public AdcockSat3Numberlink(SAT3 from) {
        _reductionFrom = from;
        _reductionTo = reduce();
    }
    public AdcockSat3Numberlink(string instance) : this(new SAT3(instance)) { }
    public AdcockSat3Numberlink() : this(new SAT3()) { }

    public ZIGZAGNUMBERLINK reduce() {
        _plan = MakePlan(_reductionFrom);
        _layout = BuildLayout(_plan);

        // Serialise in the Numberlink instance format: rows separated by ";\n", cells by ",", trailing ";".
        var sb = new StringBuilder(_layout.Cells.Length * 4);
        for (int r = 0; r < _layout.Hg; r++) {
            for (int c = 0; c < _layout.Wg; c++) {
                if (c > 0) sb.Append(',');
                sb.Append(_layout.Cells[r * _layout.Wg + c]);
            }
            sb.Append(r + 1 < _layout.Hg ? ";\n" : ";");
        }
        // The target gets the grid itself beside its text, so it need not read the text back.
        int[][] grid = _layout.Cells.Chunk(_layout.Wg).ToArray();
        _reductionTo = new ZIGZAGNUMBERLINK(sb.ToString(), grid);
        return _reductionTo;
    }

    // Maps a 3SAT certificate such as "(x1:True,x2:False)" to a Numberlink certificate for reductionTo.
    public string mapSolutions(string problemFromSolution) {
        // Check the 3SAT solution first (same convention as the other 3SAT reductions).
        bool valid;
        try {
            valid = reductionFrom.defaultVerifier.verify(reductionFrom, problemFromSolution);
        } catch (CertificateParseException ex) {
            throw new ReductionInputException(this, problemFromSolution, reductionFrom.certificateFormat, ex.Message);
        }
        if (!valid) {
            throw new ReductionInputException(this, problemFromSolution, reductionFrom.certificateFormat, "assignment does not satisfy the formula");
        }

        // [P3] Row lanes: variables not listed in the certificate default to false, which is safe because the verifier
        // accepted the certificate, so every clause already holds a listed true literal.
        Dictionary<string, bool> alpha = ParseAssignment(problemFromSolution);
        bool[] rowAssign = new bool[_plan.RowCount];
        foreach (string v in _plan.Names) {
            bool val = alpha.TryGetValue(v, out bool b) && b;
            int[] rows = _plan.RowsOf[v];
            if (rows.Length == 3) {
                rowAssign[rows[0]] = val;      // A
                rowAssign[rows[1]] = !val;     // Abar
                rowAssign[rows[2]] = val;      // B
            } else {
                rowAssign[rows[0]] = val;
            }
        }

        // [P3] One satisfied slot per clause of the ordered formula.
        int m = _plan.Clauses.Count;
        int[] choice = new int[m];
        for (int t = 0; t < m; t++) {
            int s = -1;
            for (int k = 0; k < 3; k++) {
                Lit lit = _plan.Clauses[t][k];
                if (rowAssign[lit.Row] == lit.Positive) {
                    s = k;
                    break;
                }
            }
            if (s < 0) {
                throw new InvalidOperationException("internal error: the ordered formula is not satisfied by the mapped assignment");
            }
            choice[t] = s;
        }

        int[] nbr = FillEdges(_layout, rowAssign, choice);

        // Read the paths off the edge set, from the first endpoint (row-major) of every pair to the second.
        int w = _layout.Wg;
        int cells = _layout.Hg * _layout.Wg;
        var paths = new Dictionary<int, List<int>>();
        foreach (int id in _reductionTo.pairIds) {
            var (ax, ay, bx, by) = _reductionTo.endpoints[id];
            int start = ay * w + ax, finish = by * w + bx;
            var path = new List<int> { start };
            int prev = -1, cur = start;
            while (cur != finish) {
                int next = nbr[2 * cur] >= 0 && nbr[2 * cur] != prev ? nbr[2 * cur] : nbr[2 * cur + 1];
                if (next < 0 || path.Count > cells) {
                    throw new InvalidOperationException("internal error: broken path while assembling the certificate");
                }
                prev = cur;
                cur = next;
                path.Add(cur);
            }
            paths[id] = path;
        }
        return NumberlinkCertificate.Build(_reductionTo, paths);
    }

    // =================================================================================================================
    // [P1] Ordering step
    // =================================================================================================================

    private readonly record struct Lit(int Row, bool Positive);

    private sealed class Plan {
        public List<string> Names = new List<string>();                                  // variables in order of first appearance
        public List<string> Mixed = new List<string>();                                  // variables occurring with both signs
        public int RowCount;
        public Dictionary<string, int[]> RowsOf = new Dictionary<string, int[]>();       // [A, Abar, B] for mixed, [v] otherwise
        public List<Lit[]> Clauses = new List<Lit[]>();                                  // ordered clauses, each padded to 3 slots
    }

    private static Lit[] Pad(Lit[] lits) {
        Lit[] padded = new Lit[3];
        for (int k = 0; k < 3; k++) {
            padded[k] = lits[Math.Min(k, lits.Length - 1)];
        }
        return padded;
    }

    private static Plan MakePlan(SAT3 sat) {
        var plan = new Plan();
        var hasPos = new Dictionary<string, bool>();
        var hasNeg = new Dictionary<string, bool>();
        foreach (List<string> clause in sat.clauses) {
            foreach (string literal in clause) {
                bool negative = literal.StartsWith("!");
                string v = negative ? literal.Substring(1) : literal;
                if (!hasPos.ContainsKey(v)) {
                    plan.Names.Add(v);
                    hasPos[v] = false;
                    hasNeg[v] = false;
                }
                if (negative) hasNeg[v] = true; else hasPos[v] = true;
            }
        }

        foreach (string v in plan.Names) {
            if (hasPos[v] && hasNeg[v]) {
                plan.Mixed.Add(v);
                plan.RowsOf[v] = new[] { plan.RowCount, plan.RowCount + 1, plan.RowCount + 2 };
                plan.RowCount += 3;
            } else {
                plan.RowsOf[v] = new[] { plan.RowCount };
                plan.RowCount += 1;
            }
        }

        // (!Abar | !B) for every mixed variable first ...
        foreach (string v in plan.Mixed) {
            int[] r = plan.RowsOf[v];
            plan.Clauses.Add(Pad(new[] { new Lit(r[1], false), new Lit(r[2], false) }));
        }
        // ... then the original clauses, negative occurrences on A and positive occurrences on B ...
        foreach (List<string> clause in sat.clauses) {
            var lits = new List<Lit>();
            foreach (string literal in clause) {
                bool negative = literal.StartsWith("!");
                string v = negative ? literal.Substring(1) : literal;
                int[] r = plan.RowsOf[v];
                if (r.Length == 3) {
                    lits.Add(negative ? new Lit(r[0], false) : new Lit(r[2], true));
                } else {
                    lits.Add(new Lit(r[0], !negative));
                }
            }
            plan.Clauses.Add(Pad(lits.ToArray()));
        }
        // ... and finally (A | Abar).
        foreach (string v in plan.Mixed) {
            int[] r = plan.RowsOf[v];
            plan.Clauses.Add(Pad(new[] { new Lit(r[0], true), new Lit(r[1], true) }));
        }
        return plan;
    }

    private static Dictionary<string, bool> ParseAssignment(string certificate) {
        var result = new Dictionary<string, bool>();
        string stripped = certificate.Replace(" ", "").Replace("(", "").Replace(")", "");
        foreach (string part in stripped.Split(',')) {
            string[] kv = part.Split(':');
            if (kv.Length <= 1) kv = part.Split('=');
            if (kv.Length < 2) continue;
            result[kv[0]] = kv[1] == "True" || kv[1] == "T";
        }
        return result;
    }

    // =================================================================================================================
    // [P2] Grid construction
    // =================================================================================================================

    private sealed class Layout {
        public int Rows, Cols, Clauses, Hg, Wg;
        public int[] Cells = Array.Empty<int>();                                          // pair number per cell, row-major
        public int[] Kind = Array.Empty<int>();                                           // gadget kind per (row, slot)
        public List<(int r1, int c1, int r2, int c2)> RectPairs = new List<(int, int, int, int)>();
    }

    private static List<(int r1, int c1, int r2, int c2)> GadgetPairs(int kind) {
        int[] d = AdcockSat3NumberlinkData.GadgetPairs;
        var pairs = new List<(int, int, int, int)>(d.Length / 4 + 1);
        for (int k = 0; k < d.Length; k += 4) pairs.Add((d[k], d[k + 1], d[k + 2], d[k + 3]));
        if (kind == KindPF) pairs.Add((4, 9, 5, 9));
        if (kind == KindPT) pairs.Add((12, 9, 13, 9));
        return pairs;
    }

    private static string KindName(int kind) => kind == KindX ? "X" : (kind == KindPF ? "PF" : "PT");

    // A split flows downwards: entry at (0,2), exits on row 4 at columns 2, 2 + D, ... (ways of them).
    private static (int Cols, List<(int r1, int c1, int r2, int c2)> Pairs) SplitTemplate(int D, int ways) {
        int span = D * (ways - 1);
        var pairs = new List<(int, int, int, int)>();
        for (int r = 0; r <= 1; r++) {
            pairs.Add((r, 0, r, 1));
            for (int c = 3; c < span + 4; c += 2) pairs.Add((r, c, r, c + 1));
        }
        pairs.Add((2, 0, 2, 1));
        pairs.Add((2, span + 3, 2, span + 4));
        for (int r = 3; r <= 4; r++) {
            pairs.Add((r, 0, r, 1));
            pairs.Add((r, span + 3, r, span + 4));
        }
        for (int c = 3; c < span + 3; c++) {
            if ((c - 2) % D == 0 && (c - 2) / D < ways) continue;     // exit corridor
            pairs.Add((3, c, 4, c));
        }
        return (span + 5, pairs);
    }

    // Tiles a rectangle with dominoes (pairs of adjacent cells) and, if its area is odd, one straight tromino (two cells
    // with a free cell between them).
    private static List<(int r1, int c1, int r2, int c2)> RectTiling(int r0, int c0, int h, int w) {
        var pairs = new List<(int, int, int, int)>();
        if (h % 2 == 0) {
            for (int r = r0; r < r0 + h; r += 2)
                for (int c = c0; c < c0 + w; c++) pairs.Add((r, c, r + 1, c));
            return pairs;
        }
        int cc = c0;
        if (w % 2 == 1) {
            pairs.Add((r0, cc, r0, cc + 2));
            cc += 3;
        }
        while (cc < c0 + w) {
            pairs.Add((r0, cc, r0, cc + 1));
            cc += 2;
        }
        for (int r = r0 + 1; r < r0 + h; r += 2)
            for (int c = c0; c < c0 + w; c++) pairs.Add((r, c, r + 1, c));
        return pairs;
    }

    // Coordinate maps from a split's own (flow, cross) cells into the grid.
    private static Func<int, int, (int, int)> LeftMap(int i) {
        int r0 = Ht + GR * i;
        return (r, c) => (r0 + 4 + c, r);
    }
    private static Func<int, int, (int, int)> RightMap(int i, int wg) {
        int r0 = Ht + GR * i;
        return (r, c) => (r0 + 4 + c, wg - 1 - r);
    }
    private static Func<int, int, (int, int)> TopMap(int t) {
        int cx = Lw + 3 * GC * t + ClauseCol - 2;
        return (r, c) => (r, cx + c);
    }
    private static Func<int, int, (int, int)> BottomMap(int t, int hg) {
        int cx = Lw + 3 * GC * t + ClauseCol - 2;
        return (r, c) => (hg - 1 - r, cx + c);
    }

    private static Layout BuildLayout(Plan plan) {
        int n = plan.RowCount, m = plan.Clauses.Count, k3 = 3 * m;
        var L = new Layout {
            Rows = n, Clauses = m, Cols = k3,
            Hg = Ht + GR * n + Hb,
            Wg = Lw + GC * k3 + Rw
        };
        int wg = L.Wg, hg = L.Hg;
        L.Cells = new int[hg * wg];
        L.Kind = new int[n * k3];

        int nextId = 0;
        // Pair numbers are handed out in a fixed order: row chains, clause paths, then obstacle pairs tile by tile.
        int[,] chain = new int[n, k3 + 1];
        for (int i = 0; i < n; i++)
            for (int k = 0; k <= k3; k++) chain[i, k] = ++nextId;
        int[] clauseId = new int[m];
        for (int t = 0; t < m; t++) clauseId[t] = ++nextId;

        void Put(int r, int c, int v) {
            if (L.Cells[r * wg + c] != 0) throw new InvalidOperationException("internal error: overlapping tiles at (" + r + "," + c + ")");
            L.Cells[r * wg + c] = v;
        }
        void PutPair(int r1, int c1, int r2, int c2) {
            int p = ++nextId;
            Put(r1, c1, p);
            Put(r2, c2, p);
        }
        void PlaceSplit(Func<int, int, (int, int)> map, int d, int ways, int entryId) {
            var tpl = SplitTemplate(d, ways);
            foreach (var (r1, c1, r2, c2) in tpl.Pairs) {
                var a = map(r1, c1);
                var b = map(r2, c2);
                PutPair(a.Item1, a.Item2, b.Item1, b.Item2);
            }
            var e = map(0, 2);
            Put(e.Item1, e.Item2, entryId);
        }

        // Gadget grid.
        for (int i = 0; i < n; i++) {
            for (int j = 0; j < k3; j++) {
                Lit lit = plan.Clauses[j / 3][j % 3];
                int kind = lit.Row != i ? KindX : (lit.Positive ? KindPF : KindPT);
                L.Kind[i * k3 + j] = kind;
                int r0 = Ht + GR * i, c0 = Lw + GC * j;
                foreach (var (a, b, c, d) in GadgetPairs(kind)) PutPair(r0 + a, c0 + b, r0 + c, c0 + d);
                int filler = ++nextId;                         // the pair inside the gadget that fills the unused lane
                Put(r0 + 9, c0 + 2, filler);
                Put(r0 + 10, c0 + 18, filler);
                Put(r0 + 9, c0 + 6, chain[i, j]);              // terminal on the left of the clause lane
                Put(r0 + 10, c0 + 12, chain[i, j + 1]);        // terminal on the right of the clause lane
            }
        }

        // Splits.
        for (int i = 0; i < n; i++) {
            PlaceSplit(LeftMap(i), 8, 2, chain[i, 0]);
            PlaceSplit(RightMap(i, wg), 8, 2, chain[i, k3]);
        }
        for (int t = 0; t < m; t++) {
            PlaceSplit(TopMap(t), 24, 3, clauseId[t]);
            PlaceSplit(BottomMap(t, hg), 24, 3, clauseId[t]);
        }

        // Remaining margin cells.
        var rects = new List<(int r0, int c0, int h, int w)>();
        var intervals = new List<(int a, int b)> { (0, Lw + 7 - 1) };
        for (int t = 0; t < m - 1; t++) intervals.Add((Lw + 3 * GC * t + 60, Lw + 3 * GC * (t + 1) + 7 - 1));
        intervals.Add((Lw + 3 * GC * (m - 1) + 60, wg - 1));
        foreach (var (a, b) in intervals) {
            rects.Add((0, a, 5, b - a + 1));
            rects.Add((hg - 5, a, 5, b - a + 1));
        }
        for (int i = 0; i < n; i++) {
            int r0 = Ht + GR * i;
            foreach (int c0 in new[] { 0, wg - Rw }) {
                rects.Add((r0, c0, 4, 5));
                rects.Add((r0 + 17, c0, 5, 5));
            }
        }
        foreach (var (r0, c0, h, w) in rects) {
            foreach (var (r1, c1, r2, c2) in RectTiling(r0, c0, h, w)) {
                PutPair(r1, c1, r2, c2);
                L.RectPairs.Add((r1, c1, r2, c2));
            }
        }
        return L;
    }

    // =================================================================================================================
    // [P3] Solution construction
    // =================================================================================================================

    private static List<(int a, int b)> DecodeEdges(string hex, int rows, int cols) {
        var edges = new List<(int, int)>();
        int horizontal = rows * (cols - 1);
        int total = horizontal + (rows - 1) * cols;
        for (int i = 0; i < total; i++) {
            int digit = Convert.ToInt32(hex[i / 4].ToString(), 16);
            if (((digit >> (i % 4)) & 1) == 0) continue;
            if (i < horizontal) {
                int r = i / (cols - 1), c = i % (cols - 1);
                edges.Add((r * cols + c, r * cols + c + 1));
            } else {
                int j = i - horizontal;
                int r = j / cols, c = j % cols;
                edges.Add((r * cols + c, (r + 1) * cols + c));
            }
        }
        return edges;
    }

    private static void Attach(int[] nbr, int a, int b) {
        if (nbr[2 * a] < 0) nbr[2 * a] = b;
        else if (nbr[2 * a + 1] < 0) nbr[2 * a + 1] = b;
        else throw new InvalidOperationException("internal error: cell with more than two path edges");
    }
    private static void AddEdge(int[] nbr, int a, int b) {
        Attach(nbr, a, b);
        Attach(nbr, b, a);
    }
    private static void AddLocal(int[] nbr, int wg, List<(int a, int b)> edges, int localCols, Func<int, int, (int, int)> map) {
        foreach (var (a, b) in edges) {
            var pa = map(a / localCols, a % localCols);
            var pb = map(b / localCols, b % localCols);
            AddEdge(nbr, pa.Item1 * wg + pa.Item2, pb.Item1 * wg + pb.Item2);
        }
    }

    // Returns, for every cell, the (up to two) cells its path continues to; -1 marks an unused slot.
    private static int[] FillEdges(Layout L, bool[] rowAssign, int[] choice) {
        int n = L.Rows, m = L.Clauses, k3 = L.Cols, wg = L.Wg, hg = L.Hg;
        int[] nbr = new int[2 * hg * wg];
        Array.Fill(nbr, -1);

        int split2Cols = SplitTemplate(8, 2).Cols;
        int split3Cols = SplitTemplate(24, 3).Cols;
        var split2 = new List<(int a, int b)>[2];
        for (int e = 0; e < 2; e++) split2[e] = DecodeEdges(AdcockSat3NumberlinkData.Split2Fills[e], 5, split2Cols);
        var split3 = new List<(int a, int b)>[3];
        for (int e = 0; e < 3; e++) split3[e] = DecodeEdges(AdcockSat3NumberlinkData.Split3Fills[e], 5, split3Cols);
        var gadgetCache = new Dictionary<string, List<(int a, int b)>>();

        for (int i = 0; i < n; i++) {
            bool value = rowAssign[i];                                  // true = bottom lane
            int lane = value ? LaneBottom : LaneTop;
            char laneChar = value ? 'B' : 'T';
            for (int j = 0; j < k3; j++) {
                bool present = choice[j / 3] == j % 3;
                string key = KindName(L.Kind[i * k3 + j]) + "|" + laneChar + "|" + (present ? 1 : 0);
                if (!gadgetCache.TryGetValue(key, out var edges)) {
                    edges = DecodeEdges(AdcockSat3NumberlinkData.GadgetFills[key], GR, GC);
                    gadgetCache[key] = edges;
                }
                int r0 = Ht + GR * i, c0 = Lw + GC * j;
                AddLocal(nbr, wg, edges, GC, (r, c) => (r0 + r, c0 + c));
            }
            // Join the lane cells of neighbouring gadgets and of the two splits.
            int laneRow = Ht + GR * i + lane;
            for (int j = 0; j + 1 < k3; j++) {
                AddEdge(nbr, laneRow * wg + (Lw + GC * j + GC - 1), laneRow * wg + (Lw + GC * (j + 1)));
            }
            AddEdge(nbr, laneRow * wg + (Lw - 1), laneRow * wg + Lw);
            AddEdge(nbr, laneRow * wg + (Lw + GC * k3 - 1), laneRow * wg + (Lw + GC * k3));
            int exit = value ? 1 : 0;
            AddLocal(nbr, wg, split2[exit], split2Cols, LeftMap(i));
            AddLocal(nbr, wg, split2[exit], split2Cols, RightMap(i, wg));
        }

        for (int t = 0; t < m; t++) {
            int s = choice[t];
            int col = Lw + GC * (3 * t + s) + ClauseCol;                // clause lane of the chosen slot
            for (int i = 0; i + 1 < n; i++) {
                AddEdge(nbr, (Ht + GR * i + GR - 1) * wg + col, (Ht + GR * (i + 1)) * wg + col);
            }
            AddEdge(nbr, (Ht - 1) * wg + col, Ht * wg + col);
            AddEdge(nbr, (Ht + GR * n - 1) * wg + col, (Ht + GR * n) * wg + col);
            AddLocal(nbr, wg, split3[s], split3Cols, TopMap(t));
            AddLocal(nbr, wg, split3[s], split3Cols, BottomMap(t, hg));
        }

        foreach (var (r1, c1, r2, c2) in L.RectPairs) {
            if (r1 == r2 && c2 == c1 + 2) {
                AddEdge(nbr, r1 * wg + c1, r1 * wg + c1 + 1);
                AddEdge(nbr, r1 * wg + c1 + 1, r1 * wg + c2);
            } else {
                AddEdge(nbr, r1 * wg + c1, r2 * wg + c2);
            }
        }
        return nbr;
    }
}
