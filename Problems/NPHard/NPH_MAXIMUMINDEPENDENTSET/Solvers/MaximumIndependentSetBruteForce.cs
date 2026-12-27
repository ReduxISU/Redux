using API.Interfaces;
using API.Problems.NPHard.NPH_MAXIMUMINDEPENDENTSET.Verifiers;

namespace API.Problems.NPHard.NPH_MAXIMUMINDEPENDENTSET.Solvers;

[DefaultFor(typeof(MAXIMUMINDEPENDENTSET))]
class MaximumIndependentSetBruteForce : ISolver<MAXIMUMINDEPENDENTSET> {
    // --- Fields ---
    public string solverName { get; } = "Maximum Independent Set Brute Force";
    public string solverDefinition { get; } = "Tries every set of nodes, largest sets first, and returns the first one in which no two nodes are joined. Every larger set was tried before it, so it is a maximum independent set.";
    public string source { get; } = "Exhaustive search.";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Michael Trosper" };
    public bool timerHasExpired { get; set; }
    public SolverType solverType { get; } = SolverType.BruteForce;
    public SolverComplexityBucket complexityBucket { get; } = SolverComplexityBucket.Exponential;
    public MathematicalFunction timeComplexity { get; } = new("2^|N| * (|N| + |E|)", ", |N| = number of nodes, |E| = number of edges");

    // --- Methods Including Constructors ---
    public MaximumIndependentSetBruteForce() { }

    public string solve(MAXIMUMINDEPENDENTSET problem) {
        for (int size = problem.nodes.Count; size >= 0; size--) {
            foreach (int[] candidate in Candidates(problem.nodes.Count, size)) {
                if (timerHasExpired) return SolveRun.TimedOutAnswer;
                var chosen = candidate.Select(i => problem.nodes[i]).ToList();
                if (MaximumIndependentSetVerifier.IsIndependent(problem, chosen))
                    return "{" + string.Join(",", chosen) + "}";
            }
        }
        return "{}";
    }

    // Every way to pick `size` of the positions 0..count-1, in order.
    private static IEnumerable<int[]> Candidates(int count, int size, int from = 0) {
        if (size == 0) {
            yield return [];
            yield break;
        }
        for (int first = from; first <= count - size; first++)
            foreach (int[] rest in Candidates(count, size - 1, first + 1))
                yield return [first, .. rest];
    }
}
