using API.Interfaces;
using API.Problems.NPComplete.NPC_SETCOVER.Solvers;
using API.Problems.NPComplete.NPC_SETCOVER.Verifiers;
using API.Problems.NPComplete.NPC_SETCOVER.Visualizations;
using Microsoft.AspNetCore.Http.Features;
using SPADE;

namespace API.Problems.NPComplete.NPC_SETCOVER;

class SETCOVER : IProblem<SetCoverBruteForce, SetCoverVerifier, SetCoverDefaultVisualization> {

    // --- Fields ---
    public string problemName { get; } = "Set Cover";
    public string problemLink { get; } = "https://en.wikipedia.org/wiki/Set_cover_problem";
    public string formalDefinition { get; } = "Set Cover = {<U,S,K> | S is a collection of subsets of U, and at most K of them have a union equal to U}";
    public string problemDefinition { get; } = "Given a universe U of elements, a collection S of subsets of U, and a number K, the set cover problem asks whether at most K of the sets in S together contain every element of U.";
    public string inputDescription { get; } = "U, a universe of elements, S, a collection of subsets of U, and K, the maximum number of subsets";
    public string outputDescription { get; } = "True or False, whether at most K subsets from S can be chosen whose union is U";
    public string source { get; } = "Karp, Richard M. Reducibility among combinatorial problems. Complexity of computer computations. Springer, Boston, MA, 1972. 85-103.";
    public string sourceFile { get; } = SourceFile.Path();
    public string sourceLink { get; } = "https://cgi.di.uoa.gr/~sgk/teaching/grad/handouts/karp.pdf";
    public const string InstanceGrammar = "{(U,S,K) | U is set, S subset {a | a subset U}, K is int}";
    private static string _defaultInstance = "({1,2,3,4,5},{{1,2,3},{2,4},{3,4},{4,5}},3)";
    public string defaultInstance { get; } = _defaultInstance;
    public string instanceFormat { get; } = $"Format: {InstanceGrammar} Example: {_defaultInstance}";
    public string certificateFormat { get; } =
        $"Format: {SetCoverVerifier.CertificateGrammar} Example: {SetCoverVerifier.CertificateExample}";
    public string instance { get; set; } = string.Empty;
    private List<string> _universal = new List<string>();
    private List<List<string>> _subsets = new List<List<string>>();

    public string wikiName { get; } = "";
    private int _K = 3;
    public SetCoverBruteForce defaultSolver { get; } = new SetCoverBruteForce();
    public SetCoverVerifier defaultVerifier { get; } = new SetCoverVerifier();
    public SetCoverDefaultVisualization defaultVisualization { get; } = new SetCoverDefaultVisualization();
    public string[] contributors { get; } = { "Andrija Sevaljevic" };
    // Declared, not derived. SETCOVER is NP-complete (Karp, 1972).
    public ComplexityClass complexityClass { get; } = ComplexityClass.NPComplete;
    public ProblemType problemType { get; } = ProblemType.SetsAndPartitions;
    public ProblemVariant problemVariant { get; } = ProblemVariant.Decision;

    // --- Properties ---
    public List<string> universal {
        get {
            return _universal;
        }
        set {
            _universal = value;
        }
    }

    public List<List<string>> subsets {
        get {
            return _subsets;
        }
        set {
            _subsets = value;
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
    /// <summary>The grammar's parts, for the Big-O precheck (#843): the universe U, the subsets S and the cover size K.</summary>
    public IReadOnlyList<SizeMeasure> SizeMeasures() => [
        SizeMeasure.Count("U", universal.Count),
        SizeMeasure.Count("S", subsets.Count),
        SizeMeasure.Number("K", K),
    ];

    public SETCOVER() : this(_defaultInstance) {
    }
    public SETCOVER(string GInput) {
        instance = GInput;

        StringParser setcover = new(InstanceGrammar);
        setcover.parse(GInput);
        universal = setcover["U"].ToList().Select(node => node.ToString()).ToList();
        subsets = setcover["S"].ToList().Select(subset => subset.ToList().Select(item => item.ToString()).ToList()).ToList();
        _K = int.Parse(setcover["K"].ToString());
    }
}