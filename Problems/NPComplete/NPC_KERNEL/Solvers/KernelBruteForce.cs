using System.Numerics;
using API.Interfaces;
using API.Interfaces.Steps;
using API.Problems.NPComplete.NPC_KERNEL.Visualizations;

namespace API.Problems.NPComplete.NPC_KERNEL.Solvers;

// The steps Kernel Brute Force records: one per set of vertices it tries, a Reject naming the arrow inside the set or the
// vertex with no arrow into it, or the Accept that ends the search; then the Done. The recorder's cap hides the rest of a
// long run.
class KernelBruteForce : ISolver<KERNEL, NodeSet> {

    // --- Fields ---
    public string solverName { get; } = "Kernel Brute Force";
    public string solverDefinition { get; } = "This is a brute force solver for the NP-Complete Kernel problem";
    public string source { get; } = "V. Chvatal, On the computational complexity of finding a kernel, Report CRM-300, Universite de Montreal, 1973; author's online account. Subset enumeration is an original implementation of the definition, not an algorithm attributed to the report.";
    public string sourceLink { get; } = "https://users.encs.concordia.ca/~chvatal/kernel.html";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Bektur Akkabakov", "Prashant Pant" };
    // Declared, not derived: read the algorithm below and decide; don't guess from the
    // solver's name. Getting these wrong is a public correctness claim the API serves to callers.
    // TODO: replace Unclassified. A test in redux-tests/Metadata fails until you do, on purpose. See Interfaces/SolverType.cs for what each value means.
    public SolverType solverType { get; } = SolverType.BruteForce;
    // TODO: replace Unclassified. A test in redux-tests/Metadata fails until you do, on purpose. See Interfaces/SolverComplexityBucket.cs for what each value means.
    public SolverComplexityBucket complexityBucket { get; } = SolverComplexityBucket.Exponential;
    // TODO: replace "" with a confidently-known Big-O string such as "O(n log n)", never a guess. A test in redux-tests/Metadata fails until you do, on purpose.
    public MathematicalFunction timeComplexity { get; } = new("2^|N|*(|N|+|E|)", ", |N| = number of vertices, |E| = number of edges");
    private volatile bool expired;
    public bool timerHasExpired { get => expired; set => expired = value; }


    // --- Methods Including Constructors ---
    public KernelBruteForce() { }

    // How the steps show a candidate: the vertices it chooses, every one of them in focus.
    private static RunSteps<HashSet<int>, NodeSet> NewSteps(StepRecorder<NodeSet> rec) => new(rec,
        partial: kernel => new NodeSet(kernel.Select(KernelVisualization.Name)),
        focus: kernel => kernel.Select(KernelVisualization.Name).ToArray());

    private static string Show(HashSet<int> kernel) => Words.Braces(kernel.OrderBy(v => v).Select(KernelVisualization.Name));

    public string solve(KERNEL problem) => Solve(problem, StepRecorder<NodeSet>.Off);

    public string Solve(KERNEL problem, StepRecorder<NodeSet> rec) {
        var steps = NewSteps(rec);

        int[] vertices = problem.vertices.ToArray();
        int n = vertices.Length;

        // 2^n subsets; past 62 vertices that is more than a long can count, so count up to long.MaxValue
        // (what the old (long)Math.Pow(2, n) cast saturated to) and let the time limit stop the run (#1121).
        long nSubsets = n >= 63 ? long.MaxValue : 1L << n;

        // Enumerate all 2^n subsets
        for (long candidate = 0; candidate < nSubsets; candidate++) {
            if (timerHasExpired) return SolveRun.TimedOutAnswer;

            bool valid = true;
            HashSet<int> kernel = new HashSet<int>();
            HashSet<int> absorbed = new HashSet<int>();

            // Construct the candidate kernel
            long mask = candidate;
            while (mask != 0) {
                if (timerHasExpired) return SolveRun.TimedOutAnswer;
                int i = BitOperations.TrailingZeroCount((ulong)mask);
                kernel.Add(vertices[i]);
                // Remove the lowest set bit
                mask &= mask - 1;
            }

            // Check independence and track absorption
            foreach (var (u, v) in problem.edges) {
                if (timerHasExpired) return SolveRun.TimedOutAnswer;
                bool uInKernel = kernel.Contains(u);
                bool vInKernel = kernel.Contains(v);

                // Independence: no edge between vertices in S
                if (uInKernel && vInKernel) {
                    valid = false;
                    steps.Reject(kernel, $"Try {Show(kernel)}: {KernelVisualization.Conflict(u, v)}.");
                    break;
                }

                // Absorption: an outside vertex points to S
                if (!uInKernel && vInKernel)
                    absorbed.Add(u);
            }

            if (!valid)
                continue;

            // Every vertex outside S must be absorbed
            foreach (int u in vertices) {
                if (timerHasExpired) return SolveRun.TimedOutAnswer;
                if (!kernel.Contains(u) && !absorbed.Contains(u)) {
                    valid = false;
                    steps.Reject(kernel, $"Try {Show(kernel)}: {u} is outside the set and has no arrow into it.");
                    break;
                }
            }

            if (valid) {
                steps.Accept(kernel, $"Try {Show(kernel)}. No arrow joins two chosen vertices, and every other vertex has an arrow into the set.");
                steps.Done(new NodeSet(kernel.Select(KernelVisualization.Name)), true, $"{Show(kernel)} is a kernel. Found after {Tries(candidate + 1)}.");
                return "{" + string.Join(", ", kernel.OrderBy(v => v)) + "}";
            }
        }

        steps.Done(new NodeSet([]), false, $"Checked every set of vertices ({Tries(nSubsets)}). None is a kernel.");
        return "{}";
    }

    private static string Tries(long n) => $"{Words.Number(n)} {(n == 1 ? "try" : "tries")}";
}
