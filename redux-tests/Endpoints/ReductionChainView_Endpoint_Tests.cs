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

    // ---- Choosing each problem's picture (visualizations=, one entry per problem; empty keeps the default) ----

    private const string SetCoverNested = "SetCoverNestedSetVisualization", SetCoverSearch = "SetCoverSearchTreeVisualization",
        SubsetSumFormula = "SubsetSumFormulaVisualization";

    private async Task<JsonElement> ChainWith(string path, string visualizations, string instance) {
        var (status, body) = await PostChain($"path={path}&visualizations={visualizations}", instance);
        Assert.True(status == HttpStatusCode.OK, body);
        return JsonDocument.Parse(body).RootElement;
    }

    // Every name and string a picture payload holds (its piece ids among them), to check which ids a picture draws.
    private static HashSet<string> Strings(JsonElement e, HashSet<string>? acc = null) {
        acc ??= new HashSet<string>(StringComparer.Ordinal);
        switch (e.ValueKind) {
            case JsonValueKind.Object:
                foreach (var p in e.EnumerateObject()) { acc.Add(p.Name); Strings(p.Value, acc); }
                break;
            case JsonValueKind.Array:
                foreach (var v in e.EnumerateArray()) Strings(v, acc);
                break;
            case JsonValueKind.String:
                acc.Add(e.GetString()!);
                break;
        }
        return acc;
    }

    private static List<string> Visualizations(JsonElement chain) =>
        chain.GetProperty("visualizations").EnumerateArray().Select(e => e.GetString()!).ToList();

    private static string SolverNameOf(string visualization) =>
        ((IVisualization)Activator.CreateInstance(ProblemProvider.Visualizers[visualization.ToLower()])!).solver.solverName;

    [Fact]
    public async Task LastProblemsNestedSetPicture_KeepsThePhasesTheGadgetsAndTheAnswer() {
        string instance = DefaultInstance(CliqueToVc);
        var plain = await Chain($"{CliqueToVc},{VcToSetCover}", instance);
        var chain = await ChainWith($"{CliqueToVc},{VcToSetCover}", $",,{SetCoverNested}", instance);
        await CheckChain(chain, [CliqueToVc, VcToSetCover], instance);
        Assert.Equal(["CliqueDefaultVisualization", "VertexCoverDefaultVisualization", SetCoverNested], Visualizations(chain));
        var hops = chain.GetProperty("hops").EnumerateArray().ToList();
        var plainHops = plain.GetProperty("hops").EnumerateArray().ToList();
        var target = hops[1].GetProperty("target");
        Assert.Equal(SetCoverNested, target.GetProperty("visualization").GetString());
        Assert.Equal("NestedSet", target.GetProperty("picture").GetProperty("type").GetString());
        Assert.Equal(Phases(plainHops[1]), Phases(hops[1]));
        Assert.Equal(Phase(plainHops[1], "build").Count, Phase(hops[1], "build").Count);
        Assert.Equal(Phase(plainHops[1], "map").Count, Phase(hops[1], "map").Count);
        // The build and map steps name instance pieces, so the nested-set picture has every gadget's target ids.
        var pictureIds = Strings(target.GetProperty("picture"));
        var gadgetTargets = hops[1].GetProperty("gadgets").EnumerateArray()
            .SelectMany(g => g.GetProperty("targetIds").EnumerateArray().Select(i => i.GetString()!)).ToList();
        Assert.NotEmpty(gadgetTargets);
        Assert.All(gadgetTargets, id => Assert.Contains(id, pictureIds));
        Assert.True(chain.GetProperty("ok").GetBoolean());
        Assert.Equal(plain.GetProperty("answer").GetString(), chain.GetProperty("answer").GetString());
        // The first hop is drawn with the defaults, as without the parameter.
        Assert.Equal(plainHops[0].GetRawText(), hops[0].GetRawText());
    }

    [Fact]
    public async Task LastProblemsSearchTreePicture_RunsThatPicturesSolver() {
        string instance = DefaultInstance(CliqueToVc);
        var chain = await ChainWith($"{CliqueToVc},{VcToSetCover}", $",,{SetCoverSearch}", instance);
        await CheckChain(chain, [CliqueToVc, VcToSetCover], instance);
        var last = chain.GetProperty("hops").EnumerateArray().Last();
        Assert.Equal("SearchTree", last.GetProperty("target").GetProperty("picture").GetProperty("type").GetString());
        Assert.Equal(SolverNameOf(SetCoverSearch), chain.GetProperty("solver").GetString());
        Assert.Equal(SolverNameOf(SetCoverSearch), last.GetProperty("solver").GetString());
        Assert.NotEmpty(Phase(last, "solve"));
        Assert.True(chain.GetProperty("ok").GetBoolean());
    }

    // Subset Sum is the middle problem of Exact Cover -> Subset Sum -> Partition and has two pictures that draw answers (the
    // default Packing and the Formula): the Formula is then hop 1's target and hop 2's source, and every id each side names
    // (focus, gadgets, the handoff) is in that one picture.
    [Fact]
    public async Task AMiddleProblemsPicture_IsUsedInBothItsHops() {
        var chain = await ChainWith($"{EcToSs},{SsToPartition}", $",{SubsetSumFormula},", SmallExactCover);
        await CheckChain(chain, [EcToSs, SsToPartition], SmallExactCover);
        Assert.Equal(["ExactCoverDefaultVisualization", SubsetSumFormula, "PartitionDefaultVisualization"], Visualizations(chain));
        var hops = chain.GetProperty("hops").EnumerateArray().ToList();
        Assert.Equal(SubsetSumFormula, hops[0].GetProperty("target").GetProperty("visualization").GetString());
        Assert.Equal(SubsetSumFormula, hops[1].GetProperty("source").GetProperty("visualization").GetString());
        Assert.Equal(hops[0].GetProperty("target").GetProperty("picture").GetRawText(), hops[1].GetProperty("source").GetProperty("picture").GetRawText());
        Assert.Equal("Formula", hops[0].GetProperty("target").GetProperty("picture").GetProperty("type").GetString());

        var pictureIds = Strings(hops[0].GetProperty("target").GetProperty("picture"));
        var hop1Target = hops[0].GetProperty("frames").EnumerateArray().SelectMany(f => f.GetProperty("targetFocus").EnumerateArray()).Select(i => i.GetString()!)
            .Concat(hops[0].GetProperty("gadgets").EnumerateArray().SelectMany(g => g.GetProperty("targetIds").EnumerateArray()).Select(i => i.GetString()!)).ToList();
        var hop2Source = hops[1].GetProperty("frames").EnumerateArray().SelectMany(f => f.GetProperty("sourceFocus").EnumerateArray()).Select(i => i.GetString()!)
            .Concat(hops[1].GetProperty("gadgets").EnumerateArray().SelectMany(g => g.GetProperty("sourceIds").EnumerateArray()).Select(i => i.GetString()!)).ToList();
        Assert.NotEmpty(hop1Target);
        Assert.NotEmpty(hop2Source);
        Assert.All(hop1Target, id => Assert.Contains(id, pictureIds));
        Assert.All(hop2Source, id => Assert.Contains(id, pictureIds));
        // The handed answer is drawn on the Formula: an Accept whose pane names only the picture's pieces.
        var handoff = Assert.Single(Phase(hops[0], "handoff"));
        Assert.Equal("Accept", handoff.GetProperty("event").GetString());
        var pane = handoff.GetProperty("target");
        Assert.NotEmpty(pane.GetProperty("nodes").EnumerateObject());
        Assert.All(pane.EnumerateObject().Where(p => p.Value.ValueKind == JsonValueKind.Object).SelectMany(p => p.Value.EnumerateObject()),
            piece => Assert.Contains(piece.Name, pictureIds));
        Assert.True(chain.GetProperty("ok").GetBoolean());
    }

    [Fact]
    public async Task NoParameter_HasNoVisualizationsField_AndAllEmptyEntriesDrawTheDefaults() {
        string instance = DefaultInstance(CliqueToVc);
        var (status, plain) = await PostChain($"path={CliqueToVc},{VcToSetCover}", instance);
        Assert.True(status == HttpStatusCode.OK, plain);
        Assert.False(JsonDocument.Parse(plain).RootElement.TryGetProperty("visualizations", out _));
        var (status2, allEmpty) = await PostChain($"path={CliqueToVc},{VcToSetCover}&visualizations=,,", instance);
        Assert.True(status2 == HttpStatusCode.OK, allEmpty);
        var withField = System.Text.Json.Nodes.JsonNode.Parse(allEmpty)!.AsObject();
        Assert.Equal(["CliqueDefaultVisualization", "VertexCoverDefaultVisualization", "SetCoverDefaultVisualization"],
            withField["visualizations"]!.AsArray().Select(n => n!.GetValue<string>()).ToList());
        // The defaults named again give the same body as all entries empty.
        var (status3, named) = await PostChain($"path={CliqueToVc},{VcToSetCover}&visualizations=CliqueDefaultVisualization,VertexCoverDefaultVisualization,SetCoverDefaultVisualization", instance);
        Assert.True(status3 == HttpStatusCode.OK, named);
        Assert.Equal(allEmpty, named);
        withField.Remove("visualizations");
        Assert.Equal(System.Text.Json.Nodes.JsonNode.Parse(plain)!.ToJsonString(), withField.ToJsonString());
    }

    [Fact]
    public async Task TheWrongNumberOfVisualizations_IsAVisualizationCount() {
        var error = await BadRequest($"path={CliqueToVc},{VcToSetCover}&visualizations=,", DefaultInstance(CliqueToVc), "visualization_count");
        Assert.Equal(3, error.GetProperty("expected").GetInt32());
        Assert.Equal(2, error.GetProperty("received").GetInt32());
        await BadRequest($"path={CliqueToVc},{VcToSetCover}&visualizations=,,,", DefaultInstance(CliqueToVc), "visualization_count");
    }

    [Fact]
    public async Task AnUnknownOrForeignPicture_NamesTheProblemsPosition() {
        var unknown = await BadRequest($"path={CliqueToVc},{VcToSetCover}&visualizations=,,NoSuchVisualization", DefaultInstance(CliqueToVc), "unknown_visualization");
        Assert.Equal(3, unknown.GetProperty("position").GetInt32());
        Assert.Equal("Set Cover", unknown.GetProperty("problem").GetString());
        var foreign = await BadRequest($"path={CliqueToVc},{VcToSetCover}&visualizations=,{SetCoverNested},", DefaultInstance(CliqueToVc), "visualization_mismatch");
        Assert.Equal(2, foreign.GetProperty("position").GetInt32());
        Assert.Equal("Vertex Cover", foreign.GetProperty("problem").GetString());
    }

    [Theory]
    [InlineData("CliqueSearchTreeVisualization,,", 1, "Clique")]
    [InlineData(",VertexCoverSearchTreeVisualization,", 2, "Vertex Cover")]
    public async Task ASearchTreeBeforeTheLastProblem_IsRefused(string visualizations, int position, string problem) {
        var error = await BadRequest($"path={CliqueToVc},{VcToSetCover}&visualizations={visualizations}", DefaultInstance(CliqueToVc), "search_picture_not_last");
        Assert.Equal(position, error.GetProperty("position").GetInt32());
        Assert.Equal(problem, error.GetProperty("problem").GetString());
        Assert.Contains("only be the last problem's picture", error.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task ASolverTheLastPictureCannotDraw_IsASolverMismatch() {
        // The search tree draws only a solver whose steps carry its tree; brute force records none.
        var error = await BadRequest($"path={CliqueToVc},{VcToSetCover}&visualizations=,,{SetCoverSearch}&solver=SetCoverBruteForce",
            DefaultInstance(CliqueToVc), "solver_mismatch");
        Assert.Equal("Set Cover", error.GetProperty("problem").GetString());
    }

    // reductionChainPictures lists, for each problem, the pictures the chain can draw it with; every allowed combination of
    // them draws, and the ones it marks not allowed are refused.
    [Fact]
    public async Task ChainPictures_ListsWhatEachProblemMayHave() {
        var response = await _client.GetAsync($"/ProblemProvider/reductionChainPictures?path={CliqueToVc},{VcToSetCover}", TestContext.Current.CancellationToken);
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, body);
        var problems = JsonDocument.Parse(body).RootElement.GetProperty("problems").EnumerateArray().ToList();
        Assert.Equal(["Clique", "Vertex Cover", "Set Cover"], problems.Select(p => p.GetProperty("problem").GetString()!).ToList());
        Assert.Equal([1, 2, 3], problems.Select(p => p.GetProperty("position").GetInt32()).ToList());
        foreach (var p in problems) {
            var pictures = p.GetProperty("pictures").EnumerateArray().ToList();
            Assert.Equal(p.GetProperty("default").GetString(), pictures[0].GetProperty("visualization").GetString());
            bool lastProblem = p.GetProperty("position").GetInt32() == problems.Count;
            foreach (var pic in pictures) {
                bool drawsAnswers = pic.GetProperty("drawsAnswers").GetBoolean();
                Assert.Equal(pic.GetProperty("pictureType").GetString() != "SearchTree", drawsAnswers);
                Assert.Equal(lastProblem || drawsAnswers, pic.GetProperty("allowed").GetBoolean());
            }
        }
        var setCover = problems[2].GetProperty("pictures").EnumerateArray().Select(p => p.GetProperty("visualization").GetString()!).ToList();
        Assert.Equal(["SetCoverDefaultVisualization", SetCoverNested, SetCoverSearch], setCover);

        // Every picture marked allowed draws in its place; every one not allowed is refused there.
        string instance = DefaultInstance(CliqueToVc);
        for (int p = 0; p < problems.Count; p++) {
            foreach (var pic in problems[p].GetProperty("pictures").EnumerateArray()) {
                var entries = new string[problems.Count];
                entries[p] = pic.GetProperty("visualization").GetString()!;
                var (status, chain) = await PostChain($"path={CliqueToVc},{VcToSetCover}&visualizations={string.Join(",", entries)}", instance);
                Assert.True((status == HttpStatusCode.OK) == pic.GetProperty("allowed").GetBoolean(), $"{entries[p]}: {chain}");
            }
        }
    }

    [Fact]
    public async Task ChainPictures_RefusesWhatTheChainViewRefuses() {
        var response = await _client.GetAsync($"/ProblemProvider/reductionChainPictures?path={EcToSs},{CliqueToVc}", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Equal("chain_mismatch", JsonDocument.Parse(body).RootElement.GetProperty("error").GetString());
        var byProblems = await _client.GetAsync("/ProblemProvider/reductionChainPictures?from=EXACTCOVER&to=PARTITION", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, byProblems.StatusCode);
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
