using API.Interfaces;
using API.Problems.NPComplete.NPC_SAT;

namespace API.Problems.NPComplete.NPC_KERNEL.ReduceTo.NPC_SAT;

class KernelReduceToSat : IReduction<KERNEL, SAT> {
    public string reductionName { get; } = "Kernel CNF Encoding";
    public string reductionDefinition { get; } = "Variable x_v indicates membership in the kernel. Each arc forbids selecting both endpoints. Each vertex must be selected or have a selected outgoing neighbor.";
    public string source { get; } = "Direct CNF encoding of the kernel definition in V. Chvatal, Report CRM-300, 1973.";
    public string sourceLink { get; } = "https://users.encs.concordia.ca/~chvatal/kernel.html";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Prashant Pant", "Bektur Akkabakov" };
    public ReductionCost cost { get; } = ReductionCost.Linear;
    public ReductionType reductionType { get; } = ReductionType.LocalReplacement;
    public ReductionComplexityBucket complexityBucket { get; } = ReductionComplexityBucket.Polynomial;
    public string complexity { get; } = "O(|N| + |E|) clauses and literal occurrences.";
    public KERNEL reductionFrom { get; }
    public SAT reductionTo { get; private set; }

    public KernelReduceToSat() : this(new KERNEL()) { }
    public KernelReduceToSat(string instance) : this(new KERNEL(instance)) { }
    public KernelReduceToSat(KERNEL from) {
        reductionFrom = from;
        reductionTo = reduce();
    }

    public SAT reduce() {
        var absorption = reductionFrom.vertices.ToDictionary(v => v, v => new List<string> { $"x{v}" });
        var clauses = new List<string>();
        foreach (var (u, v) in reductionFrom.edges) {
            clauses.Add(u == v ? $"(!x{u})" : $"(!x{u} | !x{v})");
            if (u != v) absorption[u].Add($"x{v}");
        }
        foreach (var literals in absorption.Values)
            clauses.Add("(" + string.Join(" | ", literals.Distinct()) + ")");

        // SAT requires a nonempty formula. The empty graph has the empty kernel.
        reductionTo = new SAT(clauses.Count == 0 ? "(x0)" : string.Join(" & ", clauses));
        return reductionTo;
    }

    public string mapSolutions(string problemFromSolution) {
        if (!reductionFrom.defaultVerifier.verify(reductionFrom, problemFromSolution))
            throw new ReductionInputException(this, problemFromSolution, reductionFrom.certificateFormat, "invalid kernel");
        var selected = problemFromSolution.Trim().Trim('{', '}').Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => int.Parse(v.Trim())).ToHashSet();
        if (reductionFrom.vertices.Count == 0) return "(x0:True)";
        return "(" + string.Join(",", reductionFrom.vertices.Select(v => $"x{v}:{selected.Contains(v)}")) + ")";
    }
}
