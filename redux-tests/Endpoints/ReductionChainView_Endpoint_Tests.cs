using System.Net;
using System.Text;
using System.Text.Json;
using API.Interfaces;
using Xunit;

namespace redux_tests;
#pragma warning disable CS1591

// The Reduction View of a chain A -> B -> C (/ProblemProvider/reductionChainView): one reductionView body per hop, only the
// last hop solves, and every earlier hop maps back exactly the answer the hop after it handed back. Every test reads the
// real endpoint response.
public class ReductionChainView_Endpoint_Tests : IClassFixture<AppFactory> {
    private readonly HttpClient _client;

    public ReductionChainView_Endpoint_Tests(AppFactory factory) {
        _client = factory.CreateClient();
    }

    private const string EcToSs = "KarpExactCoverToSubsetSum", SsToPartition = "SubsetSumToPartitionReduction",
        PartitionToCut = "WEIGHTEDCUTReduction", CliqueToVc = "sipserReductionVertexCover", VcToSetCover = "KarpVertexCoverToSetCover";
    private const string SmallExactCover = "({1,2,3},{{1},{2,3},{1,2}})";

    private static IReduction Template(string reduction) =>
        (IReduction)Activator.CreateInstance(ProblemProvider.Reductions[reduction.ToLower()])!;

    private static string DefaultInstance(string reduction) => Template(reduction).reductionFrom.instance;

    private async Task<(HttpStatusCode Status, string Body)> Post(string url, string instance) {
        var content = new StringContent(JsonSerializer.Serialize(instance), Encoding.UTF8, "application/json");
        var response = await _client.PostAsync(url, content, TestContext.Current.CancellationToken);
        return (response.StatusCode, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    private Task<(HttpStatusCode Status, string Body)> PostChain(string query, string instance) =>
        Post($"/ProblemProvider/reductionChainView?{query}", instance);

    private async Task<JsonElement> Chain(string path, string instance) {
        var (status, body) = await PostChain($"path={path}", instance);
        Assert.True(status == HttpStatusCode.OK, body);
        return JsonDocument.Parse(body).RootElement;
    }

    private async Task<JsonElement> BadRequest(string query, string instance, string error) {
        var (status, body) = await PostChain(query, instance);
        Assert.True(status == HttpStatusCode.BadRequest, body);
        var root = JsonDocument.Parse(body).RootElement;
        Assert.Equal(error, root.GetProperty("error").GetString());
        return root;
    }

    private async Task<string> TargetInstance(string reduction, string instance) {
        var (status, body) = await Post($"/ProblemProvider/reduce?reduction={reduction}", instance);
        Assert.True(status == HttpStatusCode.OK, body);
        return JsonDocument.Parse(body).RootElement.GetProperty("reductionTo").GetProperty("instance").GetString()!;
    }

    private static List<string> Phases(JsonElement hop) =>
        hop.GetProperty("frames").EnumerateArray().Select(f => f.GetProperty("phase").GetString()!).Distinct().ToList();

    private static List<JsonElement> Phase(JsonElement hop, string phase) =>
        hop.GetProperty("frames").EnumerateArray().Where(f => f.GetProperty("phase").GetString() == phase).ToList();

    // The answer a hop is handed, as its handoff caption names it ("The answer from C, mapped back to B: {...}.").
    private static string Handed(JsonElement hop) =>
        Assert.Single(Phase(hop, "handoff")).GetProperty("caption").GetString()!.Split(": ", 2)[1].TrimEnd('.');

    // The endpoint's own backward map, to check each hop maps exactly what it was handed.
    private async Task<string> MapBack(string reduction, string sourceInstance, string answer) {
        var (status, body) = await Post($"/ProblemProvider/mapSolutionBack?reduction={reduction}&solution={Uri.EscapeDataString(answer)}", sourceInstance);
        Assert.True(status == HttpStatusCode.OK, body);
        return JsonDocument.Parse(body).RootElement.GetString()!;
    }

    // What every successful chain must satisfy: the wrapper, each hop's instances against /reduce, the phases (build, solve, map
    // on the last hop; build, handoff, map before it), one Done per hop, and the answer handed down the chain hop by hop.
    private async Task CheckChain(JsonElement chain, string[] path, string firstInstance) {
        Assert.Equal("ReductionChain", chain.GetProperty("type").GetString());
        Assert.Equal(path, chain.GetProperty("path").EnumerateArray().Select(e => e.GetString()!).ToArray());
        var hops = chain.GetProperty("hops").EnumerateArray().ToList();
        Assert.Equal(path.Length, hops.Count);
        Assert.False(chain.GetProperty("timedOut").GetBoolean());

        var problems = chain.GetProperty("problems").EnumerateArray().Select(e => e.GetString()!).ToList();
        Assert.Equal(path.Length + 1, problems.Count);
        string instance = firstInstance;
        for (int k = 0; k < path.Length; k++) {
            var hop = hops[k];
            Assert.Equal("Reduction", hop.GetProperty("type").GetString());
            Assert.Equal(path[k], hop.GetProperty("reduction").GetString());
            Assert.Equal(problems[k], hop.GetProperty("source").GetProperty("problem").GetString());
            Assert.Equal(problems[k + 1], hop.GetProperty("target").GetProperty("problem").GetString());
            Assert.Equal(instance, hop.GetProperty("source").GetProperty("instance").GetString());
            string target = await TargetInstance(path[k], instance);
            Assert.Equal(target, hop.GetProperty("target").GetProperty("instance").GetString());
            instance = target;

            bool last = k == path.Length - 1;
            Assert.Equal(last ? ["build", "solve", "map"] : new List<string> { "build", "handoff", "map" }, Phases(hop));
            var frames = hop.GetProperty("frames").EnumerateArray().ToList();
            Assert.Single(frames, f => f.GetProperty("event").GetString() == "Done");
            Assert.Equal("Done", frames[^1].GetProperty("event").GetString());
            Assert.Single(frames, f => f.TryGetProperty("ok", out _));
            if (!last) {
                var handoff = Assert.Single(Phase(hop, "handoff"));
                Assert.Equal(JsonValueKind.Null, handoff.GetProperty("step").ValueKind);
                Assert.Contains(handoff.GetProperty("event").GetString(), new[] { "Accept", "Reject" });
                Assert.StartsWith($"The answer from {problems[k + 2]}, mapped back to {problems[k + 1]}: ", handoff.GetProperty("caption").GetString());
            }
        }

        // Walk the answer back by hand with mapSolutionBack: each earlier hop's handoff names exactly what the hop after it
        // mapped back (the last hop maps its own solve's answer, which its map's Done judges), and mapping the first hop's
        // handoff back gives the chain's answer.
        for (int k = path.Length - 2; k >= 0; k--) {
            string handed = Handed(hops[k]);
            string expected = k == 0 ? chain.GetProperty("answer").GetString()! : Handed(hops[k - 1]);
            string sourceInstance = hops[k].GetProperty("source").GetProperty("instance").GetString()!;
            Assert.Equal(expected, await MapBack(path[k], sourceInstance, handed));
            // The hop's own map phase maps that answer: its closing Done names what it mapped back to.
            Assert.Contains(expected, hops[k].GetProperty("frames").EnumerateArray().Last().GetProperty("caption").GetString());
        }
        // The last hop's map ends on the answer it hands to the hop before it.
        if (path.Length > 1)
            Assert.Contains(Handed(hops[^2]), hops[^1].GetProperty("frames").EnumerateArray().Last().GetProperty("caption").GetString());
    }

    [Fact]
    public async Task ExactCoverToSubsetSumToPartition_DefaultInstance_MapsBackToAValidCover() {
        string instance = DefaultInstance(EcToSs);
        var chain = await Chain($"{EcToSs},{SsToPartition}", instance);
        await CheckChain(chain, [EcToSs, SsToPartition], instance);
        Assert.True(chain.GetProperty("ok").GetBoolean());
        Assert.True(Template(EcToSs).reductionFrom.defaultVerifier.verify(instance, chain.GetProperty("answer").GetString()!));
    }

    [Fact]
    public async Task CliqueToVertexCoverToSetCover_DefaultInstance_MapsBackToAValidClique() {
        string instance = DefaultInstance(CliqueToVc);
        var chain = await Chain($"{CliqueToVc},{VcToSetCover}", instance);
        await CheckChain(chain, [CliqueToVc, VcToSetCover], instance);
        Assert.True(chain.GetProperty("ok").GetBoolean());
    }

    [Fact]
    public async Task ThreeHops_ToWeightedCut_OnASmallInstance() {
        var chain = await Chain($"{EcToSs},{SsToPartition},{PartitionToCut}", SmallExactCover);
        await CheckChain(chain, [EcToSs, SsToPartition, PartitionToCut], SmallExactCover);
        Assert.Equal(JsonValueKind.True, chain.GetProperty("ok").ValueKind);
    }

    [Fact]
    public async Task ThreeHops_ToWeightedCut_OnTheDefaultInstance_NamesTheHopThatFails() {
        var error = await BadRequest($"path={EcToSs},{SsToPartition},{PartitionToCut}", DefaultInstance(EcToSs), "hop_failed");
        Assert.Equal(PartitionToCut, error.GetProperty("reduction").GetString());
        Assert.Equal(3, error.GetProperty("hop").GetInt32());
        Assert.False(string.IsNullOrEmpty(error.GetProperty("detail").GetString()));
    }

    [Fact]
    public async Task FromAndTo_GiveTheSameBodyAsTheExplicitPath() {
        string instance = DefaultInstance(EcToSs);
        var (status, byPath) = await PostChain($"path={EcToSs},{SsToPartition}", instance);
        Assert.True(status == HttpStatusCode.OK, byPath);
        var (status2, byProblems) = await PostChain("from=EXACTCOVER&to=PARTITION", instance);
        Assert.True(status2 == HttpStatusCode.OK, byProblems);
        Assert.Equal(byPath, byProblems);
    }

    [Fact]
    public async Task OneHop_IsTheReductionViewBody() {
        string instance = DefaultInstance(EcToSs);
        var chain = await Chain(EcToSs, instance);
        var (status, view) = await Post($"/ProblemProvider/reductionView?reduction={EcToSs}", instance);
        Assert.True(status == HttpStatusCode.OK, view);
        var hop = Assert.Single(chain.GetProperty("hops").EnumerateArray());
        Assert.Equal(view, hop.GetRawText());
        Assert.Equal(JsonDocument.Parse(view).RootElement.GetProperty("solver").GetString(), chain.GetProperty("solver").GetString());
    }

    [Fact]
    public async Task HopsThatDoNotConnect_AreAChainMismatch() {
        var error = await BadRequest($"path={EcToSs},{CliqueToVc}", DefaultInstance(EcToSs), "chain_mismatch");
        Assert.Equal(1, error.GetProperty("hop").GetInt32());
        Assert.Equal(EcToSs, error.GetProperty("reduction").GetString());
        Assert.Equal(CliqueToVc, error.GetProperty("next").GetString());
    }

    [Fact]
    public async Task AnUnknownReduction_IsNamed() {
        var error = await BadRequest($"path={EcToSs},NoSuchReduction", DefaultInstance(EcToSs), "unknown_reduction");
        Assert.Equal("NoSuchReduction", error.GetProperty("received").GetString());
    }

    [Fact]
    public async Task AnEmptyPath_IsRefused() {
        await BadRequest("path=,", DefaultInstance(EcToSs), "empty_path");
        await BadRequest("", DefaultInstance(EcToSs), "empty_path");
    }

    [Fact]
    public async Task MoreThanSixHops_IsTooLong() {
        string path = string.Join(",", Enumerable.Repeat(EcToSs, ProblemProvider.MaxChainHops + 1));
        var error = await BadRequest($"path={path}", DefaultInstance(EcToSs), "chain_too_long");
        Assert.Equal(ProblemProvider.MaxChainHops, error.GetProperty("most").GetInt32());
    }

    [Fact]
    public async Task NoPathBetweenTheProblems_IsNoPath() {
        await BadRequest("from=PARTITION&to=EXACTCOVER", DefaultInstance(SsToPartition), "no_path");
    }

    [Fact]
    public async Task AMalformedFirstInstance_IsAParseError() {
        var (status, body) = await PostChain($"path={EcToSs},{SsToPartition}", "not an exact cover");
        Assert.True(status == HttpStatusCode.BadRequest, body);
        Assert.EndsWith("parse_error", JsonDocument.Parse(body).RootElement.GetProperty("error").GetString());
    }
}

// A chain whose one solve runs past a 50 ms budget: the last hop ends its solve on the stopped frame, and every hop's map says
// there is nothing to map back; the chain has no answer and no verdict.
public class ReductionChainView_TimeLimit_Tests : IClassFixture<TinyBudgetAppFactory> {
    private readonly HttpClient _client;

    public ReductionChainView_TimeLimit_Tests(TinyBudgetAppFactory factory) {
        _client = factory.CreateClient();
    }

    // 28 overlapping sets with no exact cover (as in ReductionView_SetNumber_TimeLimit_Tests): Partition's brute force on the
    // 30 numbers they become tries far more splits than it can in 50 ms.
    private static readonly string Overlapping = "({1,2,3,4,5,6},{" + string.Join(",", Enumerable.Range(0, 28)
        .Select(mask => "{" + string.Join(",", new[] { 1 }.Concat(Enumerable.Range(0, 5).Where(b => (mask & (1 << b)) != 0).Select(b => b + 2))) + "}")) + "})";

    [Fact]
    public async Task AStoppedSolve_HandsNoAnswerBack() {
        var content = new StringContent(JsonSerializer.Serialize(Overlapping), Encoding.UTF8, "application/json");
        var response = await _client.PostAsync("/ProblemProvider/reductionChainView?path=KarpExactCoverToSubsetSum,SubsetSumToPartitionReduction&solver=PartitionBruteForce",
            content, TestContext.Current.CancellationToken);
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, body);
        var chain = JsonDocument.Parse(body).RootElement;
        Assert.True(chain.GetProperty("timedOut").GetBoolean());
        Assert.Equal(JsonValueKind.Null, chain.GetProperty("answer").ValueKind);
        Assert.Equal(JsonValueKind.Null, chain.GetProperty("ok").ValueKind);
        var hops = chain.GetProperty("hops").EnumerateArray().ToList();
        var solve = hops[1].GetProperty("frames").EnumerateArray().Where(f => f.GetProperty("phase").GetString() == "solve").ToList();
        Assert.StartsWith("Stopped after 0.05 s and ", solve[^1].GetProperty("caption").GetString());
        var handoff = Assert.Single(hops[0].GetProperty("frames").EnumerateArray(), f => f.GetProperty("phase").GetString() == "handoff");
        Assert.Equal("Reject", handoff.GetProperty("event").GetString());
        Assert.Equal("The solver had not finished, so there is no Partition answer to map back to Subset Sum.", handoff.GetProperty("caption").GetString());
        foreach (var hop in hops) {
            var map = Assert.Single(hop.GetProperty("frames").EnumerateArray(), f => f.GetProperty("phase").GetString() == "map");
            Assert.False(map.GetProperty("ok").GetBoolean());
        }
    }
}
