using API.Interfaces;
using API.Interfaces.Graphs.GraphParser;
using API.Interfaces.Graphs;
using System.Numerics;

namespace API.Problems.NPComplete.NPC_SETCOVER.Solvers;

class SetCoverBruteForce : ISolver<SETCOVER> {

    // --- Fields ---
    public string solverName { get; } = "Set Cover Brute Force";
    public string solverDefinition { get; } = "This is a brute force solver for the NP-Complete Set Cover problem";
    public string source { get; } = "";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Andrija Sevaljevic" };
    public bool timerHasExpired { get; set; }
    // Declared, not derived. Unpruned exhaustive enumeration.
    public SolverType solverType { get; } = SolverType.BruteForce;
    public SolverComplexityBucket complexityBucket { get; } = SolverComplexityBucket.Exponential;
    // Declared, not derived. Outer loop runs K times; for j = 0..K-1 the inner loop runs
    // C(m, j) times (m = |subsets|), so total iterations are bounded by sum_{j=0}^{K-1} C(m,j)
    // <= 2^m. Each iteration's verify() call additionally costs O(u^2) (List.Contains/Remove
    // scans over the universal set, u = |universal|).
    // The sum is at most K times its largest term, and C(m, j) is largest at j = m/2, so it is bounded by
    // K * C(m, min(K, m/2)) as well as by 2^m: C(|S|, K) alone shrank once K passed m/2 (#1030 review).
    public MathematicalFunction timeComplexity { get; } = new("min(2^|S|, K * C(|S|, min(K, |S|/2))) * K * |U|^2", ", |S| = number of subsets, |U| = size of the universe, K = cover size; it tries the covers of 1 to K subsets");

    // --- Methods Including Constructors ---
    public SetCoverBruteForce() {

    }
    private BigInteger factorial(BigInteger x) {
        BigInteger y = 1;
        for (BigInteger i = 1; i <= x; i++) {
            y *= i;
        }
        return y;
    }
    private string indexListToCertificate(List<int> indecies, List<List<string>> subsets) {

        string certificate = "{";
        foreach (int i in indecies) {
            foreach (var j in subsets[i]) {
                certificate += j + ",";
            }
            certificate = certificate.TrimEnd(',') + "},{";
        }
        certificate = certificate.TrimEnd('{');
        certificate = certificate.TrimEnd(',');

        return "{" + certificate + "}";
    }
    private List<int> nextComb(List<int> combination, int size) {
        for (int i = combination.Count - 1; i >= 0; i--) {
            if (combination[i] + 1 <= (i + size - combination.Count)) {
                combination[i] += 1;
                for (int j = i + 1; j < combination.Count; j++) {
                    combination[j] = combination[j - 1] + 1;
                }
                return combination;
            }
        }
        return combination;
    }
    public string solve(SETCOVER setCover) {
        // Every combination of 1, 2, ..., K sets (never more sets than S has), smallest first (#772).
        int m = setCover.subsets.Count;
        int maxSize = Math.Min(setCover.K, m);
        for (int size = 1; size <= maxSize; size++) {
            List<int> combination = new List<int>();
            for (int i = 0; i < size; i++) {
                combination.Add(i);
            }
            BigInteger reps = factorial(m) / (factorial(size) * factorial(m - size));
            for (BigInteger i = 0; i < reps; i++) {
                if (timerHasExpired) return SolveRun.TimedOutAnswer; // #935: stop at the time limit
                string certificate = indexListToCertificate(combination, setCover.subsets);
                if (setCover.defaultVerifier.verify(setCover, certificate)) {
                    return certificate;
                }
                combination = nextComb(combination, setCover.subsets.Count);

            }
        }
        return "{}";
    }

}
