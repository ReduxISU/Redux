using System.Text.RegularExpressions;
using API.Interfaces;
using Xunit;

namespace redux_tests;
#pragma warning disable CS1591

// Guards for the text a problem shows readers (#894, #947, #958).
[Trait("Category", "Metadata")]
public class ProblemText_Tests {
    // Words that ask for the best answer, or describe checking an answer someone already has. A yes/no
    // question with a bound does neither: the first is the optimization problem, the second the verifier.
    private static readonly Regex NotADecisionQuestion = new(
        @"\b(shortest|smallest|fewest|largest|minimal|minimum)\b|\b(a|the) given (set|subset|edge|node)",
        RegexOptions.IgnoreCase);

    private static IEnumerable<(string Name, IProblem Problem)> TopLevel() =>
        MetadataReflection.TopLevelClassNames
            .Where(MetadataReflection.Instances.ContainsKey)
            .Select(name => (name, MetadataReflection.Instances[name]));

    [Fact]
    public void DecisionProblems_AskAYesNoQuestion() {
        var wrong = TopLevel()
            .Where(p => p.Problem.problemVariant == ProblemVariant.Decision)
            .SelectMany(p => new[] {
                (p.Name, Field: "problemDefinition", Text: p.Problem.problemDefinition),
                (p.Name, Field: "outputDescription", Text: p.Problem.outputDescription),
            })
            .Where(t => NotADecisionQuestion.IsMatch(t.Text))
            .Select(t => $"{t.Name}.{t.Field}: {t.Text}")
            .ToList();

        Assert.True(wrong.Count == 0,
            "These are decision problems, but their text asks for the best answer or describes the verifier:\n" +
            string.Join("\n", wrong));
    }

    [Fact]
    public void OutputDescriptions_HaveNoStraySpaces() {
        var wrong = TopLevel()
            .Where(p => p.Problem.outputDescription != p.Problem.outputDescription.Trim())
            .Select(p => p.Name)
            .ToList();
        Assert.True(wrong.Count == 0, $"outputDescription starts or ends with a space: {string.Join(", ", wrong)}");
    }
}
