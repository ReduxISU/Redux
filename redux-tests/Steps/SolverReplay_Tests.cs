using API.Interfaces;
using API.Interfaces.Packing;
using API.Interfaces.Board;
using API.Interfaces.Schedule;
using API.Interfaces.Geometry;
using API.Interfaces.CodeTree;
using API.Interfaces.Logic;
using API.Interfaces.Steps;
using API.Interfaces.Tripartite;
using Xunit;

namespace redux_tests;
#pragma warning disable CS1591

// Replay test over every solver that records typed steps (implements ISolver<T, TPartial>), found by
// reflection over the API assembly so converted solvers are picked up automatically. Each is run on its
// problem's default instance.
//
// Note: a randomized solver must take a seed (or otherwise be deterministic) for the answer-equality
// check (a) to hold across runs. A solver with a public constructor taking one int is built with a fixed seed here
// (see CreateSolver): the two vertex cover 2-approximations by their seed constructor, WalkSAT, Schoning and PPZ by
// IRandomizedSolver (#932).
public class SolverReplay_Tests {
    private static Type? TypedInterface(Type solver) =>
        solver.GetInterfaces().FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(ISolver<,>));

    public static TheoryData<string> TypedSolverNames =>
        new(ProblemProvider.Solvers.Where(kv => TypedInterface(kv.Value) != null).Select(kv => kv.Key).OrderBy(n => n));

    private const int Seed = 12345;

    // The solver as the replay should run it: seeded if it can be, so repeated runs make the same random choices.
    private static ISolver CreateSolver(Type solverType) {
        var seeded = solverType.GetConstructor([typeof(int)]);
        var solver = (ISolver)(seeded != null ? seeded.Invoke([Seed]) : Activator.CreateInstance(solverType)!);
        // A randomized solver (#932) takes its seed the way the endpoints give it, so every run of it here is the same run.
        RandomizedSolvers.Apply(solver, Seed);
        return solver;
    }

    // The certificate a verifier expects, taken from a solver's answer string: the answer itself (the DFA and NFA
    // solvers answer with the run, "1,2", one run per line for NFA; #896), or none for a "No Solution" answer.
    private static string CertificateFrom(string answer) => answer.StartsWith("No Solution") ? "" : answer;

    // The sets of a problem whose answers pick sets by their elements, in instance order.
    private static List<List<string>> SetsOf(IProblem problem) => problem switch {
        API.Problems.NPComplete.NPC_SETCOVER.SETCOVER setCover => setCover.subsets,
        API.Problems.NPComplete.NPC_EXACTCOVER.EXACTCOVER exactCover => exactCover.S,
        _ => throw new NotImplementedException($"Add the sets of {problem.GetType().Name} to SolverReplay_Tests.SetsOf."),
    };

    // What the final Partial must equal, derived independently from the answer string.
    private static object ExpectedFinalPartial(object lastPartial, string answer, string solverName, IProblem problem) {
        if (LayeredFinalPartial(lastPartial, answer, solverName, problem) is { } layered) return layered;
        if (lastPartial is ChosenSets) {
            // Set answers list the chosen sets by their elements ("{{1,2,3},{4,5}}"); the partial names them S1, S2, ...
            // by position. Each listed set is the first set of the instance with those elements not taken yet.
            var sets = SetsOf(problem);
            var taken = new bool[sets.Count];
            var ids = new List<string>();
            foreach (SPADE.UtilCollection listed in new SPADE.UtilCollection(answer).ToList()) {
                var elements = listed.ToList().Select(x => x.ToString()).ToHashSet();
                int i = Enumerable.Range(0, sets.Count).First(j => !taken[j] && sets[j].ToHashSet().SetEquals(elements));
                taken[i] = true;
                ids.Add($"S{i + 1}");
            }
            return new ChosenSets(ids);
        }
        if (lastPartial is ActiveStates last) {
            // The end states of the accepting run(s): the last state of each run, one run per line ("1,2"); none for
            // a "No Solution" answer.
            var ends = answer.StartsWith("No Solution") ? Enumerable.Empty<string>()
                : answer.Split('\n').Where(l => l.Trim().Length > 0).Select(l => l.Split(',').Last().Trim());
            return new ActiveStates(ends, last.Position);
        }
        if (lastPartial is NodeSet && answer.StartsWith("({")) {
            // Weighted Max Clique answers wrap the clique with its weight, "({a,b,c},12)": the partial is the clique.
            return new NodeSet(answer[2..answer.IndexOf('}')].Split(',').Select(x => x.Trim()).Where(x => x.Length > 0));
        }
        if (lastPartial is NodeSet) {
            // Node-set answers are "{a,b,c}"; "{}" is no answer. Order does not matter (NodeSet sorts).
            return new NodeSet(answer.Replace("{", "").Replace("}", "").Split(',').Select(x => x.Trim()).Where(x => x.Length > 0));
        }
        if (lastPartial is TableCells table) {
            // A dynamic-programming answer is one cell of the table (Edit Distance: the corner), which the answer string
            // gives; the table itself is checked in TableSolvers_Tests. The path must start at that cell.
            Assert.Equal(answer, table.Values[table.Path[0]]);
            return lastPartial;
        }
        if (lastPartial is Assignment && !answer.Contains(':')) {
            // 0-1 ILP answers are "(0 1 0)" and ILP answers "(2,2)": x1, x2, ... in order, with no names (SAT answers name
            // theirs, "x1:True"); "{}", "infeasible", "unbounded" and the timed-out text are no answer.
            var bits = answer is "{}" or "infeasible" or "unbounded" || answer == API.Interfaces.SolveRun.TimedOutAnswer ? []
                : answer.Trim().Trim('(', ')').Split([' ', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            return new Assignment(bits.Select((b, j) => new KeyValuePair<string, string>($"x{j + 1}", b)));
        }
        if (lastPartial is EdgeSet) {
            // Edge-set answers list edges, plain ({{a,b},...}) or weighted ({({a,b},w),...}); the partial holds their ids.
            return API.Interfaces.Graphs.GraphEdgeFrames.ParseEdges(answer);
        }
        if (lastPartial is Groups && IsGroupsAnswer(solverName)) {
            // Graph Coloring and Clique Cover answer with their classes ({{a,d},{b}}): the n-th class is group n.
            return API.Interfaces.Graphs.GraphGroupFrames.ParseClasses(answer);
        }
        if (lastPartial is Groups) {
            // A cut is not recoverable from the answer string (a list of cut edges names no side), so it is checked
            // against the answer, per solver, in EdgeSetSolvers_Tests.TheDoneStep_ShowsTheAnswerTheSolverGave.
            return lastPartial;
        }
        if (lastPartial is Tour) {
            // Tour answers are "{a,b,c,a}": the order written, the closing repeat of the first node included. "{}" is no answer.
            return API.Interfaces.Graphs.GraphTourFrames.ParseTour(answer);
        }
        if (lastPartial is Assignment && answer.StartsWith("((")) {
            // Weighted Max-SAT answers wrap the assignment with its weight, "((x1:True,x2:False),3)": the partial is the assignment.
            return API.Interfaces.Graphs.GroupedGraphFrames.ParseAssignment(answer[1..answer.LastIndexOf(')', answer.Length - 2)] + ")");
        }
        if (lastPartial is Assignment) {
            if (problem is API.Problems.NPHard.NPH_ILP.INTEGERLINEARPROGRAMMING) {
                // Integer Linear Programming answers list the values in order ("(1,0,2)"); "infeasible", "unbounded" or a
                // stopped run is no answer.
                if (answer is "infeasible" or "unbounded" || answer == SolveRun.TimedOutAnswer)
                    return new Assignment(
                        Array.Empty<KeyValuePair<string, string>>()
                    );

                string[] values = answer.Trim()
                    .Trim('(', ')')
                    .Split(',', StringSplitOptions.RemoveEmptyEntries);

                return new Assignment(
                    values.Select((value, index) =>
                        new KeyValuePair<string, string>(
                            $"x{index + 1}",
                            value.Trim()
                        ))
                );
            }
            // SAT answers are "(x1:True,x2:False)"; "No Solution" is no answer. Order does not matter (Assignment sorts).
            return API.Interfaces.Graphs.GroupedGraphFrames.ParseAssignment(answer);
        }
        if (lastPartial is NetworkFlow flow) {
            // Minimum S-T Cut answers its S side ("{1,2}"); the flow itself is checked in FlowSolvers_Tests.
            return new NetworkFlow(flow.Flow, flow.Path, flow.Value, answer.Trim('{', '}').Split(',').Where(x => x.Length > 0));
        }
        if (lastPartial is Placement) {
            // Packing answers name numbers, not positions: the problem's Packing visualization reads them as a placement (equal
            // numbers fill items in order, which the default instances never repeat).
            var hook = typeof(IPackingVisualization<>).MakeGenericType(problem.GetType());
            var vis = ProblemProvider.Visualizers.Values.First(hook.IsAssignableFrom);
            return hook.GetMethod("ParseAnswer")!.Invoke(Activator.CreateInstance(vis), [problem, answer])!;
        }
        if (lastPartial is Change change) {
            // Change-Making answers say how many of each coin ("{(25,1),(7,2)}"). The table and the way back through it are the
            // solver's own, not in the answer; they are checked in ChangeMakingPicture_Tests.
            var hook = typeof(IChangeVisualization<>).MakeGenericType(problem.GetType());
            var vis = ProblemProvider.Visualizers.Values.First(hook.IsAssignableFrom);
            var parsed = (Change)hook.GetMethod("ParseAnswer")!.Invoke(Activator.CreateInstance(vis), [problem, answer])!;
            return new Change(parsed.Counts) { Best = change.Best, Path = change.Path };
        }
        if (lastPartial is BestSelection) {
            // Maximum-Value Knapsack answers name the items by 1-based position, with their total value ("({2,3},220)").
            return new BestSelection(answer[2..answer.IndexOf('}')].Split(',', StringSplitOptions.RemoveEmptyEntries).Select(i => int.Parse(i) - 1));
        }
        if (lastPartial is BoardCells) {
            // Board answers are the puzzle's own certificate (a filled grid, a set of queens): the problem's Board visualization
            // reads them as a board.
            var hook = typeof(IBoardVisualization<>).MakeGenericType(problem.GetType());
            var vis = ProblemProvider.Visualizers.Values.First(hook.IsAssignableFrom);
            return hook.GetMethod("ParseAnswer")!.Invoke(Activator.CreateInstance(vis), [problem, answer])!;
        }
        if (lastPartial is JobOrder or PumpPlan) {
            // Schedule answers are the problem's own certificate (an order of job indices, a cost and pump rows): the problem's
            // Schedule visualization reads them. A plan's forward pass (Reached) is the solver's own, not in the answer; it is
            // checked in ScheduleSolvers_Tests.
            var hook = (lastPartial is JobOrder ? typeof(IJobScheduleVisualization<>) : typeof(IPumpScheduleVisualization<>)).MakeGenericType(problem.GetType());
            var vis = ProblemProvider.Visualizers.Values.First(hook.IsAssignableFrom);
            object parsed = hook.GetMethod("ParseAnswer")!.Invoke(Activator.CreateInstance(vis), [problem, answer])!;
            return parsed is PumpPlan plan ? new PumpPlan(((PumpPlan)lastPartial).Reached, plan.On, plan.Budget) : parsed;
        }
        if (lastPartial is ChosenTriples) {
            // 3-Dimensional Matching answers name their triples ("{{Paul,Austin,Jake},...}"); "{}" is no answer. The problem's
            // Tripartite Matching visualization reads them as triples of M.
            var hook = typeof(ITripartiteVisualization<>).MakeGenericType(problem.GetType());
            var vis = ProblemProvider.Visualizers.Values.First(hook.IsAssignableFrom);
            return hook.GetMethod("ParseAnswer")!.Invoke(Activator.CreateInstance(vis), [problem, answer])!;
        }
        if (lastPartial is HullBuild) {
            // Convex Hull answers list the hull's corners by their coordinates ("((0,0), (4,0), (4,4))"); the problem's Geometry
            // visualization reads them as the hull, every other point dropped.
            var hook = typeof(IGeometryVisualization<>).MakeGenericType(problem.GetType());
            var vis = ProblemProvider.Visualizers.Values.First(hook.IsAssignableFrom);
            return hook.GetMethod("ParseAnswer")!.Invoke(Activator.CreateInstance(vis), [problem, answer])!;
        }
        if (lastPartial is HuffmanForest forest) {
            // Lossless Data Compression answers give each character's code ("({(97,0),(98,10)},010)"); the problem's Code Tree
            // visualization reads them by leaf id. The merges are the solver's own, not in the answer; they are checked in
            // CodeTreeSolvers_Tests.
            var hook = typeof(ICodeTreeVisualization<>).MakeGenericType(problem.GetType());
            var vis = ProblemProvider.Visualizers.Values.First(hook.IsAssignableFrom);
            var parsed = (HuffmanForest)hook.GetMethod("ParseAnswer")!.Invoke(Activator.CreateInstance(vis), [problem, answer])!;
            return new HuffmanForest(forest.Merges, parsed.Codes);
        }
        if (lastPartial is CircuitValues) {
            // A CircuitSAT answer assigns the inputs; every gate's value follows from them.
            return CircuitFrames.ParseAnswer(((API.Problems.NPComplete.NPC_CIRCUITSAT.CIRCUITSAT)problem).circuit, answer);
        }
        if (lastPartial is QuantumProgress quantum) {
            // A quantum problem's answer is the certificate itself; the rest (columns applied, oracle calls, the outcome read)
            // is the run's own, checked in QuantumSolvers_Tests, as are trial division's divisor and what is left (#929), checked in
            // FormulaProblems_Endpoint_Tests.
            return new QuantumProgress(quantum.Applied, quantum.Queries, quantum.Outcome, quantum.Counts, answer) {
                Divisor = quantum.Divisor, Remaining = quantum.Remaining,
            };
        }
        throw new NotImplementedException(
            $"Add an expected final Partial for {lastPartial.GetType().Name} to SolverReplay_Tests.ExpectedFinalPartial.");
    }

    // The solvers whose answer lists the groups themselves (the groups shape), as opposed to the cut solvers, whose answer
    // lists the crossing edges.
    private static bool IsGroupsAnswer(string solverName) => solverName.StartsWith("graphcoloring") || solverName.StartsWith("cliquecover");

    // The Layered Graph solvers (#667), read with the picture's own answer readers. Null for any other solver.
    private static object? LayeredFinalPartial(object lastPartial, string answer, string solverName, IProblem problem) {
        switch (problem) {
            case API.Problems.NPComplete.NPC_TOPOLOGICALSORT.TOPOLOGICALSORT topo:
                return API.Interfaces.Graphs.LayeredFrames.ParseAnswer(
                    API.Problems.NPComplete.NPC_TOPOLOGICALSORT.Visualizations.TopologicalSortDefaultVisualization.Spec(topo), answer);
            case API.Problems.NPComplete.NPC_ARCSET.ARCSET:
                // Edges are named by the picture's directed edge ids ("2>3").
                return API.Interfaces.Graphs.LayeredFrames.ParseArcs(answer);
            case API.Problems.NPComplete.NPC_STRONGLYCONNECTEDCOMPONENTS.STRONGLYCONNECTEDCOMPONENTS: {
                    // Components are numbered in the order they are found, the answer lists them sorted: compare the split.
                    var done = (Components)lastPartial;
                    var parsed = API.Interfaces.Graphs.LayeredFrames.ParseComponents(answer);
                    static HashSet<string> Split(IReadOnlyDictionary<string, int> of) =>
                        of.GroupBy(p => p.Value).Select(g => string.Join(",", g.Select(p => p.Key).Order(StringComparer.Ordinal))).ToHashSet();
                    Assert.True(Split(parsed.Of).SetEquals(Split(done.Of)));
                    return lastPartial;
                }
            case API.Problems.P.P_SSSP.SSSP sssp:
                return API.Interfaces.Graphs.LayeredFrames.ParseAnswer(API.Problems.P.P_SSSP.Visualizations.SSSPVisualization.Spec(sssp), answer);
            case API.Problems.P.P_SPSP.SPSP spsp: {
                    // Dijkstra stops at the target, having settled other nodes too: the path it leads back along is the answer.
                    var done = (Distances)lastPartial;
                    var path = new List<string>();
                    for (string? x = spsp.targetNode; x != null; x = done.Pred.TryGetValue(x, out var u) ? u : null) path.Insert(0, x);
                    Assert.Equal("{" + string.Join(",", path) + "}", answer);
                    return lastPartial;
                }
            default:
                return null;
        }
    }

    [Fact]
    public void TimedOutAssignmentHasEmptyFinalPartial() {
        var partial = new Assignment(Array.Empty<KeyValuePair<string, string>>());
        Assert.Equal(partial, ExpectedFinalPartial(partial, SolveRun.TimedOutAnswer, "integerlinearprogrammingbruteforcesolver",
            new API.Problems.NPHard.NPH_ILP.INTEGERLINEARPROGRAMMING()));
    }

    [Fact]
    public void AtLeastTheConvertedSolversAreDiscovered() {
        var names = TypedSolverNames.Select(d => d.Data).ToList();
        Assert.Contains("dfasolver", names);
        Assert.Contains("nfasolver", names);
        Assert.Contains("ssspsolver", names);
        Assert.Contains("spspsolver", names);
    }

    [Theory]
    [MemberData(nameof(TypedSolverNames))]
    public void Replay_OnDefaultInstance_AgreesWithSolveAndVerifier(string name) {
        Type solverType = ProblemProvider.Solvers[name];
        Type problemType = TypedInterface(solverType)!.GetGenericArguments()[0];
        var problem = (IProblem)Activator.CreateInstance(problemType)!;
        string instance = problem.defaultInstance;
        var solver = CreateSolver(solverType);
        using var quantum = FakeQuantumServer.Install(out _);   // the quantum solvers ask a server; never a real one here

        var withSteps = solver.Run(instance, withSteps: true);
        var withoutSteps = solver.Run(instance, withSteps: false);

        // (a) The answer does not depend on recording, and matches plain solve().
        Assert.Equal(solver.solve(instance), withSteps.Answer);
        Assert.Equal(withSteps.Answer, withoutSteps.Answer);
        Assert.Empty(withoutSteps.Steps);

        // The run reports the shape of its steps, and every step has that shape.
        Type shape = TypedInterface(solverType)!.GetGenericArguments()[1];
        Assert.Equal(shape, withSteps.StepShape);
        Assert.NotEmpty(withSteps.Steps);
        Assert.All(withSteps.Steps, s => Assert.IsType(typeof(SolverStep<>).MakeGenericType(shape), s));

        // (b) The last step is Done, and its Partial is the answer's shape.
        dynamic last = withSteps.Steps[^1];
        Assert.Equal(StepEvent.Done, (StepEvent)last.Event);
        Assert.Equal(1, withSteps.Steps.Count(s => ((dynamic)s).Event == StepEvent.Done));
        object finalPartial = last.Partial;
        Assert.Equal(ExpectedFinalPartial(finalPartial, withSteps.Answer, name, problem), finalPartial);

        // (c) Done.Ok agrees with the problem's own verifier on the returned answer.
        bool? ok = last.Ok;
        Assert.NotNull(ok);
        // "{}" is how the node-set solvers say "no answer"; the verifiers reject it or refuse to parse it, so it
        // counts as not verified without asking them (a vertex cover of size 3 may simply not exist, as with
        // the 2-approximation on the default Vertex Cover instance).
        bool noAnswer = finalPartial is NodeSet { Nodes.Length: 0 } or Groups { Of.Count: 0 } or Tour { Order.Length: 0 } or Assignment { Values.Count: 0 };
        bool verified = !noAnswer && problem.defaultVerifier.verify(instance, CertificateFrom(withSteps.Answer));
        Assert.Equal(verified, ok);
    }

    [Fact]
    public void GetSteps_OnConvertedSolver_StillReturnsTypedSteps() {
        var steps = ((ISolver)new API.Problems.P.P_DFA.Solvers.DFASolver()).GetSteps(new API.Problems.P.P_DFA.DFA().defaultInstance);
        Assert.NotEmpty(steps);
        Assert.IsType<SolverStep<ActiveStates>>(steps[0]);
    }

    [Fact]
    public void LegacySolver_RunKeepsUntypedSteps() {
        // A solver that has not been converted reports no shape and keeps the untyped steps its GetSteps returns. The untyped
        // solvers left in Redux (the quantum ones) record no steps, and the last untyped example used here was
        // typed (SSSP by #667, Pump Scheduling by #673, Convex Hull by #674), so this one is made up for the test.
        var legacy = (ISolver)new LegacyStepsSolver();
        string instance = new API.Problems.NPComplete.NPC_CLIQUE.CLIQUE().defaultInstance;
        var run = legacy.Run(instance, true);
        Assert.Null(run.StepShape);
        Assert.False(run.Incremental);
        Assert.Equal(["looked at a", "looked at b"], run.Steps);
        Assert.Equal("{a,b}", run.Answer);
        Assert.Empty(legacy.Run(instance, false).Steps);
    }

    // A solver written before typed steps: it implements only ISolver<T>, and GetSteps returns whatever objects it likes. A
    // struct, not a class, so that ProblemProvider (which registers every class implementing ISolver in every loaded assembly)
    // does not list it among Redux's solvers.
    private struct LegacyStepsSolver : ISolver<API.Problems.NPComplete.NPC_CLIQUE.CLIQUE> {
        public string solverName => "Legacy steps";
        public string solverDefinition => "Answers {a,b} and records two untyped steps.";
        public string source => "";
        public string sourceFile => "";
        public string[] contributors => [];
        public bool timerHasExpired { get; set; }
        public string solve(API.Problems.NPComplete.NPC_CLIQUE.CLIQUE problem) => "{a,b}";
        public List<object> GetSteps(API.Problems.NPComplete.NPC_CLIQUE.CLIQUE problem) => ["looked at a", "looked at b"];
    }

    [Fact]
    public void StepsFor_DropsStepsOnShapeMismatch_KeepsThemOnMatch() {
        object[] steps = [new SolverStep<ActiveStates>(new ActiveStates(["1"]), StepEvent.Done, [], "x") { Ok = true }];
        var typed = new SolveRun("a", steps, typeof(ActiveStates));
        var legacy = new SolveRun("a", ["legacy"], null);

        Assert.Single(typed.StepsFor(typeof(ActiveStates)));
        Assert.Empty(typed.StepsFor(typeof(NodeSet)));   // different typed shape
        Assert.Empty(typed.StepsFor(null));              // typed steps, legacy visualization
        Assert.Empty(legacy.StepsFor(typeof(ActiveStates))); // legacy steps, typed visualization
        Assert.Single(legacy.StepsFor(null));            // legacy with legacy keeps working
    }
}
