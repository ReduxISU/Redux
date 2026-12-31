using System.Net;
using System.Text;
using System.Text.Json;
using API.Interfaces;
using API.Interfaces.Graphs;
using API.Interfaces.Packing;
using API.Interfaces.Steps;
using API.Problems.NPHard.NPH_MAXIMUMVALUEKNAPSACK;
using API.Problems.NPHard.NPH_MAXIMUMVALUEKNAPSACK.Solvers;
using API.Problems.NPHard.NPH_MAXIMUMVALUEKNAPSACK.Visualizations;
using Xunit;

namespace redux_tests;
#pragma warning disable CS1591

// Maximum-Value Knapsack's Packing picture (#1059): what each state means, the steps of its three solvers, and what the endpoint
// sends, 64-bit numbers included.
public class MaximumValueKnapsackPicture_Tests : IClassFixture<AppFactory> {
    private const string Default = MAXIMUMVALUEKNAPSACK.DefaultInstance;
    private const string Brute = "maximumvalueknapsackbruteforcesolver";
    private const string BranchAndBound = "maximumvalueknapsackbranchandboundsolver";
    private const string Greedy = "maximumvalueknapsackmodifiedgreedysolver";

    private readonly HttpClient _client;

    public MaximumValueKnapsackPicture_Tests(AppFactory factory) {
        _client = factory.CreateClient();
    }

    private static ISolver<MAXIMUMVALUEKNAPSACK, BestSelection> Solver(string name) => name switch {
        Brute => new MaximumValueKnapsackBruteForceSolver(),
        BranchAndBound => new MaximumValueKnapsackBranchAndBoundSolver(),
        Greedy => new MaximumValueKnapsackModifiedGreedySolver(),
        _ => throw new ArgumentException("Unknown solver", nameof(name)),
    };

    private static List<SolverStep<BestSelection>> Steps(string solver, string instance) =>
        Solver(solver).Run(instance, withSteps: true).Steps.Cast<SolverStep<BestSelection>>().ToList();

    private static readonly MaxKnapsackSpec Spec = new([new(10, 60, "(10,60)"), new(20, 100, "(20,100)"), new(30, 120, "(30,120)")], 50);

    private static MaxKnapsackFrame Frame(BestSelection partial, StepEvent ev, bool? ok = null, params string[] focus) =>
        MaxKnapsackFrames.Frame(Spec, partial, ev, focus, "x", ok);

    private static string States(IReadOnlyDictionary<string, StateRef> map) => string.Join(" ", map.Select(p => $"{p.Key}:{p.Value.State}"));

    // ---- What each state means ----

    [Fact]
    public void SetBeingTried_IsHighlighted_AndTheBestSoFarIsKept() {
        var f = Frame(new([0], [1, 2], 220) { Bound = 240 }, StepEvent.Try);
        Assert.Equal("I1:ElementHighlight I2:Committed I3:Committed", States(f.Items));
        Assert.Equal("C1:Covered", States(f.Containers));
        Assert.Equal([0, -1, -1], f.Assign);
        Assert.Equal([-1, 0, 0], f.Best!);
        Assert.Equal((220m, 240m), (f.BestValue!.Value, f.Bound!.Value));
        Assert.Equal(new MaxKnapsackTotal(10, 60), f.Totals.Single());
    }

    [Fact]
    public void NewBest_IsKept_AndItsFocusHighlighted() =>
        Assert.Equal("I1:Committed I2:ElementHighlight", States(Frame(new([0, 1], [0, 1], 160), StepEvent.Accept, null, "I2").Items));

    [Fact]
    public void ItemThatDoesNotFit_IsRejected_AndSoIsAnOverweightSet() {
        Assert.Equal("I1:Committed I2:Committed I3:Rejected", States(Frame(new([0, 1], [0, 1], 160), StepEvent.Reject, null, "I3").Items));
        var over = Frame(new([0, 1, 2], [1, 2], 220), StepEvent.Reject);
        Assert.Equal("I1:ElementHighlight I2:ElementHighlight I3:ElementHighlight", States(over.Items));
        Assert.Equal("C1:Rejected", States(over.Containers));
    }

    [Fact]
    public void Answer_IsGreen_AndTheRestAreLeftOut() {
        var f = Frame(new([1, 2]), StepEvent.Done, ok: true);
        Assert.Equal("I1:Untraveled I2:Solution I3:Solution", States(f.Items));
        Assert.Null(f.Best);
        Assert.Null(f.BestValue);
    }

    [Fact]
    public void StoppedRun_JudgesNothing() {
        var f = MaxKnapsackFrames.StoppedFrame(Spec, "x");
        Assert.Empty(f.Items);
        Assert.Empty(f.Containers);
        Assert.False(f.Ok);
    }

    // ---- The solvers' steps ----

    [Fact]
    public void BruteForce_TriesEverySet_AndKeepsTheBest() {
        var steps = Steps(Brute, Default);
        Assert.Equal(
            ["Try no items: value 0. The best so far starts here.",
             "Try item 1: weight 10, value 60. That beats the best so far, so keep it.",
             "Try item 2: weight 20, value 100. That beats the best so far, so keep it.",
             "Try items 1 and 2: weight 30, value 160. That beats the best so far, so keep it.",
             "Try item 3: weight 30, value 120. No better than the best so far, 160.",
             "Try items 1 and 3: weight 40, value 180. That beats the best so far, so keep it.",
             "Try items 2 and 3: weight 50, value 220. That beats the best so far, so keep it.",
             "Try items 1, 2 and 3: weight 60 is over 50. Skip it.",
             "Checked all 8 sets. Items 2 and 3: weight 50, value 220, the most any set within 50 is worth."],
            steps.Select(s => s.Caption));
        Assert.Equal(StepEvent.Try, steps[4].Event);
        Assert.Equal(StepEvent.Reject, steps[7].Event);
    }

    [Fact]
    public void BranchAndBound_GuessesThenSearches_AndSaysWhyItStops() {
        var steps = Steps(BranchAndBound, Default);
        Assert.Equal("Sort by value per unit of weight: item 1 (6), item 2 (5), item 3 (4).", steps[0].Caption);
        Assert.Equal("A quick first guess: go down that order and take every item that still fits: items 1 and 2, value 160. That's the best so far.", steps[1].Caption);
        Assert.Equal("Start the search with nothing taken: value 0, room left 50. Up to 240 may be reachable from here, so keep going.", steps[2].Caption);
        Assert.Contains(steps, s => s.Event == StepEvent.Accept && s.Caption == "Take item 3 (30, 120): value 220, room left 0. That beats the best so far, so keep it. Every item is decided.");
        var stopped = steps[^2];
        Assert.Equal(StepEvent.Reject, stopped.Event);
        Assert.Equal("Leave out item 2 (20, 100): value 0, room left 50. At most 120 is reachable from here, not more than the best so far, 220, so stop this branch.", stopped.Caption);
        Assert.Equal(120, stopped.Partial.Bound);
        Assert.EndsWith("The best is items 2 and 3, value 220.", steps[^1].Caption);
        // A bound is never below the value the branch already has, nor above what the root could reach.
        Assert.All(steps.Where(s => s.Partial.Bound != null), s => Assert.InRange(s.Partial.Bound!.Value, 0, 240));
    }

    [Fact]
    public void ModifiedGreedy_StopsAtTheFirstMisfit_ThenComparesTheBestSingleItem() {
        var steps = Steps(Greedy, Default);
        Assert.Equal(
            ["Sort by value per unit of weight: item 1 (6), item 2 (5), item 3 (4).",
             "Take item 1 (10, 60): it fits, room left 40. The greedy set is worth 60.",
             "Take item 2 (20, 100): it fits, room left 20. The greedy set is worth 160.",
             "Item 3 (30, 120) doesn't fit in the 20 left. Stop: the greedy set is worth 160.",
             "Compare the most valuable single item, item 3 (30, 120), worth 120, with the greedy set's 160. The greedy set is worth at least as much, so keep it.",
             "The answer is items 1 and 2, value 160. Greedy promises at least half the best value, not the best itself."],
            steps.Select(s => s.Caption));
        Assert.Equal([2], steps[4].Partial.Current);
        Assert.Equal([0, 1], steps[4].Partial.Best!);
    }

    [Fact]
    public void ItemsDecidedBeforeTheSearch_AreNamed() =>
        Assert.Equal("Sort by value per unit of weight: item 4 (1.33), item 6 (under 0.01). Items 1 and 5 weigh nothing, so they are always taken. Item 2 is worth nothing, so it is never taken. Item 3 is heavier than the whole knapsack.",
            Steps(BranchAndBound, "(((0,7),(3,0),(9000,5),(3,4),(0,1),(1000,1)),1003)")[0].Caption);

    [Fact]
    public void LongGreedyRun_KeepsTheRecordersCap() {
        string instance = "((" + string.Join(",", Enumerable.Repeat("(1,1)", 5000)) + "),5000)";
        var steps = Steps(Greedy, instance);
        Assert.InRange(steps.Count, 100, 160);
        Assert.Equal(5000, steps[^1].Partial.Current.Length);
    }

    // ---- What the endpoint sends ----

    public static TheoryData<string, string> Runs {
        get {
            var data = new TheoryData<string, string>();
            foreach (var solver in new[] { Brute, BranchAndBound, Greedy })
                foreach (var instance in new[] {
                    Default, "((),0)", "((),7)", "(((1,9)),0)", "(((0,7),(0,0),(1,5)),0)", "(((1,0),(0,0)),1)", "(((2,3),(2,3)),2)",
                    "(((2,3),(3,4),(3,4)),6)", "(((1,2),(10,10)),10)", "(((5,5)),3)",
                    "(((9223372036854775807,1),(9223372036854775807,2)),9223372036854775807)",
                    "(((9223372036854775806,4611686018427387903),(9223372036854775807,4611686018427387904)),9223372036854775807)",
                    "(((3,7),(4,9),(2,3),(6,11),(5,9),(1,1),(7,15),(8,16)),20)" })
                    data.Add(solver, instance);
            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Runs))]
    public async Task Frames_FollowTheRun_AndEndOnTheAnswer(string solver, string instance) {
        var problem = new MAXIMUMVALUEKNAPSACK(instance);
        string answer = Solver(solver).solve(problem);
        var content = new StringContent(JsonSerializer.Serialize(instance), Encoding.UTF8, "application/json");
        var response = await _client.PostAsync($"/ProblemProvider/visualize?visualization=maximumvalueknapsackvisualization&format=frames&solver={solver}", content, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var root = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement;
        Assert.Equal("Packing", root.GetProperty("type").GetString());
        var payload = root.GetProperty("payload");
        Assert.Equal("maxValueKnapsack", payload.GetProperty("rule").GetString());
        Assert.Equal(problem.items.Select(i => (i.Index, (decimal)i.Weight, (decimal)i.Value)),
            payload.GetProperty("items").EnumerateArray().Select(i => (i.GetProperty("index").GetInt32(), i.GetProperty("size").GetDecimal(), i.GetProperty("value").GetDecimal())));
        var knapsack = Assert.Single(payload.GetProperty("containers").EnumerateArray());
        Assert.Equal(problem.capacity, knapsack.GetProperty("limit").GetDecimal());
        Assert.False(knapsack.TryGetProperty("atLeast", out _));

        var frames = root.GetProperty("frames").EnumerateArray().ToList();
        Assert.Equal(Steps(solver, instance).Select(s => s.Caption), frames.Select(f => f.GetProperty("caption").GetString()));
        decimal best = 0;
        foreach (var f in frames.SkipLast(1)) {
            if (!f.TryGetProperty("bestValue", out var value)) continue;
            // The best only grows, and is what the items of the best set are worth and fits.
            Assert.True(value.GetDecimal() >= best);
            best = value.GetDecimal();
            var kept = Chosen(f.GetProperty("best"));
            Assert.True(problem.IsFeasible(kept));
            Assert.Equal(best, problem.Value(kept));
        }
        var done = frames[^1];
        Assert.Equal("Done", done.GetProperty("event").GetString());
        Assert.True(done.GetProperty("ok").GetBoolean());
        Assert.False(done.TryGetProperty("best", out _));
        Assert.Equal(answer, problem.FormatCertificate(Chosen(done.GetProperty("assign"))));
        Assert.Equal(problem.Value(Chosen(done.GetProperty("assign"))), done.GetProperty("totals")[0].GetProperty("value").GetDecimal());

        static List<int> Chosen(JsonElement assign) => assign.EnumerateArray().Select((a, i) => (In: a.GetInt32() == 0, Index: i + 1)).Where(p => p.In).Select(p => p.Index).ToList();
    }

    // ---- The list format, and what Redux_GUI, which cannot draw this picture, is told ----

    [Theory]
    [InlineData("({2,3},220)", 2)]
    [InlineData("({2,3},221)", 0)]
    [InlineData("nonsense", 0)]
    public void SolvedSet_MarksOnlyAnAnswerThatHolds(string answer, int marked) {
        var set = (API.Interfaces.JSON_Objects.API_SET)new MaximumValueKnapsackVisualization().SolvedVisualization(new MAXIMUMVALUEKNAPSACK(), answer);
        Assert.Equal(3, set.data.list!.Count);
        Assert.Equal(marked, set.data.list.Count(i => i.list!.All(n => n.color == "Solution")));
    }

    [Theory]
    [InlineData("", "DummyVisualization")]
    [InlineData("&includePictures=true", "MaximumValueKnapsackVisualization")]
    public async Task Info_OffersThePictureOnlyToAClientThatAsks(string query, string sourceFile) {
        var body = await _client.GetStringAsync($"/ProblemProvider/info?interface=maximumvalueknapsack{query}", TestContext.Current.CancellationToken);
        Assert.Contains(sourceFile, JsonDocument.Parse(body).RootElement.GetProperty("defaultVisualization").GetProperty("sourceFile").GetString());
    }
}
