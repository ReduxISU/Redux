using System.Text.Json;
using API.Interfaces;
using API.Interfaces.JSON_Objects;
using API.Problems.NPHard.NPH_WEIGHTEDMINIMUMSETCOVER;
using API.Problems.NPHard.NPH_WEIGHTEDMINIMUMSETCOVER.Visualizations;
using API.Problems.NPComplete.NPC_SETCOVER;
using API.Problems.NPComplete.NPC_SETCOVER.Visualizations;
using Xunit;

namespace redux_tests;
#pragma warning disable CS1591

public class WeightedMinimumSetCoverVisualization_Tests {
    [Theory]
    [InlineData("({s2,s3},5)", 5)]
    [InlineData("({s1,s4},7)", 7)]
    public void FeasibleCovers_HighlightByIdentifierAndExposeObjective(string certificate, int weight) {
        var problem = new WEIGHTEDMINIMUMSETCOVER();
        var visualizer = new WeightedMinimumSetCoverVisualization();
        var initial = visualizer.visualize(problem);
        var solved = Assert.IsType<API_SET>(visualizer.SolvedVisualization(problem, certificate));
        Assert.Equal(2, initial.data.list!.Count);
        Assert.Equal(3, solved.data.list!.Count);
        Assert.Equal(weight.ToString(), solved.data.list[2].list![1].value);
        var triples = solved.data.list[1].list!;
        foreach (var triple in triples) {
            string id = triple.list![0].value!;
            Assert.Equal(certificate.Contains(id, StringComparison.Ordinal) ? "Solution" : "Background", triple.color);
        }
        Assert.All(solved.data.list[0].list!, e => Assert.Equal("Solution", e.color));
        Assert.Equal(initial.data.list[0].id, solved.data.list[0].id);
        Assert.Equal(initial.data.list[1].id, solved.data.list[1].id);
    }

    [Theory]
    [InlineData("garbage")]
    [InlineData("({s1},5)")]
    [InlineData("({s2,s3},9)")]
    [InlineData("({s2,s2,s3},7)")]
    [InlineData("({unknown},0)")]
    [InlineData("{}")]
    public void InvalidOrInfeasibleCertificates_KeepInitialPayload(string certificate) {
        var problem = new WEIGHTEDMINIMUMSETCOVER();
        var visualizer = new WeightedMinimumSetCoverVisualization();
        Assert.Equal(JsonSerializer.Serialize(visualizer.visualize(problem)),
            JsonSerializer.Serialize(Assert.IsType<API_SET>(visualizer.SolvedVisualization(problem, certificate))));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(9007199254740991)]
    [InlineData(9007199254740992)]
    [InlineData(9007199254740993)]
    [InlineData(long.MaxValue)]
    public void WeightsAndTotals_AreLosslessDecimalStrings(long weight) {
        var problem = new WEIGHTEDMINIMUMSETCOVER($"({{a}},((s,{{a}},{weight})))");
        var result = Assert.IsType<API_SET>(new WeightedMinimumSetCoverVisualization().SolvedVisualization(problem, $"({{s}},{weight})"));
        string json = JsonSerializer.Serialize(result);
        using var document = JsonDocument.Parse(json);
        var parts = document.RootElement.GetProperty("data").GetProperty("list");
        Assert.Equal(weight.ToString(), parts[1].GetProperty("list")[0].GetProperty("list")[2].GetProperty("value").GetString());
        Assert.Equal(weight.ToString(), parts[2].GetProperty("list")[1].GetProperty("value").GetString());
    }

    [Fact]
    public void EmptyCoverAndIdenticalContents_KeepDistinctVisualIdentities() {
        var visualizer = new WeightedMinimumSetCoverVisualization();
        var empty = Assert.IsType<API_SET>(visualizer.SolvedVisualization(new("({},())"), "({},0)"));
        Assert.Equal("0", empty.data.list![2].list![1].value);
        var identical = Assert.IsType<API_SET>(visualizer.SolvedVisualization(
            new("({a},((s1,{a},2),(s2,{a},1)))"), "({s2},1)"));
        var triples = identical.data.list![1].list!;
        Assert.NotEqual(triples[0].id, triples[1].id);
        Assert.Equal("Background", triples[0].color);
        Assert.Equal("Solution", triples[1].color);
    }

    [Fact]
    public void NpcSetCover_ParserVerifierAndVisualizationStayUnchanged() {
        var problem = new SETCOVER();
        Assert.True(problem.defaultVerifier.verify(problem, "{{1,2,3},{4,5}}"));
        Assert.False(problem.defaultVerifier.verify(problem, "{{1,2,3}}"));
        var original = new SetCoverDefaultVisualization().visualize(problem);
        Assert.Equal("set", original.kind);
        Assert.Equal(3, original.data.list!.Count); // Original (U,S,K) contract.
    }
}
