using System.Net;
using System.Text;
using System.Text.Json;
using Xunit;

namespace redux_tests;

/// <summary>
/// #1121: the API builds with checked arithmetic, so a number that outgrows its type refuses the job with one 400
/// (<c>number_too_large</c>, with detail and hint) instead of wrapping into a wrong answer. One solver, one reduction
/// and one verifier, each with a well-formed instance whose arithmetic passes int.MaxValue. On the visualization branch
/// (#1052) these get exact 64-bit answers, or the reduction's own size message, instead; ArithmeticOverflow_Tests keeps
/// the overflow-to-400 mapping covered.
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

    private async Task<string> Post200(string path, object body) {
        var content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
        var response = await _client.PostAsync($"/ProblemProvider/{path}", content, TestContext.Current.CancellationToken);
        string text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"expected 200, got {(int)response.StatusCode}: {text}");
        return text;
    }

    // On the visualization branch these computations add in 64-bit, so the instances main overflows on get exact answers
    // instead of a 400: the even split of the three numbers, and a certificate whose sum (2147483648) is not 5.
    [Fact]
    public async Task Solve_PastIntRange_GivesTheExactSplit() =>
        Assert.Contains("{(2147483646,1),(2147483647)}", await Post200("solve?solver=PartitionBruteForce", "{2147483647,2147483646,1}"));

    [Fact]
    public async Task Verify_PastIntRange_GivesTheExactAnswer() =>
        Assert.Contains("False", await Post200("verify?verifier=SubsetSumVerifier",
            new { problemInstance = "({2147483647,1},5)", certificate = "{2147483647,1}" }));

    // Partition -> Weighted Cut's K is the sum squared over 4: 92,683 squared over 4 passes int.MaxValue (#830). The
    // reduction checks that itself and says which number does not fit.
    [Theory]
    [InlineData("reduce?reduction=WEIGHTEDCUTReduction")]
    [InlineData("visualizeReduction?reduction=WEIGHTEDCUTReduction&solution={}")]
    public async Task Reduce_PastIntRange_Answers400_SayingWhatDoesNotFit(string path) {
        JsonElement body = await Post400(path, "{46341,46342}");
        Assert.Contains("does not fit Weighted Cut's integers", body.ToString());
    }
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
