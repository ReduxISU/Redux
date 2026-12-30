using Xunit;
using API.Interfaces;
using API.Problems.NPComplete.NPC_CLIQUECOVER;
using API.Problems.NPComplete.NPC_CLIQUECOVER.Solvers;
using API.Problems.NPComplete.NPC_CLIQUECOVER.Verifiers;

namespace redux_tests;

#pragma warning disable CS1591

public class CLIQUECOVER_tests {
    private const string DefaultInstance =
        "(({1,2,3,4,5,6,7,8},{{2,1},{1,3},{2,3},{3,5},{2,4},{4,5},{6,7},{7,8},{6,8}}),3)";


    // -------------------------------------------------------------------------
    // Constructor tests
    // -------------------------------------------------------------------------

    [Fact]
    public void CLIQUECOVER_Default_Instantiation() {
        var problem = new CLIQUECOVER();

        Assert.Equal(DefaultInstance, problem.instance);
        Assert.Equal(DefaultInstance, problem.defaultInstance);
    }


    [Fact]
    public void CLIQUECOVER_Custom_Instantiation() {
        string instance =
            "(({1,2,3,4},{{1,2},{2,3},{1,3},{3,4}}),2)";

        var problem = new CLIQUECOVER(instance);

        Assert.Equal(instance, problem.instance);
        Assert.Equal(4, problem.nodes.Count);
        Assert.Equal(4, problem.edges.Count);
        Assert.Equal(2, problem.K);
    }


    // -------------------------------------------------------------------------
    // Verifier tests
    // -------------------------------------------------------------------------

    [Theory]
    [InlineData(
        DefaultInstance,
        "{1,2,3},{4,5},{6,7,8}",
        true
    )]
    [InlineData(
        DefaultInstance,
        "{1,2,3},{4,5},{6,8,7}",
        true
    )]
    public void CLIQUECOVER_Verifier_Valid_Certificates(
        string instance,
        string certificate,
        bool expected) {
        var problem = new CLIQUECOVER(instance);

        var verifier = new CliqueCoverVerifier();

        bool result = verifier.verify(problem, certificate);

        Assert.Equal(expected, result);
    }


    [Theory]
    [InlineData(
        DefaultInstance,
        "{1,2,4},{5},{6,7,8}"
    )]
    [InlineData(
        DefaultInstance,
        "{1,2,3},{4,6},{5,7,8}"
    )]
    [InlineData(
        DefaultInstance,
        "{1,2,3},{4,5}"
    )]
    [InlineData(
        DefaultInstance,
        "{1,2,3},{4,5},{6,7,8},{1}"
    )]
    public void CLIQUECOVER_Verifier_Invalid_Certificates(
        string instance,
        string certificate) {
        var problem = new CLIQUECOVER(instance);

        var verifier = new CliqueCoverVerifier();

        bool result = verifier.verify(problem, certificate);

        Assert.False(result);
    }


    // -------------------------------------------------------------------------
    // Solver tests
    // -------------------------------------------------------------------------

    [Fact]
    public void CLIQUECOVER_Solver_Returns_Valid_Certificate() {
        var problem = new CLIQUECOVER();

        var solver = problem.defaultSolver;

        string certificate = solver.solve(problem);

        var verifier = new CliqueCoverVerifier();

        bool result = verifier.verify(problem, certificate);

        Assert.True(result);
    }


    [Fact]
    public void CLIQUECOVER_Custom_Solver_Returns_Valid_Certificate() {
        string instance =
            "(({1,2,3,4},{{1,2},{2,3},{1,3},{3,4}}),2)";

        var problem = new CLIQUECOVER(instance);

        var solver = problem.defaultSolver;

        string certificate = solver.solve(problem);

        var verifier = new CliqueCoverVerifier();

        bool result = verifier.verify(problem, certificate);

        Assert.True(result);
    }
    [Fact]
    public void CLIQUECOVER_Verifier_Rejects_Too_Many_Cliques() {
        var problem = new CLIQUECOVER();

        var verifier = new CliqueCoverVerifier();

        string certificate =
            "{1},{2},{3},{4},{5},{6},{7},{8}";

        bool result = verifier.verify(problem, certificate);

        Assert.False(result);
    }


    // -------------------------------------------------------------------------
    // Format declarations
    // -------------------------------------------------------------------------

    [Fact]
    public void CLIQUECOVER_Instance_Format_Described() {
        var problem = new CLIQUECOVER();
        Assert.NotNull(problem.instanceFormat);
        Assert.NotEmpty(problem.instanceFormat);
        Assert.Contains("N,E),K", problem.instanceFormat);
    }

    [Fact]
    public void CLIQUECOVER_Certificate_Format_Described() {
        var problem = new CLIQUECOVER();
        Assert.NotNull(problem.certificateFormat);
        Assert.NotEmpty(problem.certificateFormat);
        Assert.Contains("cliques", problem.certificateFormat);
    }

    [Fact]
    public void CLIQUECOVER_Certificate_Format_Example_Is_Actually_Valid() {
        // The example quoted in certificateFormat must be a real, verifiable
        // certificate for defaultInstance — not just descriptive prose.
        var problem = new CLIQUECOVER();
        var verifier = new CliqueCoverVerifier();
        Assert.True(verifier.verify(problem, CliqueCoverVerifier.CertificateExample));
    }

    // -------------------------------------------------------------------------
    // #752: K = 1, K > n and K <= 0
    // -------------------------------------------------------------------------

    // K = 1: the old while loop's exit test held before the first candidate, so even a complete graph got "{}".
    // K > n: an early guard answered "{}", though every node alone is a clique, so a cover always exists.
    [Theory]
    [InlineData("(({1,2,3,4},{{1,2},{1,3},{4,1},{3,2},{4,2},{3,4}}),1)", "{{1,2,3,4}}")]
    [InlineData("(({1,2,3},{{2,1},{1,3},{2,3}}),4)", "{{1,2,3},{},{}}")]
    [InlineData("(({1,2,3},{{2,1}}),5)", "{{3},{1,2},{}}")]
    public void CLIQUECOVER_Solver_Finds_Cover_When_K_Is_One_Or_More_Than_Nodes(string instance, string expected) {
        var problem = new CLIQUECOVER(instance);
        string certificate = problem.defaultSolver.solve(problem);
        Assert.Equal(expected, certificate);
        Assert.True(problem.defaultVerifier.verify(problem, certificate));
    }

    // K <= 0: nextBinary never carried, so the solver never returned. With no groups only an empty graph is covered.
    [Theory]
    [InlineData("(({1,2,3},{{2,1},{1,3},{2,3}}),0)")]
    [InlineData("(({1,2},{}),-1)")]
    public async Task CLIQUECOVER_Solver_Answers_At_Once_When_K_Is_Not_Positive(string instance) {
        var problem = new CLIQUECOVER(instance);
        string certificate = await Task.Run(() => problem.defaultSolver.solve(problem), TestContext.Current.CancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.Equal("{}", certificate);
        Assert.False(problem.defaultVerifier.verify(problem, certificate));
    }

    // The search never uses more groups than nodes, so the precheck must not refuse a small graph for a large K (#752).
    [Theory]
    [InlineData(1000)]
    [InlineData(0)]
    [InlineData(-3)]
    public void CLIQUECOVER_BruteForce_Any_K_Is_Not_Refused_On_A_Small_Graph(int k) {
        Assert.Null(ComputePrecheck.Refusal(typeof(CliqueCoverBruteForce), $"(({{1,2,3}},{{{{1,2}}}}),{k})", TimeSpan.FromSeconds(30), null));
    }
}
