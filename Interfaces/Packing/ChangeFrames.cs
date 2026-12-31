using System.Text.Json.Serialization;
using API.Interfaces.Graphs;
using API.Interfaces.Steps;

namespace API.Interfaces.Packing;

/// <summary>What a change-making problem hands the picture: its distinct coin values in instance order, the target and the most coins.</summary>
/// <param name="Coins">The distinct coin values, in instance order.</param>
/// <param name="Target">The amount X to make exactly.</param>
/// <param name="MostCoins">The most coins K the change may hold.</param>
sealed record ChangeSpec(IReadOnlyList<int> Coins, int Target, int MostCoins);

/// <summary>
/// The table of the fewest coins for each amount, in one frame. <c>best</c> has one entry per amount from 0 to the target: the
/// number of coins, <c>"inf"</c> when no coins add up to it, or null when it is not worked out. <c>cur</c> is the amount the step
/// is about, <c>reads</c> the smaller amounts it read, <c>pick</c> the one of them it kept, <c>path</c> the amounts the trace-back
/// has gone through (the target first), and <c>bad</c> the target when it turned out to be a "no".
/// </summary>
sealed record ChangeTable([property: JsonPropertyName("best")] IReadOnlyList<object?> Best) {
    [JsonPropertyName("cur")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Current { get; init; }

    [JsonPropertyName("reads")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<int>? Reads { get; init; }

    [JsonPropertyName("pick")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Pick { get; init; }

    [JsonPropertyName("path")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<int>? Path { get; init; }

    [JsonPropertyName("bad")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Bad { get; init; }
}

/// <summary>
/// The Packing picture of coins that can be used again and again (Change-Making, #1014), from (coins, target, most coins, a
/// step's <see cref="Change"/>, step event, focus). It is the Packing picture's payload and frames with three things added: each
/// coin is one item with a count (<see cref="PackingFrame.Counts"/>), the change is held to two lines (its amount, exactly the
/// target, and its number of coins, at most K), and the solver's table is drawn under it (<see cref="PackingFrame.Table"/>).
/// <para>
/// <b>States.</b> As in <see cref="PackingFrames"/>: a coin in the change is <c>Committed</c> until the run ends on it and
/// <c>Solution</c> in the confirmed answer, a coin left out of a correct answer <c>Untraveled</c>. The amount line is
/// <c>Covered</c> when it is hit exactly and <c>Rejected</c> when a finished change misses it; the coins line <c>Rejected</c> past
/// K and <c>Covered</c> while it holds something within K. The table's cells have no states of their own: the annotations of
/// <see cref="ChangeTable"/> say which is which, and the frontend draws them with the shared states' looks.
/// </para>
/// </summary>
static class ChangeFrames {
    public const string RuleName = "changeMaking";

    /// <summary>
    /// The largest target whose table is drawn, and whose every amount is a step. Every frame carries the whole table, so a
    /// longer one would make a huge response of a strip nobody could read; past it only the change is drawn.
    /// </summary>
    public const int LongestTable = 100;

    public static bool DrawsTable(int target) => target <= LongestTable;

    public static PackingPayload Payload(ChangeSpec spec) =>
        new(PackingFrames.Kind, RuleName,
            spec.Coins.Select((coin, i) => new PackingItemDto(PackingFrames.ItemId(i), PackingFrames.Num(coin), coin)).ToList(),
            [new PackingContainerDto(PackingFrames.ContainerId(0), "Amount") { Target = spec.Target, Measure = "amount" },
             new PackingContainerDto(PackingFrames.ContainerId(1), "Coins") { Limit = spec.MostCoins, Measure = "count" }],
            // Coins repeat, so their values' sum says nothing (and can pass int): the total is what the change must reach.
            spec.Target) {
            Table = DrawsTable(spec.Target) ? new ChangeTableSize(spec.Target + 1) : null,
        };

    /// <summary>The frame for one step (see <see cref="PackingFrames.Frame"/> for the parameters).</summary>
    public static PackingFrame Frame(ChangeSpec spec, Change partial, StepEvent ev, string[] focus, string caption, bool? ok = null, bool incremental = false, bool endsRun = false) {
        int[] counts = spec.Coins.Select((_, i) => i < partial.Counts.Length ? partial.Counts[i] : 0).ToArray();
        int amount = spec.Coins.Select((coin, i) => checked(coin * counts[i])).Sum();
        int used = counts.Sum();
        var items = new Dictionary<string, PictureState>(StringComparer.Ordinal);
        var lines = new Dictionary<string, PictureState>(StringComparer.Ordinal);

        var picked = GraphSubsetFrames.Picked(ev, incremental, endsRun, ok == true);
        for (int i = 0; i < counts.Length; i++) {
            if (counts[i] > 0) GraphSubsetFrames.Raise(items, PackingFrames.ItemId(i), picked);
            else if (ev == StepEvent.Done && ok == true) GraphSubsetFrames.Raise(items, PackingFrames.ItemId(i), PictureState.Untraveled);
        }
        if (amount == spec.Target) GraphSubsetFrames.Raise(lines, PackingFrames.ContainerId(0), PictureState.Covered);
        else if (ev == StepEvent.Done && used > 0 || amount > spec.Target) GraphSubsetFrames.Raise(lines, PackingFrames.ContainerId(0), PictureState.Rejected);
        if (used > spec.MostCoins) GraphSubsetFrames.Raise(lines, PackingFrames.ContainerId(1), PictureState.Rejected);
        else if (used > 0) GraphSubsetFrames.Raise(lines, PackingFrames.ContainerId(1), PictureState.Covered);

        var ids = new HashSet<string>(Enumerable.Range(0, counts.Length).Select(PackingFrames.ItemId), StringComparer.Ordinal);
        foreach (var id in focus)
            if (ids.Contains(id)) GraphSubsetFrames.Raise(items, id, incremental ? GraphSubsetFrames.FocusMark(ev) : PictureState.ElementHighlight);

        return new PackingFrame(ev, caption, focus, GraphSubsetFrames.ToRefs(items), GraphSubsetFrames.ToRefs(lines),
            counts.Select(c => c > 0 ? 0 : -1).ToArray(), [new PackingTotal(amount), new PackingTotal(used)]) {
            Counts = counts,
            Table = Table(spec, partial, noAnswer: ev == StepEvent.Done && ok != true),
            Ok = ok,
        };
    }

    private static ChangeTable? Table(ChangeSpec spec, Change partial, bool noAnswer) {
        if (!DrawsTable(spec.Target)) return null;
        var best = Enumerable.Range(0, spec.Target + 1)
            .Select(v => v < partial.Best.Length ? partial.Best[v] : null)
            .Select(b => b is null ? null : b == Change.CannotBeMade ? "inf" : (object)b.Value).ToList();
        return new ChangeTable(best) {
            Current = partial.Current,
            Reads = partial.Reads.Length > 0 ? partial.Reads : null,
            Pick = partial.Pick,
            Path = partial.Path.Length > 0 ? partial.Path : null,
            Bad = noAnswer && best[spec.Target] != null ? spec.Target : null,
        };
    }

    /// <summary>The frame that closes a run stopped by its time limit: nothing in the change, nothing worked out, nothing judged.</summary>
    public static PackingFrame StoppedFrame(ChangeSpec spec, string caption) =>
        Frame(spec, new Change([]), StepEvent.Done, [], caption, ok: false);

    /// <summary>The whole response (see <see cref="PackingFrames.Build"/>).</summary>
    public static FramesResponse Build(ChangeSpec spec, SolveRun run, Func<string, Change> parseAnswer, Func<string, bool> verifyAnswer) {
        var frames = new List<object>();
        SolverStep<Change>? last = null;
        foreach (var (step, endsRun, index) in GraphSubsetFrames.DrawnSteps<Change>(run)) {
            frames.Add((run.TimedOut && step.Event == StepEvent.Done
                ? StoppedFrame(spec, step.Caption)
                : Frame(spec, step.Partial, step.Event, step.Focus, step.Caption, step.Ok, run.Incremental, endsRun)) with { Step = index });
            last = step;
        }
        if (last is not { Event: StepEvent.Done }) {
            if (run.TimedOut) {
                frames.Add(StoppedFrame(spec, GraphSubsetFrames.StoppedCaption));
            } else {
                bool ok = verifyAnswer(run.Answer);
                frames.Add(Frame(spec, ok ? parseAnswer(run.Answer) : new Change([]), StepEvent.Done, [],
                    ok ? $"The answer is {run.Answer}." : "No answer was found.", ok));
            }
        }
        return new FramesResponse(nameof(VisualizationType.Packing), Payload(spec), frames);
    }
}

/// <summary>
/// A visualization for a problem of coins that can be used again and again, drawn as the Packing picture
/// (<see cref="ChangeFrames"/>). Implement members explicitly so nothing new appears in /info. Its steps are <see cref="Change"/>.
/// </summary>
interface IChangeVisualization<TProblem> : IFramesVisualization where TProblem : IProblem {
    /// <summary>The steps this picture draws. Declared here once, so a visualization of this type need not.</summary>
    Type? IVisualization.StepShape => typeof(Change);

    ChangeSpec Describe(TProblem problem);

    /// <summary>Reads a solver's answer string as change (used only when the run's steps cannot be drawn).</summary>
    Change ParseAnswer(TProblem problem, string answer);

    FramesResponse IFramesVisualization.BuildFrames(string instance, SolveRun run) {
        TProblem problem = ParseGuard.CreateProblem<TProblem>(instance);
        return ChangeFrames.Build(Describe(problem), run,
            answer => ParseAnswer(problem, answer),
            answer => {
                // The problem's own verifier decides; a certificate it cannot read is not correct.
                try { return problem.defaultVerifier.verify(instance, answer); } catch { return false; }
            });
    }
}
