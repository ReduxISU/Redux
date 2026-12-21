using Xunit;
using System.Text.Json;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Microsoft.AspNetCore.Mvc;
using API.Interfaces;

namespace redux_tests;
#pragma warning disable CS1591

[Trait("Category", "Metadata")]
public class ContributorProfile_Tests {

    private readonly ContributorProfileController _controller;
    private readonly string _jsonFilePath;

    public ContributorProfile_Tests() {
        _controller = new ContributorProfileController();
        _jsonFilePath = Path.Combine(ProjectSourcePath.Value, "wwwroot", "contributorInfo.json");
    }

    // ─── contributorInfo.json sanity checks ───────────────────────────────────

    [Fact]
    public void ContributorInfoJson_FileExists() {
        Assert.True(File.Exists(_jsonFilePath), "contributorInfo.json is missing from wwwroot");
    }

    [Fact]
    public void ContributorInfoJson_IsValidJson() {
        string content = File.ReadAllText(_jsonFilePath);
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var contributors = JsonSerializer.Deserialize<Dictionary<string, ContributorInfo>>(content, options);
        Assert.NotNull(contributors);
    }

    [Fact]
    public void ContributorInfoJson_HasAtLeastOneEntry() {
        string content = File.ReadAllText(_jsonFilePath);
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var contributors = JsonSerializer.Deserialize<Dictionary<string, ContributorInfo>>(content, options);
        Assert.NotNull(contributors);
        Assert.True(contributors.Count > 0, "contributorInfo.json has no entries");
    }

    [Fact]
    public void ContributorInfoJson_NoEntryHasBlankName() {
        string content = File.ReadAllText(_jsonFilePath);
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var contributors = JsonSerializer.Deserialize<Dictionary<string, ContributorInfo>>(content, options);
        Assert.NotNull(contributors);
        foreach (var key in contributors.Keys) {
            Assert.False(string.IsNullOrWhiteSpace(key), "Found an entry with a blank or null name key");
        }
    }

    [Fact]
    public void ContributorInfoJson_GithubUsernameFieldIsNeverNull() {
        string content = File.ReadAllText(_jsonFilePath);
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var contributors = JsonSerializer.Deserialize<Dictionary<string, ContributorInfo>>(content, options);
        Assert.NotNull(contributors);
        foreach (var kvp in contributors) {
            // null means the field was missing entirely from the JSON — should be "" if not set
            Assert.True(kvp.Value.GithubUsername != null,
                $"{kvp.Key} is missing the githubUsername field — add it as an empty string");
        }
    }

    [Fact]
    public void ContributorInfoJson_StatsAreZeroInSource() {
        string content = File.ReadAllText(_jsonFilePath);
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var contributors = JsonSerializer.Deserialize<Dictionary<string, ContributorInfo>>(content, options);
        Assert.NotNull(contributors);

        var offenders = new List<string>();
        foreach (var (name, info) in contributors) {
            foreach (var (repo, stats) in new[] { ("reduxStats", info.ReduxStats), ("reduxGuiStats", info.ReduxGuiStats) }) {
                if (stats == null) {
                    continue;
                }
                if (stats.PrsMerged.GetValueOrDefault() != 0) {
                    offenders.Add($"{name}: {repo}.prsMerged = {stats.PrsMerged}");
                }
                if (stats.Reviews.GetValueOrDefault() != 0) {
                    offenders.Add($"{name}: {repo}.reviews = {stats.Reviews}");
                }
            }
        }

        Assert.True(offenders.Count == 0,
            "contributorInfo.json must not contain non-zero prsMerged/reviews counts. Counts are filled in "
            + "at release time by the docker workflow (#613), so don't commit them; to add new contributors "
            + "run the stats tool with --scan-only. Offending values:\n  " + string.Join("\n  ", offenders));
    }

    [Fact]
    public void ContributorInfoJson_OtherContributionsAreEmptyInSource() {
        string content = File.ReadAllText(_jsonFilePath);
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var contributors = JsonSerializer.Deserialize<Dictionary<string, ContributorInfo>>(content, options);
        Assert.NotNull(contributors);

        var offenders = contributors
            .Where(kvp => kvp.Value.OtherContributions is { Count: > 0 })
            .Select(kvp => $"{kvp.Key}: {kvp.Value.OtherContributions!.Count} area(s)")
            .ToList();

        Assert.True(offenders.Count == 0,
            "contributorInfo.json must not contain filled otherContributions. Like the PR counts, they are "
            + "filled in at release time by Tools/ContributorStatsSync --counts-only (Tools/fill-contributor-counts.sh), "
            + "so don't commit them; remove the otherContributions entries. Offending entries:\n  "
            + string.Join("\n  ", offenders));
    }

    [Fact]
    public void ContributorInfoJson_NoGithubAccountBelongsToTwoContributors() {
        string content = File.ReadAllText(_jsonFilePath);
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var contributors = JsonSerializer.Deserialize<Dictionary<string, ContributorInfo>>(content, options);
        Assert.NotNull(contributors);

        // The stats tool credits each account's PRs to one contributor, so an account listed under two
        // people (as githubUsername or in otherGithubUsernames) would have its PRs counted twice.
        var owners = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, info) in contributors) {
            var logins = new[] { info.GithubUsername }.Concat(info.OtherGithubUsernames ?? new List<string>())
                .Where(login => !string.IsNullOrWhiteSpace(login))
                .Distinct(StringComparer.OrdinalIgnoreCase);
            foreach (var login in logins) {
                if (!owners.TryGetValue(login!, out var names)) {
                    owners[login!] = names = new List<string>();
                }
                names.Add(name);
            }
        }

        var shared = owners.Where(kvp => kvp.Value.Count > 1).Select(kvp => $"{kvp.Key}: {string.Join(", ", kvp.Value)}").ToList();
        Assert.True(shared.Count == 0,
            "These GitHub accounts are listed under more than one contributor:\n  " + string.Join("\n  ", shared));
    }

    // ─── GET /names ───────────────────────────────────────────────────────────

    [Fact]
    public void GetContributorNames_Returns200() {
        var result = _controller.GetContributorNames();
        Assert.IsType<OkObjectResult>(result);
    }

    [Fact]
    public void GetContributorNames_ReturnsNonEmptyArray() {
        var ok = _controller.GetContributorNames() as OkObjectResult;
        Assert.NotNull(ok);
        var names = ok.Value as string[];
        Assert.NotNull(names);
        Assert.True(names.Length > 0, "Names list came back empty");
    }

    [Fact]
    public void GetContributorNames_NoDuplicates() {
        var ok = _controller.GetContributorNames() as OkObjectResult;
        Assert.NotNull(ok);
        var names = ok.Value as string[];
        Assert.NotNull(names);
        Assert.Equal(names.Length, names.Distinct().Count());
    }

    // ─── GET /directory ───────────────────────────────────────────────────────

    [Fact]
    public void GetContributorDirectory_Returns200() {
        var result = _controller.GetContributorDirectory();
        Assert.IsType<OkObjectResult>(result);
    }

    [Fact]
    public void GetContributorDirectory_EachEntryHasName() {
        var ok = _controller.GetContributorDirectory() as OkObjectResult;
        Assert.NotNull(ok);
        var entries = ok.Value as ContributorDirectoryEntry[];
        Assert.NotNull(entries);
        foreach (var entry in entries) {
            Assert.False(string.IsNullOrWhiteSpace(entry.Name), "Found a directory entry with a blank name");
        }
    }

    [Fact]
    public void GetContributorDirectory_GithubUsernameIsNeverNull() {
        var ok = _controller.GetContributorDirectory() as OkObjectResult;
        Assert.NotNull(ok);
        var entries = ok.Value as ContributorDirectoryEntry[];
        Assert.NotNull(entries);
        foreach (var entry in entries) {
            Assert.NotNull(entry.GithubUsername);
        }
    }

    [Fact]
    public void GetContributorDirectory_CountMatchesNamesEndpoint() {
        var namesOk = _controller.GetContributorNames() as OkObjectResult;
        var dirOk = _controller.GetContributorDirectory() as OkObjectResult;
        Assert.NotNull(namesOk);
        Assert.NotNull(dirOk);
        var names = namesOk.Value as string[];
        var entries = dirOk.Value as ContributorDirectoryEntry[];
        Assert.NotNull(names);
        Assert.NotNull(entries);
        Assert.Equal(names.Length, entries.Length);
    }

    [Theory]
    [InlineData("Himanshu Jha", "himanshujha05")]
    [InlineData("Pratham Khanal", "pkprathamkhanal")]
    [InlineData("Sansar Kharal", "kharsans")]
    [InlineData("Andrija Sevaljevic", "Andrija-Sevaljevic")]
    [InlineData("Jason L. Wright", "wrigjl")]
    [InlineData("Alex Svancara", "svanalex")]
    public void GetContributorDirectory_KnownGithubUsernamesAreCorrect(string name, string expectedUsername) {
        var ok = _controller.GetContributorDirectory() as OkObjectResult;
        Assert.NotNull(ok);
        var entries = ok.Value as ContributorDirectoryEntry[];
        Assert.NotNull(entries);
        var entry = entries.FirstOrDefault(e => e.Name == name);
        Assert.NotNull(entry);
        Assert.Equal(expectedUsername, entry.GithubUsername);
    }

    // ─── GET /{contributorName} ───────────────────────────────────────────────

    [Fact]
    public void GetContributorProfile_KnownContributor_Returns200() {
        var result = _controller.GetContributorProfile("Himanshu Jha");
        Assert.IsType<OkObjectResult>(result);
    }

    [Fact]
    public void GetContributorProfile_ReturnsCorrectName() {
        var ok = _controller.GetContributorProfile("Himanshu Jha") as OkObjectResult;
        Assert.NotNull(ok);
        var portfolio = ok.Value as ContributorPortfolio;
        Assert.NotNull(portfolio);
        Assert.Equal("Himanshu Jha", portfolio.ContributorName);
    }

    [Fact]
    public void GetContributorProfile_ReturnsCorrectGithubUsername() {
        var ok = _controller.GetContributorProfile("Himanshu Jha") as OkObjectResult;
        Assert.NotNull(ok);
        var portfolio = ok.Value as ContributorPortfolio;
        Assert.NotNull(portfolio);
        Assert.Equal("himanshujha05", portfolio.GithubUsername);
    }

    [Fact]
    public void GetContributorProfile_CaseInsensitiveLookup_StillReturnsProfile() {
        // "himanshu jha" (all lowercase) should match "Himanshu Jha" in the JSON
        var ok = _controller.GetContributorProfile("himanshu jha") as OkObjectResult;
        Assert.NotNull(ok);
        var portfolio = ok.Value as ContributorPortfolio;
        Assert.NotNull(portfolio);
        Assert.Equal("himanshujha05", portfolio.GithubUsername);
    }

    [Fact]
    public void GetContributorProfile_UnknownContributor_FieldsFallBackToNotSpecified() {
        var ok = _controller.GetContributorProfile("Nonexistent Person") as OkObjectResult;
        Assert.NotNull(ok);
        var portfolio = ok.Value as ContributorPortfolio;
        Assert.NotNull(portfolio);
        Assert.Equal("Not specified", portfolio.Email);
        Assert.Equal("Not specified", portfolio.Bio);
        Assert.Equal("Not specified", portfolio.Education);
        Assert.Equal("Not specified", portfolio.Major);
    }

    [Fact]
    public void GetContributorProfile_UnknownContributor_GithubUsernameIsEmptyString() {
        var ok = _controller.GetContributorProfile("Nonexistent Person") as OkObjectResult;
        Assert.NotNull(ok);
        var portfolio = ok.Value as ContributorPortfolio;
        Assert.NotNull(portfolio);
        Assert.Equal("", portfolio.GithubUsername);
    }

    [Fact]
    public void GetContributorProfile_ListsAreNeverNull() {
        var ok = _controller.GetContributorProfile("Himanshu Jha") as OkObjectResult;
        Assert.NotNull(ok);
        var portfolio = ok.Value as ContributorPortfolio;
        Assert.NotNull(portfolio);
        Assert.NotNull(portfolio.ProblemsContributed);
        Assert.NotNull(portfolio.SolversCreated);
        Assert.NotNull(portfolio.ReductionsCreated);
        Assert.NotNull(portfolio.VerifiersContributed);
        Assert.NotNull(portfolio.VisualizationsCreated);
    }

    [Fact]
    public void GetContributorProfile_NoOtherContributions_IsEmptyList() {
        var ok = _controller.GetContributorProfile("Nonexistent Person") as OkObjectResult;
        var portfolio = ok?.Value as ContributorPortfolio;
        Assert.NotNull(portfolio);
        Assert.NotNull(portfolio.OtherContributions);
        Assert.Empty(portfolio.OtherContributions);
    }

    // The wire format the frontends read. Serialized with the options MVC itself uses for responses
    // (Program.cs adds no JSON options, so MVC's defaults), since a green build says nothing about
    // what actually goes over the wire.
    [Fact]
    public void GetContributorProfile_OtherContributions_SerializeInTheDocumentedShape() {
        var fixture = Path.Combine(Path.GetTempPath(), $"contributorInfo-{Guid.NewGuid():N}.json");
        File.WriteAllText(fixture, """
            {
              "Ada Lovelace": {
                "email": "", "education": "", "major": "", "bio": "", "githubUsername": "ada",
                "otherContributions": [
                  { "area": "CI and build tooling",
                    "pullRequests": [ { "repo": "Redux", "number": 880, "title": "Run rbs", "url": "https://github.com/ReduxISU/Redux/pull/880" } ] }
                ]
              }
            }
            """);
        try {
            var controller = new ContributorProfileController { InfoFilePath = fixture };
            var ok = controller.GetContributorProfile("Ada Lovelace") as OkObjectResult;
            Assert.NotNull(ok);

            var mvcOptions = new Microsoft.AspNetCore.Mvc.JsonOptions().JsonSerializerOptions;
            using var json = JsonDocument.Parse(JsonSerializer.Serialize(ok.Value, ok.Value!.GetType(), mvcOptions));
            var area = json.RootElement.GetProperty("otherContributions")[0];
            Assert.Equal("CI and build tooling", area.GetProperty("area").GetString());
            var pr = area.GetProperty("pullRequests")[0];
            Assert.Equal("Redux", pr.GetProperty("repo").GetString());
            Assert.Equal(880, pr.GetProperty("number").GetInt32());
            Assert.Equal("Run rbs", pr.GetProperty("title").GetString());
            Assert.Equal("https://github.com/ReduxISU/Redux/pull/880", pr.GetProperty("url").GetString());
            Assert.Equal(new[] { "area", "pullRequests" }, area.EnumerateObject().Select(p => p.Name));
            Assert.Equal(new[] { "repo", "number", "title", "url" }, pr.EnumerateObject().Select(p => p.Name));
        } finally {
            File.Delete(fixture);
        }
    }

    // #1139: the scan's placeholder bio is for whoever reviews its PR. The API sends no bio instead, which both
    // frontends hide, and leaves a real bio alone. The text is written out (not ContributorPlaceholderBio's constants,
    // which the scan tool also compiles, so the name is ambiguous here) and is what contributorInfo.json holds today.
    [Theory]
    [InlineData("Auto-detected by the contributor stats sync workflow (#565) -- bio, education, and major not yet filled in.", "")]
    [InlineData("Auto-detected by the contributor stats sync workflow from a contributors list -- bio, education, and major not yet filled in.", "")]
    [InlineData("Built the Knapsack DP solver.", "Built the Knapsack DP solver.")]
    public void GetContributorProfile_HidesTheScansPlaceholderBio(string bio, string expected) {
        var fixture = Path.Combine(Path.GetTempPath(), $"contributorInfo-{Guid.NewGuid():N}.json");
        File.WriteAllText(fixture, JsonSerializer.Serialize(new Dictionary<string, object> {
            ["Ada Lovelace"] = new { bio },
        }));
        try {
            var controller = new ContributorProfileController { InfoFilePath = fixture };
            var portfolio = (controller.GetContributorProfile("Ada Lovelace") as OkObjectResult)?.Value as ContributorPortfolio;
            Assert.NotNull(portfolio);
            Assert.Equal(expected, portfolio.Bio);
        } finally {
            File.Delete(fixture);
        }
    }

    // #456: the index of who built what is made once, not on every request.
    [Fact]
    public void ContributorIndex_IsBuiltOnce_AndEveryBuildableItemBuilds() {
        var first = ContributorIndex.Current;
        new ContributorProfileController().GetContributorProfile("Himanshu Jha");
        Assert.Same(first, ContributorIndex.Current);
        // A registered item that has a parameterless constructor but throws used to vanish from profiles silently.
        Assert.True(first.Failures.Count == 0,
            "Could not build: " + string.Join(", ", first.Failures.Select(f => $"{f.Type.Name} ({f.Error.Message})")));
        Assert.NotEmpty(first.Problems);
        Assert.NotEmpty(first.Solvers);
        Assert.NotEmpty(first.Reductions);
        Assert.NotEmpty(first.Verifiers);
        Assert.NotEmpty(first.Visualizations);
    }

    // #456: contributorInfo.json is parsed once and read again when it changes, so an edit still shows.
    [Fact]
    public void ContributorInfoFile_IsReadAgainWhenTheFileChanges() {
        var fixture = Path.Combine(Path.GetTempPath(), $"contributorInfo-{Guid.NewGuid():N}.json");
        try {
            File.WriteAllText(fixture, """{ "Ada Lovelace": { "bio": "first" } }""");
            File.SetLastWriteTimeUtc(fixture, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
            var controller = new ContributorProfileController { InfoFilePath = fixture };
            Assert.Equal("first", ((ContributorPortfolio)((OkObjectResult)controller.GetContributorProfile("Ada Lovelace")).Value!).Bio);
            Assert.Same(ContributorInfoFile.Read(fixture), ContributorInfoFile.Read(fixture));

            File.WriteAllText(fixture, """{ "Ada Lovelace": { "bio": "second" }, "Grace Hopper": {} }""");
            File.SetLastWriteTimeUtc(fixture, new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc));
            Assert.Equal("second", ((ContributorPortfolio)((OkObjectResult)controller.GetContributorProfile("Ada Lovelace")).Value!).Bio);
            Assert.Equal(new[] { "Ada Lovelace", "Grace Hopper" }, (string[])((OkObjectResult)controller.GetContributorNames()).Value!);
        } finally {
            File.Delete(fixture);
        }
    }

    // #456: an unreadable contributorInfo.json still gives a profile, with the details left out, as before.
    [Fact]
    public void GetContributorProfile_UnreadableInfoFile_StillAnswers() {
        var fixture = Path.Combine(Path.GetTempPath(), $"contributorInfo-{Guid.NewGuid():N}.json");
        try {
            File.WriteAllText(fixture, "{ not json");
            var controller = new ContributorProfileController { InfoFilePath = fixture };
            var portfolio = (ContributorPortfolio)((OkObjectResult)controller.GetContributorProfile("Himanshu Jha")).Value!;
            Assert.Equal("Not specified", portfolio.Bio);
            Assert.NotEmpty(portfolio.ProblemsContributed!);
        } finally {
            File.Delete(fixture);
        }
    }

    [Fact]
    public void GetContributorProfile_TotalContributions_MatchesSumOfLists() {
        var ok = _controller.GetContributorProfile("Himanshu Jha") as OkObjectResult;
        Assert.NotNull(ok);
        var portfolio = ok.Value as ContributorPortfolio;
        Assert.NotNull(portfolio);
        int expected = portfolio.ProblemsContributed.Count
                     + portfolio.SolversCreated.Count
                     + portfolio.ReductionsCreated.Count
                     + portfolio.VerifiersContributed.Count
                     + portfolio.VisualizationsCreated.Count;
        Assert.Equal(expected, portfolio.TotalContributions);
    }

    [Fact]
    public void GetContributorProfile_TotalContributions_IsNonNegative() {
        var ok = _controller.GetContributorProfile("Himanshu Jha") as OkObjectResult;
        Assert.NotNull(ok);
        var portfolio = ok.Value as ContributorPortfolio;
        Assert.NotNull(portfolio);
        Assert.True(portfolio.TotalContributions >= 0);
    }

    [Fact]
    public void GetContributorProfile_JasonWright_ReductionLookupSucceeds() {
        // SipserReduceToSAT3 (NPC_CLIQUE/ReduceTo/NPC_SAT3) credits "Jason L. Wright" but
        // has no parameterless constructor — its only ctor immediately calls reduce(),
        // which requires a specially Sipser-formatted CLIQUE instance (see
        // [NotAGeneralReduction] on that class). Reduction contributor lookup is
        // reflection-based (ProblemProvider.Reductions + Activator.CreateInstance), so
        // it can't safely construct that one and it's expected to be absent here —
        // consistent with it already being excluded from /Navigation/Reductions.
        var ok = _controller.GetContributorProfile("Jason L. Wright") as OkObjectResult;
        Assert.NotNull(ok);
        var portfolio = ok.Value as ContributorPortfolio;
        Assert.NotNull(portfolio);
        Assert.DoesNotContain("SipserReduceToSAT3", portfolio.ReductionsCreated);
    }

    [Fact]
    public void GetContributorProfile_JasonWright_FindsKnownSolvers() {
        // ShorsQuantumSolver.cs (NPC_PRIMEFACTOR) and NQueensConstructive.cs (P_NQUEENS)
        // both credit "Jason L. Wright" — real matches for the Solvers directory walk.
        // Asserts against each solver's declared solverName (the human-readable display
        // name), not its class name — SolversCreated is meant for display, not lookup.
        var ok = _controller.GetContributorProfile("Jason L. Wright") as OkObjectResult;
        Assert.NotNull(ok);
        var portfolio = ok.Value as ContributorPortfolio;
        Assert.NotNull(portfolio);
        Assert.Contains("Shor's Algorithm", portfolio.SolversCreated);
        Assert.Contains("N-Queens Constructive", portfolio.SolversCreated);
    }

    // ─── contributors[] arrays vs. contributorInfo.json ────────────────────────

    // Every name that shows up in a `contributors` array anywhere in the codebase
    // (Problems, Solvers, Reductions, Verifiers, Visualizers) has to be one person's full
    // name, or that person's work can't be matched to a profile. This is the failure mode
    // that let SUDOKU_Class ("Eric Hill, Carter Luker, Collin Kress, & Daniel Fawson" as one
    // string) and BINPACKING_Class (first names only: "Himanshu", "Rakesh", "Prashanta") go
    // unnoticed. A new name doesn't need a contributorInfo.json entry yet: the weekly
    // contributor scan adds one (Tools/ContributorStatsSync).
    [Fact]
    public void AllDeclaredContributors_AreOnePersonsFullName() {
        string content = File.ReadAllText(_jsonFilePath);
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var knownContributors = JsonSerializer.Deserialize<Dictionary<string, ContributorInfo>>(content, options);
        Assert.NotNull(knownContributors);
        var knownNames = new HashSet<string>(knownContributors.Keys, StringComparer.OrdinalIgnoreCase);

        var unmatched = new List<string>();

        foreach (var type in ProblemProvider.Problems.Values) {
            try {
                if (Activator.CreateInstance(type) is IProblem instance) {
                    foreach (var name in instance.contributors) {
                        if (!IsAcceptableContributorName(name, knownNames)) unmatched.Add($"Problem '{type.Name}' credits '{name}', which is not one person's full name");
                    }
                }
            } catch { }
        }

        foreach (var type in ProblemProvider.Solvers.Values) {
            try {
                if (Activator.CreateInstance(type) is ISolver instance) {
                    foreach (var name in instance.contributors) {
                        if (!IsAcceptableContributorName(name, knownNames)) unmatched.Add($"Solver '{type.Name}' credits '{name}', which is not one person's full name");
                    }
                }
            } catch { }
        }

        foreach (var type in ProblemProvider.Reductions.Values) {
            try {
                if (Activator.CreateInstance(type) is IReduction instance) {
                    foreach (var name in instance.contributors) {
                        if (!IsAcceptableContributorName(name, knownNames)) unmatched.Add($"Reduction '{type.Name}' credits '{name}', which is not one person's full name");
                    }
                }
            } catch { }
        }

        foreach (var type in ProblemProvider.Verifiers.Values) {
            try {
                if (Activator.CreateInstance(type) is IVerifier instance) {
                    foreach (var name in instance.contributors) {
                        if (!IsAcceptableContributorName(name, knownNames)) unmatched.Add($"Verifier '{type.Name}' credits '{name}', which is not one person's full name");
                    }
                }
            } catch { }
        }

        foreach (var type in ProblemProvider.Visualizers.Values) {
            try {
                if (Activator.CreateInstance(type) is IVisualization instance) {
                    foreach (var name in instance.contributors) {
                        if (!IsAcceptableContributorName(name, knownNames)) unmatched.Add($"Visualization '{type.Name}' credits '{name}', which is not one person's full name");
                    }
                }
            } catch { }
        }

        Assert.True(unmatched.Count == 0, "Put one person's full name in each contributors[] entry, for example { \"Ada Lovelace\", \"Alan Turing\" }:\n" + string.Join("\n", unmatched));
    }

    // A handful of entries are deliberate "we don't know" placeholders rather than a
    // name that should be in contributorInfo.json — don't nag about those every run. "TODO" is here
    // for a few older classes; NoPlaceholder_Tests is what stops a new one.
    private static readonly HashSet<string> _placeholders = new(StringComparer.OrdinalIgnoreCase) {
        "", "Author Unknown", "TODO",
    };

    private static bool IsAcceptableContributorName(string name, HashSet<string> knownNames) {
        return knownNames.Contains(name) || _placeholders.Contains(name) || LooksLikeOneFullName(name);
    }

    // At least two words and nothing that joins several people into one string.
    private static bool LooksLikeOneFullName(string name) {
        if (name.Contains(',') || name.Contains('&') || name.Contains(';')) return false;
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return words.Length >= 2 && !words.Contains("and", StringComparer.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("Reece Foulkrod", true)]
    [InlineData("Javier Rodriguez Lopez", true)]
    [InlineData("Jason L. Wright", true)]
    [InlineData("Himanshu", false)]
    [InlineData("Eric Hill, Carter Luker", false)]
    [InlineData("Eric Hill & Carter Luker", false)]
    [InlineData("Eric Hill and Carter Luker", false)]
    public void ContributorName_MustBeOnePersonsFullName_UnlessAlreadyListed(string name, bool expected) {
        Assert.Equal(expected, IsAcceptableContributorName(name, new HashSet<string>()));
    }

    [Fact]
    public void ContributorName_AlreadyListed_IsAcceptedAsWritten() {
        Assert.True(IsAcceptableContributorName("Himanshu", new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "himanshu" }));
    }

    // ─── GET /all ─────────────────────────────────────────────────────────────

    [Fact]
    public void GetAllContributors_Returns200() {
        var result = _controller.GetAllContributors();
        Assert.IsType<OkObjectResult>(result);
    }

    [Fact]
    public void GetAllContributors_ReturnsKnownComplexityFolders() {
        var ok = _controller.GetAllContributors() as OkObjectResult;
        Assert.NotNull(ok);
        var json = ok.Value as string;
        Assert.NotNull(json);
        var folders = JsonSerializer.Deserialize<string[]>(json);
        Assert.NotNull(folders);
        Assert.Contains("NPComplete", folders);
        Assert.Contains("P", folders);
        Assert.Contains("NPHard", folders);
    }
}
