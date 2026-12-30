using Xunit;
using Tool = ContributorStatsSync.Program;

namespace redux_tests;

// The weekly contributor PR's description says what each new person contributed.
public class ContributionSummary_Tests {
    private static Tool.SummaryItem Item(string title, string repo = "Redux") => new(repo, title, "https://x/1");

    [Fact]
    public void Summary_ListsMergedPullRequestsAndCountsCommits() {
        var text = Tool.SummaryMarkdown([new("Ada Lovelace", "ada", [Item("Redux #7: Add a solver")], 1,
            [Item("a"), Item("b"), Item("c", "Redux_GUI")], [])]);

        Assert.Contains("### [Ada Lovelace](https://github.com/ada)", text);
        Assert.Contains("1 merged pull request:\n- [Redux \\#7: Add a solver](https://x/1)\n", text);
        Assert.Contains("2 commits in Redux, 1 commit in Redux_GUI.\n", text);
    }

    [Fact]
    public void Summary_ListsCommitsWhenNoPullRequestWasMerged() {
        var text = Tool.SummaryMarkdown([new("ada", "ada", [], 0, [Item("Fix a typo")], [])]);

        Assert.Contains("1 commit in Redux, with no merged pull request:\n- [Fix a typo](https://x/1)\n", text);
    }

    [Fact]
    public void Summary_ListsCreditedFilesForANameWithNoAccount() {
        var text = Tool.SummaryMarkdown([new("Ada Lovelace", null, [], 0, [], ["Problems/A.cs"])]);

        Assert.Contains("### Ada Lovelace\n\nCredited in 1 file:\n- `Problems/A.cs`\n", text);
    }

    [Fact]
    public void Summary_SaysHowManyMoreThereAre() {
        var items = Enumerable.Range(0, 20).Select(i => Item($"PR {i}")).ToList();

        Assert.Contains("- and 5 more\n", Tool.SummaryMarkdown([new("ada", "ada", items, 25, [], [])]));
    }

    [Fact]
    public void Summary_KeepsTitlesAsPlainText() {
        var text = Tool.SummaryMarkdown([new("ada", "ada", [Item("Fixes #12 [x](y)")], 1, [], [])]);

        Assert.Contains("[Fixes \\#12 \\[x\\](y)](https://x/1)", text);
    }
}
