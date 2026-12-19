using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Text.RegularExpressions;

namespace API.Interfaces;

/// <summary>One choosable value of a tag enum, as a person reads it (see <see cref="TagVocabulary"/>).</summary>
/// <param name="Name">The member name, which is the value the API sends (<c>"NPComplete"</c>).</param>
/// <param name="Label">The display label (<c>"NP-Complete"</c>).</param>
/// <param name="Description">What the value means, in one or two plain sentences.</param>
/// <param name="Group">The group the value is shown under (<c>"Classical"</c>), or null for an enum without groups.</param>
internal sealed record TagOption(string Name, string Label, string Description, string? Group);

/// <summary>
/// The one source of every tag value's label, description, group and order (#1096): each tag enum member carries
/// them in a standard <see cref="DisplayAttribute"/>, and this class reads them, for every enum alike.
/// <list type="bullet">
/// <item><c>Description</c> is required on every member except the zero "none declared" one
/// (<c>Unclassified</c>, <c>Unimplemented</c>), which is not a choice.</item>
/// <item><c>Name</c> is the label, written only where <see cref="BuiltLabel"/> gets it wrong
/// (<c>NPComplete</c> → "NP-Complete", <c>DivideAndConquer</c> → "Divide and Conquer").</item>
/// <item><c>GroupName</c> is the group, on an enum whose values are shown in groups.</item>
/// <item>Display order is value order, unless the enum sets <c>Order</c> on its members
/// (<see cref="ComplexityClass"/> does, and says why).</item>
/// </list>
/// TagVocabulary_Tests checks every enum in <see cref="Enums"/> follows these rules.
/// </summary>
internal static partial class TagVocabulary {
    /// <summary>
    /// Every tag enum: the single list that clients are served labels from (<c>GET /Navigation/TagVocabulary</c>). A new
    /// tag enum goes here; TagVocabulary_Tests fails until it does if it is a tag set (<see cref="Tags.Sets"/>), and
    /// TagVocabulary_Endpoint_Tests if a Navigation list serves its names.
    /// </summary>
    internal static readonly IReadOnlyList<Type> Enums = [
        typeof(ProblemType),
        typeof(ProblemVariant),
        typeof(ComplexityClass),
        typeof(SolverType),
        typeof(ComplexityGroup),
        typeof(ReductionType),
        typeof(ReductionCost),
        typeof(VisualizationType),
    ];

    /// <summary>
    /// Tag enums replaced by a registered one, each with its replacement. Each stays only because an older client
    /// still reads its names: <see cref="SolverComplexityBucket"/>'s bare list (<c>/Navigation/SolverComplexityBuckets</c>)
    /// is read by Redux_Frontend until it reads <see cref="ComplexityGroup"/> from <c>/Navigation/TagVocabulary</c>
    /// (Redux_Frontend#354). Every name of a superseded enum is a name in its replacement, so its labels are found
    /// there (TagVocabulary_Endpoint_Tests checks it). Delete an entry, and its list endpoint, once nothing reads them.
    /// </summary>
    internal static readonly IReadOnlyDictionary<Type, Type> Superseded = new Dictionary<Type, Type> {
        [typeof(SolverComplexityBucket)] = typeof(ComplexityGroup),
    };

    private static readonly ConcurrentDictionary<(Type, bool), IReadOnlyList<TagOption>> _options = new();

    /// <summary>
    /// The choosable values of <paramref name="tagEnum"/>, in display order, without the zero "none declared"
    /// member. A member missing its description gets an empty one here; TagVocabulary_Tests is what rejects it.
    /// An enum whose zero member is a real value, not "none declared" (<see cref="JSON_Objects.GadgetKind"/>), passes
    /// <paramref name="zeroIsNone"/> false to keep it.
    /// </summary>
    internal static IReadOnlyList<TagOption> Options(Type tagEnum, bool zeroIsNone = true) =>
        _options.GetOrAdd((tagEnum, zeroIsNone), key => key.Item1.GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(f => (Field: f, Value: Convert.ToUInt64(f.GetValue(null)), Display: f.GetCustomAttribute<DisplayAttribute>()))
            .Where(m => m.Value != 0 || !key.Item2)
            .OrderBy(m => m.Display?.GetOrder() ?? int.MaxValue)
            .ThenBy(m => m.Value)
            .Select(m => new TagOption(
                m.Field.Name,
                m.Display?.GetName() ?? BuiltLabel(m.Field.Name),
                m.Display?.GetDescription() ?? "",
                m.Display?.GetGroupName()))
            .ToList());

    /// <summary>
    /// The label a member gets without a <c>Name</c>: a space before every capital that follows a lowercase letter
    /// or a digit (<c>BruteForce</c> → "Brute Force"). Capitals in a row stay together, so an acronym-led name
    /// such as <c>NPComplete</c> needs a written <c>Name</c>.
    /// </summary>
    internal static string BuiltLabel(string memberName) => WordStart().Replace(memberName, " ");

    [GeneratedRegex("(?<=[a-z0-9])(?=[A-Z])")]
    private static partial Regex WordStart();
}
