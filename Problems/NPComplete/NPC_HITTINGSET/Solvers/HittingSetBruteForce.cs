using API.Interfaces;
using API.Interfaces.Graphs;
using API.Interfaces.Steps;
using API.Problems.NPComplete.NPC_HITTINGSET;
using API.Problems.NPComplete.NPC_HITTINGSET.Visualizations;
using SPADE;

namespace API.Problems.NPComplete.NPC_HITTINGSET.Solvers;

// The steps Exact Hitting Set Brute Force records: one per subset of U, in the order it tries them (counting in binary
// from the empty set, the first element the lowest bit). A subset is a Reject naming the sets it misses or hits more than
// once, or the Accept that ends the search; then the Done. The recorder's cap hides the rest of a long run.
class HittingSetBruteForce : ISolver<HITTINGSET, NodeSet> {

    // --- Fields ---
    public string solverName { get; } = "Exact Hitting Set Brute Force";
    public string solverDefinition { get; } = "This is a brute force solver for Exact Hitting Set. It tests every subset of U and returns the first one that intersects every subset in S in exactly one element.";
    public string source { get; } = "";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Russell Phillips" };
    public bool timerHasExpired { get; set; }
    // Declared, not derived. Unpruned exhaustive enumeration.
    public SolverType solverType { get; } = SolverType.BruteForce;
    public SolverComplexityBucket complexityBucket { get; } = SolverComplexityBucket.Exponential;
    // Declared, not derived. possibleSolutions enumerates all 2^n subsets of the universal
    // set (n = |universalSet|; there is no K to bound this one, unlike the other set-cover-
    // family brute forces in this batch). Each candidate costs O(s*n) to verify
    // (HittingSetVerifier intersects the candidate against every one of the s subsets).
    public MathematicalFunction timeComplexity { get; } = new("2^|U| * |S| * |U|", ", |U| = size of the universe, |S| = number of subsets");

    // --- Methods Including Constructors ---
    public HittingSetBruteForce() {

    }

    private const int MaxItems = 62;

    // Every 0/1 choice of len items, item b taken when bit b of i is set. A long mask holds at most 62 items
    // (1L << 63 is negative); the int mask this replaced went wrong past 30 (#1028).
    public IEnumerable<List<int>> possibleSolutions(int len, string problemName) {
        if (len > MaxItems) throw new ExactSearchLimitExceededException(problemName, len, MaxItems);
        for (long i = 0; i < (1L << len); i++) {
            List<int> solution = new List<int>(len);
            for (int b = 0; b < len; b++)
                solution.Add((int)((i >> b) & 1));
            yield return solution;
        }
    }

    // How the steps show a candidate: its bits, one per element of U (1: picked).
    private static RunSteps<List<int>, NodeSet> NewSteps(StepRecorder<NodeSet> rec, List<UtilCollection> items) => new(rec,
        // What every picture shows: the picked elements, every one of them in focus.
        partial: bits => new NodeSet(Picked(bits, items)),
        focus: bits => Picked(bits, items).Select(SetPieces.ElementId).ToArray());

    // The elements of U a candidate's bits pick, in U's order.
    private static IEnumerable<string> Picked(List<int> bits, List<UtilCollection> items) =>
        Enumerable.Range(0, items.Count).Where(i => bits[i] == 1).Select(i => items[i].ToString());

    public string solve(HITTINGSET hittingSet) => Solve(hittingSet, StepRecorder<NodeSet>.Off);

    // Tries every subset of U until one hits every set of S exactly once.
    public string Solve(HITTINGSET hittingSet, StepRecorder<NodeSet> rec) {
        List<UtilCollection> items = hittingSet.universalSet.ToList();
        var steps = NewSteps(rec, items);
        // The verifier only says no, so the sets a subset misses or hits twice are worked out for the steps alone.
        BipartiteSpec? spec = rec.Enabled ? HittingSetDefaultVisualization.Spec(hittingSet) : null;
        int tried = 0;
        foreach (List<int> possibleSolution in possibleSolutions(items.Count(), hittingSet.problemName)) {
            if (timerHasExpired) return SolveRun.TimedOutAnswer; // #935: stop at the time limit
            UtilCollection certificate = new UtilCollection("{}");
            for (int i = 0; i < items.Count; i++) {
                if (possibleSolution[i] == 1) certificate.Add(items[i]);
            }
            string strCertificate = certificate.ToString();
            tried++;
            if (hittingSet.defaultVerifier.verify(hittingSet, strCertificate)) {
                string[] found = Picked(possibleSolution, items).ToArray();
                steps.Accept(possibleSolution, $"Try {Words.Braces(found)}. It hits every set exactly once.");
                steps.Done(new NodeSet(found), true, $"{Words.Braces(found)} hits every set exactly once, found after {Words.Count(tried, "try", "tries")}.");
                return strCertificate;
            }
            // The verifier only says no, so the step names what fails the subset: the sets it misses or hits twice.
            steps.Reject(possibleSolution,
                $"Try {Words.Braces(Picked(possibleSolution, items))}: {BipartiteFrames.WhyRejected(spec!, Picked(possibleSolution, items).Select(SetPieces.ElementId))}.");
        }

        // No hitting set exists. "{}", as the other set solvers answer; the verifier rejects it whenever S is not empty.
        steps.Done(new NodeSet([]), false, $"Checked all {tried} subsets of U. None hits every set exactly once.");
        return "{}";

    }

    /// <summary>
    /// Given Independent Set instance in string format and solution string, outputs a solution dictionary with 
    /// true values mapped to nodes that are in the solution set else false. 
    /// </summary>
    /// <param name="problemInstance"></param>
    /// <param name="solutionString"></param>
    /// <returns></returns>
    public Dictionary<string, bool> getSolutionDict(string problemInstance, string solutionString) {
        throw new NotImplementedException();
    }
}
