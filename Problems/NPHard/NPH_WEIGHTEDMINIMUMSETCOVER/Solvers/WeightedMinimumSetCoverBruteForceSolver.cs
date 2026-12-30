using API.Interfaces;

namespace API.Problems.NPHard.NPH_WEIGHTEDMINIMUMSETCOVER.Solvers;

[DefaultFor(typeof(WEIGHTEDMINIMUMSETCOVER))]
[ExactSearchLimit("at most 20 subsets")]
internal sealed class WeightedMinimumSetCoverBruteForceSolver : ISolver<WEIGHTEDMINIMUMSETCOVER> {
    public string solverName { get; } = "Weighted Minimum Set Cover Exact Brute Force";
    public string solverDefinition { get; } = "Enumerates all 2^m subcollections, including empty, and returns a minimum-weight cover only after complete enumeration. Supports at most 20 subsets. Equal-value ties retain the first ascending bit mask. {} denotes infeasibility, distinct from the empty cover ({},0). An interrupted search returns no incumbent certificate.";
    public string source { get; } = "Exhaustive subset enumeration for weighted set cover.";
    public string sourceLink { get; } = "https://en.wikipedia.org/wiki/Set_cover_problem";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Corbin Hay" };
    public SolverType solverType { get; } = SolverType.BruteForce;
    public MathematicalFunction timeComplexity { get; } = new("(1 + |S| * (1 + |U|)) * 2^|S|", ", |S| = number of identified subsets, |U| = universe size; expected hash-set operations");
    public MathematicalFunction spaceComplexity { get; } = new("1 + |S| + |U|", ", selections and coverage bookkeeping, excluding input");
    private volatile bool _timerHasExpired;
    public bool timerHasExpired { get => _timerHasExpired; set => _timerHasExpired = value; }
    internal const int MaxSubsets = 20;
    internal long CombinationsEvaluated { get; private set; }

    public string solve(WEIGHTEDMINIMUMSETCOVER problem) {
        CombinationsEvaluated = 0;
        if (problem.subsets.Count > MaxSubsets)
            throw new ExactSearchLimitExceededException(problem.problemName, problem.subsets.Count, MaxSubsets);
        if (timerHasExpired) return SolveRun.TimedOutAnswer;
        List<int>? best = null;
        long bestValue = 0;
        var selected = new List<int>();
        // The size guard makes this shift safe, including the empty subcollection.
        for (int mask = 0; mask < (1 << problem.subsets.Count); mask++) {
            if (timerHasExpired) return SolveRun.TimedOutAnswer;
            selected.Clear();
            for (int i = 0; i < problem.subsets.Count; i++) {
                if (timerHasExpired) return SolveRun.TimedOutAnswer;
                if ((mask & (1 << i)) != 0) selected.Add(i);
            }
            CombinationsEvaluated++;
            if (!problem.IsCover(selected)) continue;
            long value = problem.Value(selected);
            if (best is null || value < bestValue) {
                best = new(selected);
                bestValue = value;
            }
        }
        string answer = best is null ? WEIGHTEDMINIMUMSETCOVER.InfeasibleAnswer : problem.FormatCertificate(best);
        return timerHasExpired ? SolveRun.TimedOutAnswer : answer;
    }
}
