using System.Globalization;
using System.Numerics;
using API.Interfaces.Packing;
using API.Interfaces.Steps;

namespace API.Problems.NPHard.NPH_MAXIMUMVALUEKNAPSACK;

/// <summary>
/// What the three Maximum-Value Knapsack solvers share when they record their steps: how a step is shown and how captions name
/// items. Selections are the solvers' own lists of 1-based item indices. The caption helpers are only called for a step that is
/// kept, so they cost nothing with recording off.
/// </summary>
static class MaximumValueKnapsackSteps {
    /// <summary>What a step is about: the set looked at, the best set so far (null for none yet) and its value, the most this
    /// branch can still reach (Branch and Bound), and the item under test (0 for none).</summary>
    public readonly record struct State(IReadOnlyList<int> Current, IReadOnlyList<int>? Best = null, long? BestValue = null, long? Bound = null, int Testing = 0);

    // A caption names at most this many items; the rest are counted.
    private const int MostNamed = 20;
    private const int MostSorted = 6;

    public static RunSteps<State, BestSelection> New(StepRecorder<BestSelection> rec) => new(rec,
        partial: s => new BestSelection(Positions(s.Current), s.Best == null ? null : Positions(s.Best), s.BestValue) { Bound = s.Bound },
        focus: s => s.Testing == 0 ? [] : [PackingFrames.ItemId(s.Testing - 1)]);

    /// <summary>The answer, as the Done step shows it.</summary>
    public static BestSelection Answer(IReadOnlyList<int> selected) => new(Positions(selected));

    private static IEnumerable<int> Positions(IReadOnlyList<int> indices) => indices.Select(i => i - 1);

    /// <summary>"no items", "item 2", "items 1, 2 and 3", in ascending order.</summary>
    public static string Items(IReadOnlyList<int> indices) =>
        indices.Count == 0 ? "no items"
        : $"{(indices.Count == 1 ? "item" : "items")} {Words.List(indices.Order().Select(i => i.ToString(CultureInfo.InvariantCulture)).ToList(), MostNamed)}";

    /// <summary>The same at the start of a sentence.</summary>
    public static string ItemsStart(IReadOnlyList<int> indices) => Capital(Items(indices));

    /// <summary>"item 2 (20, 100)": an item with its weight and value.</summary>
    public static string Item(MaximumValueKnapsackItem item) => $"item {item.Index} ({Words.Number(item.Weight)}, {Words.Number(item.Value)})";

    public static string Capital(string text) => char.ToUpperInvariant(text[0]) + text[1..];

    /// <summary>What a set weighs. The sum of 64-bit weights can pass a long.</summary>
    public static string Weight(MAXIMUMVALUEKNAPSACK problem, IReadOnlyList<int> selected) =>
        Words.Number(selected.Aggregate(BigInteger.Zero, (sum, i) => sum + problem.items[i - 1].Weight));

    /// <summary>
    /// The step before Branch and Bound and Modified Greedy start: the items in the order they are taken, and those the solver
    /// has already decided on (worth something and weightless, worth nothing, or too heavy on their own).
    /// </summary>
    public static string Sorted(MAXIMUMVALUEKNAPSACK problem, IReadOnlyList<MaximumValueKnapsackItem> priority) {
        var parts = new List<string> {
            priority.Count == 0 ? "No item with a weight both fits and is worth something."
            : $"Sort by value per unit of weight: {string.Join(", ", priority.Take(MostSorted).Select(i => $"item {i.Index} ({PerUnit(i)})"))}{(priority.Count > MostSorted ? $" and {priority.Count - MostSorted} more" : "")}.",
        };
        Add(i => i.Value > 0 && i.Weight == 0, "weighs nothing, so it is always taken", "weigh nothing, so they are always taken");
        Add(i => i.Value == 0, "is worth nothing, so it is never taken", "are worth nothing, so they are never taken");
        Add(i => i.Value > 0 && i.Weight > problem.capacity, "is heavier than the whole knapsack", "are each heavier than the whole knapsack");
        return string.Join(" ", parts);

        void Add(Func<MaximumValueKnapsackItem, bool> which, string one, string many) {
            var found = problem.items.Where(which).Select(i => i.Index).ToList();
            if (found.Count > 0) parts.Add($"{ItemsStart(found)} {(found.Count == 1 ? one : many)}.");
        }
    }

    private static string PerUnit(MaximumValueKnapsackItem item) {
        double density = (double)item.Value / item.Weight;
        return density < 0.01 ? "under 0.01" : density.ToString("#,0.##", CultureInfo.InvariantCulture);
    }
}
