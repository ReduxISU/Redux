using System.Globalization;
using API.Interfaces;
using API.Problems.NPComplete.NPC_UNRESTRICTEDLONGESTPATH.Solvers;
using API.Problems.NPComplete.NPC_UNRESTRICTEDLONGESTPATH.Verifiers;
using API.Problems.NPComplete.NPC_UNRESTRICTEDLONGESTPATH.Visualizations;
using SPADE;

namespace API.Problems.NPComplete.NPC_UNRESTRICTEDLONGESTPATH;

class UNRESTRICTEDLONGESTPATH : IGraphProblem<UnrestrictedLongestPathSolver, UnrestrictedLongestPathVerifier, UnrestrictedLongestPathVisualization, UtilCollectionGraph> {

    // --- Fields ---
    public string problemName { get; } = "Unrestricted Longest Path";
    public string problemLink { get; } = "https://en.wikipedia.org/wiki/Longest_path_problem";
    public string formalDefinition { get; } = "Unrestricted Longest Path Problem = {<G, k> | Exists a simple path in G with at least k edges}.";
    public string problemDefinition { get; } = "Unrestricted Longest Path Problem decision problem asks whether given a graph G = (V, E) and an integer k, whether G contains a simple path (no repeated vertices) with at least k edges.";
    public string inputDescription { get; } = "G, a graph, and k, the minimum number of edges in the path.";
    public string outputDescription { get; } = "True or False, whether G has a simple path with at least k edges.";
    public string source { get; } = "Monien, B. (1985). How to find long paths efficiently. North-Holland Mathematics Studies, 239–254.";
    public string sourceLink { get; } = "https://doi.org/10.1016/s0304-0208(08)73110-4";

    private static readonly string _defaultInstance = "(({1,2,3,4,5,6,7},{{1,2},{1,3},{1,4},{2,3},{2,4},{3,4},{1,5},{2,6},{3,7},{6,7}}),6)";
    public const string InstanceGrammar =
        "{((N,E),K) | N is set, E subset N unorderedcross N, K is int}";
    public string defaultInstance { get; } = _defaultInstance;
    public string instanceFormat { get; } =
        $"Format: {InstanceGrammar} Example: {_defaultInstance}. " +
        "N must be nonempty. Vertex labels cannot contain whitespace, commas, braces, or parentheses. " +
        "Edges are unordered pairs of distinct declared vertices; duplicate vertices and edges are rejected. " +
        "K is a nonnegative decimal integer from 0 through 2147483647. Whitespace between tokens is allowed.";

    public string certificateFormat { get; } =
        $"Format: {UnrestrictedLongestPathVerifier.CertificateGrammar}. Example: {UnrestrictedLongestPathVerifier.CertificateExample}";
    public string instance { get; }
    public string wikiName { get; } = "Longest path";

    public UtilCollectionGraph graph { get; }

    public UnrestrictedLongestPathSolver defaultSolver { get; } = new UnrestrictedLongestPathSolver();
    public UnrestrictedLongestPathVerifier defaultVerifier { get; } = new UnrestrictedLongestPathVerifier();
    public UnrestrictedLongestPathVisualization defaultVisualization { get; } = new UnrestrictedLongestPathVisualization();
    public string[] contributors { get; } = { "Alice Giola", "Sadman Hasan", "Javier Rodriguez Lopez" };
    public ComplexityClass complexityClass { get; } = ComplexityClass.NPComplete;

    public ProblemType problemType { get; } = ProblemType.GraphTheory;

    public ProblemVariant problemVariant { get; } = ProblemVariant.Decision;

    // --- Properties ---
    public IReadOnlyList<string> nodes { get; }
    public IReadOnlyList<KeyValuePair<string, string>> edges { get; }
    public int K { get; }

    // The instance's sizes, named after its grammar's parts, for the Big-O precheck (#843).
    public IReadOnlyList<SizeMeasure> SizeMeasures() => [SizeMeasure.Count("N", nodes.Count), SizeMeasure.Count("E", edges.Count), SizeMeasure.Number("K", K)];

    public string sourceFile { get; } = SourceFile.Path();

    // --- Methods and Constructors ---
    public UNRESTRICTEDLONGESTPATH() : this(_defaultInstance) { }

    public UNRESTRICTEDLONGESTPATH(string stringInstance) {
        try {
            if (string.IsNullOrWhiteSpace(stringInstance)) {
                throw new FormatException("instance is empty");
            }
            // Whitespace may separate punctuation, but must not join two label
            // fragments into a different vertex (for example, "a b" into "ab").
            string[] tokens = stringInstance.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            const string punctuation = ",{}()";
            for (int i = 1; i < tokens.Length; i++) {
                if (!punctuation.Contains(tokens[i - 1][^1]) && !punctuation.Contains(tokens[i][0])) {
                    throw new FormatException("vertex labels and K cannot contain whitespace");
                }
            }
            string compact = string.Concat(tokens);

            // SPADE 0.1.2 normalizes repeated set entries and stray separators.
            // Round-trip through SPADE's collection parser before validating the
            // grammar so malformed syntax or duplicate entries are not silently
            // accepted. No regex or second graph parser is used.
            UtilCollection collection = new(compact);
            if (!string.Equals(collection.ToString(), compact, StringComparison.Ordinal)) {
                throw new FormatException("instance syntax must be complete and contain no duplicate set entries or empty items");
            }
            collection.assertPair(2);
            collection[0].assertPair(2);

            StringParser longestPathGraph = new(InstanceGrammar);
            longestPathGraph.parse(compact);
            List<UtilCollection> parsedVertices = longestPathGraph["N"].ToList();
            if (parsedVertices.Any(node => !node.IsValue())) {
                throw new FormatException("vertex labels must be atomic values, not nested collections");
            }
            List<string> parsedNodes = parsedVertices.Select(node => node.ToString()).ToList();
            List<UtilCollection> parsedEdges = longestPathGraph["E"].ToList();
            if (!int.TryParse(longestPathGraph["K"].ToString(), NumberStyles.None,
                CultureInfo.InvariantCulture, out int parsedK) || parsedK < 0) {
                throw new FormatException("K must be an integer from 0 through 2147483647");
            }
            if (parsedNodes.Count == 0 ||
                parsedNodes.Distinct(StringComparer.Ordinal).Count() != parsedNodes.Count) {
                throw new FormatException("the vertex set must be nonempty and contain distinct labels");
            }

            HashSet<string> vertexSet = new(parsedNodes, StringComparer.Ordinal);
            HashSet<(string, string)> edgeSet = new();
            List<KeyValuePair<string, string>> edgeList = new();
            foreach (UtilCollection edge in parsedEdges) {
                if (edge.IsValue() || edge.IsOrdered()) {
                    throw new FormatException("each edge must be an unordered pair of vertex labels");
                }
                List<UtilCollection> endpoints = edge.ToList();
                if (endpoints.Count != 2 || endpoints.Any(node => !node.IsValue())) {
                    throw new FormatException("each edge must contain exactly two distinct vertex labels; loops are not allowed");
                }
                string u = endpoints[0].ToString();
                string v = endpoints[1].ToString();
                if (u == v || !vertexSet.Contains(u) || !vertexSet.Contains(v)) {
                    throw new FormatException("edge endpoints must be distinct declared vertices");
                }
                var canonical = string.CompareOrdinal(u, v) < 0 ? (u, v) : (v, u);
                if (!edgeSet.Add(canonical)) {
                    throw new FormatException("duplicate undirected edges are not allowed");
                }
                edgeList.Add(new(u, v));
            }

            graph = new UtilCollectionGraph(longestPathGraph["N"], longestPathGraph["E"]);
            nodes = parsedNodes.AsReadOnly();
            edges = edgeList.AsReadOnly();
            K = parsedK;
            instance = stringInstance;
        } catch (Exception ex) when (ex is not ProblemParseException && ex is not OutOfMemoryException) {
            throw new ProblemParseException("UNRESTRICTEDLONGESTPATH", stringInstance, ex.Message, ex);
        }
    }
}

// Shared representation only: the three search algorithms remain separate.
internal sealed class UnrestrictedLongestPathSearchGraph {
    internal const string NoSolution = "{}";
    internal const string Timeout = SolveRun.TimedOutAnswer;
    internal string[] Labels { get; }
    internal int[][] Neighbors { get; }
    private readonly HashSet<(int, int)> edges;
    internal int Count => Labels.Length;

    private UnrestrictedLongestPathSearchGraph(string[] labels, int[][] neighbors, HashSet<(int, int)> edges) {
        Labels = labels;
        Neighbors = neighbors;
        this.edges = edges;
    }

    internal static bool TryTrivial(UNRESTRICTEDLONGESTPATH problem, out string answer) {
        ArgumentNullException.ThrowIfNull(problem);
        answer = NoSolution;
        if (problem.K < 0 || problem.nodes.Count == 0) {
            throw new ArgumentException("The problem must have a nonempty vertex set and nonnegative K.", nameof(problem));
        }
        if (problem.K == 0) {
            answer = "{" + problem.nodes[0] + "}";
            return true;
        }
        return problem.K > problem.nodes.Count - 1;
    }

    // Null denotes cancellation, never an exhausted search or an invalid graph.
    internal static UnrestrictedLongestPathSearchGraph? Create(UNRESTRICTEDLONGESTPATH problem, Func<bool> cancelled) {
        string[] labels = problem.nodes.ToArray();
        Dictionary<string, int> index = new(StringComparer.Ordinal);
        HashSet<int>[] neighbors = new HashSet<int>[labels.Length];
        for (int i = 0; i < labels.Length; i++) {
            if (cancelled()) return null;
            index.Add(labels[i], i);
            neighbors[i] = new HashSet<int>();
        }
        HashSet<(int, int)> edges = new();
        foreach (var edge in problem.edges) {
            if (cancelled()) return null;
            int u = index[edge.Key];
            int v = index[edge.Value];
            edges.Add(u < v ? (u, v) : (v, u));
            neighbors[u].Add(v);
            neighbors[v].Add(u);
        }
        int[][] adjacency = new int[labels.Length][];
        for (int i = 0; i < labels.Length; i++) {
            if (cancelled()) return null;
            adjacency[i] = neighbors[i].ToArray();
        }
        return new UnrestrictedLongestPathSearchGraph(labels, adjacency, edges);
    }

    internal bool HasEdge(int u, int v) => edges.Contains(u < v ? (u, v) : (v, u));

    internal string Certificate(IEnumerable<int> path) => "{" + string.Join(",", path.Select(i => Labels[i])) + "}";
}
