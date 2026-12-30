using System.Globalization;
using API.Interfaces;
using API.Interfaces.Graphs;
using API.Interfaces.JSON_Objects;
using API.Interfaces.JSON_Objects.Graphs;
using API.Interfaces.Steps;
using API.Problems.NPComplete.NPC_KERNEL.Solvers;

namespace API.Problems.NPComplete.NPC_KERNEL.Visualizations;

/// <summary>
/// Kernel as the Layered Graph picture (format=frames): the chosen vertices, the arrows that join two of them (which a kernel
/// may not have), and which of the other vertices have an arrow into the set (which every one of them needs), step by step for
/// the selected solver. The list format draws the graph, with the chosen vertices marked Solution. It is the problem's
/// default visualization.
/// </summary>
class KernelVisualization : IVisualization<KERNEL, API_GraphJSON>, ILayeredVisualization<KERNEL>, IOptInVisualization {
    public string visualizationName { get; } = "Kernel Visualization";
    public string visualizationDefinition { get; } = "Draws the directed graph in ranks, left to right, and shows the selected solver choosing the kernel. An arrow between two chosen vertices is marked as a conflict. A vertex outside the set is marked as covered when it has an arrow into the set, as every one of them must.";
    public string source { get; } = "";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Michael Trosper" };
    public VisualizationType visualizationType { get; } = VisualizationType.GraphD3;
    public ISolver solver { get; } = new KernelBruteForce();

    // The Layered Graph picture (format=frames only; /info keeps GraphD3). Implemented explicitly so it is not part of /info.
    Type? IVisualization.StepShape => typeof(NodeSet);
    LayeredSpec ILayeredVisualization<KERNEL>.Describe(KERNEL problem) => Spec(problem);

    /// <summary>The instance as the Layered Graph picture describes it.</summary>
    internal static LayeredSpec Spec(KERNEL problem) => new(
        problem.vertices.Select(Name).ToList(),
        problem.edges.Select(e => new LayeredEdgeInput(Name(e.u), Name(e.v))).ToList(),
        LayeredRule.Kernel);

    /// <summary>A vertex's name in the picture and in the solvers' steps.</summary>
    internal static string Name(int vertex) => vertex.ToString(CultureInfo.InvariantCulture);

    /// <summary>Why two chosen vertices with an arrow between them (or one with an arrow to itself) are no kernel, for a caption.</summary>
    internal static string Conflict(int u, int v) => u == v ? $"{u} has an arrow to itself" : $"the arrow {u} → {v} joins two chosen vertices";

    public KernelVisualization() { }

    public API_GraphJSON visualize(KERNEL problem) => problem.graph.ToAPIGraph();

    public API_JSON SolvedVisualization(KERNEL problem, string solution) {
        API_GraphJSON graph = problem.graph.ToAPIGraph();
        var kernel = ((NodeSet)LayeredFrames.ParseAnswer(Spec(problem), solution)).Nodes.ToHashSet();
        foreach (var node in graph.nodes)
            node.color = kernel.Contains(node.name) ? "Solution" : "Background";
        return graph;
    }
}
