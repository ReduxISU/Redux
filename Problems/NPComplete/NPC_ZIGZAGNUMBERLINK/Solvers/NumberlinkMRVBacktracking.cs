using API.Interfaces;

namespace API.Problems.NPComplete.NPC_ZIGZAGNUMBERLINK.Solvers;

class NumberlinkMRVBacktracking : ISolver<ZIGZAGNUMBERLINK> {
    public string sourceFile { get; } = SourceFile.Path();
    public string solverName { get; } = "Numberlink Minimum Remaining Values Backtracking";
    public string solverDefinition { get; } = "Depth-first backtracking search that grows one path at a time."
    + " At each node it computes the legal moves for every unfinished color's path head and expands the"
    + " color with the fewest options (minimum remaining values), so forced moves are taken immediately."
    + " At each step it prunes the branch if any color has no legal move or if any empty cell has"
    + " fewer than two neighbors that could connect to it, since such a cell can never be part of a valid"
    + " path. Moves are undone on failure, and the search succeeds when every color is connected and"
    + " the grid is full.";
    public string source { get; } = "Robert M. Haralick and Gordon L. Elliott. 1980. Increasing tree search efficiency for constraint satisfaction problems. Artificial Intelligence 14, 3 (October 1980), 263-313. https://doi.org/10.1016/0004-3702(80)90051-X";
    public string sourceLink { get; } = "https://doi.org/10.1016/0004-3702(80)90051-X";
    public string[] contributors { get; } = {
    "Andrija Sevaljevic"
    };

    public bool timerHasExpired { get; set; }
    public SolverType solverType { get; } = SolverType.Backtracking;
    public SolverComplexityBucket complexityBucket { get; } = SolverComplexityBucket.Exponential;
    // A path end has at most 4 moves and each move fills or finishes a cell; a step looks at every cell and path end.
    public MathematicalFunction timeComplexity { get; } = new("4^(|n| * |m|) * |n| * |m|", ", worst case; |n| = rows, |m| = columns");

    public NumberlinkMRVBacktracking() { }

    // Grid state
    int W, H;
    int[] g = Array.Empty<int>();
    char[] dir = Array.Empty<char>();
    Dictionary<int, int> head = new(), target = new();
    HashSet<int> done = new();

    static readonly (int dx, int dy, char c)[] Moves = { (1, 0, 'R'), (-1, 0, 'L'), (0, 1, 'D'), (0, -1, 'U') };

    public string solve(ZIGZAGNUMBERLINK problem) {
        if (timerHasExpired) return SolveRun.TimedOutAnswer;
        W = problem.spanX;
        H = problem.spanY;
        g = new int[W * H];
        dir = new char[W * H];
        head = new();
        target = new();
        done = new();

        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++) g[y * W + x] = problem.grid[y][x];
        foreach (int c in problem.pairIds) {
            var (ax, ay, bx, by) = problem.endpoints[c];
            head[c] = ay * W + ax;
            target[c] = by * W + bx;
            dir[target[c]] = 'F';
        }

        bool found = Search();
        if (timerHasExpired && !found) return SolveRun.TimedOutAnswer;
        if (!found) return NumberlinkCertificate.NoSolution;

        var rows = Enumerable.Range(0, H).Select(y =>
            string.Join(",", Enumerable.Range(y * W, W).Select(p => $"{g[p]}{dir[p]}")));
        return string.Join(";\n", rows) + ";";
    }

    // One step of the search: the path being grown, the cell its end was at, its legal moves, and how many were tried.
    private sealed class Step {
        public required int Color, From;
        public required List<int> Moves;
        public int Tried;
    }

    // The steps are on an explicit stack, not the call stack: there is one per filled cell, and a grid from the 3SAT
    // reduction has tens of thousands, enough to overflow it.
    bool Search() {
        var steps = new Stack<Step>();
        while (true) {
            if (timerHasExpired) return false;
            if (!HasDeadCell()) {
                var step = NextStep(out bool blocked);
                if (step != null) steps.Push(step);
                else if (!blocked && Array.IndexOf(g, 0) < 0) return true; // every path done and the grid full
            }

            // Take the next untried move, undoing the last one of each step on the way back.
            while (true) {
                if (!steps.TryPeek(out var top)) return false;
                if (top.Tried > 0) Undo(top, top.Moves[top.Tried - 1]);
                if (top.Tried < top.Moves.Count) {
                    Apply(top, top.Moves[top.Tried++]);
                    break;
                }
                steps.Pop();
            }
        }
    }

    // MRV: the unfinished color with the fewest legal moves. Null when every path is done, or (blocked) when one has no move.
    Step? NextStep(out bool blocked) {
        blocked = false;
        Step? best = null;
        foreach (var (c, from) in head) {
            if (done.Contains(c)) continue;
            var moves = LegalMoves(c);
            if (moves.Count == 0) {
                blocked = true;
                return null;
            }
            if (best == null || moves.Count < best.Moves.Count) {
                best = new Step { Color = c, From = from, Moves = moves };
                if (moves.Count == 1) break; // forced move
            }
        }
        return best;
    }

    void Apply(Step step, int to) {
        dir[step.From] = DirChar(step.From, to);
        if (to == target[step.Color]) {
            done.Add(step.Color);
        } else {
            g[to] = step.Color;
            head[step.Color] = to;
        }
    }

    void Undo(Step step, int to) {
        dir[step.From] = '\0';
        if (to == target[step.Color]) {
            done.Remove(step.Color);
        } else {
            g[to] = 0;
            head[step.Color] = step.From;
        }
    }

    List<int> LegalMoves(int c) {
        var res = new List<int>(4);
        int p = head[c], x = p % W, y = p / W;
        foreach (var (dx, dy, _) in Moves) {
            int nx = x + dx, ny = y + dy;
            if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
            int n = ny * W + nx;
            if (g[n] == 0 || n == target[c]) res.Add(n);
        }
        return res;
    }

    // An empty cell needs at least 2 neighbors that could connect to it (empty or open path end)
    bool HasDeadCell() {
        for (int p = 0; p < g.Length; p++) {
            if (g[p] != 0) continue;
            int x = p % W, y = p / W, cnt = 0;
            foreach (var (dx, dy, _) in Moves) {
                int nx = x + dx, ny = y + dy;
                if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                int n = ny * W + nx, k = g[n];
                if (k == 0 || (!done.Contains(k) && (n == head[k] || n == target[k]))) cnt++;
            }
            if (cnt < 2) return true;
        }
        return false;
    }

    char DirChar(int from, int to) {
        int d = to - from;
        // Down and up first: on a grid one cell wide, the next cell is the one below.
        return d == W ? 'D' : d == -W ? 'U' : d == 1 ? 'R' : 'L';
    }
}
