using API.Interfaces;
using API.Interfaces.Graphs;
using API.Interfaces.JSON_Objects;
using SPADE;
using API.Problems.NPHard.NPH_MINIMUMSETCOVER.Solvers;

namespace API.Problems.NPHard.NPH_MINIMUMSETCOVER.Visualizations;

[DefaultFor(typeof(MINIMUMSETCOVER))]
class MinimumSetCoverVisualization : IVisualization<MINIMUMSETCOVER, API_SET>, IOptInVisualization {
    public string visualizationName { get; } = "Minimum Set Cover Visualization";
    public string visualizationDefinition { get; } = "Draws the universe and the collection of sets.";
    public string source { get; } = "";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Michael Trosper" };
    public VisualizationType visualizationType { get; } = VisualizationType.SetD3;
    public ISolver solver { get; } = new MinimumSetCoverBruteForce();

    public API_SET visualize(MINIMUMSETCOVER problem) => new API_SET(new UtilCollection(problem.instance)).UseBipartiteIds(problem.subsets);
}
