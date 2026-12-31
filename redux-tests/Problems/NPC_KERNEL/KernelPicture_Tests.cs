using System.Net;
using System.Text;
using System.Text.Json;
using API.Interfaces;
using API.Interfaces.Graphs;
using API.Interfaces.Steps;
using API.Problems.NPComplete.NPC_KERNEL;
using API.Problems.NPComplete.NPC_KERNEL.Solvers;
using API.Problems.NPComplete.NPC_KERNEL.Visualizations;
using Xunit;

namespace redux_tests;
#pragma warning disable CS1591

// Kernel's Layered Graph picture: what each state means, the steps of its three solvers, and what the endpoint sends.
public class KernelPicture_Tests : IClassFixture<AppFactory> {
    private const string Cycle4 = "({0,1,2,3},{(0,1),(1,2),(2,3),(3,0)})";
    private const string Cycle3 = "({0,1,2},{(0,1),(1,2),(2,0)})";

    private readonly HttpClient _client;

    public KernelPicture_Tests(AppFactory factory) {
        _client = factory.CreateClient();
    }

    private static ISolver<KERNEL, NodeSet> Solver(string name) => name switch {
        "kernelbruteforce" => new KernelBruteForce(),
        "kernelbacktracking" => new KernelBacktracking(),
        "kerneldpll" => new KernelDPLL(),
        _ => throw new ArgumentException("Unknown solver", nameof(name)),
    };

    private static List<SolverStep<NodeSet>> Steps(string solver, string instance) =>
        Solver(solver).Run(instance, withSteps: true).Steps.Cast<SolverStep<NodeSet>>().ToList();

    private static LayeredFrame Frame(string instance, string[] chosen, StepEvent ev, bool? ok = null, bool incremental = false, params string[] focus) =>
        LayeredFrames.Frame(KernelVisualization.Spec(new KERNEL(instance)), new NodeSet(chosen), ev, focus, "x", ok, incremental);

    private static string States(IReadOnlyDictionary<string, StateRef> map) => string.Join(" ", map.Select(p => $"{p.Key}:{p.Value.State}"));

    // ---- What each state means ----

    [Fact]
    public void Kernel_IsGreen_AndEveryOtherVertexIsCoveredByItsArrowIntoTheSet() {
        var f = Frame(Cycle4, ["0", "2"], StepEvent.Done, ok: true);
        Assert.Equal("0:Solution 1:Covered 2:Solution 3:Covered", States(f.Nodes));
        Assert.Equal("1>2:Covered 3>0:Covered", States(f.Edges));
    }

    [Fact]
    public void ArrowInsideTheSet_IsRejected() {
        var f = Frame(Cycle4, ["0", "1"], StepEvent.Reject, null, false, "0", "1");
        Assert.Equal("0>1:Rejected 3>0:Covered", States(f.Edges));
        Assert.Equal("0:ElementHighlight 1:ElementHighlight 2:Rejected 3:Covered", States(f.Nodes));
    }

    [Fact]
    public void ArrowOutOfTheSet_DoesNotCover() {
        // 0 is chosen and points to 1: that says nothing for 1, which needs an arrow of its own into the set.
        var f = Frame("({0,1},{(0,1)})", ["0"], StepEvent.Reject);
        Assert.Equal(PictureState.Rejected, f.Nodes["1"].State);
        Assert.Empty(f.Edges);
    }

    [Fact]
    public void SelfLoopOnAChosenVertex_IsRejected() =>
        Assert.Equal("0>0:Rejected", States(Frame("({0},{(0,0)})", ["0"], StepEvent.Reject).Edges));

    [Theory]
    [InlineData(nameof(StepEvent.Accept))]
    [InlineData(nameof(StepEvent.Try))]
    [InlineData(nameof(StepEvent.Backtrack))]
    [InlineData(nameof(StepEvent.Reject))]
    public void WhileASolverBuildsTheSet_AVertexWithNoArrowInYet_IsNotJudged(string ev) {
        var f = Frame(Cycle4, ["0"], Enum.Parse<StepEvent>(ev), incremental: true);
        Assert.Equal("0:Committed 3:Covered", States(f.Nodes));
    }

    [Fact]
    public void NoKernel_JudgesNothing() {
        var f = Frame(Cycle3, [], StepEvent.Done, ok: false);
        Assert.Empty(f.Nodes);
        Assert.Empty(f.Edges);
    }

    // ---- The solvers' steps ----

    [Fact]
    public void BruteForce_SaysWhyEachSetFails() => Assert.Equal(
        ["Try {}: 0 is outside the set and has no arrow into it.",
         "Try {0}: 1 is outside the set and has no arrow into it.",
         "Try {1}: 2 is outside the set and has no arrow into it.",
         "Try {0,1}: the arrow 0 → 1 joins two chosen vertices.",
         "Try {2}: 0 is outside the set and has no arrow into it.",
         "Try {0,2}. No arrow joins two chosen vertices, and every other vertex has an arrow into the set.",
         "{0,2} is a kernel. Found after 6 tries."],
        Steps("kernelbruteforce", Cycle4).Select(s => s.Caption));

    [Fact]
    public void Backtracking_PutsInLeavesOutAndSaysWhatAChoiceBreaks() => Assert.Equal(
        ["Accept Put 0 in the set.",
         "Reject Try putting 1 in: the arrow 0 → 1 joins two chosen vertices.",
         "Try Leave 1 out.",
         "Accept Put 2 in the set.",
         "Reject Try putting 3 in: the arrow 2 → 3 joins two chosen vertices.",
         "Try Leave 3 out.",
         "Done {0,2} is a kernel: no arrow joins two of its vertices, and every other vertex has an arrow into it."],
        Steps("kernelbacktracking", Cycle4).Select(s => $"{s.Event} {s.Caption}"));

    [Fact]
    public void Dpll_SaysWhatIsForcedAndWhatIsChosen() {
        // 2 points nowhere, so it is in; that forces 1 out, and then 0 can only be in.
        Assert.Equal(
            ["2 has no arrow to another vertex, so it must be in the set.",
             "An arrow joins 1 and 2, which is in the set, so 1 must stay out.",
             "No vertex 0 points to can be in the set, so 0 must be.",
             "{0,2} is a kernel: no arrow joins two of its vertices, and every other vertex has an arrow into it."],
            Steps("kerneldpll", "({0,1,2},{(0,1),(1,2)})").Select(s => s.Caption));
        Assert.StartsWith("Nothing is forced. Choose to ", Steps("kerneldpll", Cycle4)[0].Caption);
        var none = Steps("kerneldpll", Cycle3);
        Assert.Contains(none, s => s.Event == StepEvent.Reject && s.Caption.StartsWith("Dead end: "));
        Assert.Contains(none, s => s.Event == StepEvent.Backtrack);
    }

    public static TheoryData<string, string> Runs {
        get {
            var data = new TheoryData<string, string>();
            foreach (var solver in new[] { "kernelbruteforce", "kernelbacktracking", "kerneldpll" })
                foreach (var instance in new[] {
                    Cycle4, Cycle3, "({},{})", "({7},{})", "({0},{(0,0)})", "({0,1},{(0,0),(0,1)})", "({0,1},{(0,1),(0,1)})",
                    "({0,1,2,9},{(0,1),(1,2),(2,0)})", "({0,1,2,9},{(0,1),(1,2),(2,0),(0,9),(1,9),(2,9)})",
                    "({0,1,2,3,4,5},{(0,1),(1,2),(2,0),(2,3),(3,4),(4,5),(5,3),(1,4)})" })
                    data.Add(solver, instance);
            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Runs))]
    public async Task Frames_FollowTheRun_AndEndOnTheAnswer(string solver, string instance) {
        string answer = Solver(solver).solve(instance);
        bool ok = new KERNEL().defaultVerifier.verify(new KERNEL(instance), answer);
        var content = new StringContent(JsonSerializer.Serialize(instance), Encoding.UTF8, "application/json");
        var response = await _client.PostAsync($"/ProblemProvider/visualize?visualization=kernelvisualization&format=frames&solver={solver}", content, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var root = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement;
        Assert.Equal("LayeredGraph", root.GetProperty("type").GetString());
        var payload = root.GetProperty("payload");
        Assert.Equal("kernel", payload.GetProperty("rule").GetString());
        Assert.Equal("chosenSet", payload.GetProperty("shape").GetString());
        Assert.True(payload.GetProperty("directed").GetBoolean());

        var steps = Steps(solver, instance);
        var frames = root.GetProperty("frames").EnumerateArray().ToList();
        Assert.Equal(steps.Select(s => s.Caption), frames.Select(f => f.GetProperty("caption").GetString()));
        var ids = payload.GetProperty("nodes").EnumerateArray().Select(n => n.GetProperty("id").GetString()).ToHashSet();
        Assert.All(steps, s => Assert.All(s.Focus, id => Assert.Contains(id, ids)));

        var done = frames[^1];
        Assert.Equal("Done", done.GetProperty("event").GetString());
        Assert.Equal(ok, done.GetProperty("ok").GetBoolean());
        var green = done.GetProperty("nodes").EnumerateObject().Where(n => n.Value.GetProperty("state").GetString() == "Solution").Select(n => n.Name);
        Assert.Equal(ok ? answer.Trim('{', '}').Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Order() : [], green.Order());
        Assert.DoesNotContain(done.GetProperty("nodes").EnumerateObject(), n => n.Value.GetProperty("state").GetString() == "Rejected");
    }

    // ---- What Redux_GUI, which cannot draw this picture, is told ----

    [Theory]
    [InlineData("", "DummyVisualization")]
    [InlineData("&includePictures=true", "KernelVisualization")]
    public async Task Info_OffersThePictureOnlyToAClientThatAsks(string query, string sourceFile) {
        var body = await _client.GetStringAsync($"/ProblemProvider/info?interface=kernel{query}", TestContext.Current.CancellationToken);
        Assert.Contains(sourceFile, JsonDocument.Parse(body).RootElement.GetProperty("defaultVisualization").GetProperty("sourceFile").GetString());
    }
}
