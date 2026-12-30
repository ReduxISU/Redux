using API.Interfaces;
using API.Interfaces.JSON_Objects;
using API.Interfaces.JSON_Objects.Graphs;
using API.Problems.NPComplete.NPC_SUBGRAPHISOMORPHISM.Solvers;
using API.Problems.NPComplete.NPC_SUBGRAPHISOMORPHISM.Verifiers;

namespace API.Problems.NPComplete.NPC_SUBGRAPHISOMORPHISM.Visualizations;

/// <summary>
/// Draws G and H in one graph picture. G keeps its node names; H's nodes are drawn as "H:name", because the two graphs
/// may use the same names. The planned Two-Graph Mapping picture (#725) can replace it.
/// </summary>
[DefaultFor(typeof(SUBGRAPHISOMORPHISM))]
class SubgraphIsomorphismVisualization : IVisualization<SUBGRAPHISOMORPHISM, API_GraphJSON> {
    public string visualizationName { get; } = "Subgraph Isomorphism Visualization";
    public string visualizationDefinition { get; } = "Shows G and the pattern H, whose nodes are labeled H:name. When solved, the copy of H inside G is highlighted.";
    public string source { get; } = "";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Sabal Subedi" };
    public VisualizationType visualizationType { get; } = VisualizationType.GraphD3;
    public ISolver solver { get; } = new SubgraphIsomorphismUllmann();

    // --- Methods Including Constructors ---
    public SubgraphIsomorphismVisualization() { }

    public API_GraphJSON visualize(SUBGRAPHISOMORPHISM problem) {
        string prefix = PatternPrefix(problem);
        return new API_GraphJSON(
            problem.nodes.Concat(problem.patternNodes.Select(node => prefix + node)).ToList(),
            problem.edges.Concat(problem.patternEdges.Select(edge =>
                new KeyValuePair<string, string>(prefix + edge.Key, prefix + edge.Value))).ToList());
    }

    public API_JSON SolvedVisualization(SUBGRAPHISOMORPHISM problem, string solution) {
        API_GraphJSON picture = visualize(problem);
        // Only a correct matching is highlighted, so the picture never shows a copy of H that isn't there.
        try {
            if (!new SubgraphIsomorphismVerifier().verify(problem, solution)) return picture;
        } catch (CertificateParseException) {
            return picture;
        }

        string prefix = PatternPrefix(problem);
        var mapping = SubgraphIsomorphismVerifier.ParsePairs(solution).ToDictionary(pair => pair.Key, pair => pair.Value);
        HashSet<string> solved = mapping.SelectMany(pair => new[] { prefix + pair.Key, pair.Value }).ToHashSet();
        HashSet<(string, string)> solvedEdges = new();
        foreach (var (u, v) in problem.patternEdges) {
            solvedEdges.Add((prefix + u, prefix + v));
            solvedEdges.Add((mapping[u], mapping[v]));
            solvedEdges.Add((mapping[v], mapping[u]));
        }
        foreach (var node in picture.nodes) {
            node.color = solved.Contains(node.name) ? "Solution" : "Background";
        }
        foreach (var link in picture.links) {
            link.color = solvedEdges.Contains((link.source, link.target)) ? "Solution" : "Background";
        }
        return picture;
    }

    // "H:", with as many more H's as it takes for no node of G to start with it.
    private static string PatternPrefix(SUBGRAPHISOMORPHISM problem) {
        string prefix = "H:";
        while (problem.nodes.Any(node => node.StartsWith(prefix, StringComparison.Ordinal))) prefix = "H" + prefix;
        return prefix;
    }
}
