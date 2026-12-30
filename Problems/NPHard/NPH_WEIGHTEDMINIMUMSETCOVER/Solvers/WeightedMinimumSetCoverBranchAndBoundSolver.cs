using API.Interfaces;

namespace API.Problems.NPHard.NPH_WEIGHTEDMINIMUMSETCOVER.Solvers;

internal sealed class WeightedMinimumSetCoverBranchAndBoundSolver : ISolver<WEIGHTEDMINIMUMSETCOVER> {
    public string solverName { get; } = "Weighted Minimum Set Cover Exact Branch and Bound";
    public string solverDefinition { get; } = "Explicit-stack include-first search, seeded by the cover of all subsets. Prunes non-improving costs, impossible remaining coverage, and a lower bound: the maximum over uncovered elements of the cheapest remaining subset containing that element. Skips include branches with no new coverage. Nonnegative weights make all these prunings safe. Returns an optimum only on completed search, retaining the first incumbent on ties. No subset-count limit; worst-case time remains exponential. {} denotes infeasibility.";
    public string source { get; } = "Branch-and-bound search with a cheapest-covering-subset lower bound for weighted set cover.";
    public string sourceLink { get; } = "https://en.wikipedia.org/wiki/Set_cover_problem";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Corbin Hay" };
    public SolverType solverType { get; } = SolverType.Backtracking;
    public MathematicalFunction timeComplexity { get; } = new("(1 + |S| * (1 + |U|)) * 2^|S|", ", conservative worst case including coverage bounds and incumbent copies");
    public MathematicalFunction spaceComplexity { get; } = new("1 + |S| + |U|", ", explicit DFS stack, current/best selections and coverage counts, excluding input");
    private volatile bool _timerHasExpired;
    public bool timerHasExpired { get => _timerHasExpired; set => _timerHasExpired = value; }
    internal long SearchNodes { get; private set; }
    internal long PrunedBranches { get; private set; }

    public string solve(WEIGHTEDMINIMUMSETCOVER problem) {
        SearchNodes = PrunedBranches = 0;
        if (timerHasExpired) return SolveRun.TimedOutAnswer;
        // All subsets give a feasible upper bound iff any cover exists. This seed
        // keeps the exact algorithm independent of greedy's ratio implementation.
        var best = new List<int>();
        var possible = new bool[problem.universe.Count];
        int possibleCount = 0;
        for (int i = 0; i < problem.subsets.Count; i++) {
            if (timerHasExpired) return SolveRun.TimedOutAnswer;
            best.Add(i);
            foreach (int element in problem.Elements(i)) {
                if (timerHasExpired) return SolveRun.TimedOutAnswer;
                if (!possible[element]) { possible[element] = true; possibleCount++; }
            }
        }
        if (possibleCount < possible.Length)
            return timerHasExpired ? SolveRun.TimedOutAnswer : WEIGHTEDMINIMUMSETCOVER.InfeasibleAnswer;
        long bestValue = problem.totalSubsetWeight;
        var selected = new List<int>();
        var counts = new int[problem.universe.Count];
        var cheapest = new long?[problem.universe.Count];
        int uncovered = counts.Length;
        // Each pending node restores a selected prefix, then optionally adds one
        // subset. Coverage counts allow undo without copying a universe per node.
        var pending = new Stack<(int Next, long Value, int PrefixCount, int Add)>();
        pending.Push((0, 0, 0, -1));
        while (pending.Count > 0) {
            if (timerHasExpired) return SolveRun.TimedOutAnswer;
            var node = pending.Pop();
            while (selected.Count > node.PrefixCount) {
                int last = selected[^1];
                selected.RemoveAt(selected.Count - 1);
                foreach (int element in problem.Elements(last)) {
                    if (timerHasExpired) return SolveRun.TimedOutAnswer;
                    if (--counts[element] == 0) uncovered++;
                }
            }
            if (node.Add >= 0) {
                selected.Add(node.Add);
                foreach (int element in problem.Elements(node.Add)) {
                    if (timerHasExpired) return SolveRun.TimedOutAnswer;
                    if (counts[element]++ == 0) uncovered--;
                }
            }
            if (SearchNodes < long.MaxValue) SearchNodes++;
            if (uncovered == 0 && (node.Value < bestValue || counts.Length == 0)) {
                bestValue = node.Value;
                best = new(selected);
            }
            bool prune = uncovered == 0 || node.Value >= bestValue;
            if (!prune) {
                Array.Clear(cheapest);
                for (int i = node.Next; i < problem.subsets.Count; i++) {
                    if (timerHasExpired) return SolveRun.TimedOutAnswer;
                    foreach (int element in problem.Elements(i)) {
                        if (timerHasExpired) return SolveRun.TimedOutAnswer;
                        if (counts[element] == 0 && (cheapest[element] is null || problem.subsets[i].Weight < cheapest[element]))
                            cheapest[element] = problem.subsets[i].Weight;
                    }
                }
                long lowerBound = 0;
                for (int e = 0; e < counts.Length; e++) {
                    if (timerHasExpired) return SolveRun.TimedOutAnswer;
                    if (counts[e] != 0) continue;
                    if (cheapest[e] is not { } cost) { prune = true; break; }
                    lowerBound = Math.Max(lowerBound, cost);
                }
                // Every completion must pay at least one covering cost for each
                // uncovered element. Take the MAX, not the sum: a single subset
                // may cover several elements. Subtraction avoids bound overflow.
                prune |= lowerBound >= bestValue - node.Value;
            }
            if (prune) {
                if (PrunedBranches < long.MaxValue) PrunedBranches++;
                continue;
            }
            if (node.Next == problem.subsets.Count) continue;
            pending.Push((node.Next + 1, node.Value, selected.Count, -1));
            bool hasGain = false;
            foreach (int element in problem.Elements(node.Next)) {
                if (timerHasExpired) return SolveRun.TimedOutAnswer;
                if (counts[element] == 0) { hasGain = true; break; }
            }
            // A no-gain include can never improve on excluding this nonnegative
            // subset; future availability and coverage would otherwise be equal.
            if (hasGain)
                pending.Push((node.Next + 1, checked(node.Value + problem.subsets[node.Next].Weight), selected.Count, node.Next));
        }
        if (timerHasExpired) return SolveRun.TimedOutAnswer;
        string answer = problem.FormatCertificate(best);
        return timerHasExpired ? SolveRun.TimedOutAnswer : answer;
    }
}
