using API.Interfaces;
using API.Problems.NPHard.NPH_MINIMUMSETCOVER.Verifiers;

namespace API.Problems.NPHard.NPH_MINIMUMSETCOVER.Solvers;

[DefaultFor(typeof(MINIMUMSETCOVER))]
class MinimumSetCoverBruteForce : ISolver<MINIMUMSETCOVER> {
    // --- Fields ---
    public string solverName { get; } = "Minimum Set Cover Brute Force";
    public string solverDefinition { get; } = "Tries every collection of sets from S, smallest collections first, and returns the first one that covers U. Every smaller collection was tried before it, so it is a minimum set cover.";
    public string source { get; } = "Exhaustive search.";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Michael Trosper" };
    public bool timerHasExpired { get; set; }
    public SolverType solverType { get; } = SolverType.BruteForce;
    public SolverComplexityBucket complexityBucket { get; } = SolverComplexityBucket.Exponential;
    public MathematicalFunction timeComplexity { get; } = new("2^|S| * |S| * |U|", ", |S| = number of sets, |U| = number of elements");

    // --- Methods Including Constructors ---
    public MinimumSetCoverBruteForce() { }

    public string solve(MINIMUMSETCOVER problem) {
        for (int size = 0; size <= problem.subsets.Count; size++) {
            foreach (int[] candidate in Candidates(problem.subsets.Count, size)) {
                if (timerHasExpired) return SolveRun.TimedOutAnswer;
                var chosen = candidate.Select(i => problem.subsets[i]).ToList();
                if (MinimumSetCoverVerifier.Covers(problem, chosen))
                    return "{" + string.Join(",", chosen.Select(set => "{" + string.Join(",", set) + "}")) + "}";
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
