using System.Text.Json.Serialization;
using API.Interfaces;
using API.DummyClasses;
using API.Problems.NPComplete.NPC_KNAPSACK.Solvers;
using API.Problems.NPComplete.NPC_KNAPSACK.Verifiers;
using SPADE;


namespace API.Problems.NPComplete.NPC_KNAPSACK;

class KNAPSACK : IProblem<KnapsackBruteForce, KnapsackVerifier, DummyVisualization> {

    // --- Fields ---
    public string problemName { get; } = "Knapsack (Binary)";
    public string problemLink { get; } = "https://en.wikipedia.org/wiki/Knapsack_problem";

    public string formalDefinition { get; } = "KNAPSACK = {<H, W, V> | H is a multiset of items (w,v) and there is a subset of items in H whose collective weight is less than or equal to W and whose collective value is equal or greater than V.}";

    public string problemDefinition { get; } = "The 0-1 KNAPSACK decision problem is given a knapsack with a maximum capacity W and target value V and a multiset of n items x_1, x_2,... x_n with weights w_1,w_2,... w_n and values v_1,v_2,... v_n find the combination of singular items that provide at least V total value while weighing at most W in total.";

    public string inputDescription { get; } = "H, a multiset of items with weights and values, W, a weight capacity, and V, a target value";
    public string outputDescription { get; } = "True or False, whether a subset of items exists with weight at most W and value at least V";

    public string source { get; } = "Karp, Richard M. Reducibility among combinatorial problems. Complexity of computer computations. Springer, Boston, MA, 1972. 85-103.";
    public string sourceFile { get; } = SourceFile.Path();
    public string sourceLink { get; } = "https://cgi.di.uoa.gr/~sgk/teaching/grad/handouts/karp.pdf";

    public string[] contributors { get; } = { "Garret Stouffer", "Daniel Igbokwe" };

    public string instance { get; set; } = string.Empty;


    public const string InstanceGrammar = "{(i, w, v) | i is multiset, i subset int cross int, w is int, v is int}";
    private static readonly string _defaultInstance = "({(10,60),(20,100),(30,120)},50,220)";
    public string defaultInstance { get; } = _defaultInstance;
    public string instanceFormat { get; } =
        $"Format: {InstanceGrammar} (i is a multiset of (w1,v1),(w2,v2),... weight/value item pairs; an item written twice counts twice, w is the capacity W, v is the target value V) Example: {_defaultInstance}";
    public string certificateFormat { get; } =
        $"Format: {KnapsackVerifier.CertificateGrammar} Example: {KnapsackVerifier.CertificateExample}";


    public string wikiName { get; } = "Knapsack";

    /// <summary>
    /// Every item, as a (weight, value) pair, in the order written and with repeats kept (#628): an ordered collection, so two
    /// identical items are two entries. Built with <c>new UtilCollection(List&lt;UtilCollection&gt;)</c>, never as a SPADE set,
    /// which would keep one copy.
    /// </summary>
    public UtilCollection items { get; set; }

    private int _W = 0;

    public int V { get; set; }


    public KnapsackBruteForce defaultSolver { get; } = new KnapsackBruteForce();
    public KnapsackVerifier defaultVerifier { get; } = new KnapsackVerifier();
    public DummyVisualization defaultVisualization { get; } = new DummyVisualization();
    // Declared, not derived. KNAPSACK is NP-complete (Karp, 1972).
    public ComplexityClass complexityClass { get; } = ComplexityClass.NPComplete;
    public ProblemType problemType { get; } = ProblemType.MathematicalProgramming;
    public ProblemVariant problemVariant { get; } = ProblemVariant.Decision;

    // --- Properties ---
    public int W {
        get {
            return _W;
        }
        set {
            _W = value;
        }
    }

    // --- Methods Including Constructors ---
    /// <summary>The grammar's parts, for the Big-O precheck (#843): |i| items, the capacity w and the target value v.</summary>
    public IReadOnlyList<SizeMeasure> SizeMeasures() => [
        SizeMeasure.Count("i", items.ToList().Count),
        SizeMeasure.Number("w", W),
        SizeMeasure.Number("v", V),
    ];

    public KNAPSACK() : this(_defaultInstance) {

    }

    public KNAPSACK(string HWVInput) {
        instance = HWVInput;
        StringParser parser = new(InstanceGrammar);
        parser.parse(HWVInput);
        // The items are a multiset (#628): two identical items stay two items, in the order written.
        items = new UtilCollection(parser["i"].ToList());
        W = int.Parse(parser["w"].ToString());
        V = int.Parse(parser["v"].ToString());

        // A capacity and a weight are sizes, so neither can be negative (#793): the DP sizes its table by W and indexes it
        // by W minus a weight. Zero is allowed, and values are not limited.
        if (W < 0)
            throw new ProblemParseException(problemName, HWVInput, $"the capacity W ({W}) must not be negative");
        foreach (UtilCollection item in items) {
            int weight = int.Parse(item[0].ToString());
            if (weight < 0)
                throw new ProblemParseException(problemName, HWVInput, $"the item {item} has weight {weight}; a weight must not be negative");
        }
    }
}