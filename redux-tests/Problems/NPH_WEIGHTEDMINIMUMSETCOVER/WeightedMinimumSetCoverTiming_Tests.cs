using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using API.Interfaces;
using API.Problems.NPHard.NPH_WEIGHTEDMINIMUMSETCOVER;
using API.Problems.NPHard.NPH_WEIGHTEDMINIMUMSETCOVER.Solvers;
using API.Problems.NPHard.NPH_WEIGHTEDMINIMUMSETCOVER.Verifiers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace redux_tests;
#pragma warning disable CS1591

[Collection(TimingCollection.Name)]
public class WeightedMinimumSetCoverTiming_Tests(AppFactory factory) : IClassFixture<AppFactory> {
    [Fact]
    public void ZeroDeadlines_StopEverySolverWithoutReturningAnAnswer() {
        foreach (var solver in WeightedMinimumSetCover_Tests.Solvers()) {
            foreach (bool steps in new[] { false, true }) {
                var run = solver.Run(WEIGHTEDMINIMUMSETCOVER.DefaultInstance, steps, TimeSpan.Zero);
                Assert.True(run.TimedOut);
                Assert.Equal(SolveRun.TimedOutAnswer, run.Answer);
            }
        }
    }

    [Fact]
    public void CooperativeTimer_StopsExponentialSearches() {
        ISolver brute = new WeightedMinimumSetCoverBruteForceSolver();
        string twenty = WeightedMinimumSetCover_Tests.Instance(1, Enumerable.Repeat(1, 20).ToArray(), Enumerable.Repeat(1L, 20).ToArray());
        Assert.True(brute.Run(twenty, false, TimeSpan.FromMilliseconds(1)).TimedOut);
        ISolver exact = new WeightedMinimumSetCoverBranchAndBoundSolver();
        var run = exact.Run(HardInstance(), false, TimeSpan.FromMilliseconds(10));
        Assert.True(run.TimedOut);
        Assert.Equal(SolveRun.TimedOutAnswer, run.Answer);
    }

    [Fact]
    public async Task InProcessSolveDeadline_ReturnsTimeLimitError() {
        using var limited = factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> {
                [ComputeLimits.TimeLimitKey] = "0.001", [ComputePrecheck.MarginKey] = "0",
            })));
        using var client = limited.CreateClient();
        foreach (string suffix in new[] { "bruteforcesolver", "branchandboundsolver" }) {
            string input = suffix == "bruteforcesolver"
                ? WeightedMinimumSetCover_Tests.Instance(1, Enumerable.Repeat(1, 20).ToArray(), Enumerable.Repeat(1L, 20).ToArray()) : HardInstance();
            using var response = await client.PostAsJsonAsync($"/ProblemProvider/solve?solver=weightedminimumsetcover{suffix}", input, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
            var error = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
            Assert.Equal("time_limit", error.GetProperty("error").GetString());
        }
    }

    [Fact]
    public void Greedy_StopsInsideALargeCandidateScan() {
        string subsets = string.Join(",", Enumerable.Range(0, 100000).Select(i => $"(s{i},{{a}},1)"));
        string input = $"({{a}},({subsets}))";
        var problem = new WEIGHTEDMINIMUMSETCOVER(input);
        ISolver solver = new WeightedMinimumSetCoverGreedySolver();
        for (int attempt = 0; attempt < 10; attempt++) {
            var run = solver.Run(input, false, TimeSpan.FromMilliseconds(1));
            if (run.TimedOut) {
                Assert.Equal(SolveRun.TimedOutAnswer, run.Answer);
                return;
            }
            // Late timer dispatch may allow completion; only a complete feasible
            // result with the true objective is acceptable in that case.
            Assert.True(new WeightedMinimumSetCoverSolutionVerifier().verify(problem, run.Answer));
            Assert.Equal(1, WeightedMinimumSetCoverSolutionVerifier.ParseCertificate(problem, run.Answer).Value);
        }
        Assert.Fail("The greedy deadline was not observed in ten large candidate scans.");
    }

    [Fact]
    public async Task WorkerVerification_StopsIncompleteProofAndAcceptsCompletedProof() {
        using var isolated = factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> {
                [ComputeLimits.IsolateSolvesKey] = "true", [ComputeLimits.TimeLimitKey] = "1",
                [ComputeJobLimiter.MaxJobsKey] = "1", [ComputePrecheck.MarginKey] = "0",
            })));
        using var client = isolated.CreateClient();
        using var solved = await client.PostAsJsonAsync("/ProblemProvider/solve?solver=weightedminimumsetcoverbranchandboundsolver",
            WEIGHTEDMINIMUMSETCOVER.DefaultInstance, TestContext.Current.CancellationToken);
        solved.EnsureSuccessStatusCode();
        string certificate = (await solved.Content.ReadFromJsonAsync<string>(TestContext.Current.CancellationToken))!;
        Assert.True(new WeightedMinimumSetCoverSolutionVerifier().verify(new(), certificate));
        using var complete = await client.PostAsJsonAsync("/ProblemProvider/verify?verifier=weightedminimumsetcoveroptimalityverifier",
            new { ProblemInstance = WEIGHTEDMINIMUMSETCOVER.DefaultInstance, Certificate = certificate }, TestContext.Current.CancellationToken);
        complete.EnsureSuccessStatusCode();
        Assert.Equal("True", await complete.Content.ReadFromJsonAsync<string>(TestContext.Current.CancellationToken));
        // This cover is feasible; verification must actually run the exponential
        // proof, rather than rejecting early or reporting the initial incumbent.
        string hardCertificate = "({s0_1,s2_3,s4_5,s6_7,s8_9,s10_11,s12_13,s14_15,s16_17,s18_19},10)";
        string hard = HardInstance();
        Assert.True(new WeightedMinimumSetCoverSolutionVerifier().verify(new(hard), hardCertificate));
        using var stopped = await client.PostAsJsonAsync("/ProblemProvider/verify?verifier=weightedminimumsetcoveroptimalityverifier",
            new { ProblemInstance = hard, Certificate = hardCertificate }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, stopped.StatusCode);
        var error = await stopped.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.Equal("time_limit", error.GetProperty("error").GetString());
        Assert.Equal(ComputeLimits.JobCancelledDetail, error.GetProperty("detail").GetString());
        using var stoppedSolve = await client.PostAsJsonAsync("/ProblemProvider/solve?solver=weightedminimumsetcoverbranchandboundsolver",
            hard, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, stoppedSolve.StatusCode);
        var solveError = await stoppedSolve.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.Equal("time_limit", solveError.GetProperty("error").GetString());
    }

    private static string HardInstance() {
        const int n = 20;
        string universe = "{" + string.Join(",", Enumerable.Range(0, n).Select(i => $"e{i}")) + "}";
        var subsets = new List<string>();
        for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++) subsets.Add($"(s{i}_{j},{{e{i},e{j}}},1)");
        return $"({universe},({string.Join(",", subsets)}))";
    }
}
