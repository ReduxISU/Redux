using System.Globalization;
using API.Interfaces;
using API.Problems.NPComplete.NPC_CONVEXHULL.Solvers;
using API.Problems.NPComplete.NPC_CONVEXHULL.Verifiers;
using API.Problems.NPComplete.NPC_CONVEXHULL.Visualizations;
using SPADE;

namespace API.Problems.NPComplete.NPC_CONVEXHULL;

class CONVEXHULL : IProblem<ConvexHullSolver, ConvexHullVerifier, ConvexHullVisualization> {

    // --- Fields ---
    public string problemName { get; } = "Convex Hull";
    public string problemLink { get; } = "https://en.wikipedia.org/wiki/Convex_hull#Definitions";
    public string formalDefinition { get; } = "{X ⊆ ℝ² | output the extreme points of X forming the convex hull in counterclockwise order}";
    public string problemDefinition { get; } = "Given a set of points in the plane, compute the smallest convex polygon that contains all the points. The output is typically given as the vertices of the polygon in counterclockwise order. Points that lie on an edge of the hull but are not corners are not vertices and are left out.";
    public string inputDescription { get; } = "P, a set of points in the plane";
    public string outputDescription { get; } = "The vertices of the convex hull enclosing P, in counterclockwise order (any starting vertex is accepted by the verifier)";
    public string source { get; } = "de Berg, M.; van Kreveld, M.; Overmars, Mark; Schwarzkopf, O. (2008), Computational Geometry: Algorithms and Applications (3rd ed.), Springer";
    public string sourceFile { get; } = SourceFile.Path();
    public string sourceLink { get; } = "https://doi.org/10.1007/978-3-540-77974-2_1";
    public const string InstanceGrammar = "{(x,y)} | (x,y) are real-valued 2D points";
    private static readonly string _defaultInstance = "{(0,0),(4,0),(6,3),(4,6),(1,5),(-1,3),(2,2),(3,4),(1,1),(4,3)}";
    public string defaultInstance { get; } = _defaultInstance;
    public string instance { get; set; } = string.Empty;
    public string instanceFormat { get; } = $"Format: {InstanceGrammar} Example: {_defaultInstance}";
    public string certificateFormat { get; } =
        $"Format: {ConvexHullVerifier.CertificateGrammar} Example: {ConvexHullVerifier.CertificateExample}";
    public string wikiName { get; } = "";
    public ConvexHullSolver defaultSolver { get; } = new ConvexHullSolver();
    public ConvexHullVerifier defaultVerifier { get; } = new ConvexHullVerifier();
    public ConvexHullVisualization defaultVisualization { get; } = new ConvexHullVisualization();
    public string[] contributors { get; } = { "Bektur Akkabakov" };
    // Declared, not derived from the Problems/NPComplete/ folder — solvable in
    // polynomial time (e.g. Graham scan / gift wrapping); it just lives under
    // NPComplete/ for filing reasons.
    public SolverType solverType { get; } = SolverType.DivideAndConquer;
    public ComplexityClass complexityClass { get; } = ComplexityClass.P;
    public ProblemType problemType { get; } = ProblemType.ComputationalGeometry;
    // Variant (#616): Judgement call: "the smallest convex polygon" containing the points, though the hull is unique.
    public ProblemVariant problemVariant { get; } = ProblemVariant.Optimization;
    public List<(double x, double y)> points { get; set; }
    public List<(double x, double y)> convexHull { get; set; }
    public string solution { get; set; }

    // --- Properties ---
    // --- Methods and Constructors ---
    /// <summary>The point set X of the formal definition (the grammar names only a point's x and y), for the Big-O precheck (#843).</summary>
    public IReadOnlyList<SizeMeasure> SizeMeasures() => [
        SizeMeasure.Count("X", points.Count),
    ];

    public CONVEXHULL() : this(_defaultInstance) {
    }

    public CONVEXHULL(string stringInstance) {
        points = ParsePoints(stringInstance);
        convexHull = new List<(double x, double y)>();
        solution = string.Empty;
    }

    public List<(double x, double y)> ParsePoints(string s) {
        // SPADE's tokenizer doesn't tolerate whitespace between elements, so
        // insignificant spacing is stripped before handing the structure
        // (the set of (x,y) tuples) to UtilCollection to parse.
        UtilCollection collection = new UtilCollection(s.Replace(" ", ""));
        collection.assertUnordered();

        List<(double x, double y)> pointsList = collection.ToList().Select(point => {
            point.assertPair();
            double x = double.Parse(point[0].ToString(), CultureInfo.InvariantCulture);
            double y = double.Parse(point[1].ToString(), CultureInfo.InvariantCulture);
            // double.Parse also reads NaN, Infinity and numbers too large for a double (as infinity); none is a point (#806).
            if (!double.IsFinite(x) || !double.IsFinite(y))
                throw new ProblemParseException("CONVEXHULL", s, $"point ({point[0]},{point[1]}) must have finite numbers for x and y");
            return (x, y);
        }).ToList();

        this.points = pointsList;
        return pointsList;
    }
}
