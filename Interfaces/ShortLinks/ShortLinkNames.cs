using System.Text.Json;

namespace API.Interfaces.ShortLinks;

/// <summary>
/// Checks that a view to share names a real problem, solver, verifier and reduction (#844), so a link can't be made for
/// something this API doesn't have. The instance is never checked: a broken instance is still worth sharing, for a bug
/// report. Names are matched without regard to case, as the rest of the API does.
/// <para>
/// The two frontends name things in their own ways, and both are accepted:
/// <list type="bullet">
/// <item><c>problem</c>: a problem's class name (<c>SAT3</c>, Redux_GUI) or its display name (<c>3SAT</c>, Redux_Frontend).</item>
/// <item><c>solver</c>, <c>verifier</c>, <c>reduction</c>: a class name.</item>
/// <item><c>reductionType</c> (Redux_GUI): a reduction's class name, or a chain of them joined by <c>-</c>.</item>
/// </list>
/// Other keys, such as <c>reduceTo</c> and <c>viz</c>, are kept but not checked.
/// </para>
/// </summary>
public static class ShortLinkNames {
    // Built on first use: it constructs every problem once to read its display name, like the navigation catalogs.
    private static readonly Lazy<HashSet<string>> ProblemNames = new(BuildProblemNames);

    /// <summary>What names something this API doesn't have, or null when every name in <paramref name="view"/> is known.</summary>
    public static string? Unknown(JsonElement view) {
        if (Text(view, "problem") is { } problem && !ProblemNames.Value.Contains(problem.Trim()))
            return $"\"problem\" is \"{problem}\", which is not a problem this server has.";
        foreach (var (key, known, what) in new[] {
            ("solver", ProblemProvider.Solvers, "solver"),
            ("verifier", ProblemProvider.Verifiers, "verifier"),
            ("reduction", ProblemProvider.Reductions, "reduction"),
        }) {
            if (Text(view, key) is { } name && !known.ContainsKey(name.Trim().ToLowerInvariant()))
                return $"\"{key}\" is \"{name}\", which is not a {what} this server has.";
        }
        if (Text(view, "reductionType") is { } chain) {
            foreach (string step in chain.Split('-')) {
                if (!ProblemProvider.Reductions.ContainsKey(step.Trim().ToLowerInvariant()))
                    return $"\"reductionType\" is \"{chain}\", and \"{step}\" in it is not a reduction this server has.";
            }
        }
        return null;
    }

    // The value at `key` when it is non-empty text. A missing, empty or non-text value is left alone: the frontends
    // leave out what they don't use, and the problem key's own shape is checked before this.
    private static string? Text(JsonElement view, string key) =>
        view.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 0 } text
            && !string.IsNullOrWhiteSpace(text) ? text : null;

    private static HashSet<string> BuildProblemNames() {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in ProblemNavigationData.Entries) {
            names.Add(entry.className);
            if (!ProblemProvider.Problems.TryGetValue(entry.className.ToLowerInvariant(), out var type))
                continue;
            try {
                if (Activator.CreateInstance(type) is IProblem instance && !string.IsNullOrWhiteSpace(instance.problemName))
                    names.Add(instance.problemName.Trim());
            } catch {
                // A problem that can't be default-constructed is still known by its class name.
            }
        }
        return names;
    }
}
