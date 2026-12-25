using System.Net;
using System.Text;
using System.Text.Json;
using Xunit;

namespace redux_tests;

/// <summary>
/// #1121: the API builds with checked arithmetic, so a number that outgrows its type refuses the job with one 400
/// (<c>number_too_large</c>, with detail and hint) instead of wrapping into a wrong answer. One solver, one reduction
/// and one verifier, each with a well-formed instance whose arithmetic passes int.MaxValue.
/// </summary>
public class NumberTooLarge_Endpoint_Tests(AppFactory factory) : IClassFixture<AppFactory> {
    private readonly HttpClient _client = factory.CreateClient();

    private async Task<JsonElement> Post400(string path, object body) {
        var content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
        var response = await _client.PostAsync($"/ProblemProvider/{path}", content, TestContext.Current.CancellationToken);
        string text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"expected 400, got {(int)response.StatusCode}: {text}");
        return JsonDocument.Parse(text).RootElement;
    }

    private static void AssertNumberTooLarge(JsonElement body) {
        Assert.Equal("number_too_large", body.GetProperty("error").GetString());
        Assert.False(string.IsNullOrEmpty(body.GetProperty("detail").GetString()));
        Assert.False(string.IsNullOrEmpty(body.GetProperty("hint").GetString()));
    }

    // The solver checks each choice with Knapsack's verifier, whose total weight passes int.MaxValue.
    [Fact]
    public async Task Solve_PastIntRange_Answers400_NumberTooLarge() =>
        AssertNumberTooLarge(await Post400("solve?solver=KnapsackBruteForce", "({(2147483647,1),(1,1)},5,2)"));

    // Subset Sum -> Partition adds up S, which passes int.MaxValue.
    [Theory]
    [InlineData("reduce?reduction=SubsetSumToPartitionReduction")]
    [InlineData("visualizeReduction?reduction=SubsetSumToPartitionReduction&solution={}")]
    public async Task Reduce_PastIntRange_Answers400_NumberTooLarge(string path) =>
        AssertNumberTooLarge(await Post400(path, "({2147483647,1},5)"));

    // K = 2147483648 cannot be read as an int, so the instance is malformed: nothing was computed that could grow too large.
    [Theory]
    [InlineData("reduce?reduction=KarpReduceSAT")]
    [InlineData("gadgets?reduction=KarpReduceSAT")]
    [InlineData("mapSolution?reduction=KarpReduceSAT&solution={}")]
    [InlineData("mapSolutionBack?reduction=KarpReduceSAT&solution={}")]
    [InlineData("visualizeReduction?reduction=KarpReduceSAT&solution={}")]
    public async Task Reduce_InstanceNumberTooLongToRead_IsAnInputParseError(string path) {
        var body = await Post400(path, "(({a},{}),2147483648)");
        Assert.Equal("reduction_input_parse_error", body.GetProperty("error").GetString());
        Assert.Equal("(({a},{}),2147483648)", body.GetProperty("received").GetString());
    }

    // The certificate's total weight passes int.MaxValue.
    [Fact]
    public async Task Verify_PastIntRange_Answers400_NumberTooLarge() =>
        AssertNumberTooLarge(await Post400("verify?verifier=KnapsackVerifier",
            new { problemInstance = "({(2147483647,1),(1,1)},5,2)", certificate = "{(2147483647,1),(1,1)}" }));
}

/// <summary>#1121: an overflow from reading a number too long for its type is still malformed input; one from arithmetic is not.</summary>
public class ArithmeticOverflow_Tests {
    [Fact]
    public void ParsingANumberTooLong_IsAParseFailure_NotArithmeticOverflow() {
        var ex = Assert.Throws<OverflowException>(() => int.Parse("99999999999"));
        Assert.False(API.Interfaces.ParseGuard.IsArithmeticOverflow(ex));
        Assert.True(API.Interfaces.ParseGuard.IsCertificateParseFailure(ex));
    }

    [Fact]
    public void CheckedArithmetic_IsArithmeticOverflow_NotAParseFailure() {
        int big = int.MaxValue;
        var ex = Assert.Throws<OverflowException>(() => checked(big + 1));
        Assert.True(API.Interfaces.ParseGuard.IsArithmeticOverflow(ex));
        Assert.False(API.Interfaces.ParseGuard.IsCertificateParseFailure(ex));
    }
}
