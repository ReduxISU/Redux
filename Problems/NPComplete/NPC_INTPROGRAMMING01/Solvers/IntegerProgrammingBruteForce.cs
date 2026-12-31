using API.Interfaces;

namespace API.Problems.NPComplete.NPC_INTPROGRAMMING01.Solvers;

class IntegerProgrammingBruteForce : ISolver<INTPROGRAMMING01> {

    // --- Fields ---
    public string solverName { get; } = "0-1 ILP Brute Force";
    public string solverDefinition { get; } = "Tests every binary assignment for 0-1 Integer Linear Programming and returns the first one that satisfies all constraints.";
    public string source { get; } = "";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Caleb Eardley" };
    public bool timerHasExpired { get; set; }
    // Declared, not derived. Unpruned exhaustive enumeration.
    public SolverType solverType { get; } = SolverType.BruteForce;
    public SolverComplexityBucket complexityBucket { get; } = SolverComplexityBucket.Exponential;
    // Declared, not derived. Enumerates all 2^n 0/1 assignments (n = number of variables,
    // i.e. columns of C); each is verified via a full C*x matrix-vector product, O(m*n).
    public MathematicalFunction timeComplexity { get; } = new("2^n * m * n", ", n = number of variables (coefficients in a row), m = number of constraints (rows)");

    // --- Methods Including Constructors ---
    public IntegerProgrammingBruteForce() {

    }
    private string BinaryToCertificate(List<int> binary) {
        string certificate = "";
        for (int i = 0; i < binary.Count; i++) {
            certificate += binary[i] + " ";

        }
        return "(" + certificate.TrimEnd() + ")";

    }
    private void nextBinary(List<int> binary) {
        for (int i = 0; i < binary.Count; i++) {
            if (binary[i] == 0) {
                binary[i] += 1;
                return;
            } else if (binary[i] == 1) {
                binary[i] = 0;
            }
        }
    }

    public string solve(INTPROGRAMMING01 intPrograming) {
        List<int> binary = new List<int>();
        for (int i = 0; i < intPrograming.C[0].Count; i++) {
            binary.Add(0);
        }
        for (int i = 0; i < Math.Pow(2, binary.Count); i++) {
            if (timerHasExpired) return SolveRun.TimedOutAnswer; // #935: stop at the time limit
            string certificate = BinaryToCertificate(binary);
            if (intPrograming.defaultVerifier.verify(intPrograming, certificate)) {
                return certificate;
            }
            nextBinary(binary);

        }
        // No assignment works: "{}", the empty set every solver answers when there is no answer (#797).
        return "{}";
    }
}
