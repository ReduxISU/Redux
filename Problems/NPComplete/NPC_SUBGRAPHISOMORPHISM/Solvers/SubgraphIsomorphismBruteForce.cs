using API.Interfaces;

namespace API.Problems.NPComplete.NPC_SUBGRAPHISOMORPHISM.Solvers;

class SubgraphIsomorphismBruteForce : ISolver<SUBGRAPHISOMORPHISM> {

    // --- Fields ---
    public string solverName { get; } = "Subgraph Isomorphism Brute Force";
    public string solverDefinition { get; } = "Tries every way to match the nodes of H to different nodes of G, and checks the edges of H once all of its nodes are matched.";
    public string source { get; } = "";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Sabal Subedi" };
    public bool timerHasExpired { get; set; }
    public SolverType solverType { get; } = SolverType.BruteForce;
    // C(|N|,|M|) * |M|! ordered choices of |M| nodes of G; each costs a scan of N and a check of every edge of H.
    public MathematicalFunction timeComplexity { get; } = new("C(|N|, |M|) * |M|! * (|N| + |F|)", ", |N| = nodes of G, |M| = nodes of H, |F| = edges of H");

    // --- Methods Including Constructors ---
    public SubgraphIsomorphismBruteForce() { }

    // Returns a certificate, or "{}" when G does not contain H.
    public string solve(SUBGRAPHISOMORPHISM problem) {
        int n = problem.nodes.Count;
        int m = problem.patternNodes.Count;
        if (timerHasExpired) return SolveRun.TimedOutAnswer;
        if (m > n) return "{}";

        var neighbors = SUBGRAPHISOMORPHISM.Neighbors(problem.nodes, problem.edges).Select(list => list.ToHashSet()).ToArray();
        int[][] pattern = SUBGRAPHISOMORPHISM.Neighbors(problem.patternNodes, problem.patternEdges);

        int[] mapping = new int[m]; // node of H -> node of G, or -1 while it has none
        Array.Fill(mapping, -1);
        bool[] used = new bool[n];
        int h = 0;
        while (h >= 0) {
            if (timerHasExpired) return SolveRun.TimedOutAnswer;
            if (h == m) {
                if (Enumerable.Range(0, m).All(i => pattern[i].All(j => neighbors[mapping[i]].Contains(mapping[j])))) {
                    return problem.Certificate(mapping);
                }
                h--;
                continue;
            }
            // Move node h on to the next unused node of G, or go back a node when there is none.
            int g = mapping[h];
            if (g >= 0) used[g] = false;
            do g++; while (g < n && used[g]);
            if (g == n) {
                mapping[h--] = -1;
            } else {
                used[g] = true;
                mapping[h++] = g;
            }
        }
        return "{}";
    }
}
