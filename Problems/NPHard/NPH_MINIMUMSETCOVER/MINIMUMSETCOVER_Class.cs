using API.Interfaces;
using SPADE;

namespace API.Problems.NPHard.NPH_MINIMUMSETCOVER;

class MINIMUMSETCOVER : IProblem {
    // --- Fields ---
    public string problemName { get; } = "Minimum Set Cover";
    public string problemLink { get; } = "https://en.wikipedia.org/wiki/Set_cover_problem";
    public string formalDefinition { get; } = "Given a finite set U and a collection S of subsets of U, find a smallest collection C subset of S whose union is U.";
    public string problemDefinition { get; } = "A set cover is a choice of sets from S that together contain every element of U. Minimum Set Cover asks for a set cover that uses as few sets as possible.";
    public string inputDescription { get; } = "U, a universe of elements, and S, a collection of subsets of U";
    public string outputDescription { get; } = "A smallest collection of sets from S whose union is U, or {} if no collection covers U";
    public string source { get; } = "Garey, Michael R. and Johnson, David S. Computers and Intractability: A Guide to the Theory of NP-Completeness. W. H. Freeman, 1979.";
    public string sourceFile { get; } = SourceFile.Path();
    public string wikiName { get; } = "";
    public string[] contributors { get; } = { "Michael Trosper" };

    public const string InstanceGrammar = "{(U,S) | U is set, S subset {a | a subset U}}";
    private const string _defaultInstance = "({1,2,3,4,5,6},{{1,2,3},{2,4},{3,5},{4,5,6},{1,6}})";
    public string defaultInstance { get; } = _defaultInstance;
    public string instance { get; }
    public string instanceFormat { get; } = $"Format: {InstanceGrammar} Example: {_defaultInstance}";
    public string certificateFormat { get; } = "The chosen sets, each written with its elements, in braces. Example: {{1,2,3},{4,5,6}}";
    public ComplexityClass complexityClass { get; } = ComplexityClass.NPHard;
    public ProblemType problemType { get; } = ProblemType.SetsAndPartitions;
    public ProblemVariant problemVariant { get; } = ProblemVariant.Optimization;

    public List<string> universe { get; } = [];
    public List<List<string>> subsets { get; } = [];

    public IReadOnlyList<SizeMeasure> SizeMeasures() => [SizeMeasure.Count("U", universe.Count), SizeMeasure.Count("S", subsets.Count)];

    // --- Methods Including Constructors ---
    public MINIMUMSETCOVER() : this(_defaultInstance) { }

    public MINIMUMSETCOVER(string instanceInput) {
        instance = instanceInput;
        try {
            StringParser parser = new(InstanceGrammar);
            parser.parse(instanceInput);
            universe = parser["U"].ToList().Select(element => element.ToString()).ToList();
            subsets = parser["S"].ToList().Select(set => set.ToList().Select(element => element.ToString()).ToList()).ToList();
        } catch (Exception ex) when (ex is not ProblemParseException) {
            throw new ProblemParseException(problemName, instanceInput, ex.Message);
        }
    }
}
