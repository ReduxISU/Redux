using API.Interfaces;
using API.Problems.NPHard.NPH_MAXIMUMINDEPENDENTSET;
using API.Problems.NPHard.NPH_MAXIMUMINDEPENDENTSET.Solvers;
using API.Problems.NPHard.NPH_MAXIMUMINDEPENDENTSET.Verifiers;
using Xunit;

namespace redux_tests;
#pragma warning disable CS1591

public class MAXIMUMINDEPENDENTSET_Tests {
    [Theory]
    [InlineData("({a,b,c,d,e},{{a,b},{b,c},{c,d},{d,e},{a,e},{b,e}})", "{a,c}")]
    [InlineData("({a,b,c},{})", "{a,b,c}")]
    [InlineData("({a,b,c},{{a,b},{b,c}})", "{a,c}")]
    [InlineData("({},{})", "{}")]
    public void BruteForce_FindsABestAnswer(string instance, string expected) {
        var problem = new MAXIMUMINDEPENDENTSET(instance);
        Assert.Equal(expected, new MaximumIndependentSetBruteForce().solve(problem));
    }

    [Theory]
    [InlineData("{a,c}", true)]
    [InlineData("{a}", true)]
    [InlineData("{a,b}", false)]
    [InlineData("{a,z}", false)]
    public void Verifier_OnTheDefaultInstance(string certificate, bool expected) =>
        Assert.Equal(expected, new MaximumIndependentSetVerifier().verify(new MAXIMUMINDEPENDENTSET(), certificate));

    [Fact]
    public void BruteForce_StopsWhenItsTimeIsUp() =>
        Assert.Equal(SolveRun.TimedOutAnswer, new MaximumIndependentSetBruteForce { timerHasExpired = true }.solve(new MAXIMUMINDEPENDENTSET()));

    [Fact]
    public void BadInstance_IsRefused() => Assert.Throws<ProblemParseException>(() => new MAXIMUMINDEPENDENTSET("garbage"));
}
