using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace API.Interfaces.ShortLinks;

/// <summary>
/// The short-link settings (#844), read once from configuration. Everything but the connection string has a default in
/// appsettings.json's <c>ShortLinks</c> section, and the same default here when a key is missing.
/// </summary>
public sealed class ShortLinkSettings {
    /// <summary>The connection string name (<c>ConnectionStrings:ShortLinks</c>, or <c>ConnectionStrings__ShortLinks</c> in the environment).</summary>
    public const string ConnectionStringName = "ShortLinks";
    /// <summary>The configuration key for how many days a link lasts from when it is made.</summary>
    public const string LifetimeDaysKey = "ShortLinks:LifetimeDays";
    /// <summary>The configuration key for the largest request body, in bytes, a new link may have.</summary>
    public const string MaxViewBytesKey = "ShortLinks:MaxViewBytes";
    /// <summary>The configuration key for how many links one address may make an hour; zero or less turns the limit off.</summary>
    public const string CreatesPerHourKey = "ShortLinks:CreatesPerHourPerAddress";
    /// <summary>The configuration key for how often, in minutes, expired links are deleted.</summary>
    public const string CleanupMinutesKey = "ShortLinks:CleanupMinutes";

    /// <summary>The default lifetime: about six months.</summary>
    public const double DefaultLifetimeDays = 183;
    /// <summary>The default largest request body: 1 MiB.</summary>
    public const int DefaultMaxViewBytes = 1024 * 1024;
    /// <summary>The most <see cref="MaxViewBytesKey"/> may be set to; the share endpoint's request size limit sits just above it.</summary>
    public const int MaxViewBytesCeiling = 16 * 1024 * 1024;
    /// <summary>The default number of links one address may make an hour.</summary>
    public const int DefaultCreatesPerHour = 30;
    /// <summary>The default time between deletes of expired links, in minutes.</summary>
    public const double DefaultCleanupMinutes = 60;

    /// <summary>Reads the settings from <paramref name="configuration"/>.</summary>
    public ShortLinkSettings(IConfiguration configuration) {
        string? connectionString = configuration.GetConnectionString(ConnectionStringName);
        ConnectionString = string.IsNullOrWhiteSpace(connectionString) ? null : connectionString;
        double days = configuration.GetValue<double?>(LifetimeDaysKey) ?? DefaultLifetimeDays;
        Lifetime = TimeSpan.FromDays(days > 0 ? days : DefaultLifetimeDays);
        int maxBytes = configuration.GetValue<int?>(MaxViewBytesKey) ?? DefaultMaxViewBytes;
        MaxViewBytes = maxBytes > 0 ? Math.Min(maxBytes, MaxViewBytesCeiling) : DefaultMaxViewBytes;
        int creates = configuration.GetValue<int?>(CreatesPerHourKey) ?? DefaultCreatesPerHour;
        CreatesPerHour = creates > 0 ? creates : null;
        double minutes = configuration.GetValue<double?>(CleanupMinutesKey) ?? DefaultCleanupMinutes;
        CleanupInterval = TimeSpan.FromMinutes(minutes > 0 ? minutes : DefaultCleanupMinutes);
    }

    /// <summary>The PostgreSQL connection string, or null when no database is set up (the share endpoints answer 503).</summary>
    public string? ConnectionString { get; }
    /// <summary>How long a link lasts from when it is made. Opening a link does not extend it.</summary>
    public TimeSpan Lifetime { get; }
    /// <summary>The largest request body, in bytes, of a new link.</summary>
    public int MaxViewBytes { get; }
    /// <summary>How many links one address may make an hour, or null for no limit.</summary>
    public int? CreatesPerHour { get; }
    /// <summary>The time between deletes of expired links.</summary>
    public TimeSpan CleanupInterval { get; }
}

/// <summary>Short ids and content hashes of short links (#844).</summary>
public static class ShortLinkContent {
    /// <summary>The characters of a short id: base62.</summary>
    public const string IdAlphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";
    /// <summary>The length of a short id. 62^10 is about 8 * 10^17, so ids can't be guessed by trying them in turn.</summary>
    public const int IdLength = 10;

    /// <summary>
    /// A new random short id. <see cref="RandomNumberGenerator.GetString"/> picks each character from a cryptographic
    /// source without bias.
    /// </summary>
    public static string NewId() => RandomNumberGenerator.GetString(IdAlphabet, IdLength);

    /// <summary>Whether <paramref name="id"/> has the shape of a short id, checked before asking the store.</summary>
    public static bool IsWellFormedId(string? id) =>
        id is { Length: IdLength } && id.All(c => c is >= '0' and <= '9' or >= 'A' and <= 'Z' or >= 'a' and <= 'z');

    /// <summary>
    /// The SHA-256 of <paramref name="view"/>'s <see cref="Canonical"/> JSON, which finds the same view again. Neither
    /// whitespace nor the order of an object's keys changes it; the order of an array's items does.
    /// </summary>
    public static byte[] Hash(JsonElement view) => SHA256.HashData(Canonical(view));

    /// <summary>
    /// <paramref name="element"/> as minified UTF-8 JSON with every object's keys sorted (ordinally, at every depth), so
    /// two views that differ only in key order are written the same. Arrays keep their order. Numbers are kept as they
    /// were sent (so <c>1</c> and <c>1.0</c> still differ); text is written with one escaping (so an escaped and an unescaped
    /// non-ASCII letter are the same).
    /// </summary>
    public static byte[] Canonical(JsonElement element) {
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer)) {
            WriteCanonical(writer, element);
        }
        return buffer.ToArray();
    }

    /// <summary>
    /// How many more characters <paramref name="element"/>'s numbers take when written without an exponent, as
    /// PostgreSQL's jsonb gives them back: <c>1e5</c> becomes <c>100000</c>. Never less than the real growth.
    /// </summary>
    public static long ExtraDigits(JsonElement element) => element.ValueKind switch {
        JsonValueKind.Object => element.EnumerateObject().Sum(p => ExtraDigits(p.Value)),
        JsonValueKind.Array => element.EnumerateArray().Sum(ExtraDigits),
        JsonValueKind.Number => ExponentSize(element.GetRawText()),
        _ => 0,
    };

    // The exponent without its sign: it moves the point that many places, adding at most that many zeros ("0." for a
    // negative one fits in the "e-" it replaces). Capped, so an exponent of any length can be summed safely.
    private static long ExponentSize(string number) {
        const long cap = int.MaxValue;
        int e = number.IndexOfAny(['e', 'E']);
        if (e < 0)
            return 0;
        return long.TryParse(number.AsSpan(e + 1).TrimStart("+-"), NumberStyles.None, CultureInfo.InvariantCulture, out long size)
            ? Math.Min(size, cap) : cap;
    }

    private static void WriteCanonical(Utf8JsonWriter writer, JsonElement element) {
        switch (element.ValueKind) {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var property in element.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal)) {
                    writer.WritePropertyName(property.Name);
                    WriteCanonical(writer, property.Value);
                }
                writer.WriteEndObject();
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in element.EnumerateArray())
                    WriteCanonical(writer, item);
                writer.WriteEndArray();
                break;
            default:
                element.WriteTo(writer);
                break;
        }
    }
}
