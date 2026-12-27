using API.Interfaces;
using Xunit;

namespace redux_tests;
#pragma warning disable CS1591

// The rules a problem's declared ComplexityClass set must follow, now that a problem can declare more than one
// class (Redux#1109). Kept in one place so ComplexityClassSet_Tests (each problem's set) and
// ReductionValidity_Tests (each endpoint's P/NP class) read the same lists.
internal static class ComplexityClassRules {
    // Each "-Complete" class and the class it completes: the first already implies the second, so declaring both
    // says nothing more than the first alone.
    internal static readonly (ComplexityClass Complete, ComplexityClass Completes)[] ImpliedPairs = {
        (ComplexityClass.NPComplete, ComplexityClass.NP),
        (ComplexityClass.PComplete, ComplexityClass.P),
        (ComplexityClass.CoNPComplete, ComplexityClass.CoNP),
        (ComplexityClass.SharpPComplete, ComplexityClass.SharpP),
        (ComplexityClass.APXComplete, ComplexityClass.APX),
    };

    // The classes on the one P/NP line. P is inside NP and NP-Complete is inside NP-Hard, so any two of these are
    // either redundant (P-Complete and P) or contradictory (P and NP-Complete, unless P = NP): a problem declares at
    // most one. The NP tag means "in NP, not known to be in P or NP-Complete", so it excludes the others too.
    internal static readonly ComplexityClass[] PNpLine = {
        ComplexityClass.P, ComplexityClass.PComplete, ComplexityClass.NP, ComplexityClass.NPComplete, ComplexityClass.NPHard,
    };

    // The members of a declared set, in enum order. Unclassified is 0, so it is never in a set with another class.
    internal static List<ComplexityClass> Members(ComplexityClass declared) =>
        Enum.GetValues<ComplexityClass>().Where(c => c != ComplexityClass.Unclassified && declared.HasFlag(c)).ToList();

    // The set's one class on the P/NP line, or null if it has none (an Unclassified, quantum-only, co-NP-only or
    // #P-only problem). Assumes the set passes Problems(): with more than one, it returns the first in enum order.
    internal static ComplexityClass? PNpClass(ComplexityClass declared) =>
        Members(declared).Where(PNpLine.Contains).Select(c => (ComplexityClass?)c).FirstOrDefault();

    internal static string Label(ComplexityClass c) =>
        TagVocabulary.Options(typeof(ComplexityClass)).Single(o => o.Name == c.ToString()).Label;

    // What is wrong with a declared set, one plain-words sentence per problem found, each saying what to change.
    // Empty when the set is fine.
    internal static List<string> Problems(ComplexityClass declared) {
        var problems = new List<string>();

        foreach (var (complete, completes) in ImpliedPairs) {
            if (declared.HasFlag(complete) && declared.HasFlag(completes))
                problems.Add(
                    $"declares both {Label(complete)} and {Label(completes)}, but every {Label(complete)} problem is " +
                    $"already in {Label(completes)}. Remove ComplexityClass.{completes} and keep ComplexityClass.{complete}.");
        }

        var onLine = Members(declared).Where(PNpLine.Contains).ToList();
        if (onLine.Count > 1)
            problems.Add(
                $"declares {string.Join(" and ", onLine.Select(Label))}, but a problem can declare only one of " +
                "P, P-Complete, NP, NP-Complete and NP-Hard: P is inside NP and NP-Complete is inside NP-Hard, so " +
                "any two of them repeat each other or contradict each other. Keep the single class the literature " +
                "proves (the tightest one) and remove the others.");

        return problems;
    }
}

// Guards each problem's declared ComplexityClass set (Redux#1109). See ComplexityClassRules above for the rules.
[Trait("Category", "Metadata")]
public class ComplexityClassSet_Tests {
    // Every problem, nested helper problems included: any of them is served with its classes.
    [Fact]
    public void EveryProblem_DeclaresNoRedundantOrContradictoryClasses() {
        var failures = MetadataReflection.Instances
            .OrderBy(kv => kv.Key, StringComparer.Ordinal)
            .SelectMany(kv => ComplexityClassRules.Problems(kv.Value.complexityClass).Select(p => $"{kv.Key} {p}"))
            .ToList();

        Assert.True(failures.Count == 0,
            "Some problems' complexityClass declarations don't fit together (see Interfaces/ComplexityClass.cs):\n" +
            string.Join("\n", failures));
        Assert.True(MetadataReflection.Instances.Count > 0, "No problems were reflected, so nothing was checked.");
    }

    // ── The rules themselves, on hand-built sets ──────────────────────────────

    public static TheoryData<ComplexityClass> AllowedSets() => new() {
        ComplexityClass.NPComplete,
        ComplexityClass.P,
        ComplexityClass.BQP,
        ComplexityClass.NPHard | ComplexityClass.APXComplete,
        ComplexityClass.NPComplete | ComplexityClass.APX,
        ComplexityClass.NP | ComplexityClass.CoNP,
        ComplexityClass.NPComplete | ComplexityClass.SharpPComplete,
        ComplexityClass.CoNPComplete,
        ComplexityClass.Unclassified,
    };

    [Theory]
    [MemberData(nameof(AllowedSets))]
    public void Rules_AllowSetsThatDontRepeatOrContradict(ComplexityClass declared) {
        Assert.Empty(ComplexityClassRules.Problems(declared));
    }

    public static TheoryData<ComplexityClass, string> RejectedSets() => new() {
        { ComplexityClass.NPComplete | ComplexityClass.NP, "Remove ComplexityClass.NP and keep ComplexityClass.NPComplete" },
        { ComplexityClass.PComplete | ComplexityClass.P, "Remove ComplexityClass.P and keep ComplexityClass.PComplete" },
        { ComplexityClass.CoNPComplete | ComplexityClass.CoNP, "Remove ComplexityClass.CoNP and keep ComplexityClass.CoNPComplete" },
        { ComplexityClass.SharpPComplete | ComplexityClass.SharpP, "Remove ComplexityClass.SharpP and keep ComplexityClass.SharpPComplete" },
        { ComplexityClass.APXComplete | ComplexityClass.APX | ComplexityClass.NPHard, "Remove ComplexityClass.APX and keep ComplexityClass.APXComplete" },
        { ComplexityClass.P | ComplexityClass.NPComplete, "declares P and NP-Complete, but a problem can declare only one of" },
        { ComplexityClass.NPComplete | ComplexityClass.NPHard, "declares NP-Complete and NP-Hard, but a problem can declare only one of" },
        { ComplexityClass.P | ComplexityClass.NP, "declares P and NP, but a problem can declare only one of" },
        { ComplexityClass.NP | ComplexityClass.NPHard | ComplexityClass.CoNP, "declares NP-Hard and NP, but a problem can declare only one of" },
    };

    [Theory]
    [MemberData(nameof(RejectedSets))]
    public void Rules_RejectSetsThatRepeatOrContradictAndSayWhatToChange(ComplexityClass declared, string expected) {
        var problems = ComplexityClassRules.Problems(declared);
        Assert.Contains(problems, p => p.Contains(expected, StringComparison.Ordinal));
    }

    // NP-Complete and NP break both rules, so both are reported.
    [Fact]
    public void Rules_ReportEveryRuleASetBreaks() {
        Assert.Equal(2, ComplexityClassRules.Problems(ComplexityClass.NPComplete | ComplexityClass.NP).Count);
    }

    // Unclassified is 0, so it can't sit in a set beside a real class: OR-ing it in changes nothing.
    [Fact]
    public void Unclassified_NeverMixesWithAnotherClass() {
        Assert.Equal(ComplexityClass.P, ComplexityClass.Unclassified | ComplexityClass.P);
        Assert.Equal(new[] { "P" }, Tags.Names(ComplexityClass.Unclassified | ComplexityClass.P));
        Assert.Empty(ComplexityClassRules.Members(ComplexityClass.Unclassified));
    }

    [Fact]
    public void PNpClass_IsTheSetsOneClassOnThePNpLineOrNone() {
        Assert.Equal(ComplexityClass.NPHard, ComplexityClassRules.PNpClass(ComplexityClass.NPHard | ComplexityClass.APXComplete));
        Assert.Equal(ComplexityClass.NP, ComplexityClassRules.PNpClass(ComplexityClass.NP | ComplexityClass.CoNP));
        Assert.Equal(ComplexityClass.PComplete, ComplexityClassRules.PNpClass(ComplexityClass.PComplete));
        Assert.Null(ComplexityClassRules.PNpClass(ComplexityClass.BQP));
        Assert.Null(ComplexityClassRules.PNpClass(ComplexityClass.CoNPComplete | ComplexityClass.SharpP));
        Assert.Null(ComplexityClassRules.PNpClass(ComplexityClass.Unclassified));
    }
}
