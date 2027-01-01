using System.Net;
using System.Text;
using System.Text.Json;
using API.Interfaces;
using Xunit;

namespace redux_tests;
#pragma warning disable CS1591

// Exact Cover to Subset Sum, Hitting Set to Exact Cover and Subset Sum to Knapsack returned "" from mapSolutions (#828).
public class SetNumberMapSolutions_Tests : IClassFixture<AppFactory> {
    private readonly HttpClient _client;

    public SetNumberMapSolutions_Tests(AppFactory factory) {
        _client = factory.CreateClient();
    }

    private static IReduction Build(string reduction, string instance) =>
        (IReduction)Activator.CreateInstance(ProblemProvider.Reductions[reduction.ToLower()], instance)!;

    private async Task<(HttpStatusCode Status, string Body)> Post(string path, string instance) {
        var content = new StringContent(JsonSerializer.Serialize(instance), Encoding.UTF8, "application/json");
        var response = await _client.PostAsync("/ProblemProvider/" + path, content, TestContext.Current.CancellationToken);
        return (response.StatusCode, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    // The problem's verifier on the problem object itself (IVerifier<T>), so a target object that disagrees with its text fails.
    private static bool Verifies(IProblem problem, string certificate) {
        object verifier = problem.GetType().GetProperty("defaultVerifier")!.GetValue(problem)!;
        var typed = verifier.GetType().GetMethod("verify", [problem.GetType(), typeof(string)])!;
        try { return (bool)typed.Invoke(verifier, [problem, certificate])!; } catch { return false; }
    }

    [Theory]
    [InlineData("KarpExactCoverToSubsetSum", "({1,2,3,4},{{1,2,3},{2,3},{4,1}})", "{{2,3},{4,1}}", "{20,65}")]
    [InlineData("KarpExactCoverToSubsetSum", "({a,b,c},{{a},{b,c},{a,b}})", "{{a},{b,c}}", "{1,20}")]
    [InlineData("reduceToEXACTCOVER", "({1,2,3,4},{{1,3},{2,3,4},{1,4}})", "{1,2}", "{{1,3},{2}}")]
    [InlineData("reduceToEXACTCOVER", "({a,b,c},{{a,b},{c}})", "{a,c}", "{{1},{2}}")]
    [InlineData("FengReduction", "({1,7,12,15},28)", "{1,12,15}", "{(1,1),(12,12),(15,15)}")]
    [InlineData("FengReduction", "({3,5,9},8)", "{3,5}", "{(3,3),(5,5)}")]
    public void CorrectSourceAnswer_MapsToACorrectTargetAnswer(string reduction, string instance, string answer, string expected) {
        IReduction red = Build(reduction, instance);
        Assert.True(Verifies(red.reductionFrom, answer), $"{answer} should be a correct {red.reductionFrom.problemName} answer");
        string mapped = red.mapSolutions(answer);
        Assert.Equal(expected, mapped);
        Assert.True(Verifies(red.reductionTo, mapped), $"{mapped} should be a correct {red.reductionTo.problemName} answer");
    }

    [Theory]
    [InlineData("KarpExactCoverToSubsetSum", "({1,2,3,4},{{1,2,3},{2,3},{4,1}})", "{{1,2}}")]
    [InlineData("KarpExactCoverToSubsetSum", "({1,2,3,4},{{1,2,3},{2,3},{4,1}})", "{2,3}")]
    [InlineData("KarpExactCoverToSubsetSum", "({1,2,3,4},{{1,2,3},{2,3},{4,1}})", "nonsense")]
    [InlineData("reduceToEXACTCOVER", "({1,2,3,4},{{1,3},{2,3,4},{1,4}})", "{9}")]
    [InlineData("reduceToEXACTCOVER", "({1,2,3,4},{{1,3},{2,3,4},{1,4}})", "1,2")]
    [InlineData("FengReduction", "({1,7,12,15},28)", "{2}")]
    [InlineData("FengReduction", "({1,7,12,15},28)", "{1,12")]
    public async Task AnswerThatIsNotOne_Is400(string reduction, string instance, string answer) {
        var (status, body) = await Post($"mapSolution?reduction={reduction}&solution={Uri.EscapeDataString(answer)}", instance);
        Assert.True(status == HttpStatusCode.BadRequest, body);
    }

    [Fact]
    public void ExactCoverToSubsetSum_DefaultInstance_KeepsItsTarget() {
        Assert.Equal("({21,20,65},85)", Build("KarpExactCoverToSubsetSum", "({1,2,3,4},{{1,2,3},{2,3},{4,1}})").reductionTo.instance);
    }

    [Fact]
    public void ExactCoverToSubsetSum_LargestThatFits_IsExact() {
        // 15 elements in base 4: T = (4^15 - 1) / 3 = 357913941, and the set {15} is 4^14 = 268435456.
        var red = Build("KarpExactCoverToSubsetSum", "({1,2,3,4,5,6,7,8,9,10,11,12,13,14,15},{{1,2},{3},{15}})");
        Assert.Equal("({5,16,268435456},357913941)", red.reductionTo.instance);
    }
}
