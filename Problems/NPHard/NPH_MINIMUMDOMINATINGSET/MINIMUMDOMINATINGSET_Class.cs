using API.Interfaces;
using API.Interfaces.Graphs;
using SPADE;

namespace API.Problems.NPHard.NPH_MINIMUMDOMINATINGSET;

class MINIMUMDOMINATINGSET : IGraphProblem {
    // --- Fields ---
    public string problemName { get; } = "Minimum Dominating Set";
    public string problemLink { get; } = "https://en.wikipedia.org/wiki/Dominating_set";
    public string formalDefinition { get; } = "Given an undirected graph G = (N, E), find a smallest set D subset of N such that every node of N is in D or is joined by an edge to a node of D.";
    public string problemDefinition { get; } = "A dominating set is a set of nodes such that every node outside it has a neighbor inside it. Minimum Dominating Set asks for a dominating set with as few nodes as possible.";
    public string inputDescription { get; } = "G, an undirected graph";
    public string outputDescription { get; } = "A smallest set of nodes such that every other node is joined to one of them";
    public string source { get; } = "Garey, Michael R. and Johnson, David S. Computers and Intractability: A Guide to the Theory of NP-Completeness. W. H. Freeman, 1979.";
    public string sourceFile { get; } = SourceFile.Path();
    public string wikiName { get; } = "";
    public string[] contributors { get; } = { "Michael Trosper" };

    public const string InstanceGrammar = "{(N,E) | N is set, E subset N unorderedcross N}";
    private const string _defaultInstance = "({a,b,c,d,e,f},{{a,b},{b,c},{c,d},{d,e},{e,f},{b,f}})";
    public string defaultInstance { get; } = _defaultInstance;
    public string instance { get; }
    public string instanceFormat { get; } = $"Format: {InstanceGrammar} Example: {_defaultInstance}";
    public string certificateFormat { get; } = "The nodes of the set, in braces. Example: {b,d}";
    public ComplexityClass complexityClass { get; } = ComplexityClass.NPHard;
    public ProblemType problemType { get; } = ProblemType.GraphTheory;
    public ProblemVariant problemVariant { get; } = ProblemVariant.Optimization;

    public List<string> nodes { get; } = [];
    public List<KeyValuePair<string, string>> edges { get; } = [];
    public UtilCollectionGraph graph { get; }

    public IReadOnlyList<SizeMeasure> SizeMeasures() => [SizeMeasure.Count("N", nodes.Count), SizeMeasure.Count("E", edges.Count)];
    Graph IGraphProblem.graph => graph;

    // --- Methods Including Constructors ---
    public MINIMUMDOMINATINGSET() : this(_defaultInstance) { }

    public MINIMUMDOMINATINGSET(string instanceInput) {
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
