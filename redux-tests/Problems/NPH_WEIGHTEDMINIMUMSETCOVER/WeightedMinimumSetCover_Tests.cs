using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using API.Interfaces;
using API.Interfaces.Steps;
using API.Problems.NPHard.NPH_WEIGHTEDMINIMUMSETCOVER;
using API.Problems.NPHard.NPH_WEIGHTEDMINIMUMSETCOVER.Solvers;
using API.Problems.NPHard.NPH_WEIGHTEDMINIMUMSETCOVER.Verifiers;
using SPADE;
using Xunit;

namespace redux_tests;
#pragma warning disable CS1591

public class WeightedMinimumSetCover_Tests(ITestOutputHelper output) {
    internal const string GreedyTrap = "({a,b},((both,{a,b},3),(aOnly,{a},1),(bOnly,{b},3)))";

    internal static ISolver<WEIGHTEDMINIMUMSETCOVER>[] Solvers() => [
        new WeightedMinimumSetCoverBruteForceSolver(), new WeightedMinimumSetCoverBranchAndBoundSolver(),
        new WeightedMinimumSetCoverGreedySolver(),
    ];

    [Theory]
    [InlineData(WEIGHTEDMINIMUMSETCOVER.DefaultInstance, 5)]
    [InlineData("({},())", 0)]
    [InlineData("({},((empty,{},9)))", 0)]
    [InlineData("({a},((empty,{},0),(s,{a},0)))", 0)]
    [InlineData("({a,b},((x,{a},2),(y,{b},2),(z,{a,b},4)))", 4)]
    [InlineData("({a,a,b},((x,{a,a},1),(y,{b,b},1)))", 2)]
    [InlineData("({a},((x,{a},9223372036854775807)))", long.MaxValue)]
    [InlineData("({a,b},((x,{a},9223372036854775806),(y,{b},1)))", long.MaxValue)]
    public void KnownOptima_AllSolversReturnFeasibleDeterministicCertificates(string input, long expected) {
        var problem = new WEIGHTEDMINIMUMSETCOVER(input);
        foreach (var solver in Solvers()) {
            string certificate = solver.solve(problem);
            Assert.True(new WeightedMinimumSetCoverSolutionVerifier().verify(problem, certificate));
            Assert.True(new WeightedMinimumSetCoverOptimalityVerifier().verify(problem, certificate));
            Assert.Equal(expected, WeightedMinimumSetCoverSolutionVerifier.ParseCertificate(problem, certificate).Value);
            Assert.Equal(certificate, solver.solve(problem));
            Assert.Equal(certificate, ((ISolver)solver).solve(input));
        }
    }

    [Theory]
    [InlineData("({a},())")]
    [InlineData("({a,b},((x,{a},1)))")]
    [InlineData("({a},((x,{},0)))")]
    public void ValidInfeasibleInstances_AreDistinctFromEmptyCovers(string input) {
        var problem = new WEIGHTEDMINIMUMSETCOVER(input);
        foreach (var solver in Solvers()) Assert.Equal(WEIGHTEDMINIMUMSETCOVER.InfeasibleAnswer, solver.solve(problem));
        foreach (IVerifier<WEIGHTEDMINIMUMSETCOVER> verifier in new IVerifier<WEIGHTEDMINIMUMSETCOVER>[] {
            new WeightedMinimumSetCoverSolutionVerifier(), new WeightedMinimumSetCoverOptimalityVerifier() }) {
            Assert.False(verifier.verify(problem, "{}"));
            Assert.False(verifier.verify(problem, "({},0)"));
            Assert.True(verifier.verify(new WEIGHTEDMINIMUMSETCOVER("({},())"), "({},0)"));
        }
    }

    [Fact]
    public void IdenticalContents_RemainDistinctAndUseIdentifiers() {
        var problem = new WEIGHTEDMINIMUMSETCOVER("({a},((expensive,{a},8),(cheap,{a},2),(alsoCheap,{a},2)))");
        Assert.Equal(3, problem.subsets.Count);
        Assert.True(new WeightedMinimumSetCoverSolutionVerifier().verify(problem, "({expensive,cheap},10)"));
        Assert.False(new WeightedMinimumSetCoverOptimalityVerifier().verify(problem, "({expensive},8)"));
        Assert.True(new WeightedMinimumSetCoverOptimalityVerifier().verify(problem, "({cheap},2)"));
        Assert.True(new WeightedMinimumSetCoverOptimalityVerifier().verify(problem, "({alsoCheap},2)"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("garbage")]
    [InlineData("({},()) trailing")]
    [InlineData("({},())\0")]
    [InlineData("({a},((s,{a},1\0)))")]
    [InlineData("({a},((s,{a},-1)))")]
    [InlineData("({a},((s,{a},+1)))")]
    [InlineData("({a},((s,{a},1.5)))")]
    [InlineData("({a},((s,{a},1e2)))")]
    [InlineData("({a},((s,{a},١)))")]
    [InlineData("({a},((s,{a},9223372036854775808)))")]
    [InlineData("({a},((s,{a},9223372036854775807),(t,{},1)))")]
    [InlineData("({a},((s,{a},1),(s,{a},1)))")]
    [InlineData("({a},((s,{b},1)))")]
    [InlineData("({a},(s,{a},1))")]
    [InlineData("({a},{(s,{a},1)})")]
    [InlineData("({a},((s,{a},1,2)))")]
    [InlineData("({a},((s,{a},1)),0)")]
    [InlineData("({a},((s,{a},1),))")]
    [InlineData("({a},((s,{a},1),,(t,{a},2)))")]
    [InlineData("({a,},((s,{a},1)))")]
    [InlineData("({a},((s,{a,},1)))")]
    [InlineData("({a},((s p,{a},1)))")]
    [InlineData("({a},((s,{a},1 2)))")]
    [InlineData("({a},((s,{a},1)))({a},())")]
    public void InvalidInstances_ThrowProblemParseErrors(string input) =>
        Assert.Throws<ProblemParseException>(() => new WEIGHTEDMINIMUMSETCOVER(input));

    [Fact]
    public void WhitespaceScalarNamesAndExecutableGrammar_AreSupported() {
        const string input = " \n( { a-b,α,1 } , ( ( set_1 , { α, a-b,1 }, 0002 ) ) ) \t";
        var problem = new WEIGHTEDMINIMUMSETCOVER(input);
        Assert.Equal(2, problem.subsets[0].Weight);
        Assert.True(new WeightedMinimumSetCoverSolutionVerifier().verify(problem, " ( { set_1 } , 02 ) "));
        new StringParser(WEIGHTEDMINIMUMSETCOVER.InstanceGrammar).parse(WEIGHTEDMINIMUMSETCOVER.DefaultInstance);
    }

    [Theory]
    [InlineData("({s2,s3},5)", true, true)]
    [InlineData("({s1,s4},7)", true, false)]
    [InlineData("({s1,s2,s3,s4},12)", true, false)]
    [InlineData("({s2,s3},4)", false, false)]
    [InlineData("({s1},5)", false, false)]
    [InlineData("({unknown},0)", false, false)]
    [InlineData("({S2,s3},5)", false, false)]
    [InlineData("({},0)", false, false)]
    [InlineData("{}", false, false)]
    public void Verifiers_SeparateCoverageValueAndOptimality(string certificate, bool feasible, bool optimal) {
        var problem = new WEIGHTEDMINIMUMSETCOVER();
        Assert.Equal(feasible, new WeightedMinimumSetCoverSolutionVerifier().verify(problem, certificate));
        Assert.Equal(optimal, new WeightedMinimumSetCoverOptimalityVerifier().verify(problem, certificate));
    }

    [Theory]
    [InlineData("")]
    [InlineData("garbage")]
    [InlineData("({s2,s3},5)trailing")]
    [InlineData("({s2,s3},5)\0")]
    [InlineData("({s2,s2,s3},7)")]
    [InlineData("({s2,s3},-1)")]
    [InlineData("({s2,s3},+5)")]
    [InlineData("({s2,s3},5.0)")]
    [InlineData("({s2,s3},9223372036854775808)")]
    [InlineData("({s2,s3},5\0)")]
    [InlineData("({s2,s3,},5)")]
    [InlineData("({s2,,s3},5)")]
    [InlineData("((s2,s3),5)")]
    [InlineData("({s2,s3},5,1)")]
    [InlineData("({s2,s3},5 0)")]
    public void MalformedCertificates_ThrowBeforeCheckingOptimality(string text) {
        var problem = new WEIGHTEDMINIMUMSETCOVER();
        Assert.Throws<CertificateParseException>(() => new WeightedMinimumSetCoverSolutionVerifier().verify(problem, text));
        Assert.Throws<CertificateParseException>(() => new WeightedMinimumSetCoverOptimalityVerifier().verify(problem, text));
    }

    [Fact]
    public void BranchAndBound_ImprovesGreedyAndHandlesSearchBeyondBruteForceLimit() {
        foreach (int extras in new[] { 0, 21, 1000 }) {
            var problem = new WEIGHTEDMINIMUMSETCOVER(WithEmptySubsets(extras));
            var solver = new WeightedMinimumSetCoverBranchAndBoundSolver();
            Assert.Equal("({both},3)", solver.solve(problem));
            Assert.True(solver.PrunedBranches > 0);
            Assert.True(new WeightedMinimumSetCoverOptimalityVerifier().verify(problem, "({both},3)"));
            Assert.False(new WeightedMinimumSetCoverOptimalityVerifier().verify(problem, "({aOnly,both},4)"));
            Assert.Equal("({aOnly,both},4)", ((ISolver<WEIGHTEDMINIMUMSETCOVER>)new WeightedMinimumSetCoverGreedySolver()).solve(problem));
            if (extras > 0)
                Assert.Throws<ExactSearchLimitExceededException>(() => new WeightedMinimumSetCoverBruteForceSolver().solve(problem));
        }
    }

    internal static string WithEmptySubsets(int count) => GreedyTrap[..^2]
        + string.Concat(Enumerable.Range(0, count).Select(i => $",(empty{i},{{}},0)")) + "))";

    [Fact]
    public void LowerBound_UsesMaximumNotSumAndChecksRemainingFeasibility() {
        // Both uncovered elements can be covered by one cost-3 subset. Summing
        // their cheapest costs would incorrectly prune the improving branch.
        var problem = new WEIGHTEDMINIMUMSETCOVER("({a,b,c},((decoy,{a},1),(pair,{a,b},3),(last,{c},1)))");
        var solver = new WeightedMinimumSetCoverBranchAndBoundSolver();
        string answer = solver.solve(problem);
        Assert.Equal(4, WeightedMinimumSetCoverSolutionVerifier.ParseCertificate(problem, answer).Value);
        Assert.True(problem.IsCover(WeightedMinimumSetCoverSolutionVerifier.ParseCertificate(problem, answer).Identifiers.Select(problem.SubsetIndex).ToArray()));
        Assert.True(solver.SearchNodes > 1);
        Assert.True(solver.PrunedBranches > 0);
    }

    [Fact]
    public void ExactRatioComparison_DoesNotRoundInt64WeightsToDouble() {
        var problem = new WEIGHTEDMINIMUMSETCOVER("({a,b},((x,{a},4611686018427387903),(y,{a,b},4611686018427387904)))");
        Assert.Equal("({y},4611686018427387904)", ((ISolver<WEIGHTEDMINIMUMSETCOVER>)new WeightedMinimumSetCoverGreedySolver()).solve(problem));
        // Equal gains with almost equal weights must distinguish values above 2^53.
        problem = new WEIGHTEDMINIMUMSETCOVER("({a},((x,{a},4503599627370496001),(y,{a},4503599627370496000)))");
        Assert.Equal("({y},4503599627370496000)", ((ISolver<WEIGHTEDMINIMUMSETCOVER>)new WeightedMinimumSetCoverGreedySolver()).solve(problem));
    }

    [Fact]
    public void Greedy_RecordsTypedChoicesAndEmptyOrInfeasibleDoneSteps() {
        ISolver solver = new WeightedMinimumSetCoverGreedySolver();
        foreach (string input in new[] { WEIGHTEDMINIMUMSETCOVER.DefaultInstance, "({},())", "({a},())" }) {
            var run = solver.Run(input, true);
            Assert.Equal(typeof(ChosenSets), run.StepShape);
            Assert.True(run.Incremental);
            Assert.Equal(solver.Run(input, false).Answer, run.Answer);
            var steps = run.Steps.Cast<SolverStep<ChosenSets>>().ToArray();
            Assert.Equal(StepEvent.Done, steps[^1].Event);
            Assert.Equal(run.Answer != "{}", steps[^1].Ok);
            if (run.Answer != "{}") {
                var parsed = WeightedMinimumSetCoverSolutionVerifier.ParseCertificate(new(input), run.Answer);
                Assert.Equal(new ChosenSets(parsed.Identifiers), steps[^1].Partial);
            }
        }
    }

    [Fact]
    public void SolverLimitsAndPreexpiredRuns_DoNotReturnIncumbents() {
        var large = new WEIGHTEDMINIMUMSETCOVER(WithEmptySubsets(21));
        Assert.Throws<ExactSearchLimitExceededException>(() => new WeightedMinimumSetCoverBruteForceSolver().solve(large));
        foreach (var solver in Solvers()) {
            solver.timerHasExpired = true;
            foreach (string input in new[] { WEIGHTEDMINIMUMSETCOVER.DefaultInstance, "({},())", "({a},())" })
                Assert.Equal(SolveRun.TimedOutAnswer, solver.solve(new(input)));
            solver.timerHasExpired = false;
            Assert.True(new WeightedMinimumSetCoverSolutionVerifier().verify(new(), solver.solve(new WEIGHTEDMINIMUMSETCOVER())));
        }
    }

    [Theory]
    [InlineData(862)]
    [InlineData(1979)]
    [InlineData(603)]
    public void RandomInstances_AgreeWithIndependentOracleAndExactHarmonicBound(int seed) {
        var random = new Random(seed);
        for (int trial = 0; trial < 80; trial++) {
            int n = random.Next(0, 8), m = random.Next(0, 12);
            int[] masks = Enumerable.Range(0, m).Select(_ => random.Next(1 << n)).ToArray();
            long[] weights = Enumerable.Range(0, m).Select(_ => trial % 3 == 0
                ? random.NextInt64(0, long.MaxValue / Math.Max(1, m)) : random.NextInt64(0, 15)).ToArray();
            CompareWithOracle(n, masks, weights);
        }
    }

    [Fact]
    public void ExhaustiveBoundary_CompletesAndAgreesWithIndependentOracle() {
        var random = new Random(86220);
        int[] masks = Enumerable.Range(0, 20).Select(_ => random.Next(1 << 4)).ToArray();
        long[] weights = Enumerable.Range(0, 20).Select(_ => random.NextInt64(0, 10)).ToArray();
        CompareWithOracle(4, masks, weights);
    }

    [Fact]
    public void ExplicitStack_HandlesDeepForcedSelectionsWithoutRecursion() {
        const int count = 1000;
        string universe = "{" + string.Join(",", Enumerable.Range(0, count).Select(i => $"e{i}")) + "}";
        string triples = string.Join(",", Enumerable.Range(0, count).Select(i => $"(s{i},{{e{i}}},1)"));
        var problem = new WEIGHTEDMINIMUMSETCOVER($"({universe},({triples}))");
        string result = new WeightedMinimumSetCoverBranchAndBoundSolver().solve(problem);
        Assert.True(new WeightedMinimumSetCoverSolutionVerifier().verify(problem, result));
        Assert.Equal(count, WeightedMinimumSetCoverSolutionVerifier.ParseCertificate(problem, result).Value);
    }

    private static void CompareWithOracle(int n, int[] masks, long[] weights) {
        // The oracle uses raw integer coverage masks and BigInteger objectives;
        // it shares no feasibility, objective, parsing or bound code with solvers.
        BigInteger? optimum = null;
        for (int selection = 0; selection < (1 << masks.Length); selection++) {
            int coverage = 0;
            BigInteger value = 0;
            for (int i = 0; i < masks.Length; i++) {
                if ((selection & (1 << i)) == 0) continue;
                coverage |= masks[i]; value += weights[i];
            }
            if (coverage == (1 << n) - 1 && (optimum is null || value < optimum)) optimum = value;
        }
        var problem = new WEIGHTEDMINIMUMSETCOVER(Instance(n, masks, weights));
        foreach (var solver in Solvers()) {
            string certificate = solver.solve(problem);
            if (optimum is null) { Assert.Equal("{}", certificate); continue; }
            var parsed = WeightedMinimumSetCoverSolutionVerifier.ParseCertificate(problem, certificate);
            int[] indices = parsed.Identifiers.Select(s => int.Parse(s.AsSpan(1), CultureInfo.InvariantCulture)).ToArray();
            Assert.Equal(indices.Length, indices.Distinct().Count());
            Assert.Equal(parsed.Identifiers.Order(StringComparer.Ordinal), parsed.Identifiers);
            int coverage = indices.Aggregate(0, (mask, i) => mask | masks[i]);
            BigInteger actual = indices.Aggregate(BigInteger.Zero, (sum, i) => sum + weights[i]);
            Assert.Equal((1 << n) - 1, coverage);
            Assert.Equal(actual, parsed.Value);
            Assert.True(new WeightedMinimumSetCoverSolutionVerifier().verify(problem, certificate));
            if (solver is not WeightedMinimumSetCoverGreedySolver) {
                Assert.Equal(optimum.Value, actual);
            } else {
                int d = masks.Length == 0 ? 0 : masks.Max(mask => BitOperations.PopCount((uint)mask));
                BigInteger numerator = 0, denominator = 1;
                for (int i = 1; i <= d; i++) { numerator = numerator * i + denominator; denominator *= i; }
                Assert.True(actual * denominator <= numerator * optimum.Value, $"H({d}) guarantee failed for {problem.instance}");
            }
        }
    }

    internal static string Instance(int n, int[] masks, long[] weights) {
        string universe = "{" + string.Join(",", Enumerable.Range(0, n).Select(i => $"e{i}")) + "}";
        string subsets = string.Join(",", masks.Select((mask, i) => "(s" + i + ",{" +
            string.Join(",", Enumerable.Range(0, n).Where(e => (mask & (1 << e)) != 0).Select(e => $"e{e}"))
            + "}," + weights[i].ToString(CultureInfo.InvariantCulture) + ")"));
        return $"({universe},({subsets}))";
    }

    [Fact]
    [Trait("Category", "Performance")]
    public void ControlledPerformanceComparison_ReportsNodesPruningTimingAndGreedyGap() {
        var random = new Random(862);
        foreach (var (n, m, density, maxWeight) in new[] { (5, 12, 0.25, 3), (8, 16, 0.5, 20), (10, 18, 0.8, 100) }) {
            int[] masks = Enumerable.Range(0, m).Select(_ => Enumerable.Range(0, n)
                .Aggregate(0, (mask, e) => random.NextDouble() < density ? mask | (1 << e) : mask)).ToArray();
            masks[^1] = (1 << n) - 1; // Ensure feasibility at every density.
            long[] weights = Enumerable.Range(0, m).Select(_ => (long)random.Next(1, maxWeight + 1)).ToArray();
            var problem = new WEIGHTEDMINIMUMSETCOVER(Instance(n, masks, weights));
            var brute = new WeightedMinimumSetCoverBruteForceSolver();
            var exact = new WeightedMinimumSetCoverBranchAndBoundSolver();
            var watch = Stopwatch.StartNew();
            string baseline = brute.solve(problem);
            double bruteMs = watch.Elapsed.TotalMilliseconds;
            watch.Restart();
            string optimized = exact.solve(problem);
            double exactMs = watch.Elapsed.TotalMilliseconds;
            string greedy = ((ISolver<WEIGHTEDMINIMUMSETCOVER>)new WeightedMinimumSetCoverGreedySolver()).solve(problem);
            long optimum = WeightedMinimumSetCoverSolutionVerifier.ParseCertificate(problem, baseline).Value;
            Assert.Equal(optimum, WeightedMinimumSetCoverSolutionVerifier.ParseCertificate(problem, optimized).Value);
            output.WriteLine($"n={n}, m={m}, density={density}, weights=1..{maxWeight}: brute={bruteMs:F3}ms/{brute.CombinationsEvaluated} combinations; B&B={exactMs:F3}ms/{exact.SearchNodes} nodes/{exact.PrunedBranches} pruned; speedup={bruteMs / Math.Max(exactMs, 0.000001):F2}; OPT={optimum}, greedy={greedy}");
        }
    }
}
