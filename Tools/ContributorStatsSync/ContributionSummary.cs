using System.Text;
using System.Text.Json.Nodes;

namespace ContributorStatsSync;

// The "What they contributed" part of the weekly PR's description, written by --scan-only when
// --summary=path is given: for each new entry, the person's merged PRs across the org, the commits
// the scan found (listed one by one only when there is no merged PR to show), and the Problems
// files that credit them by name.
internal static partial class Program {
    // Longest list shown per person, so a prolific newcomer can't push the PR description past
    // GitHub's size limit.
    private const int SummaryListLimit = 20;

    internal sealed record SummaryItem(string Repo, string Title, string Url);

    // Login is null for a name that only came from a `contributors` list.
    internal sealed record NewContributor(
        string Name, string? Login, IReadOnlyList<SummaryItem> MergedPullRequests, int MergedPullRequestCount,
        IReadOnlyList<SummaryItem> Commits, IReadOnlyList<string> CreditedIn);

    private const string MergedPullRequestsQuery = """
        query($search: String!, $limit: Int!) {
          search(query: $search, type: ISSUE, first: $limit) {
            issueCount
            nodes { ... on PullRequest { number title url repository { name } } }
          }
        }
        """;

    // The login's newest merged PRs in the whole org, and how many there are in total.
    private static async Task<(List<SummaryItem> Shown, int Total)> MergedPullRequestsOfAsync(HttpClient http, string login) {
        var search = (await PostGraphQlAsync(http, MergedPullRequestsQuery, new JsonObject {
            ["search"] = $"org:{Owner} is:pr is:merged author:{login} sort:created-desc",
            ["limit"] = SummaryListLimit,
        }))["search"]!;
        var shown = search["nodes"]!.AsArray().Select(pr => {
            var repo = pr!["repository"]!["name"]!.GetValue<string>();
            return new SummaryItem(repo, $"{repo} #{pr["number"]!.GetValue<int>()}: {pr["title"]!.GetValue<string>()}",
                pr["url"]!.GetValue<string>());
        }).ToList();
        return (shown, search["issueCount"]!.GetValue<int>());
    }

    internal static string SummaryMarkdown(IEnumerable<NewContributor> contributors) {
        var text = new StringBuilder("## What they contributed\n");
        foreach (var person in contributors) {
            var name = EscapeMarkdown(person.Name);
            text.Append(person.Login is null ? $"\n### {name}\n\n" : $"\n### [{name}](https://github.com/{person.Login})\n\n");

            if (person.MergedPullRequestCount > 0) {
                text.Append($"{Count(person.MergedPullRequestCount, "merged pull request")}:\n");
                AppendList(text, person.MergedPullRequests.Select(Link), person.MergedPullRequestCount);
            }

            if (person.Commits.Count > 0) {
                var perRepo = person.Commits.GroupBy(commit => commit.Repo)
                    .Select(group => $"{Count(group.Count(), "commit")} in {group.Key}");
                text.Append(string.Join(", ", perRepo));
                if (person.MergedPullRequestCount > 0) {
                    text.Append(".\n\n");
                } else {
                    text.Append(", with no merged pull request:\n");
                    AppendList(text, person.Commits.Select(Link), person.Commits.Count);
                }
            }

            if (person.CreditedIn.Count > 0) {
                text.Append($"Credited in {Count(person.CreditedIn.Count, "file")}:\n");
                AppendList(text, person.CreditedIn.Select(path => $"`{path}`"), person.CreditedIn.Count);
            }
        }
        return text.ToString();
    }

    private static string Count(int count, string noun) => $"{count} {noun}{(count == 1 ? "" : "s")}";

    private static string Link(SummaryItem item) => $"[{EscapeMarkdown(item.Title)}]({item.Url})";

    private static void AppendList(StringBuilder text, IEnumerable<string> lines, int total) {
        var shown = lines.Take(SummaryListLimit).ToList();
        foreach (var line in shown) {
            text.Append($"- {line}\n");
        }
        if (total > shown.Count) {
            text.Append($"- and {total - shown.Count} more\n");
        }
        text.Append('\n');
    }

    // Titles and profile names are written by anyone, so they must stay plain text: no formatting,
    // and no "Fixes #12" that would close an issue when the weekly PR merges.
    private static string EscapeMarkdown(string text) =>
        string.Concat(text.Select(c => @"\`*_[]<>#|~".Contains(c) ? $"\\{c}" : c.ToString()));
}
