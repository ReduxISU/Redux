using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Text.RegularExpressions;
using API.Interfaces;
using Xunit;

namespace redux_tests;
#pragma warning disable CS1591

// Guards for tag labels and descriptions (#1096): every tag enum member carries its label, description and group
// in a [Display] attribute, read by TagVocabulary (Interfaces/TagVocabulary.cs). These tests keep each new enum and
// each new member following the same rules, so clients never need a label table of their own.
[Trait("Category", "Metadata")]
public class TagVocabulary_Tests {
    public static TheoryData<Type> RegisteredEnums() => new(TagVocabulary.Enums);

    // Every member except the zero "none declared" one, with its [Display] attribute (null if it has none).
    private static IEnumerable<(FieldInfo Field, DisplayAttribute? Display)> Members(Type tagEnum) =>
        tagEnum.GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => Convert.ToUInt64(f.GetValue(null)) != 0)
            .Select(f => (f, f.GetCustomAttribute<DisplayAttribute>()));

    // ── The registry ──────────────────────────────────────────────────────────

    [Fact]
    public void EveryTagSet_IsRegistered() {
        var missing = Tags.Sets.Keys.Where(t => !TagVocabulary.Enums.Contains(t)).Select(t => t.Name).ToList();
        Assert.True(missing.Count == 0,
            $"Tag sets missing from TagVocabulary.Enums: {string.Join(", ", missing)}. Add each to that list " +
            "(Interfaces/TagVocabulary.cs) and give its members [Display] descriptions.");
    }

    // The enums the Navigation list endpoints serve (Nav_Enums.cs, and VisualizationTypes in Nav_Visualizations.cs).
    // Those endpoints call Enum.GetNames on each type directly, so this list repeats them; once #931 makes the
    // endpoints read TagVocabulary.Enums, a served enum is in the registry by construction and this test can go.
    [Theory]
    [InlineData(typeof(ComplexityClass))]
    [InlineData(typeof(ProblemType))]
    [InlineData(typeof(ProblemVariant))]
    [InlineData(typeof(ReductionType))]
    [InlineData(typeof(ReductionCost))]
    [InlineData(typeof(SolverType))]
    [InlineData(typeof(SolverComplexityBucket))]
    [InlineData(typeof(VisualizationType))]
    public void EveryEnumTheNavigationEndpointsServe_IsRegistered(Type served) {
        Assert.True(TagVocabulary.Enums.Contains(served),
            $"{served.Name} is served by a Navigation endpoint but is missing from TagVocabulary.Enums " +
            "(Interfaces/TagVocabulary.cs). Add it there and give its members [Display] descriptions.");
    }

    // ── Every member ──────────────────────────────────────────────────────────

    [Theory]
    [MemberData(nameof(RegisteredEnums))]
    public void EveryMember_HasADescriptionAndALabel(Type tagEnum) {
        var failures = new List<string>();
        foreach (var option in TagVocabulary.Options(tagEnum)) {
            if (string.IsNullOrWhiteSpace(option.Description))
                failures.Add($"{tagEnum.Name}.{option.Name} has no description. Add [Display(Description = \"...\")]: " +
                    "one or two plain sentences a student browsing the site understands.");
            if (string.IsNullOrWhiteSpace(option.Label))
                failures.Add($"{tagEnum.Name}.{option.Name} has an empty label. Remove the empty Display.Name or write one.");
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    [Theory]
    [MemberData(nameof(RegisteredEnums))]
    public void NoTwoMembers_ShareALabel(Type tagEnum) {
        var clashes = TagVocabulary.Options(tagEnum)
            .GroupBy(o => o.Label, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .Select(g => $"{tagEnum.Name}: {string.Join(", ", g.Select(o => o.Name))} all read \"{g.Key}\"")
            .ToList();
        Assert.True(clashes.Count == 0,
            "Give each member its own label with [Display(Name = \"...\")]:\n" + string.Join("\n", clashes));
    }

    // NPComplete would build "NPComplete" and MIPStar "MIPStar": capitals in a row followed by a lowercase letter
    // mean an acronym leads a word, which the built label can't split, so the member must write its Name.
    [Theory]
    [MemberData(nameof(RegisteredEnums))]
    public void AcronymLedMembers_WriteTheirLabel(Type tagEnum) {
        var missing = Members(tagEnum)
            .Where(m => Regex.IsMatch(m.Field.Name, "[A-Z]{2}[a-z]") && m.Display?.GetName() == null)
            .Select(m => $"{tagEnum.Name}.{m.Field.Name} would read \"{TagVocabulary.BuiltLabel(m.Field.Name)}\". " +
                "Add [Display(Name = \"...\")] with its real label (for example \"NP-Complete\").")
            .ToList();
        Assert.True(missing.Count == 0, string.Join("\n", missing));
    }

    // A Name equal to the built label is a second copy of the same text; leaving it out keeps one source.
    [Theory]
    [MemberData(nameof(RegisteredEnums))]
    public void WrittenLabels_DifferFromTheBuiltLabel(Type tagEnum) {
        var redundant = Members(tagEnum)
            .Where(m => m.Display?.GetName() is { } name && name == TagVocabulary.BuiltLabel(m.Field.Name))
            .Select(m => $"{tagEnum.Name}.{m.Field.Name}: Display.Name \"{m.Display!.GetName()}\" is what the name builds anyway. Remove it.")
            .ToList();
        Assert.True(redundant.Count == 0, string.Join("\n", redundant));
    }

    // Groups and Order are all-or-nothing within one enum, and a group's members sit together in display order.
    [Theory]
    [MemberData(nameof(RegisteredEnums))]
    public void GroupsAndOrder_AreAllOrNothingAndGroupsStayTogether(Type tagEnum) {
        var members = Members(tagEnum).ToList();
        var ungrouped = members.Where(m => m.Display?.GetGroupName() == null).Select(m => m.Field.Name).ToList();
        Assert.True(ungrouped.Count == 0 || ungrouped.Count == members.Count,
            $"{tagEnum.Name} gives some members a GroupName but not {string.Join(", ", ungrouped)}. Add a GroupName to each.");
        var unordered = members.Where(m => m.Display?.GetOrder() == null).Select(m => m.Field.Name).ToList();
        Assert.True(unordered.Count == 0 || unordered.Count == members.Count,
            $"{tagEnum.Name} gives some members an Order but not {string.Join(", ", unordered)}. Add an Order to each.");

        var groups = TagVocabulary.Options(tagEnum).Select(o => o.Group).ToList();
        var runs = groups.Where((g, i) => i == 0 || g != groups[i - 1]).ToList();
        Assert.True(runs.Count == runs.Distinct().Count(),
            $"{tagEnum.Name}'s groups are split in display order ({string.Join(" → ", runs)}). Reorder so each group is together.");
    }

    // ── TagVocabulary itself ──────────────────────────────────────────────────

    [Theory]
    [InlineData("BruteForce", "Brute Force")]
    [InlineData("DynamicProgramming", "Dynamic Programming")]
    [InlineData("HigherPolynomial", "Higher Polynomial")]
    [InlineData("GraphD3", "Graph D3")]
    [InlineData("Logic", "Logic")]
    [InlineData("BQP", "BQP")]
    [InlineData("NPComplete", "NPComplete")]
    public void BuiltLabel_SpacesBeforeACapitalAfterALowercaseLetterOrDigit(string name, string label) {
        Assert.Equal(label, TagVocabulary.BuiltLabel(name));
    }

    [Fact]
    public void Options_LeaveOutTheZeroMemberAndUseWrittenOrBuiltLabels() {
        var solverTypes = TagVocabulary.Options(typeof(SolverType));
        Assert.DoesNotContain(solverTypes, o => o.Name == nameof(SolverType.Unclassified));
        Assert.Equal("Brute Force", solverTypes.Single(o => o.Name == nameof(SolverType.BruteForce)).Label);
        Assert.Equal("Divide and Conquer", solverTypes.Single(o => o.Name == nameof(SolverType.DivideAndConquer)).Label);
        Assert.Null(solverTypes[0].Group);
        Assert.Equal(Enum.GetNames<SolverType>().Skip(1), solverTypes.Select(o => o.Name));
    }

    // Redux_Frontend#288: classical classes first, from P up, then the quantum ones from EQP up.
    [Fact]
    public void ComplexityClass_DisplayOrderAndGroups() {
        Assert.Equal(new (string, string, string?)[] {
            ("P", "P", "Classical"),
            ("NP", "NP", "Classical"),
            ("NPComplete", "NP-Complete", "Classical"),
            ("NPHard", "NP-Hard", "Classical"),
            ("EQP", "EQP", "Quantum"),
            ("BQP", "BQP", "Quantum"),
            ("QCMA", "QCMA", "Quantum"),
            ("QMA", "QMA", "Quantum"),
            ("QIP", "QIP", "Quantum"),
            ("MIPStar", "MIP*", "Quantum"),
        }, TagVocabulary.Options(typeof(ComplexityClass)).Select(o => (o.Name, o.Label, o.Group)));
    }
}
