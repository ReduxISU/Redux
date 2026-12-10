using Microsoft.AspNetCore.Mvc;
using System.Text.Json;
using API.Interfaces;

// className -> declared SolverType and computed ComplexityGroup wire values. Built the same way as
// ComplexityClassCatalog/ReductionCostCatalog (Nav_Problems.cs / Nav_Reductions.cs): iterate
// ProblemProvider.Solvers, Activator.CreateInstance per-type try/catch, read the declared
// property off the constructed ISolver. Deliberately checks `is ISolver` (the non-generic
// interface), NOT `is ISolver<T>` like SolverNavigationData.Build() below does -- that generic
// check would silently skip a solver that implements only non-generic ISolver. One
// solver with a throwing/missing default constructor must not take down the whole catalog.
internal static class SolverTypeCatalog {
    // Every declared tag, in enum order, and the deprecated single value (the first of them, Tags.First).
    internal static readonly Lazy<Dictionary<string, List<string>>> SolverTypesByClassName = new(BuildSolverTypes);
    internal static readonly Lazy<Dictionary<string, string>> SolverTypeByClassName = new(() =>
        SolverTypesByClassName.Value.ToDictionary(kv => kv.Key, kv => kv.Value[0], StringComparer.OrdinalIgnoreCase));
    // Each solver's group (ComplexityGroups.Of: from its Big-O, else its declared bucket), and the same group on the
    // old three-value scale (ComplexityGroups.ToSolverBucket), which is what a solver's complexityBucket field sends.
    internal static readonly Lazy<Dictionary<string, string>> ComplexityGroupByClassName = new(BuildComplexityGroup);
    internal static readonly Lazy<Dictionary<string, string>> ComplexityBucketByClassName = new(() =>
        ComplexityGroupByClassName.Value.ToDictionary(
            kv => kv.Key, kv => ComplexityGroups.ToSolverBucket(Enum.Parse<ComplexityGroup>(kv.Value)).ToString(), StringComparer.OrdinalIgnoreCase));
    internal static readonly Lazy<Dictionary<string, string>> ComplexityByClassName = new(BuildComplexity);

    private static Dictionary<string, List<string>> BuildSolverTypes() {
        var result = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (_, type) in ProblemProvider.Solvers) {
            try {
                if (Activator.CreateInstance(type) is ISolver instance)
                    result[type.Name] = Tags.Names(instance.solverType);
            } catch {
                // Skip a solver that can't be default-constructed instead of failing the whole
                // catalog. It falls back to Unclassified at the call site.
            }
        }
        return result;
    }

    private static Dictionary<string, string> BuildComplexityGroup() {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (_, type) in ProblemProvider.Solvers) {
            try {
                if (Activator.CreateInstance(type) is ISolver instance)
                    result[type.Name] = ComplexityGroups.Of(instance).ToString();
            } catch {
                // Skip a solver that can't be default-constructed instead of failing the whole
                // catalog. It falls back to Unclassified at the call site.
            }
        }
        return result;
    }

    private static Dictionary<string, string> BuildComplexity() {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (_, type) in ProblemProvider.Solvers) {
            try {
                // The "O(...)" framing belongs here, not on MathematicalFunction itself —
                // this dictionary is specifically a Big-O display, not the function's own string form.
                if (Activator.CreateInstance(type) is ISolver instance)
                    result[type.Name] = instance.timeComplexity is { } c ? $"O({c.Function}){c.Description}" : "";
            } catch {
                // Skip a solver that can't be default-constructed instead of failing the whole
                // catalog. It falls back to "" (empty) at the call site.
            }
        }
        return result;
    }
}

internal static class SolverNavigationData {
    // Build once from reflected solver types so navigation doesn't depend on
    // on-disk source layout. Mirrors VerifierNavigationData (see Nav_Verifiers.cs).
    internal static readonly List<NavigationEntry> Entries =
        InterfaceNavigationData.Build(ProblemProvider.Solvers, typeof(ISolver<>));

    internal static List<string> FindWithoutExtension(string? problemName, string? problemTypePrefix) =>
        InterfaceNavigationData.FindWithoutExtension(Entries, problemName, problemTypePrefix);
}

// Get all Solvers for a specific problem (Refactored)
[ApiController]
[Route("Navigation/[controller]")]
[Tags("- Navigation (Solvers)")]
#pragma warning disable CS1591

public class Problem_SolversRefactorController : ControllerBase {
#pragma warning restore CS1591

    string NOT_FOUND_ERR_SOLVER = "entered a solver that does not exist";

    ///<summary>Returns all solvers available for a given problem </summary>
    ///<param name="chosenProblem" example="SAT3">Problem name</param>
    ///<param name="problemType" example="NPC">Problem type (optional; ignored — problem names are unique across complexity classes)</param>
    ///<response code="200">Returns string array of solvers</response>

    [ProducesResponseType(typeof(string[]), 200)]
    [HttpGet]
    public String getDefault([FromQuery] string chosenProblem, [FromQuery] string? problemType = null) {
        var options = new JsonSerializerOptions { WriteIndented = true };

        List<string> subFilesList = SolverNavigationData.FindWithoutExtension(chosenProblem, problemType);
        return subFilesList.Count > 0
            ? JsonSerializer.Serialize(subFilesList, options)
            : JsonSerializer.Serialize(NOT_FOUND_ERR_SOLVER, options);
    }
}
