using API.Interfaces;
using API.Interfaces.Graphs.GraphParser;
using API.Interfaces.Graphs;

namespace API.Problems.NPComplete.NPC_CUT.Solvers;

class CutBruteForce : ISolver<CUT> {

    // --- Fields ---
    public string solverName { get; } = "Cut Brute Force";
    public string solverDefinition { get; } = "This is a brute force solver for the Cut problem";
    public string source { get; } = "";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Andrija Sevaljevic" };
    public bool timerHasExpired { get; set; }
    // Declared, not derived. Unpruned exhaustive enumeration.
    public SolverType solverType { get; } = SolverType.BruteForce;
    public SolverComplexityBucket complexityBucket { get; } = SolverComplexityBucket.Exponential;
    // Declared, not derived. Enumerates the S sides of size 1..n/2 (every split of the
    // nodes, up to swapping the sides); each candidate costs O(n^2) to build
    // (certificateToEdges) plus O(m) to verify. K bounds the edges that cross, not the size
    // of a side, so the search has no K bound; |E| + 1 keeps it above zero with no edges. But the search runs only when
    // 1 <= K <= |E|: otherwise the solver answers at once (K = 0 by one verify, O(|N| + |E|)). The factor
    // max(0, min(1, min(K, |E| + 1 - K))) is 1 exactly then and 0 otherwise (K and |E| are whole numbers), so the Big-O
    // precheck (#843) does not refuse an instance the solver answers without searching (#1061 review).
    public MathematicalFunction timeComplexity { get; } = new("max(0, min(1, min(K, |E| + 1 - K))) * 2^|N| * |N|^2 * (|E| + 1) + |N| + |E|",
        ", |N| = number of nodes, |E| = number of edges, K = cut size; the search runs only when 1 <= K <= |E|, otherwise the answer is immediate");

    public CutBruteForce() {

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

    private List<string> parseCertificate(string certificate) {

        List<string> nodeList = GraphParser.parseNodeListWithStringFunctions(certificate);
        return nodeList;
    }

    // Function below turns certificate into list of edges
    private string certificateToEdges(CUT cut, string certificate) {
        List<string> nodeList = parseCertificate(certificate);
        certificate = "{";
        foreach (var i in nodeList) {
            foreach (var j in cut.nodes) {
                if (!nodeList.Contains(j)) {
                    KeyValuePair<string, string> pairCheck1 = new KeyValuePair<string, string>(i, j);
                    KeyValuePair<string, string> pairCheck2 = new KeyValuePair<string, string>(j, i);
                    if ((cut.edges.Contains(pairCheck1) || cut.edges.Contains(pairCheck2)) && !i.Equals(j)) { // checks if is being cut
                        certificate += "{" + i + "," + j + "},"; // adds edge
                    }
                }
            }
        }
        certificate = certificate.TrimEnd(',');
        certificate += "}";
        return certificate;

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
    public string solve(CUT cut) {
        if (cut.K > cut.edges.Count) { // impossible to do cut if not enough edges
            return "{}";
        }
        if (cut.K <= 0) { // no side needs trying: "{}" is the only candidate for K = 0 (the verifier judges it, #770), and no cut has fewer edges
            return "{}";
        }
        // Every S side of 1 to n/2 nodes. K bounds the edges that cross, not the size of a side, and a bigger S
        // side gives the same cut as its smaller other side, so this tries every split.
        for (int size = 1; size <= cut.nodes.Count / 2; size++) {
            List<int> combination = new List<int>();
            for (int j = 0; j < size; j++) {
                combination.Add(j);
            }
            do {
                if (timerHasExpired) return SolveRun.TimedOutAnswer; // #935: stop at the time limit
                string certificate = indexListToCertificate(combination, cut.nodes);
                certificate = certificateToEdges(cut, certificate); // last two could be one function, but it is okay
                if (cut.defaultVerifier.verify(cut, certificate)) {
                    return certificate;
                }
            } while (NextCombination(combination, cut.nodes.Count));
        }
        return "{}";
    }
}


