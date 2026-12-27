using API.Interfaces;
using SPADE;

namespace API.Problems.NPHard.NPH_MAXIMUMINDEPENDENTSET.Verifiers;

[DefaultFor(typeof(MAXIMUMINDEPENDENTSET))]
class MaximumIndependentSetVerifier : IVerifier<MAXIMUMINDEPENDENTSET> {
    // --- Fields ---
    public string verifierName { get; } = "Maximum Independent Set Solution Verifier";
    public string verifierDefinition { get; } = "Checks that every named node is in the graph and that no two of them are joined by an edge. It does not check that the set is as large as possible.";
    public string source { get; } = "";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Michael Trosper" };
    public string certificate { get; } = "";

    // --- Methods Including Constructors ---
    public MaximumIndependentSetVerifier() { }

    public bool verify(MAXIMUMINDEPENDENTSET problem, string certificate) {
        if (string.IsNullOrWhiteSpace(certificate))
            throw new CertificateParseException(problem, certificate, "certificate is empty");
        List<string> chosen;
        try {
            chosen = new UtilCollection(certificate).ToList().Select(node => node.ToString().Trim()).ToList();
        } catch (Exception ex) {
            throw new CertificateParseException(problem, certificate, ex.Message);
        }
        return chosen.All(problem.nodes.Contains) && IsIndependent(problem, chosen);
    }

    /// <summary>No edge joins two of the chosen nodes.</summary>
    internal static bool IsIndependent(MAXIMUMINDEPENDENTSET problem, IReadOnlyCollection<string> chosen) {
        foreach (var edge in problem.edges)
            if (chosen.Contains(edge.Key) && chosen.Contains(edge.Value)) return false;
        return true;
    }
}
