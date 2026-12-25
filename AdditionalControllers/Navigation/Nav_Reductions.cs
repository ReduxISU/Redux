using Microsoft.AspNetCore.Mvc;
using System.Text.Json;
using API.Interfaces;
using API.Problems.P.P_SPSP.Solvers;

// Reflection-derived reduction graph and the endpoint that exposes it.
// Replaces the prior filesystem-walking controllers (All_Reductions,
// NPC_Reductions, Problem_Reductions[Refactor], PossibleReductions[Refactor],
// Reverse_Reductions). Type system is the source of truth; the map shape
// matches how consumers (LLM or GUI) traverse reductions.
//
// ReductionGraphData is also the backing store for the legacy
// NPC_NavGraph/availableReductions and NPC_NavGraph/reductionPath
// sub-endpoints (see Nav_Problems.cs) so views cannot drift.

// className -> declared ReductionCost's wire value. Built the same way as
// ComplexityClassCatalog (Nav_Problems.cs): iterate ProblemProvider.Reductions,
// Activator.CreateInstance per-type try/catch, read instance.cost.ToString() off the
// constructed IReduction. One reduction with a throwing/missing default constructor
// must not take down the whole catalog.
internal static class ReductionCostCatalog {
    internal static readonly Lazy<Dictionary<string, string>> ByClassName = new(Build);

    private static Dictionary<string, string> Build() {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (_, type) in ProblemProvider.Reductions) {
            try {
                if (Activator.CreateInstance(type) is IReduction instance)
                    result[type.Name] = instance.cost.ToString();
            } catch {
                // Skip a reduction that can't be default-constructed instead of failing
                // the whole catalog. It falls back to Unclassified at the call site
                // (ReductionGraphData.Build).
            }
        }
        return result;
    }
}

// className -> declared ReductionType / ReductionComplexityBucket wire values. Same
// build shape as ReductionCostCatalog above (issue #376).
internal static class ReductionTypeCatalog {
    // Every declared tag, in enum order, and the deprecated single value (the first of them, Tags.First).
    internal static readonly Lazy<Dictionary<string, List<string>>> ReductionTypesByClassName = new(BuildReductionTypes);
    internal static readonly Lazy<Dictionary<string, string>> ReductionTypeByClassName = new(() =>
        ReductionTypesByClassName.Value.ToDictionary(kv => kv.Key, kv => kv.Value[0], StringComparer.OrdinalIgnoreCase));
    internal static readonly Lazy<Dictionary<string, string>> ComplexityBucketByClassName = new(BuildComplexityBucket);
    // The declared bucket on the scale shared with solvers (ComplexityGroups.From), derived from the one above.
    internal static readonly Lazy<Dictionary<string, string>> ComplexityGroupByClassName = new(() =>
        ComplexityBucketByClassName.Value.ToDictionary(
            kv => kv.Key, kv => ComplexityGroups.From(Enum.Parse<ReductionComplexityBucket>(kv.Value)).ToString(), StringComparer.OrdinalIgnoreCase));
    internal static readonly Lazy<Dictionary<string, string>> ComplexityByClassName = new(BuildComplexity);
    internal static readonly Lazy<Dictionary<string, string>> NameByClassName = new(BuildName);

    private static Dictionary<string, List<string>> BuildReductionTypes() {
        var result = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (_, type) in ProblemProvider.Reductions) {
            try {
                if (Activator.CreateInstance(type) is IReduction instance)
                    result[type.Name] = Tags.Names(instance.reductionType);
            } catch {
                // Skip a reduction that can't be default-constructed instead of failing
                // the whole catalog. It falls back to Unclassified at the call site.
            }
        }
        return result;
    }

    private static Dictionary<string, string> BuildComplexityBucket() {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (_, type) in ProblemProvider.Reductions) {
            try {
                if (Activator.CreateInstance(type) is IReduction instance)
                    result[type.Name] = instance.complexityBucket.ToString();
            } catch {
                // Skip a reduction that can't be default-constructed instead of failing
                // the whole catalog. It falls back to Unclassified at the call site.
            }
        }
        return result;
    }

    // reductionName is a required (non-defaulted) IReduction member -- every
    // successfully-constructed reduction declares one -- so unlike the other fields in
    // this class there's no "Unclassified" fallback to fall back to; DeclaredReductionName
    // (below) falls back to the class name itself for a reduction that couldn't be
    // constructed at all.
    private static Dictionary<string, string> BuildName() {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (_, type) in ProblemProvider.Reductions) {
            try {
                if (Activator.CreateInstance(type) is IReduction instance)
                    result[type.Name] = instance.reductionName;
            } catch {
                // Skip a reduction that can't be default-constructed instead of failing
                // the whole catalog. It falls back to the class name at the call site.
            }
        }
        return result;
    }

    // `complexity` is deliberately NOT part of IReduction (see ReductionCost.cs's own
    // doc comment: it's "the pre-existing ad-hoc `complexity` string field some
    // reduction classes already carry", a free-text Big-O note, not a closed
    // vocabulary like cost/reductionType/complexityBucket) -- so it's read via
    // reflection on the concrete type rather than through the interface, same
    // ad-hoc-ness the property itself has on each class.
    private static Dictionary<string, string> BuildComplexity() {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (_, type) in ProblemProvider.Reductions) {
            try {
                if (Activator.CreateInstance(type) is IReduction instance) {
                    var property = type.GetProperty("complexity");
                    result[type.Name] = property?.GetValue(instance) as string ?? "";
                }
            } catch {
                // Skip a reduction that can't be default-constructed instead of failing
                // the whole catalog. It falls back to "" (empty) at the call site.
            }
        }
        return result;
    }
}

// Top-level so Swagger emits "$ref": "#/components/schemas/ReductionEdge".
// Must not be nested inside ReductionGraphData — the CLR names nested types
// with '+' (e.g. "ReductionGraphData+Edge"), which is not a valid JSON pointer
// character and causes a Swagger UI resolver error.

/// <summary>
/// A reduction graph edge, representing a reduction from one problem type to another.
/// </summary>

public class ReductionEdge {
    /// <summary>The name of the class implementing the reduction.</summary>
    /// <example>KarpVertexCoverToSetCover</example>
    public string className { get; set; } = "";
    /// <summary>The reduction's declared human-readable name (<see cref="IReduction.reductionName"/>). Falls back to <see cref="className"/> if the reduction couldn't be constructed to read its declared name.</summary>
    /// <example>Karp Reduction: Vertex Cover to Set Cover</example>
    public string reductionName { get; set; } = "";
    /// <summary>The HTTP method and relative path that performs the reduction.</summary>
    /// <example>POST /ProblemProvider/reduce?reduction=KarpVertexCoverToSetCover</example>
    public string endpoint { get; set; } = "";
    /// <summary>The input problem type for this reduction.</summary>
    /// <example>VERTEXCOVER</example>
    public string inputType { get; set; } = "";
    /// <summary>The output problem type this reduction produces.</summary>
    /// <example>SETCOVER</example>
    public string outputType { get; set; } = "";
    /// <summary>Deprecated: the first of <see cref="fromComplexities"/>, kept until Redux_GUI and Redux_Frontend read the list (Redux#1109). The declared <see cref="ComplexityClass"/> wire value of <see cref="inputType"/>. Additive field for Phase 7 faceting; purely informational here.</summary>
    /// <example>NPComplete</example>
    public string fromComplexity { get; set; } = "";
    /// <summary>Every declared <see cref="ComplexityClass"/> wire value of <see cref="inputType"/>, in the enum's declared order (Redux#1109).</summary>
    /// <example>["NPComplete"]</example>
    public List<string> fromComplexities { get; set; } = new();
    /// <summary>Deprecated: the first of <see cref="toComplexities"/>, kept until Redux_GUI and Redux_Frontend read the list (Redux#1109). The declared <see cref="ComplexityClass"/> wire value of <see cref="outputType"/>. Additive field for Phase 7 faceting; purely informational here.</summary>
    /// <example>NPComplete</example>
    public string toComplexity { get; set; } = "";
    /// <summary>Every declared <see cref="ComplexityClass"/> wire value of <see cref="outputType"/>, in the enum's declared order (Redux#1109).</summary>
    /// <example>["NPComplete"]</example>
    public List<string> toComplexities { get; set; } = new();
    /// <summary>The declared <see cref="ReductionCost"/> wire value: how much this reduction blows up instance size (output vs input). Already-stringified, same enum-as-int mitigation as <see cref="fromComplexity"/>/<see cref="toComplexity"/>.</summary>
    /// <example>Linear</example>
    public string cost { get; set; } = "";
    /// <summary>Deprecated: the first of <see cref="reductionTypes"/>, kept until Redux_GUI and Redux_Frontend read the list (#914). The declared <see cref="ReductionType"/> wire value: the Garey &amp; Johnson proof technique this reduction uses. Additive field for issue #376; purely informational here.</summary>
    /// <example>ComponentDesign</example>
    public string reductionType { get; set; } = "";
    /// <summary>Every declared <see cref="ReductionType"/> wire value, in the enum's declared order (#914).</summary>
    /// <example>["ComponentDesign"]</example>
    public List<string> reductionTypes { get; set; } = new();
    /// <summary>The declared <see cref="ReductionComplexityBucket"/> wire value: how long this reduction takes to run, in worst-case Big-O of input instance size. Additive field for issue #376; purely informational here. Kept for Redux_GUI and Redux_Frontend until they read <see cref="complexityGroup"/>.</summary>
    /// <example>Polynomial</example>
    public string complexityBucket { get; set; } = "";
    /// <summary>The same running time as <see cref="complexityBucket"/>, on the <see cref="ComplexityGroup"/> scale shared with solvers (#1098): the same name, except Linearithmic is LogLinear. Its labels and descriptions are in /Navigation/TagVocabulary.</summary>
    /// <example>Polynomial</example>
    public string complexityGroup { get; set; } = "";
}

// Same top-level-not-nested requirement as ReductionEdge above (see its comment) —
// these back ReductionGraphData.WeightedPathBetween's result and must $ref-resolve
// in Swagger too.

/// <summary>
/// A single hop in a weighted-shortest-path reduction route.
/// </summary>
public class ReductionPathHop {
    /// <summary>The source problem of this hop (class name).</summary>
    public string from { get; set; } = "";
    /// <summary>The destination problem of this hop (class name).</summary>
    public string to { get; set; } = "";
    /// <summary>The reduction class name used for this hop — the cheapest (by declared ReductionCost) of any parallel edges between from and to.</summary>
    public string className { get; set; } = "";
    /// <summary>The declared ReductionCost wire value of the chosen edge (e.g. "Linear").</summary>
    public string cost { get; set; } = "";
}

/// <summary>
/// The result of a weighted-shortest-path search between two problems in the
/// reduction graph.
/// </summary>
public class ReductionPathResult {
    /// <summary>True if a path exists between source and target.</summary>
    public bool found { get; set; }
    /// <summary>Problem class names along the path, source first, target last. Empty if not found.</summary>
    public List<string> nodes { get; set; } = new();
    /// <summary>The hops making up the path, in order. Empty if not found.</summary>
    public List<ReductionPathHop> hops { get; set; } = new();
}

/// <summary>
/// Represents a reduction graph data structure as a dictionary of dictionaries.
/// </summary>
public static class ReductionGraphData {
    // Alias so existing internal usages (Build, PathBetween, etc.) keep
    // compiling unchanged while the public API surface uses ReductionEdge.
    internal class Edge : ReductionEdge { }

    // from -> to -> [edges]. Keys are canonical IProblem class names
    // (e.g. "SAT3", "CLIQUE"). Built once at process start.
    /// <summary>
    /// A static dictionary of reduction edges organized by source, destination
    /// and having a list of possible reductions for a given source/destination.
    /// </summary>
    public static readonly Dictionary<string, Dictionary<string, List<ReductionEdge>>> Graph = Build();

    // Reads the declared ComplexityClass set off a problem type, per-type try/catch so a
    // throwing/missing default constructor degrades to Unclassified instead of
    // failing the whole graph. Backed by ComplexityClassCatalog (Nav_Problems.cs) so
    // this can never disagree with the Navigation/*Problems* endpoints. The single
    // value is the first of the list (Tags.First).
    private static List<string> DeclaredComplexities(Type problemType) =>
        ComplexityClassCatalog.AllByClassName.Value.TryGetValue(problemType.Name, out var classes)
            ? classes
            : new List<string> { nameof(API.Interfaces.ComplexityClass.Unclassified) };

    private static string DeclaredCost(string className) =>
        ReductionCostCatalog.ByClassName.Value.TryGetValue(className, out var cost)
            ? cost
            : nameof(API.Interfaces.ReductionCost.Unclassified);

    private static string DeclaredReductionName(string className) =>
        ReductionTypeCatalog.NameByClassName.Value.TryGetValue(className, out var name) && !string.IsNullOrEmpty(name)
            ? name
            : className;

    private static string DeclaredReductionType(string className) =>
        ReductionTypeCatalog.ReductionTypeByClassName.Value.TryGetValue(className, out var reductionType)
            ? reductionType
            : nameof(API.Interfaces.ReductionType.Unclassified);

    private static List<string> DeclaredReductionTypes(string className) =>
        ReductionTypeCatalog.ReductionTypesByClassName.Value.TryGetValue(className, out var reductionTypes)
            ? reductionTypes
            : new List<string> { nameof(API.Interfaces.ReductionType.Unclassified) };

    private static string DeclaredComplexityBucket(string className) =>
        ReductionTypeCatalog.ComplexityBucketByClassName.Value.TryGetValue(className, out var bucket)
            ? bucket
            : nameof(API.Interfaces.ReductionComplexityBucket.Unclassified);

    private static string ComplexityGroupOf(string className) =>
        ReductionTypeCatalog.ComplexityGroupByClassName.Value.TryGetValue(className, out var group)
            ? group
            : nameof(ComplexityGroup.Unclassified);

    // Ascending rank for sorting parallel edges (same from->to pair, multiple reduction
    // classes) most-efficient-first, so a caller that just takes edges[0] gets the most
    // efficient *declared* reduction automatically (issue #376). Primary key is
    // complexityGroup (running time), cost (output blow-up) breaks ties — same rule as
    // ReductionEfficiency.IsMoreEfficient (Interfaces/ReductionEfficiency.cs), just
    // applied to the already-stringified DTO fields here instead of raw IReduction
    // instances. Unclassified sorts last on both axes — an undeclared value is not
    // evidence of being fast/cheap. This only orders parallel edges between a single
    // (from, to) pair; it is intentionally NOT a re-weighting of PathBetween's BFS
    // (which is unweighted, by hop count only) — a weighted, cheapest-multi-hop
    // PathBetween is a deferred follow-up phase, not in scope here.
    // ComplexityGroup's members are ordered fastest to slowest, so its value is the rank; Unclassified (0) goes last.
    private static int ComplexityGroupRank(string group) =>
        Enum.TryParse<ComplexityGroup>(group, out var value) && value != ComplexityGroup.Unclassified ? (int)value : int.MaxValue;

    private static readonly Dictionary<string, int> CostRank = new(StringComparer.OrdinalIgnoreCase) {
        [nameof(API.Interfaces.ReductionCost.Linear)] = 0,
        [nameof(API.Interfaces.ReductionCost.Quadratic)] = 1,
        [nameof(API.Interfaces.ReductionCost.Cubic)] = 2,
        [nameof(API.Interfaces.ReductionCost.HigherPolynomial)] = 3,
        [nameof(API.Interfaces.ReductionCost.Unclassified)] = 4,
    };

    private static Dictionary<string, Dictionary<string, List<ReductionEdge>>> Build() {
        var graph = new Dictionary<string, Dictionary<string, List<ReductionEdge>>>();
        foreach (var (_, type) in ProblemProvider.Reductions) {
            var generic = type.GetInterfaces()
                .FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IReduction<,>));
            if (generic == null) continue;

            // Some reductions (e.g. SipserReduceToSAT3) are solution-mapping companions to
            // another reduction, not general A->B reductions valid for any A instance --
            // [NotAGeneralReduction] (Interfaces/ReductionInterface.cs) lets them opt out of
            // being advertised as a navigable graph edge, instead of a hardcoded skip-list
            // here. Checked via the attribute (pure reflection over the type), not by
            // constructing an instance: a class excluded for this reason can have a default
            // constructor that itself isn't safely callable (SipserReduceToSAT3's chains
            // through `new CLIQUE()` and immediately calls reduce() on it).
            if (type.GetCustomAttributes(typeof(NotAGeneralReductionAttribute), inherit: false).Length > 0)
                continue;

            var args = generic.GetGenericArguments();
            string from = args[0].Name;
            string to = args[1].Name;
            string className = type.Name;
            var fromClasses = DeclaredComplexities(args[0]);
            var toClasses = DeclaredComplexities(args[1]);
            var edge = new ReductionEdge {
                className = className,
                reductionName = DeclaredReductionName(className),
                endpoint = $"POST /ProblemProvider/reduce?reduction={className}",
                inputType = from,
                outputType = to,
                fromComplexity = fromClasses[0],
                fromComplexities = fromClasses,
                toComplexity = toClasses[0],
                toComplexities = toClasses,
                cost = DeclaredCost(className),
                reductionType = DeclaredReductionType(className),
                reductionTypes = DeclaredReductionTypes(className),
                complexityBucket = DeclaredComplexityBucket(className),
                complexityGroup = ComplexityGroupOf(className),
            };
            if (!graph.ContainsKey(from))
                graph[from] = new Dictionary<string, List<ReductionEdge>>();
            if (!graph[from].ContainsKey(to))
                graph[from][to] = new List<ReductionEdge>();
            graph[from][to].Add(edge);
        }

        // Sort parallel edges (multiple reduction classes between the same from/to
        // pair) most-efficient-first. Stable sort preserves relative order among
        // equally-efficient edges. Does not affect which (from, to) pairs exist in the
        // graph, and does not touch PathBetween's hop-count BFS — see
        // ComplexityGroupRank's comment above.
        foreach (var tos in graph.Values)
            foreach (var to in tos.Keys.ToList())
                tos[to] = tos[to]
                    .OrderBy(e => ComplexityGroupRank(e.complexityGroup))
                    .ThenBy(e => CostRank.TryGetValue(e.cost, out var r) ? r : int.MaxValue)
                    .ToList();

        return graph;
    }

    /// <summary>Resolve a caller-supplied name (any case) to its canonical key as it
    /// appears in Graph. Searches source nodes first, then target nodes.</summary>
    public static string? ResolveKey(string name) {
        foreach (var k in Graph.Keys)
            if (string.Equals(k, name, StringComparison.OrdinalIgnoreCase)) return k;
        foreach (var outs in Graph.Values)
            foreach (var k in outs.Keys)
                if (string.Equals(k, name, StringComparison.OrdinalIgnoreCase)) return k;
        return null;
    }

    /// <summary>Transitively reachable problems from source via BFS. Excludes source.</summary>
    public static List<string> ReachableFrom(string source) {
        var result = new List<string>();
        string? start = ResolveKey(source);
        if (start == null) return result;

        var visited = new HashSet<string> { start };
        var queue = new Queue<string>();
        queue.Enqueue(start);
        while (queue.Count > 0) {
            string cur = queue.Dequeue();
            if (!Graph.TryGetValue(cur, out var outs)) continue;
            foreach (var next in outs.Keys) {
                if (visited.Add(next)) {
                    result.Add(next);
                    queue.Enqueue(next);
                }
            }
        }
        return result;
    }

    /// <summary>
    /// Shortest path (by hop count, via BFS) from source to target. Each hop is the
    /// list of reduction class names available between two consecutive problems.
    /// </summary>
    /// <param name="source">The source problem (class name, case-insensitive).</param>
    /// <param name="target">The destination problem (class name, case-insensitive).</param>
    /// <returns>
    /// The hops from source to target, or an empty list if either name is unknown,
    /// source equals target, or no path exists.
    /// </returns>
    public static List<List<string>> PathBetween(string source, string target) {
        string? s = ResolveKey(source);
        string? t = ResolveKey(target);
        if (s == null || t == null) return new List<List<string>>();
        if (string.Equals(s, t, StringComparison.OrdinalIgnoreCase)) return new List<List<string>>();

        var parent = new Dictionary<string, string>();
        var visited = new HashSet<string> { s };
        var queue = new Queue<string>();
        queue.Enqueue(s);
        bool found = false;
        while (queue.Count > 0 && !found) {
            string cur = queue.Dequeue();
            if (!Graph.TryGetValue(cur, out var outs)) continue;
            foreach (var next in outs.Keys) {
                if (!visited.Add(next)) continue;
                parent[next] = cur;
                if (string.Equals(next, t, StringComparison.OrdinalIgnoreCase)) {
                    found = true;
                    break;
                }
                queue.Enqueue(next);
            }
        }
        if (!found) return new List<List<string>>();

        var hops = new List<List<string>>();
        string node = t;
        while (parent.TryGetValue(node, out string? prev)) {
            hops.Add(Graph[prev][node].Select(e => e.className).ToList());
            node = prev;
        }
        hops.Reverse();
        return hops;
    }

    /// <summary>
    /// Cheapest path (by declared ReductionCost, via Dijkstra) from source to target.
    /// Within a (from, to) pair with multiple parallel reduction classes, each hop's
    /// weight is the lowest CostRank among them, and that cheapest edge is the one
    /// reported. Unlike <see cref="PathBetween"/> (unweighted, hop-count-only BFS),
    /// this can prefer a longer path over a shorter one if it is cheaper overall.
    ///
    /// Redux already ships Dijkstra as SPSP's default solver (Problems/P/P_SPSP) --
    /// rather than hand-roll a second implementation here, the reduction graph is
    /// encoded as an SPSP instance (nodes = problem class names, edge weights = each
    /// hop's cheapest parallel edge's CostRank) and solved via the same in-process
    /// ISolver.solve(string) path ProblemProvider/solve itself uses.
    /// </summary>
    /// <param name="source">The source problem (class name, case-insensitive).</param>
    /// <param name="target">The destination problem (class name, case-insensitive).</param>
    /// <returns>
    /// A <see cref="ReductionPathResult"/> with found=false and empty nodes/hops if
    /// either name is unknown, source equals target, or no path exists.
    /// </returns>
    public static ReductionPathResult WeightedPathBetween(string source, string target) {
        var result = new ReductionPathResult();

        string? s = ResolveKey(source);
        string? t = ResolveKey(target);
        if (s == null || t == null) return result;
        if (string.Equals(s, t, StringComparison.OrdinalIgnoreCase)) return result;

        // Every node that appears anywhere in the graph, and for each (from, to) pair
        // the cheapest parallel edge by CostRank -- SPSP only ever sees the resulting
        // integer weight, so this tie-break has to happen before handing it off.
        var nodes = new List<string>();
        var seenNodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var cheapestEdge = new Dictionary<(string from, string to), ReductionEdge>();
        foreach (var (from, tos) in Graph) {
            if (seenNodes.Add(from)) nodes.Add(from);
            foreach (var (to, edges) in tos) {
                if (edges.Count == 0) continue;
                if (seenNodes.Add(to)) nodes.Add(to);

                ReductionEdge best = edges[0];
                int bestRank = CostRank.TryGetValue(best.cost, out var r0) ? r0 : int.MaxValue;
                for (int i = 1; i < edges.Count; i++) {
                    int rank = CostRank.TryGetValue(edges[i].cost, out var r) ? r : int.MaxValue;
                    if (rank < bestRank) {
                        best = edges[i];
                        bestRank = rank;
                    }
                }
                cheapestEdge[(from, to)] = best;
            }
        }

        string nodeSet = "{" + string.Join(",", nodes) + "}";
        string edgeSet = "{" + string.Join(",", cheapestEdge.Select(kv => {
            int weight = CostRank.TryGetValue(kv.Value.cost, out var r) ? r : int.MaxValue;
            return $"(({kv.Key.from},{kv.Key.to}),{weight})";
        })) + "}";
        string spspInstance = $"({nodeSet},{edgeSet},{s},{t})";

        // solve(string) is ISolver<T>'s default interface implementation (constructs
        // SPSP from the instance string, then calls solve(SPSP)) -- only reachable
        // through an ISolver-typed reference, not directly off the concrete solver.
        string certificate = ((ISolver)new SPSPSolver()).solve(spspInstance);
        var path = ParseSpspCertificate(certificate);
        if (path.Count == 0) return result;

        var hops = new List<ReductionPathHop>();
        for (int i = 0; i < path.Count - 1; i++) {
            var edge = cheapestEdge[(path[i], path[i + 1])];
            hops.Add(new ReductionPathHop {
                from = path[i],
                to = path[i + 1],
                className = edge.className,
                cost = edge.cost,
            });
        }

        result.found = true;
        result.nodes = path;
        result.hops = hops;
        return result;
    }

    // SPSPSolver.solve returns "{n1,n2,n3}" (source-to-target order) or "{}" if no
    // path was found.
    private static List<string> ParseSpspCertificate(string certificate) {
        string trimmed = certificate.Trim();
        if (trimmed.Length < 2 || trimmed[0] != '{' || trimmed[^1] != '}') return new List<string>();
        string inner = trimmed[1..^1];
        if (inner.Length == 0) return new List<string>();
        return inner.Split(',').Select(n => n.Trim()).ToList();
    }
}

[ApiController]
[Route("Navigation/[controller]")]
[Tags("- Navigation (Reductions)")]
#pragma warning disable CS1591
public class ReductionsController : ControllerBase {
#pragma warning restore CS1591

    /// <summary>Returns the reduction graph as an adjacency map: from -> to -> list of reduction edges.</summary>
    /// <remarks>
    /// Each edge is self-describing (className, reductionName, endpoint, inputType, outputType) so an LLM
    /// can chain reductions by matching outputType of step n to inputType of step n+1.
    /// Omit both source and target to get the full graph for multi-step planning.
    /// </remarks>
    /// <param name="source">Optional. Filter to edges originating at this problem (class name, e.g. "CLIQUE"). Case-insensitive.</param>
    /// <param name="target">Optional. Filter to edges ending at this problem (class name, e.g. "SAT3"). Case-insensitive.</param>
    /// <response code="200">Adjacency map of reduction edges.</response>
    [ProducesResponseType(typeof(Dictionary<string, Dictionary<string, List<ReductionEdge>>>), 200)]
    [HttpGet]
    public string getDefault([FromQuery] string? source = null, [FromQuery] string? target = null) {
        var options = new JsonSerializerOptions { WriteIndented = true };
        if (source == null && target == null)
            return JsonSerializer.Serialize(ReductionGraphData.Graph, options);

        var result = new Dictionary<string, Dictionary<string, List<ReductionEdge>>>();
        foreach (var (from, tos) in ReductionGraphData.Graph) {
            if (source != null && !string.Equals(from, source, StringComparison.OrdinalIgnoreCase)) continue;
            foreach (var (to, edges) in tos) {
                if (target != null && !string.Equals(to, target, StringComparison.OrdinalIgnoreCase)) continue;
                if (!result.ContainsKey(from)) result[from] = new Dictionary<string, List<ReductionEdge>>();
                result[from][to] = edges;
            }
        }
        return JsonSerializer.Serialize(result, options);
    }

    /// <summary>Returns the cheapest reduction path (by declared ReductionCost) from source to target.</summary>
    /// <remarks>
    /// Runs Dijkstra over the reduction graph, weighting each hop by its cheapest parallel
    /// edge's declared ReductionCost. Unlike the unweighted, hop-count-only path implicit in
    /// <see cref="getDefault"/>'s adjacency map, this can prefer a longer chain of cheap
    /// reductions over a shorter chain that includes an expensive one.
    /// </remarks>
    /// <param name="source">The source problem (class name, e.g. "CLIQUE"). Case-insensitive.</param>
    /// <param name="target">The destination problem (class name, e.g. "SETCOVER"). Case-insensitive.</param>
    /// <response code="200">The cheapest path found, or found=false if either name is unknown, source equals target, or no path exists.</response>
    [ProducesResponseType(typeof(ReductionPathResult), 200)]
    [HttpGet("path")]
    public ReductionPathResult path([FromQuery] string source, [FromQuery] string target) {
        return ReductionGraphData.WeightedPathBetween(source, target);
    }
}
