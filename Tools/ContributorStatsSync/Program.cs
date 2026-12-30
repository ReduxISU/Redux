using System.Net;
using System.Net.Http.Headers;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Octokit;

namespace ContributorStatsSync;

// Keeps wwwroot/contributorInfo.json's reduxStats/reduxGuiStats in sync with GitHub (see issues
// #565 and #613). Two explicit modes, exactly one required:
//
//   --scan-only    (weekly job) auto-detects new GitHub identities committing to either repo that
//                  aren't tracked yet, and names credited in a `contributors` list that have no
//                  entry, and writes them as stub entries with zeroed counts, for a human to
//                  review. No counting happens here. --summary=path also writes what each new
//                  person contributed, for the PR description (ContributionSummary.cs).
//   --counts-only  (release build) fills prsMerged/reviews for every contributor who already has
//                  a githubUsername, by scanning every PR of each repo once through the GraphQL
//                  API -- a handful of requests total. (Per-contributor Search API calls took
//                  ~9 minutes because of Search's rate limit, far too slow for a release build.)
//                  The same pass also writes "otherContributions": the person's merged PRs in
//                  every non-fork, non-archived ReduxISU repo, grouped by the area each PR mostly
//                  touched (API/core code, each frontend, other repos' code, tests, CI, docs).
//                  Problem work is left out, since the profile already lists it from code
//                  `contributors` lists. Rules are in OtherContributions.cs. The counts stay
//                  Redux + Redux_GUI only.
//
// Counts are kept at zero in the committed file on purpose: they go stale the moment they're
// written and would make the weekly PR noisy, so they are only filled in at release time by the
// docker workflow, and a test fails if non-zero counts get committed. otherContributions is
// handled the same way: never in the committed file, a test fails if it is. Commit counts and
// PRs-opened counts are deliberately not tracked -- PRs merged and PRs reviewed are what the
// About Us page displays.
//
// Identity resolution stays human-curated on purpose (see #564's audit): this tool never
// merges two GitHub logins into one contributor on its own -- a person who has used more than
// one account gets the extras listed by hand in "otherGithubUsernames", which the scan then
// treats as already known and the counts combine -- and it never overwrites an existing entry's
// name, email, education, major, or bio -- only its stats objects and otherContributions, plus
// githubUsername for a brand new entry. Updates are applied node-by-node on the parsed JSON tree (not by
// round-tripping the whole file through a POCO) specifically so untouched entries keep their
// exact original key order and formatting -- a run that only changes a handful of contributors
// produces a diff touching only those contributors, not a full-file reformat.
internal static partial class Program {
    private const string Owner = "ReduxISU";
    private const string ReduxRepo = "Redux";
    private const string GuiRepo = "Redux_GUI";
    private const string FrontendRepo = "Redux_Frontend";

    // Bots and the bulk-import/admin account from repo setup -- not real contributors to track.
    private static readonly HashSet<string> ExcludedLogins = new(StringComparer.OrdinalIgnoreCase) {
        "dependabot[bot]",
        "github-actions[bot]",
        "copilot-swe-agent[bot]",
        "copilot-pull-request-reviewer[bot]",
        "copilot-pull-request-reviewer",
        "Copilot",
        "ReduxISU",
        "ReduxISU-archived",
    };

    private static bool IsExcluded(string login) =>
        ExcludedLogins.Contains(login) || login.EndsWith("[bot]", StringComparison.OrdinalIgnoreCase);

    private static async Task<int> Main(string[] args) {
        var dryRun = args.Contains("--dry-run");
        var scanOnly = args.Contains("--scan-only");
        var countsOnly = args.Contains("--counts-only");
        if (scanOnly == countsOnly) {
            Console.Error.WriteLine("""
                Specify exactly one mode:
                  --scan-only    find new contributors and add them as stub entries with zeroed counts
                  --counts-only  fill PRs-merged/reviewed counts for existing contributors (GraphQL)
                Optional: --dry-run (compute and print, write nothing), --only=login1,login2 (with
                --counts-only), --summary=path (with --scan-only: write what each new contributor
                did, as Markdown), and a path to contributorInfo.json (default wwwroot/contributorInfo.json).
                """);
            return 1;
        }

        var onlyArg = args.FirstOrDefault(a => a.StartsWith("--only=", StringComparison.Ordinal));
        var onlyLogins = onlyArg is null
            ? null
            : onlyArg["--only=".Length..]
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var summaryPath = args.FirstOrDefault(a => a.StartsWith("--summary=", StringComparison.Ordinal))?["--summary=".Length..];

        var jsonPath = args.FirstOrDefault(a => !a.StartsWith("--", StringComparison.Ordinal))
            ?? Path.Combine("wwwroot", "contributorInfo.json");

        var token = Environment.GetEnvironmentVariable("GITHUB_TOKEN") ?? Environment.GetEnvironmentVariable("GH_TOKEN");
        if (string.IsNullOrWhiteSpace(token)) {
            Console.Error.WriteLine("No GITHUB_TOKEN or GH_TOKEN environment variable set.");
            return 1;
        }

        var github = new GitHubClient(new Octokit.ProductHeaderValue("Redux-ContributorStatsSync")) {
            Credentials = new Credentials(token),
        };

        using var http = new HttpClient { BaseAddress = new Uri("https://api.github.com/") };
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Redux-ContributorStatsSync");
        http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        http.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");

        Console.WriteLine($"Loading {jsonPath}...");
        var root = JsonNode.Parse(await File.ReadAllTextAsync(jsonPath))!.AsObject();

        var knownLoginToName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, entry) in root) {
            foreach (var login in LoginsOf(entry)) {
                knownLoginToName[login] = name;
            }
        }

        var newEntryNames = new List<string>();
        var commitsByLogin = new Dictionary<string, List<SummaryItem>>(StringComparer.OrdinalIgnoreCase);

        if (scanOnly) {
            Console.WriteLine("Scanning commit history for contributors not yet tracked...");
            var unresolvedEmails = new List<(string Repo, string Email)>();

            foreach (var repo in new[] { ReduxRepo, GuiRepo }) {
                var seenThisRepo = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                await foreach (var commit in EnumerateCommitsAsync(github, repo)) {
                    var login = commit.Author?.Login;
                    if (login is null) {
                        var email = commit.Commit?.Author?.Email;
                        if (!string.IsNullOrWhiteSpace(email)) {
                            unresolvedEmails.Add((repo, email));
                        }
                        continue;
                    }

                    if (!commitsByLogin.TryGetValue(login, out var commits)) {
                        commitsByLogin[login] = commits = [];
                    }
                    commits.Add(new SummaryItem(repo, commit.Commit!.Message.Split('\n')[0].Trim(), commit.HtmlUrl));

                    if (IsExcluded(login) || knownLoginToName.ContainsKey(login) || !seenThisRepo.Add(login)) {
                        continue;
                    }

                    Console.WriteLine($"  New contributor found: {login} (via {repo})");
                    var displayName = await ResolveDisplayNameAsync(github, login);
                    var entryKey = displayName ?? login;

                    if (root.ContainsKey(entryKey)) {
                        Console.WriteLine(
                            $"    Skipping -- an entry named \"{entryKey}\" already exists (possible name "
                            + "collision with a different GitHub account; needs a human to sort out).");
                        continue;
                    }

                    root[entryKey] = new JsonObject {
                        ["email"] = "",
                        ["education"] = "",
                        ["major"] = "",
                        ["bio"] = "Auto-detected by the contributor stats sync workflow (#565) -- "
                            + "bio, education, and major not yet filled in.",
                        ["githubUsername"] = login,
                        ["reduxStats"] = StatsToNode(default),
                        ["reduxGuiStats"] = StatsToNode(default),
                    };
                    knownLoginToName[login] = entryKey;
                    newEntryNames.Add(entryKey);
                }
            }

            if (unresolvedEmails.Count > 0) {
                Console.WriteLine(
                    $"  {unresolvedEmails.Count} commit(s) have an author email that doesn't resolve to a "
                    + "GitHub account -- skipped, since stats can't be computed without a login:");
                foreach (var group in unresolvedEmails.Distinct().GroupBy(x => x.Email)) {
                    Console.WriteLine($"    {group.Key} ({string.Join(", ", group.Select(g => g.Repo).Distinct())})");
                }
            }
        }

        if (scanOnly) {
            var creditedFiles = CreditedFiles(jsonPath);
            AddCreditedNames(root, creditedFiles.Keys, newEntryNames);

            // Leave the file untouched when nobody new turned up, so the weekly job has no diff
            // and opens no PR.
            if (newEntryNames.Count == 0) {
                Console.WriteLine("No new contributors found -- file left unchanged.");
                return 0;
            }

            if (summaryPath is not null) {
                var newContributors = new List<NewContributor>();
                foreach (var name in newEntryNames) {
                    var login = LoginsOf(root[name]).FirstOrDefault();
                    var (merged, mergedCount) = login is null ? ([], 0) : await MergedPullRequestsOfAsync(http, login);
                    newContributors.Add(new NewContributor(name, login, merged, mergedCount,
                        login is null ? [] : commitsByLogin[login], creditedFiles.GetValueOrDefault(name) ?? []));
                }
                var summary = SummaryMarkdown(newContributors);
                Console.WriteLine(summary);
                if (!dryRun) {
                    await File.WriteAllTextAsync(summaryPath, summary);
                }
            }
            return await FinishAsync(jsonPath, root, newEntryNames, dryRun);
        }

        // Counts are filled per contributor, not per login, so someone with more than one GitHub
        // account gets one combined count.
        var namesToProcess = new List<string>();
        foreach (var login in onlyLogins ?? knownLoginToName.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase)) {
            if (!knownLoginToName.TryGetValue(login, out var name)) {
                Console.WriteLine($"  Skipping {login} -- not found in contributorInfo.json.");
            } else if (!namesToProcess.Contains(name)) {
                namesToProcess.Add(name);
            }
        }

        Console.WriteLine($"Computing stats for {namesToProcess.Count} contributor(s)...");
        // Every scan finishes before any entry is touched, so a failed scan throws here and
        // never leaves a half-filled file behind. Redux and Redux_GUI give the counts; every org
        // repo (those two included) gives otherContributions.
        var repos = await OrgReposAsync(github);
        Console.WriteLine($"  Repos: {string.Join(", ", repos)}");
        var scans = new Dictionary<string, RepoScan>();
        foreach (var repo in repos) {
            scans[repo] = await ScanRepoAsync(http, repo);
        }
        var reduxScan = scans.GetValueOrDefault(ReduxRepo) ?? new RepoScan();
        var guiScan = scans.GetValueOrDefault(GuiRepo) ?? new RepoScan();
        Console.WriteLine($"  Scanned {scans.Values.Sum(scan => scan.PullRequestCount)} pull request(s) "
            + $"in {GraphQlRequestCount} GraphQL request(s).");

        foreach (var name in namesToProcess) {
            var entry = root[name]!.AsObject();
            var logins = LoginsOf(entry);
            Console.WriteLine($"  {name} ({string.Join(", ", logins)})");
            entry["reduxStats"] = StatsToNode(reduxScan.StatsFor(logins));
            entry["reduxGuiStats"] = StatsToNode(guiScan.StatsFor(logins));
            entry["otherContributions"] = OtherContributionsNode(scans.Values
                .SelectMany(scan => scan.Merged)
                .Where(pr => logins.Contains(pr.Author, StringComparer.OrdinalIgnoreCase)));
        }

        return await FinishAsync(jsonPath, root, newEntryNames, dryRun);
    }

    // A problem can credit someone whose commits don't lead to that name (a different GitHub
    // profile name, or an email with no account), so the credited names are added too. They have
    // no GitHub login: the person reviewing the weekly PR merges them with any new account entry.
    private static void AddCreditedNames(JsonObject root, IEnumerable<string> creditedNames, List<string> newEntryNames) {
        var known = root.Select(kv => kv.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var name in creditedNames) {
            if (!known.Add(name)) {
                continue;
            }

            Console.WriteLine($"  New credited name found: {name}");
            root[name] = new JsonObject {
                ["email"] = "",
                ["education"] = "",
                ["major"] = "",
                ["bio"] = "Auto-detected by the contributor stats sync workflow from a contributors list -- "
                    + "bio, education, and major not yet filled in.",
                ["githubUsername"] = "",
                ["reduxStats"] = StatsToNode(default),
                ["reduxGuiStats"] = StatsToNode(default),
            };
            newEntryNames.Add(name);
        }
    }

    // Every name credited under Problems, with the files (paths from the repo root) crediting it.
    private static Dictionary<string, List<string>> CreditedFiles(string jsonPath) {
        var repoRoot = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetFullPath(jsonPath)))!;
        var credited = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in Directory.EnumerateFiles(Path.Combine(repoRoot, "Problems"), "*.cs", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)) {
            foreach (var name in CreditedNames(File.ReadAllText(file)).Distinct(StringComparer.OrdinalIgnoreCase)) {
                if (!credited.TryGetValue(name, out var files)) {
                    credited[name] = files = [];
                }
                files.Add(Path.GetRelativePath(repoRoot, file).Replace('\\', '/'));
            }
        }
        return credited;
    }

    // The strings in a `contributors` declaration, leaving out anything that isn't one person's
    // full name (placeholders like "TODO"). Every way the codebase writes the list is read: an
    // initializer (`{ get; } = { "A B" }`, `= new string[] { "A B" }`), an expression body
    // (`=> new[] { "A B" }`), and a collection expression (`= ["A B"]`, `=> ["A B"]`).
    internal static IEnumerable<string> CreditedNames(string source) =>
        ContributorsDeclaration().Matches(source)
            .SelectMany(declaration => QuotedString().Matches(declaration.Groups["names"].Value))
            .Select(quoted => quoted.Groups[1].Value.Trim())
            .Where(name => name != "Author Unknown"
                && name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length >= 2
                && !name.Contains(',') && !name.Contains('&'));

    // Both groups are named "names"; .NET keeps the captures of the one that matched.
    [GeneratedRegex(@"\bcontributors\s*(?:\{[^}]*\}\s*)?=>?\s*(?:(?:new[^{]*)?\{(?<names>[^}]*)\}|\[(?<names>[^\]]*)\])")]
    private static partial Regex ContributorsDeclaration();

    [GeneratedRegex("\"([^\"]*)\"")]
    private static partial Regex QuotedString();

    private static async Task<int> FinishAsync(string jsonPath, JsonObject root, List<string> newEntryNames, bool dryRun) {
        var entries = $"{newEntryNames.Count} new entr{(newEntryNames.Count == 1 ? "y" : "ies")}";
        if (dryRun) {
            Console.WriteLine($"Dry run -- not writing the file. {entries} would be added:");
            foreach (var name in newEntryNames) {
                Console.WriteLine($"  {name}");
            }
            return 0;
        }

        await SaveAsync(jsonPath, root);
        Console.WriteLine($"Wrote {jsonPath}. {entries} added.");
        return 0;
    }

    // Every repo of the org the token can see, minus forks (someone else's code, e.g.
    // quantumsolver) and archived repos, sorted so runs are repeatable.
    private static async Task<List<string>> OrgReposAsync(GitHubClient github) {
        var repos = await github.Repository.GetAllForOrg(Owner);
        return repos.Where(repo => !repo.Fork && !repo.Archived)
            .Select(repo => repo.Name)
            .Order(StringComparer.Ordinal)
            .ToList();
    }

    private static async IAsyncEnumerable<GitHubCommit> EnumerateCommitsAsync(GitHubClient github, string repo) {
        const int pageSize = 100;
        var page = 1;
        while (true) {
            var options = new ApiOptions { PageSize = pageSize, PageCount = 1, StartPage = page };
            var commits = await github.Repository.Commit.GetAll(Owner, repo, options);
            foreach (var commit in commits) {
                yield return commit;
            }
            if (commits.Count < pageSize) {
                yield break;
            }
            page++;
        }
    }

    private static async Task<string?> ResolveDisplayNameAsync(GitHubClient github, string login) {
        try {
            var user = await github.User.Get(login);
            return string.IsNullOrWhiteSpace(user.Name) ? null : user.Name;
        } catch (NotFoundException) {
            return null;
        }
    }

    // An entry's GitHub accounts: githubUsername plus any extra accounts the same person has used,
    // listed by hand in otherGithubUsernames. The tool never adds to that list itself -- deciding
    // that two accounts are one person stays a human call (see #564).
    private static List<string> LoginsOf(JsonNode? entry) {
        var logins = new List<string>();
        var primary = entry?["githubUsername"]?.GetValue<string>();
        if (!string.IsNullOrWhiteSpace(primary)) {
            logins.Add(primary);
        }
        if (entry?["otherGithubUsernames"] is JsonArray others) {
            foreach (var other in others) {
                var login = other?.GetValue<string>();
                if (!string.IsNullOrWhiteSpace(login) && !logins.Contains(login, StringComparer.OrdinalIgnoreCase)) {
                    logins.Add(login);
                }
            }
        }
        return logins;
    }

    private readonly record struct RepoStats(int PrsMerged, int Reviews);

    private static JsonObject StatsToNode(RepoStats stats) => new() {
        ["prsMerged"] = stats.PrsMerged,
        ["reviews"] = stats.Reviews,
    };

    private sealed class RepoScan {
        public int PullRequestCount { get; set; }
        // Every merged PR with a known author that isn't problem work, for otherContributions.
        public List<MergedPullRequest> Merged { get; } = [];
        public Dictionary<string, int> PrsMerged { get; } = new(StringComparer.OrdinalIgnoreCase);
        // PR numbers each login reviewed, kept as sets so a PR reviewed from two accounts of the
        // same person still counts once.
        public Dictionary<string, HashSet<int>> ReviewedPrs { get; } = new(StringComparer.OrdinalIgnoreCase);

        public RepoStats StatsFor(IEnumerable<string> logins) {
            var prsMerged = 0;
            var reviewed = new HashSet<int>();
            foreach (var login in logins) {
                prsMerged += PrsMerged.GetValueOrDefault(login);
                if (ReviewedPrs.TryGetValue(login, out var prs)) {
                    reviewed.UnionWith(prs);
                }
            }
            return new RepoStats(prsMerged, reviewed.Count);
        }
    }

    private static int GraphQlRequestCount;

    private const string PullRequestsQuery = """
        query($owner: String!, $repo: String!, $cursor: String) {
          repository(owner: $owner, name: $repo) {
            pullRequests(first: 100, after: $cursor, states: [OPEN, CLOSED, MERGED]) {
              pageInfo { hasNextPage endCursor }
              nodes {
                number
                title
                url
                merged
                mergedAt
                author { login }
                files(first: 100) {
                  pageInfo { hasNextPage endCursor }
                  nodes { path }
                }
                reviews(first: 100) {
                  pageInfo { hasNextPage endCursor }
                  nodes { author { login } }
                }
              }
            }
          }
        }
        """;

    private const string MoreReviewsQuery = """
        query($owner: String!, $repo: String!, $number: Int!, $cursor: String) {
          repository(owner: $owner, name: $repo) {
            pullRequest(number: $number) {
              reviews(first: 100, after: $cursor) {
                pageInfo { hasNextPage endCursor }
                nodes { author { login } }
              }
            }
          }
        }
        """;

    private const string MoreFilesQuery = """
        query($owner: String!, $repo: String!, $number: Int!, $cursor: String) {
          repository(owner: $owner, name: $repo) {
            pullRequest(number: $number) {
              files(first: 100, after: $cursor) {
                pageInfo { hasNextPage endCursor }
                nodes { path }
              }
            }
          }
        }
        """;

    // Every changed file of a PR: the first page (from the PR query), then each further page that
    // nextPage fetches from the cursor before it, until GitHub says there are no more. A PR past
    // 100 files (Redux #945 has 158) would otherwise be sorted by its first 100 only. files is null
    // on the rare PR whose diff GitHub can't load; that, or a null later page, ends the list.
    internal static async Task<List<string>> AllFilePathsAsync(JsonNode? files, Func<string?, Task<JsonNode?>> nextPage) {
        var paths = new List<string>();
        while (files is not null) {
            paths.AddRange(files["nodes"]?.AsArray().Select(file => file!["path"]!.GetValue<string>()) ?? []);
            if (files["pageInfo"]?["hasNextPage"]?.GetValue<bool>() != true) {
                break;
            }
            files = await nextPage(files["pageInfo"]!["endCursor"]?.GetValue<string>());
        }
        return paths;
    }

    // One pass over every PR of the repo. A PR counts as "reviewed" by a login once, no matter how
    // many reviews that login left on it -- same as the Search API's reviewed-by: qualifier, which
    // returns PRs rather than individual reviews.
    private static async Task<RepoScan> ScanRepoAsync(HttpClient http, string repo) {
        var scan = new RepoScan();
        string? cursor = null;
        while (true) {
            var data = await PostGraphQlAsync(http, PullRequestsQuery, new JsonObject {
                ["owner"] = Owner,
                ["repo"] = repo,
                ["cursor"] = cursor,
            });
            var connection = data["repository"]!["pullRequests"]!;

            foreach (var pr in connection["nodes"]!.AsArray()) {
                scan.PullRequestCount++;
                var number = pr!["number"]!.GetValue<int>();
                var author = pr["author"]?["login"]?.GetValue<string>();

                if (author is not null && pr["merged"]!.GetValue<bool>()) {
                    scan.PrsMerged[author] = scan.PrsMerged.GetValueOrDefault(author) + 1;

                    var paths = await AllFilePathsAsync(pr["files"], async filesCursor =>
                        (await PostGraphQlAsync(http, MoreFilesQuery, new JsonObject {
                            ["owner"] = Owner,
                            ["repo"] = repo,
                            ["number"] = number,
                            ["cursor"] = filesCursor,
                        }))["repository"]?["pullRequest"]?["files"]);
                    var area = AreaOfPullRequest(repo, paths);
                    if (area is not null) {
                        scan.Merged.Add(new MergedPullRequest(repo, number, pr["title"]!.GetValue<string>(),
                            pr["url"]!.GetValue<string>(), pr["mergedAt"]!.GetValue<DateTimeOffset>(), author, area));
                    }
                }

                var reviewers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var reviews = pr["reviews"]!;
                CollectReviewers(reviews["nodes"]!.AsArray(), reviewers);

                // Past 100 reviews on one PR: keep paging so a heavily-reviewed PR isn't undercounted.
                var more = reviews["pageInfo"]!["hasNextPage"]!.GetValue<bool>();
                var reviewCursor = reviews["pageInfo"]!["endCursor"]?.GetValue<string>();
                while (more) {
                    var extra = (await PostGraphQlAsync(http, MoreReviewsQuery, new JsonObject {
                        ["owner"] = Owner,
                        ["repo"] = repo,
                        ["number"] = number,
                        ["cursor"] = reviewCursor,
                    }))["repository"]!["pullRequest"]!["reviews"]!;
                    CollectReviewers(extra["nodes"]!.AsArray(), reviewers);
                    more = extra["pageInfo"]!["hasNextPage"]!.GetValue<bool>();
                    reviewCursor = extra["pageInfo"]!["endCursor"]?.GetValue<string>();
                }

                foreach (var reviewer in reviewers) {
                    if (!scan.ReviewedPrs.TryGetValue(reviewer, out var prs)) {
                        scan.ReviewedPrs[reviewer] = prs = new HashSet<int>();
                    }
                    prs.Add(number);
                }
            }

            if (!connection["pageInfo"]!["hasNextPage"]!.GetValue<bool>()) {
                return scan;
            }
            cursor = connection["pageInfo"]!["endCursor"]!.GetValue<string>();
        }
    }

    // Reviews by deleted ("ghost") accounts come back with a null author -- no login to credit.
    private static void CollectReviewers(JsonArray reviews, HashSet<string> reviewers) {
        foreach (var review in reviews) {
            var login = review?["author"]?["login"]?.GetValue<string>();
            if (login is not null) {
                reviewers.Add(login);
            }
        }
    }

    // Throws on any HTTP failure, rate limit, or GraphQL "errors" entry (which GitHub returns
    // inside a 200) so the caller can never write a file built from partial data.
    private static async Task<JsonNode> PostGraphQlAsync(HttpClient http, string query, JsonObject variables) {
        GraphQlRequestCount++;
        var body = new JsonObject { ["query"] = query, ["variables"] = variables };
        using var content = new StringContent(body.ToJsonString(), System.Text.Encoding.UTF8, "application/json");
        using var response = await http.PostAsync("graphql", content);
        var text = await response.Content.ReadAsStringAsync();

        if (response.StatusCode is HttpStatusCode.Forbidden or (HttpStatusCode)429) {
            throw new InvalidOperationException(
                $"GitHub GraphQL request was rate limited (HTTP {(int)response.StatusCode}); "
                + $"retry in about {GetRetryDelay(response).TotalSeconds:F0}s. Response: {text}");
        }
        if (!response.IsSuccessStatusCode) {
            throw new InvalidOperationException($"GitHub GraphQL request failed (HTTP {(int)response.StatusCode}): {text}");
        }

        var json = JsonNode.Parse(text)!;
        if (json["errors"] is JsonArray errors && errors.Count > 0) {
            throw new InvalidOperationException($"GitHub GraphQL returned errors: {errors.ToJsonString()}");
        }
        return json["data"] ?? throw new InvalidOperationException("GitHub GraphQL response had no data.");
    }

    private static TimeSpan GetRetryDelay(HttpResponseMessage response) {
        if (response.Headers.TryGetValues("Retry-After", out var retryValues)
            && int.TryParse(retryValues.FirstOrDefault(), out var retrySeconds)) {
            return TimeSpan.FromSeconds(retrySeconds + 1);
        }

        if (response.Headers.TryGetValues("X-RateLimit-Reset", out var resetValues)
            && long.TryParse(resetValues.FirstOrDefault(), out var resetEpoch)) {
            var delay = DateTimeOffset.FromUnixTimeSeconds(resetEpoch) - DateTimeOffset.UtcNow + TimeSpan.FromSeconds(2);
            return delay > TimeSpan.Zero ? delay : TimeSpan.FromSeconds(5);
        }

        return TimeSpan.FromSeconds(30);
    }

    // Default encoder hex-escapes anything outside plain ASCII (accented names, em dashes,
    // even embedded quotes) -- UnsafeRelaxedJsonEscaping keeps the file readable/editable by
    // a human, matching how it already reads before this tool ever touches it.
    private static readonly JsonSerializerOptions SerializerOptions = new() {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    // Stats sub-objects are written compact/single-line to match the hand-curated style
    // established in #564/#566, so a diff shows one line per changed stat block, not four.
    private static readonly Regex StatsObjectPattern =
        new(@"\{(\s*\n\s*""prsMerged"":.*?)\n\s*\}", RegexOptions.Singleline | RegexOptions.Compiled);

    // String arrays (otherGithubUsernames, legacyContributions) are hand-written on one line as
    // well; without this, every save would spread them over several lines and the weekly PR would
    // reformat entries it didn't otherwise touch.
    private static readonly Regex StringArrayPattern =
        new(@"\[\s*\n((?:\s*""(?:[^""\\]|\\.)*"",?\s*\n)+)\s*\]", RegexOptions.Compiled);
    private static readonly Regex JsonStringPattern = new(@"""(?:[^""\\]|\\.)*""", RegexOptions.Compiled);

    private static async Task SaveAsync(string path, JsonObject root) {
        var json = root.ToJsonString(SerializerOptions);
        json = StatsObjectPattern.Replace(json, m => {
            var parts = m.Groups[1].Value.Trim('\n', '\r').Split('\n').Select(p => p.Trim().TrimEnd(','));
            return "{ " + string.Join(", ", parts) + " }";
        });
        json = StringArrayPattern.Replace(json, m =>
            "[" + string.Join(", ", JsonStringPattern.Matches(m.Groups[1].Value).Select(s => s.Value)) + "]");
        await File.WriteAllTextAsync(path, json + "\n");
    }
}
