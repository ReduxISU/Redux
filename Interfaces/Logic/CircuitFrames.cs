using System.Text.Json.Serialization;
using API.Interfaces.Graphs;
using API.Interfaces.Steps;

namespace API.Interfaces.Logic;

// --- JSON shapes (explicit names so the contract does not depend on serializer naming options) ---

/// <summary>A gate: the wire it drives (which is also its id), its operator (<c>AND</c>, <c>OR</c>, <c>NOT</c>), and the wires it reads.</summary>
sealed record CircuitGateDto(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("op")] string Op,
    [property: JsonPropertyName("in")] IReadOnlyList<string> In);

/// <summary>The static part of a Boolean Circuit picture, sent once per response: the input wires, the gates in evaluation order, and the
/// output wire (a gate's, or an input's).</summary>
sealed record CircuitPayload(
    [property: JsonPropertyName("kind")] string Kind,
    [property: JsonPropertyName("inputs")] IReadOnlyList<string> Inputs,
    [property: JsonPropertyName("gates")] IReadOnlyList<CircuitGateDto> Gates,
    [property: JsonPropertyName("output")] string Output);

/// <summary>
/// One picture of the circuit.
/// <list type="bullet">
/// <item><c>values</c>: 0 or 1 for each wire whose value is known, by its input's or gate's name.</item>
/// <item><c>nodes</c>: the state of each input and gate whose state is not <see cref="PictureState.Background"/>.</item>
/// <item><c>edges</c>: the state of each connection into a gate (<c>{gate}.1</c>, <c>{gate}.2</c>) whose state is not Background.</item>
/// </list>
/// </summary>
sealed record CircuitFrame(
    [property: JsonPropertyName("event")] StepEvent Event,
    [property: JsonPropertyName("caption")] string Caption,
    [property: JsonPropertyName("focus")] string[] Focus,
    [property: JsonPropertyName("values")] IReadOnlyDictionary<string, int> Values,
    [property: JsonPropertyName("nodes")] IReadOnlyDictionary<string, StateRef> Nodes,
    [property: JsonPropertyName("edges")] IReadOnlyDictionary<string, StateRef> Edges) {
    /// <summary>The solver step this frame was drawn from (see <see cref="FramesResponse"/>, #895); null for an added frame. Always written.</summary>
    [JsonPropertyName("step")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? Step { get; init; }

    [JsonPropertyName("ok")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Ok { get; init; }
}

/// <summary>
/// Derives the Boolean Circuit picture (CircuitSAT) from (circuit, a step's <see cref="CircuitValues"/>, step event, focus).
/// Nothing here knows about a particular solver.
/// <para>
/// <b>Ids.</b> An input is its own name and a gate the name of the wire it drives; the instance gives every wire one name. The
/// connection to a gate's k-th input (from 1) is <c>{gate}.{k}</c>, so a gate that reads one wire twice has two.
/// </para>
/// <para>
/// <b>States</b> (#662). A wire's 0 or 1 is not a state: it is in <c>values</c>, and is drawn by the line's weight and dash.
/// </para>
/// <list type="bullet">
/// <item>The gate being evaluated (the focus of a Try) and the connections it reads are <c>ElementHighlight</c>.</item>
/// <item>The output is <c>Solution</c> once it is 1 in the confirmed answer: a correct Done, or the Accept that ends the run. In
/// any other Accept it is <c>Committed</c>.</item>
/// <item>The output is <c>Rejected</c> in a Reject (it came out 0), and when a Done with ok = false still has a value for it.</item>
/// <item>A run stopped by its time limit ends with a blank Done frame, ok = false (<see cref="StoppedFrame"/>).</item>
/// </list>
/// Covered, Blocked, False and Untraveled are not used.
/// </summary>
static class CircuitFrames {
    public const string Kind = "circuit";

    /// <summary>The id of the connection to a gate's input <paramref name="pin"/> (from 1).</summary>
    public static string EdgeId(string gate, int pin) => $"{gate}.{pin}";

    public static CircuitPayload Payload(BooleanCircuit circuit) => new(Kind, circuit.Inputs,
        circuit.Gates.Select(g => new CircuitGateDto(g.Output, Op(g.Kind), g.Inputs)).ToList(), circuit.Output);

    /// <summary>The operator as the picture and the captions write it: <c>AND</c>, <c>OR</c>, <c>NOT</c>.</summary>
    public static string Op(CircuitGateKind kind) => CircuitGate.Text(kind).ToUpperInvariant();

    /// <summary>The frame for one step. <paramref name="endsRun"/> is whether it is an Accept that ends the run
    /// (<see cref="GraphSubsetFrames.EndsRun"/>).</summary>
    public static CircuitFrame Frame(BooleanCircuit circuit, CircuitValues partial, StepEvent ev, string[] focus, string caption, bool? ok = null, bool endsRun = false) {
        var values = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (string wire in circuit.Wires)
            if (partial.Values.TryGetValue(wire, out bool value)) values[wire] = value ? 1 : 0;

        var nodes = new Dictionary<string, PictureState>(StringComparer.Ordinal);
        var edges = new Dictionary<string, PictureState>(StringComparer.Ordinal);
        if (ev is StepEvent.Try or StepEvent.Backtrack) {
            foreach (var gate in circuit.Gates.Where(g => focus.Contains(g.Output, StringComparer.Ordinal))) {
                GraphSubsetFrames.Raise(nodes, gate.Output, PictureState.ElementHighlight);
                for (int pin = 1; pin <= gate.Inputs.Count; pin++)
                    GraphSubsetFrames.Raise(edges, EdgeId(gate.Output, pin), PictureState.ElementHighlight);
            }
        } else if (values.ContainsKey(circuit.Output)) {
            GraphSubsetFrames.Raise(nodes, circuit.Output, ev == StepEvent.Reject
                ? PictureState.Rejected
                : GraphSubsetFrames.Picked(ev, incremental: false, endsRun, ok == true));
        }
        return new CircuitFrame(ev, caption, focus, values, GraphSubsetFrames.ToRefs(nodes), GraphSubsetFrames.ToRefs(edges)) { Ok = ok };
    }

    /// <summary>The blank Done frame, ok = false, that closes a run stopped by its time limit: no wire has a value.</summary>
    public static CircuitFrame StoppedFrame(string caption) =>
        new(StepEvent.Done, caption, [], new Dictionary<string, int>(), new SortedDictionary<string, StateRef>(StringComparer.Ordinal),
            new SortedDictionary<string, StateRef>(StringComparer.Ordinal)) { Ok = false };

    /// <summary>
    /// A certificate (<c>(x1:True,x2:False)</c>) as the value of every wire under it. An input it leaves out is False, as the
    /// verifier reads it. Text that is not an assignment of this circuit's inputs gives no values.
    /// </summary>
    public static CircuitValues ParseAnswer(BooleanCircuit circuit, string answer) {
        Dictionary<string, bool> given;
        try { given = TruthAssignment.Parse(answer); } catch (FormatException) { return new CircuitValues([]); }
        if (circuit.NotInputsMessage(given.Keys) != null) return new CircuitValues([]);
        return new CircuitValues(circuit.WireValues(circuit.Inputs.ToDictionary(i => i, i => given.GetValueOrDefault(i), StringComparer.Ordinal)));
    }

    /// <summary>
    /// The whole response: the payload, a frame per kept step, then a solved frame built from the answer unless the last step
    /// already is the Done step. A run stopped by its time limit ends with <see cref="StoppedFrame"/> instead, and its answer
    /// string (<see cref="SolveRun.TimedOutAnswer"/>) is never read.
    /// </summary>
    public static FramesResponse Build(BooleanCircuit circuit, SolveRun run, Func<string, bool> verifyAnswer) {
        var frames = new List<object>();
        SolverStep<CircuitValues>? last = null;
        foreach (var (step, endsRun, index) in GraphSubsetFrames.DrawnSteps<CircuitValues>(run)) {
            frames.Add((run.TimedOut && step.Event == StepEvent.Done
                ? StoppedFrame(step.Caption)
                : Frame(circuit, step.Partial, step.Event, step.Focus, step.Caption, step.Ok, endsRun)) with { Step = index });
            last = step;
        }
        if (run.TimedOut) {
            if (last is not { Event: StepEvent.Done }) frames.Add(StoppedFrame(GraphSubsetFrames.StoppedCaption));
        } else if (last is not { Event: StepEvent.Done }) {
            bool ok = verifyAnswer(run.Answer);
            frames.Add(Frame(circuit, ok ? ParseAnswer(circuit, run.Answer) : new CircuitValues([]), StepEvent.Done, [],
                ok ? $"The answer is {run.Answer}." : "No answer was found.", ok));
        }
        return new FramesResponse(nameof(VisualizationType.BooleanCircuit), Payload(circuit), frames);
    }
}

/// <summary>
/// A visualization for a problem drawn as the Boolean Circuit picture. The visualization declares only the circuit
/// (<see cref="Describe"/>); the frames hook then comes for free. Implement it explicitly so nothing new appears in /info.
/// Its steps are <see cref="CircuitValues"/> (<see cref="IVisualization.StepShape"/> is declared here), and an answer is an
/// assignment of the inputs in the SAT certificate format.
/// </summary>
interface ICircuitVisualization<TProblem> : IFramesVisualization where TProblem : IProblem {
    /// <summary>The steps this picture draws: <see cref="CircuitValues"/>. Declared here once, so a visualization of this type need not.</summary>
    Type? IVisualization.StepShape => typeof(CircuitValues);

    BooleanCircuit Describe(TProblem problem);

    FramesResponse IFramesVisualization.BuildFrames(string instance, SolveRun run) {
        TProblem problem = ParseGuard.CreateProblem<TProblem>(instance);
        return CircuitFrames.Build(Describe(problem), run, answer => {
            // The problem's own verifier decides; a certificate it cannot read is not correct.
            try { return problem.defaultVerifier.verify(instance, answer); } catch { return false; }
        });
    }
}
