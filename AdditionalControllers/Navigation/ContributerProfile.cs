using Microsoft.AspNetCore.Mvc;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using API.Interfaces;

[ApiController]
[Route("Navigation/[controller]")]
[Tags("- Navigation (Contributor Profile)")]
#pragma warning disable CS1591
public class ContributorProfileController : ControllerBase {
#pragma warning restore CS1591

    // Where contributor details are read from. Tests point it at a fixture file.
    internal string InfoFilePath { get; init; } = Path.Combine(ProjectSourcePath.Value, "wwwroot", "contributorInfo.json");

    private readonly ILogger? _logger;

    /// <summary>The logger reports items that can't be built and a contributorInfo.json that can't be read (#456).</summary>
    public ContributorProfileController(ILogger<ContributorProfileController>? logger = null) {
        _logger = logger;
        ContributorIndex.LogFailuresOnce(logger);
    }

    /// <summary>Pull up everything we know about a contributor — their personal info plus every problem, solver, and reduction they've touched</summary>
    /// <param name="contributorName">Just pass in their full name, e.g. "Himanshu Jha"</param>
    /// <param name="includePictures">True to also count the opt-in visualizations (IOptInVisualization). Default false: what Redux_GUI reads.</param>
    /// <response code="200">Got it — here's their full profile</response>
    [ProducesResponseType(typeof(ContributorPortfolio), 200)]
    [HttpGet("{contributorName}")]
    public IActionResult GetContributorProfile(string contributorName, [FromQuery] bool includePictures = false) {
        try {
            // Grab their bio, email, GitHub, etc. from contributorInfo.json
            var contributorInfo = GetContributorInfo(contributorName);

            // Reflect over every registered problem and check its declared contributors
            var allProblems = GetAllProblems(contributorName);

            // Reflect over every registered solver and check its declared contributors
            var allSolvers = GetAllSolvers(contributorName);

            // Reflect over every registered reduction and check its declared contributors
            var allReductions = GetAllReductions(contributorName);

            // Reflect over every registered verifier and check its declared contributors
            var allVerifiers = GetAllVerifiers(contributorName);

            // Reflect over every registered visualization and check its declared contributors
            var allVisualizations = GetAllVisualizations(contributorName, includePictures);

            // Bundle everything together into one tidy portfolio object
            var portfolio = new ContributorPortfolio {
                ContributorName = contributorName,
                Email = contributorInfo?.Email ?? "Not specified",
                Education = contributorInfo?.Education ?? "Not specified",
                Major = contributorInfo?.Major ?? "Not specified",
                // The scan's placeholder is for reviewers, not visitors: send no bio, which both frontends hide (#1139).
                Bio = ContributorPlaceholderBio.Is(contributorInfo?.Bio) ? "" : contributorInfo?.Bio ?? "Not specified",
                GithubUsername = contributorInfo?.GithubUsername ?? "",
                ReduxStats = contributorInfo?.ReduxStats,
                ReduxGuiStats = contributorInfo?.ReduxGuiStats,
                ProblemsContributed = allProblems.ToList(),
                SolversCreated = allSolvers.ToList(),
                ReductionsCreated = allReductions.ToList(),
                VerifiersContributed = allVerifiers.ToList(),
                VisualizationsCreated = allVisualizations.ToList(),
                LegacyContributions = contributorInfo?.LegacyContributions ?? new List<string>(),
                OtherContributions = contributorInfo?.OtherContributions ?? new List<ContributionArea>(),
                TotalContributions = allProblems.Count() + allSolvers.Count() + allReductions.Count()
                    + allVerifiers.Count() + allVisualizations.Count()
            };

            return Ok(portfolio);
        } catch (Exception ex) {
            return BadRequest(new { error = ex.Message });
        }
    }

    /// <summary>Just the names please — returns every contributor name from contributorInfo.json so the About Us page can build its list without any hardcoding</summary>
    /// <response code="200">An array of names in the same order they appear in the JSON file</response>
    [ProducesResponseType(typeof(string[]), 200)]
    [HttpGet("names")]
    public IActionResult GetContributorNames() {
        try {
            if (!System.IO.File.Exists(InfoFilePath)) {
                return NotFound(new { message = "contributorInfo.json not found" });
            }

            var allContributors = ContributorInfoFile.Read(InfoFilePath);

            if (allContributors == null) {
                return Ok(Array.Empty<string>());
            }

            return Ok(allContributors.Keys.ToArray());
        } catch (Exception ex) {
            return BadRequest(new { error = ex.Message });
        }
    }

    /// <summary>One call to rule them all — returns each contributor's name and GitHub username together so the frontend can render the list and tooltips in a single fetch</summary>
    /// <response code="200">Array of { name, githubUsername } — githubUsername is an empty string if the contributor hasn't added theirs yet</response>
    [ProducesResponseType(typeof(ContributorDirectoryEntry[]), 200)]
    [HttpGet("directory")]
    public IActionResult GetContributorDirectory() {
        try {
            if (!System.IO.File.Exists(InfoFilePath)) {
                return NotFound(new { message = "contributorInfo.json not found" });
            }

            var allContributors = ContributorInfoFile.Read(InfoFilePath);

            if (allContributors == null) {
                return Ok(Array.Empty<ContributorDirectoryEntry>());
            }

            var directory = allContributors.Select(kvp => new ContributorDirectoryEntry {
                Name = kvp.Key,
                GithubUsername = kvp.Value.GithubUsername ?? ""
            }).ToArray();

            return Ok(directory);
        } catch (Exception ex) {
            return BadRequest(new { error = ex.Message });
        }
    }

    /// <summary>Returns all the problem folder names — mostly used for internal tooling, not the About Us page</summary>
    /// <response code="200">Array of folder names under the Problems directory</response>
    [ProducesResponseType(typeof(string[]), 200)]
    [HttpGet("all")]
    public IActionResult GetAllContributors() {
        try {
            string projectSourcePath = ProjectSourcePath.Value;
            string problemsPath = Path.Combine(projectSourcePath, "Problems");

            if (!Directory.Exists(problemsPath)) {
                return NotFound(new { message = "Problems directory not found" });
            }

            // Just grab the top-level folder names under Problems/
            var problemFolders = Directory.GetDirectories(problemsPath)
                .Select(Path.GetFileName)
                .ToArray();

            var options = new JsonSerializerOptions { WriteIndented = true };
            string jsonString = JsonSerializer.Serialize(problemFolders, options);

            return Ok(jsonString);
        } catch (Exception ex) {
            return BadRequest(new { error = ex.Message });
        }
    }

    // Each lookup reads the index built once (#456) rather than constructing every registered item again.
    private static IEnumerable<string> GetAllProblems(string contributorName) =>
        ContributorIndex.Current.Problems.NamesBy(contributorName);

    private static IEnumerable<string> GetAllSolvers(string contributorName) =>
        ContributorIndex.Current.Solvers.NamesBy(contributorName);

    private static IEnumerable<string> GetAllReductions(string contributorName) =>
        ContributorIndex.Current.Reductions.NamesBy(contributorName);

    private static IEnumerable<string> GetAllVerifiers(string contributorName) =>
        ContributorIndex.Current.Verifiers.NamesBy(contributorName);

    // Leaves out the opt-in visualizations (IOptInVisualization) unless includePictures is set, like the other listings.
    private static IEnumerable<string> GetAllVisualizations(string contributorName, bool includePictures) =>
        ContributorIndex.Current.Visualizations
            .Where(item => OptInVisualizations.Listed(item.Type, includePictures))
            .NamesBy(contributorName);

    private ContributorInfo? GetContributorInfo(string contributorName) {
        if (!System.IO.File.Exists(InfoFilePath)) {
            return null;
        }
        Dictionary<string, ContributorInfo>? allContributors;
        try {
            allContributors = ContributorInfoFile.Read(InfoFilePath);
        } catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) {
            // The profile still answers, with "Not specified" for the details, but the failure is no longer hidden.
            _logger?.LogWarning(ex, "Could not read {Path}; the contributor details are left out.", InfoFilePath);
            return null;
        }
        if (allContributors == null) {
            return null;
        }
        // Case-insensitive match so "himanshu jha" and "Himanshu Jha" both work
        var contributor = allContributors.FirstOrDefault(x =>
            x.Key.Equals(contributorName, StringComparison.OrdinalIgnoreCase));
        return string.IsNullOrEmpty(contributor.Key) ? null : contributor.Value;
    }
}

/// <summary>Everything about a contributor in one place — personal info and a full list of what they built</summary>
public class ContributorPortfolio {
    /// <summary>Their full name</summary>
    [JsonPropertyName("contributorName")]
    public string? ContributorName { get; set; }

    /// <summary>Their ISU (or other) email address</summary>
    [JsonPropertyName("email")]
    public string? Email { get; set; }

    /// <summary>Where they studied</summary>
    [JsonPropertyName("education")]
    public string? Education { get; set; }

    /// <summary>What they studied</summary>
    [JsonPropertyName("major")]
    public string? Major { get; set; }

    /// <summary>A short blurb about them — filled in by the contributor themselves</summary>
    [JsonPropertyName("bio")]
    public string? Bio { get; set; }

    /// <summary>Their GitHub handle — the frontend uses this to build the avatar image and profile link</summary>
    [JsonPropertyName("githubUsername")]
    public string? GithubUsername { get; set; }

    /// <summary>Their GitHub contribution stats on the Redux (backend) repo — null if not yet collected</summary>
    [JsonPropertyName("reduxStats")]
    public ContributorRepoStats? ReduxStats { get; set; }

    /// <summary>Their GitHub contribution stats on the Redux_GUI (frontend) repo — null if not yet collected</summary>
    [JsonPropertyName("reduxGuiStats")]
    public ContributorRepoStats? ReduxGuiStats { get; set; }

    /// <summary>Every NP-Complete problem they've touched</summary>
    [JsonPropertyName("problemsContributed")]
    public List<string> ProblemsContributed { get; set; } = new List<string>();

    /// <summary>Every solver they've written</summary>
    [JsonPropertyName("solversCreated")]
    public List<string> SolversCreated { get; set; } = new List<string>();

    /// <summary>Every reduction they've written</summary>
    [JsonPropertyName("reductionsCreated")]
    public List<string> ReductionsCreated { get; set; } = new List<string>();

    /// <summary>Every verifier they've written</summary>
    [JsonPropertyName("verifiersContributed")]
    public List<string> VerifiersContributed { get; set; } = new List<string>();

    /// <summary>Every visualization they've built</summary>
    [JsonPropertyName("visualizationsCreated")]
    public List<string> VisualizationsCreated { get; set; } = new List<string>();

    /// <summary>Real historical work with no live class left to credit it on (e.g. a deleted problem) —
    /// manually maintained, not counted in TotalContributions since it can't be verified against current code.</summary>
    [JsonPropertyName("legacyContributions")]
    public List<string> LegacyContributions { get; set; } = new List<string>();

    /// <summary>Everything else they did, from their merged pull requests in every ReduxISU repo — tests, CI, docs,
    /// API/core code, frontend work — grouped by area. Problem work is left out (it's in the lists above). Filled in
    /// at release time, so empty in development builds; not counted in TotalContributions.</summary>
    [JsonPropertyName("otherContributions")]
    public List<ContributionArea> OtherContributions { get; set; } = new List<ContributionArea>();

    /// <summary>Quick total — problems + solvers + reductions + verifiers + visualizations combined</summary>
    [JsonPropertyName("totalContributions")]
    public int TotalContributions { get; set; }
}

/// <summary>What we store in contributorInfo.json for each person — edit this file to add or update contributor details</summary>
public class ContributorInfo {
    /// <summary>Their email address</summary>
    [JsonPropertyName("email")]
    public string? Email { get; set; }

    /// <summary>Where they studied, e.g. "Idaho State University"</summary>
    [JsonPropertyName("education")]
    public string? Education { get; set; }

    /// <summary>Their field of study</summary>
    [JsonPropertyName("major")]
    public string? Major { get; set; }

    /// <summary>A short bio written by the contributor</summary>
    [JsonPropertyName("bio")]
    public string? Bio { get; set; }

    /// <summary>Their GitHub username — leave blank if they don't have one or haven't added it yet</summary>
    [JsonPropertyName("githubUsername")]
    public string? GithubUsername { get; set; }

    /// <summary>Other GitHub accounts the same person has committed from — optional. The stats tool treats them as already known and adds their PRs to this person's counts (#613).</summary>
    [JsonPropertyName("otherGithubUsernames")]
    public List<string>? OtherGithubUsernames { get; set; }

    /// <summary>Their GitHub contribution stats on the Redux (backend) repo — null if not yet collected. One-time manual population from a 2026 contributor audit; see issue #565 for the follow-up automation that will keep this current.</summary>
    [JsonPropertyName("reduxStats")]
    public ContributorRepoStats? ReduxStats { get; set; }

    /// <summary>Their GitHub contribution stats on the Redux_GUI (frontend) repo — null if not yet collected</summary>
    [JsonPropertyName("reduxGuiStats")]
    public ContributorRepoStats? ReduxGuiStats { get; set; }

    /// <summary>Freeform notes for real historical work that can't be reflected live — e.g. a problem that was
    /// later deleted from the codebase, so there's no compiled class left to credit them on. Manually maintained;
    /// unlike ProblemsContributed/SolversCreated/etc. this is never derived from currently-registered code.</summary>
    [JsonPropertyName("legacyContributions")]
    public List<string>? LegacyContributions { get; set; }

    /// <summary>Their merged pull requests outside problem work, grouped by area. Written at release time by
    /// Tools/ContributorStatsSync --counts-only; never committed (a test fails if it is).</summary>
    [JsonPropertyName("otherContributions")]
    public List<ContributionArea>? OtherContributions { get; set; }
}

/// <summary>One area of work (e.g. "CI and build tooling") and the merged pull requests that went into it</summary>
public class ContributionArea {
    /// <summary>The area's display name, e.g. "Tests", "Redux_GUI interface", "SPADE code"</summary>
    [JsonPropertyName("area")]
    public string Area { get; set; } = "";

    /// <summary>The pull requests in this area, newest merge first (by merge time across repos, not by PR number)</summary>
    [JsonPropertyName("pullRequests")]
    public List<ContributionPullRequest> PullRequests { get; set; } = new List<ContributionPullRequest>();
}

/// <summary>One merged pull request</summary>
public class ContributionPullRequest {
    /// <summary>The ReduxISU repo it was merged into, e.g. "Redux"</summary>
    [JsonPropertyName("repo")]
    public string Repo { get; set; } = "";

    /// <summary>Its pull request number in that repo</summary>
    [JsonPropertyName("number")]
    public int Number { get; set; }

    /// <summary>Its title</summary>
    [JsonPropertyName("title")]
    public string Title { get; set; } = "";

    /// <summary>Its GitHub page</summary>
    [JsonPropertyName("url")]
    public string Url { get; set; } = "";
}

/// <summary>Per-repo GitHub contribution counts for a contributor. All fields are nullable/optional — many contributors only have partial data, especially for pre-PR-workflow-era work.</summary>
public class ContributorRepoStats {
    /// <summary>Number of pull requests merged in this repo</summary>
    [JsonPropertyName("prsMerged")]
    public int? PrsMerged { get; set; }

    /// <summary>Number of formal PR reviews given in this repo</summary>
    [JsonPropertyName("reviews")]
    public int? Reviews { get; set; }
}

/// <summary>Slim version used by the /directory endpoint — just enough for the About Us page to show names and GitHub links without loading full profiles</summary>
public class ContributorDirectoryEntry {
    /// <summary>Their full name</summary>
    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    /// <summary>Their GitHub username — empty string if not set yet</summary>
    [JsonPropertyName("githubUsername")]
    public string GithubUsername { get; set; } = "";
}

/// <summary>One registered item and who it credits.</summary>
internal sealed record ContributorIndexItem(Type Type, string Name, string[] Contributors);

/// <summary>
/// Every registered problem, solver, reduction, verifier and visualization with its display name and contributors, built
/// once on first use (#456). The profile used to construct every registered item on each request to read two fields.
/// A type with no parameterless constructor is left out, as before, and so is a reduction marked
/// <see cref="NotAGeneralReductionAttribute"/> whose default instance it can't take (SipserReduceToSAT3). Any other
/// failure to build one is kept in <see cref="Failures"/> and logged once, instead of being swallowed.
/// </summary>
internal sealed class ContributorIndex {
    private static readonly Lazy<ContributorIndex> _current = new(() => new ContributorIndex(), LazyThreadSafetyMode.ExecutionAndPublication);
    private static int _logged;

    internal static ContributorIndex Current => _current.Value;

    internal IReadOnlyList<ContributorIndexItem> Problems { get; }
    internal IReadOnlyList<ContributorIndexItem> Solvers { get; }
    internal IReadOnlyList<ContributorIndexItem> Reductions { get; }
    internal IReadOnlyList<ContributorIndexItem> Verifiers { get; }
    internal IReadOnlyList<ContributorIndexItem> Visualizations { get; }

    /// <summary>The types that have a parameterless constructor but threw while being built, with what they threw.</summary>
    internal IReadOnlyList<(Type Type, Exception Error)> Failures => _failures;
    private readonly List<(Type Type, Exception Error)> _failures = new();

    private ContributorIndex() {
        Problems = Build<IProblem>(ProblemProvider.Problems.Values, p => (p.problemName, p.contributors));
        Solvers = Build<ISolver>(ProblemProvider.Solvers.Values, s => (s.solverName, s.contributors));
        Reductions = Build<IReduction>(ProblemProvider.Reductions.Values, r => (r.reductionName, r.contributors));
        Verifiers = Build<IVerifier>(ProblemProvider.Verifiers.Values, v => (v.verifierName, v.contributors));
        Visualizations = Build<IVisualization>(ProblemProvider.Visualizers.Values, v => (v.visualizationName, v.contributors));
    }

    private List<ContributorIndexItem> Build<T>(IEnumerable<Type> types, Func<T, (string Name, string[] Contributors)> read) where T : class {
        var items = new List<ContributorIndexItem>();
        foreach (Type type in types) {
            if (type.GetConstructor(Type.EmptyTypes) is null) continue;
            try {
                if (Activator.CreateInstance(type) is T instance) {
                    var (name, contributors) = read(instance);
                    items.Add(new ContributorIndexItem(type, name, contributors ?? []));
                }
            } catch (Exception) when (type.IsDefined(typeof(NotAGeneralReductionAttribute), false)) {
                // Expected: see the attribute.
            } catch (Exception ex) {
                _failures.Add((type, ex is System.Reflection.TargetInvocationException { InnerException: { } inner } ? inner : ex));
            }
        }
        return items;
    }

    /// <summary>Logs the items that couldn't be built, the first time a logger asks.</summary>
    internal static void LogFailuresOnce(ILogger? logger) {
        if (logger is null || Interlocked.Exchange(ref _logged, 1) == 1) return;
        foreach (var (type, error) in Current.Failures)
            logger.LogWarning(error, "{Type} could not be built, so contributor profiles leave it out.", type.Name);
    }
}

internal static class ContributorIndexItems {
    /// <summary>The names of the items that credit <paramref name="contributorName"/> (any case), each once, in registry order.</summary>
    internal static IEnumerable<string> NamesBy(this IEnumerable<ContributorIndexItem> items, string contributorName) =>
        items.Where(item => item.Contributors.Any(c => c.Equals(contributorName, StringComparison.OrdinalIgnoreCase)))
            .Select(item => item.Name)
            .Distinct()
            .ToList();
}

/// <summary>
/// contributorInfo.json, parsed once and read again only when the file's last-write time changes (#456), so an edit still
/// shows without a restart. Throws what reading or parsing throws; the callers decide how to answer.
/// </summary>
internal static class ContributorInfoFile {
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (DateTime Written, Dictionary<string, ContributorInfo>? Contents)> _cache = new();

    internal static Dictionary<string, ContributorInfo>? Read(string path) {
        DateTime written = System.IO.File.GetLastWriteTimeUtc(path);
        if (_cache.TryGetValue(path, out var cached) && cached.Written == written)
            return cached.Contents;
        var contents = JsonSerializer.Deserialize<Dictionary<string, ContributorInfo>>(System.IO.File.ReadAllText(path), Options);
        _cache[path] = (written, contents);
        return contents;
    }
}
