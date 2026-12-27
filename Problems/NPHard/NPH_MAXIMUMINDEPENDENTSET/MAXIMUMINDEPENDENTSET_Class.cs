using API.Interfaces;
using API.Interfaces.Graphs;
using SPADE;

namespace API.Problems.NPHard.NPH_MAXIMUMINDEPENDENTSET;

class MAXIMUMINDEPENDENTSET : IGraphProblem {
    // --- Fields ---
    public string problemName { get; } = "Maximum Independent Set";
    public string problemLink { get; } = "https://en.wikipedia.org/wiki/Independent_set_(graph_theory)";
    public string formalDefinition { get; } = "Given an undirected graph G = (N, E), find a largest set I subset of N such that no edge of E joins two nodes of I.";
    public string problemDefinition { get; } = "An independent set is a set of nodes in which no two are joined by an edge. Maximum Independent Set asks for an independent set with as many nodes as possible.";
    public string inputDescription { get; } = "G, an undirected graph";
    public string outputDescription { get; } = "A largest set of nodes, no two of them joined by an edge";
    public string source { get; } = "Garey, Michael R. and Johnson, David S. Computers and Intractability: A Guide to the Theory of NP-Completeness. W. H. Freeman, 1979.";
    public string sourceFile { get; } = SourceFile.Path();
    public string wikiName { get; } = "";
    public string[] contributors { get; } = { "Michael Trosper" };

    public const string InstanceGrammar = "{(N,E) | N is set, E subset N unorderedcross N}";
    private const string _defaultInstance = "({a,b,c,d,e},{{a,b},{b,c},{c,d},{d,e},{a,e},{b,e}})";
    public string defaultInstance { get; } = _defaultInstance;
    public string instance { get; }
    public string instanceFormat { get; } = $"Format: {InstanceGrammar} Example: {_defaultInstance}";
    public string certificateFormat { get; } = "The nodes of the set, in braces. Example: {a,c}";
    public ComplexityClass complexityClass { get; } = ComplexityClass.NPHard;
    public ProblemType problemType { get; } = ProblemType.GraphTheory;
    public ProblemVariant problemVariant { get; } = ProblemVariant.Optimization;

    public List<string> nodes { get; } = [];
    public List<KeyValuePair<string, string>> edges { get; } = [];
    public UtilCollectionGraph graph { get; }

    public IReadOnlyList<SizeMeasure> SizeMeasures() => [SizeMeasure.Count("N", nodes.Count), SizeMeasure.Count("E", edges.Count)];
    Graph IGraphProblem.graph => graph;

    // --- Methods Including Constructors ---
    public MAXIMUMINDEPENDENTSET() : this(_defaultInstance) { }

    public MAXIMUMINDEPENDENTSET(string instanceInput) {
        instance = instanceInput;
        try {
            StringParser parser = new(InstanceGrammar);
            parser.parse(instanceInput);
            UtilCollectionGraph.RefuseLoops(parser["E"], problemName, instanceInput);
            nodes = parser["N"].ToList().Select(node => node.ToString()).ToList();
            edges = parser["E"].ToList().Select(edge => edge.ToList())
                .Select(ends => new KeyValuePair<string, string>(ends[0].ToString(), ends[1].ToString())).ToList();
            graph = new UtilCollectionGraph(parser["N"], parser["E"]);
        } catch (Exception ex) when (ex is not ProblemParseException) {
            throw new ProblemParseException(problemName, instanceInput, ex.Message);
        }
    }
}
