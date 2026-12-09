using API.Interfaces;
using API.Problems.NPComplete.NPC_TSP.Solvers;
using API.Problems.NPComplete.NPC_TSP.Verifiers;
using API.Problems.NPComplete.NPC_TSP.Visualizations;
using SPADE;


namespace API.Problems.NPComplete.NPC_TSP;

class TSP : IGraphProblem<TSPBruteForce, TSPVerifier, TSPDefaultVisualization, UtilCollectionGraph> {

    // --- Fields ---
    public string problemName { get; } = "Traveling Salesperson";
    public string problemLink { get; } = "https://en.wikipedia.org/wiki/Travelling_salesman_problem";
    public string formalDefinition { get; } = "TSP = {<G,k> | G is a weighted undirected graph with a tour, a cycle that visits every vertex exactly once, whose edge weights add up to at most k}";
    public string problemDefinition { get; } = "Traveling Salesperson is the problem of determining whether a weighted undirected graph has a tour, a cycle that visits every vertex exactly once and returns to the vertex it started from, whose edge weights add up to at most K.";
    public string inputDescription { get; } = "G, a weighted graph of cities, and k, a maximum tour weight";
    public string outputDescription { get; } = "The shortest tour visiting every city exactly once";
    public string[] contributors { get; } = { "Andrija Sevaljevic" };

    public string source { get; } = "";
    public string sourceFile { get; } = SourceFile.Path();
    public const string InstanceGrammar = "{((N,E),K) | N is set, E subset {(e, w) | e is N unorderedcross N, w is int}, K is int}";
    private static string _defaultInstance { get; } = "(({New York,Los Angeles,Chicago,Miami,Denver},{({New York,Chicago},790),({New York,Denver},1770),({New York,Los Angeles},2450),({New York,Miami},1280),({Chicago,Denver},1000),({Chicago,Los Angeles},2015),({Chicago,Miami},1370),({Denver,Los Angeles},1015),({Denver,Miami},2060),({Los Angeles,Miami},2745)}),7000)";
    public string defaultInstance { get; } = _defaultInstance;
    public string instanceFormat { get; } = $"Format: {InstanceGrammar} Example: {_defaultInstance}";
    public string certificateFormat { get; } =
        $"Format: {TSPVerifier.CertificateGrammar} Example: {TSPVerifier.CertificateExample}";

    public string instance { get; set; } = string.Empty;

    private List<string> _nodes = new List<string>();
    private List<(string source, string target, int weight)> _edges = new List<(string source, string destination, int weight)>();
    private int _K;
    public TSPBruteForce defaultSolver { get; } = new TSPBruteForce();
    public TSPVerifier defaultVerifier { get; } = new TSPVerifier();
    public TSPDefaultVisualization defaultVisualization { get; } = new TSPDefaultVisualization();
    public UtilCollectionGraph graph { get; set; }
    // Declared, not derived. TSP (decision version) is NP-complete (Karp, 1972).
    public ComplexityClass complexityClass { get; } = ComplexityClass.NPComplete;
    public ProblemType problemType { get; } = ProblemType.NetworkDesign;
    // Variant (#616): K is a bound the verifier checks (tour weight <= K), so Decision; TSPBranchAndBound searches for the optimum, but the class has no optimization form.
    public ProblemVariant problemVariant { get; } = ProblemVariant.Decision;

    public string wikiName { get; } = "";


    // --- Properties ---
    public List<string> nodes {
        get {
            return _nodes;
        }
        set {
            _nodes = value;
        }
    }
    public List<(string source, string target, int weight)> edges {
        get {
            return _edges;
        }
        set {
            _edges = value;
        }
    }

    public int K {
        get {
            return _K;
        }
        set {
            _K = value;
        }
    }

    // --- Methods Including Constructors ---
    public TSP() : this(_defaultInstance) {

    }

    public TSP(string GInput) {
        instance = GInput;

        StringParser tsp = new(InstanceGrammar);
        tsp.parse(GInput);
        nodes = tsp["N"].ToList().Select(node => node.ToString()).ToList();
        edges = tsp["E"].ToList().Select(edge => {
            List<UtilCollection> cast = edge[0].ToList();
            return (cast[0].ToString(), cast[1].ToString(), int.Parse(edge[1].ToString()));
        }).ToList();
        _K = int.Parse(tsp["K"].ToString());

        graph = new UtilCollectionGraph(tsp["N"], tsp["E"]);
    }

    /// <summary>The sizes of the instance's parts, named as in its grammar, for the Big-O precheck (#843).</summary>
    public IReadOnlyList<SizeMeasure> SizeMeasures() => [SizeMeasure.Count("N", nodes.Count), SizeMeasure.Count("E", edges.Count), SizeMeasure.Number("K", K)];
}