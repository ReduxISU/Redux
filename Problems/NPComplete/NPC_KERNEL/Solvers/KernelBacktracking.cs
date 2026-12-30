// Contributors: Prashant Pant and Bektur Akkabakov. LLM implementation.
using API.Interfaces;
using API.Interfaces.Steps;
using API.Problems.NPComplete.NPC_KERNEL.Visualizations;

namespace API.Problems.NPComplete.NPC_KERNEL.Solvers;

// The steps Kernel Backtracking records: an Accept for a vertex put in the set, a Try for one left out, a Reject naming what
// a choice breaks at once, and a Backtrack for a vertex put in that led nowhere; then the Done.
class KernelBacktracking : ISolver<KERNEL, NodeSet>, IIncrementalSolver {
    public string solverName { get; } = "Kernel Backtracking";
    public string solverDefinition { get; } = "Includes or excludes each vertex, pruning adjacent selections and excluded vertices with no selected or undecided outgoing neighbor. Returns a kernel as {v1,v2,...}, or {} if none exists (also the empty graph's kernel).";
    public string source { get; } = "V. Chvatal, On the computational complexity of finding a kernel, Report CRM-300, Universite de Montreal, 1973; author's online account. Include/exclude search and feasibility pruning are an original adaptation of the kernel definition.";
    public string sourceLink { get; } = "https://users.encs.concordia.ca/~chvatal/kernel.html";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Prashant Pant", "Bektur Akkabakov" };
    public SolverType solverType { get; } = SolverType.Backtracking;
    public SolverComplexityBucket complexityBucket { get; } = SolverComplexityBucket.Exponential;
    // At most O(2^n) search nodes, each scanning n vertices and m arcs. Dictionary
    // and HashSet operations can cost O(n) under collisions. With expected O(1)
    // hashing the time bound is O(2^n * (n + m + 1)); pruning helps in practice.
    public MathematicalFunction timeComplexity { get; } = new MathematicalFunction("2^|N| * (|N| + 1) * (|N| + |E| + 1)", ", |N| = number of vertices, |E| = number of edges; worst case including hash collisions");
    // Each of O(n) active recursive calls retains an O(n) absorption set.
    public MathematicalFunction spaceComplexity { get; } = new MathematicalFunction("(n + 1)^2", ", n = |V|; auxiliary space including recursive calls");
    private volatile bool expired;
    public bool timerHasExpired { get => expired; set => expired = value; }

    // How the steps show the search: the vertices put in the set so far, and the vertex the step is about.
    private static RunSteps<(Dictionary<int, int> State, int Vertex), NodeSet> NewSteps(StepRecorder<NodeSet> rec) => new(rec,
        partial: s => Chosen(s.State),
        focus: s => [KernelVisualization.Name(s.Vertex)]);

    private static NodeSet Chosen(Dictionary<int, int> state) => new(state.Where(p => p.Value == 1).Select(p => KernelVisualization.Name(p.Key)));

    public string solve(KERNEL problem) => Solve(problem, StepRecorder<NodeSet>.Off);

    public string Solve(KERNEL problem, StepRecorder<NodeSet> rec) {
        var steps = NewSteps(rec);
        if (timerHasExpired) return SolveRun.TimedOutAnswer;
        int[] vertices = problem.vertices.ToArray();
        var state = new Dictionary<int, int>();
        foreach (int vertex in vertices) {
            if (timerHasExpired) return SolveRun.TimedOutAnswer;
            state.Add(vertex, -1); // -1 undecided, 0 excluded, 1 included.
        }
        bool found = Search(problem, vertices, state, 0, steps, out _);
        if (timerHasExpired) return SolveRun.TimedOutAnswer;
        if (found) steps.Done(Chosen(state), true, $"{Words.Braces(Chosen(state).Nodes)} is a kernel: no arrow joins two of its vertices, and every other vertex has an arrow into it.");
        else steps.Done(new NodeSet([]), false, $"Every choice led to a dead end. This graph has no kernel.");
        return found ? "{" + string.Join(",", vertices.Where(v => state[v] == 1)) + "}" : "{}";
    }

    // Checks the choice made last (vertices[depth - 1]), then decides the rest. pruned: that choice failed at once, so there is
    // nothing to back out of.
    private bool Search(KERNEL problem, int[] vertices, Dictionary<int, int> state, int depth,
        RunSteps<(Dictionary<int, int> State, int Vertex), NodeSet> steps, out bool pruned) {
        pruned = false;
        if (timerHasExpired) return false;
        var possibleAbsorption = new HashSet<int>();
        foreach (var edge in problem.edges) {
            if (timerHasExpired) return false;
            if (state[edge.u] == 1 && state[edge.v] == 1) {
                pruned = true;
                steps.Reject((state, vertices[depth - 1]), $"Try putting {vertices[depth - 1]} in: {KernelVisualization.Conflict(edge.u, edge.v)}.");
                return false;
            }
            if (state[edge.v] != 0) possibleAbsorption.Add(edge.u);
        }
        foreach (int vertex in vertices) {
            if (timerHasExpired) return false;
            if (state[vertex] == 0 && !possibleAbsorption.Contains(vertex)) {
                pruned = true;
                // What fails is the vertex left with nowhere to point, which need not be the one just left out.
                steps.Reject((state, vertex), $"Try leaving {vertices[depth - 1]} out: {vertex} would be outside the set with no way left to point into it.");
                return false;
            }
        }
        if (depth > 0) {
            int decided = vertices[depth - 1];
            if (state[decided] == 1) steps.Accept((state, decided), $"Put {decided} in the set.");
            else steps.Try((state, decided), $"Leave {decided} out.");
        }
        if (depth == vertices.Length) return true;
        int next = vertices[depth];
        state[next] = 1;
        if (Search(problem, vertices, state, depth + 1, steps, out bool failedAtOnce)) return true;
        if (timerHasExpired) return false;
        state[next] = 0;
        if (!failedAtOnce) steps.Backtrack((state, next), $"Nothing works with {next} in. Take it back out.");
        if (Search(problem, vertices, state, depth + 1, steps, out _)) return true;
        state[next] = -1;
        return false;
    }
}
