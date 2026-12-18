using Xunit;
using API.Problems.NPComplete.NPC_HAMILTONIAN;
using API.Problems.NPComplete.NPC_HAMILTONIAN.Verifiers;
using API.Problems.NPComplete.NPC_HAMILTONIAN.Solvers;
using API.Problems.NPComplete.NPC_PDTSP.ReduceTo.NPC_HAMILTONIAN;
using API.Interfaces;
using SPADE;

namespace redux_tests;
#pragma warning disable CS1591

public class HAMILTONIAN_Tests {

    [Fact]
    public void HAMILTONIAN_Default_Instantiation() {
        HAMILTONIAN hamiltonian = new HAMILTONIAN();
        UtilCollectionGraph graph = hamiltonian.graph;
        Assert.Equal(hamiltonian.instance, graph.ToString());
        Assert.Equal(hamiltonian.defaultInstance, graph.ToString());
    }

    [Fact]
    public void HAMILTONIAN_Custom_Instantiation() {
        HAMILTONIAN hamiltonian = new HAMILTONIAN("({1,2,3,4},{{1,2},{2,3},{3,4},{4,1}})");
        UtilCollectionGraph graph = hamiltonian.graph;
        Assert.Equal(hamiltonian.instance, graph.ToString());
        Assert.Equal("({1,2,3,4},{{1,2},{2,3},{3,4},{4,1}})", hamiltonian.instance);
    }

    [Theory] // Tests Hamiltonian verifier with a few certificates
    // Default instance: ({1,2,3,4,5},{{2,1},{1,3},{2,3},{3,5},{2,4},{4,5}})
    [InlineData("({1,2,3,4,5},{{2,1},{1,3},{2,3},{3,5},{2,4},{4,5}})", "{1,3,5,4,2}", true)] // 1-3,3-5,5-4,4-2,2-1 all edges exist; visits every node once
    [InlineData("({1,2,3,4,5},{{2,1},{1,3},{2,3},{3,5},{2,4},{4,5}})", "{1,3,5,4,2,1}", true)] // same cycle with the starting node repeated at the end
    [InlineData("({1,2,3,4,5},{{2,1},{1,3},{2,3},{3,5},{2,4},{4,5}})", "{1,2,3,4,5}", false)] // 3-4 is not an edge
    [InlineData("({1,2,3,4,5},{{2,1},{1,3},{2,3},{3,5},{2,4},{4,5}})", "{1,3,5,4}", false)] // omits node 2 -- not every node visited
    public void HAMILTONIAN_verifier(string instance, string certificate, bool expected) {
        HAMILTONIAN hamiltonian = new HAMILTONIAN(instance);
        HamiltonianVerifier verifier = new HamiltonianVerifier();
        bool result = verifier.verify(hamiltonian, certificate);
        Assert.Equal(expected, result);
    }

    [Theory] // Tests the solver produces a cycle the verifier accepts
    [InlineData("({1,2,3,4,5},{{2,1},{1,3},{2,3},{3,5},{2,4},{4,5}})")]
    [InlineData("({1,2,3,4},{{1,2},{2,3},{3,4},{4,1}})")]
    public void HAMILTONIAN_solver(string instance) {
        HAMILTONIAN hamiltonian = new HAMILTONIAN(instance);
        HamiltonianBruteForce solver = hamiltonian.defaultSolver;
        string solvedString = solver.solve(hamiltonian);
        Assert.True(hamiltonian.defaultVerifier.verify(hamiltonian, solvedString));
    }

    [Fact]
    public void HAMILTONIAN_ToPDTSP_SplitsDepotAndAddsOrderedRequest() {
        var reduction = new HamiltonianToPDTSPReduction("({a,b,c},{{a,b},{b,c},{c,a}})");
        var target = reduction.reductionTo;

        Assert.Equal(
            "(({a,b,c,Pickup,Delivery},{({a,Pickup},1),({a,Delivery},1),({Pickup,b},1),"
            + "({Delivery,b},1),({b,c},1),({Pickup,c},1),({Delivery,c},1)}),a,{(Pickup,Delivery)},5)",
            target.instance);
        Assert.True(target.defaultVerifier.verify(target, "{a,Pickup,b,c,Delivery,a}"));
        Assert.False(target.defaultVerifier.verify(target, "{a,Delivery,c,b,Pickup,a}"));
    }

    [Theory]
    [InlineData("{b,c,a}", "{a,Pickup,b,c,Delivery,a}")]
    [InlineData("{c,b,a,c}", "{a,Pickup,c,b,Delivery,a}")]
    public void HAMILTONIAN_ToPDTSP_MapsRotatedCertificates(string certificate, string expected) {
        var reduction = new HamiltonianToPDTSPReduction("({a,b,c},{{a,b},{b,c},{c,a}})");

        string mapped = reduction.mapSolutions(certificate);

        Assert.Equal(expected, mapped);
        Assert.True(reduction.reductionTo.defaultVerifier.verify(reduction.reductionTo, mapped));
    }

    [Theory]
    [InlineData("({Depot,Pickup,Delivery,Pickup1},{{Depot,Pickup},{Pickup,Delivery},{Delivery,Pickup1},{Pickup1,Depot}})", true)]
    [InlineData("({a,b},{{a,b}})", true)]
    [InlineData("({a,b,c,d,e},{{a,b},{b,c},{c,a},{a,d},{d,e},{e,a}})", false)]
    [InlineData("({a},{})", false)]
    [InlineData("({},{})", false)]
    public void HAMILTONIAN_ToPDTSP_PreservesDecisionAnswer(string instance, bool expected) {
        var reduction = new HamiltonianToPDTSPReduction(instance);
        var source = reduction.reductionFrom;
        var target = reduction.reductionTo;

        string sourceAnswer = source.defaultSolver.solve(source);
        string targetAnswer = target.defaultSolver.solve(target);

        Assert.Equal(expected, sourceAnswer != "{}");
        Assert.Equal(expected, targetAnswer != "{}");
        if (expected) {
            Assert.True(target.defaultVerifier.verify(target, reduction.mapSolutions(sourceAnswer)));
        }
    }
}
