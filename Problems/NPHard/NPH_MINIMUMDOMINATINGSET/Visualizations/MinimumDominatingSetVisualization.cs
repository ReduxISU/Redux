using API.Interfaces;
using API.Interfaces.JSON_Objects;
using API.Interfaces.JSON_Objects.Graphs;
using API.Problems.NPHard.NPH_MINIMUMDOMINATINGSET.Solvers;

namespace API.Problems.NPHard.NPH_MINIMUMDOMINATINGSET.Visualizations;

[DefaultFor(typeof(MINIMUMDOMINATINGSET))]
class MinimumDominatingSetVisualization : IVisualization<MINIMUMDOMINATINGSET, API_GraphJSON>, IOptInVisualization {
    public string visualizationName { get; } = "Minimum Dominating Set Visualization";
    public string visualizationDefinition { get; } = "Draws the graph.";
    public string source { get; } = "";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Michael Trosper" };
    public VisualizationType visualizationType { get; } = VisualizationType.GraphD3;
    public ISolver solver { get; } = new MinimumDominatingSetBruteForce();

    public API_GraphJSON visualize(MINIMUMDOMINATINGSET problem) => problem.graph.ToAPIGraph();
}
