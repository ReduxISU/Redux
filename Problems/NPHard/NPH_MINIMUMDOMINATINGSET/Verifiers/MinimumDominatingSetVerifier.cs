using API.Interfaces;
using SPADE;

namespace API.Problems.NPHard.NPH_MINIMUMDOMINATINGSET.Verifiers;

[DefaultFor(typeof(MINIMUMDOMINATINGSET))]
class MinimumDominatingSetVerifier : IVerifier<MINIMUMDOMINATINGSET> {
    // --- Fields ---
    public string verifierName { get; } = "Minimum Dominating Set Solution Verifier";
    public string verifierDefinition { get; } = "Checks that every named node is in the graph and that every other node is joined to one of them. It does not check that the set is as small as possible.";
    public string source { get; } = "";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Michael Trosper" };
    public string certificate { get; } = "";

    // --- Methods Including Constructors ---
    public MinimumDominatingSetVerifier() { }

    public bool verify(MINIMUMDOMINATINGSET problem, string certificate) {
        if (string.IsNullOrWhiteSpace(certificate))
            throw new CertificateParseException(problem, certificate, "certificate is empty");
        List<string> chosen;
        try {
            chosen = new UtilCollection(certificate).ToList().Select(node => node.ToString().Trim()).ToList();
        } catch (Exception ex) {
            throw new CertificateParseException(problem, certificate, ex.Message);
        }
        return chosen.All(problem.nodes.Contains) && IsDominating(problem, chosen);
    }

    /// <summary>Every node is chosen or is joined to a chosen node.</summary>
    internal static bool IsDominating(MINIMUMDOMINATINGSET problem, IReadOnlyCollection<string> chosen) {
        var dominated = new HashSet<string>(chosen);
        foreach (var edge in problem.edges) {
            if (chosen.Contains(edge.Key)) dominated.Add(edge.Value);
            if (chosen.Contains(edge.Value)) dominated.Add(edge.Key);
        }
        return problem.nodes.All(dominated.Contains);
    }
}
