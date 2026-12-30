using System.Numerics;
using API.Interfaces;
using API.Interfaces.Steps;

namespace API.Problems.NPHard.NPH_WEIGHTEDMINIMUMSETCOVER.Solvers;

internal sealed class WeightedMinimumSetCoverGreedySolver : ISolver<WEIGHTEDMINIMUMSETCOVER, ChosenSets>, IIncrementalSolver {
    public string solverName { get; } = "Weighted Minimum Set Cover Greedy Approximation";
    public string solverDefinition { get; } = "Repeatedly chooses the subset with minimum weight per newly covered element, ignoring subsets with no gain. Ratios are compared exactly; input-order ties are deterministic. Zero-weight subsets with positive gain come first. For every feasible instance, ALG <= H(d) * OPT, where d is the maximum subset size and H(d) is the d-th harmonic number (H(0)=0 for the empty universe). Completed answers are feasible but not necessarily optimal. No subset-count limit. {} denotes infeasibility.";
    public string source { get; } = "Chvatal, V. (1979). A Greedy Heuristic for the Set-Covering Problem. Mathematics of Operations Research 4(3), 233-235.";
    public string sourceLink { get; } = "https://doi.org/10.1287/moor.4.3.233";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Corbin Hay" };
    public SolverType solverType { get; } = SolverType.Greedy | SolverType.Approximation;
    public MathematicalFunction timeComplexity { get; } = new("1 + |S| * (1 + |U|)^2 + |S| * log(1 + |S|)", ", each choice covers a new element; scans all subset memberships per choice, plus certificate sorting; exact BigInteger products of fixed-width inputs");
    public MathematicalFunction spaceComplexity { get; } = new("1 + |S| + |U|", ", coverage and selection, excluding input and optional recorded frames");
    private volatile bool _timerHasExpired;
    public bool timerHasExpired { get => _timerHasExpired; set => _timerHasExpired = value; }

    public string Solve(WEIGHTEDMINIMUMSETCOVER problem, StepRecorder<ChosenSets> rec) {
        if (timerHasExpired) return SolveRun.TimedOutAnswer;
        var covered = new bool[problem.universe.Count];
        int remaining = covered.Length;
        var selected = new List<int>();
        while (remaining > 0) {
            if (timerHasExpired) return SolveRun.TimedOutAnswer;
            int best = -1, bestGain = 0;
            for (int i = 0; i < problem.subsets.Count; i++) {
                if (timerHasExpired) return SolveRun.TimedOutAnswer;
                int gain = 0;
                foreach (int element in problem.Elements(i)) {
                    if (timerHasExpired) return SolveRun.TimedOutAnswer;
                    if (!covered[element]) gain++;
                }
                if (gain == 0) continue;
                // Widen before multiplying: Int64 weights times gains may overflow.
                if (best < 0 || (BigInteger)problem.subsets[i].Weight * bestGain
                    < (BigInteger)problem.subsets[best].Weight * gain) {
                    best = i;
                    bestGain = gain;
                }
            }
            if (best < 0) {
                rec.Done(new ChosenSets([]), false, "The available subsets cannot cover the universe.");
                return timerHasExpired ? SolveRun.TimedOutAnswer : WEIGHTEDMINIMUMSETCOVER.InfeasibleAnswer;
            }
            selected.Add(best);
            foreach (int element in problem.Elements(best)) {
                if (timerHasExpired) return SolveRun.TimedOutAnswer;
                if (!covered[element]) { covered[element] = true; remaining--; }
            }
            rec.Accept(() => new ChosenSets(selected.Select(i => problem.subsets[i].Identifier)),
                () => $"Choose {problem.subsets[best].Identifier} for {bestGain} newly covered elements.", problem.subsets[best].Identifier);
        }
        // Charge each newly covered element the chosen cost/gain. For any optimal
        // set of size k, its successive charges sum to at most H(k) times its cost:
        // when r of its elements remain, greedy's ratio is at most cost/r. Summing
        // over the optimal cover yields ALG <= H(d)*OPT, including zero costs.
        if (timerHasExpired) return SolveRun.TimedOutAnswer;
        string answer = problem.FormatCertificate(selected);
        rec.Done(new ChosenSets(selected.Select(i => problem.subsets[i].Identifier)), true, "The greedy cover is complete; optimality is not claimed.");
        return timerHasExpired ? SolveRun.TimedOutAnswer : answer;
    }
}
