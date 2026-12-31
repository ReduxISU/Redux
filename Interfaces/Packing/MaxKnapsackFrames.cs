using System.Text.Json.Serialization;
using API.Interfaces.Graphs;
using API.Interfaces.Steps;

namespace API.Interfaces.Packing;

/// <summary>One item of a maximum-value knapsack: its weight, its value and how the instance writes it (<c>(10,60)</c>).</summary>
sealed record MaxKnapsackItem(long Weight, long Value, string Label);

/// <summary>What a maximum-value knapsack problem hands the picture: its items in instance order and the weight limit W.</summary>
sealed record MaxKnapsackSpec(IReadOnlyList<MaxKnapsackItem> Items, long Limit);

// --- JSON shapes: the Packing picture's, with room for 64-bit numbers. ---
// Amounts are decimals: a sum of 64-bit weights can pass a long, and a decimal is still written as a plain JSON number, which is
// what the picture's bars are measured with. The exact numbers are in the labels and the captions.

/// <summary>An item: its id (<c>I1</c>), its 1-based <c>index</c> (the certificate names items by it), label, weight and value.</summary>
sealed record MaxKnapsackItemDto(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("index")] int Index,
    [property: JsonPropertyName("label")] string Label,
    [property: JsonPropertyName("size")] decimal Size,
    [property: JsonPropertyName("value")] decimal Value);

/// <summary>The one container, held to its weight limit. Its value has no line to reach: the most is what is asked for.</summary>
sealed record MaxKnapsackContainerDto(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("label")] string Label,
    [property: JsonPropertyName("limit")] decimal Limit);

/// <summary>The static part of the picture. <c>total</c> is the sum of every item's weight.</summary>
sealed record MaxKnapsackPayload(
    [property: JsonPropertyName("kind")] string Kind,
    [property: JsonPropertyName("rule")] string Rule,
    [property: JsonPropertyName("items")] IReadOnlyList<MaxKnapsackItemDto> Items,
    [property: JsonPropertyName("containers")] IReadOnlyList<MaxKnapsackContainerDto> Containers,
    [property: JsonPropertyName("total")] decimal Total);

/// <summary>What the set being looked at weighs and is worth.</summary>
sealed record MaxKnapsackTotal(
    [property: JsonPropertyName("size")] decimal Size,
    [property: JsonPropertyName("value")] decimal Value);

/// <summary>
/// One picture of the search: a Packing frame (<c>assign</c> and <c>totals</c> are of the set being looked at) with the best set
/// found so far (<c>best</c>, the same shape as <c>assign</c>), its value, and Branch and Bound's <c>bound</c>. The three are
/// missing when a step has none, and in the Done frame, whose set is the answer.
/// </summary>
sealed record MaxKnapsackFrame(
    [property: JsonPropertyName("event")] StepEvent Event,
    [property: JsonPropertyName("caption")] string Caption,
    [property: JsonPropertyName("focus")] string[] Focus,
    [property: JsonPropertyName("items")] IReadOnlyDictionary<string, StateRef> Items,
    [property: JsonPropertyName("containers")] IReadOnlyDictionary<string, StateRef> Containers,
    [property: JsonPropertyName("assign")] IReadOnlyList<int> Assign,
    [property: JsonPropertyName("totals")] IReadOnlyList<MaxKnapsackTotal> Totals) {
    /// <summary>The solver step this frame was drawn from (see <see cref="FramesResponse"/>, #895); null for an added frame. Always written.</summary>
    [JsonPropertyName("step")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int? Step { get; init; }

    [JsonPropertyName("best")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<int>? Best { get; init; }

    [JsonPropertyName("bestValue")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? BestValue { get; init; }

    [JsonPropertyName("bound")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? Bound { get; init; }

    [JsonPropertyName("ok")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Ok { get; init; }
}

/// <summary>
/// The Packing picture of a knapsack that asks for the most value (Maximum-Value 0-1 Knapsack, #1059), from (items, W, a step's
/// <see cref="BestSelection"/>, step event, focus). It has one container with a weight limit and no value goal, and each frame
/// carries two sets: the one being looked at and the best one so far.
/// <para>
/// <b>States.</b> An item in the set being looked at is <c>ElementHighlight</c>, one only in the best set <c>Committed</c>. When the
/// two sets are the same, its items are <c>Committed</c>. The focus is the item under test: <c>Rejected</c> in a Reject step that
/// leaves it out (it doesn't fit), else <c>ElementHighlight</c>. In the confirmed answer (Done, ok = true) its items are
/// <c>Solution</c> and the rest <c>Untraveled</c>. The knapsack is <c>Rejected</c> over W, else <c>Covered</c>. What an incremental
/// run keeps is told by <c>best</c>, so the states are the same for every solver.
/// </para>
/// </summary>
static class MaxKnapsackFrames {
    public const string RuleName = "maxValueKnapsack";

    public static MaxKnapsackPayload Payload(MaxKnapsackSpec spec) =>
        new(PackingFrames.Kind, RuleName,
            spec.Items.Select((item, i) => new MaxKnapsackItemDto(PackingFrames.ItemId(i), i + 1, item.Label, item.Weight, item.Value)).ToList(),
            [new MaxKnapsackContainerDto(PackingFrames.ContainerId(0), "Knapsack", spec.Limit)],
            spec.Items.Sum(i => (decimal)i.Weight));

    // A set as the picture sends it: 0 (in the knapsack) or -1 (left out) for each item.
    private static int[] AssignOf(MaxKnapsackSpec spec, IEnumerable<int> set) {
        var assign = Enumerable.Repeat(-1, spec.Items.Count).ToArray();
        foreach (int i in set) assign[i] = 0;
        return assign;
    }

    /// <summary>The frame for one step.</summary>
    public static MaxKnapsackFrame Frame(MaxKnapsackSpec spec, BestSelection partial, StepEvent ev, string[] focus, string caption, bool? ok = null) {
        int[] assign = AssignOf(spec, partial.Current);
        int[]? best = partial.Best == null ? null : AssignOf(spec, partial.Best);
        var total = new MaxKnapsackTotal(partial.Current.Sum(i => (decimal)spec.Items[i].Weight), partial.Current.Sum(i => (decimal)spec.Items[i].Value));
        bool same = best != null && assign.SequenceEqual(best);

        PictureState StateOf(int i) {
            bool current = assign[i] == 0;
            if (ev == StepEvent.Done) {
                if (current) return ok == true ? PictureState.Solution : PictureState.Rejected;
                return ok == true ? PictureState.Untraveled : PictureState.Background;
            }
            if (focus.Contains(PackingFrames.ItemId(i)))
                return ev == StepEvent.Reject && !current ? PictureState.Rejected : PictureState.ElementHighlight;
            if (current) return same ? PictureState.Committed : PictureState.ElementHighlight;
            return best?[i] == 0 ? PictureState.Committed : PictureState.Background;
        }
        var items = new Dictionary<string, PictureState>(StringComparer.Ordinal);
        for (int i = 0; i < assign.Length; i++) GraphSubsetFrames.Raise(items, PackingFrames.ItemId(i), StateOf(i));
        var box = new Dictionary<string, PictureState>(StringComparer.Ordinal);
        GraphSubsetFrames.Raise(box, PackingFrames.ContainerId(0), total.Size > spec.Limit ? PictureState.Rejected : PictureState.Covered);

        return new MaxKnapsackFrame(ev, caption, focus, GraphSubsetFrames.ToRefs(items), GraphSubsetFrames.ToRefs(box), assign, [total]) {
            Best = best,
            BestValue = partial.BestValue,
            Bound = partial.Bound,
            Ok = ok,
        };
    }

    /// <summary>The frame that closes a run stopped by its time limit: nothing in the knapsack and nothing judged.</summary>
    public static MaxKnapsackFrame StoppedFrame(MaxKnapsackSpec spec, string caption) =>
        Frame(spec, new BestSelection([]), StepEvent.Done, [], caption, ok: false) with {
            Containers = new SortedDictionary<string, StateRef>(StringComparer.Ordinal),
        };

    /// <summary>The whole response (see <see cref="PackingFrames.Build"/>).</summary>
    public static FramesResponse Build(MaxKnapsackSpec spec, SolveRun run, Func<string, BestSelection> parseAnswer, Func<string, bool> verifyAnswer) {
        var frames = new List<object>();
        SolverStep<BestSelection>? last = null;
        foreach (var (step, _, index) in GraphSubsetFrames.DrawnSteps<BestSelection>(run)) {
            frames.Add((run.TimedOut && step.Event == StepEvent.Done
                ? StoppedFrame(spec, step.Caption)
                : Frame(spec, step.Partial, step.Event, step.Focus, step.Caption, step.Ok)) with { Step = index });
            last = step;
        }
        if (last is not { Event: StepEvent.Done }) {
            if (run.TimedOut) {
                frames.Add(StoppedFrame(spec, GraphSubsetFrames.StoppedCaption));
            } else {
                bool ok = verifyAnswer(run.Answer);
                frames.Add(Frame(spec, ok ? parseAnswer(run.Answer) : new BestSelection([]), StepEvent.Done, [],
                    ok ? $"The answer is {run.Answer}." : "No answer was found.", ok));
            }
        }
        return new FramesResponse(nameof(VisualizationType.Packing), Payload(spec), frames);
    }
}

/// <summary>
/// A visualization for a knapsack problem that asks for the most value, drawn as the Packing picture
/// (<see cref="MaxKnapsackFrames"/>). Implement members explicitly so nothing new appears in /info. Its steps are
/// <see cref="BestSelection"/>.
/// </summary>
interface IMaxKnapsackVisualization<TProblem> : IFramesVisualization where TProblem : IProblem {
    /// <summary>The steps this picture draws. Declared here once, so a visualization of this type need not.</summary>
    Type? IVisualization.StepShape => typeof(BestSelection);

    MaxKnapsackSpec Describe(TProblem problem);

    /// <summary>Reads a solver's answer string as the chosen set (used only when the run's steps cannot be drawn).</summary>
    BestSelection ParseAnswer(TProblem problem, string answer);

    FramesResponse IFramesVisualization.BuildFrames(string instance, SolveRun run) {
        TProblem problem = ParseGuard.CreateProblem<TProblem>(instance);
        return MaxKnapsackFrames.Build(Describe(problem), run,
            answer => ParseAnswer(problem, answer),
            answer => {
                // The problem's own verifier decides; a certificate it cannot read is not correct.
                try { return problem.defaultVerifier.verify(instance, answer); } catch { return false; }
            });
    }
}
