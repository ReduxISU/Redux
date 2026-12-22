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
    [InlineData(typeof(Dictionary<string, long>), true)]
    [InlineData(typeof(IDictionary<string, ulong>), true)]
    [InlineData(typeof(List<KeyValuePair<string, long>>), false)]   // pairs, not a dictionary
    [InlineData(typeof(KeyValuePair<string, long>[]), false)]
    public void HoldsLongs_MatchesLongsAndCollectionsOfThem(Type type, bool expected) =>
        Assert.Equal(expected, LongAsStringJson.HoldsLongs(type));

    // The supported shapes, serialized for real rather than only classified.
    public sealed class Shapes {
        public long One { get; set; } = 9007199254740993;
        public ulong? Maybe { get; set; } = 9007199254740993;
        public List<long> List { get; set; } = [9007199254740993, 2];
        public long[] Array { get; set; } = [9007199254740993];
        public Dictionary<string, long> Dictionary { get; set; } = new() { ["a"] = 9007199254740993 };
        public IReadOnlyDictionary<string, long> ReadOnly { get; set; } = new Dictionary<string, long> { ["b"] = 9007199254740993 };
        public List<KeyValuePair<string, long>> Pairs { get; set; } = [new("c", 9007199254740993)];
        public int Small { get; set; } = 3;
    }

    [Fact]
    public void Serialize_WritesEveryLongAsAString_AndLeavesPairsAndIntsAlone() {
        var options = LongAsStringJson.Apply(new JsonSerializerOptions(), type => type == typeof(Shapes));
        JsonElement json = JsonDocument.Parse(JsonSerializer.Serialize(new Shapes(), options)).RootElement;

        Assert.Equal(PastDouble, json.GetProperty("One").GetString());
        Assert.Equal(PastDouble, json.GetProperty("Maybe").GetString());
        Assert.Equal(PastDouble, json.GetProperty("List")[0].GetString());
        Assert.Equal("2", json.GetProperty("List")[1].GetString());
        Assert.Equal(PastDouble, json.GetProperty("Array")[0].GetString());
        Assert.Equal(PastDouble, json.GetProperty("Dictionary").GetProperty("a").GetString());
        Assert.Equal(PastDouble, json.GetProperty("ReadOnly").GetProperty("b").GetString());
        // A list of pairs serializes (as Key/Value objects) instead of throwing; its numbers are not reached.
        Assert.Equal("c", json.GetProperty("Pairs")[0].GetProperty("Key").GetString());
        Assert.Equal(JsonValueKind.Number, json.GetProperty("Small").ValueKind);
    }
}
