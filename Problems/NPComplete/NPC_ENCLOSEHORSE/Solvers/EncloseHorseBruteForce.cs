using API.Interfaces;
using API.Problems.NPComplete.NPC_ENCLOSEHORSE.Verifiers;

namespace API.Problems.NPComplete.NPC_ENCLOSEHORSE.Solvers;

/// <summary>
/// Every fence set the board allows, in turn: no fences, then one fence, then two, counting through the subsets of
/// the grass cells in binary order and checking each one against the rules. Nothing is pruned and nothing is missed,
/// which is what makes it the reference the other solver and the verifier are tested against, and what makes it
/// usable only on small boards - it refuses anything with more than <see cref="MaxGrassCells"/> grass cells rather
/// than run for a year.
/// </summary>
[ExactSearchLimit("at most 16 grass cells")]
class EncloseHorseBruteForce : ISolver<ENCLOSEHORSE> {

    /// <summary>
    /// How much grass this solver will take on. It walks 2^g fence sets, each in O(|B| * (|B| + |P|)), so at
    /// g = 16 on a 6 x 6 board that is about 10^8 steps, a second or two; one more cell doubles it.
    /// </summary>
    internal const int MaxGrassCells = 16;

    // --- Fields ---
    public string solverName { get; } = "Enclose Horse Brute Force";
    public string solverDefinition { get; } = "Counts through all 2^g subsets of the g grass cells in binary order, from no fences up, and checks each against the rules: at most K fences, all of them on grass, the horse unable to reach any edge cell, and the grass inside worth at least T. Returns the first subset that wins and '{}' when none does. No pruning.";
    public string source { get; } = "Exhaustive search.";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Andrija Sevaljevic" };
    public SolverType solverType { get; } = SolverType.BruteForce;
    public MathematicalFunction timeComplexity { get; } = new("2^|B| * |B| * (|B| + |P|)", ", |B| = cells, |P| = portal and gate pairs");
    public MathematicalFunction spaceComplexity { get; } = new("|B|", ", the fence set under test");
    public bool timerHasExpired { get; set; }

    // --- Methods Including Constructors ---
    public EncloseHorseBruteForce() { }

    public string solve(ENCLOSEHORSE problem) {
        if (timerHasExpired) {
            return SolveRun.TimedOutAnswer; // the clock ran out before a single subset was tried
        }
        if (problem.GrassCount > MaxGrassCells) {
            throw new ExactSearchLimitExceededException(problem.problemName, problem.GrassCount, MaxGrassCells);
        }

        // The grass cells, so the counter below can step through subsets of grass alone: a fence nowhere else is
        // against the rules, and enumerating it as well would only slow the scan down.
        var grass = new List<int>(problem.GrassCount);
        for (int cell = 0; cell < problem.Cells; cell++) {
            if (problem.Buildable[cell]) {
                grass.Add(cell);
            }
        }

        var fenced = new bool[problem.Cells];

        // fenced[] is a g-bit counter over `grass` (grass[0] the low bit), so every subset is visited exactly once,
        // whatever g is - no 64-bit mask to overflow.
        while (true) {
            if (timerHasExpired) {
                return SolveRun.TimedOutAnswer;
            }
            if (problem.IsSolution(fenced)) {
                return problem.Format(fenced);
            }

            int i = 0;
            while (i < grass.Count && fenced[grass[i]]) {
                fenced[grass[i]] = false;
                i++;
            }
            if (i == grass.Count) {
                return EncloseHorseVerifier.NoSolution; // wrapped back to no fences: every subset tried
            }
            fenced[grass[i]] = true;
        }
    }
}
