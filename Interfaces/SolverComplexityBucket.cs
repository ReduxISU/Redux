using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace API.Interfaces;

/// <summary>
/// A coarse classification of a solver's WORST-CASE growth rate, not its typical-case
/// behavior. Superseded by <see cref="ComplexityGroup"/> (#1098), which is worked out from the solver's
/// <c>timeComplexity</c> and shared with reductions; a solver's declared bucket is now read only when it has no
/// readable Big-O (see <see cref="ComplexityGroups.Of(ISolver)"/>). It stays so that solvers declaring it keep
/// compiling, and because Redux_GUI and Redux_Frontend still read its three names: a solver's
/// <c>complexityBucket</c> field and <c>/Navigation/SolverComplexityBuckets</c> are now derived from the group
/// (<see cref="ComplexityGroups.ToSolverBucket"/>). New solvers leave it out.
/// <para>
/// Several <see cref="SolverType.Backtracking"/>-tagged solvers are specifically
/// designed to run far faster than their worst-case bound on real instances (that is
/// the entire point of the pruning/bounding they do) — but this bucket intentionally
/// still reflects worst-case only, same as the existing free-text <c>complexity</c>
/// string already does. (The computed <see cref="ComplexityGroup"/> goes further: a pseudo-polynomial Big-O such as
/// <c>KnapsackDP</c>'s O(|i| * w), polynomial in the *value* of w but exponential in its *bit-length*, is
/// <see cref="ComplexityGroup.Exponential"/>, where this bucket used to say <see cref="Polynomial"/>.)
/// </para>
/// <para>
/// Each member's label and meaning are in its <c>[Display]</c> attribute (see <see cref="TagVocabulary"/>);
/// a member's summary adds only what a developer needs beyond that.
/// </para>
/// <para>
/// Each member's label and meaning are in its <c>[Display]</c> attribute (see <see cref="TagVocabulary"/>);
/// a member's summary adds only what a developer needs beyond that.
/// </para>
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<SolverComplexityBucket>))]
public enum SolverComplexityBucket {
    /// <summary>No complexity bucket has been declared for this solver yet.</summary>
    Unclassified = 0,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Description = "In the worst case, the running time grows at most like a fixed power of the input size, such as n^2 or n^3.")]
    Polynomial,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Description = "In the worst case, the running time grows exponentially with the input size, such as 2^n.")]
    Exponential,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Description = "In the worst case, the running time grows factorially with the input size (n!), as when trying every ordering.")]
    Factorial,
}
