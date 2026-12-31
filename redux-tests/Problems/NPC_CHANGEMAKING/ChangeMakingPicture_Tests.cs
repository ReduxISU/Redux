using System.Net;
using System.Text;
using System.Text.Json;
using API.Interfaces;
using API.Interfaces.Graphs;
using API.Interfaces.Packing;
using API.Interfaces.Steps;
using API.Problems.NPComplete.NPC_CHANGEMAKING;
using API.Problems.NPComplete.NPC_CHANGEMAKING.Solvers;
using Xunit;

namespace redux_tests;
#pragma warning disable CS1591

// Change-Making's Packing picture: what each state means, the steps of its two solvers, and what the endpoint sends.
public class ChangeMakingPicture_Tests : IClassFixture<AppFactory> {
    private const string Default = "({1,7,10,25},39,3)";

    private readonly HttpClient _client;

    public ChangeMakingPicture_Tests(AppFactory factory) {
        _client = factory.CreateClient();
    }

    private static ISolver<CHANGEMAKING, Change> Solver(string name) => name switch {
        "changemakingdp" => new ChangeMakingDP(),
        "changemakingmemo" => new ChangeMakingMemo(),
        _ => throw new ArgumentException("Unknown solver", nameof(name)),
    };

    private static List<SolverStep<Change>> Steps(string solver, string instance) =>
        Solver(solver).Run(instance, withSteps: true).Steps.Cast<SolverStep<Change>>().ToList();

    private static PackingFrame Frame(int[] counts, StepEvent ev, bool? ok = null, int mostCoins = 3, params string[] focus) =>
        ChangeFrames.Frame(new ChangeSpec([1, 7, 10, 25], 39, mostCoins), new Change(counts), ev, focus, "x", ok, incremental: true);

    private static string States(IReadOnlyDictionary<string, StateRef> map) => string.Join(" ", map.Select(p => $"{p.Key}:{p.Value.State}"));

    // ---- What each state means ----

    [Fact]
    public void Answer_IsGreen_UnusedCoinsAreLeftOut_AndBothLinesAreMet() {
        var f = Frame([0, 2, 0, 1], StepEvent.Done, ok: true);
        Assert.Equal("I1:Untraveled I2:Solution I3:Untraveled I4:Solution", States(f.Items));
        Assert.Equal("C1:Covered C2:Covered", States(f.Containers));
        Assert.Equal([39, 3], f.Totals.Select(t => t.Size));
        Assert.Equal([0, 2, 0, 1], f.Counts!);
        Assert.Equal([-1, 0, -1, 0], f.Assign);
    }

    [Fact]
    public void UnfinishedChange_IsKeptSoFar_AndItsAmountIsNotJudged() {
        var f = Frame([0, 1, 0, 1], StepEvent.Accept, null, 3, "I4");
        Assert.Equal("I2:Committed I4:ElementHighlight", States(f.Items));
        Assert.Equal("C2:Covered", States(f.Containers));
    }

    [Fact]
    public void TooManyCoins_AreRejected() =>
        Assert.Equal("C1:Covered C2:Rejected", States(Frame([0, 2, 0, 1], StepEvent.Accept, mostCoins: 2).Containers));

    [Fact]
    public void Table_MarksCannotBeMade_AndTheTargetOnANo() {
        var spec = new ChangeSpec([4, 6], 5, 10);
        var partial = new Change([0, 0]) { Best = [0, Change.CannotBeMade, null, null, 1, Change.CannotBeMade] };
        var table = ChangeFrames.Frame(spec, partial, StepEvent.Done, [], "x", ok: false).Table!;
        Assert.Equal([0, "inf", null, null, 1, "inf"], table.Best);
        Assert.Equal(5, table.Bad);
        Assert.Null(ChangeFrames.Frame(spec, partial, StepEvent.Try, [], "x").Table!.Bad);
        // A run stopped by its time limit worked nothing out, so nothing is judged.
        Assert.Null(ChangeFrames.StoppedFrame(spec, "x").Table!.Bad);
    }

    // ---- The solvers' steps ----

    [Fact]
    public void DP_FillsEveryAmountInOrder_ThenFollowsTheTableBack() {
        var steps = Steps("changemakingdp", Default);
        // Amount 0, 39 amounts, the check against K, three coins, and the Done.
        Assert.Equal(45, steps.Count);
        Assert.Equal(Enumerable.Range(0, 40), steps.Take(40).Select(s => s.Partial.Current!.Value));
        var x = steps[39];
        Assert.Equal("Amount 39: 38 + 1 → 6 coins, 32 + 7 → 3 coins, 29 + 10 → 6 coins, 14 + 25 → 3 coins. Fewest: 3 coins, ending with a 7.", x.Caption);
        Assert.Equal([38, 32, 29, 14], x.Partial.Reads);
        Assert.Equal(32, x.Partial.Pick);
        Assert.Equal(["I2"], x.Focus);
        Assert.Equal(
            ["39 takes 3 coins, within K = 3. Follow the table back from 39 to find them.",
             "At 39 the table's last coin is a 7: put it in. 32 left, which takes 2 coins.",
             "At 32 the table's last coin is a 7: put it in. 25 left, which takes 1 coin.",
             "At 25 the table's last coin is a 25: put it in. Nothing is left.",
             "39 = 25 + 7 + 7: 3 coins, within K = 3."],
            steps.Skip(40).Select(s => s.Caption));
        Assert.Equal([39, 32, 25, 0], steps[^1].Partial.Path);
    }

    [Fact]
    public void Memo_WorksOutOnlyTheAmountsItReaches() {
        var last = Steps("changemakingmemo", "({4,6},10,2)")[^1].Partial;
        Assert.Equal([0, 2, 4, 6, 10], Enumerable.Range(0, 11).Where(v => last.Best[v] != null));
        Assert.Equal(Change.CannotBeMade, last.Best[2]);
        Assert.All(Steps("changemakingdp", "({4,6},10,2)")[^1].Partial.Best, b => Assert.NotNull(b));
    }

    [Theory]
    [InlineData("({1,7,10,25},39,2)", "Making 39 takes at least 3 coins, more than K = 2.")]
    [InlineData("({4,6},23,10)", "23 can't be made from these coins.")]
    public void NoAnswer_SaysWhy(string instance, string caption) {
        foreach (var solver in new[] { "changemakingdp", "changemakingmemo" }) {
            var done = Steps(solver, instance)[^1];
            Assert.Equal(caption, done.Caption);
            Assert.False(done.Ok);
            Assert.All(done.Partial.Counts, c => Assert.Equal(0, c));
        }
    }

    [Theory]
    [InlineData("changemakingdp", "({1,7,10,25},100000,9000)", "100,000 = 4,000 × 25: 4,000 coins, within K = 9,000.")]
    [InlineData("changemakingmemo", "({10000000,3000000},999000000,9000)", "999,000,000 = 99 × 10,000,000 + 3 × 3,000,000: 102 coins, within K = 9,000.")]
    public void LargeTarget_HasNoTable_AndPutsEqualCoinsInTogether(string solver, string instance, string caption) {
        var steps = Steps(solver, instance);
        Assert.InRange(steps.Count, 3, 6);
        Assert.Equal(caption, steps[^1].Caption);
        Assert.All(steps, s => Assert.Empty(s.Partial.Best));
    }

    [Fact]
    public void Table_IsDrawnUpToItsLimit() {
        Assert.Equal(101, ChangeFrames.Payload(new ChangeSpec([1], ChangeFrames.LongestTable, 5)).Table!.Amounts);
        Assert.Null(ChangeFrames.Payload(new ChangeSpec([1], ChangeFrames.LongestTable + 1, 5)).Table);
    }

    // ---- What the endpoint sends ----

    public static TheoryData<string, string> Runs {
        get {
            var data = new TheoryData<string, string>();
            foreach (var solver in new[] { "changemakingdp", "changemakingmemo" })
                foreach (var instance in new[] {
                    Default, "({1,7,10,25},39,2)", "({10,25},65,5)", "({4,6},23,10)", "({5},5,1)", "({5,5,3},8,2)", "({9},4,1)",
                    "({1},100,100)", "({1},101,101)", "({25,10,7,1},100,4)", "({3,5},100000,30000)" })
                    data.Add(solver, instance);
            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Runs))]
    public async Task Frames_FollowTheRun_AndEndOnTheAnswer(string solver, string instance) {
        var problem = new CHANGEMAKING(instance);
        string answer = Solver(solver).solve(problem);
        bool ok = problem.defaultVerifier.verify(problem, answer);
        Assert.Equal(ok, answer != "{}");
        var content = new StringContent(JsonSerializer.Serialize(instance), Encoding.UTF8, "application/json");
        var response = await _client.PostAsync($"/ProblemProvider/visualize?visualization=changemakingvisualization&format=frames&solver={solver}", content, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var root = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement;
        Assert.Equal("Packing", root.GetProperty("type").GetString());
        var payload = root.GetProperty("payload");
        Assert.Equal("changeMaking", payload.GetProperty("rule").GetString());
        var coins = payload.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("size").GetInt32()).ToList();
        Assert.Equal(problem.C.Distinct(), coins);
        bool table = problem.X <= ChangeFrames.LongestTable;
        Assert.Equal(table, payload.TryGetProperty("table", out _));

        var frames = root.GetProperty("frames").EnumerateArray().ToList();
        Assert.Equal(Steps(solver, instance).Select(s => s.Caption), frames.Select(f => f.GetProperty("caption").GetString()));
        Assert.All(frames, f => Assert.Equal(table, f.TryGetProperty("table", out _)));

        var done = frames[^1];
        Assert.Equal("Done", done.GetProperty("event").GetString());
        Assert.Equal(ok, done.GetProperty("ok").GetBoolean());
        var counts = done.GetProperty("counts").EnumerateArray().Select(c => c.GetInt32()).ToList();
        Assert.Equal(ok ? problem.X : 0, coins.Zip(counts, (c, n) => c * n).Sum());
        // The change drawn is the solver's own certificate.
        var pairs = coins.Zip(counts).Where(p => p.Second > 0).Select(p => $"({p.First},{p.Second})").Order(StringComparer.Ordinal);
        Assert.Equal(answer.Trim('{', '}').Split("),(", StringSplitOptions.RemoveEmptyEntries).Select(p => $"({p.Trim('(', ')')})").Order(StringComparer.Ordinal), pairs);
        if (table) Assert.Equal(!ok, done.GetProperty("table").TryGetProperty("bad", out _));
    }

    // ---- What Redux_GUI, which cannot draw this picture, is told ----

    [Theory]
    [InlineData("", "DummyVisualization")]
    [InlineData("&includePictures=true", "ChangeMakingVisualization")]
    public async Task Info_OffersThePictureOnlyToAClientThatAsks(string query, string sourceFile) {
        var body = await _client.GetStringAsync($"/ProblemProvider/info?interface=changemaking{query}", TestContext.Current.CancellationToken);
        Assert.Contains(sourceFile, JsonDocument.Parse(body).RootElement.GetProperty("defaultVisualization").GetProperty("sourceFile").GetString());
    }
}
