using System.Net.Http.Json;
using System.Text.Json;
using API.Interfaces;
using Xunit;

namespace redux_tests;
#pragma warning disable CS1591

// #1034: browsers read JSON numbers as doubles, which round past 2^53, so every 64-bit integer of a problem object is
// written as a string. 2^53 + 1 = 9007199254740993 is the smallest whole number a double can't hold.
public class LongAsString_Endpoint_Tests(AppFactory factory) : IClassFixture<AppFactory> {
    private readonly HttpClient _client = factory.CreateClient();
    private const string PastDouble = "9007199254740993";

    private async Task<JsonElement> ProblemInstance(string problem, string instance) {
        var response = await _client.PostAsJsonAsync($"/ProblemProvider/problemInstance?problem={problem}", instance,
            TestContext.Current.CancellationToken);
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.IsSuccessStatusCode, body);
        return JsonDocument.Parse(body).RootElement;
    }

    [Fact]
    public async Task WeightedMaxClique_WeightsAndTotal_AreExactStrings() {
        var json = await ProblemInstance("WEIGHTEDMAXCLIQUE", $"(({{a,b}},{{{{a,b}}}}),((a,{PastDouble}),(b,2)))");
        var weights = json.GetProperty("weights");
        Assert.Equal(JsonValueKind.String, weights.GetProperty("a").ValueKind);
        Assert.Equal(PastDouble, weights.GetProperty("a").GetString());
        Assert.Equal("2", weights.GetProperty("b").GetString());
        Assert.Equal("9007199254740995", json.GetProperty("totalVertexWeight").GetString());
    }

    [Fact]
    public async Task MaximumValueKnapsack_CapacityValuesAndWeights_AreExactStrings_AndIndexStaysANumber() {
        var json = await ProblemInstance("MAXIMUMVALUEKNAPSACK", $"(((10,{PastDouble}),(20,100)),{PastDouble})");
        Assert.Equal(PastDouble, json.GetProperty("capacity").GetString());
        Assert.Equal("9007199254741093", json.GetProperty("totalItemValue").GetString());
        var first = json.GetProperty("items")[0];
        Assert.Equal("10", first.GetProperty("Weight").GetString());
        Assert.Equal(PastDouble, first.GetProperty("Value").GetString());
        Assert.Equal(JsonValueKind.Number, first.GetProperty("Index").ValueKind);
    }

    [Theory]
    [InlineData(typeof(long), true)]
    [InlineData(typeof(ulong?), true)]
    [InlineData(typeof(IReadOnlyDictionary<string, long>), true)]
    [InlineData(typeof(List<long>), true)]
    [InlineData(typeof(long[]), true)]
    [InlineData(typeof(int), false)]
    [InlineData(typeof(string), false)]
    [InlineData(typeof(Dictionary<long, string>), false)]
    [InlineData(typeof(List<int>), false)]
    public void HoldsLongs_MatchesLongsAndCollectionsOfThem(Type type, bool expected) =>
        Assert.Equal(expected, LongAsStringJson.HoldsLongs(type));
}
