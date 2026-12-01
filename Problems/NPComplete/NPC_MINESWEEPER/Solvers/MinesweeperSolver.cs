
using API.Interfaces;

namespace API.Problems.NPComplete.NPC_MINESWEEPER.Solvers;

class MinesweeperSolver : ISolver<MINESWEEPER> {

    public string solverName { get; } = "Minesweeper Backtracking";

    public string solverDefinition { get; } =
        "Solves Minesweeper Consistency using recursive backtracking " +
        "with constraint pruning based on revealed clues.";

    public string source { get; } =
        "Standard backtracking search with constraint pruning";

    public string sourceFile { get; } = SourceFile.Path();

    public string[] contributors { get; } = { "Prashant Pant" };

    public bool timerHasExpired { get; set; }

    public SolverType solverType { get; } = SolverType.Backtracking;

    public SolverComplexityBucket complexityBucket { get; } =
        SolverComplexityBucket.Exponential;

    public MathematicalFunction timeComplexity { get; } =
        new("|R| * |C| + 2^|U|",
            ", |U| = unknown cells, |R| = rows, |C| = columns");

    public MinesweeperSolver() { }

    public string solve(MINESWEEPER problem) {
        int rows = problem.Rows;
        int cols = problem.Columns;

        int[][] assignment = new int[rows][];
        var unknownCells = new List<(int row, int col)>();

        for (int r = 0; r < rows; r++) {
            assignment[r] = new int[cols];

            for (int c = 0; c < cols; c++) {
                if (problem.grid[r][c] == -1) {
                    assignment[r][c] = -1;
                    unknownCells.Add((r, c));
                } else {
                    assignment[r][c] = 0;
                }
            }
        }

        bool solved = ConstraintsSatisfied(problem, assignment) &&
            Backtrack(problem, assignment, unknownCells, 0);

        if (timerHasExpired)
            return SolveRun.TimedOutAnswer;

        if (!solved)
            return "{}";

        return string.Join(";",
            assignment.Select(row => string.Join(",", row)));
    }

    private bool Backtrack(
        MINESWEEPER problem,
        int[][] assignment,
        List<(int row, int col)> unknownCells,
        int index) {

        if (timerHasExpired)
            return false;

        if (index == unknownCells.Count)
            return true;

        var (row, col) = unknownCells[index];

        // First try a safe cell.
        assignment[row][col] = 0;

        if (AdjacentConstraintsSatisfied(problem, assignment, row, col) &&
            Backtrack(problem, assignment, unknownCells, index + 1))
            return true;

        if (timerHasExpired) {
            assignment[row][col] = -1;
            return false;
        }

        // Then try placing a mine.
        assignment[row][col] = 1;

        if (AdjacentConstraintsSatisfied(problem, assignment, row, col) &&
            Backtrack(problem, assignment, unknownCells, index + 1))
            return true;

        assignment[row][col] = -1;
        return false;
    }

    private static bool ConstraintsSatisfied(MINESWEEPER problem, int[][] assignment) {
        for (int r = 0; r < problem.Rows; r++)
            for (int c = 0; c < problem.Columns; c++)
                if (!ClueSatisfied(problem, assignment, r, c))
                    return false;
        return true;
    }

    private static bool AdjacentConstraintsSatisfied(
        MINESWEEPER problem, int[][] assignment, int row, int col) {
        for (int r = Math.Max(0, row - 1); r <= Math.Min(problem.Rows - 1, row + 1); r++)
            for (int c = Math.Max(0, col - 1); c <= Math.Min(problem.Columns - 1, col + 1); c++)
                if ((r != row || c != col) && !ClueSatisfied(problem, assignment, r, c))
                    return false;
        return true;
    }

    private static bool ClueSatisfied(MINESWEEPER problem, int[][] assignment, int row, int col) {
        int clue = problem.grid[row][col];
        if (clue == -1)
            return true;

        int placedMines = 0;
        int unassigned = 0;
        for (int r = Math.Max(0, row - 1); r <= Math.Min(problem.Rows - 1, row + 1); r++) {
            for (int c = Math.Max(0, col - 1); c <= Math.Min(problem.Columns - 1, col + 1); c++) {
                if (r == row && c == col)
                    continue;
                if (assignment[r][c] == 1)
                    placedMines++;
                else if (assignment[r][c] == -1)
                    unassigned++;
            }
        }
        return placedMines <= clue && placedMines + unassigned >= clue;
    }
}
