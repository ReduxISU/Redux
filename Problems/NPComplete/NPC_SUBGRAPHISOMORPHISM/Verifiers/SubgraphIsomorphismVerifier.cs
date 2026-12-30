using API.Interfaces;
using SPADE;

namespace API.Problems.NPComplete.NPC_SUBGRAPHISOMORPHISM.Verifiers;

[DefaultFor(typeof(SUBGRAPHISOMORPHISM))]
class SubgraphIsomorphismVerifier : IVerifier<SUBGRAPHISOMORPHISM> {

    public const string CertificateGrammar = "{(h,g),...} | every node h of H paired with its own node g of G, so that each edge of H lands on an edge of G";
    public const string CertificateExample = "{(W,b),(X,c),(Y,e),(Z,d)}";

    // --- Fields ---
    public string verifierName { get; } = "Subgraph Isomorphism Solution Verifier";
    public string verifierDefinition { get; } = "Checks that the certificate matches every node of H to a different node of G, and that every edge of H lands on an edge of G.";
    public string source { get; } = "";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Sabal Subedi" };
    public string certificate { get; } = "";

    // --- Methods Including Constructors ---
    public SubgraphIsomorphismVerifier() { }

    // "{}" (the solvers' "no solution") is a correct matching only when H has no nodes.
    public bool verify(SUBGRAPHISOMORPHISM problem, string certificate) {
        List<KeyValuePair<string, string>> pairs;
        try {
            pairs = ParsePairs(certificate);
        } catch (Exception ex) {
            throw new CertificateParseException(problem, certificate, ex.Message);
        }

        HashSet<string> nodes = new(problem.nodes, StringComparer.Ordinal);
        HashSet<string> used = new(StringComparer.Ordinal);
        Dictionary<string, string> mapping = new(StringComparer.Ordinal);
        foreach (var (h, g) in pairs) {
            // Each node of H once, and no node of G twice.
            if (!nodes.Contains(g) || !used.Add(g) || !mapping.TryAdd(h, g)) {
                return false;
            }
        }
        if (mapping.Count != problem.patternNodes.Count || !problem.patternNodes.All(mapping.ContainsKey)) {
            return false;
        }

        HashSet<(string, string)> edges = new();
        foreach (var (u, v) in problem.edges) {
            edges.Add((u, v));
            edges.Add((v, u));
        }
        return problem.patternEdges.All(edge => edges.Contains((mapping[edge.Key], mapping[edge.Value])));
    }

    /// <summary>Reads the (h,g) pairs of a certificate; throws when it is not a set of pairs.</summary>
    internal static List<KeyValuePair<string, string>> ParsePairs(string certificate) {
        StringParser parser = new("{P | P is set}");
        parser.parse(certificate);
        return parser["P"].ToList().Select(pair => {
            pair.assertPair(2);
            return new KeyValuePair<string, string>(pair[0].ToString(), pair[1].ToString());
        }).ToList();
    }
}
