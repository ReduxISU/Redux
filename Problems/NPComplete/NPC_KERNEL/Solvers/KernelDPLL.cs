// Contributors: Prashant Pant and Bektur Akkabakov. LLM implementation.
using API.Interfaces;
using API.Interfaces.Steps;
using API.Problems.NPComplete.NPC_KERNEL.Visualizations;

namespace API.Problems.NPComplete.NPC_KERNEL.Solvers;

// The steps Kernel DPLL records: an Accept for a vertex put in the set and a Try for one left out, each saying whether it was
// forced or chosen, a Reject at a dead end, and a Backtrack for a choice that led to one; then the Done.
class KernelDPLL : ISolver<KERNEL, NodeSet>, IIncrementalSolver {
    public string solverName { get; } = "Kernel DPLL";
    public string solverDefinition { get; } = "Encodes independence and absorption as CNF, propagates unit clauses to a fixed point, then branches on a literal in a shortest unresolved clause. Exact intelligent solver; returns a kernel as {v1,v2,...}, or {} if none exists (also the empty graph's kernel).";
    public string source { get; } = "M. Davis, G. Logemann, and D. Loveland, A machine program for theorem-proving, Communications of the ACM, vol. 5, no. 7, pp. 394-397, 1962, doi:10.1145/368273.368557. Kernel definition: V. Chvatal, Report CRM-300, 1973, https://users.encs.concordia.ca/~chvatal/kernel.html. The kernel-to-CNF encoding and branching choice are implementation adaptations.";
    public string sourceLink { get; } = "https://doi.org/10.1145/368273.368557";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Prashant Pant", "Bektur Akkabakov" };
    public SolverType solverType { get; } = SolverType.Backtracking | SolverType.Heuristic;
    public SolverComplexityBucket complexityBucket { get; } = SolverComplexityBucket.Exponential;
    // O(2^n) search nodes; at most n assigning propagation passes plus a final
    // pass per node, scanning O(n + m) literals each. O(n)-length assignment
    // copies and collision-sensitive CNF construction fit within this upper bound.
    // Unit propagation and the branching heuristic do not guarantee polynomial time.
    public MathematicalFunction timeComplexity { get; } = new MathematicalFunction("2^|N| * (|N| + 1) * (|N| + |E| + 1)", ", |N| = number of vertices, |E| = number of edges; worst-case upper bound");
    // O(n + m) CNF storage, shared across calls, and O(n) assignment arrays
    // along a recursion path of length O(n); excludes the input graph.
    public MathematicalFunction spaceComplexity { get; } = new MathematicalFunction("(n + 1)^2 + m", ", |N| = number of vertices, |E| = number of edges; auxiliary space including recursive calls");
    private volatile bool expired;
    public bool timerHasExpired { get => expired; set => expired = value; }

    // How the steps show the search: the vertices put in the set so far, and the vertex (by index) the step is about.
    private static RunSteps<(int[] Assignment, int Vertex), NodeSet> NewSteps(StepRecorder<NodeSet> rec, int[] vertices) => new(rec,
        partial: s => Chosen(s.Assignment, vertices),
        focus: s => [KernelVisualization.Name(vertices[s.Vertex])]);

    private static NodeSet Chosen(int[] assignment, int[] vertices) => new(vertices.Where((v, i) => assignment[i + 1] == 1).Select(KernelVisualization.Name));

    public string solve(KERNEL problem) => Solve(problem, StepRecorder<NodeSet>.Off);

    public string Solve(KERNEL problem, StepRecorder<NodeSet> rec) {
        if (timerHasExpired) return SolveRun.TimedOutAnswer;
        int[] vertices = problem.vertices.ToArray();
        var steps = NewSteps(rec, vertices);
        var index = new Dictionary<int, int>();
        var absorption = new List<int>[vertices.Length];
        for (int i = 0; i < vertices.Length; i++) {
            if (timerHasExpired) return SolveRun.TimedOutAnswer;
            index.Add(vertices[i], i + 1);
            absorption[i] = new List<int> { i + 1 };
        }
        var clauses = new List<int[]>();
        foreach (var edge in problem.edges) {
            if (timerHasExpired) return SolveRun.TimedOutAnswer;
            int u = index[edge.u], v = index[edge.v];
            // x_u => !x_v; a loop forbids x_u.
            clauses.Add(u == v ? new[] { -u } : new[] { -u, -v });
            // !x_u => OR(x_v : u -> v), equivalently x_u OR its successors.
            absorption[u - 1].Add(v);
        }
        foreach (var clause in absorption) {
            if (timerHasExpired) return SolveRun.TimedOutAnswer;
            // Duplicate arcs and loops must not disguise a logical unit clause.
            clauses.Add(clause.Distinct().ToArray());
        }
        int[] assignment = new int[vertices.Length + 1]; // 0 unset, 1 true, -1 false.
        bool found = Search(clauses, assignment, vertices, steps);
        if (timerHasExpired) return SolveRun.TimedOutAnswer;
        if (found) steps.Done(Chosen(assignment, vertices), true, $"{Words.Braces(Chosen(assignment, vertices).Nodes)} is a kernel: no arrow joins two of its vertices, and every other vertex has an arrow into it.");
        else steps.Done(new NodeSet([]), false, $"Every choice led to a dead end. This graph has no kernel.");
        return found ? "{" + string.Join(",", vertices.Where((v, i) => assignment[i + 1] == 1)) + "}" : "{}";
    }

    // Records a vertex put in the set or left out: literal is its index plus one, negative to leave it out. clause is the rule
    // that forced it, or null for a choice.
    private static void Decided(RunSteps<(int[] Assignment, int Vertex), NodeSet> steps, int[] assignment, int literal, int[]? clause, int[] vertices) {
        int vertex = Math.Abs(literal) - 1;
        if (literal > 0) steps.Accept((assignment, vertex), $"{WhyIn(vertex, clause, vertices)}");
        else steps.Try((assignment, vertex), $"{WhyOut(vertex, clause, vertices)}");
    }

    // Only "in the set, or an arrow into it" can force a vertex in. Its first literal is the vertex that needs the arrow.
    private static string WhyIn(int vertex, int[]? clause, int[] vertices) {
        string name = $"{vertices[vertex]}";
        if (clause is null) return $"Nothing is forced. Choose to put {name} in the set.";
        if (clause.Length == 1) return $"{name} has no arrow to another vertex, so it must be in the set.";
        if (clause[0] == vertex + 1) return $"No vertex {name} points to can be in the set, so {name} must be.";
        return $"{vertices[clause[0] - 1]} is outside the set and can only point to {name} now, so {name} must be in the set.";
    }

    // Only an arrow (or a loop, a rule about one vertex) can force a vertex out.
    private static string WhyOut(int vertex, int[]? clause, int[] vertices) {
        string name = $"{vertices[vertex]}";
        if (clause is null) return $"Nothing is forced. Choose to leave {name} out.";
        if (clause.Length == 1) return $"{name} has an arrow to itself, so it must stay out.";
        int other = clause.First(l => l != -(vertex + 1));
        return $"An arrow joins {name} and {vertices[-other - 1]}, which is in the set, so {name} must stay out.";
    }

    // Why a rule can no longer be met.
    private static string WhyDead(int[] clause, int[] vertices) =>
        clause[0] > 0 ? $"Dead end: {vertices[clause[0] - 1]} is outside the set and has no way left to point into it."
        : clause.Length == 1 ? $"Dead end: {vertices[-clause[0] - 1]} is in the set but has an arrow to itself."
        : $"Dead end: {vertices[-clause[0] - 1]} and {vertices[-clause[1] - 1]} are both in the set, and an arrow joins them.";

    private bool Search(List<int[]> clauses, int[] assignment, int[] vertices, RunSteps<(int[] Assignment, int Vertex), NodeSet> steps) {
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
                if (unset == 0) {
                    steps.Reject((assignment, Math.Abs(clause[0]) - 1), $"{WhyDead(clause, vertices)}");
                    return false;
                }
                if (unset == 1) {
                    assignment[Math.Abs(candidate)] = candidate > 0 ? 1 : -1;
                    Decided(steps, assignment, candidate, clause, vertices);
                    changed = true;
                } else if (unset < shortest) { shortest = unset; branch = candidate; }
            }
            if (changed) continue;
            if (branch == 0) return true; // Unset variables may be false.
            int variable = Math.Abs(branch);
            int[] child = (int[])assignment.Clone();
            child[variable] = branch > 0 ? 1 : -1;
            Decided(steps, child, branch, null, vertices);
            if (Search(clauses, child, vertices, steps)) {
                Array.Copy(child, assignment, assignment.Length);
                return true;
            }
            if (timerHasExpired) return false;
            child = (int[])assignment.Clone();
            child[variable] = branch > 0 ? -1 : 1;
            // Going back undoes everything the choice forced, and takes the other choice.
            if (branch > 0) steps.Backtrack((child, variable - 1), $"Nothing works with {vertices[variable - 1]} in the set. Go back and leave it out.");
            else steps.Backtrack((child, variable - 1), $"Nothing works with {vertices[variable - 1]} left out. Go back and put it in the set.");
            if (!Search(clauses, child, vertices, steps)) return false;
            Array.Copy(child, assignment, assignment.Length);
            return true;
        }
    }
}
