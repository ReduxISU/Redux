using System.Text.RegularExpressions;
using API.Interfaces;
using SPADE;

namespace API.Problems.NPHard.NPH_WEIGHTEDMINIMUMSETCOVER.Verifiers;

[DefaultFor(typeof(WEIGHTEDMINIMUMSETCOVER))]
internal sealed class WeightedMinimumSetCoverSolutionVerifier : IVerifier<WEIGHTEDMINIMUMSETCOVER> {
    public const string CertificateExample = "({s2,s3},5)";
    public string verifierName { get; } = "Weighted Minimum Set Cover Solution Verifier";
    public string verifierDefinition { get; } = "Checks certificate syntax, distinct known identifiers, universe coverage and reported total weight. Accepts feasible suboptimal covers and does not check optimality. {} is an infeasible solver result and returns false. Expected O(L + k*(1+n)) time and O(L + k+n) space, where L is certificate length, k the number of selected subsets and n the universe size.";
    public string source { get; } = "Direct set coverage and checked objective evaluation.";
    public string sourceLink { get; } = "https://en.wikipedia.org/wiki/Set_cover_problem";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Corbin Hay" };
    public string certificate { get; } = CertificateExample;

    private static readonly Regex CertificateSyntax = new(
        @"\A\s*\(\s*\{\s*(?:" + WEIGHTEDMINIMUMSETCOVER.AtomSyntax
        + @"(?:\s*,\s*" + WEIGHTEDMINIMUMSETCOVER.AtomSyntax + @")*)?\s*\}\s*,\s*[0-9]+\s*\)\s*\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    public bool verify(WEIGHTEDMINIMUMSETCOVER problem, string certificateText) {
        if (certificateText?.Trim() == WEIGHTEDMINIMUMSETCOVER.InfeasibleAnswer) return false;
        var parsed = ParseCertificate(problem, certificateText!);
        int[] selected = parsed.Identifiers.Select(problem.SubsetIndex).ToArray();
        return problem.IsCover(selected) && problem.Value(selected) == parsed.Value;
    }

    internal static (IReadOnlyList<string> Identifiers, long Value) ParseCertificate(WEIGHTEDMINIMUMSETCOVER problem, string text) {
        try {
            if (text is null || !CertificateSyntax.IsMatch(text))
                throw new FormatException("certificate must be ({distinct subset identifiers},nonnegative total weight)");
            string compact = string.Concat(text.Where(c => !char.IsWhiteSpace(c)));
            // Preserve occurrences so a duplicate identifier cannot be erased by
            // SPADE's normal set deduplication before it is explicitly rejected.
            StringParser parser = new("{C | C is list}");
            parser.parse(compact.Replace('{', '(').Replace('}', ')'));
            UtilCollection root = parser["C"];
            long value = WEIGHTEDMINIMUMSETCOVER.NonnegativeInteger(root[1]);
            var identifiers = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (UtilCollection entry in root[0].ToList()) {
                string identifier = entry.ToString();
                if (!seen.Add(identifier)) throw new FormatException($"subset '{identifier}' is selected more than once");
                identifiers.Add(identifier);
            }
            return (identifiers.AsReadOnly(), value);
        } catch (Exception ex) when (ex is not OutOfMemoryException && ex is not CertificateParseException) {
            throw new CertificateParseException(problem, text, ex.Message, ex);
        }
    }
}
