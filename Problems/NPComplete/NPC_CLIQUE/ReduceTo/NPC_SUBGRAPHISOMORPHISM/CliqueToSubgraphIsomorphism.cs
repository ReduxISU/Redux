using API.Interfaces;
using API.Interfaces.JSON_Objects;
using API.Problems.NPComplete.NPC_SUBGRAPHISOMORPHISM;
using SPADE;

namespace API.Problems.NPComplete.NPC_CLIQUE.ReduceTo.NPC_SUBGRAPHISOMORPHISM;

class CliqueToSubgraphIsomorphism : IReduction<CLIQUE, SUBGRAPHISOMORPHISM> {

    // --- Fields ---
    public string reductionName { get; } = "Clique Complete Graph Pattern";
    public string reductionDefinition { get; } = "Keeps the graph G and asks for the complete graph on K nodes as the pattern H. A copy of that pattern in G is K nodes that are all joined to each other, which is a clique of size K.";
    public string source { get; } = "Garey, Michael R. and Johnson, David S. Computers and Intractability: A Guide to the Theory of NP-Completeness. W. H. Freeman, 1979. Section 3.2.1 (proof by restriction) and problem GT48.";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Sabal Subedi" };
    // The pattern has at most |N| + 1 nodes, so at most quadratically many edges.
    public ReductionCost cost { get; } = ReductionCost.Quadratic;
    // Clique is the special case of Subgraph Isomorphism whose pattern is a complete graph.
    public ReductionType reductionType { get; } = ReductionType.Restriction;
    public ReductionComplexityBucket complexityBucket { get; } = ReductionComplexityBucket.Polynomial;
    public string complexity { get; } = "O(n^2 + m), n = |CLIQUE.nodes|, m = |CLIQUE.edges|";

    public List<Gadget> gadgets { get; private set; } = new();
    public CLIQUE reductionFrom { get; }
    public SUBGRAPHISOMORPHISM reductionTo { get; private set; }

    // --- Methods Including Constructors ---
    public CliqueToSubgraphIsomorphism(CLIQUE from) {
        reductionFrom = from;
        reductionTo = reduce();
    }

    public CliqueToSubgraphIsomorphism(string instance) : this(new CLIQUE(instance)) { }
    public CliqueToSubgraphIsomorphism() : this(new CLIQUE()) { }

    public SUBGRAPHISOMORPHISM reduce() {
        // K is one number in the instance, so it can be far larger than the graph. A clique of an impossible size
        // becomes a pattern one node larger than G, which is never found either, instead of one with K nodes.
        int n = reductionFrom.nodes.Count;
        int size = reductionFrom.K < 0 || reductionFrom.K > n ? n + 1 : reductionFrom.K;
        List<string> pattern = Enumerable.Range(1, size).Select(PatternNode).ToList();
        var patternEdges = pattern.SelectMany((u, i) => pattern.Skip(i + 1).Select(v => new KeyValuePair<string, string>(u, v)));

        gadgets = reductionFrom.nodes.Select(node => new Gadget(GadgetKind.Element, new List<string> { node }, new List<string> { node })).ToList();
        reductionTo = new SUBGRAPHISOMORPHISM($"({GraphText(reductionFrom.nodes, reductionFrom.edges)},{GraphText(pattern, patternEdges)})");
        return reductionTo;
    }

    // The nodes of the pattern are interchangeable, so the clique's nodes can be matched to them in any order.
    public string mapSolutions(string problemFromSolution) {
        // Clique's verifier refuses "{}" as text, but it is the right answer for K = 0, and so it is for an empty pattern.
        if (reductionFrom.K == 0 && problemFromSolution?.Trim() == "{}") return "{}";
        if (!reductionFrom.defaultVerifier.verify(reductionFrom, problemFromSolution!)) {
            throw new FormatException($"{problemFromSolution} is not a clique of size {reductionFrom.K} in the source graph.");
        }
        // Read the certificate as the verifier did: a set, so a node written twice is one node.
        StringParser parser = new("{K | K is set}");
        parser.parse(problemFromSolution!);
        var clique = parser["K"].ToList();
        return "{" + string.Join(",", clique.Select((node, i) => $"({PatternNode(i + 1)},{node})")) + "}";
    }

    private static string PatternNode(int i) => $"v{i}";

    private static string GraphText(IEnumerable<string> nodes, IEnumerable<KeyValuePair<string, string>> edges) =>
        $"({{{string.Join(",", nodes)}}},{{{string.Join(",", edges.Select(edge => $"{{{edge.Key},{edge.Value}}}"))}}})";
}
