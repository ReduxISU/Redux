//ArcsetTests.cs
using Xunit;
using API.Problems.NPComplete.NPC_ARCSET;
using API.Problems.NPComplete.NPC_VERTEXCOVER.ReduceTo.NPC_ARCSET;
using API.Problems.NPComplete.NPC_ARCSET.Verifiers;
using API.Problems.NPComplete.NPC_ARCSET.Solvers;
using API.Problems.NPComplete.NPC_VERTEXCOVER;
using API.Interfaces;
using SPADE;
namespace redux_tests;

#pragma warning disable CS1591

public class ARCSET_Tests {
    [Fact]
    public void ARCSET_Generic_Add_Test() {
        Assert.Equal(2, (1 + 1));
    }

    /// <summary>
    /// Tests the default instance of an arcset graph
    /// 
    /// </summary>
    [Fact]
    public void ARCSETGraph_Default_Instantiation_Test() {

        ARCSET testingArc = new ARCSET();
        UtilCollectionGraph testGraph = testingArc.graph;
        Assert.Equal(testingArc.instance, "(" + testGraph.ToString() + ",1)"); //Tests that the arcset instance string is equal to its generated graph string plus the rest of the problem
        Assert.Equal(1, testingArc.K);
        Assert.Equal(testingArc.defaultInstance, "(" + testGraph.ToString() + ",1)"); //Bonus test that ensures the default instance and the current instance are the same. 
        Assert.Equal("(({1,2,3,4,5},{(1,2),(2,3),(3,1),(4,5),(5,2),(3,4)}),1)", testingArc.defaultInstance); //tests default instance
    }

    [Fact]
    public void ARCSETGraph_Custom_Instance() {
        ARCSET testingArc = new ARCSET("(({1,2,3,4,5},{(4,1),(1,2),(4,3),(3,2),(2,4)}),1)");
        UtilCollectionGraph testGraph = testingArc.graph;
        Assert.Equal(testingArc.instance, "(" + testGraph.ToString() + ",1)"); //Tests that the arcset instance string is equal to its generated graph string, plus the rest of the problem
        Assert.Equal(1, testingArc.K);  //test that it parsed the K value correctly
        Assert.Equal("(({1,2,3,4,5},{(4,1),(1,2),(4,3),(3,2),(2,4)}),1)", testingArc.instance); //
    }

    [Fact]
    public void ARCSET_verify_falseoutput() {

        ARCSET testArc = new ARCSET();
        ArcSetVerifier verifier = new ArcSetVerifier();
        Assert.False(verifier.verify(testArc, "{(3,2),(4,1)}"));
    }

    [Theory] //tests with default graph string Certificates of this test represent junk or empty data. 
    [InlineData("(({1,2,3,4},{(4,1),(1,2),(4,3),(3,2),(2,4)}),1)", "{(2,4)}")]
    public void ARCSET_verify_theory_true(string ARCSET_Instance, string testCertificate) {
        ARCSET testArc = new ARCSET(ARCSET_Instance);
        ArcSetVerifier verifier = new ArcSetVerifier();
        bool isStillArcset = verifier.verify(testArc, testCertificate);
        Assert.True(isStillArcset);
    }

    [Theory] //tests with default graph string and various certificates, this shows that certificates can be accepted in many formats. (false case)
    [InlineData("(({1,2,3,4},{(4,1),(1,2),(4,3),(3,2),(2,4)}),1)", "{(3,2),(4,1)}")]
    [InlineData("(({1,2,3,4},{(4,1),(1,2),(4,3),(3,2),(2,4)}),1)", "{(4,1),(1,2)}")]
    [InlineData("(({1,2,3,4},{(4,1),(1,2),(4,3),(3,2),(2,4)}),1)", "{(4,1),(3,2)}")]
    [InlineData("(({1,2,3,4},{(4,1),(1,2),(4,3),(3,2),(2,4)}),1)", "{(4,2)}")]
    public void ARCSET_verify_theory_false(string ARCSET_Instance, string testCertificate) {
        ARCSET testArc = new ARCSET(ARCSET_Instance);
        ArcSetVerifier verifier = new ArcSetVerifier();
        bool isStillArcset = verifier.verify(testArc, testCertificate);
        Assert.False(isStillArcset);
    }

    // Text that isn't a set of edges is malformed, not a wrong answer: SPADE 0.2.0 refuses it (a FormatException, which
    // the API turns into a 400 with the certificate format). SPADE 0.1.2 read both of these as some set and said no.
    [Theory]
    [InlineData("{(3,2) (4,1)}")] // missing comma between the edges
    [InlineData(" ")]             // nothing at all
    public void ARCSET_verify_throws_on_malformed_certificate(string testCertificate) {
        ARCSET testArc = new ARCSET("(({1,2,3,4},{(4,1),(1,2),(4,3),(3,2),(2,4)}),1)");
        Assert.Throws<SpadeParseException>(() => new ArcSetVerifier().verify(testArc, testCertificate));
    }


    [Fact]
    public void ARCSET_solve() {
        ARCSET testArc = new ARCSET();
        ArcSetBruteForce solver = testArc.defaultSolver;
        string solvedString = solver.solve(testArc);
        Assert.Equal("{(2,3)}", solvedString);
    }


    // -------------------------------------------------------------------------
    // Format declarations
    // -------------------------------------------------------------------------

    [Fact]
    public void ARCSET_Instance_Format_Described() {
        ARCSET arc = new ARCSET();
        Assert.NotNull(arc.instanceFormat);
        Assert.NotEmpty(arc.instanceFormat);
        Assert.Contains("N,E),K", arc.instanceFormat);
    }

    [Fact]
    public void ARCSET_Certificate_Format_Described() {
        ARCSET arc = new ARCSET();
        Assert.NotNull(arc.certificateFormat);
        Assert.NotEmpty(arc.certificateFormat);
        Assert.Contains("edges", arc.certificateFormat);
    }

    [Fact]
    public void ARCSET_Certificate_Format_Example_Is_Actually_Valid() {
        // The "Example: {(2,3)}" quoted in certificateFormat must be a real, verifiable
        // certificate for defaultInstance — not just descriptive prose.
        ARCSET arc = new ARCSET();
        ArcSetVerifier verifier = new ArcSetVerifier();
        Assert.True(verifier.verify(arc, ArcSetVerifier.CertificateExample));
    }

    [Theory]
    //default instance test.
    [InlineData("(({a,b,c,d,e,f,g},{{a,b},{a,c},{c,d},{c,e},{d,f},{e,f},{e,g}}),3)", "(({a0,a1,b0,b1,c0,c1,d0,d1,e0,e1,f0,f1,g0,g1},{(a0,a1),(a1,b0),(a1,c0),(b0,b1),(b1,a0),(c0,c1),(c1,a0),(c1,d0),(c1,e0),(d0,d1),(d1,c0),(d1,f0),(e0,e1),(e1,c0),(e1,f0),(e1,g0),(f0,f1),(f1,d0),(f1,e0),(g0,g1),(g1,e0)}),3)")]
    public void Vertex_To_Arcset_Reduction(string vertexInstance, string expectedArcsetInstance) {
        VERTEXCOVER testVCover = new VERTEXCOVER(vertexInstance);
        LawlerKarp reduction = new LawlerKarp(testVCover);
        ARCSET reducedToArcsetInstance = reduction.reduce();
        string arcInstance = reducedToArcsetInstance.instance;
        Assert.Equal(new UtilCollection(expectedArcsetInstance), new UtilCollection(arcInstance));
    }

    // #784: a certificate is a set of the graph's edges; one that names anything else is not one, even on a graph that is
    // already acyclic.
    [Theory]
    [InlineData("{(7,8)}")]
    [InlineData("{(2,1)}")]
    [InlineData("{(1,2),(9,9)}")]
    public void ARCSET_verify_rejects_edges_outside_the_graph(string certificate) {
        Assert.False(new ArcSetVerifier().verify(new ARCSET("(({1,2,3},{(1,2),(2,3)}),2)"), certificate));
    }

    [Fact]
    public void ARCSET_verify_still_accepts_the_graphs_own_edges() {
        var problem = new ARCSET("(({1,2,3},{(1,2),(2,3)}),2)");
        Assert.True(new ArcSetVerifier().verify(problem, "{(1,2)}"));
        Assert.True(new ArcSetVerifier().verify(problem, "{}"));
    }

    // #789: the brute force tried one-edge removals first, so an acyclic graph got an edge it did not need to remove.
    [Theory]
    [InlineData("(({1,2,3},{(1,2),(2,3)}),1)")]
    [InlineData("(({1,2,3},{(1,2),(2,3)}),0)")]
    [InlineData("(({1,2,3,4},{(1,2),(1,3),(2,4),(3,4)}),2)")]
    [InlineData("(({1,2},{}),1)")]
    public void ARCSET_BruteForce_AnswersTheEmptySet_OnAnAcyclicGraph(string instance) {
        ARCSET arc = new ARCSET(instance);
        string answer = new ArcSetBruteForce().solve(arc);
        Assert.Equal("{}", answer);
        Assert.True(arc.defaultVerifier.verify(arc, answer));
    }

    [Theory]
    [InlineData("(({1,2,3},{(1,2),(2,3)}),0)")]
    [InlineData("(({1,2,3},{(1,2),(2,3)}),1)")]
    [InlineData("(({1,2,3},{(1,2),(2,3)}),3)")]
    public void ARCSET_Verifier_AcceptsTheEmptySet_OnAnAcyclicGraph(string instance) {
        ARCSET arc = new ARCSET(instance);
        Assert.True(new ArcSetVerifier().verify(arc, "{}"));
    }

    [Theory]
    [InlineData("(({1,2,3},{(1,2),(2,3),(3,1)}),0)")]
    [InlineData("(({1,2,3},{(1,2),(2,3),(3,1)}),1)")]
    public void ARCSET_Verifier_RejectsTheEmptySet_OnACyclicGraph(string instance) {
        ARCSET arc = new ARCSET(instance);
        Assert.False(new ArcSetVerifier().verify(arc, "{}"));
    }

    [Fact]
    public void ARCSET_BruteForce_StillRemovesAnEdge_OnACyclicGraph() {
        ARCSET arc = new ARCSET("(({1,2,3},{(1,2),(2,3),(3,1)}),1)");
        string answer = new ArcSetBruteForce().solve(arc);
        Assert.NotEqual("{}", answer);
        Assert.True(arc.defaultVerifier.verify(arc, answer));
    }
}
