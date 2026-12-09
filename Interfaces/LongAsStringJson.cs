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

    /// <summary>Adds the modifier to <paramref name="options"/> and returns them.</summary>
    // Added to any resolver the options already have, so other modifiers on the same options keep working.
    internal static JsonSerializerOptions Apply(JsonSerializerOptions options) {
        options.TypeInfoResolver = (options.TypeInfoResolver ?? new DefaultJsonTypeInfoResolver())
            .WithAddedModifier(WriteLongsAsStrings);
        return options;
    }

    private static void WriteLongsAsStrings(JsonTypeInfo info) {
        if (info.Kind != JsonTypeInfoKind.Object || info.Type.Assembly != typeof(LongAsStringJson).Assembly) return;
        foreach (JsonPropertyInfo property in info.Properties)
            if (HoldsLongs(property.PropertyType))
                property.NumberHandling = AsString;
    }

    /// <summary>True for <c>long</c> and <c>ulong</c> (nullable too), and for a collection of them or a dictionary with them as values.</summary>
    internal static bool HoldsLongs(Type type) {
        if (IsLong(type)) return true;
        foreach (Type face in type.IsInterface ? type.GetInterfaces().Append(type) : type.GetInterfaces()) {
            if (!face.IsGenericType || face.GetGenericTypeDefinition() != typeof(IEnumerable<>)) continue;
            Type element = face.GetGenericArguments()[0];
            if (IsLong(element)) return true;
            if (element.IsGenericType && element.GetGenericTypeDefinition() == typeof(KeyValuePair<,>) && IsLong(element.GetGenericArguments()[1]))
                return true;
        }
        return false;
    }

    private static bool IsLong(Type type) {
        Type t = Nullable.GetUnderlyingType(type) ?? type;
        return t == typeof(long) || t == typeof(ulong);
    }
}
