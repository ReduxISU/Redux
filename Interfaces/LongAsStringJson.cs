using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace API.Interfaces;

/// <summary>
/// Writes every 64-bit integer of Redux's own types as a JSON string (#1034): a <c>long</c> member, a list of them, or
/// a dictionary's values. JavaScript reads JSON numbers as doubles, which round past 2^53, so a browser would read a
/// large weight or capacity wrong. The pictures already send such numbers as strings; this keeps the problem objects
/// (<c>problemInstance</c>, <c>info</c>, <c>reduce</c>) in step, for every problem, without each one marking its
/// fields. Smaller integer types (<c>int</c>) are exact in JavaScript and stay numbers.
/// </summary>
internal static class LongAsStringJson {
    private const JsonNumberHandling AsString = JsonNumberHandling.WriteAsString | JsonNumberHandling.AllowReadingFromString;

    /// <summary>
    /// Adds the modifier to <paramref name="options"/> and returns them. It changes the types <paramref name="ours"/>
    /// accepts, Redux's own by default; a test passes its own types.
    /// </summary>
    // Added to any resolver the options already have, so other modifiers on the same options keep working.
    internal static JsonSerializerOptions Apply(JsonSerializerOptions options, Func<Type, bool>? ours = null) {
        Func<Type, bool> isOurs = ours ?? (type => type.Assembly == typeof(LongAsStringJson).Assembly);
        options.TypeInfoResolver = (options.TypeInfoResolver ?? new DefaultJsonTypeInfoResolver())
            .WithAddedModifier(info => WriteLongsAsStrings(info, isOurs));
        return options;
    }

    private static void WriteLongsAsStrings(JsonTypeInfo info, Func<Type, bool> ours) {
        if (info.Kind != JsonTypeInfoKind.Object || !ours(info.Type)) return;
        foreach (JsonPropertyInfo property in info.Properties)
            if (HoldsLongs(property.PropertyType))
                property.NumberHandling = AsString;
    }

    /// <summary>
    /// True for <c>long</c> and <c>ulong</c> (nullable too), for a collection of them, and for a dictionary with them as
    /// values. Only a real dictionary counts for the last: a list of key-value pairs is written as objects with Key and
    /// Value, which a number setting on the list can't reach, and setting it there makes serialization throw.
    /// </summary>
    internal static bool HoldsLongs(Type type) {
        if (IsLong(type)) return true;
        foreach (Type face in Interfaces(type)) {
            if (!face.IsGenericType) continue;
            Type definition = face.GetGenericTypeDefinition();
            Type[] arguments = face.GetGenericArguments();
            if (definition == typeof(IEnumerable<>) && IsLong(arguments[0])) return true;
            if ((definition == typeof(IDictionary<,>) || definition == typeof(IReadOnlyDictionary<,>)) && IsLong(arguments[1]))
                return true;
        }
        return false;
    }

    // The interfaces a type implements, and the type itself when it is one.
    private static IEnumerable<Type> Interfaces(Type type) =>
        type.IsInterface ? type.GetInterfaces().Append(type) : type.GetInterfaces();

    private static bool IsLong(Type type) {
        Type t = Nullable.GetUnderlyingType(type) ?? type;
        return t == typeof(long) || t == typeof(ulong);
    }
}
