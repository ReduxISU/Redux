using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace API.Interfaces;

/// <summary>
/// A coarse classification of how long a reduction's <c>reduce()</c> takes to RUN, in
/// worst-case Big-O of input instance size. Declared, not derived: reductions have no evaluable Big-O yet (#1099).
/// <para>
/// The reduction's group on the scale shared with solvers, <see cref="ComplexityGroup"/>, is this value under the same
/// name, except <see cref="Linearithmic"/>, which is <see cref="ComplexityGroup.LogLinear"/> there
/// (<see cref="ComplexityGroups.From(ReductionComplexityBucket)"/>). Ranking and the API's <c>complexityGroup</c> field
/// use that group; the <c>complexityBucket</c> field still sends this value for Redux_GUI and Redux_Frontend.
/// </para>
/// <para>
/// Deliberately distinct from <see cref="ReductionCost"/>, which classifies how much
/// bigger the produced instance is rather than how long producing it takes. The two
/// usually track each other (you cannot emit an O(n^2)-sized instance in less than
/// O(n^2) time) but they are not the same axis, and a reduction may spend more time
/// than its output size suggests — e.g. searching for a structure it then discards.
/// This is also distinct from the pre-existing free-text <c>complexity</c> string some
/// reduction classes carry: that is unstructured commentary with no closed vocabulary,
/// so it cannot be compared or ranked. This enum can.
/// </para>
/// <para>
/// Members are ordered fastest-to-slowest, as <see cref="ComplexityGroup"/>'s are, which ranking "most efficient"
/// compares. <see cref="Unclassified"/> is 0 and must be excluded from ranking rather than treated as fastest — see
/// <c>ReductionEfficiency.IsMoreEfficient</c>.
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
[JsonConverter(typeof(JsonStringEnumConverter<ReductionComplexityBucket>))]
public enum ReductionComplexityBucket {
    /// <summary>No complexity bucket has been declared for this reduction yet.</summary>
    Unclassified = 0,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Description = "In the worst case, building the new instance takes the same time whatever the input size: O(1).")]
    Constant,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Description = "In the worst case, building the new instance takes time that grows with the logarithm of the input size: O(log n).")]
    Logarithmic,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Description = "In the worst case, building the new instance takes time in proportion to the input size: O(n).")]
    Linear,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Description = "In the worst case, building the new instance takes time proportional to n log n for an input of size n: O(n log n).")]
    Linearithmic,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Description = "In the worst case, building the new instance takes time that grows like a fixed power of the input size above 1: O(n^k) for some k > 1.")]
    Polynomial,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Description = "In the worst case, building the new instance takes time that grows exponentially with the input size.")]
    Exponential,
}
