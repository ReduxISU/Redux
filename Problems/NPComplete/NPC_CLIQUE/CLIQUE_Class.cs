using API.Interfaces;
using API.Problems.NPComplete.NPC_CLIQUE.Solvers;
using API.Problems.NPComplete.NPC_CLIQUE.Verifiers;
using API.Problems.NPComplete.NPC_CLIQUE.Visualizations;
using SPADE;

namespace API.Problems.NPComplete.NPC_CLIQUE;

class CLIQUE : IGraphProblem<CliqueBruteForce, CliqueVerifier, CliqueDefaultVisualization, UtilCollectionGraph> {

    // --- Fields ---
    public string problemName { get; } = "Clique";
    public string problemLink { get; } = "https://en.wikipedia.org/wiki/Clique";
    public string formalDefinition { get; } = "Clique = {<G, k> | G is a graph that has a set of at least k mutually adjacent nodes}";
    public string problemDefinition { get; } = "The Clique problem asks whether an undirected graph G has a set of at least k nodes in which every two nodes are joined by an edge.";
    public string inputDescription { get; } = "G, a graph, and k, the clique size to look for";
    public string outputDescription { get; } = "True or False, whether G contains a clique of at least k nodes";
    public string source { get; } = "Karp, Richard M. Reducibility among combinatorial problems. Complexity of computer computations. Springer, Boston, MA, 1972. 85-103.";
    // Virtual so subclasses can report their own file.
    public virtual string sourceFile { get; } = SourceFile.Path();
    public string sourceLink { get; } = "https://cgi.di.uoa.gr/~sgk/teaching/grad/handouts/karp.pdf";
    public const string InstanceGrammar = "{((N,E),K) | N is set, E subset N unorderedcross N, K is int}";
    private static string _defaultInstance = "(({1,2,3,4,5,6},{{4,1},{1,2},{4,3},{3,2},{2,4},{5,2},{3,5},{5,4},{3,6},{6,4},{1,6}}),4)";
    public string defaultInstance { get; } = _defaultInstance;
    public string instanceFormat { get; } = $"Format: {InstanceGrammar} Example: {_defaultInstance}";
    public string certificateFormat { get; } =
        $"Format: {CliqueVerifier.CertificateGrammar} (C lists exactly K nodes; a larger clique always contains one of size K) Example: {CliqueVerifier.CertificateExample}";
    public string instance { get; set; } = string.Empty;
    public string wikiName { get; } = "";
    private List<string> _nodes = new List<string>();
    private List<KeyValuePair<string, string>> _edges = new List<KeyValuePair<string, string>>();
    private int _K;
    public CliqueBruteForce defaultSolver { get; } = new CliqueBruteForce();
    public CliqueVerifier defaultVerifier { get; } = new CliqueVerifier();
    public CliqueDefaultVisualization defaultVisualization { get; } = new CliqueDefaultVisualization();
    public UtilCollectionGraph graph { get; set; }
    public string[] contributors { get; } = { "Kaden Marchetti", "Alex Diviney" };
    // Declared, not derived. CLIQUE is NP-complete (Karp, 1972).
    public ComplexityClass complexityClass { get; } = ComplexityClass.NPComplete;
    public ProblemType problemType { get; } = ProblemType.GraphTheory;
    public ProblemVariant problemVariant { get; } = ProblemVariant.Decision;

    // --- Properties ---
    public List<string> nodes {
        get {
            return _nodes;
        }
        set {
            _nodes = value;
        }
    }
    public List<KeyValuePair<string, string>> edges {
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
    public CLIQUE() : this(_defaultInstance) {

    }
    public CLIQUE(string GInput) {
        if (string.IsNullOrWhiteSpace(GInput)) {
            throw new ProblemParseException("CLIQUE", GInput, "instance is empty");
        }

        instance = GInput;
        StringParser cliqueGraph = new(InstanceGrammar);
        try {
            cliqueGraph.parse(GInput);
            nodes = cliqueGraph["N"].ToList().Select(node => node.ToString()).ToList();
            UtilCollectionGraph.RefuseLoops(cliqueGraph["E"], problemName, GInput);
            edges = cliqueGraph["E"].ToList().Select(edge => {
                List<UtilCollection> cast = edge.ToList();
                return new KeyValuePair<string, string>(cast[0].ToString(), cast[1].ToString());
            }).ToList();
            _K = int.Parse(cliqueGraph["K"].ToString());

            graph = new UtilCollectionGraph(cliqueGraph["N"], cliqueGraph["E"]);
        } catch (Exception ex) when (ex is not ProblemParseException) {
            throw new ProblemParseException("CLIQUE", GInput, ex.Message);
        }
    }

    /// <summary>The sizes of the instance's parts, named as in its grammar, for the Big-O precheck (#843).</summary>
    public IReadOnlyList<SizeMeasure> SizeMeasures() => [SizeMeasure.Count("N", nodes.Count), SizeMeasure.Count("E", edges.Count), SizeMeasure.Number("K", K)];
}