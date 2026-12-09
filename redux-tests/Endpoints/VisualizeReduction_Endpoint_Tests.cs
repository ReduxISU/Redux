using System.Net;
using System.Text;
using System.Text.Json;
using API;
using API.Interfaces;
using Xunit;

namespace redux_tests;
#pragma warning disable CS1591

// #927 / #817: visualizeReduction answered 500 for some reductions and chains. Every reduction, and every chain of two,
// run on its source's default instance and default solver's answer, now answers a picture or a 4xx, never a 5xx.
public class VisualizeReduction_Endpoint_Tests(AppFactory factory) : IClassFixture<AppFactory> {
    private readonly HttpClient _client = factory.CreateClient();

    private static IReduction? TryCreate(Type type) {
        try { return Activator.CreateInstance(type) as IReduction; } catch { return null; }
    }

    private static List<(string Key, IReduction Reduction)> AllReductions() => ProblemProvider.Reductions
        .Where(r => r.Value.Assembly == typeof(ProblemProvider).Assembly)
        .Select(r => (r.Key, Reduction: TryCreate(r.Value)))
        .Where(r => r.Reduction is not null)
        .Select(r => (r.Key, r.Reduction!))
        .OrderBy(r => r.Key)
        .ToList();

    public static TheoryData<string> Reductions() => new(AllReductions().Select(r => r.Key));

    public static TheoryData<string> ChainsOfTwo() {
        var all = AllReductions();
        return new(from a in all
                   from b in all
                   where a.Reduction.reductionTo.GetType() == b.Reduction.reductionFrom.GetType()
                   select $"{a.Key}-{b.Key}");
    }

    private async Task AssertNoServerError(string chain) {
        var first = TryCreate(ProblemProvider.Reductions[chain.Split('-')[0]])!;
        string instance = first.reductionFrom.defaultInstance;
        string solution = first.reductionFrom.defaultSolver.solve(instance);
        var content = new StringContent(JsonSerializer.Serialize(instance), Encoding.UTF8, "application/json");
        var response = await _client.PostAsync(
            $"/ProblemProvider/visualizeReduction?reduction={chain}&solution={Uri.EscapeDataString(solution)}", content,
            TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True((int)response.StatusCode < 500, $"{(int)response.StatusCode}: {body[..Math.Min(400, body.Length)]}");
    }

    [Theory]
    [MemberData(nameof(Reductions))]
    public Task EveryReduction_AnswersWithoutAServerError(string reduction) => AssertNoServerError(reduction);

    [Theory]
    [MemberData(nameof(ChainsOfTwo))]
    public Task EveryChainOfTwo_AnswersWithoutAServerError(string chain) => AssertNoServerError(chain);

    // #817: Subset Sum -> Partition draws the split the Subset Sum answer stands for.
    [Fact]
    public async Task SubsetSumToPartition_DrawsTheMappedSplit() {
        var content = new StringContent(JsonSerializer.Serialize("({1,7,12,15},28)"), Encoding.UTF8, "application/json");
        var response = await _client.PostAsync(
            $"/ProblemProvider/visualizeReduction?reduction=subsetsumtopartitionreduction&solution={Uri.EscapeDataString("{1,12,15}")}",
            content, TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, body);
        Assert.Contains("\"Solution\"", body);
        Assert.Contains("\"SolutionAlt\"", body);
    }

    // #927: a reduction that would write numbers too large for its target answers 400 reduction_too_large.
    [Theory]
    [InlineData("reduce?reduction=karpexactcovertosubsetsum")]
    [InlineData("visualizeReduction?reduction=karpexactcovertosubsetsum&solution={}")]
    public async Task AReductionPastItsTargetsNumbers_Answers400_ReductionTooLarge(string path) {
        string tooLarge = "({1,2,3,4,5,6,7,8,9,10,11,12},{{1,2},{3,4},{5,6},{7,8},{9,10},{11,12}})";
        var content = new StringContent(JsonSerializer.Serialize(tooLarge), Encoding.UTF8, "application/json");
        var response = await _client.PostAsync($"/ProblemProvider/{path}", content, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement;
        Assert.Equal("reduction_too_large", body.GetProperty("error").GetString());
        Assert.Equal("KarpExactCoverToSubsetSum", body.GetProperty("reduction").GetString());
        Assert.Equal("Subset Sum", body.GetProperty("problem").GetString());
        Assert.Contains("2,306,881,200", body.GetProperty("detail").GetString());
        Assert.False(string.IsNullOrEmpty(body.GetProperty("hint").GetString()));
    }
}
