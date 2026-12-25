using API.Interfaces;

using API.Problems.NPComplete.NPC_SAT3;


namespace API.Problems.NPComplete.NPC_SAT3.Solvers;

class Sat3BacktrackingSolver : ISolver<SAT3> {

    // --- Fields ---
    public string solverName { get; } = "3SAT Backtracking";
    public string solverDefinition { get; } = "Depth-first backtracking: assigns the variables one at a time, in the order they first appear, trying True before False, and backs up as soon as a clause has all its literals false. It finds a satisfying assignment whenever one exists, in O(2^n) time in the worst case.";
    public string source { get; } = "";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "David Lindeman", "Kaden Marchetti" };
    public bool timerHasExpired { get; set; }
    // Declared, not derived. Exact constraint-backtracking search WITH pruning -- distinct from an
    // unpruned brute-force enumeration.
    public SolverType solverType { get; } = SolverType.Backtracking;
    public SolverComplexityBucket complexityBucket { get; } = SolverComplexityBucket.Exponential;
    // Declared, not derived. Depth-first backtracking: each variable, in order of first appearance, tries True then
    // False, and the search backs up when a clause has all its literals false. Each assignment checks only the clauses
    // its variable appears in, which is at most every literal occurrence; worst case is still a full 2^n binary tree.
    public MathematicalFunction timeComplexity { get; } = new("2^|variables| * |phi|", ", |variables| = number of variables, |phi| = number of literal occurrences in Φ");

    // --- Methods Including Constructors ---
    public Sat3BacktrackingSolver() {
    }

    // #716: this replaces a best-first search that counted variables by their last character (so x1 and y1 were one)
    // and kept weights keyed inconsistently. It reads the clause strings, which stay right even when a reduction sets
    // them directly.
    public string solve(SAT3 sat3) {
        // Variables in order of first appearance; each clause as (variable index, negated) pairs.
        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        var names = new List<string>();
        var clauses = new List<(int Var, bool Negated)[]>();
        foreach (List<string> clause in sat3.clauses) {
            var literals = new List<(int, bool)>();
            foreach (string literal in clause) {
                string text = literal.Trim();
                bool negated = text.StartsWith('!');
                string name = negated ? text[1..].Trim() : text;
                if (name.Length == 0) continue;
                if (!index.TryGetValue(name, out int v)) {
                    v = names.Count;
                    index[name] = v;
                    names.Add(name);
                }
                literals.Add((v, negated));
            }
            clauses.Add(literals.ToArray());
        }
        if (names.Count == 0 || clauses.Any(c => c.Length == 0)) {
            return "No Solution";
        }

        // The clauses each variable appears in, so an assignment checks only those.
        var occurs = new List<int>[names.Count];
        for (int v = 0; v < names.Count; v++) occurs[v] = new List<int>();
        for (int c = 0; c < clauses.Count; c++)
            foreach (int v in clauses[c].Select(l => l.Var).Distinct())
                occurs[v].Add(c);

        // -1 unassigned, 0 False, 1 True. tried[k] counts the values variable k has tried at this point in the search.
        var value = new int[names.Count];
        Array.Fill(value, -1);
        var tried = new int[names.Count];
        int k = 0;
        while (k >= 0) {
            if (timerHasExpired) return SolveRun.TimedOutAnswer;
            if (k == names.Count) {
                return "(" + string.Join(",", names.Select((name, v) => $"{name}:{value[v] == 1}")) + ")";
            }
            if (tried[k] == 2) {
                // Both values fail under the assignments before k: back up.
                tried[k] = 0;
                value[k] = -1;
                k--;
                continue;
            }
            value[k] = tried[k] == 0 ? 1 : 0;   // True first, then False
            tried[k]++;
            if (!occurs[k].Any(c => Falsified(clauses[c], value)))
                k++;
        }
        return "No Solution";
    }

    // True when every literal of the clause is assigned and false.
    private static bool Falsified((int Var, bool Negated)[] clause, int[] value) {
        foreach (var (v, negated) in clause) {
            if (value[v] == -1) return false;
            if ((value[v] == 1) != negated) return false;
        }
        return true;
    }
}
