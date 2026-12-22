/// <summary>
/// The bios the weekly contributor scan (Tools/ContributorStatsSync, #565) writes into a new contributorInfo.json entry.
/// They tell the reviewer of the scan's PR what still needs filling in, so the API never shows them to visitors (#1139).
/// The scan tool compiles this same file, so the text it writes and the text the API hides can't drift apart.
/// </summary>
internal static class ContributorPlaceholderBio {
    /// <summary>Written for a GitHub account that has committed but has no entry yet.</summary>
    internal const string ForNewAccount =
        "Auto-detected by the contributor stats sync workflow (#565) -- bio, education, and major not yet filled in.";

    /// <summary>Written for a name credited in a contributors list that has no entry yet.</summary>
    internal const string ForCreditedName =
        "Auto-detected by the contributor stats sync workflow from a contributors list -- "
        + "bio, education, and major not yet filled in.";

    /// <summary>True for a bio the scan wrote and no person has replaced yet.</summary>
    internal static bool Is(string? bio) => bio == ForNewAccount || bio == ForCreditedName;
}
