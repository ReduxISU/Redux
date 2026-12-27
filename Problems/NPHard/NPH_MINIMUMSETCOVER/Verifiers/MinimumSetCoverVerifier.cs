using API.Interfaces;
using SPADE;

namespace API.Problems.NPHard.NPH_MINIMUMSETCOVER.Verifiers;

[DefaultFor(typeof(MINIMUMSETCOVER))]
class MinimumSetCoverVerifier : IVerifier<MINIMUMSETCOVER> {
    // --- Fields ---
    public string verifierName { get; } = "Minimum Set Cover Solution Verifier";
    public string verifierDefinition { get; } = "Checks that every named set is in S and that together they contain every element of U. It does not check that the number of sets is as small as possible.";
    public string source { get; } = "";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Michael Trosper" };
    public string certificate { get; } = "";

    // --- Methods Including Constructors ---
    public MinimumSetCoverVerifier() { }

    public bool verify(MINIMUMSETCOVER problem, string certificate) {
        if (string.IsNullOrWhiteSpace(certificate))
            throw new CertificateParseException(problem, certificate, "certificate is empty");
        List<List<string>> chosen;
        try {
            chosen = new UtilCollection(certificate).ToList()
                .Select(set => set.ToList().Select(element => element.ToString().Trim()).ToList()).ToList();
        } catch (Exception ex) {
            throw new CertificateParseException(problem, certificate, ex.Message);
        }
        return chosen.All(set => problem.subsets.Any(s => s.ToHashSet().SetEquals(set))) && Covers(problem, chosen);
    }

    /// <summary>Every element of U is in at least one of the chosen sets.</summary>
    internal static bool Covers(MINIMUMSETCOVER problem, IEnumerable<IReadOnlyList<string>> chosen) {
        var covered = new HashSet<string>(chosen.SelectMany(set => set));
        return problem.universe.All(covered.Contains);
    }
}
