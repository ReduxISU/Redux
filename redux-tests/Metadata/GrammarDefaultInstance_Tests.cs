using System.Reflection;
using API.Interfaces;
using SPADE;
using Xunit;

namespace redux_tests;
#pragma warning disable CS1591

// Every problem's own grammar reads its own default instance (#1114). A grammar that rejects its default instance means
// the grammar or the instance is wrong, and the stricter SPADE 0.2.0 turned up three: DFA, NFA and Weighted Max-SAT.
[Trait("Category", "Metadata")]
public class GrammarDefaultInstance_Tests {
    // Grammars that are still plain-English descriptions rather than SPADE definition strings. Remove each one as it
    // gets a real grammar (#851); never add a problem that has a real grammar. Weighted Max-SAT's formula needs SPADE's
    // boolean formulae (ReduxISU/SPADE#53); SPADE 0.1.2 happens to accept its text, but it isn't a real grammar.
    private static readonly HashSet<string> NotYetSpade = [
        "CONVEXHULL", "DM3", "INTPROGRAMMING01", "KERNEL", "LOSSLESSDATACOMPRESSION", "MINESWEEPER", "SSSP", "SUDOKU",
        "WEIGHTEDMAXSAT",
    ];

    private static string? GrammarOf(Type problem) =>
        problem.GetField("InstanceGrammar", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) as string;

    public static TheoryData<string> ProblemsWithGrammars() {
        var data = new TheoryData<string>();
        foreach (var (_, type) in ProblemProvider.Problems.OrderBy(kv => kv.Key))
            if (GrammarOf(type) != null && !NotYetSpade.Contains(type.Name))
                data.Add(type.Name);
        return data;
    }

    [Theory]
    [MemberData(nameof(ProblemsWithGrammars))]
    public void TheGrammarReadsTheDefaultInstance(string problemName) {
        Type type = ProblemProvider.Problems.Values.Single(t => t.Name == problemName);
        var problem = (IProblem)Activator.CreateInstance(type)!;
        new StringParser(GrammarOf(type)!).parse(problem.defaultInstance);
    }

    [Fact]
    public void EveryNotYetSpadeEntryIsAProblemWithAGrammar() {
        var withGrammars = ProblemProvider.Problems.Values.Where(t => GrammarOf(t) != null).Select(t => t.Name).ToHashSet();
        Assert.Subset(withGrammars, NotYetSpade);
    }
}
