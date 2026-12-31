using System.Net;
using System.Text;
using System.Text.Json;
using API.Interfaces;
using API.Interfaces.Graphs;
using API.Interfaces.JSON_Objects.Graphs;
using API.Interfaces.Logic;
using API.Interfaces.Steps;
using API.Problems.NPComplete.NPC_CIRCUITSAT;
using API.Problems.NPComplete.NPC_CIRCUITSAT.Solvers;
using API.Problems.NPComplete.NPC_CIRCUITSAT.Verifiers;
using API.Problems.NPComplete.NPC_CIRCUITSAT.Visualizations;
using Xunit;

namespace redux_tests;
#pragma warning disable CS1591

// CircuitSAT's Boolean Circuit picture (#1056): the payload, what each state means, the brute force's steps, and what the endpoint
// sends.
public class CircuitSatPicture_Tests : IClassFixture<AppFactory> {
    private const string Default = "({x1,x2,x3},((g1,and,x1,x2),(g2,not,x3),(g3,or,g1,g2)),g3)";
    private const string Unsatisfiable = "({x1},((g1,not,x1),(g2,and,x1,g1)),g2)";
    private const string Late = "({x1,x2},((g1,and,x1,x2)),g1)";

    private readonly HttpClient _client;

    public CircuitSatPicture_Tests(AppFactory factory) {
        _client = factory.CreateClient();
    }

    private static List<SolverStep<CircuitValues>> Steps(string instance) =>
        ((ISolver)new CircuitSatBruteForceSolver()).Run(instance, withSteps: true).Steps.Cast<SolverStep<CircuitValues>>().ToList();

    private static CircuitValues Values(params (string Wire, bool Value)[] values) => new(values.Select(v => KeyValuePair.Create(v.Wire, v.Value)));

    private static readonly BooleanCircuit Circuit = CircuitParser.Parse(Default);
    private static readonly CircuitValues All = Values(("x1", false), ("x2", false), ("x3", false), ("g1", false), ("g2", true), ("g3", true));

    private static Dictionary<string, PictureState> States(IReadOnlyDictionary<string, StateRef> refs) => refs.ToDictionary(p => p.Key, p => p.Value.State);

    // ---- The payload and the states ----

    [Fact]
    public void Payload_IsTheCircuit_GateByGate() {
        var json = JsonSerializer.Serialize(CircuitFrames.Payload(Circuit));
        Assert.Equal("""{"kind":"circuit","inputs":["x1","x2","x3"],"gates":[{"name":"g1","op":"AND","in":["x1","x2"]},{"name":"g2","op":"NOT","in":["x3"]},{"name":"g3","op":"OR","in":["g1","g2"]}],"output":"g3"}""", json);
    }

    [Fact]
    public void EvaluatingAGate_HighlightsIt_AndTheConnectionsItReads() {
        var frame = CircuitFrames.Frame(Circuit, All, StepEvent.Try, ["g3"], "");
        Assert.Equal(new() { ["g3"] = PictureState.ElementHighlight }, States(frame.Nodes));
        Assert.Equal(new() { ["g3.1"] = PictureState.ElementHighlight, ["g3.2"] = PictureState.ElementHighlight }, States(frame.Edges));
        Assert.Equal(new Dictionary<string, int> { ["x1"] = 0, ["x2"] = 0, ["x3"] = 0, ["g1"] = 0, ["g2"] = 1, ["g3"] = 1 }, frame.Values);
    }

    [Theory]
    [InlineData("Reject", false, null, "Rejected")]
    [InlineData("Accept", true, null, "Solution")]
    [InlineData("Accept", false, null, "Committed")]
    [InlineData("Done", false, true, "Solution")]
    [InlineData("Done", false, false, "Rejected")]
    public void TheOutput_SaysHowTheAssignmentDid(string ev, bool endsRun, bool? ok, string state) {
        var frame = CircuitFrames.Frame(Circuit, All, Enum.Parse<StepEvent>(ev), ["g3"], "", ok, endsRun);
        Assert.Equal(new() { ["g3"] = Enum.Parse<PictureState>(state) }, States(frame.Nodes));
        Assert.Empty(frame.Edges);
    }

    [Fact]
    public void AGateThatReadsOneWireTwice_HasTwoConnections() {
        var circuit = CircuitParser.Parse("({a},((g,and,a,a)),g)");
        var frame = CircuitFrames.Frame(circuit, Values(("a", true), ("g", true)), StepEvent.Try, ["g"], "");
        Assert.Equal(["g.1", "g.2"], frame.Edges.Keys.Order());
    }

    [Theory]
    [InlineData("(x1:True,x2:True,x3:False)", 6)]
    [InlineData("(x1:True)", 6)] // the verifier reads x2 and x3 as False
    [InlineData("(g1:True)", 0)]
    [InlineData("No solution exists", 0)]
    [InlineData("nonsense", 0)]
    [InlineData("", 0)]
    public void AnAnswer_GivesEveryWireAValue_OrNone(string answer, int wires) {
        Assert.Equal(wires, CircuitFrames.ParseAnswer(Circuit, answer).Values.Count);
    }

    [Fact]
    public void CircuitValues_HasValueEquality() {
        Assert.Equal(Values(("a", true), ("b", false)), Values(("b", false), ("a", true)));
        Assert.Equal(Values(("a", true), ("b", false)).GetHashCode(), Values(("b", false), ("a", true)).GetHashCode());
        Assert.NotEqual(Values(("a", true)), Values(("a", false)));
        Assert.NotEqual(Values(("a", true)), Values(("a", true), ("b", false)));
        Assert.Equal(Values(), Shapes.EmptyAnswer(typeof(CircuitValues)));
    }

    // ---- The steps ----

    [Fact]
    public void Steps_TryAnAssignment_ThenEvaluateItGateByGate() {
        Assert.Equal([
            (StepEvent.Try, "Try x1 = 0, x2 = 0, x3 = 0."),
            (StepEvent.Try, "Evaluate g1, the AND of x1 = 0 and x2 = 0: it gives 0."),
            (StepEvent.Try, "Evaluate g2, the NOT of x3 = 0: it gives 1."),
            (StepEvent.Try, "Evaluate g3, the OR of g1 = 0 and g2 = 1: it gives 1."),
            (StepEvent.Accept, "The output g3 is 1, so this assignment works."),
            (StepEvent.Done, "With x1 = 0, x2 = 0, x3 = 0, the output g3 is 1, so the circuit is satisfiable. Found on try 1."),
        ], Steps(Default).Select(s => (s.Event, s.Caption)));
        Assert.Equal([3, 4, 5, 6, 6, 6], Steps(Default).Select(s => s.Partial.Values.Count));
    }

    [Fact]
    public void Steps_OfAnUnsatisfiableCircuit_RejectEveryAssignment() {
        var steps = Steps(Unsatisfiable);
        Assert.Equal(2, steps.Count(s => s.Event == StepEvent.Reject));
        Assert.Equal("The output g2 is 0, so this assignment fails.", steps.First(s => s.Event == StepEvent.Reject).Caption);
        Assert.Equal("None of the 2 assignments makes the output g2 1, so no solution exists.", steps[^1].Caption);
        Assert.False(steps[^1].Ok);
        Assert.Empty(steps[^1].Partial.Values);
    }

    [Fact]
    public void ACircuitWithNoGates_IsJudgedByItsInput() {
        var steps = Steps("({x1},(),x1)");
        Assert.Equal([StepEvent.Try, StepEvent.Reject, StepEvent.Try, StepEvent.Accept, StepEvent.Done], steps.Select(s => s.Event));
    }

    // Random circuits: the answer is the first satisfying assignment, counting up from all False, with and without steps.
    [Fact]
    public void Answers_AreTheFirstAssignmentThatWorks_OnRandomCircuits() {
        var random = new Random(1056);
        var verifier = new CircuitSatVerifier();
        int satisfiable = 0;
        for (int round = 0; round < 400; round++) {
            var inputs = Enumerable.Range(1, random.Next(1, 6)).Select(i => $"x{i}").ToList();
            var wires = inputs.ToList();
            var gates = new List<string>();
            for (int g = 1; g <= random.Next(0, 8); g++) {
                string In() => wires[random.Next(wires.Count)];
                gates.Add(random.Next(3) switch { 0 => $"(g{g},not,{In()})", 1 => $"(g{g},and,{In()},{In()})", _ => $"(g{g},or,{In()},{In()})" });
                wires.Add($"g{g}");
            }
            string instance = $"({{{string.Join(",", inputs)}}},({string.Join(",", gates)}),{wires[random.Next(wires.Count)]})";
            var problem = new CIRCUITSAT(instance);
            string expected = "No solution exists";
            for (int mask = 0; mask < 1 << inputs.Count; mask++) {
                string candidate = "(" + string.Join(",", inputs.Select((x, i) => $"{x}:{(mask >> (inputs.Count - 1 - i) & 1) == 1}")) + ")";
                if (!verifier.verify(problem, candidate)) continue;
                expected = candidate;
                satisfiable++;
                break;
            }
            Assert.Equal(expected, new CircuitSatBruteForceSolver().solve(problem));
            Assert.Equal(expected, ((ISolver)new CircuitSatBruteForceSolver()).Run(instance, withSteps: true).Answer);
        }
        Assert.InRange(satisfiable, 100, 399);
    }

    // ---- What the endpoint sends ----

    [Theory]
    [InlineData(Default, true)]
    [InlineData(Unsatisfiable, false)]
    [InlineData(Late, true)]
    [InlineData("({x1},(),x1)", true)]
    [InlineData("({a,b},((g,OR,a,a)),b)", true)]
    public async Task Frames_FollowTheRun_AndEndOnTheAnswer(string instance, bool satisfiable) {
        var content = new StringContent(JsonSerializer.Serialize(instance), Encoding.UTF8, "application/json");
        var response = await _client.PostAsync("/ProblemProvider/visualize?visualization=circuitsatvisualization&format=frames&solver=circuitsatbruteforcesolver", content, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var root = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement;
        Assert.Equal("BooleanCircuit", root.GetProperty("type").GetString());
        var circuit = CircuitParser.Parse(instance);
        Assert.Equal(circuit.Inputs, root.GetProperty("payload").GetProperty("inputs").EnumerateArray().Select(i => i.GetString()));

        var frames = root.GetProperty("frames").EnumerateArray().ToList();
        Assert.Equal(Steps(instance).Select(s => s.Caption), frames.Select(f => f.GetProperty("caption").GetString()));
        foreach (var f in frames.Where(f => f.GetProperty("values").EnumerateObject().Count() == circuit.Wires.Count)) {
            // Every full frame is a correct evaluation of its own inputs.
            var values = f.GetProperty("values").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetInt32() == 1);
            Assert.Equal(circuit.WireValues(values), values);
        }
        Assert.Equal(satisfiable, frames[^1].GetProperty("ok").GetBoolean());
        Assert.Equal(satisfiable ? circuit.Wires.Count : 0, frames[^1].GetProperty("values").EnumerateObject().Count());
        if (satisfiable) Assert.Equal("Solution", frames[^1].GetProperty("nodes").GetProperty(circuit.Output).GetProperty("state").GetString());
    }

    // ---- The list format, and what Redux_GUI, which cannot draw this picture, is told ----

    [Fact]
    public void ListFormat_DrawsTheWires_AndMarksTheInputsSetToTrue() {
        var vis = new CircuitSatVisualization();
        var graph = (API_GraphJSON)vis.SolvedVisualization(new CIRCUITSAT(), "(x1:True,x2:True,x3:False)");
        Assert.Equal(["x1", "x2", "x3", "g1", "g2", "g3"], graph.nodes.Select(n => n.name));
        Assert.Equal(["x1", "x2"], graph.nodes.Where(n => n.color == "Solution").Select(n => n.name));
        Assert.Equal(5, graph.links.Count);
    }

    [Theory]
    [InlineData("", "DummyVisualization")]
    [InlineData("&includePictures=true", "CircuitSatVisualization")]
    public async Task Info_OffersThePictureOnlyToAClientThatAsks(string query, string sourceFile) {
        var body = await _client.GetStringAsync($"/ProblemProvider/info?interface=circuitsat{query}", TestContext.Current.CancellationToken);
        Assert.Contains(sourceFile, JsonDocument.Parse(body).RootElement.GetProperty("defaultVisualization").GetProperty("sourceFile").GetString());
    }
}
