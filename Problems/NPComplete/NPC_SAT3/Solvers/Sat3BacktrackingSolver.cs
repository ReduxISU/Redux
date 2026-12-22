using API.Interfaces;
using API.Interfaces.Steps;

using API.Problems.NPComplete.NPC_SAT3;
using static API.Interfaces.Graphs.GroupedGraphFrames;
using static API.Interfaces.Logic.CnfPieces;
using static API.Interfaces.Steps.Words;

namespace API.Problems.NPComplete.NPC_SAT3.Solvers;

// The search records a step for each value it tries (a Try, then an Accept when no clause has every literal false yet, or
// a Reject naming the clause that has), a Backtrack each time it backs up to an earlier variable to try its other value, and
// a Done with the answer. SearchSteps builds the Search Tree picture's nodes from those steps.
// The depth-first search (#716) is main's; the early stop once every clause has a true literal, with the variables not
// reached answered False and named free (#899), is the step-recording branch's, kept when the two were merged (#1052).
class Sat3BacktrackingSolver : ISolver<SAT3, Assignment>, IIncrementalSolver, ISearchTreeSolver {

    // --- Fields ---
    public string solverName { get; } = "3SAT Backtracking";
    public string solverDefinition { get; } = "Depth-first backtracking: assigns the variables one at a time, in the order they first appear, trying True before False, and backs up as soon as a clause has all its literals false. It stops as soon as every clause has a true literal, setting any variable it has not reached to False. It finds a satisfying assignment whenever one exists, in O(2^n) time in the worst case.";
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

    // A point of the search: the variables before Depth are decided, and the variable at Depth is the next to decide. The
    // values themselves live in the search's one array; a Branch is only the node the steps (and the Search Tree picture)
    // name, so a new one is made each time the search goes down to a depth.
    private sealed class Branch(int depth) {
        public int Depth { get; } = depth;
    }

    public string solve(SAT3 sat3) => Solve(sat3, StepRecorder<Assignment>.Off);

    public string Solve(SAT3 sat3, StepRecorder<Assignment> rec) {
        Dictionary<string, bool>? solution = findSolution(sat3, rec);
        if (timerHasExpired) return SolveRun.TimedOutAnswer;
        if (solution == null) return "No Solution";
        return "(" + string.Join(",", solution.Select(p => $"{p.Key}:{p.Value}")) + ")";
    }

    // The satisfying assignment, every variable in order of first appearance, or null when there is none (or the time
    // limit stopped the search).
    public Dictionary<string, bool>? findSolution(SAT3 sat3) => findSolution(sat3, StepRecorder<Assignment>.Off);

    // #716: this replaces a best-first search that counted variables by their last character (so x1 and y1 were one)
    // and kept weights keyed inconsistently. It reads the clause strings, which stay right even when a reduction sets
    // them directly.
    public Dictionary<string, bool>? findSolution(SAT3 sat3, StepRecorder<Assignment> rec) {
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

        // -1 unassigned, 0 False, 1 True.
        var value = new int[names.Count];
        Array.Fill(value, -1);
        // The clause the last value tried left with every literal false, for the Reject's focus and note.
        int failed = -1;

        // The decided variables before depth, and those plus one more value: what the pictures show.
        IEnumerable<KeyValuePair<string, bool>> Decided(int depth) =>
            Enumerable.Range(0, depth).Select(v => new KeyValuePair<string, bool>(names[v], value[v] == 1));
        IEnumerable<KeyValuePair<string, bool>> With(int depth, bool choice) =>
            Decided(depth).Append(new KeyValuePair<string, bool>(names[depth], choice));
        string Where(int depth) => depth == 0 ? "the start" : Assigned(Decided(depth));

        // How the steps show a branch: the assignment so far, the variable it decides, and its node in the Search Tree
        // picture ("x2=F"). A rejected value's node names the clause it falsifies. Each runs only for a step that is kept.
        var steps = new SearchSteps<Branch, bool, Assignment>(rec,
            partial: b => ToAssignment(Decided(b.Depth)),
            focus: b => b.Depth < names.Count ? [VariableId(names[b.Depth])] : [],
            childPartial: (b, choice) => ToAssignment(With(b.Depth, choice)),
            childLabel: (b, choice) => $"{names[b.Depth]}={(choice ? "T" : "F")}",
            rejectFocus: (b, choice) => failed >= 0 ? [VariableId(names[b.Depth]), ClauseId(failed)] : [VariableId(names[b.Depth])],
            rejectNote: (b, choice) => failed >= 0 ? $"C{failed + 1} false" : null);

        if (names.Count == 0 || clauses.Any(c => c.Length == 0)) {
            if (names.Count == 0)
                steps.Done(new Assignment([]), false, $"The formula has no variables, so there is no solution.");
            else
                steps.Done(new Assignment([]), false, $"A clause has no literal, so no assignment can make it true: there is no solution.");
            return null;
        }

        // The clauses each variable appears in, so an assignment checks only those; and each of its literals, so the count
        // of true literals per clause can be kept up to date.
        var occurs = new List<int>[names.Count];
        var occurrences = new List<(int Clause, bool Negated)>[names.Count];
        for (int v = 0; v < names.Count; v++) {
            occurs[v] = new List<int>();
            occurrences[v] = new List<(int, bool)>();
        }
        for (int c = 0; c < clauses.Count; c++) {
            foreach (int v in clauses[c].Select(l => l.Var).Distinct())
                occurs[v].Add(c);
            foreach (var (v, negated) in clauses[c])
                occurrences[v].Add((c, negated));
        }

        // How many literals of each clause are true, and how many clauses have one: when every clause has one the formula
        // is satisfied, and the variables not yet set are free (#899).
        var trueLiterals = new int[clauses.Count];
        int satisfied = 0;
        void Set(int v, int to) {
            value[v] = to;
            foreach (var (c, negated) in occurrences[v])
                if ((to == 1) != negated && trueLiterals[c]++ == 0) satisfied++;
        }
        void Unset(int v) {
            foreach (var (c, negated) in occurrences[v])
                if ((value[v] == 1) != negated && --trueLiterals[c] == 0) satisfied--;
            value[v] = -1;
        }

        var tried = new int[names.Count];
        // The branch at each depth of the path the search is on.
        var at = new Branch[names.Count];
        at[0] = new Branch(0);
        steps.Root(at[0], $"start");
        bool backedUp = false;
        int k = 0;
        while (k >= 0) {
            if (timerHasExpired) return null; // stop at the time limit; Solve reports the stop
            if (tried[k] == 2) {
                // Both values fail under the assignments before k: back up.
                Unset(k);
                tried[k] = 0;
                k--;
                backedUp = true;
                continue;
            }
            if (backedUp) {
                // Back at a branch whose True value led nowhere: it tries False next. This is the Backtrack step.
                steps.Expand(at[k], $"Neither value of {names[k + 1]} works. Go back to {Where(k)}: every branch under {names[k]} = True failed, so {names[k]} = False is next.");
                backedUp = false;
            } else if (tried[k] == 0) {
                // Just come down to this branch, which the last Accept queued: no step (SearchSteps records none for it).
                steps.Expand(at[k], $"Go on to {names[k]}.");
            }
            bool choice = tried[k] == 0;   // True first, then False
            if (tried[k] == 1) Unset(k);
            Set(k, choice ? 1 : 0);
            tried[k]++;
            steps.Try(at[k], choice, $"Try {names[k]} = {choice}{(k == 0 ? "" : $" after {Assigned(Decided(k))}")}.");
            failed = occurs[k].FirstOrDefault(c => Falsified(clauses[c], value), -1);
            if (failed >= 0) {
                steps.Reject(at[k], choice, $"{names[k]} = {choice} fails: clause {FailedClause(failed, sat3.clauses[failed])} left.");
                continue;
            }
            if (satisfied == clauses.Count) {
                // Every clause has a true literal: the variables after k are free, and the answer sets them to False.
                steps.Accept(at[k], choice, $"Keep {names[k]} = {choice}: every clause now has a true literal.", solved: at[k],
                    note: $"{FreeVariables(names.Skip(k + 1).ToList())}");
                var decided = Decided(k + 1).ToList();
                var free = names.Skip(k + 1).ToList();
                var answer = new Dictionary<string, bool>(decided);
                foreach (string name in free) answer[name] = false;
                steps.Done(ToAssignment(answer), true, $"Every clause has a true literal under {Assigned(decided)}.{FreeSetToFalse(free)}");
                return answer;
            }
            at[k + 1] = new Branch(k + 1);
            steps.Accept(at[k], choice, $"Keep {names[k]} = {choice}: no clause has every literal false yet, so the search goes on to {names[k + 1]}.", queued: at[k + 1],
                note: $"{Count(clauses.Count - satisfied, "clause")} left");
            k++;
        }
        steps.Done(new Assignment([]), false, $"Every branch was rejected, so there is no solution.");
        return null;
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
