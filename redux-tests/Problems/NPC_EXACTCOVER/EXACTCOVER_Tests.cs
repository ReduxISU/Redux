using Xunit;
using API.Problems.NPComplete.NPC_EXACTCOVER;
using API.Problems.NPComplete.NPC_EXACTCOVER.Solvers;
using API.Problems.NPComplete.NPC_EXACTCOVER.Verifiers;
using API.Problems.NPComplete.NPC_EXACTCOVER.ReduceTo.NPC_CHANGEMAKING;
using API.Problems.NPComplete.NPC_CHANGEMAKING;
using API.Problems.NPComplete.NPC_CHANGEMAKING.Solvers;
using API.Problems.NPComplete.NPC_CHANGEMAKING.Verifiers;
using API.Interfaces;

namespace redux_tests;

#pragma warning disable CS1591

public class EXACTCOVER_Tests {
    // -------------------------------------------------------------------------
    // Format declarations
    // -------------------------------------------------------------------------

    [Fact]
    public void EXACTCOVER_Instance_Format_Described() {
        EXACTCOVER problem = new EXACTCOVER();
        Assert.NotNull(problem.instanceFormat);
        Assert.NotEmpty(problem.instanceFormat);
        Assert.Contains("(U,S)", problem.instanceFormat);
    }

    [Fact]
    public void EXACTCOVER_Certificate_Format_Described() {
        EXACTCOVER problem = new EXACTCOVER();
        Assert.NotNull(problem.certificateFormat);
        Assert.NotEmpty(problem.certificateFormat);
        Assert.Contains("pairwise disjoint", problem.certificateFormat);
    }

    [Fact]
    public void EXACTCOVER_Certificate_Format_Example_Is_Actually_Valid() {
        // The example quoted in certificateFormat must be a real, verifiable
        // certificate for defaultInstance — not just descriptive prose.
        EXACTCOVER problem = new EXACTCOVER();
        ExactCoverVerifier verifier = new ExactCoverVerifier();
        Assert.True(verifier.verify(problem, ExactCoverVerifier.CertificateExample));
    }

    // -------------------------------------------------------------------------
    // Shared solver test instances
    // -------------------------------------------------------------------------

    // Default instance: unique exact cover {{2,3},{4,1}}.
    private const string DefaultInstance = "({1,2,3,4},{{1,2,3},{2,3},{4,1}})";

    // Trivial: single element, single set matching it exactly.
    private const string TrivialInstance = "({1},{{1}})";

    // A set that exactly equals the universe, alongside a finer 2-set partition --
    // both {{1,2,3,4}} and {{1,2},{3,4}} are valid exact covers, but {{1,2},{3,4}}
    // is found first by both ExactCoverRecursive and ExactCoverBruteForce because it
    // is reachable via the earlier-indexed subsets.
    private const string MultipleCoversInstance = "({1,2,3,4},{{1,2},{3,4},{1,2,3,4}})";
    private const string MultipleCoversCertificate = "{{1,2},{3,4}}";

    // Knuth's classic Algorithm X example ("Dancing Links", 2000). Unique exact
    // cover {B,D,F} = {{1,4},{3,5,6},{2,7}}. Requires genuine backtracking: any
    // cover starting from A={1,4,7} is a dead end (only D={3,5,6} avoids
    // overlapping A, and A+D still leaves element 2 uncovered with nothing left
    // compatible), so a correct solver must explore and abandon that branch before
    // finding B,D,F. Since the exact cover is unique, every solver that finds one
    // at all must return this same combination of subsets.
    private const string KnuthInstance = "({1,2,3,4,5,6,7},{{1,4,7},{1,4},{4,5,7},{3,5,6},{2,3,6,7},{2,7}})";
    private const string KnuthUniqueCertificate = "{{1,4},{3,5,6},{2,7}}";

    // No exact cover: the two sets overlap on 2, and no combination covers {1,2,3} exactly.
    private const string OverlapOnlyInstance = "({1,2,3},{{1,2},{2,3}})";

    // No exact cover: nothing in S covers element 3 at all.
    private const string UncoverableInstance = "({1,2,3},{{1,2}})";

    private static int CountTopLevelSubsets(string certificate) {
        if (string.IsNullOrEmpty(certificate) || certificate == "{}") return 0;
        string inner = certificate.Substring(1, certificate.Length - 2); // strip outer { }
        return inner.Split(new[] { "},{" }, StringSplitOptions.None).Length;
    }

    // -------------------------------------------------------------------------
    // Solver: DancingLinks
    // -------------------------------------------------------------------------

    [Fact]
    public void DancingLinks_Solves_Default_Instance() {
        EXACTCOVER problem = new EXACTCOVER(DefaultInstance);
        string certificate = new DancingLinks().solve(problem);
        Assert.True(new ExactCoverVerifier().verify(problem, certificate), $"got: {certificate}");
        Assert.Equal(2, CountTopLevelSubsets(certificate));
    }

    [Fact]
    public void DancingLinks_Solves_Trivial_Single_Element() {
        EXACTCOVER problem = new EXACTCOVER(TrivialInstance);
        string certificate = new DancingLinks().solve(problem);
        Assert.Equal("{{1}}", certificate);
        Assert.True(new ExactCoverVerifier().verify(problem, certificate));
    }

    [Fact]
    public void DancingLinks_Accepts_Set_Equal_To_Universe() {
        EXACTCOVER problem = new EXACTCOVER(MultipleCoversInstance);
        string certificate = new DancingLinks().solve(problem);
        Assert.True(new ExactCoverVerifier().verify(problem, certificate), $"got: {certificate}");
    }

    [Fact]
    public void DancingLinks_Requires_Backtracking_On_Knuth_Instance() {
        EXACTCOVER problem = new EXACTCOVER(KnuthInstance);
        string certificate = new DancingLinks().solve(problem);
        Assert.True(new ExactCoverVerifier().verify(problem, certificate), $"got: {certificate}");
        Assert.Equal(3, CountTopLevelSubsets(certificate));
    }

    [Fact]
    public void DancingLinks_Returns_Empty_Braces_When_Sets_Only_Overlap() {
        EXACTCOVER problem = new EXACTCOVER(OverlapOnlyInstance);
        string certificate = new DancingLinks().solve(problem);
        Assert.Equal("{}", certificate);
    }

    [Fact]
    public void DancingLinks_Returns_Empty_Braces_When_Element_Is_Uncoverable() {
        EXACTCOVER problem = new EXACTCOVER(UncoverableInstance);
        string certificate = new DancingLinks().solve(problem);
        Assert.Equal("{}", certificate);
    }

    [Fact]
    public void DancingLinks_SolutionToCertificate_Formats_Selected_Sets() {
        // Exercise solutionToCertificate directly with a hand-built stack rather
        // than only indirectly through solve().
        EXACTCOVER problem = new EXACTCOVER(DefaultInstance);
        Stack<int> selected = new Stack<int>();
        selected.Push(1); // {2,3}
        selected.Push(2); // {4,1}
        string certificate = new DancingLinks().solutionToCertificate(selected, problem);
        Assert.True(new ExactCoverVerifier().verify(problem, certificate), $"got: {certificate}");
        Assert.Equal(2, CountTopLevelSubsets(certificate));
    }

    // -------------------------------------------------------------------------
    // Solver: ExactCoverRecursive
    // -------------------------------------------------------------------------

    [Fact]
    public void ExactCoverRecursive_Solves_Default_Instance_Exactly() {
        EXACTCOVER problem = new EXACTCOVER(DefaultInstance);
        string certificate = new ExactCoverRecursive().solve(problem);
        Assert.Equal("{{2,3},{4,1}}", certificate);
        Assert.True(new ExactCoverVerifier().verify(problem, certificate));
    }

    [Fact]
    public void ExactCoverRecursive_Solves_Trivial_Single_Element() {
        EXACTCOVER problem = new EXACTCOVER(TrivialInstance);
        string certificate = new ExactCoverRecursive().solve(problem);
        Assert.Equal("{{1}}", certificate);
        Assert.True(new ExactCoverVerifier().verify(problem, certificate));
    }

    [Fact]
    public void ExactCoverRecursive_Picks_Finer_Partition_Over_Full_Universe_Set() {
        EXACTCOVER problem = new EXACTCOVER(MultipleCoversInstance);
        string certificate = new ExactCoverRecursive().solve(problem);
        Assert.Equal(MultipleCoversCertificate, certificate);
        Assert.True(new ExactCoverVerifier().verify(problem, certificate));
    }

    [Fact]
    public void ExactCoverRecursive_Solves_Knuth_Instance_Exactly() {
        // Requires real backtracking: the A-branch is fully explored and abandoned
        // (see KnuthInstance comment) before B,D,F is found.
        EXACTCOVER problem = new EXACTCOVER(KnuthInstance);
        string certificate = new ExactCoverRecursive().solve(problem);
        Assert.Equal(KnuthUniqueCertificate, certificate);
        Assert.True(new ExactCoverVerifier().verify(problem, certificate));
    }

    [Fact]
    public void ExactCoverRecursive_Returns_Empty_Braces_When_Sets_Only_Overlap() {
        // Like DancingLinks/BruteForce, the empty solution list is written "{}" (it was "" before #775).
        EXACTCOVER problem = new EXACTCOVER(OverlapOnlyInstance);
        string certificate = new ExactCoverRecursive().solve(problem);
        Assert.Equal("{}", certificate);
        Assert.False(new ExactCoverVerifier().verify(problem, certificate));
    }

    [Fact]
    public void ExactCoverRecursive_Returns_Empty_Braces_When_Element_Is_Uncoverable() {
        EXACTCOVER problem = new EXACTCOVER(UncoverableInstance);
        string certificate = new ExactCoverRecursive().solve(problem);
        Assert.Equal("{}", certificate);
        Assert.False(new ExactCoverVerifier().verify(problem, certificate));
    }

    // -------------------------------------------------------------------------
    // Solver: ExactCoverBruteForce
    // -------------------------------------------------------------------------

    [Fact]
    public void ExactCoverBruteForce_Solves_Default_Instance_Exactly() {
        EXACTCOVER problem = new EXACTCOVER(DefaultInstance);
        string certificate = new ExactCoverBruteForce().solve(problem);
        Assert.Equal("{{2,3},{4,1}}", certificate);
        Assert.True(new ExactCoverVerifier().verify(problem, certificate));
    }

    [Fact]
    public void ExactCoverBruteForce_Solves_Trivial_Single_Element() {
        EXACTCOVER problem = new EXACTCOVER(TrivialInstance);
        string certificate = new ExactCoverBruteForce().solve(problem);
        Assert.Equal("{{1}}", certificate);
        Assert.True(new ExactCoverVerifier().verify(problem, certificate));
    }

    [Fact]
    public void ExactCoverBruteForce_Picks_Lowest_Indexed_Combination() {
        // BruteForce enumerates candidate subset-combinations in ascending binary
        // order and returns the first one the verifier accepts, so among the two
        // valid exact covers it must return the lower-indexed {{1,2},{3,4}}
        // rather than the single-set {{1,2,3,4}}.
        EXACTCOVER problem = new EXACTCOVER(MultipleCoversInstance);
        string certificate = new ExactCoverBruteForce().solve(problem);
        Assert.Equal(MultipleCoversCertificate, certificate);
        Assert.True(new ExactCoverVerifier().verify(problem, certificate));
    }

    [Fact]
    public void ExactCoverBruteForce_Solves_Knuth_Instance_Exactly() {
        EXACTCOVER problem = new EXACTCOVER(KnuthInstance);
        string certificate = new ExactCoverBruteForce().solve(problem);
        Assert.Equal(KnuthUniqueCertificate, certificate);
        Assert.True(new ExactCoverVerifier().verify(problem, certificate));
    }

    [Fact]
    public void ExactCoverBruteForce_Returns_Empty_Braces_When_Sets_Only_Overlap() {
        EXACTCOVER problem = new EXACTCOVER(OverlapOnlyInstance);
        string certificate = new ExactCoverBruteForce().solve(problem);
        Assert.Equal("{}", certificate);
    }

    [Fact]
    public void ExactCoverBruteForce_Returns_Empty_Braces_When_Element_Is_Uncoverable() {
        EXACTCOVER problem = new EXACTCOVER(UncoverableInstance);
        string certificate = new ExactCoverBruteForce().solve(problem);
        Assert.Equal("{}", certificate);
    }

    // -------------------------------------------------------------------------
    // Kozen-Zaks reduction to Change-Making
    // -------------------------------------------------------------------------

    [Fact]
    public void EXACTCOVER_KozenZaks_Produces_Expected_Default_Instance() {
        // p = 8; {1,4,7} = 1 + 8^3 + 8^6, ..., and X = 8^0 + ... + 8^6 = 299593, K = |U| = 7.
        var reduction = new KozenZaksExactCoverToChangeMaking();
        Assert.Equal("({262657,513,266752,36928,294984,262152},299593,7)", reduction.reductionTo.instance);
    }

    [Theory]
    [InlineData("({1,2,3},{{1},{2,3},{1,2}})", "({1,20,5},21,3)")]  // p = 4
    [InlineData("({a,b},{{a,b},{},{b}})", "({4,3},4,2)")]              // the empty set gets no coin
    [InlineData("({},{{}})", "({1},1,1)")]                             // empty universe: a fixed yes-instance
    public void EXACTCOVER_KozenZaks_Produces_Expected_Instance(string instance, string expected) {
        var reduction = new KozenZaksExactCoverToChangeMaking(instance);
        Assert.Equal(expected, reduction.reductionTo.instance);
    }

    [Theory]
    [InlineData("({1,2,3,4,5,6,7},{{1,4,7},{1,4},{4,5,7},{3,5,6},{2,3,6,7},{2,7}})", true)]
    [InlineData("({1,2,3},{{1},{2,3},{1,2}})", true)]
    [InlineData("({1,2,3},{{1,2},{2,3}})", false)]
    // Four copies of the coin for {1} make X = 1 + 3, so only K = |U| = 2 keeps the answer "no".
    [InlineData("({1,2},{{1}})", false)]
    [InlineData("({1,2,3,4},{{1,2},{2,3},{3,4},{1,4}})", true)]
    [InlineData("({1,2,3,4},{{1,2,3},{2,3,4},{1,3}})", false)]
    public void EXACTCOVER_KozenZaks_Preserves_Answer(string instance, bool hasCover) {
        var reduction = new KozenZaksExactCoverToChangeMaking(instance);
        string change = new ChangeMakingDP().solve(reduction.reductionTo);
        Assert.Equal(hasCover, change != "{}");
        Assert.Equal(hasCover, new ExactCoverBruteForce().solve(reduction.reductionFrom) != "{}");
    }

    [Fact]
    public void EXACTCOVER_KozenZaks_MapSolutions_Gives_Verifiable_Change() {
        var reduction = new KozenZaksExactCoverToChangeMaking();
        string change = reduction.mapSolutions("{{1,4},{3,5,6},{2,7}}");
        Assert.Equal("{(513,1),(36928,1),(262152,1)}", change);
        Assert.True(new ChangeMakingVerifier().verify(reduction.reductionTo, change));
    }

    [Theory]
    [InlineData("({1,2,3,4,5,6,7},{{1,4,7},{1,4},{4,5,7},{3,5,6},{2,3,6,7},{2,7}})")]
    [InlineData("({1,2,3},{{1},{2,3},{1,2}})")]
    [InlineData("({1,2,3,4},{{1,2},{2,3},{3,4},{1,4}})")]
    public void EXACTCOVER_KozenZaks_MapBack_Of_Solved_Change_Is_An_Exact_Cover(string instance) {
        var reduction = new KozenZaksExactCoverToChangeMaking(instance);
        string change = new ChangeMakingDP().solve(reduction.reductionTo);
        string cover = ((IReduction)reduction).mapSolutionBack(change)!;
        Assert.True(new ExactCoverVerifier().verify(reduction.reductionFrom, cover),
            $"mapped {change} back to {cover}, which is not an exact cover of {instance}");
    }

    [Fact]
    public void EXACTCOVER_KozenZaks_MapBack_Names_The_Sets() {
        var reduction = new KozenZaksExactCoverToChangeMaking();
        Assert.Equal("{{1,4},{3,5,6},{2,7}}",
            ((IReduction)reduction).mapSolutionBack("{(513,1),(36928,1),(262152,1)}"));
    }

    [Fact]
    public void EXACTCOVER_KozenZaks_Accepts_Nine_Elements() {
        // p = 10: X = 111111111 still fits in an int.
        var reduction = new KozenZaksExactCoverToChangeMaking("({1,2,3,4,5,6,7,8,9},{{1,2,3},{4,5,6},{7,8,9}})");
        Assert.Equal(111111111, reduction.reductionTo.X);
        Assert.Equal(9, reduction.reductionTo.K);
    }

    [Fact]
    public void EXACTCOVER_KozenZaks_Rejects_Universe_Too_Large_For_Int() {
        // p = 11: X = (11^10 - 1) / 10 is about 2.6e9.
        Assert.Throws<ReductionInputException>(() =>
            new KozenZaksExactCoverToChangeMaking("({1,2,3,4,5,6,7,8,9,10},{{1,2,3,4,5},{6,7,8,9,10}})"));
    }

    [Theory]
    [InlineData("{{1,2}}")]       // not a set of S
    [InlineData("{1,4}")]         // elements, not a set of sets
    public void EXACTCOVER_KozenZaks_MapSolutions_Rejects_Bad_Input(string cover) {
        var reduction = new KozenZaksExactCoverToChangeMaking();
        Assert.Throws<ReductionInputException>(() => reduction.mapSolutions(cover));
    }

    // #773: the loop over the chosen column's rows threw "Collection was modified" when select removed a row from that
    // same list, which happens when the row's other columns come first in its set.
    [Theory]
    [InlineData("({1,2,3,4},{{3,1},{1},{3,2},{3,4}})")]
    [InlineData("({1,2,3,4,5,6,7},{{1,2,5,6},{5},{2,3,7},{1,2},{7,4,1},{1,5,7},{7,6,4}})")]
    [InlineData("({1,2,3,4,5,6,7},{{4,5},{5,7},{3,4,6},{5,4,2,1},{7,1},{2,3,4,7}})")]
    [InlineData("({1,2,3},{{2,1},{3,1},{2},{3}})")]
    public void DancingLinks_Agrees_With_Brute_Force_When_A_Row_Lists_Another_Column_First(string instance) {
        EXACTCOVER problem = new EXACTCOVER(instance);
        string bruteForce = new ExactCoverBruteForce().solve(problem);
        string certificate = new DancingLinks().solve(problem);
        Assert.Equal(new ExactCoverVerifier().verify(problem, bruteForce), new ExactCoverVerifier().verify(problem, certificate));
    }

    // #775: {} is the empty collection. It is the exact cover of an empty universe, and the verifier rejected it, so every
    // solver reported that no exact cover exists.
    [Theory]
    [InlineData("({},{})", "{}", true)]
    [InlineData("({},{{}})", "{}", true)]
    [InlineData("({1},{{1}})", "{}", false)]
    [InlineData("({1},{{1},{}})", "{{1},{}}", true)]
    public void ExactCoverVerifier_Reads_Empty_Braces_As_The_Empty_Collection(string instance, string certificate, bool valid) {
        Assert.Equal(valid, new ExactCoverVerifier().verify(new EXACTCOVER(instance), certificate));
    }

    // Text that isn't a set of sets is refused as unreadable, not judged. "{{1},{" was once read as {{1},{}}.
    [Theory]
    [InlineData("{{1},{")]
    [InlineData("{{1},{}")]
    [InlineData("{{1},{}}}")]
    [InlineData("{{1},}")]
    [InlineData("{{1}}:{}")]
    [InlineData("{1},{}")]        // no outer braces
    [InlineData("")]
    [InlineData("1")]
    [InlineData("{1}")]           // elements, not subsets
    [InlineData("({1},{})")]      // a list of subsets
    [InlineData("{(1),{}}")]      // a list as a subset
    public void ExactCoverVerifier_Refuses_A_Malformed_Certificate(string certificate) {
        Assert.Throws<CertificateParseException>(() => new ExactCoverVerifier().verify(new EXACTCOVER("({1},{{1},{}})"), certificate));
    }

    // As sets, {{1},{1}} and {{1,1}} are both {{1}}; as a cover, each covers 1 twice.
    [Theory]
    [InlineData("{{1},{1}}", false)]
    [InlineData("{{1,1}}", false)]
    [InlineData("{{1}}", true)]
    [InlineData("{ {1}, {} }", true)]
    public void ExactCoverVerifier_Counts_Repeats(string certificate, bool valid) {
        Assert.Equal(valid, new ExactCoverVerifier().verify(new EXACTCOVER("({1},{{1},{}})"), certificate));
    }

    [Theory]
    [InlineData("({},{})")]
    [InlineData("({},{{}})")]
    public void Every_Solver_Finds_The_Empty_Exact_Cover_Of_An_Empty_Universe(string instance) {
        EXACTCOVER problem = new EXACTCOVER(instance);
        // With an empty set in S, choosing it ({{}}) is an exact cover too.
        foreach (string certificate in new[] { new ExactCoverBruteForce().solve(problem), new DancingLinks().solve(problem), new ExactCoverRecursive().solve(problem) })
            Assert.True(new ExactCoverVerifier().verify(problem, certificate), $"got: {certificate}");
    }
}
