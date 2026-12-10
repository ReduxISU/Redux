using API.Interfaces;
using API.DummyClasses;
using API.Problems.NPComplete.NPC_SUDOKU.Solvers;
using API.Problems.NPComplete.NPC_SUDOKU.Verifiers;
using API.Problems.NPComplete.NPC_SUDOKU.Visualizations;
using SPADE;

namespace API.Problems.NPComplete.NPC_SUDOKU;

class SUDOKU : IProblem<SudokuSolver, SudokuVerifier, SudokuVisualization> {

    // --- Fields ---
    public string problemName { get; } = "Sudoku";
    public string problemLink { get; } = "https://en.wikipedia.org/wiki/Sudoku";
    public string formalDefinition { get; } =       //"Sudoku = {{(x_1, y_1, z_1), (x_2, y_2, z_2), ... (x_n, y_n, z_n)} | x_i is int 0-8, y is int 0-8, z is int 1-9}"; //TODO: make this true to the actual format of the problem instance once we decide on that format
        "SUDOKU = {⟨n,C⟩ | n is a perfect square, C ⊆ {0,…,n−1} × {0,…,n−1} × {1,…,n}, " +
        "and there exists an n×n grid H with entries in {1,…,n} satisfying: " +
        "(1) ∀(x,y,z) ∈ C, H[x,y] = z; " +
        "(2) each row contains each value 1…n exactly once; " +
        "(3) each column contains each value 1…n exactly once; " +
        "(4) each √n×√n block contains each value 1…n exactly once }"; //TODO: maybe make this more clear/only be about how to write the problem instance in REDUX

    public string problemDefinition { get; } = "Sudoku is a logic-based, combinatorial number-placement puzzle where the goal is to fill an n x n grid, where n is a perfect square, so that each row, column, and √n x √n block contains all of the integers from 1 to n. The familiar newspaper puzzle is the case n = 9."; //"The problem is meant to represent and solve an instance of a classic sudoku problem. Each tuple describes one of the starting hints - the position (x and y) and the value (z)";
    public string inputDescription { get; } = "A partially filled n x n Sudoku grid of clues, where n is a perfect square";
    public string outputDescription { get; } = "The fully solved n x n grid (n rows of n integers 1-n, rows separated by semicolons) that matches every clue, or {} if the clues admit no solution";
    public string source { get; } = "Yato, Takayuki, and Takahiro Seta. 2003. “Complexity and Completeness of Finding Another Solution and Its Application to Puzzles.” IEICE Transactions on Fundamentals of Electronics, Communications and Computer Sciences E86-A (5): 1052–1060.";
    public string sourceFile { get; } = SourceFile.Path();
    public string sourceLink { get; } = "https://global.ieice.org/en_transactions/fundamentals/10.1587/e86-a_5_1052/_p";
    public const string InstanceGrammar = "n rows of n comma-separated integers (0 for empty, 1-n for clues), rows separated by semicolons, where n is a perfect square (such as 4, 9, or 16)";
    private static readonly string _defaultInstance = "0,0,0,1,0,0,2,0,3;\n0,2,0,0,4,0,5,0,6;\n0,7,0,0,0,6,4,0,0;\n5,0,0,6,0,0,8,0,0;\n0,6,0,4,0,2,0,5,0;\n0,0,4,0,0,9,0,0,7;\n0,0,9,5,0,0,0,4,0;\n7,0,6,0,8,0,0,1,0;\n4,0,3,0,0,7,0,0,0";
    public string defaultInstance { get; } = _defaultInstance;
    public string instanceFormat { get; } = $"Format: {InstanceGrammar} Example: {_defaultInstance}";
    public string certificateFormat { get; } =
        $"Format: {SudokuVerifier.CertificateGrammar} Example: {SudokuVerifier.CertificateExample}";
    public string instance { get; set; } = string.Empty;
    public string wikiName { get; } = "Sudoku";
    public SudokuSolver defaultSolver { get; } = new SudokuSolver();
    public SudokuVerifier defaultVerifier { get; } = new SudokuVerifier();
    public SudokuVisualization defaultVisualization { get; } = new SudokuVisualization();
    // Declared, not derived. Generalized (n x n) Sudoku, which is what this class
    // models, is NP-complete (Yato & Seta, 2003). Fixing the size (such as 9x9) would
    // leave finitely many instances, which is solvable in constant time and so in P.
    public ComplexityClass complexityClass { get; } = ComplexityClass.NPComplete;
    public ProblemType problemType { get; } = ProblemType.GamesAndPuzzles;
    // Variant (#616): Judgement call: no bound or objective; the question is whether the clues can be completed.
    public ProblemVariant problemVariant { get; } = ProblemVariant.Decision;
    // TODO: keep Eric? I think so but not sure
    public string[] contributors { get; } = { "Eric Hill", "Carter Luker", "Collin M Kress", "Danny Fawson" };

    public int[][] grid { get; set; }

    // --- Methods and Constructors ---
    public SUDOKU() : this(_defaultInstance) {

    }

    public SUDOKU(string input) {
        // Parser is not currently working, I wasn't sure how to get SPADE to handle a list of lists/tuples or a set of lists/tuples.

        // StringParser parser = new("{N | N is set}");
        //StringParser parser = new("{N | N subset {(x, y, z) | x is int, y is int, z is int }}");

        // parser.parse(instance);

        // UtilCollection bitslist = parser["y"];
        // SPADE.UtilCollection parsedSet = parser["N"];
        // funcValues = new List<int>();

        // Parses the input string into an n x n grid of ints 0-n (0 = blank), where n is the number of
        // rows and must be a perfect square. Anything else is a parse error.
        instance = input;

        var rows = input.ReplaceLineEndings(string.Empty)
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        int n = rows.Length;
        int blockSize = (int)Math.Sqrt(n);
        if (n == 0 || blockSize * blockSize != n)
            throw new ProblemParseException(problemName, input, $"The number of rows (separated by semicolons) must be a perfect square, such as 4, 9, or 16; got {n}.");

        grid = new int[n][];

        for (int i = 0; i < n; i++) {
            var cells = rows[i].Split(',');
            if (cells.Length != n)
                throw new ProblemParseException(problemName, input, $"Row {i + 1} must have exactly {n} comma-separated values; got {cells.Length}.");

            grid[i] = new int[n];
            for (int j = 0; j < n; j++) {
                if (!int.TryParse(cells[j], System.Globalization.NumberStyles.AllowLeadingWhite | System.Globalization.NumberStyles.AllowTrailingWhite, System.Globalization.CultureInfo.InvariantCulture, out int value) || value > n)
                    throw new ProblemParseException(problemName, input, $"Row {i + 1}, column {j + 1}: '{cells[j].Trim()}' is not an integer 0-{n} (0 means blank).");
                grid[i][j] = value;
            }
        }


        /*int[,] p1 = new int[,]
        {
            {0, 0, 0, 1, 0, 0, 2, 0, 3},
            {0, 2, 0, 0, 4, 0, 5, 0, 6},
            {0, 7, 0, 0, 0, 6, 4, 0, 0},
            {5, 0, 0, 6, 0, 0, 8, 0, 0},
            {0, 6, 0, 4, 0, 2, 0, 5, 0},
            {0, 0, 4, 0, 0, 9, 0, 0, 7},
            {0, 0, 9, 5, 0, 0, 0, 4, 0},
            {7, 0, 6, 0, 8, 0, 0, 1, 0},
            {4, 0, 3, 0, 0, 7, 0, 0, 0},
        };
        //Needs to be in comma seperated string and semicolon seperated rows for the parser to work
        //It should look like this: "0,0,0,1,0,0,2,0,3; 0,2,0,0,4,0,5,0,6; 0,7,0,0,0,6,4,0,0; 5,0,0,6,0,0,8,0,0; 0,6,0,4,0,2,0,5,0; 0,0,4,0,0,9,0,0,7; 0,0,9,5,0,0,0,4,0; 7,0,6,0,8,0,0,1,0; 4,0,3,0,0 ,7 ,  0 ,  0 ,  0"

        int[,] s1 = new int[,]
        {
            { 6, 4, 8, 1, 9, 5, 2, 7, 3 },
            { 3, 2, 1, 7, 4, 8, 5, 9, 6 },
            { 9, 7, 5, 3, 2, 6, 4, 8, 1 },
            { 5, 9, 2, 6, 7, 1, 8, 3, 4 },
            { 8, 6, 7, 4, 3, 2, 1, 5, 9 },
            { 1, 3, 4, 8, 5, 9, 6, 2, 7 },
            { 2, 1, 9, 5, 6, 3, 7, 4, 8 },
            { 7, 5, 6, 9, 8, 4, 3, 1, 2 },
            { 4, 8, 3, 2, 1, 7, 9, 6, 5 },
        };
        //This should look like this: "6,4,8,1,9,5,2,7,3; 3,2,1,7,4,8,5,9,6; 9,7,5,3,2,6,4,8,1; 5,9,2,6,7,1,8,3,4; 8,6,7,4 ,3 ,2 ,1 ,5 ,9; 1 ,3 ,4 ,8 ,5 ,9 ,6 ,2 ,7; 2 ,1 ,9 ,5 ,6 ,3 ,7 ,4 ,8; 7 ,5 ,6 ,9 ,8 ,4 ,3 ,1 ,2; 4 ,8 ,3 ,2 ,1 ,7 ,9 ,6 ,5"

        SudokuSolver solver = new SudokuSolver(p1);
        int[,] solution = solver.solve();
        Debug.Assert(solution.Cast<int>().SequenceEqual(s1.Cast<int>()), "Solver solution does not match expected output");*/
    }
}
