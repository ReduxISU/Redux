using API.Interfaces;
using API.Problems.NPHard.NPH_MINIMUMDOMINATINGSET;
using API.Problems.NPHard.NPH_MINIMUMDOMINATINGSET.Solvers;
using API.Problems.NPHard.NPH_MINIMUMDOMINATINGSET.Verifiers;
using Xunit;

namespace redux_tests;
#pragma warning disable CS1591

public class MINIMUMDOMINATINGSET_Tests {
    [Theory]
    [InlineData("({a,b,c,d,e,f},{{a,b},{b,c},{c,d},{d,e},{e,f},{b,f}})", "{b,d}")]
    [InlineData("({a,b,c},{})", "{a,b,c}")]
    [InlineData("({a,b,c},{{a,b},{b,c}})", "{b}")]
    [InlineData("({},{})", "{}")]
    public void BruteForce_FindsABestAnswer(string instance, string expected) {
        var problem = new MINIMUMDOMINATINGSET(instance);
        Assert.Equal(expected, new MinimumDominatingSetBruteForce().solve(problem));
    }

    [Theory]
    [InlineData("{b,d}", true)]
    [InlineData("{a,b,c,d,e,f}", true)]
    [InlineData("{a}", false)]
    [InlineData("{b,z}", false)]
    public void Verifier_OnTheDefaultInstance(string certificate, bool expected) =>
        Assert.Equal(expected, new MinimumDominatingSetVerifier().verify(new MINIMUMDOMINATINGSET(), certificate));

    [Fact]
    public void BruteForce_StopsWhenItsTimeIsUp() =>
        Assert.Equal(SolveRun.TimedOutAnswer, new MinimumDominatingSetBruteForce { timerHasExpired = true }.solve(new MINIMUMDOMINATINGSET()));

    [Fact]
    public void BadInstance_IsRefused() => Assert.Throws<ProblemParseException>(() => new MINIMUMDOMINATINGSET("garbage"));
}
