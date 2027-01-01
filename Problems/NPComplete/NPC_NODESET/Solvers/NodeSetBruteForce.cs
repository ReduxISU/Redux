using API.Interfaces;
using API.Interfaces.Graphs.GraphParser;
using API.Interfaces.Graphs;

namespace API.Problems.NPComplete.NPC_NODESET.Solvers;

class NodeSetBruteForce : ISolver<NODESET> {

    // --- Fields ---
    public string solverName { get; } = "Node Set Brute Force";
    public string solverDefinition { get; } = "This is a brute force solver for the Node Set problem";
    public string source { get; } = "";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Andrija Sevaljevic" };
    public bool timerHasExpired { get; set; }
    // Declared, not derived. Unpruned exhaustive enumeration.
    public SolverType solverType { get; } = SolverType.BruteForce;
    public SolverComplexityBucket complexityBucket { get; } = SolverComplexityBucket.Exponential;
    // Declared, not derived. Enumerates subsets of size 1..K (K <= nodes.Count, but K can
    // still be Theta(n), so the sum of C(n,i) terms is Theta(2^n) in the worst case); each
    // candidate costs O(K*m) to build the removed-edge set (toEdges) plus O(n^2 * m) to
    // check acyclicity via the reachability fixpoint in isACyclical.
    // Written with the K bound, so the Big-O precheck (#843) does not refuse a small K for what a large K costs.
    public MathematicalFunction timeComplexity { get; } = new("min(2^|N|, (|N|+1)^K) * |N|^2 * (|E| + 1)", ", |N| = number of nodes, |E| = number of edges, K = most nodes removed");

    public NodeSetBruteForce() {

    }
    //Function below turns index list into certificate
    private string indexListToCertificate(List<int> indecies, List<string> nodes) {
        string certificate = "";
        foreach (int i in indecies) {
            certificate += nodes[i] + ",";
        }
        certificate = certificate.TrimEnd(',');
        return "{" + certificate + "}";
    }

    // Moves `combination` to the next set of its size drawn from 0..size-1, in order, and says whether there was one.
    // Stepping until there is none needs no count of the sets: that count overflowed a long on large instances (#1024).
    private static bool NextCombination(List<int> combination, int size) {
        for (int i = combination.Count - 1; i >= 0; i--) {
            if (combination[i] + 1 <= (i + size - combination.Count)) {
                combination[i] += 1;
                for (int j = i + 1; j < combination.Count; j++) {
                    combination[j] = combination[j - 1] + 1;
                }
                return true;
            }
        }
        return false;
    }
    public string solve(NODESET nodeSet) {
        // Removing nothing comes first: an acyclic graph needs no node removed (#789).
        if (nodeSet.defaultVerifier.verify(nodeSet, "{}")) return "{}";
        for (int i = 0; i < nodeSet.K; i++) {
            List<int> combination = new List<int>();
            for (int j = 0; j <= i; j++) {
                combination.Add(j);
            }
            if (i + 1 > nodeSet.nodes.Count) break; // no set has more nodes than the graph
            do {
                if (timerHasExpired) return SolveRun.TimedOutAnswer; // #935: stop at the time limit
                string certificate = indexListToCertificate(combination, nodeSet.nodes);
                if (nodeSet.defaultVerifier.verify(nodeSet, certificate)) {
                    return certificate;
                }
            } while (NextCombination(combination, nodeSet.nodes.Count));
        }
        return "{}";
    }

}


