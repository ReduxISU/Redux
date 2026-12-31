using API.Interfaces;
using API.DummyClasses;

using API.Problems.NPComplete.NPC_ZIGZAGNUMBERLINK.Solvers;
using API.Problems.NPComplete.NPC_ZIGZAGNUMBERLINK.Verifiers;

using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;

namespace API.Problems.NPComplete.NPC_ZIGZAGNUMBERLINK;

class ZIGZAGNUMBERLINK : IProblem<NumberlinkIntelligentSolver, NumberlinkVerifier, DummyVisualization> {

    public string problemName { get; } = "Zig-Zag Numberlink";
    public string problemLink { get; } = "https://en.wikipedia.org/wiki/Numberlink";

    public string formalDefinition { get; } = "{(G, T) | G is an M x N grid graph, T = {(s_1,t_1),...,(s_k,t_k)} is a set of k pairs of distinct cells of G (all 2k cells distinct), and there exist k vertex-disjoint paths P_1,...,P_k in G, with P_i from s_i to t_i, such that every cell of G lies on exactly one P_i}";

    public string problemDefinition { get; } = "Numberlink (Flow Free style) is a pathing problem: given an MxN grid and a collection of numbered cell pairs, connect each pair with an orthogonal path so that no two paths share a cell and together the paths cover every cell of the grid. Paths may bend freely (the 'zig-zag' variant).";

    public string inputDescription { get; } = "A grid of non-negative numbers, where each non-zero number appears exactly twice. Zero indicates an empty grid cell.";

    public string outputDescription { get; } = "True or False, whether every pair can be connected by paths that never share a cell and together cover the whole grid";

    public string source { get; } = "Adcock, A., Demaine, E. D., Demaine, M. L., O'Brien, M. P., Reidl, F., Sanchez Villaamil, F., Sullivan, B. D. (2015). Zig-Zag Numberlink is NP-Complete. Journal of Information Processing, 23(3), 239-245.";

    public string sourceLink { get; } = "https://arxiv.org/abs/1410.5845";

    private const string InstanceLayout = "N semicolon (or newline) separated rows of M comma separated non-negative numbers, 0 representing an empty space. Each non-zero number must appear exactly twice.";

    public string sourceFile { get; } = SourceFile.Path();

    // 7x7, 5 pairs, unique solution. Propagation alone cannot finish it (the constraint solver must branch),
    // while plain backtracking visits ~2.2 million nodes and brute force is hopeless (~10^23 candidates).
    private static readonly string _defaultInstance = "0,0,0,0,0,0,0;\n0,0,0,0,0,1,0;\n0,0,2,0,0,0,0;\n0,0,0,0,0,0,0;\n2,0,3,0,0,0,0;\n4,0,1,0,5,4,3;\n0,0,0,0,0,0,5;";

    private static readonly char[] RowSeparators = { ';', '\n', '\r' };

    public string defaultInstance { get; } = _defaultInstance;

    public string instanceFormat { get; } = $"Format: {InstanceLayout} Example: {_defaultInstance}";

    public string certificateFormat { get; } = $"Format: {NumberlinkVerifier.CertificateGrammar} Example: {NumberlinkVerifier.CertificateExample}";

    public string wikiName { get; } = "Numberlink";

    public NumberlinkIntelligentSolver defaultSolver { get; } = new NumberlinkIntelligentSolver();
    public NumberlinkVerifier defaultVerifier { get; } = new NumberlinkVerifier();
    public DummyVisualization defaultVisualization { get; } = new DummyVisualization();

    public ComplexityClass complexityClass { get; } = ComplexityClass.NPComplete;
    public ProblemType problemType { get; } = ProblemType.GamesAndPuzzles;
    public ProblemVariant problemVariant { get; } = ProblemVariant.Decision;

    public string[] contributors { get; } = {
        "Andrija Sevaljevic",
        "Brayden Peck",
        "Charles Johnson"
    };

    public string instance { get; set; } = string.Empty;

    //v Our input grid of enumerated cells (row-major: grid[y][x])
    public int[][] grid { get; set; } = Array.Empty<int[]>();

    //v Spans in each dimension (width = spanX, height = spanY)
    public int spanX { get; set; }
    public int spanY { get; set; }

    //v The pair numbers in ascending order
    internal int[] pairIds { get; private set; } = Array.Empty<int>();

    //v Per pair number: (x, y) of the first endpoint and (x, y) of the second, in row-major order
    internal Dictionary<int, (int ax, int ay, int bx, int by)> endpoints { get; private set; } = new();

    // The instance's sizes for the Big-O precheck (#843): |n| rows and |m| columns.
    public IReadOnlyList<SizeMeasure> SizeMeasures() => [SizeMeasure.Count("n", spanY), SizeMeasure.Count("m", spanX)];

    public ZIGZAGNUMBERLINK() : this(_defaultInstance) { }

    public ZIGZAGNUMBERLINK(string inp) {
        if (string.IsNullOrWhiteSpace(inp))
            throw new ProblemParseException(problemName, inp ?? string.Empty, "instance is empty");

        instance = inp;

        string[] rows = inp.Split(RowSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (rows.Length == 0)
            throw new ProblemParseException(problemName, inp, "instance contains no rows");

        // Read each row in place: the 3SAT reduction builds grids of 100,000 cells and more, where a string per cell is slow.
        int width = rows[0].AsSpan().Count(',') + 1;
        grid = new int[rows.Length][];
        for (int y = 0; y < rows.Length; y++) {
            ReadOnlySpan<char> row = rows[y];
            if (row.Count(',') + 1 != width)
                throw new ProblemParseException(problemName, inp, "all grid rows must have the same number of cells");

            grid[y] = new int[width];
            int x = 0;
            foreach (Range range in row.Split(',')) {
                ReadOnlySpan<char> cell = row[range];
                if (!int.TryParse(cell, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v))
                    throw new ProblemParseException(problemName, inp, $"cell ({x},{y}) is not a valid integer: '{cell.Trim()}'");
                if (v < 0)
                    throw new ProblemParseException(problemName, inp, $"cell ({x},{y}) is negative");

                grid[y][x] = v;
                x++;
            }
        }
        FindPairs();
    }

    /// <summary>
    /// A grid that is already in memory, with the text that says the same. For the 3SAT reduction, whose grids have 100,000
    /// cells and more: reading its own text back took most of its time. The caller makes sure that text and grid agree.
    /// </summary>
    internal ZIGZAGNUMBERLINK(string text, int[][] cells) {
        instance = text;
        grid = cells;
        FindPairs();
    }

    // Fills in the spans, the endpoints and the pair numbers from the grid, and checks that every number appears twice.
    private void FindPairs() {
        spanY = grid.Length;
        spanX = grid[0].Length;
        endpoints = new(spanX * spanY / 2);
        for (int y = 0; y < spanY; y++) {
            int[] row = grid[y];
            for (int x = 0; x < row.Length; x++) {
                int v = row[x];
                if (v == 0) continue;
                // bx is -1 until the second endpoint is found.
                ref var e = ref CollectionsMarshal.GetValueRefOrAddDefault(endpoints, v, out bool seen);
                if (seen && e.bx >= 0)
                    throw new ProblemParseException(problemName, instance, $"number {v} must appear exactly twice but appears more often");
                e = seen ? (e.ax, e.ay, x, y) : (x, y, -1, -1);
            }
        }

        foreach (var (id, e) in endpoints) {
            if (e.bx < 0)
                throw new ProblemParseException(problemName, instance, $"number {id} must appear exactly twice but appears once");
        }

        pairIds = endpoints.Keys.ToArray();
        Array.Sort(pairIds);
    }

    /*
     * Gets the cell at x, y
     * Cells are row-major, so this is a convenience for x,y ordering
     * Returns -1 on OOB
     */
    public int at(int x, int y) {
        if (!in_bounds(x, y))
            return -1;
        return grid[y][x];
    }

    public bool in_bounds(int x, int y) {
        return (0 <= x && x < spanX) && (0 <= y && y < spanY);
    }
}
