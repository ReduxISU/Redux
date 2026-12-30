using API.Interfaces;
using SPADE;

namespace API.Problems.NPComplete.NPC_SUBGRAPHISOMORPHISM;

/// <summary>
/// Subgraph Isomorphism: does G contain a copy of the pattern graph H? The copy need not be induced: G may have more
/// edges between the matched nodes than H does.
/// </summary>
class SUBGRAPHISOMORPHISM : IProblem {

    // --- Fields ---
    public string problemName { get; } = "Subgraph Isomorphism";
    public string problemLink { get; } = "https://en.wikipedia.org/wiki/Subgraph_isomorphism_problem";
    public string formalDefinition { get; } = "Subgraph Isomorphism = {<G, H> | G is a graph that contains a subgraph isomorphic to H}";
    public string problemDefinition { get; } = "Given two undirected graphs G and H, the subgraph isomorphism problem asks whether H can be found inside G: whether each node of H can be matched to a different node of G so that every edge of H lands on an edge of G. G may have extra edges between the matched nodes.";
    public string inputDescription { get; } = "G, the graph to search in, and H, the pattern graph to find";
    public string outputDescription { get; } = "True or False, whether G contains a subgraph isomorphic to H";
    public string source { get; } = "Cook, Stephen A. The complexity of theorem-proving procedures. Proceedings of the Third Annual ACM Symposium on Theory of Computing (STOC), 1971. 151-158.";
    public string sourceLink { get; } = "https://doi.org/10.1145/800157.805047";
    public string sourceFile { get; } = SourceFile.Path();
    // G = (N,E) and H = (M,F).
    public const string InstanceGrammar = "{((N,E),(M,F)) | N is set, E subset N unorderedcross N, M is set, F subset M unorderedcross M}";
    private static readonly string _defaultInstance = "(({a,b,c,d,e,f},{{a,b},{a,c},{b,c},{c,e},{b,d},{d,e},{e,f}}),({W,X,Y,Z},{{W,X},{W,Z},{X,Y},{Y,Z}}))";
    public string defaultInstance { get; } = _defaultInstance;
    public string instanceFormat { get; } = $"Format: {InstanceGrammar} Example: {_defaultInstance}. G = (N,E) is the graph to search in and H = (M,F) is the pattern. An edge joins two different nodes of its own graph.";
    public string certificateFormat { get; } =
        $"Format: {Verifiers.SubgraphIsomorphismVerifier.CertificateGrammar} Example: {Verifiers.SubgraphIsomorphismVerifier.CertificateExample}";
    public string instance { get; }
    public string wikiName { get; } = "";
    public string[] contributors { get; } = { "Sabal Subedi" };
    // Declared, not derived. NP-complete (Cook, 1971; Garey & Johnson GT48).
    public ComplexityClass complexityClass { get; } = ComplexityClass.NPComplete;
    public ProblemType problemType { get; } = ProblemType.GraphTheory;
    public ProblemVariant problemVariant { get; } = ProblemVariant.Decision;

    // --- Properties ---
    /// <summary>The nodes and edges of G, the graph searched in.</summary>
    public List<string> nodes { get; }
    public List<KeyValuePair<string, string>> edges { get; }

    /// <summary>The nodes and edges of H, the pattern to find.</summary>
    public List<string> patternNodes { get; }
    public List<KeyValuePair<string, string>> patternEdges { get; }

    // --- Methods and Constructors ---
    public SUBGRAPHISOMORPHISM() : this(_defaultInstance) { }

    public SUBGRAPHISOMORPHISM(string instance) {
        if (string.IsNullOrWhiteSpace(instance)) {
            throw new ProblemParseException("SUBGRAPHISOMORPHISM", instance, "instance is empty");
        }

        this.instance = instance;
        StringParser parser = new(InstanceGrammar);
        try {
            parser.parse(instance);
            (nodes, edges) = ReadGraph("G", parser["N"], parser["E"]);
            (patternNodes, patternEdges) = ReadGraph("H", parser["M"], parser["F"]);
        } catch (Exception ex) when (ex is not ProblemParseException) {
            throw new ProblemParseException("SUBGRAPHISOMORPHISM", instance, ex.Message);
        }
    }

    private static (List<string>, List<KeyValuePair<string, string>>) ReadGraph(string name, UtilCollection nodeSet, UtilCollection edgeSet) {
        List<string> nodes = nodeSet.ToList().Select(node => node.ToString()).ToList();
        HashSet<string> known = new(nodes, StringComparer.Ordinal);
        List<KeyValuePair<string, string>> edges = new();
        foreach (UtilCollection edge in edgeSet.ToList()) {
            // {a,a} is the set {a}, so a loop has one endpoint here.
            List<string> ends = edge.ToList().Select(node => node.ToString()).ToList();
            if (ends.Count != 2 || !ends.All(known.Contains)) {
                throw new FormatException($"the edge {edge} of {name} must join two different nodes of {name}");
            }
            edges.Add(new(ends[0], ends[1]));
        }
        return (nodes, edges);
    }

    /// <summary>The sizes of the instance's parts, named as in its grammar, for the Big-O precheck (#843).</summary>
    public IReadOnlyList<SizeMeasure> SizeMeasures() => [
        SizeMeasure.Count("N", nodes.Count), SizeMeasure.Count("E", edges.Count),
        SizeMeasure.Count("M", patternNodes.Count), SizeMeasure.Count("F", patternEdges.Count)];

    /// <summary>For each node, by its position in <paramref name="nodes"/>, the positions of its neighbors.</summary>
    internal static int[][] Neighbors(List<string> nodes, List<KeyValuePair<string, string>> edges) {
        var index = nodes.Select((node, i) => (node, i)).ToDictionary(pair => pair.node, pair => pair.i, StringComparer.Ordinal);
        var neighbors = nodes.Select(_ => new HashSet<int>()).ToArray();
        foreach (var edge in edges) {
            neighbors[index[edge.Key]].Add(index[edge.Value]);
            neighbors[index[edge.Value]].Add(index[edge.Key]);
        }
        return neighbors.Select(set => set.ToArray()).ToArray();
    }

    /// <summary>Writes a matching as a certificate: node i of H goes to node <c>mapping[i]</c> of G.</summary>
    internal string Certificate(int[] mapping) =>
        "{" + string.Join(",", mapping.Select((g, h) => $"({patternNodes[h]},{nodes[g]})")) + "}";
}
