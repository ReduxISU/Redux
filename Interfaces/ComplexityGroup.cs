using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace API.Interfaces;

/// <summary>
/// How fast a solver's or a reduction's WORST-CASE running time grows: one scale for both (#1098), so the same word
/// always means the same growth. Members are ordered fastest to slowest, so ranking is a plain comparison: a smaller
/// value is faster. <see cref="Unclassified"/> is 0 and is never ranked as fastest (see
/// <c>ReductionEfficiency.IsMoreEfficient</c>).
/// <para>
/// A solver's group is not declared: it is worked out from its <see cref="ISolver.timeComplexity"/> by
/// <see cref="MathematicalFunction.ClassifyGrowth"/>, so the group and the Big-O cannot disagree. Where a solver has no
/// Big-O that can be read, its declared <see cref="SolverComplexityBucket"/> is used instead, and a reduction's group is
/// its declared <see cref="ReductionComplexityBucket"/> until reductions carry a Big-O (#1099). See
/// <see cref="ComplexityGroups"/>.
/// </para>
/// <para>
/// The member names are the option keys Redux_Frontend already uses for its Solver Complexity filter. Each member's
/// label and meaning are in its <c>[Display]</c> attribute (see <see cref="TagVocabulary"/>).
/// </para>
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<ComplexityGroup>))]
public enum ComplexityGroup {
    /// <summary>No group is known: no readable Big-O and nothing declared.</summary>
    Unclassified = 0,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Description = "In the worst case, the running time stays the same whatever the input size: O(1).")]
    Constant,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Description = "In the worst case, the running time grows with the logarithm of the input size: O(log n).")]
    Logarithmic,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Description = "In the worst case, the running time grows in proportion to the input size: O(n).")]
    Linear,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Name = "Log-linear", Description = "In the worst case, the running time grows like n times the logarithm of n for an input of size n: O(n log n).")]
    LogLinear,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Description = "In the worst case, the running time grows with the square of the input size: O(n^2).")]
    Quadratic,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Description = "In the worst case, the running time grows like a fixed power of the input size above the square, such as O(n^3).")]
    Polynomial,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Description = "In the worst case, the running time grows exponentially with the input size, such as O(2^n).")]
    Exponential,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Description = "In the worst case, the running time grows factorially with the input size, O(n!), as when trying every ordering.")]
    Factorial,
}

/// <summary>
/// Where every solver's and reduction's <see cref="ComplexityGroup"/> comes from, and the older three- and six-value
/// scales that Redux_GUI and Redux_Frontend still read, derived from it.
/// </summary>
internal static class ComplexityGroups {
    /// <summary>
    /// A solver's group: worked out from its <see cref="ISolver.timeComplexity"/> when it has one that can be read,
    /// otherwise its declared <see cref="ISolver.complexityBucket"/> (see <see cref="FallbackReason"/>).
    /// </summary>
    public static ComplexityGroup Of(ISolver solver) =>
        FallbackReason(solver) == null ? Classify(solver) : From(solver.complexityBucket);

    private static ComplexityGroup Classify(ISolver solver) => solver.timeComplexity!.ClassifyGrowth(NumberParts(solver.GetType()));

    private static readonly ConcurrentDictionary<Type, IReadOnlySet<string>> NumberPartsBySolver = new();

    /// <summary>
    /// The names of the number parts (<see cref="SizeMeasure.Number"/>) that <paramref name="solverType"/>'s problem
    /// reports for its default instance, which <see cref="MathematicalFunction.ClassifyGrowth"/> reads as values rather
    /// than sizes. None when the problem reports no measures or cannot be created.
    /// </summary>
    internal static IReadOnlySet<string> NumberParts(Type solverType) => NumberPartsBySolver.GetOrAdd(solverType, static type => {
        try {
            // The T of its ISolver<T>, as ProblemProvider.ProblemTypeOf finds it (that class is not in the library build).
            var problemType = type.GetInterfaces()
                .FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(ISolver<>))?.GetGenericArguments()[0];
            if (problemType != null && Activator.CreateInstance(problemType) is IProblem problem)
                return problem.SizeMeasures().Where(m => !m.IsCount).Select(m => m.Part).ToHashSet(StringComparer.Ordinal);
        } catch {
            // No measures to read: every name is then read as a size.
        }
        return new HashSet<string>();
    });

    /// <summary>
    /// Why <paramref name="solver"/>'s group falls back to its declared <see cref="ISolver.complexityBucket"/>, or
    /// null when it is worked out from its Big-O. A solver falls back when it declares no Big-O, when its Big-O uses
    /// notation the classifier does not read, or when it runs on the quantum service: a quantum solver's Big-O counts
    /// oracle queries or gates, not running time on a classical machine, so a group from it would be a category error.
    /// </summary>
    public static string? FallbackReason(ISolver solver) {
        if (solver.solverType.HasFlag(SolverType.Quantum))
            return "it runs on the quantum service (SolverType.Quantum): its Big-O counts queries or gates, not classical running time";
        if (solver.timeComplexity is not { } function)
            return "it declares no timeComplexity";
        try {
            Classify(solver);
            return null;
        } catch (FormatException ex) {
            return $"its timeComplexity cannot be classified ({ex.Message})";
        }
    }

    /// <summary>A reduction's group: its declared <see cref="IReduction.complexityBucket"/> on the shared scale.</summary>
    public static ComplexityGroup Of(IReduction reduction) => From(reduction.complexityBucket);

    /// <summary>A declared solver bucket on the shared scale; each of its values has a member of the same name.</summary>
    public static ComplexityGroup From(SolverComplexityBucket bucket) => bucket switch {
        SolverComplexityBucket.Polynomial => ComplexityGroup.Polynomial,
        SolverComplexityBucket.Exponential => ComplexityGroup.Exponential,
        SolverComplexityBucket.Factorial => ComplexityGroup.Factorial,
        _ => ComplexityGroup.Unclassified,
    };

    /// <summary>A declared reduction bucket on the shared scale: the same name, except Linearithmic is LogLinear.</summary>
    public static ComplexityGroup From(ReductionComplexityBucket bucket) => bucket switch {
        ReductionComplexityBucket.Constant => ComplexityGroup.Constant,
        ReductionComplexityBucket.Logarithmic => ComplexityGroup.Logarithmic,
        ReductionComplexityBucket.Linear => ComplexityGroup.Linear,
        ReductionComplexityBucket.Linearithmic => ComplexityGroup.LogLinear,
        ReductionComplexityBucket.Polynomial => ComplexityGroup.Polynomial,
        ReductionComplexityBucket.Exponential => ComplexityGroup.Exponential,
        _ => ComplexityGroup.Unclassified,
    };

    /// <summary>
    /// <paramref name="group"/> on the old three-value solver scale, which Redux_GUI's Solver Complexity filter lists
    /// by name (Polynomial, Exponential, Factorial): every group up to <see cref="ComplexityGroup.Polynomial"/> is
    /// Polynomial there. Sent as a solver's <c>complexityBucket</c> until Redux_GUI is ported (see
    /// <see cref="ComplexityGroupJson"/>).
    /// </summary>
    public static SolverComplexityBucket ToSolverBucket(ComplexityGroup group) => group switch {
        ComplexityGroup.Unclassified => SolverComplexityBucket.Unclassified,
        ComplexityGroup.Exponential => SolverComplexityBucket.Exponential,
        ComplexityGroup.Factorial => SolverComplexityBucket.Factorial,
        _ => SolverComplexityBucket.Polynomial,
    };
}

/// <summary>
/// Puts <c>complexityGroup</c>, the shared <see cref="ComplexityGroup"/> (<see cref="ComplexityGroups.Of(ISolver)"/>,
/// <see cref="ComplexityGroups.Of(IReduction)"/>), in the JSON of every solver and reduction, right after its
/// <c>complexityBucket</c>. That older field stays for Redux_GUI, whose Solver Complexity filter orders the three old
/// names: a solver's is derived from its group (<see cref="ComplexityGroups.ToSolverBucket"/>), not read from its
/// declaration, so the two fields always agree, and a reduction's is its declared value as before. Either field is
/// written even for a class that leaves the member to its interface default, which System.Text.Json would skip.
/// <para>
/// Applied by /ProblemProvider/info and problemInstance and by /Navigation/Batch/allInfo, the responses that write a
/// solver or reduction by its own class. /ProblemProvider/reduce writes the reduction through <see cref="IReduction"/>
/// and is left as it was.
/// </para>
/// </summary>
internal static class ComplexityGroupJson {
    /// <summary>Adds the modifier to <paramref name="options"/> and returns them.</summary>
    // Added to any resolver the options already have, so other modifiers on the same options keep working.
    internal static JsonSerializerOptions Apply(JsonSerializerOptions options) {
        options.TypeInfoResolver = (options.TypeInfoResolver ?? new DefaultJsonTypeInfoResolver())
            .WithAddedModifier(AddComplexityGroup);
        return options;
    }

    private static void AddComplexityGroup(JsonTypeInfo info) {
        if (info.Kind != JsonTypeInfoKind.Object) return;
        bool isSolver = typeof(ISolver).IsAssignableFrom(info.Type);
        if (!isSolver && !typeof(IReduction).IsAssignableFrom(info.Type)) return;
        if (info.Properties.Any(p => p.Name == "complexityGroup")) return;

        int bucket = IndexOf(info, "complexityBucket");
        if (isSolver) {
            var derived = info.CreateJsonPropertyInfo(typeof(SolverComplexityBucket), "complexityBucket");
            derived.Get = o => ComplexityGroups.ToSolverBucket(ComplexityGroups.Of((ISolver)o));
            if (bucket >= 0) info.Properties[bucket] = derived;
            else info.Properties.Add(derived);
        } else if (bucket < 0) {
            var declared = info.CreateJsonPropertyInfo(typeof(ReductionComplexityBucket), "complexityBucket");
            declared.Get = o => ((IReduction)o).complexityBucket;
            info.Properties.Add(declared);
        }

        var group = info.CreateJsonPropertyInfo(typeof(ComplexityGroup), "complexityGroup");
        group.Get = isSolver ? o => ComplexityGroups.Of((ISolver)o) : o => ComplexityGroups.Of((IReduction)o);
        info.Properties.Insert(IndexOf(info, "complexityBucket") + 1, group);
    }

    private static int IndexOf(JsonTypeInfo info, string name) {
        for (int i = 0; i < info.Properties.Count; i++)
            if (info.Properties[i].Name == name) return i;
        return -1;
    }
}
