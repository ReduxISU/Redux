using API.Interfaces;
using API.Interfaces.JSON_Objects;
using API.Interfaces.Packing;
using API.Interfaces.Steps;
using API.Problems.NPHard.NPH_MAXIMUMVALUEKNAPSACK.Solvers;
using API.Problems.NPHard.NPH_MAXIMUMVALUEKNAPSACK.Verifiers;

namespace API.Problems.NPHard.NPH_MAXIMUMVALUEKNAPSACK.Visualizations;

/// <summary>
/// Maximum-Value 0-1 Knapsack as the Packing picture (format=frames): the items with their weights and values, the knapsack's
/// weight against W, and its value beside the best found so far, step by step for the selected solver. The list format draws the
/// set of items, the chosen ones marked Solution. It is the problem's default visualization.
/// </summary>
[DefaultFor(typeof(MAXIMUMVALUEKNAPSACK))]
internal sealed class MaximumValueKnapsackVisualization : IVisualization<MAXIMUMVALUEKNAPSACK, API_SET>, IMaxKnapsackVisualization<MAXIMUMVALUEKNAPSACK>, IOptInVisualization {
    public string visualizationName { get; } = "Maximum-Value 0-1 Knapsack Visualization";
    public string visualizationDefinition { get; } = "Draws the items with their weights and values, the knapsack's weight against W, and its value beside the best value found so far. It shows the selected solver choosing the items. Only the exact solvers' answers are sure to be the best.";
    public string source { get; } = "";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Michael Trosper" };
    public VisualizationType visualizationType { get; } = VisualizationType.SetD3;
    public ISolver solver { get; } = new MaximumValueKnapsackBruteForceSolver();

    // The Packing picture (format=frames only). Implemented explicitly so it is not part of /info.
    MaxKnapsackSpec IMaxKnapsackVisualization<MAXIMUMVALUEKNAPSACK>.Describe(MAXIMUMVALUEKNAPSACK problem) =>
        new(problem.items.Select(i => new MaxKnapsackItem(i.Weight, i.Value, Label(i))).ToList(), problem.capacity);
    BestSelection IMaxKnapsackVisualization<MAXIMUMVALUEKNAPSACK>.ParseAnswer(MAXIMUMVALUEKNAPSACK problem, string answer) => ParseAnswer(problem, answer);

    private static string Label(MaximumValueKnapsackItem item) => FormattableString.Invariant($"({item.Weight},{item.Value})");

    /// <summary>A certificate <c>({2,3},220)</c> as the items it chooses; none for text that is not a selection that fits.</summary>
    internal static BestSelection ParseAnswer(MAXIMUMVALUEKNAPSACK problem, string answer) {
        try {
            if (!new MaximumValueKnapsackSolutionVerifier().verify(problem, answer)) return new BestSelection([]);
            return new BestSelection(MaximumValueKnapsackSolutionVerifier.ParseCertificate(problem, answer).Indices.Select(i => (int)i - 1));
        } catch (CertificateParseException) {
            return new BestSelection([]);
        }
    }

    // Every item, in order, repeats included, with the Packing picture's item ids by position (I1, I2, ...).
    public API_SET visualize(MAXIMUMVALUEKNAPSACK problem) => API_SET.KeepingRepeats(problem.items.Select(Label).ToList()).UseItemIds();

    public API_JSON SolvedVisualization(MAXIMUMVALUEKNAPSACK problem, string solution) {
        API_SET set = visualize(problem);
        var list = set.data.list ?? [];
        foreach (int i in ParseAnswer(problem, solution).Current)
            if (i < list.Count)
                foreach (var number in list[i].list ?? []) number.color = "Solution";
        return set;
    }
}
