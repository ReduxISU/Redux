using API.Interfaces;

namespace API.Problems.NPComplete.NPC_SUBGRAPHISOMORPHISM.Solvers;

/// <summary>
/// Ullmann's algorithm. A table says which nodes of G each node of H could still go to. It starts from the degrees, and
/// after every choice the refinement step crosses out more: h can go to g only if each neighbor of h can still go to
/// some neighbor of g. A node of H with nothing left ends that branch.
/// </summary>
[DefaultFor(typeof(SUBGRAPHISOMORPHISM))]
class SubgraphIsomorphismUllmann : ISolver<SUBGRAPHISOMORPHISM> {

    // --- Fields ---
    public string solverName { get; } = "Ullmann's Algorithm";
    public string solverDefinition { get; } = "Matches the nodes of H to nodes of G one at a time. After each choice it rules out every match that leaves a neighbor with nowhere to go, and goes back as soon as a node of H has no match left.";
    public string source { get; } = "Ullmann, J. R. An Algorithm for Subgraph Isomorphism. Journal of the ACM 23(1), 1976. 31-42.";
    public string sourceLink { get; } = "https://doi.org/10.1145/321921.321925";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Sabal Subedi" };
    public bool timerHasExpired { get; set; }
    public SolverType solverType { get; } = SolverType.Backtracking;
    // At most C(|N|,|M|) * |M|! orderings (times a constant for the partial ones). Refining one makes at most |M| * |N|
    // passes, since each pass but the last crosses out an entry, and a pass costs |M| * |N| + |E| * |F|.
    public MathematicalFunction timeComplexity { get; } = new("C(|N|, |M|) * |M|! * |M| * |N| * (|M| * |N| + |E| * |F|)", ", |N|, |E| = nodes and edges of G, |M|, |F| = nodes and edges of H; worst case, before pruning");

    // --- Methods Including Constructors ---
    public SubgraphIsomorphismUllmann() { }

    // Returns a certificate, or "{}" when G does not contain H.
    public string solve(SUBGRAPHISOMORPHISM problem) {
        int n = problem.nodes.Count;
        int m = problem.patternNodes.Count;
        if (timerHasExpired) return SolveRun.TimedOutAnswer;
        if (m > n) return "{}";

        int[][] neighbors = SUBGRAPHISOMORPHISM.Neighbors(problem.nodes, problem.edges);
        int[][] pattern = SUBGRAPHISOMORPHISM.Neighbors(problem.patternNodes, problem.patternEdges);

        // possible[h, g]: node h of H could still go to node g of G.
        bool[,] possible = new bool[m, n];
        for (int h = 0; h < m; h++) {
            for (int g = 0; g < n; g++) {
                possible[h, g] = pattern[h].Length <= neighbors[g].Length;
            }
        }

        // Every entry crossed out, in order, so that going back can restore them.
        Stack<(int H, int G)> crossedOut = new();
        void CrossOut(int h, int g) {
            if (!possible[h, g]) return;
            possible[h, g] = false;
            crossedOut.Push((h, g));
        }

        // Ullmann's refinement. False when some node of H has no match left (or the time is up).
        bool Refine() {
            bool changed;
            do {
                changed = false;
                for (int h = 0; h < m; h++) {
                    if (timerHasExpired) return false;
                    bool any = false;
                    for (int g = 0; g < n; g++) {
                        if (!possible[h, g]) continue;
                        if (pattern[h].All(x => neighbors[g].Any(y => possible[x, y]))) {
                            any = true;
                        } else {
                            CrossOut(h, g);
                            changed = true;
                        }
                    }
                    if (!any) return false;
                }
            } while (changed);
            return true;
        }

        int[] mapping = new int[m]; // node of H -> node of G, or -1 while it has none
        Array.Fill(mapping, -1);
        int[] mark = new int[m];    // how much was crossed out before node h was matched
        int depth = Refine() ? 0 : -1;
        while (depth >= 0) {
            if (timerHasExpired) return SolveRun.TimedOutAnswer;
            // Every row has one match, the matches differ, and refinement kept them, so every edge of H is in G.
            if (depth == m) return problem.Certificate(mapping);

            if (mapping[depth] < 0) {
                mark[depth] = crossedOut.Count;
            } else {
                while (crossedOut.Count > mark[depth]) {
                    var (h, g) = crossedOut.Pop();
                    possible[h, g] = true;
                }
            }

            int next = mapping[depth] + 1;
            while (next < n && !possible[depth, next]) next++;
            if (next == n) {
                mapping[depth--] = -1;
                continue;
            }

            mapping[depth] = next;
            for (int g = 0; g < n; g++) {
                if (g != next) CrossOut(depth, g);
            }
            for (int h = 0; h < m; h++) {
                if (h != depth) CrossOut(h, next);
            }
            if (Refine()) depth++;
        }
        return timerHasExpired ? SolveRun.TimedOutAnswer : "{}";
    }
}
