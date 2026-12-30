using API.Interfaces;
using API.Interfaces.JSON_Objects;
using API.Interfaces.Steps;
using API.Problems.NPHard.NPH_WEIGHTEDMINIMUMSETCOVER.Solvers;
using API.Problems.NPHard.NPH_WEIGHTEDMINIMUMSETCOVER.Verifiers;
using SPADE;

namespace API.Problems.NPHard.NPH_WEIGHTEDMINIMUMSETCOVER.Visualizations;

[DefaultFor(typeof(WEIGHTEDMINIMUMSETCOVER))]
internal sealed class WeightedMinimumSetCoverVisualization : IVisualization<WEIGHTEDMINIMUMSETCOVER, API_SET> {
    public string visualizationName { get; } = "Weighted Minimum Set Cover Visualization";
    public string visualizationDefinition { get; } = "Set-tree payload (U,S), retaining subset identifiers, contents and exact decimal weights. A feasible supplied solution appends its (selected identifiers,totalWeight) tuple and highlights selected subsets and covered elements; highlighting does not claim optimality. Greedy steps show partial selections and their cost, which need not yet cover U. Invalid certificates draw the original instance.";
    public string source { get; } = "Redux Set Cover API_SET visualization and ChosenSets solver steps.";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Corbin Hay" };
    public VisualizationType visualizationType { get; } = VisualizationType.SetD3;
    public ISolver solver { get; } = new WeightedMinimumSetCoverGreedySolver();
    Type? IVisualization.StepShape => typeof(ChosenSets);

    public API_SET visualize(WEIGHTEDMINIMUMSETCOVER problem) => Build(problem, null);

    public API_JSON SolvedVisualization(WEIGHTEDMINIMUMSETCOVER problem, string solution) {
        try {
            if (new WeightedMinimumSetCoverSolutionVerifier().verify(problem, solution)) {
                var parsed = WeightedMinimumSetCoverSolutionVerifier.ParseCertificate(problem, solution);
                return Build(problem, parsed.Identifiers.Select(problem.SubsetIndex).ToArray());
            }
        } catch (CertificateParseException) {
            // Like the weighted SAT/clique visualizers, do not highlight bad answers.
        }
        return visualize(problem);
    }

    public List<API_JSON> StepsVisualization(WEIGHTEDMINIMUMSETCOVER problem, List<object> steps) =>
        steps.OfType<SolverStep<ChosenSets>>().Select(step => {
            if (step.Event == StepEvent.Done && step.Ok != true) return (API_JSON)visualize(problem);
            int[] selected = step.Partial.Sets.Select(problem.SubsetIndex).ToArray();
            return selected.Any(i => i < 0) ? visualize(problem) : (API_JSON)Build(problem, selected);
        }).ToList();

    private static API_SET Build(WEIGHTEDMINIMUMSETCOVER problem, IReadOnlyList<int>? selected) {
        string compact = string.Concat(problem.instance.Where(c => !char.IsWhiteSpace(c)));
        if (selected is not null) compact = compact[..^1] + "," + problem.FormatCertificate(selected) + ")";
        var result = new API_SET(new UtilCollection(compact));
        if (selected is null) return result;
        var chosen = selected.ToHashSet();
        var covered = selected.SelectMany(i => problem.subsets[i].Elements).ToHashSet(StringComparer.Ordinal);
        foreach (API_UtilCollection element in result.data.list![0].list!)
            element.color = covered.Contains(element.value!) ? "Solution" : "Background";
        List<API_UtilCollection> triples = result.data.list[1].list!;
        for (int i = 0; i < triples.Count; i++) Color(triples[i], chosen.Contains(i) ? "Solution" : "Background");
        return result;
    }

    private static void Color(API_UtilCollection entry, string color) {
        entry.color = color;
        if (entry.list is not null)
            foreach (API_UtilCollection child in entry.list) Color(child, color);
    }
}
