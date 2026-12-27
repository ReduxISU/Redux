using API.Interfaces;
using API.Problems.NPHard.NPH_MINIMUMSETCOVER;
using API.Problems.NPHard.NPH_MINIMUMSETCOVER.Solvers;
using API.Problems.NPHard.NPH_MINIMUMSETCOVER.Verifiers;
using Xunit;

namespace redux_tests;
#pragma warning disable CS1591

public class MINIMUMSETCOVER_Tests {
    [Theory]
    [InlineData("({1,2,3,4,5,6},{{1,2,3},{2,4},{3,5},{4,5,6},{1,6}})", "{{1,2,3},{4,5,6}}")]
    [InlineData("({1,2},{{1},{2}})", "{{1},{2}}")]
    [InlineData("({1,2,3},{{1},{2}})", "{}")]
    [InlineData("({},{})", "{}")]
    public void BruteForce_FindsABestAnswer(string instance, string expected) {
        var problem = new MINIMUMSETCOVER(instance);
        Assert.Equal(expected, new MinimumSetCoverBruteForce().solve(problem));
    }

    [Theory]
    [InlineData("{{1,2,3},{4,5,6}}", true)]
    [InlineData("{{1,2,3},{2,4},{3,5},{1,6}}", true)]
    [InlineData("{{1,2,3}}", false)]
    [InlineData("{{1,2,3,4,5,6}}", false)]
    public void Verifier_OnTheDefaultInstance(string certificate, bool expected) =>
        Assert.Equal(expected, new MinimumSetCoverVerifier().verify(new MINIMUMSETCOVER(), certificate));

    [Fact]
    public void BruteForce_StopsWhenItsTimeIsUp() =>
        Assert.Equal(SolveRun.TimedOutAnswer, new MinimumSetCoverBruteForce { timerHasExpired = true }.solve(new MINIMUMSETCOVER()));

    [Fact]
    public void BadInstance_IsRefused() => Assert.Throws<ProblemParseException>(() => new MINIMUMSETCOVER("garbage"));
}
