using API.Interfaces;
using API.Problems.NPComplete.NPC_ENCLOSEHORSE.Verifiers;

namespace API.Problems.NPComplete.NPC_ENCLOSEHORSE.Solvers;

/// <summary>
/// The exact solver. It never tries a fence at random: it asks the horse where it would walk, and branches on the
/// cells of that one route out of the board, because any pen has to wall at least one of them in. Each branch places
/// one more fence and asks again, so the search is at most K levels deep and every fence set that could win is
/// reached by exactly one of its branches.
/// <para>
/// Two bounds cut the tree. A branch stops once its pen cannot score enough even after dropping every bee in it
/// (<see cref="Enclosure.Potential"/>), and a branch stops once it has spent the whole budget. When the pen is
/// already sealed but too poor, the solver keeps going - fencing inside a sealed pen can push a bee out and gain
/// points - and then it branches on the whole pen, since a fence outside it changes nothing in it.
/// </para>
/// <para>
/// It returns the first fence set it finds that wins, which need not be the cheapest or the richest, and
/// <see cref="EncloseHorseVerifier.NoSolution"/> only when the search is complete and nothing won.
/// </para>
/// </summary>
[DefaultFor(typeof(ENCLOSEHORSE))]
class EncloseHorseBranchAndBound : ISolver<ENCLOSEHORSE> {

    // --- Fields ---
    public string solverName { get; } = "Enclose Horse Branch And Bound";
    public string solverDefinition { get; } = "Walks the board from the horse and, while the horse can still get out, branches on every grass cell of one route it could take: a pen must fence in at least one cell of that route, so no winning set is missed. Each branch adds a fence and walks again, up to the budget K. A branch is dropped when the fences run out, or when the grass still inside the pen is worth too little even with its bees fenced out; a sealed pen that scores too little is opened up in the same way, branching on the whole pen, because a fence outside a sealed pen cannot change what is inside it.";
    public string source { get; } = "Bounded search tree (Niedermeier, Invitation to Parametrized Algorithms, Springer 2016), applied to the escape routes of the pen; see Documentation/proofs/enclose-horse.md.";
    public string sourceLink { get; } = "https://doi.org/10.1007/978-3-319-37614-4";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Andrija Sevaljevic" };
    public SolverType solverType { get; } = SolverType.Backtracking;
    // At most K fences, each chosen from at most |B| cells of the current pen, each node walked in O(|B| * (|B| + |P|)).
    // The pruning is what makes this usable; the worst case says little about a given board, which is why the
    // Big-O precheck leaves it to the time limit (see ComputePrecheck_Tests).
    public MathematicalFunction timeComplexity { get; } = new("|B|^K * |B| * (|B| + |P|)", ", worst case; |B| = cells, K = fence budget, |P| = portal and gate pairs");
    public MathematicalFunction spaceComplexity { get; } = new("K * |B|", ", one route per fence placed, plus the fence set itself");
    public bool timerHasExpired { get; set; }

    // --- Methods Including Constructors ---
    public EncloseHorseBranchAndBound() { }

    /// <summary>
    /// A winning fence set for <paramref name="problem"/> as certificate text,
    /// <see cref="EncloseHorseVerifier.NoSolution"/> when there is none, and
    /// <see cref="SolveRun.TimedOutAnswer"/> when the clock runs out before the search finishes.
    /// </summary>
    public string solve(ENCLOSEHORSE problem) {
        var fenced = new bool[problem.Cells];
        bool found = Search(problem, fenced, 0);
        // A stopped search has proved nothing: "{}" would claim the horse cannot be kept.
        if (timerHasExpired) {
            return SolveRun.TimedOutAnswer;
        }
        return found ? problem.Format(fenced) : EncloseHorseVerifier.NoSolution;
    }

    /// <summary>
    /// True when some fence set containing <paramref name="fenced"/> and no more than the whole budget wins.
    /// <paramref name="spent"/> is how many fences are already standing; <paramref name="fenced"/> is handed back as
    /// it came, because every fence this branch places is taken back before returning.
    /// </summary>
    private bool Search(ENCLOSEHORSE problem, bool[] fenced, int spent) {
        if (timerHasExpired) {
            return false;
        }
        Enclosure pen = problem.Analyse(fenced);

        // Fencing more grass can only take cells out of the pen, and the best a pen can do is drop its losses, so a
        // pen whose positive grass is worth less than the target has no winning fence set inside it at all.
        if (pen.Potential < problem.TargetScore) {
            return false;
        }
        // Sealed and rich enough: the fences standing are an answer.
        if (!pen.Escaped && pen.Score >= problem.TargetScore) {
            return true;
        }
        if (spent >= problem.FenceBudget) {
            return false;
        }

        foreach (int cell in Choices(problem, pen)) {
            fenced[cell] = true;
            if (Search(problem, fenced, spent + 1)) {
                return true;
            }
            fenced[cell] = false;
        }
        return false;
    }

    /// <summary>
    /// The cells a winning extension of the fences standing has to fence among.
    /// <para>
    /// While the horse can get out, one route out is enough: the route is a chain of cells the horse can walk in
    /// this position, so any fence set that stops the horse walking it has to put a fence on one of its grass cells.
    /// That reasoning needs the route to be static, and a gate is not one - a fence set could instead cut the route
    /// to the gate's plate and leave the gate shut - so a route through a gate falls back to the whole pen.
    /// </para>
    /// <para>
    /// The fallback is the same argument one level up: a fence set that touches none of the pen's grass cannot
    /// change the pen at all, so it neither seals an escaping horse nor empties a poor one. Both rules keep the
    /// cheapest option first, since a fence on cheap grass is the one most likely to leave enough to score.
    /// </para>
    /// </summary>
    private static IEnumerable<int> Choices(ENCLOSEHORSE problem, Enclosure pen) {
        if (pen.Escaped) {
            List<int> route = EscapeRoute(problem, pen);
            if (!route.Any(c => problem.Locked[c])) {
                return Ordered(problem, route.Where(c => problem.Buildable[c]));
            }
        }
        return Ordered(problem, PenGrass(problem, pen));
    }

    // One route from the horse to the edge cell it escapes through, following the walk's parents back.
    private static List<int> EscapeRoute(ENCLOSEHORSE problem, Enclosure pen) {
        var route = new List<int>();
        for (int cell = pen.EscapeAt; cell >= 0; cell = pen.Parent[cell]) {
            route.Add(cell);
            if (cell == problem.Start) {
                break;
            }
        }
        route.Reverse();
        return route;
    }

    // Every grass cell the horse can stand on: the whole current pen.
    private static IEnumerable<int> PenGrass(ENCLOSEHORSE problem, Enclosure pen) {
        for (int cell = 0; cell < problem.Cells; cell++) {
            if (pen.Reached[cell] && problem.Buildable[cell]) {
                yield return cell;
            }
        }
    }

    // Cheapest grass first, and among equals the cell closest to the horse, which seals the most board per fence.
    private static IEnumerable<int> Ordered(ENCLOSEHORSE problem, IEnumerable<int> cells) {
        (int startRow, int startCol) = (problem.RowOf(problem.Start), problem.ColOf(problem.Start));
        return cells.OrderBy(c => problem.Weight[c])
                    .ThenBy(c => Math.Abs(problem.RowOf(c) - startRow) + Math.Abs(problem.ColOf(c) - startCol));
    }
}
