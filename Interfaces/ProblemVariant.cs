using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace API.Interfaces;

/// <summary>
/// Whether a problem asks a yes/no question, for a best answer (#616), or for how many answers there are (#1131). A tag set like
/// <see cref="ProblemType"/> (see <see cref="Tags"/>): a problem declares every variant its class supports.
/// Declared, not derived: read the class, its verifier and its solver, then declare it. The API writes it
/// only as the list <c>problemVariants</c>; there is no single <c>problemVariant</c> field.
/// <para>
/// Each member's label and meaning are in its <c>[Display]</c> attribute (see <see cref="TagVocabulary"/>);
/// a member's summary adds only what a developer needs beyond that.
/// </para>
/// </summary>
[Flags]
[JsonConverter(typeof(TagJsonConverter<ProblemVariant>))]
public enum ProblemVariant {
    /// <summary>No variant has been declared for this problem yet.</summary>
    Unclassified = 0,
    /// <summary>The verifier checks a certificate against the instance's bound.</summary>
    [Display(Description = "Asks a yes-or-no question, usually against a bound in the instance (\"is there a vertex cover of size at most k?\").")]
    Decision = 1 << 0,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Description = "Asks for the best value or object (\"find the smallest vertex cover\"), with no bound in the instance.")]
    Optimization = 1 << 1,
    /// <summary>The counting version of a problem, as in the #P and #P-Complete classes (<see cref="ComplexityClass.SharpP"/>).</summary>
    [Display(Description = "Asks how many solutions there are (\"how many satisfying assignments does this formula have?\").")]
    Counting = 1 << 2,
}
