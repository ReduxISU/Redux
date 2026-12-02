using Xunit;
using API.Interfaces;
using API.Interfaces.Graphs;
using API.Problems.NPComplete.NPC_VERTEXCOVER.ReduceTo.NPC_ARCSET;
using API.Problems.NPComplete.NPC_VERTEXCOVER.Verifiers;
using API.Problems.NPComplete.NPC_VERTEXCOVER.Solvers;
using API.Problems.NPComplete.NPC_VERTEXCOVER.NPHSolvers;
using API.Problems.NPComplete.NPC_VERTEXCOVER;
namespace redux_tests;
#pragma warning disable CS1591

public class VERTEXCOVER_Tests {


    [Fact]
    public void defaultInstance_Test() {
        VERTEXCOVER vCov = new VERTEXCOVER();
        string defaultInstance = vCov.defaultInstance;
        Assert.Equal("(({a,b,c,d,e,f},{{a,b},{a,c},{b,c},{c,d},{d,e},{e,f}}),3)", defaultInstance);
    }



    ///<summary>
    ///This test ensures that the vertexcover solver solves an input instance.
    ///We aren't using a random instance here, we are using a graph with 5 nodes that has a 5-clique
    ///ie. every node is connected to every other node. This ensures that when we run this approximation algorithm we only 
    ///get four nodes in the vertexcover output. Essentially, a property of the VC solver is that given a fully connected graph, it will output a 
    ///node list that is a proper subset of that graph (ie. a subset smaller than the full set). 
    ///</summary>
    [Fact]

    public void VCSolver_Test() {
        string fiveClique = "(({a,b,c,d,e},{{a,b},{a,c},{a,d},{a,e},{b,c},{b,d},{b,e},{c,e},{c,d},{d,e}}),5)";
        VERTEXCOVER vCov = new VERTEXCOVER(fiveClique);
        VCSolverJanita vcSolver = new VCSolverJanita();
        List<string> nodeOutput = vcSolver.Solve(vCov);

        //We know from manually computing this using pen and paper that the above graph will always return a set of four nodes as the solution.
        //Note that we cannot tell exactly which nodes these are, since the solver has built in randomness. 
        Assert.Equal(4, nodeOutput.Count);


    }


    // -------------------------------------------------------------------------
    // Self-describing formats (§1.5)
    // -------------------------------------------------------------------------

    [Fact]
    public void VERTEXCOVER_Declares_Formats() {
        VERTEXCOVER vCov = new VERTEXCOVER();
        Assert.False(string.IsNullOrWhiteSpace(vCov.instanceFormat));
        Assert.False(string.IsNullOrWhiteSpace(vCov.certificateFormat));
    }

    // -------------------------------------------------------------------------
    // Constructor — invalid instances (all must throw ProblemParseException)
    // -------------------------------------------------------------------------

    [Theory]
    [InlineData("")]                                    // empty
    [InlineData("   ")]                                 // whitespace only
    [InlineData("{{a,b,c} : {(a,b)} : 3}")]             // old colon format
    [InlineData("abc")]                                 // bare string
    [InlineData("(({a,b,c},{{a,b}}),x)")]               // non-integer K
    [InlineData("(({a,b,c},{{a,b}})")]                  // unbalanced / truncated
    public void VERTEXCOVER_Constructor_Throws_On_Invalid_Instance(string instance) {
        Assert.Throws<ProblemParseException>(() => new VERTEXCOVER(instance));
    }

    // -------------------------------------------------------------------------
    // Verifier — malformed certificates (must throw CertificateParseException)
    // -------------------------------------------------------------------------

    [Theory]
    [InlineData("")]        // empty
    [InlineData("   ")]     // whitespace only
    [InlineData("{a,,b}")]  // a blank node name
    public void VERTEXCOVER_Verifier_Throws_On_Malformed_Certificate(string certificate) {
        VERTEXCOVER testVert = new VERTEXCOVER();
        VCVerifier verifier = testVert.defaultVerifier;
        Assert.Throws<CertificateParseException>(() => verifier.verify(testVert, certificate));
    }

    // #762: "{}" is the empty set, a well-formed answer, not a parse error. It covers a graph with no edges,
    // within any K >= 0.
    [Theory]
    [InlineData("(({a,b},{}),0)", "{}", true)]
    [InlineData("(({a,b},{}),2)", "{}", true)]
    [InlineData("(({a,b},{}),0)", "{ }", true)]
    [InlineData("(({a,b},{}),-1)", "{}", false)]
    [InlineData("(({a,b,c,d,e},{{a,b},{a,c},{a,e},{b,e},{c,d}}),3)", "{}", false)]
    [InlineData("(({a,b,c,d},{{a,b},{a,c},{a,d}}),0)", "{}", false)]
    public void VERTEXCOVER_Verifier_Reads_EmptySet(string instance, string certificate, bool expected) {
        VERTEXCOVER problem = new VERTEXCOVER(instance);
        Assert.Equal(expected, problem.defaultVerifier.verify(problem, certificate));
    }

    [Theory] //tests with default graph string Certificates of this test represent junk or empty data.
    [InlineData("(({a,b,c,d},{{a,b},{a,c},{a,d}}),1)", "{a}")] //four node graph dependent on a with a in cert
    [InlineData("(({a,b,c,d},{{a,b},{a,c},{a,d}}),3)", "{b,c,d}")] //four node graph dependent on a with all nodes except a in cert, K = 3: exactly K nodes
    [InlineData("(({a,b,c,d,e},{{a,b},{a,c},{a,d},{a,e},{b,c},{b,d},{b,e},{c,e},{c,d},{d,e}}),5)", "{a,b,c,d}}")] //five node connected graph, test four nodes
    [InlineData("(({a,b,c,d,e},{{a,b},{a,c},{a,d},{a,e},{b,c},{b,d},{b,e},{c,e},{c,d},{d,e}}),5)", "{e,b,c,d}}")] //five node connected graph, test four nodes
    public void VERTEXCOVER_verify_theory_true(string VERTEXCOVER_Instance, string testCertificate) {
        VERTEXCOVER testVert = new VERTEXCOVER(VERTEXCOVER_Instance);
        VCVerifier verifier = testVert.defaultVerifier;
        bool isValidCover = verifier.verify(testVert, testCertificate);
        Assert.True(isValidCover);
    }

    [Theory] //tests with default graph string and various certificates, this shows that certificates can be accepted in many formats. (false case)
    [InlineData("(({a,b,c,d},{{a,b},{a,c},{a,d}}),1)", "{b,c}")] //four node graph dependent on a without a, or all other nodes in cert
    [InlineData("(({a,b,c,d},{{a,b},{a,c},{a,d}}),1)", "{b,c,d}")] //covers every edge, but with 3 nodes where K = 1 allows one (#747)
    [InlineData("(({a,b,c,d},{{a,b},{a,c},{a,d}}),2)", "{b,c,d}")] //one node more than K = 2
    [InlineData("(({a,b,c,d,e},{{a,b},{a,c},{a,d},{a,e},{b,c},{b,d},{b,e},{c,e},{c,d},{d,e}}),5)", "{a,b}}")] //five node connected graph, test two nodes (ideal solution is 3 nodes, two is impossible)
    [InlineData("(({a,b,c,d,e},{{a,b},{a,c},{a,d},{a,e},{b,c},{b,d},{b,e},{c,e},{c,d},{d,e}}),5)", "{e,b}}")] //five node connected graph, test two nodes
    public void VERTEXCOVER_verify_theory_false(string VERTEXCOVER_Instance, string testCertificate) {
        VERTEXCOVER testVert = new VERTEXCOVER(VERTEXCOVER_Instance);
        VCVerifier verifier = testVert.defaultVerifier;
        bool isValidCover = verifier.verify(testVert, testCertificate);
        Assert.False(isValidCover);
    }

    // -------------------------------------------------------------------------
    // Verifier — K bound (#747): a cover with more than K nodes is rejected
    // -------------------------------------------------------------------------

    [Theory]
    [InlineData("(({a,b,c,d},{{a,b},{a,c},{a,d}}),1)", "{a,b}")]     // valid cover, K+1 nodes
    [InlineData("(({a,b,c,d},{{a,b},{a,c},{a,d}}),1)", "{b,c,d}")]   // valid cover, 3 nodes > K=1
    [InlineData("(({a,b,c},{{a,b},{b,c}}),2)", "{a,b,c}")]           // valid cover, K+1 nodes
    public void VERTEXCOVER_Verifier_Rejects_Cover_Larger_Than_K(string instance, string certificate) {
        VERTEXCOVER problem = new VERTEXCOVER(instance);
        Assert.False(problem.defaultVerifier.verify(problem, certificate));
    }

    [Theory]
    [InlineData("(({a,b,c},{{a,b},{b,c}}),2)", "{b}")]       // fewer than K nodes is fine ("at most K")
    [InlineData("(({a,b,c},{{a,b},{b,c}}),2)", "{a,c}")]     // exactly K nodes
    [InlineData("(({a,b,c},{{a,b},{b,c}}),2)", "{b,b,b}")]   // repeated node counts once
    public void VERTEXCOVER_Verifier_Accepts_Cover_Within_K(string instance, string certificate) {
        VERTEXCOVER problem = new VERTEXCOVER(instance);
        Assert.True(problem.defaultVerifier.verify(problem, certificate));
    }

    // -------------------------------------------------------------------------
    // VertexCoverBruteForce
    // -------------------------------------------------------------------------

    [Fact]
    public void VertexCoverBruteForce_Output_Passes_Verifier() {
        VERTEXCOVER problem = new VERTEXCOVER("(({a,b,c,d,e},{{a,b},{a,c},{a,e},{b,e},{c,d}}),3)");
        VertexCoverBruteForce solver = new VertexCoverBruteForce();
        VCVerifier verifier = new VCVerifier();

        string certificate = solver.solve(problem);

        Assert.True(verifier.verify(problem, certificate), $"Solver output failed verifier for: {problem.instance}");
    }

    [Fact]
    public void VertexCoverBruteForce_SingleEdge_MinimalCover() {
        // Two nodes, one edge: a size-1 cover must exist (either endpoint covers it).
        VERTEXCOVER problem = new VERTEXCOVER("(({a,b},{{a,b}}),1)");
        VertexCoverBruteForce solver = new VertexCoverBruteForce();
        VCVerifier verifier = new VCVerifier();

        string certificate = solver.solve(problem);

        Assert.True(verifier.verify(problem, certificate), $"Solver output failed verifier for: {problem.instance}");
    }

    [Fact]
    public void VertexCoverBruteForce_KTooSmall_ReturnsEmptyBraces() {
        // A triangle needs at least 2 nodes to cover every edge -- K=1 is infeasible.
        VERTEXCOVER problem = new VERTEXCOVER("(({a,b,c},{{a,b},{b,c},{a,c}}),1)");
        VertexCoverBruteForce solver = new VertexCoverBruteForce();

        string certificate = solver.solve(problem);

        Assert.Equal("{}", certificate);
    }

    [Fact]
    public void VertexCoverBruteForce_FullyConnectedGraph_FindsCoverAmongTies() {
        // A 5-clique has many valid size-4 covers (any 4 of the 5 nodes); the solver only
        // needs to find one of them, exercising nextComb across several increments.
        VERTEXCOVER problem = new VERTEXCOVER(
            "(({a,b,c,d,e},{{a,b},{a,c},{a,d},{a,e},{b,c},{b,d},{b,e},{c,e},{c,d},{d,e}}),4)");
        VertexCoverBruteForce solver = new VertexCoverBruteForce();
        VCVerifier verifier = new VCVerifier();

        string certificate = solver.solve(problem);

        Assert.True(verifier.verify(problem, certificate), $"Solver output failed verifier for: {problem.instance}");
    }

    [Fact]
    public void VertexCoverBruteForce_KEqualsFullNodeCount_TrivialSingleCombination() {
        // K == |nodes| means C(n,n)=1: exactly one combination (all nodes) is ever tried.
        VERTEXCOVER problem = new VERTEXCOVER("(({a,b,c},{{a,b},{b,c}}),3)");
        VertexCoverBruteForce solver = new VertexCoverBruteForce();
        VCVerifier verifier = new VCVerifier();

        string certificate = solver.solve(problem);

        Assert.True(verifier.verify(problem, certificate), $"Solver output failed verifier for: {problem.instance}");
    }

    [Fact]
    public void VertexCoverBruteForce_GetSolutionDict_MapsSolvedAndUnsolvedNodes() {
        VertexCoverBruteForce solver = new VertexCoverBruteForce();
        string instance = "(({a,b,c},{{a,b},{b,c}}),1)";

        Dictionary<string, bool> dict = solver.getSolutionDict(instance, "{b}");

        Assert.True(dict["b"]);
        Assert.False(dict["a"]);
        Assert.False(dict["c"]);
    }

    // VertexCoverBruteForce — K=0 regression (GitHub issue #532)
    // -------------------------------------------------------------------------

    ///<summary>
    /// K=0 on a graph with no edges: the empty set trivially covers a graph with
    /// zero edges, so the brute-force solver should return "{}" rather than crash
    /// building an empty-index certificate.
    ///</summary>
    [Fact]
    public void VertexCoverBruteForce_KZero_ReturnsEmptyCertificate() {
        VERTEXCOVER problem = new VERTEXCOVER("(({a,b},{}),0)");
        VertexCoverBruteForce solver = new VertexCoverBruteForce();

        string certificate = solver.solve(problem);

        Assert.Equal("{}", certificate);
    }

    ///<summary>
    /// K=0 on a graph that DOES have edges: no 0-node vertex cover can exist, so the
    /// solver should sanely report "no solution" ("{}") instead of crashing while
    /// building the (empty) candidate certificate for K=0.
    ///</summary>
    [Fact]
    public void VertexCoverBruteForce_KZero_WithEdges_DoesNotThrow() {
        VERTEXCOVER problem = new VERTEXCOVER("(({a,b,c,d},{{a,b},{a,c},{a,d}}),0)");
        VertexCoverBruteForce solver = new VertexCoverBruteForce();

        string certificate = solver.solve(problem);

        Assert.Equal("{}", certificate);
    }

    // -------------------------------------------------------------------------
    // VertexCoverBoundedSearchTree
    // -------------------------------------------------------------------------

    [Fact]
    public void VertexCoverBoundedSearchTree_Output_Passes_Verifier() {
        VERTEXCOVER problem = new VERTEXCOVER("(({a,b,c,d,e},{{a,b},{a,c},{a,e},{b,e},{c,d}}),3)");
        VertexCoverBoundedSearchTree solver = new VertexCoverBoundedSearchTree();
        VCVerifier verifier = new VCVerifier();

        string certificate = solver.solve(problem);

        Assert.True(verifier.verify(problem, certificate), $"Solver output failed verifier for: {problem.instance}");
    }

    [Fact]
    public void VertexCoverBoundedSearchTree_SingleEdge_MinimalCover() {
        // Two nodes, one edge: a size-1 cover must exist (either endpoint covers it).
        VERTEXCOVER problem = new VERTEXCOVER("(({a,b},{{a,b}}),1)");
        VertexCoverBoundedSearchTree solver = new VertexCoverBoundedSearchTree();
        VCVerifier verifier = new VCVerifier();

        string certificate = solver.solve(problem);

        Assert.True(verifier.verify(problem, certificate), $"Solver output failed verifier for: {problem.instance}");
    }

    [Fact]
    public void VertexCoverBoundedSearchTree_KTooSmall_ReturnsEmptyBraces() {

        VERTEXCOVER problem = new VERTEXCOVER("(({a,b,c},{{a,b},{b,c},{a,c}}),1)");
        VertexCoverBoundedSearchTree solver = new VertexCoverBoundedSearchTree();

        string certificate = solver.solve(problem);

        Assert.Equal("{}", certificate);
    }

    ///<summary>
    /// K=0 on a graph with no edges: the empty set trivially covers it, so the
    /// bounded search tree solver should return "{}" (GitHub issue #532).
    ///</summary>
    [Fact]
    public void VertexCoverBoundedSearchTree_KZero_NoEdges_ReturnsEmptyBraces() {
        VERTEXCOVER problem = new VERTEXCOVER("(({a,b},{}),0)");
        VertexCoverBoundedSearchTree solver = new VertexCoverBoundedSearchTree();

        string certificate = solver.solve(problem);

        Assert.Equal("{}", certificate);
    }

    ///<summary>
    /// K=0 on a graph that DOES have edges: no 0-node vertex cover can exist, so the
    /// solver should report "no solution" ("{}") instead of crashing (GitHub issue #532).
    ///</summary>
    [Fact]
    public void VertexCoverBoundedSearchTree_KZero_WithEdges_ReturnsEmptyBraces() {
        VERTEXCOVER problem = new VERTEXCOVER("(({a,b,c,d},{{a,b},{a,c},{a,d}}),0)");
        VertexCoverBoundedSearchTree solver = new VertexCoverBoundedSearchTree();

        string certificate = solver.solve(problem);

        Assert.Equal("{}", certificate);
    }

    [Fact]
    public void VertexCoverBoundedSearchTree_FullyConnectedGraph_FindsCoverAmongTies() {
        VERTEXCOVER problem = new VERTEXCOVER(
            "(({a,b,c,d,e},{{a,b},{a,c},{a,d},{a,e},{b,c},{b,d},{b,e},{c,e},{c,d},{d,e}}),4)");
        VertexCoverBoundedSearchTree solver = new VertexCoverBoundedSearchTree();
        VCVerifier verifier = new VCVerifier();

        string certificate = solver.solve(problem);

        Assert.True(verifier.verify(problem, certificate), $"Solver output failed verifier for: {problem.instance}");
    }

    [Fact]
    public void VertexCoverBoundedSearchTree_KEqualsFullNodeCount_TrivialSingleCombination() {
        // K == |nodes| means C(n,n)=1: exactly one combination (all nodes) is ever tried.
        VERTEXCOVER problem = new VERTEXCOVER("(({a,b,c},{{a,b},{b,c}}),3)");
        VertexCoverBoundedSearchTree solver = new VertexCoverBoundedSearchTree();
        VCVerifier verifier = new VCVerifier();

        string certificate = solver.solve(problem);

        Assert.True(verifier.verify(problem, certificate), $"Solver output failed verifier for: {problem.instance}");
    }

    // -------------------------------------------------------------------------
    // VertexCoverBussKernelization
    // -------------------------------------------------------------------------

    [Fact]
    public void VertexCoverBussKernelization_Output_Passes_Verifier() {
        VERTEXCOVER problem = new VERTEXCOVER("(({a,b,c,d,e},{{a,b},{a,c},{a,e},{b,e},{c,d}}),3)");
        VertexCoverBussKernelization solver = new VertexCoverBussKernelization();
        VCVerifier verifier = new VCVerifier();

        string certificate = solver.solve(problem);

        Assert.True(verifier.verify(problem, certificate), $"Solver output failed verifier for: {problem.instance}");
    }

    [Fact]
    public void VertexCoverBussKernelization_SingleEdge_MinimalCover() {
        // Two nodes, one edge: a size-1 cover must exist (either endpoint covers it).
        VERTEXCOVER problem = new VERTEXCOVER("(({a,b},{{a,b}}),1)");
        VertexCoverBussKernelization solver = new VertexCoverBussKernelization();
        VCVerifier verifier = new VCVerifier();

        string certificate = solver.solve(problem);

        Assert.True(verifier.verify(problem, certificate), $"Solver output failed verifier for: {problem.instance}");
    }

    [Fact]
    public void VertexCoverBussKernelization_KTooSmall_ReturnsEmptyBraces() {

        VERTEXCOVER problem = new VERTEXCOVER("(({a,b,c},{{a,b},{b,c},{a,c}}),1)");
        VertexCoverBussKernelization solver = new VertexCoverBussKernelization();

        string certificate = solver.solve(problem);

        Assert.Equal("{}", certificate);
    }

    [Fact]
    public void VertexCoverBussKernelization_FullyConnectedGraph_FindsCoverAmongTies() {
        VERTEXCOVER problem = new VERTEXCOVER(
            "(({a,b,c,d,e},{{a,b},{a,c},{a,d},{a,e},{b,c},{b,d},{b,e},{c,e},{c,d},{d,e}}),4)");
        VertexCoverBussKernelization solver = new VertexCoverBussKernelization();
        VCVerifier verifier = new VCVerifier();

        string certificate = solver.solve(problem);

        Assert.True(verifier.verify(problem, certificate), $"Solver output failed verifier for: {problem.instance}");
    }

    [Fact]
    public void VertexCoverBussKernelization_KEqualsFullNodeCount_TrivialSingleCombination() {
        // K == |nodes| means C(n,n)=1: exactly one combination (all nodes) is ever tried.
        VERTEXCOVER problem = new VERTEXCOVER("(({a,b,c},{{a,b},{b,c}}),3)");
        VertexCoverBussKernelization solver = new VertexCoverBussKernelization();
        VCVerifier verifier = new VCVerifier();

        string certificate = solver.solve(problem);

        Assert.True(verifier.verify(problem, certificate), $"Solver output failed verifier for: {problem.instance}");
    }

    [Fact]
    public void GreedyVertexCover_CoverLargerThanK_ReturnsEmptySet() {
        // Two disjoint edges need a cover of size 2, so K=1 cannot be met.
        VERTEXCOVER problem = new VERTEXCOVER("(({a,b,c,d},{{a,b},{c,d}}),1)");
        GreedyVertexCover solver = new GreedyVertexCover();

        Assert.Equal("{}", solver.solve(problem));
    }

    [Fact]
    public void GreedyVertexCover_CoverWithinK_ReturnsVerifiedCertificate() {
        VERTEXCOVER problem = new VERTEXCOVER("(({a,b,c,d},{{a,b},{c,d}}),2)");
        GreedyVertexCover solver = new GreedyVertexCover();

        string certificate = solver.solve(problem);

        Assert.True(new VCVerifier().verify(problem, certificate));
    }
}
