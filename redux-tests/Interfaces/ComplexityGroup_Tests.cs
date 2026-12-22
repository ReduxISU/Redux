using System.Net;
using System.Text.Json;
using API.Interfaces;
using Xunit;

namespace redux_tests;
#pragma warning disable CS1591

// The shared complexity scale (#1098): a solver's group is worked out from its Big-O (MathematicalFunction.ClassifyGrowth),
// a reduction's is its declared bucket on the same scale (ComplexityGroups).
public class ComplexityGroup_Tests : IClassFixture<AppFactory> {
    private readonly HttpClient _client;

    public ComplexityGroup_Tests(AppFactory factory) {
        _client = factory.CreateClient();
    }

    private static ComplexityGroup Classify(string expression, string numberParts) =>
        new MathematicalFunction(expression).ClassifyGrowth(
            numberParts.Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal));

    // ── The classifier ────────────────────────────────────────────────────────

    // Big-Os from the repo's solvers, with the number parts their problem reports (SizeMeasure.Number).
    [Theory]
    [InlineData("1", "", ComplexityGroup.Constant)]                                                          // DeutschClassicalSolver
    [InlineData("n", "", ComplexityGroup.Linear)]                                                            // BernsteinVaziraniClassicalSolver
    [InlineData("|E|", "", ComplexityGroup.Linear)]                                                          // TwoApproximationVertexCover
    [InlineData("|N| + |E|", "", ComplexityGroup.Linear)]                                                    // KosarajuSolver
    [InlineData("|X| * log |X|", "", ComplexityGroup.LogLinear)]                                             // ConvexHullSolver
    [InlineData("|E| log |E|", "", ComplexityGroup.LogLinear)]                                               // KruskalSolver
    [InlineData("(|N| + |E|) log |N|", "", ComplexityGroup.LogLinear)]                                       // SSSPSolver
    [InlineData("|i| * log(|i|)", "", ComplexityGroup.LogLinear)]                                            // MaximumValueKnapsackModifiedGreedySolver
    [InlineData("|S|^2", "C,K", ComplexityGroup.Quadratic)]                                                  // BinPackingFFD
    [InlineData("|N| * (|N| + |E|)", "K", ComplexityGroup.Quadratic)]                                        // GreedyVertexCover
    [InlineData("|N|^2 + |E|", "K", ComplexityGroup.Quadratic)]                                              // GraphColoringGreedy
    [InlineData("|x| * |y|", "", ComplexityGroup.Quadratic)]                                                 // EditDistanceDPSolver
    [InlineData("|S|^2 / 0.05", "T", ComplexityGroup.Quadratic)]                                             // FastApproximation
    [InlineData("30000 * |variables| * |phi|", "", ComplexityGroup.Quadratic)]                               // WalkSAT
    [InlineData("min(10000, 2^(2*|variables|/3)) * |variables| * |phi|", "", ComplexityGroup.Quadratic)]     // PPZ: at most 10,000 trials
    [InlineData("min(1000, (4/3)^|variables|) * |variables| * |phi|", "", ComplexityGroup.Quadratic)]        // Schoning: at most 1,000 trials
    [InlineData("|N| * |E| log |E|", "", ComplexityGroup.Polynomial)]                                        // PrimSolver
    [InlineData("|N|^3", "", ComplexityGroup.Polynomial)]                                                    // MinCutStoerWagner
    [InlineData("|N| * |E|^2", "", ComplexityGroup.Polynomial)]                                              // MinSTCutSolver
    [InlineData("5000 * |b| * |c|^2", "", ComplexityGroup.Polynomial)]                                       // IntegerLinearProgrammingHeuristicSolver
    [InlineData("k^2 log k + n*k", "", ComplexityGroup.Polynomial)]                                          // LosslessDataCompressionSolver
    [InlineData("2^|N| * (|N| + |E|)", "", ComplexityGroup.Exponential)]                                     // MaxCutSolver
    [InlineData("K^|S|", "C,K", ComplexityGroup.Exponential)]                                                // BinPackingBruteForce
    [InlineData("C(|N|, K) * K^2 * (|E| + 1)", "K", ComplexityGroup.Exponential)]                            // CliqueBruteForce
    [InlineData("2^K * (|N| + |E|)", "K", ComplexityGroup.Exponential)]                                      // VertexCoverBoundedSearchTree
    [InlineData("K * (|N| + |E|) + 2^(2K) * |E|", "K", ComplexityGroup.Exponential)]                         // VertexCoverBussKernelization
    [InlineData("|N|^(K+1)", "K", ComplexityGroup.Exponential)]                                              // DominatingSetForcedVertex
    [InlineData("(min(K, |N|)+1)^|N| * |N|^2 * (|E| + 1)", "K", ComplexityGroup.Exponential)]                // GraphColoringBruteForce
    [InlineData("min(2^|S|, K * C(|S|, min(K, |S|/2))) * K * |U|^2", "K", ComplexityGroup.Exponential)]      // SetCoverBruteForce
    [InlineData("C(|M|, |X|) * |X|^2", "", ComplexityGroup.Exponential)]                                     // ThreeDimensionalMatchingBruteForce
    [InlineData("n ^ (n^2)", "", ComplexityGroup.Exponential)]                                               // SudokuSolver
    [InlineData("|i| * w", "v,w", ComplexityGroup.Exponential)]                                              // KnapsackDP: pseudo-polynomial
    [InlineData("|C| * X", "X", ComplexityGroup.Exponential)]                                                // ChangeMakingDP: pseudo-polynomial
    [InlineData("sqrt(i)", "i", ComplexityGroup.Exponential)]                                                // PrimeFactorSolver: trial division
    [InlineData("|N|! * |N| * (|E| + 1)", "K", ComplexityGroup.Factorial)]                                   // TSPBruteForce
    [InlineData("|N|^2 * |N|!", "K", ComplexityGroup.Factorial)]                                             // TSPBranchAndBound
    [InlineData("n!", "n", ComplexityGroup.Factorial)]                                                       // NQueensBacktracking
    public void RepoBigOs_ClassifyToTheirGroup(string expression, string numberParts, ComplexityGroup expected) {
        Assert.Equal(expected, Classify(expression, numberParts));
    }

    [Theory]
    [InlineData("7", "", ComplexityGroup.Constant)]
    [InlineData("1^n", "", ComplexityGroup.Constant)]                          // a constant base no bigger than 1
    [InlineData("log n", "", ComplexityGroup.Logarithmic)]
    [InlineData("log(log n)", "", ComplexityGroup.Logarithmic)]
    [InlineData("(log n)^3", "", ComplexityGroup.Linear)]                      // polylog: under n, over log n
    [InlineData("sqrt(n)", "", ComplexityGroup.Linear)]                        // under n, over log n
    [InlineData("|N| - 1", "", ComplexityGroup.Linear)]                        // a difference: its first operand
    [InlineData("|N| / |E|", "", ComplexityGroup.Linear)]                      // a divisor is taken to be at least 1
    [InlineData("n * log n * log n", "", ComplexityGroup.Quadratic)]           // n log^2 n: over n log n, under n^2
    [InlineData("n^1.5", "", ComplexityGroup.Quadratic)]
    [InlineData("C(|N|, 2)", "", ComplexityGroup.Quadratic)]                   // a fixed k: about n^k
    [InlineData("n^2 log n", "", ComplexityGroup.Polynomial)]                  // over n^2
    [InlineData("C(|N|, 3)", "", ComplexityGroup.Polynomial)]
    [InlineData("|i| * w", "", ComplexityGroup.Quadratic)]                     // w a size, not a number part
    [InlineData("sqrt(i)", "", ComplexityGroup.Linear)]
    [InlineData("min(K, |N|) * |N|", "K", ComplexityGroup.Quadratic)]          // a number bounded by a size
    [InlineData("log K * |N|", "K", ComplexityGroup.Quadratic)]                // a number's length grows like a size
    [InlineData("K", "K", ComplexityGroup.Exponential)]                        // a number's value
    [InlineData("max(|N|, 2^|N|)", "", ComplexityGroup.Exponential)]
    [InlineData("2^|N| * |N|!", "", ComplexityGroup.Factorial)]                // factorial beats exponential
    [InlineData("min(2^|N|, |N|!)", "", ComplexityGroup.Exponential)]          // min: the faster
    public void EdgeCases_ClassifyToTheFastestGroupThatContainsThem(string expression, string numberParts, ComplexityGroup expected) {
        Assert.Equal(expected, Classify(expression, numberParts));
    }

    [Theory]
    [InlineData("log(2^n)")]      // a logarithm of an exponential: write the exponent
    [InlineData("n % 2")]
    [InlineData("n^(-1)")]
    [InlineData("foo(n)")]
    [InlineData("n +")]           // does not parse
    public void UnreadableNotation_Throws(string expression) {
        Assert.Throws<FormatException>(() => Classify(expression, ""));
    }

    // ── The scale ─────────────────────────────────────────────────────────────

    // Ranking compares values, so the members must stay in this order (Redux_Frontend's option keys).
    [Fact]
    public void Members_AreOrderedFastestToSlowest() {
        Assert.Equal(
            ["Unclassified", "Constant", "Logarithmic", "Linear", "LogLinear", "Quadratic", "Polynomial", "Exponential", "Factorial"],
            Enum.GetValues<ComplexityGroup>().Order().Select(g => g.ToString()));
        Assert.Equal(0, (int)ComplexityGroup.Unclassified);
        Assert.Equal("Log-linear", TagVocabulary.Options(typeof(ComplexityGroup)).Single(o => o.Name == "LogLinear").Label);
    }

    [Fact]
    public void DeclaredBuckets_MapByName_ExceptLinearithmic() {
        foreach (var bucket in Enum.GetValues<ReductionComplexityBucket>())
            Assert.Equal(bucket == ReductionComplexityBucket.Linearithmic ? "LogLinear" : bucket.ToString(), ComplexityGroups.From(bucket).ToString());
        foreach (var bucket in Enum.GetValues<SolverComplexityBucket>())
            Assert.Equal(bucket.ToString(), ComplexityGroups.From(bucket).ToString());
    }

    // The old reduction scale ranks in the same order as the shared one, so ranking reductions by group changes nothing.
    [Fact]
    public void DeclaredReductionBuckets_KeepTheirOrderOnTheSharedScale() {
        var buckets = Enum.GetValues<ReductionComplexityBucket>().Order().ToList();
        Assert.Equal(buckets.Select(ComplexityGroups.From), buckets.Select(ComplexityGroups.From).Order());
    }

    [Theory]
    [InlineData(ComplexityGroup.Unclassified, SolverComplexityBucket.Unclassified)]
    [InlineData(ComplexityGroup.Constant, SolverComplexityBucket.Polynomial)]
    [InlineData(ComplexityGroup.LogLinear, SolverComplexityBucket.Polynomial)]
    [InlineData(ComplexityGroup.Quadratic, SolverComplexityBucket.Polynomial)]
    [InlineData(ComplexityGroup.Polynomial, SolverComplexityBucket.Polynomial)]
    [InlineData(ComplexityGroup.Exponential, SolverComplexityBucket.Exponential)]
    [InlineData(ComplexityGroup.Factorial, SolverComplexityBucket.Factorial)]
    public void OldSolverBucket_IsDerivedFromTheGroup(ComplexityGroup group, SolverComplexityBucket bucket) {
        Assert.Equal(bucket, ComplexityGroups.ToSolverBucket(group));
    }

    // ── Where a solver's group comes from ─────────────────────────────────────

    // A struct: ProblemProvider.Solvers, which reflects over every assembly, lists classes only.
    private struct FakeSolver : ISolver {
        public string solverName => "Fake";
        public string solverDefinition => "";
        public string source => "";
        public string sourceFile => "";
        public string[] contributors => [];
        public bool timerHasExpired { get; set; }
        public string solve(string problem) => "";
        public SolverType solverType { get; init; }
        public MathematicalFunction? timeComplexity { get; init; }
        public SolverComplexityBucket complexityBucket { get; init; }
    }

    [Fact]
    public void ASolversGroup_ComesFromItsBigO_OverItsDeclaredBucket() {
        var solver = new FakeSolver { timeComplexity = new("|N|^2"), complexityBucket = SolverComplexityBucket.Exponential };
        Assert.Null(ComplexityGroups.FallbackReason(solver));
        Assert.Equal(ComplexityGroup.Quadratic, ComplexityGroups.Of(solver));
    }

    [Fact]
    public void WithoutAReadableBigO_OrOnTheQuantumService_ASolverFallsBackToItsDeclaredBucket() {
        var none = new FakeSolver { complexityBucket = SolverComplexityBucket.Exponential };
        var unreadable = new FakeSolver { timeComplexity = new("foo(n)"), complexityBucket = SolverComplexityBucket.Factorial };
        var quantum = new FakeSolver { solverType = SolverType.Quantum, timeComplexity = new("1") };
        Assert.Equal(ComplexityGroup.Exponential, ComplexityGroups.Of(none));
        Assert.Equal(ComplexityGroup.Factorial, ComplexityGroups.Of(unreadable));
        Assert.Equal(ComplexityGroup.Unclassified, ComplexityGroups.Of(quantum));
        Assert.All(new[] { none, unreadable, quantum }, s => Assert.NotNull(ComplexityGroups.FallbackReason(s)));
    }

    // Only the quantum solvers and the placeholder fall back today; any other solver whose Big-O can't be read shows up here.
    [Fact]
    public void EveryClassicalSolverWithABigO_GetsItsGroupFromIt() {
        var fallbacks = ProblemProvider.Solvers.Values
            .Select(t => (Type: t, Solver: (ISolver)Activator.CreateInstance(t)!))
            .Where(s => s.Solver.timeComplexity != null && !s.Solver.solverType.HasFlag(SolverType.Quantum))
            .Select(s => (s.Type.Name, Reason: ComplexityGroups.FallbackReason(s.Solver)))
            .Where(s => s.Reason != null)
            .Select(s => $"{s.Name}: {s.Reason}")
            .ToList();
        Assert.True(fallbacks.Count == 0, "Big-Os the complexity group can't read:\n" + string.Join("\n", fallbacks));
    }

    // ── The API ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task ReductionsGraph_EveryEdgeSendsItsGroupBesideItsBucket() {
        var response = await _client.GetAsync("/Navigation/Reductions", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        int edges = 0;
        foreach (var from in doc.RootElement.EnumerateObject())
            foreach (var to in from.Value.EnumerateObject())
                foreach (var edge in to.Value.EnumerateArray()) {
                    var bucket = Enum.Parse<ReductionComplexityBucket>(edge.GetProperty("complexityBucket").GetString()!);
                    Assert.Equal(ComplexityGroups.From(bucket).ToString(), edge.GetProperty("complexityGroup").GetString());
                    edges++;
                }
        Assert.True(edges > 0);
    }

    [Fact]
    public async Task AllInfo_EveryReductionSendsItsGroupBesideItsDeclaredBucket() {
        var body = await _client.GetStringAsync("/Navigation/Batch/allInfo", TestContext.Current.CancellationToken);
        var map = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(body)!;
        int checkedReductions = 0;
        foreach (var (_, type) in ProblemProvider.Reductions) {
            if (!map.TryGetValue(type.Name, out var element) || element.ValueKind != JsonValueKind.Object) continue;
            IReduction reduction;
            try { reduction = (IReduction)Activator.CreateInstance(type)!; } catch { continue; } // as allInfo skips it
            Assert.Equal(reduction.complexityBucket.ToString(), element.GetProperty("complexityBucket").GetString());
            Assert.Equal(ComplexityGroups.Of(reduction).ToString(), element.GetProperty("complexityGroup").GetString());
            checkedReductions++;
        }
        Assert.True(checkedReductions > 0);
    }
}
