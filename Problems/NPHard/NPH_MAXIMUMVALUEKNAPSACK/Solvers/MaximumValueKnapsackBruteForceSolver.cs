using API.Interfaces;
using API.Interfaces.Steps;
using static API.Problems.NPHard.NPH_MAXIMUMVALUEKNAPSACK.MaximumValueKnapsackSteps;

namespace API.Problems.NPHard.NPH_MAXIMUMVALUEKNAPSACK.Solvers;

[DefaultFor(typeof(MAXIMUMVALUEKNAPSACK))]
[ExactSearchLimit("at most 20 items")] // MaxItems
internal sealed class MaximumValueKnapsackBruteForceSolver : ISolver<MAXIMUMVALUEKNAPSACK, BestSelection> {
    public string solverName { get; } = "Maximum-Value 0-1 Knapsack Exact Brute Force";
    public string solverDefinition { get; } = "Enumerates every item subset, including empty, and returns an optimal feasible selection only when enumeration completes. Supports at most 20 item occurrences. On ties, retains the first subset in ascending bit-mask order; output indices are ascending. An interrupted search returns no incumbent certificate.";
    public string source { get; } = "Exhaustive subset enumeration for 0-1 knapsack.";
    public string sourceLink { get; } = "https://doi.org/10.1007/978-3-540-24777-7";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Corbin Hay" };
    public SolverType solverType { get; } = SolverType.BruteForce;
    public SolverComplexityBucket complexityBucket { get; } = SolverComplexityBucket.Exponential;
    public MathematicalFunction timeComplexity { get; } = new("|i| * 2^|i|", ", |i| = number of items, duplicates counted; exhaustive subset feasibility and value evaluation");
    public MathematicalFunction spaceComplexity { get; } = new("|i|", ", |i| = number of items, duplicates counted; current and best selections and evaluation bookkeeping");
    private volatile bool _timerHasExpired;
    public bool timerHasExpired { get => _timerHasExpired; set => _timerHasExpired = value; }

    internal const int MaxItems = 20;

    internal static void ThrowIfSearchLimitExceeded(int count) {
        if (count > MaxItems)
            throw new ExactSearchLimitExceededException("Maximum-Value 0-1 Knapsack", count, MaxItems);
    }

    public string solve(MAXIMUMVALUEKNAPSACK problem) => Solve(problem, StepRecorder<BestSelection>.Off);

    // Records a step per set: an Accept when it beats the best so far (and for the empty set the search starts from), a Reject
    // when it is too heavy, else a Try.
    public string Solve(MAXIMUMVALUEKNAPSACK problem, StepRecorder<BestSelection> rec) {
        ThrowIfSearchLimitExceeded(problem.items.Count);
        if (timerHasExpired) return SolveRun.TimedOutAnswer;
        var steps = New(rec);
        var best = new List<int>();
        long bestValue = 0;
        var selected = new List<int>(problem.items.Count);
        // The size guard makes the shift safe. Mask 0 evaluates the empty subset.
        for (int mask = 0; mask < (1 << problem.items.Count); mask++) {
            if (timerHasExpired) return SolveRun.TimedOutAnswer;
            selected.Clear();
            for (int item = 0; item < problem.items.Count; item++) {
                if (timerHasExpired) return SolveRun.TimedOutAnswer;
                if ((mask & (1 << item)) != 0) selected.Add(item + 1);
            }
            if (!problem.IsFeasible(selected)) {
                steps.Reject(new(selected, best, bestValue), $"Try {Items(selected)}: weight {Weight(problem, selected)} is over {Words.Number(problem.capacity)}. Skip it.");
                continue;
            }
            long value = problem.Value(selected);
            if (value > bestValue) {
                bestValue = value;
                best = new List<int>(selected);
                steps.Accept(new(selected, best, bestValue), $"Try {Items(selected)}: weight {Weight(problem, selected)}, value {Words.Number(value)}. That beats the best so far, so keep it.");
            } else if (mask == 0) {
                steps.Accept(new(selected, best, bestValue), $"Try no items: value 0. The best so far starts here.");
            } else {
                steps.Try(new(selected, best, bestValue), $"Try {Items(selected)}: weight {Weight(problem, selected)}, value {Words.Number(value)}. No better than the best so far, {Words.Number(bestValue)}.");
            }
        }
        string certificate = problem.FormatCertificate(best);
        if (timerHasExpired) return SolveRun.TimedOutAnswer;
        string sets = Words.Number(1L << problem.items.Count) + (problem.items.Count == 0 ? " set" : " sets");
        if (best.Count == 0) steps.Done(Answer(best), true, $"Checked {sets}. Nothing worth anything fits in {Words.Number(problem.capacity)}, so the answer is no items, value 0.");
        else steps.Done(Answer(best), true, $"Checked all {sets}. {ItemsStart(best)}: weight {Weight(problem, best)}, value {Words.Number(bestValue)}, the most any set within {Words.Number(problem.capacity)} is worth.");
        return certificate;
    }
}
