// Contributors: Prashant Pant and Bektur Akkabakov. LLM implementation.
using API.Interfaces;

namespace API.Problems.NPComplete.NPC_SAT.Solvers;

class SATDPLLSolver : ISolver<SAT> {
    public string solverName { get; } = "SAT DPLL";
    public string solverDefinition { get; } = "Uses unit propagation and splitting from the Davis–Logemann–Loveland algorithm but omits its pure-literal rule. Splits on a literal in a shortest unresolved clause and returns a satisfying assignment if one exists.";
    public string source { get; } = "M. Davis, G. Logemann, and D. Loveland, A machine program for theorem-proving, Communications of the ACM, vol. 5, no. 7, pp. 394-397, 1962, doi:10.1145/368273.368557.";
    public string sourceLink { get; } = "https://doi.org/10.1145/368273.368557";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Prashant Pant", "Bektur Akkabakov" };
    public SolverType solverType { get; } = SolverType.Backtracking | SolverType.Heuristic;
    public SolverComplexityBucket complexityBucket { get; } = SolverComplexityBucket.Exponential;
    public MathematicalFunction timeComplexity { get; } = new("2^|variables| * (|variables| + 1) * |phi|", ", |variables| = number of variables, |phi| = number of literal occurrences");
    public MathematicalFunction spaceComplexity { get; } = new("|variables|^2 + |phi|", ", |variables| = number of variables, |phi| = number of literal occurrences");
    private volatile bool expired;
    public bool timerHasExpired { get => expired; set => expired = value; }

    public string solve(SAT problem) {
        if (timerHasExpired) return SolveRun.TimedOutAnswer;
        var variables = problem.formula.Variables;
        var index = variables.Select((name, i) => (name, id: i + 1)).ToDictionary(x => x.name, x => x.id);
        var clauses = new List<int[]>();
        foreach (var clause in problem.formula.Clauses) {
            if (timerHasExpired) return SolveRun.TimedOutAnswer;
            clauses.Add(clause.Literals.Select(l => l.Negated ? -index[l.Variable] : index[l.Variable]).Distinct().ToArray());
        }
        int[] assignment = new int[variables.Count + 1]; // 0 unset, 1 true, -1 false.
        bool found = Search(clauses, assignment);
        if (timerHasExpired) return SolveRun.TimedOutAnswer;
        if (!found) return "No solution exists";
        return "(" + string.Join(",", variables.Select((name, i) => $"{name}:{assignment[i + 1] == 1}")) + ")";
    }

    private bool Search(List<int[]> clauses, int[] assignment) {
        while (true) {
            if (timerHasExpired) return false;
            bool changed = false;
            int branch = 0, shortest = int.MaxValue;
            foreach (int[] clause in clauses) {
                if (timerHasExpired) return false;
                bool satisfied = false;
                int unset = 0, candidate = 0;
                foreach (int literal in clause) {
                    if (timerHasExpired) return false;
                    int value = assignment[Math.Abs(literal)];
                    if (value == 0) { unset++; candidate = literal; } else if ((literal > 0 && value == 1) || (literal < 0 && value == -1)) {
                        satisfied = true;
                        break;
                    }
                }
                if (satisfied) continue;
                if (unset == 0) return false;
                if (unset == 1) {
                    assignment[Math.Abs(candidate)] = candidate > 0 ? 1 : -1;
                    changed = true;
                } else if (unset < shortest) { shortest = unset; branch = candidate; }
            }
            if (changed) continue;
            if (branch == 0) return true; // Unset variables may be false.
            int variable = Math.Abs(branch);
            int[] child = (int[])assignment.Clone();
            child[variable] = branch > 0 ? 1 : -1;
            if (Search(clauses, child)) {
                Array.Copy(child, assignment, assignment.Length);
                return true;
            }
            if (timerHasExpired) return false;
            child = (int[])assignment.Clone();
            child[variable] = branch > 0 ? -1 : 1;
            if (!Search(clauses, child)) return false;
            Array.Copy(child, assignment, assignment.Length);
            return true;
        }
    }
}
