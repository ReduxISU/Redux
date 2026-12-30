using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using API.Interfaces;
using API.Problems.NPHard.NPH_WEIGHTEDMINIMUMSETCOVER;
using API.Problems.NPHard.NPH_WEIGHTEDMINIMUMSETCOVER.Solvers;
using API.Problems.NPHard.NPH_WEIGHTEDMINIMUMSETCOVER.Verifiers;
using API.Problems.NPHard.NPH_WEIGHTEDMINIMUMSETCOVER.Visualizations;
using Xunit;

namespace redux_tests;
#pragma warning disable CS1591

public class WeightedMinimumSetCover_Endpoint_Tests(AppFactory factory) : IClassFixture<AppFactory> {
    internal const string Prefix = "weightedminimumsetcover";

    [Fact]
    public async Task MetadataDiscoveryAndNavigation_ExposeProblemAndAllComponents() {
        IProblem problem = new WEIGHTEDMINIMUMSETCOVER();
        Assert.IsType<WeightedMinimumSetCoverBruteForceSolver>(problem.defaultSolver);
        Assert.IsType<WeightedMinimumSetCoverSolutionVerifier>(problem.defaultVerifier);
        Assert.IsType<WeightedMinimumSetCoverVisualization>(problem.defaultVisualization);
        Assert.Equal(typeof(WEIGHTEDMINIMUMSETCOVER), ProblemProvider.Problems[Prefix]);
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/ProblemProvider/info?interface=WEIGHTEDMINIMUMSETCOVER", TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        var info = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.Equal("NPHard", info.GetProperty("complexityClass").GetString());
        Assert.Contains(info.GetProperty("problemVariants").EnumerateArray(), v => v.GetString() == "Optimization");
        Assert.Contains(info.GetProperty("problemTypes").EnumerateArray(), v => v.GetString() == "SetsAndPartitions");
        Assert.Equal(WEIGHTEDMINIMUMSETCOVER.DefaultInstance, info.GetProperty("defaultInstance").GetString());
        using var nav = await client.GetAsync("/Navigation/NPHard_ProblemsRefactor", TestContext.Current.CancellationToken);
        nav.EnsureSuccessStatusCode();
        Assert.Contains("WEIGHTEDMINIMUMSETCOVER", (await nav.Content.ReadFromJsonAsync<string[]>(TestContext.Current.CancellationToken))!);
        foreach (string suffix in new[] { "bruteforcesolver", "branchandboundsolver", "greedysolver", "solutionverifier", "optimalityverifier", "visualization" }) {
            using var component = await client.GetAsync($"/ProblemProvider/info?interface={Prefix}{suffix}", TestContext.Current.CancellationToken);
            component.EnsureSuccessStatusCode();
            var metadata = await component.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
            Assert.NotEmpty(metadata.GetProperty("sourceFile").GetString()!);
            if (suffix.EndsWith("solver", StringComparison.Ordinal)) {
                Assert.NotEqual(JsonValueKind.Null, metadata.GetProperty("timeComplexity").ValueKind);
                Assert.NotEqual(JsonValueKind.Null, metadata.GetProperty("spaceComplexity").ValueKind);
            }
            if (suffix == "greedysolver") {
                Assert.Contains("H(d)", metadata.GetProperty("solverDefinition").GetString());
                Assert.Contains(metadata.GetProperty("solverTypes").EnumerateArray(), t => t.GetString() == "Approximation");
            }
        }
    }

    [Theory]
    [InlineData("bruteforcesolver")]
    [InlineData("branchandboundsolver")]
    [InlineData("greedysolver")]
    public async Task Solve_AllAlgorithms_ReturnFeasibleEmptyAndInfeasibleResults(string suffix) {
        using var client = factory.CreateClient();
        foreach (var (input, expected) in new[] {
            ("({},())", "({},0)"), ("({a},())", "{}"), ("({a},((s,{a},0)))", "({s},0)") }) {
            using var response = await client.PostAsJsonAsync($"/ProblemProvider/solve?solver={Prefix}{suffix}", input, TestContext.Current.CancellationToken);
            response.EnsureSuccessStatusCode();
            Assert.Equal(expected, await response.Content.ReadFromJsonAsync<string>(TestContext.Current.CancellationToken));
        }
        using var solved = await client.PostAsJsonAsync($"/ProblemProvider/solve?solver={Prefix}{suffix}", WEIGHTEDMINIMUMSETCOVER.DefaultInstance, TestContext.Current.CancellationToken);
        solved.EnsureSuccessStatusCode();
        string certificate = (await solved.Content.ReadFromJsonAsync<string>(TestContext.Current.CancellationToken))!;
        Assert.True(new WeightedMinimumSetCoverSolutionVerifier().verify(new(), certificate));
        Assert.Equal(5, WeightedMinimumSetCoverSolutionVerifier.ParseCertificate(new(), certificate).Value);
    }

    [Theory]
    [InlineData("solutionverifier", "({s2,s3},5)", true)]
    [InlineData("optimalityverifier", "({s2,s3},5)", true)]
    [InlineData("solutionverifier", "({s1,s4},7)", true)]
    [InlineData("optimalityverifier", "({s1,s4},7)", false)]
    [InlineData("solutionverifier", "({s1},5)", false)]
    [InlineData("optimalityverifier", "({s2,s3},6)", false)]
    [InlineData("solutionverifier", "{}", false)]
    public async Task Verify_SeparatesFeasibilityFromOptimality(string suffix, string certificate, bool expected) {
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync($"/ProblemProvider/verify?verifier={Prefix}{suffix}",
            new { ProblemInstance = WEIGHTEDMINIMUMSETCOVER.DefaultInstance, Certificate = certificate }, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        Assert.Equal(expected.ToString(), await response.Content.ReadFromJsonAsync<string>(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ExactLimits_ApplyOnlyToBruteForceNotOptimality() {
        using var client = factory.CreateClient();
        string instance = WeightedMinimumSetCover_Tests.WithEmptySubsets(21);
        using var brute = await client.PostAsJsonAsync($"/ProblemProvider/solve?solver={Prefix}bruteforcesolver", instance, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, brute.StatusCode);
        var error = await brute.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.Equal("exact_search_limit_exceeded", error.GetProperty("error").GetString());
        Assert.Equal(20, error.GetProperty("maxVariables").GetInt32());
        foreach (var (certificate, expected) in new[] { ("({both},3)", "True"), ("({aOnly,both},4)", "False") }) {
            using var response = await client.PostAsJsonAsync($"/ProblemProvider/verify?verifier={Prefix}optimalityverifier",
                new { ProblemInstance = instance, Certificate = certificate }, TestContext.Current.CancellationToken);
            response.EnsureSuccessStatusCode();
            Assert.Equal(expected, await response.Content.ReadFromJsonAsync<string>(TestContext.Current.CancellationToken));
        }
    }

    [Theory]
    [InlineData("bruteforcesolver")]
    [InlineData("branchandboundsolver")]
    [InlineData("greedysolver")]
    public async Task MalformedInstances_UseExistingStructuredErrors(string suffix) {
        using var client = factory.CreateClient();
        const string input = "({a},((s,{b},1)))";
        using var response = await client.PostAsJsonAsync($"/ProblemProvider/solve?solver={Prefix}{suffix}", input, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.Equal("instance_parse_error", error.GetProperty("error").GetString());
        Assert.Equal(input, error.GetProperty("received").GetString());
        Assert.Equal(new WEIGHTEDMINIMUMSETCOVER().instanceFormat, error.GetProperty("expected").GetString());
    }

    [Theory]
    [InlineData("solutionverifier")]
    [InlineData("optimalityverifier")]
    public async Task MalformedCertificates_ReturnCertificateParseErrors(string suffix) {
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync($"/ProblemProvider/verify?verifier={Prefix}{suffix}",
            new { ProblemInstance = WEIGHTEDMINIMUMSETCOVER.DefaultInstance, Certificate = "({s2,s2,s3},7)" }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.Equal("certificate_parse_error", error.GetProperty("error").GetString());
    }

    [Theory]
    [InlineData(9007199254740991)]
    [InlineData(9007199254740992)]
    [InlineData(9007199254740993)]
    [InlineData(long.MaxValue)]
    public async Task ProblemInstance_SerializesInt64WeightsLosslessly(long weight) {
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync("/ProblemProvider/problemInstance?problem=WEIGHTEDMINIMUMSETCOVER",
            $"({{a}},((s,{{a}},{weight})))", TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.Equal(weight.ToString(), json.GetProperty("totalSubsetWeight").GetString());
        Assert.Equal(weight.ToString(), json.GetProperty("subsets")[0].GetProperty("Weight").GetString());
    }

    [Theory]
    [InlineData("bruteforcesolver")]
    [InlineData("branchandboundsolver")]
    [InlineData("greedysolver")]
    public async Task Visualize_AllSolvers_ProduceExistingSetPayload(string suffix) {
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync($"/ProblemProvider/visualize?visualization={Prefix}visualization&solver={Prefix}{suffix}&format=frames",
            WEIGHTEDMINIMUMSETCOVER.DefaultInstance, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.Equal("SetD3", json.GetProperty("type").GetString());
        Assert.Equal("set", json.GetProperty("payload").GetProperty("kind").GetString());
        var frames = json.GetProperty("frames");
        Assert.True(frames.GetArrayLength() >= (suffix == "greedysolver" ? 3 : 1));
        var last = frames[frames.GetArrayLength() - 1].GetProperty("data").GetProperty("list");
        Assert.Equal("5", last[2].GetProperty("list")[1].GetProperty("value").GetString());
    }
}
