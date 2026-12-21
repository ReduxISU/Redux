using System.Globalization;
using API.Interfaces;
using API.Problems.NPComplete.NPC_HAMILTONIAN;

namespace API.Problems.NPComplete.NPC_PDTSP.ReduceTo.NPC_HAMILTONIAN;

class HamiltonianToPDTSPReduction : IReduction<HAMILTONIAN, PDTSP> {
    public string reductionName { get; } = "Hamiltonian Vertex Splitting Reduction";
    public string reductionDefinition { get; } =
        "Splits a vertex of an undirected Hamiltonian Cycle instance into a depot with a pickup and a delivery.";
    public string source { get; } = "A vertex-splitting adaptation of the Hamiltonian Circuit to Traveling Salesman reduction in Karp, Richard M. Reducibility among combinatorial problems. Complexity of computer computations. Springer, Boston, MA, 1972. 85-103.";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Quinton Smith" };
    public ReductionCost cost { get; } = ReductionCost.Linear;
    public ReductionType reductionType { get; } = ReductionType.LocalReplacement;
    public ReductionComplexityBucket complexityBucket { get; } =
        ReductionComplexityBucket.Polynomial;
    public string complexity { get; } =
        "O(n + m) graph records emitted, plus fresh label construction and polynomial instance parsing.";

    public HAMILTONIAN reductionFrom { get; }
    public PDTSP reductionTo { get; private set; }

    public HamiltonianToPDTSPReduction(HAMILTONIAN from) {
        reductionFrom = from;
        reductionTo = reduce();
    }

    public HamiltonianToPDTSPReduction(string instance)
        : this(new HAMILTONIAN(instance)) { }

    public HamiltonianToPDTSPReduction()
        : this(new HAMILTONIAN()) { }

    // Why it works: the depot d of the source graph G is split into a pickup p and a delivery q, each joined to d and to
    // every neighbor of d. In the target, d's only edges go to p and q, so a tour from d leaves through one and returns
    // through the other, and the request (p before q) fixes it as d, p, ..., q, d. The middle p, ..., q visits every
    // other vertex once using only edges of G - d, with its two ends joined to neighbors of d: exactly a Hamiltonian
    // cycle of G with d cut out. Every edge costs 1, so the bound |V(G)| + 2 (one edge per target vertex) admits exactly
    // the tours that visit each vertex once. A single-vertex G with a loop maps to the tour d, p, q, d.
    public PDTSP reduce() {
        var nodes = new List<string>(reductionFrom.nodes);
        if (nodes.Count == 0) {
            nodes.Add("Depot");
        }

        string depot = nodes[0];
        var usedNames = new HashSet<string>(nodes, StringComparer.Ordinal);
        string pickup = FreshName(usedNames, "Pickup");
        string delivery = FreshName(usedNames, "Delivery");
        nodes.Add(pickup);
        nodes.Add(delivery);

        // The depot has degree two. The request forces the tour to leave via the pickup.
        var edges = new List<string> { UnitEdge(depot, pickup), UnitEdge(depot, delivery) };
        foreach (var (u, v) in reductionFrom.edges) {
            if (u == v) {
                // A loop can close a source tour only on a single-vertex graph.
                if (reductionFrom.nodes.Count == 1) {
                    edges.Add(UnitEdge(pickup, delivery));
                }
            } else if (u == depot || v == depot) {
                string neighbor = u == depot ? v : u;
                edges.Add(UnitEdge(pickup, neighbor));
                edges.Add(UnitEdge(delivery, neighbor));
            } else {
                edges.Add(UnitEdge(u, v));
            }
        }

        string nodeSet = "{" + string.Join(",", nodes) + "}";
        string edgeSet = "{" + string.Join(",", edges) + "}";
        string bound = nodes.Count.ToString(CultureInfo.InvariantCulture);
        reductionTo = new PDTSP(
            $"(({nodeSet},{edgeSet}),{depot},{{({pickup},{delivery})}},{bound})"
        );
        return reductionTo;
    }

    public string mapSolutions(string problemFromSolution) {
        if (ReductionBack.IsNoAnswer(problemFromSolution)) {
            return ReductionBack.NoAnswer;
        }
        if (!reductionFrom.defaultVerifier.verify(reductionFrom, problemFromSolution)) {
            throw new FormatException("Expected a Hamiltonian cycle in the source graph.");
        }

        string[] order = problemFromSolution.Replace("{", "").Replace("}", "").Split(',');
        int depotIndex = Array.IndexOf(order, reductionTo.depot);
        // Use the vertex count so the optional repeated start is excluded.
        var middle = order
            .Skip(depotIndex + 1)
            .Take(reductionFrom.nodes.Count - depotIndex - 1)
            .Concat(order.Take(depotIndex));
        var (pickup, delivery) = reductionTo.requests[0];
        var tour = middle
            .Prepend(pickup)
            .Prepend(reductionTo.depot)
            .Append(delivery)
            .Append(reductionTo.depot);
        return "{" + string.Join(",", tour) + "}";
    }

    private static string FreshName(HashSet<string> usedNames, string prefix) {
        string name = prefix;
        for (int suffix = 1; !usedNames.Add(name); suffix++) {
            name = prefix + suffix.ToString(CultureInfo.InvariantCulture);
        }
        return name;
    }

    private static string UnitEdge(string u, string v) => $"({{{u},{v}}},1)";
}
