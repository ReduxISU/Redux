using API.Interfaces;
using API.Interfaces.JSON_Objects;
using API.Interfaces.JSON_Objects.Graphs;
using API.Problems.NPHard.NPH_MAXIMUMINDEPENDENTSET.Solvers;

namespace API.Problems.NPHard.NPH_MAXIMUMINDEPENDENTSET.Visualizations;

[DefaultFor(typeof(MAXIMUMINDEPENDENTSET))]
class MaximumIndependentSetVisualization : IVisualization<MAXIMUMINDEPENDENTSET, API_GraphJSON>, IOptInVisualization {
    public string visualizationName { get; } = "Maximum Independent Set Visualization";
    public string visualizationDefinition { get; } = "Draws the graph.";
    public string source { get; } = "";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Michael Trosper" };
    public VisualizationType visualizationType { get; } = VisualizationType.GraphD3;
    public ISolver solver { get; } = new MaximumIndependentSetBruteForce();

    public API_GraphJSON visualize(MAXIMUMINDEPENDENTSET problem) => problem.graph.ToAPIGraph();
}
