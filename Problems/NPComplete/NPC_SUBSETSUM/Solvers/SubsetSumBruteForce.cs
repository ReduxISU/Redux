using API.Interfaces;
using SPADE;

namespace API.Problems.NPComplete.NPC_SUBSETSUM.Solvers;

class SubsetSumBruteForce : ISolver<SUBSETSUM> {

    // --- Fields ---
    public string solverName { get; } = "Subset Sum Brute Force";
    public string solverDefinition { get; } = "This is a brute force solver for Subset Sum";
    public string source { get; } = "";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Caleb Eardley", "Garret Stouffer" };
    public bool timerHasExpired { get; set; }
    // Declared, not derived. Unpruned exhaustive enumeration.
    public SolverType solverType { get; } = SolverType.BruteForce;
    public SolverComplexityBucket complexityBucket { get; } = SolverComplexityBucket.Exponential;
    // Declared, not derived. Enumerates all 2^n subset bitmasks; each candidate does O(n)
    // certificate building and an O(n) dictionary-based verify() -- no per-candidate factor
    // beyond linear.
    public MathematicalFunction timeComplexity { get; } = new("|S| * 2^|S|", ", |S| = number of integers");

    // --- Methods Including Constructors ---
    public SubsetSumBruteForce() {

    }

    private const int MaxItems = 62;

    // Written out by position, not added to a SPADE set, so a number S has twice can be picked twice (#628): {7,7}.
    private static string SubsetToCertificate(long mask, List<string> S) {
        List<string> picked = new List<string>();
        for (int i = 0; i < S.Count; i++) {
            if ((mask & (1L << i)) != 0)
                picked.Add(S[i]);
        }
        return "{" + string.Join(",", picked) + "}";
    }

    public string solve(SUBSETSUM subsetSum) {
        int n = subsetSum.S.Count;
        // A long bit mask holds at most 62 items (1L << 63 is negative); an int mask stopped at 30 (#1028).
        if (n > MaxItems) throw new ExactSearchLimitExceededException(subsetSum.problemName, n, MaxItems);

        // Enumerate every subset by its bitmask so that all 2^n subsets -- including
        // the singleton {S[0]} -- are tested exactly once. Mask 0 (the empty subset)
        // is skipped: with positive integers and T > 0 it is never a witness, and
        // "{}" doubles as the no-solution sentinel.
        for (long mask = 1; mask < (1L << n); mask++) {
            if (timerHasExpired) return SolveRun.TimedOutAnswer;

            string certificate = SubsetToCertificate(mask, subsetSum.S);
            if (subsetSum.defaultVerifier.verify(subsetSum, certificate)) {
                return certificate;
            }
        }
        return "{}";
    }
}
