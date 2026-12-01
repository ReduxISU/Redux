using API.Interfaces;
using API.Interfaces.Graphs.GraphParser;
using API.Interfaces.Graphs;

namespace API.Problems.NPComplete.NPC_STEINERTREE.Solvers;

class SteinerTreeBruteForce : ISolver<STEINERTREE> {

    // --- Fields ---
    public string solverName { get; } = "Steiner Tree Brute Force";
    public string solverDefinition { get; } = "This is a brute force solver for the NP-Complete Steiner Tree problem";
    public string source { get; } = "";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Andrija Sevaljevic" };
    public bool timerHasExpired { get; set; }
    // Declared, not derived. Unpruned exhaustive enumeration.
    public SolverType solverType { get; } = SolverType.BruteForce;
    public SolverComplexityBucket complexityBucket { get; } = SolverComplexityBucket.Exponential;
    // The outer loop sums C(m, i+1) (m = |edges|) over i from |terminals|-1 to K -- a partial sum of
    // binomial coefficients of m, which is bounded above by the sum of ALL of them, 2^m, regardless of
    // where K falls (and reaches that order whenever K is near m/2). So this enumerates edge subsets,
    // not node subsets or permutations. Each candidate costs O(i) to build (indexListToCertificate) and
    // SteinerTreeVerifier's IsConnected/terminal-coverage check costs O(i*t) (t = |terminals|, from the
    // per-edge-endpoint List.Contains/Remove scans against the terminals list), i <= m.
    // Written with the K bound, so the Big-O precheck (#843) does not refuse a small K for what a large K costs.
    public MathematicalFunction timeComplexity { get; } = new("min(2^|E|, (|E|+1)^(K+1)) * (|E| + 1) * |R|", ", |E| = number of edges, |R| = number of terminals, K = edge bound");

    // --- Methods Including Constructors ---
    public SteinerTreeBruteForce() {

    }

    // Moves `combination` to the next set of its size drawn from 0..size-1, in order, and says whether there was one.
    // Stepping until there is none needs no count of the sets: that count overflowed a long on large instances (#1024).
    private static bool NextCombination(List<int> combination, int size) {
        for (int i = combination.Count - 1; i >= 0; i--) {
            if (combination[i] + 1 <= (i + size - combination.Count)) {
                combination[i] += 1;
                for (int j = i + 1; j < combination.Count; j++) {
                    combination[j] = combination[j - 1] + 1;
                }
                return true;
            }
        }
        return false;
    }

    private string indexListToCertificate(List<int> binary, List<KeyValuePair<string, string>> edges) {
        string certificate = "";
        foreach (int i in binary) {
            certificate += "{" + edges[i].Key + ',' + edges[i].Value + "},";
        }
        return "{" + certificate.TrimEnd(',') + "}";
    }

    public string solve(STEINERTREE steiner) {

        for (int i = steiner.terminals.Count - 1; i <= steiner.K; i++) {
            List<int> combination = new List<int>();
            for (int j = 0; j < i; j++) {
                combination.Add(j);
            }

            // Each candidate has i edges, so there are C(|E|, i) of them (this once counted the sets of i + 1).
            if (i > steiner.edges.Count) break; // no tree has more edges than the graph
            do {
                if (timerHasExpired) return SolveRun.TimedOutAnswer; // #935: stop at the time limit
                string certificate = indexListToCertificate(combination, steiner.edges);
                if (steiner.defaultVerifier.verify(steiner, certificate)) {
                    return certificate;
                }
            } while (NextCombination(combination, steiner.edges.Count));

        }
        return "{}";
    }

}
