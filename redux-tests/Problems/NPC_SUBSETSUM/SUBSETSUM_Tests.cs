using Xunit;
using API.Interfaces;
using API.Problems.NPComplete.NPC_SUBSETSUM;
using API.Problems.NPComplete.NPC_SUBSETSUM.Solvers;
using API.Problems.NPComplete.NPC_SUBSETSUM.Verifiers;
using API.Problems.NPComplete.NPC_SUBSETSUM.ReduceTo.NPC_KNAPSACK;
using API.Problems.NPComplete.NPC_SUBSETSUM.ReduceTo.NPC_PARTITION;
using API.Problems.NPComplete.NPC_EXACTCOVER.ReduceTo.NPC_SUBSETSUM;

namespace redux_tests;
#pragma warning disable CS1591

public class SUBSETSUM_Tests {
    // -------------------------------------------------------------------------
    // Instantiation
    // -------------------------------------------------------------------------

    [Fact]
    public void SUBSETSUM_Default_Instantiation() {
        SUBSETSUM problem = new SUBSETSUM();
        Assert.Equal("({1,7,12,15},28)", problem.instance);
        Assert.Equal("({1,7,12,15},28)", problem.defaultInstance);
        Assert.Equal(4, problem.S.Count);
        Assert.Equal(28, problem.T);
    }

    [Fact]
    public void SUBSETSUM_Custom_Instantiation() {
        SUBSETSUM problem = new SUBSETSUM("({3,5,9},14)");
        Assert.Equal("({3,5,9},14)", problem.instance);
        Assert.Equal(3, problem.S.Count);
        Assert.Equal(14, problem.T);
        Assert.Contains("3", problem.S);
        Assert.Contains("5", problem.S);
        Assert.Contains("9", problem.S);
    }

    // -------------------------------------------------------------------------
    // Constructor — invalid instances (all must throw ProblemParseException)
    // -------------------------------------------------------------------------

    [Theory]
    [InlineData("{{1,7,12,15} : 28}")] // old colon format
    [InlineData("")]                    // empty
    [InlineData("101")]                 // bare string
    [InlineData("({1,x,3},5)")]         // non-integer element in S
    [InlineData("({1,2,3},y)")]         // non-integer T
    public void SUBSETSUM_Constructor_Throws_On_Invalid_Instance(string instance) {
        Assert.Throws<ProblemParseException>(() => new SUBSETSUM(instance));
    }

    // -------------------------------------------------------------------------
    // Verifier — valid certificates
    // -------------------------------------------------------------------------

    [Theory]
    [InlineData("({1,7,12,15},28)", "{1,12,15}")] // 1 + 12 + 15 = 28
    [InlineData("({5,1,2},5)", "{5}")]             // singleton {S[0]} is a valid witness
    [InlineData("({3,5,9},8)", "{3,5}")]           // 3 + 5 = 8
    public void SUBSETSUM_Verifier_Accepts_Valid_Certificate(string instance, string certificate) {
        SUBSETSUM problem = new SUBSETSUM(instance);
        SubsetSumVerifier verifier = new SubsetSumVerifier();
        Assert.True(verifier.verify(problem, certificate));
    }

    // -------------------------------------------------------------------------
    // Verifier — well-formed but wrong certificates (must return false)
    // -------------------------------------------------------------------------

    [Theory]
    [InlineData("({1,7,12,15},28)", "{1,7}")]   // sum 8 != 28
    [InlineData("({1,7,12,15},28)", "{1,99}")]  // 99 is not a member of S
    [InlineData("({7,1},14)", "{7,7}")]         // reuses 7 beyond its multiplicity in S (#259)
    public void SUBSETSUM_Verifier_Rejects_Invalid_Certificate(string instance, string certificate) {
        SUBSETSUM problem = new SUBSETSUM(instance);
        SubsetSumVerifier verifier = new SubsetSumVerifier();
        Assert.False(verifier.verify(problem, certificate));
    }

    // -------------------------------------------------------------------------
    // Verifier — malformed certificates (must throw CertificateParseException)
    // -------------------------------------------------------------------------

    [Theory]
    [InlineData("")]          // empty — SPADE parse failure
    [InlineData("{1,x,3}")]   // non-integer token
    [InlineData("101")]       // a bare number is not a set (SPADE 0.1.2 read it as {101})
    public void SUBSETSUM_Verifier_Throws_On_Malformed_Certificate(string certificate) {
        SUBSETSUM problem = new SUBSETSUM("({1,7,12,15},28)");
        SubsetSumVerifier verifier = new SubsetSumVerifier();
        Assert.Throws<CertificateParseException>(() => verifier.verify(problem, certificate));
    }

    // -------------------------------------------------------------------------
    // Solver
    // -------------------------------------------------------------------------

    [Theory]
    [InlineData("({1,7,12,15},28)")]
    [InlineData("({3,5,9},14)")] // 5 + 9
    [InlineData("({2,4,6},10)")] // 4 + 6
    public void SUBSETSUM_Solver_ProducesVerifiableCertificate(string instance) {
        SUBSETSUM problem = new SUBSETSUM(instance);
        SubsetSumBruteForce solver = new SubsetSumBruteForce();
        SubsetSumVerifier verifier = new SubsetSumVerifier();
        string solution = solver.solve(problem);
        Assert.True(verifier.verify(problem, solution));
    }

    [Fact]
    public void SUBSETSUM_Solver_Finds_FirstElement_Only_Solution() {
        // Regression for the enumeration bug: the only subset summing to 5 is {5},
        // the singleton of the first element, which the old solver never tested.
        SUBSETSUM problem = new SUBSETSUM("({5,1,2},5)");
        SubsetSumBruteForce solver = new SubsetSumBruteForce();
        string solution = solver.solve(problem);
        Assert.Equal("{5}", solution);
    }

    [Fact]
    public void SUBSETSUM_Solver_Returns_Empty_When_No_Solution() {
        SUBSETSUM problem = new SUBSETSUM("({2,4,6},5)");
        SubsetSumBruteForce solver = new SubsetSumBruteForce();
        Assert.Equal("{}", solver.solve(problem));
    }

    [Fact]
    public void SUBSETSUM_Solver_Handles_Single_Element_Instance() {
        // The smallest useful input: one element that equals the target.
        SUBSETSUM problem = new SUBSETSUM("({5},5)");
        SubsetSumBruteForce solver = new SubsetSumBruteForce();
        Assert.Equal("{5}", solver.solve(problem));
    }

    [Fact]
    public void SUBSETSUM_Solver_Stops_When_Timer_Has_Expired() {
        // An expired timer makes the solver give up: it has no answer, so it says it was stopped (#935).
        SUBSETSUM problem = new SUBSETSUM();
        SubsetSumBruteForce solver = new SubsetSumBruteForce();
        solver.timerHasExpired = true;
        Assert.Equal(API.Interfaces.SolveRun.TimedOutAnswer, solver.solve(problem));
    }

    // -------------------------------------------------------------------------
    // Reductions — must accept / produce the SPADE instance format
    // -------------------------------------------------------------------------

    [Fact]
    public void SUBSETSUM_FengReduction_Accepts_New_Instance_Format() {
        FengReduction reduction = new FengReduction("({3,5,7},8)");
        Assert.Equal(3, reduction.reductionFrom.S.Count);
        Assert.Equal(8, reduction.reductionFrom.T);
        Assert.NotNull(reduction.reductionTo);
    }

    [Fact]
    public void SUBSETSUM_PartitionReduction_Accepts_New_Instance_Format() {
        SubsetSumToPartitionReduction reduction = new SubsetSumToPartitionReduction("({3,5,7},8)");
        Assert.Equal(3, reduction.reductionFrom.S.Count);
        Assert.NotNull(reduction.reductionTo);
    }

    [Theory]
    [InlineData("({3,5,7},8)", "{3,5,7,9,8}")] // sum 15: appends T+1 = 9 and sum-T+1 = 8
    [InlineData("({5},5)", "{5,6,1}")]         // smallest input: sum 5: appends 6 and 1
    public void SUBSETSUM_PartitionReduction_Produces_Expected_Instance(string instance, string expected) {
        SubsetSumToPartitionReduction reduction = new SubsetSumToPartitionReduction(instance);
        Assert.Equal(expected, reduction.reductionTo.instance);
    }

    [Fact]
    public void SUBSETSUM_KarpExactCoverReduction_Produces_Parseable_Instance() {
        KarpExactCoverToSubsetSum reduction = new KarpExactCoverToSubsetSum();
        string producedInstance = reduction.reductionTo.instance;
        Assert.StartsWith("({", producedInstance);

        // The produced instance must round-trip through the SPADE constructor.
        SUBSETSUM roundTrip = new SUBSETSUM(producedInstance);
        Assert.Equal(reduction.reductionTo.S.Count, roundTrip.S.Count);
        Assert.Equal(reduction.reductionTo.T, roundTrip.T);
    }

    // #817: a Subset Sum answer maps to the Partition split it stands for, which Partition's own verifier accepts.
    [Theory]
    [InlineData("({1,7,12,15},28)")]   // the default instance
    [InlineData("({3,5,7},8)")]
    public void SUBSETSUM_PartitionReduction_Maps_A_Solution_To_A_Split_Partition_Accepts(string instance) {
        var reduction = new SubsetSumToPartitionReduction(instance);
        string answer = new SubsetSumBruteForce().solve(reduction.reductionFrom);
        Assert.NotEqual("{}", answer);
        string split = reduction.mapSolutions(answer);
        Assert.True(reduction.reductionTo.defaultVerifier.verify(reduction.reductionTo, split), $"{answer} -> {split}");
    }

    [Fact]
    public void SUBSETSUM_PartitionReduction_Maps_The_Default_Answer_To_Its_Split() {
        // S = {1,7,12,15}, T = 28, sum 35: Partition adds T+1 = 29 and sum-T+1 = 8; each side totals 36.
        var reduction = new SubsetSumToPartitionReduction("({1,7,12,15},28)");
        Assert.Equal("{(1,12,15,8),(7,29)}", reduction.mapSolutions("{1,12,15}"));
    }

    [Theory]
    [InlineData("{}")]          // no subset found
    [InlineData(" { } ")]
    public void SUBSETSUM_PartitionReduction_Maps_No_Answer_To_No_Split(string answer) {
        var reduction = new SubsetSumToPartitionReduction("({1,7,12,15},28)");
        Assert.Equal("{}", reduction.mapSolutions(answer));
    }

    // Only a solution has a split to map to: a subset that misses T would give sides that don't balance.
    [Theory]
    [InlineData("{1}")]         // in S, but sums to 1, not 28: once mapped as the split 1+8 = 9 | 7+12+15+29 = 63
    [InlineData("{1,7,12}")]    // sums to 20
    [InlineData("{1,99}")]      // 99 is not in S
    [InlineData("not a set")]
    public void SUBSETSUM_PartitionReduction_Refuses_A_Subset_That_Is_Not_A_Solution(string answer) {
        var reduction = new SubsetSumToPartitionReduction("({1,7,12,15},28)");
        var ex = Assert.Throws<ReductionInputException>(() => reduction.mapSolutions(answer));
        Assert.Equal(answer, ex.Received);
    }

    // With no sets, Karp's base |S| + 1 is 1; the old (d^|X| - 1) / (d - 1) divided by zero there.
    [Theory]
    [InlineData("({1},{})", 1)]
    [InlineData("({1,2,3},{})", 3)]
    public void SUBSETSUM_KarpExactCoverReduction_With_No_Sets_Targets_The_Size_Of_X(string instance, int target) {
        var reduction = new KarpExactCoverToSubsetSum(instance);
        Assert.Empty(reduction.reductionTo.S);
        Assert.Equal(target, reduction.reductionTo.T);
        Assert.Equal("{}", new SubsetSumBruteForce().solve(reduction.reductionTo));
    }

    // #927: Karp's encoding grows as (|S|+1)^|X|; past Subset Sum's int it is refused, not written in floating point.
    [Fact]
    public void SUBSETSUM_KarpExactCoverReduction_Refuses_A_Target_Past_Int() {
        // |X| = 12, |S| + 1 = 7: the target (7^12 - 1) / 6 = 2,306,881,200 is past 2,147,483,647.
        string tooLarge = "({1,2,3,4,5,6,7,8,9,10,11,12},{{1,2},{3,4},{5,6},{7,8},{9,10},{11,12}})";
        var ex = Assert.Throws<ReductionTooLargeException>(() => new KarpExactCoverToSubsetSum(tooLarge));
        Assert.Contains("2,306,881,200", ex.Message);
        Assert.Equal("Subset Sum", ex.ProblemName);
    }

    [Fact]
    public void SUBSETSUM_KarpExactCoverReduction_Writes_Exact_Integers_Just_Under_The_Limit() {
        // |X| = 11: the target (7^11 - 1) / 6 = 329,554,457 fits, and every number is written as a plain integer.
        string fits = "({1,2,3,4,5,6,7,8,9,10,11},{{1,2},{3,4},{5,6},{7,8},{9,10},{11}})";
        var reduction = new KarpExactCoverToSubsetSum(fits);
        Assert.Equal(329_554_457, reduction.reductionTo.T);
        Assert.Equal("282475249", reduction.reductionTo.S[5]); // 7^10, the set {11}
        Assert.DoesNotContain("E", reduction.reductionTo.instance);
        Assert.Equal(reduction.reductionTo.T, new SUBSETSUM(reduction.reductionTo.instance).T);
    }

    // -------------------------------------------------------------------------
    // FastApproximation — must never return a certificate that fails verification
    // -------------------------------------------------------------------------

    [Fact]
    public void FastApproximation_BestTrimmedSumMissesTarget_ReturnsEmptySet() {
        // Trimming drops 1001 (within 0.83% of 1000), so the best reachable sum is 1005, not 1006.
        SUBSETSUM problem = new SUBSETSUM("({1000,1001,5},1006)");
        FastApproximation solver = new FastApproximation();

        Assert.Equal("{}", solver.solve(problem));
    }

    [Theory]
    [InlineData("({1,7,12,15},28)")]
    [InlineData("({3,5,9},14)")]
    [InlineData("({2,4,6},10)")]
    [InlineData("({1000,1001,5},1006)")]
    [InlineData("({1000,1001,5},1005)")]
    [InlineData("({3,5,9},1)")]   // no solution
    [InlineData("({3,5,9},0)")]   // empty-sum target
    [InlineData("({3,5,9},-4)")]  // negative target
    public void FastApproximation_NonEmptyResult_AlwaysPassesVerifier(string instance) {
        SUBSETSUM problem = new SUBSETSUM(instance);
        FastApproximation solver = new FastApproximation();

        string solution = solver.solve(problem);

        Assert.True(solution == "{}" || new SubsetSumVerifier().verify(problem, solution),
            $"FastApproximation returned unverifiable certificate {solution} for {instance}");
    }

    [Fact]
    public void FastApproximation_DefaultInstance_FindsVerifiedSolution() {
        SUBSETSUM problem = new SUBSETSUM();
        string solution = new FastApproximation().solve(problem);

        Assert.NotEqual("{}", solution);
        Assert.True(new SubsetSumVerifier().verify(problem, solution));
    }

    // #791: with 31 or more items the bitmask 1 << n overflowed, so no subset was tried and "{}" came back at once.
    [Theory]
    [InlineData(31)]
    [InlineData(32)]
    public void BruteForce_ManyItems_StillTriesTheFirstItemAlone(int count) {
        var items = new[] { 5 }.Concat(Enumerable.Range(100, count - 1));
        SUBSETSUM problem = new SUBSETSUM($"({{{string.Join(",", items)}}},5)");
        Assert.Equal(count, problem.S.Count);
        Assert.Equal("{5}", new SubsetSumBruteForce().solve(problem));
    }

    // The candidates keep their order: mask 1, 2, 3, ... with bit i picking item i, so {1,2} (mask 3) comes before {4} (mask 4).
    [Fact]
    public void BruteForce_TriesSubsetsInMaskOrder() {
        Assert.Equal("{1,2}", new SubsetSumBruteForce().solve(new SUBSETSUM("({1,2,3},3)")));
    }
}
