using API.Interfaces;
using SPADE;

namespace API.Problems.NPComplete.NPC_EXACTCOVER.Verifiers;

class ExactCoverVerifier : IVerifier<EXACTCOVER> {

    public const string CertificateGrammar = "{T | T subset S, union of T = X, T pairwise disjoint}";
    public const string CertificateExample = "{{1,4},{3,5,6},{2,7}}";

    // --- Fields ---
    public string verifierName { get; } = "Exact Cover Solution Verifier";
    public string verifierDefinition { get; } = "This is a verifier for Exact Cover";
    public string source { get; } = "";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Caleb Eardley" };

    private string _certificate = "";

    public string certificate {
        get {
            return _certificate;
        }
    }


    // --- Methods Including Constructors ---
    public ExactCoverVerifier() {

    }
    /// <summary>
    /// The certificate's subsets. {} is the empty collection, which exactly covers an empty universe (#775), and
    /// {{}} holds one empty subset. Throws when the text isn't a set of sets.
    /// </summary>
    private static List<List<string>> parseCertificate(EXACTCOVER problem, string certificate) {
        try {
            UtilCollection subsets = new(certificate);
            subsets.assertUnordered();
            // Read as multisets, which keep repeats: a subset or an element given twice covers twice, and a set would hide it.
            return subsets.AsMultiset().ToList().Select(subset => {
                subset.assertUnordered();
                return subset.AsMultiset().ToList().Select(element => element.ToString()).ToList();
            }).ToList();
        } catch (Exception ex) {
            throw new CertificateParseException(problem, certificate, ex.Message, ex);
        }
    }
    //Example certificate "{{1,2,3},{2,3,4},{1,2}}"
    public bool verify(EXACTCOVER problem, string certificate) {
        List<List<string>> parsedCertificate = parseCertificate(problem, certificate);

        foreach (var subset_i in parsedCertificate) {
            bool inS = false;
            foreach (var subset_j in problem.S) {
                if (subset_i.OrderBy(e => e).SequenceEqual(subset_j.OrderBy(e => e))) {
                    inS = true;
                }
            }
            if (!inS) return false;
        }

        //Check that it is an exact cover
        List<string> cover = new List<string>();
        foreach (var subset in parsedCertificate) {
            foreach (string element in subset) {
                cover.Add(element);
            }
        }
        if (cover.OrderBy(e => e).SequenceEqual(problem.X.OrderBy(e => e))) {

            return true;
        }

        return false;
    }
}
