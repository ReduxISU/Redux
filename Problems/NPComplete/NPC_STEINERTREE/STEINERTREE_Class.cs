using System.Runtime.Serialization;
using API.Interfaces;
using API.Problems.NPComplete.NPC_STEINERTREE.Solvers;
using API.Problems.NPComplete.NPC_STEINERTREE.Verifiers;
using API.Problems.NPComplete.NPC_STEINERTREE.Visualizations;
using SPADE;

namespace API.Problems.NPComplete.NPC_STEINERTREE;

class STEINERTREE : IGraphProblem<SteinerTreeBruteForce, SteinerTreeVerifier, SteinerTreeDefaultVisualization, UtilCollectionGraph> {

    // --- Fields ---
    public string problemName { get; } = "Steiner Tree";
    public string problemLink { get; } = "https://en.wikipedia.org/wiki/Steiner_tree_problem";
    public string formalDefinition { get; } = "Steiner = {<G,R,k> | G has a subtree with at most k edges containing the set of nodes in R}";
    public string problemDefinition { get; } = "Given a graph G, a set R of its nodes called terminals, and a number k, the Steiner tree problem asks whether G has a tree with at most k edges that contains every terminal.";
    public string inputDescription { get; } = "G, a graph, R, a set of terminal nodes, and k, a bound on the number of edges";
    public string outputDescription { get; } = "True or False, whether G has a tree with at most k edges containing every node in R";
    public string source { get; } = "Karp, Richard M. Reducibility among combinatorial problems. Complexity of computer computations. Springer, Boston, MA, 1972. 85-103.";
    public string sourceFile { get; } = SourceFile.Path();
    public string sourceLink { get; } = "https://cgi.di.uoa.gr/~sgk/teaching/grad/handouts/karp.pdf";
    public const string InstanceGrammar = "{((N,E),R,K) | N is set, E subset N unorderedcross N, R is set, K is int}";
    public static string _defaultInstance = "(({1,2,3,4,5,6,7,8},{{2,1},{1,3},{2,3},{3,5},{2,4},{4,5},{6,7},{7,8},{6,8},{6,1}}),{5,2,8},6)";
    public string defaultInstance { get; } = _defaultInstance;
    public string instanceFormat { get; } = $"Format: {InstanceGrammar} Example: {_defaultInstance}";
    public string certificateFormat { get; } =
        $"Format: {SteinerTreeVerifier.CertificateGrammar} Example: {SteinerTreeVerifier.CertificateExample}";
    public string instance { get; set; } = string.Empty;

    public string wikiName { get; } = "";
    private int _K;
    private List<string> _nodes = new List<string>();
    private List<string> _terminals = new List<string>();
    private List<KeyValuePair<string, string>> _edges = new List<KeyValuePair<string, string>>();
    public SteinerTreeBruteForce defaultSolver { get; } = new SteinerTreeBruteForce();
    public SteinerTreeVerifier defaultVerifier { get; } = new SteinerTreeVerifier();
    public SteinerTreeDefaultVisualization defaultVisualization { get; } = new SteinerTreeDefaultVisualization();
    public UtilCollectionGraph graph { get; set; }
    public string[] contributors { get; } = { "Andrija Sevaljevic" };
    // Declared, not derived. STEINERTREE is NP-complete (Karp, 1972).
    public ComplexityClass complexityClass { get; } = ComplexityClass.NPComplete;
    public ProblemType problemType { get; } = ProblemType.NetworkDesign;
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
    public List<string> terminals {
        get {
            return _terminals;
        }
        set {
            _terminals = value;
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
    public STEINERTREE() : this(_defaultInstance) {

    }
    public STEINERTREE(string GInput) {
        instance = GInput;

        StringParser steinerTreeGraph = new(InstanceGrammar);
        steinerTreeGraph.parse(GInput);
        nodes = steinerTreeGraph["N"].ToList().Select(node => node.ToString()).ToList();
        UtilCollectionGraph.RefuseLoops(steinerTreeGraph["E"], problemName, GInput);
        edges = steinerTreeGraph["E"].ToList().Select(edge => {
            List<UtilCollection> cast = edge.ToList();
            return new KeyValuePair<string, string>(cast[0].ToString(), cast[1].ToString());
        }).ToList();
        terminals = steinerTreeGraph["R"].ToList().Select(node => node.ToString()).ToList();
        _K = int.Parse(steinerTreeGraph["K"].ToString());

        graph = new UtilCollectionGraph(steinerTreeGraph["N"], steinerTreeGraph["E"]);
    }

    /// <summary>The sizes of the instance's parts, named as in its grammar, for the Big-O precheck (#843).</summary>
    public IReadOnlyList<SizeMeasure> SizeMeasures() => [SizeMeasure.Count("N", nodes.Count), SizeMeasure.Count("E", edges.Count), SizeMeasure.Count("R", terminals.Count), SizeMeasure.Number("K", K)];
}