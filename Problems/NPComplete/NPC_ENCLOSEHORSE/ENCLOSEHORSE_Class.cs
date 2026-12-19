using System.Text;
using API.Interfaces;
using API.Problems.NPComplete.NPC_ENCLOSEHORSE.Verifiers;

namespace API.Problems.NPComplete.NPC_ENCLOSEHORSE;

/// <summary>
/// Online Enclose Horse: the instance, its parser, and the board geometry that the verifier, every solver and the
/// reduction read the rules from. This class is the single source of truth for the problem in Redux.
/// <para>
/// A meadow is an <see cref="Rows"/> x <see cref="Cols"/> grid holding one horse, which escapes the moment it can
/// stand on a cell of the outer ring. The player commits one set of fences, at most <see cref="FenceBudget"/> of them,
/// on grass cells only; the set wins when the horse cannot reach any ring cell and the grass it still reaches scores
/// at least <see cref="TargetScore"/>. "Online" is the daily-puzzle sense: the board is given up front and the fences
/// are placed against the clock, so a certificate is one committed fence set rather than a play transcript.
/// </para>
/// <para>
/// Cells are numbered 0..<c>Rows</c>*<c>Cols</c>-1 in row-major order and a fence placement is a <c>bool[]</c>
/// indexed by that number. Standing somewhere is not plain grid connectivity: a portal teleports the horse across
/// the board and a gate opens only once the horse has reached the plate it is wired to, so the walkable graph depends
/// on the cells reached so far. <see cref="Analyse"/> is the one place that walks it, so the verifier, the solvers,
/// the picture and the reduction cannot disagree about what a pen holds.
/// </para>
/// <para>
/// Sealing the horse with at most K fences is polynomial on its own (a minimum vertex cut on that graph, portals
/// included), so the NP-completeness of the decision problem is carried by the score target: the cheapest pen is not
/// the richest one, and a rich pen has to keep the grass it wants on one side of its own cut.
/// Documentation/proofs/enclose-horse.md has the proof.
/// </para>
/// </summary>
class ENCLOSEHORSE : IProblem {

    // --- Fields ---
    public string problemName { get; } = "Online Enclose Horse";
    public string problemLink { get; } = "https://enclose.horse";
    public string formalDefinition { get; } = "INSTANCE: An m x n grid whose cells are grass cells c with an integer weight w(c) (default 1; negative for a bee), water cells, obstacle cells, exactly one start cell s, portal cells paired with the portal cell at another coordinate (traversable in both directions), and gate cells wired to a plate cell (the gate may be entered only once its plate has been reached). Only a grass cell can hold a fence. A fence budget K in N and a score target T in Z. QUESTION: Is there a set F of at most K grass cells such that, in the graph on the non-fenced grass, portal, gate, plate and start cells with an edge between orthogonally adjacent cells and between the two ends of every portal pair, no cell of the outer ring {(r,c) | r in {0,m-1} or c in {0,n-1}} is reachable from s while every gate entered has already had its plate reached, and the sum of w(c) over the reachable grass cells c is at least T? The instance is only asked for when no fences at all leaves the horse able to reach the ring, which rules out a board that is already solved and keeps \"{}\" meaning one thing.";
    public string problemDefinition { get; } = "Enclose Horse is a daily web puzzle: a rectangular meadow holding one horse, and grass you tap to turn into fences. The horse runs off the board the moment it can reach a tile on its edge, so the fences have to close a pen around it, and a fence only fits on grass. Water, rocks, the horse's own tile and the two tiles of a portal pair cannot be fenced; a gate hands the horse through a wall as soon as it has stepped on the pressure plate it is wired to, so a pen can spring open from the inside. The grass left inside the pen scores points (a cherry is worth 3, a golden apple 10, a bee -5), so the puzzle wants a pen that is closed, cheap and still rich. This is the decision form of that game: place at most K fences, keep the horse off every edge tile, and score at least T.";
    public string inputDescription { get; } = "Rows of cells written (.,.,H,...) and separated by commas, all inside one pair of parentheses, followed by |K=<fence budget>|T=<score target>. Cell symbols: '.' grass, optionally followed by its weight as in '.-5' (or the game's items 'F' = 3, 'A' = 10, 'B' = -5), '~' water, 'O' obstacle, 'H' the horse's start cell, 'P(r,c)' a portal paired with the portal at (r,c), 'g(r,c)' a gate that opens when the plate at (r,c) is reached, 'p(r,c)' that plate. Rows are numbered top to bottom and columns left to right, from 0.";
    public string outputDescription { get; } = "The meadow with a fence on each fenced grass cell, written as the set {(r,c),...} of their coordinates; '{}' when no set of at most K fences both keeps the horse away from every edge tile and scores at least T.";
    public string source { get; } = "Enclose Horse, daily web puzzle (PlayBloom). Rules as published at https://enclosehorse.com/how-to-play.";
    public string sourceLink { get; } = "https://enclosehorse.com/how-to-play";
    public string sourceFile { get; } = SourceFile.Path();
    private static readonly string _defaultInstance = """
    (
    (., ., ., ., ., .),
    (., ., ., ., ., .),
    (., ., H, ., O, .),
    (., ., ., ., ., .),
    (., O, ., ., O, .),
    (., ., ., ., ., .)
    | K=7 | T=3
    )
    """;
    public string defaultInstance { get; } = _defaultInstance;
    public string instanceSource { get; } = "Modelled on the daily puzzles at https://enclose.horse, which the author checks with an exact solver; the 6 x 6 board above is a hand-made example of the same rules.";
    // Short descriptive sentence with a concrete example. Consumed by
    // /ProblemProvider/info and by parse-error responses; this is the
    // canonical place to tell an LLM (or a human, or the GUI) what
    // shape your instance/certificate strings take.
    public string instanceFormat { get; } = $"Comma-separated rows of comma-separated cells inside one pair of parentheses, then |K=<fence budget>|T=<score target>. Cells: {GRASS} grass (optionally weighted, {GRASS}-5), F cherry, A apple, B bee, {WATER} water, {BLOCK} obstacle, {HORSE} horse, P(r,c) portal, g(r,c) gate, p(r,c) plate. Example: {Compact(_defaultInstance)}";
    public string certificateFormat { get; } = $"The fenced grass cells as a set of 0-indexed (row,col) pairs: {{(r,c),(r,c),...}}, with \"{{}}\" meaning no solution. Example (default instance): {EncloseHorseVerifier.CertificateExample}";
    public string instance { get; set; } = string.Empty;
    public string wikiName { get; } = ""; // Deprecated, do not implement
    public string[] contributors { get; } = { "Andrija Sevaljevic" };
    public ComplexityClass complexityClass { get; } = ComplexityClass.NPComplete;
    public ProblemType problemType { get; } = ProblemType.GamesAndPuzzles;
    public ProblemVariant problemVariant { get; } = ProblemVariant.Decision;

    // --- Cell kinds ---

    // Every cell is stored as one of these seven characters, in row-major order.
    internal const char GRASS = '.';
    internal const char WATER = '~';
    internal const char BLOCK = 'O';
    internal const char HORSE = 'H';
    internal const char PORTAL = 'P';
    internal const char GATE = 'g';
    internal const char PLATE = 'p';

    // The game's scored items, which are grass cells with a fixed weight.
    internal const int CHERRY = 3;
    internal const int GOLDEN_APPLE = 10;
    internal const int BEE = -5;

    // How a fence and an escape are drawn (see EncloseHorseVisualization).
    internal const char FENCE = 'X';
    internal const char ESCAPE = '!';

    // Up, down, left, right.
    private static readonly (int dr, int dc)[] Directions = { (-1, 0), (1, 0), (0, -1), (0, 1) };

    // An instance is at most 200 x 200 cells with weights, K and T inside +/-1e9: big enough for any daily
    // puzzle and for every reduction board in this repo, small enough that one construction cannot be talked
    // into allocating a huge grid, and so that a score sum (|B| cells of |w| each) stays inside an int.
    internal const int MaxRows = 200;
    internal const int MaxCols = 200;
    internal const int MaxMagnitude = 1_000_000_000;

    // --- Geometry (internal: built once per instance, read by the verifier, the solvers and the picture) ---

    internal int Rows { get; private set; }
    internal int Cols { get; private set; }
    internal int Cells { get; private set; }

    /// <summary>Cell id to its kind, one of the seven characters above.</summary>
    internal char[] Kind { get; private set; } = Array.Empty<char>();

    /// <summary>Cell id to the points its grass is worth; 0 on every non-grass cell.</summary>
    internal int[] Weight { get; private set; } = Array.Empty<int>();

    /// <summary>
    /// Cell id to the far end of its non-local edge: the mate of a portal, the plate of a gate, or the gate a plate
    /// opens; -1 for an ordinary cell. Portal pairs point at each other, and so do a gate and its plate, but only the
    /// gate side is locked (see <see cref="Locked"/>).
    /// </summary>
    internal int[] Partner { get; private set; } = Array.Empty<int>();

    /// <summary>True exactly for gate cells, which the horse may enter only once its plate has been reached.</summary>
    internal bool[] Locked { get; private set; } = Array.Empty<bool>();

    /// <summary>True exactly for grass cells, the only ones a fence may stand on.</summary>
    internal bool[] Buildable { get; private set; } = Array.Empty<bool>();

    /// <summary>True for the cells of the outer ring: standing on any of them is an escape.</summary>
    internal bool[] Edge { get; private set; } = Array.Empty<bool>();

    /// <summary>Cell id to the ids of its orthogonal in-grid neighbours.</summary>
    internal int[][] Adj { get; private set; } = Array.Empty<int[]>();

    /// <summary>Id of the horse's own cell, which never holds a fence and from which every pen is measured.</summary>
    internal int Start { get; private set; } = -1;

    /// <summary>Grass cells per row and per column: what a straight cut across that line has to pay for.</summary>
    internal int[] RowGrass { get; private set; } = Array.Empty<int>();
    internal int[] ColGrass { get; private set; } = Array.Empty<int>();

    /// <summary>Number of grass cells: the number of cells a fence placement chooses between.</summary>
    internal int GrassCount { get; private set; }

    /// <summary>Number of portal pairs plus gate/plate pairs: the non-local edges of the walkable graph.</summary>
    internal int PairCount { get; private set; }

    /// <summary>The largest |weight| of any grass cell, bounded so a pen's score sum stays inside an int.</summary>
    internal int MaxWeight { get; private set; }

    internal int FenceBudget { get; private set; }
    internal int TargetScore { get; private set; }

    // --- Methods and Constructors ---

    public ENCLOSEHORSE() : this(_defaultInstance) {

    }

    public ENCLOSEHORSE(string stringInstance) {
        instance = stringInstance;

        (Cell[][] board, int budget, int target) = Parse(stringInstance);
        FenceBudget = budget;
        TargetScore = target;
        Build(board);
    }

    /// <summary>
    /// The instance's sizes for the Big-O precheck (#843): |B| cells, |P| non-local edges, and the two numbers
    /// K and T. A solver's Big-O names these (see <see cref="SizeMeasure"/>).
    /// </summary>
    public IReadOnlyList<SizeMeasure> SizeMeasures() => [
        SizeMeasure.Count("B", Cells),
        SizeMeasure.Count("P", PairCount),
        SizeMeasure.Number("K", FenceBudget),
        SizeMeasure.Number("T", TargetScore)
    ];

    /// <summary>Row of a cell id.</summary>
    internal int RowOf(int id) => id / Cols;

    /// <summary>Column of a cell id.</summary>
    internal int ColOf(int id) => id % Cols;

    /// <summary>Id of a coordinate; the caller has checked that it is on the board.</summary>
    internal int IdOf(int row, int col) => row * Cols + col;

    internal bool InBounds(int row, int col) => row >= 0 && row < Rows && col >= 0 && col < Cols;

    /// <summary>(row, column) of a cell id, as a certificate element.</summary>
    internal string CellName(int id) => $"({RowOf(id)},{ColOf(id)})";

    /// <summary>The largest number of cells one step of a walk can visit: four in the grid plus one portal.</summary>
    private const int MaxDegree = 5;

    /// <summary>
    /// Fills <paramref name="buffer"/> with the cells the horse can step to from <paramref name="u"/> under a fence
    /// set, and returns how many: its traversable in-grid neighbours, plus the far end of its portal or the plate its
    /// gate opens. A gate is reachable through its own cell only, so only the plate side contributes a non-local step.
    /// </summary>
    internal int NeighboursInto(int u, bool[] fenced, bool[] reached, int[] buffer) {
        int count = 0;
        foreach (int v in Adj[u]) {
            if (Traversable(v, fenced, reached)) {
                buffer[count++] = v;
            }
        }
        int p = Partner[u];
        if (p >= 0 && !Locked[u] && Traversable(p, fenced, reached)) {
            buffer[count++] = p;
        }
        return count;
    }

    /// <summary>
    /// True when the horse can stand on <paramref name="v"/>: it holds no fence, is neither water nor an obstacle,
    /// and is not a gate whose plate is still unreached.
    /// </summary>
    internal bool Traversable(int v, bool[] fenced, bool[] reached) =>
        !fenced[v] && Kind[v] != WATER && Kind[v] != BLOCK && (!Locked[v] || reached[Partner[v]]);

    /// <summary>
    /// The pen a fence set leaves the horse: where it can stand, whether any of that touches the edge of the board,
    /// and what the reachable grass scores. A plate can open a gate that reaches a new plate, so reachability is a
    /// least fixpoint: the walk is repeated until a round adds no cell, and because a gate never shuts again the
    /// rounds are monotone and there are at most one per locked gate. O(|B| * (|B| + |P|)) time, O(|B|) memory.
    /// </summary>
    internal Enclosure Analyse(bool[] fenced) {
        if (fenced.Length != Cells) {
            throw new ArgumentException($"A fence placement needs one entry per cell ({Cells}), received {fenced.Length}.", nameof(fenced));
        }

        bool[] reached = new bool[Cells];
        int[] parent = new int[Cells];
        Array.Fill(parent, -1);
        if (fenced[Start]) {
            // Not a fence set the game allows (the horse's own tile takes no fence); IsSolution refuses it, and the
            // picture of it is the empty pen, which is what the horse would be left with.
            return new Enclosure(reached, -1, 0, 0, parent);
        }
        reached[Start] = true;

        int[] buffer = new int[MaxDegree];
        var queue = new Queue<int>();
        int reachedBefore = -1;
        while (true) {
            // Re-walk from everything reached so far: a plate can open a gate that reaches a new plate, and the
            // step to a gate is only offered by NeighboursInto once its plate has been reached.
            for (int i = 0; i < Cells; i++) {
                if (reached[i]) {
                    queue.Enqueue(i);
                }
            }
            while (queue.Count > 0) {
                int u = queue.Dequeue();
                int degree = NeighboursInto(u, fenced, reached, buffer);
                for (int k = 0; k < degree; k++) {
                    int v = buffer[k];
                    if (!reached[v]) {
                        reached[v] = true;
                        parent[v] = u;
                        queue.Enqueue(v);
                    }
                }
            }
            // An escape ends the walk: no fence set is worth judging once the horse is off the board.
            int escaped = -1;
            for (int i = 0; i < Cells; i++) {
                if (reached[i] && Edge[i]) {
                    escaped = i;
                    break;
                }
            }
            if (escaped >= 0) {
                (int score, int potential) = Scored(reached);
                return new Enclosure(reached, escaped, score, potential, parent);
            }
            int now = CountTrue(reached);
            if (now == reachedBefore) {
                (int score, int potential) = Scored(reached);
                return new Enclosure(reached, -1, score, potential, parent);
            }
            reachedBefore = now;
        }
    }

    /// <summary>
    /// What the grass the horse can reach scores (<see cref="Enclosure.Score"/>), and the best any smaller pen of
    /// this one could score (<see cref="Enclosure.Potential"/>: the same sum keeping only the positive cells, since
    /// fencing more can only take cells out of the pen and dropping a bee is a gain).
    /// </summary>
    private (int score, int potential) Scored(bool[] reached) {
        long score = 0, potential = 0;
        for (int i = 0; i < Cells; i++) {
            if (!reached[i] || !Buildable[i]) {
                continue;
            }
            score += Weight[i];
            if (Weight[i] > 0) {
                potential += Weight[i];
            }
        }
        // CheckInstance bounds the board so both sums fit an int.
        return ((int)score, (int)potential);
    }

    /// <summary>How many entries of a per-cell flag array are set.</summary>
    internal static int CountTrue(bool[] flags) {
        int count = 0;
        foreach (bool b in flags) {
            if (b) count++;
        }
        return count;
    }

    /// <summary>
    /// Reads certificate text as a fence placement: <c>{(r,c),...}</c>, 0-indexed, where <c>"{}"</c> and the empty
    /// string mean no fences at all and whitespace between elements is ignored. Returns null when the text names a
    /// coordinate off the board, which is not a fence set for this instance.
    /// </summary>
    internal bool[]? ParseFences(string certificate) {
        Scanner scan = new(certificate, detail => new CertificateParseException(this, certificate, detail));
        List<(int row, int col)> cells = scan.ReadCoordinateSet("fence set");

        bool[]? fenced = new bool[Cells];
        foreach ((int row, int col) in cells) {
            if (!InBounds(row, col)) {
                return null;
            }
            fenced[IdOf(row, col)] = true; // the same cell twice is still one fence
        }
        return fenced;
    }

    /// <summary>
    /// True when <paramref name="fenced"/> is a legal winning pen: no fence on a cell the game will not take one
    /// (a fence on water is not a different puzzle, it is not a puzzle), at most <see cref="FenceBudget"/> fences,
    /// the horse kept off every edge cell, and at least <see cref="TargetScore"/> points of grass left inside.
    /// </summary>
    internal bool IsSolution(bool[] fenced) {
        for (int i = 0; i < Cells; i++) {
            if (fenced[i] && !Buildable[i]) {
                return false;
            }
        }
        if (CountTrue(fenced) > FenceBudget) {
            return false;
        }
        Enclosure pen = Analyse(fenced);
        return !pen.Escaped && pen.Score >= TargetScore;
    }

    /// <summary>Writes a fence placement as a certificate: the set of fenced cells, in row-major order.</summary>
    internal string Format(bool[] fenced) {
        var sb = new StringBuilder("{");
        bool first = true;
        for (int i = 0; i < Cells; i++) {
            if (!fenced[i]) continue;
            if (!first) sb.Append(',');
            sb.Append(CellName(i));
            first = false;
        }
        return sb.Append('}').ToString();
    }

    /// <summary>
    /// The board as one character per cell, for the picture: the instance's kinds with a fence <see cref="FENCE"/>
    /// over the grass cells <paramref name="fenced"/> selects (null for none).
    /// </summary>
    internal char[] ToGrid(bool[]? fenced) {
        char[] grid = (char[])Kind.Clone();
        if (fenced != null) {
            for (int i = 0; i < Cells && i < fenced.Length; i++) {
                if (fenced[i] && Buildable[i]) {
                    grid[i] = FENCE;
                }
            }
        }
        return grid;
    }

    /// <summary>The board as text, one line per row, with the fences of <paramref name="fenced"/> drawn in.</summary>
    internal string Render(bool[]? fenced) {
        char[] grid = ToGrid(fenced);
        var sb = new StringBuilder();
        for (int r = 0; r < Rows; r++) {
            sb.AppendLine(string.Join(" ", Enumerable.Range(0, Cols).Select(c => grid[IdOf(r, c)])));
        }
        return sb.ToString();
    }

    /// <summary>Builds a board programmatically instead of writing its text out (used by the reduction and by tests).</summary>
    internal BoardBuilder Board(int rows, int cols) => new(rows, cols);

    // Lays out the parsed board: cell kinds and weights first, then the non-local edges, whose endpoints are named
    // by coordinate and so can only be wired once the whole board is known.
    private void Build(Cell[][] board) {
        Rows = board.Length;
        Cols = board[0].Length;
        Cells = Rows * Cols;
        Kind = new char[Cells];
        Weight = new int[Cells];
        Partner = new int[Cells];
        Locked = new bool[Cells];
        Buildable = new bool[Cells];
        Edge = new bool[Cells];
        Adj = new int[Cells][];
        RowGrass = new int[Rows];
        ColGrass = new int[Cols];
        Array.Fill(Partner, -1);

        for (int r = 0; r < Rows; r++) {
            for (int c = 0; c < Cols; c++) {
                Cell cell = board[r][c];
                int id = IdOf(r, c);
                Kind[id] = cell.kind;
                Weight[id] = cell.weight;
                Buildable[id] = cell.kind == GRASS;
                Edge[id] = r == 0 || r == Rows - 1 || c == 0 || c == Cols - 1;
                if (Buildable[id]) {
                    GrassCount++;
                    RowGrass[r]++;
                    ColGrass[c]++;
                    MaxWeight = Math.Max(MaxWeight, Math.Abs(cell.weight));
                }
                if (cell.kind == HORSE) {
                    if (Start >= 0) {
                        throw Bad($"the board has two {HORSE} cells, at {Name(RowOf(Start), ColOf(Start))} and at {Name(r, c)}; the horse starts in one place");
                    }
                    Start = id;
                }
                var neighbours = new List<int>(4);
                for (int d = 0; d < Directions.Length; d++) {
                    int nr = r + Directions[d].dr, nc = c + Directions[d].dc;
                    if (nr >= 0 && nr < Rows && nc >= 0 && nc < Cols) {
                        neighbours.Add(IdOf(nr, nc));
                    }
                }
                Adj[id] = neighbours.ToArray();
            }
        }
        Link(board);
        CheckInstance();
    }

    // Wires the portals and gate/plate pairs the board names, and checks that each of them points back.
    private void Link(Cell[][] board) {
        for (int r = 0; r < Rows; r++) {
            for (int c = 0; c < Cols; c++) {
                Cell cell = board[r][c];
                if (cell.kind is not (PORTAL or GATE or PLATE)) {
                    continue;
                }
                char wanted = cell.kind == PORTAL ? PORTAL : (cell.kind == GATE ? PLATE : GATE);
                if (!InBounds(cell.linkRow, cell.linkCol)) {
                    throw Bad($"{Name(cell.kind)} at {Name(r, c)} points outside the {Rows} x {Cols} board, to ({cell.linkRow},{cell.linkCol})");
                }
                int other = IdOf(cell.linkRow, cell.linkCol);
                if (Kind[other] != wanted) {
                    throw Bad($"{Name(cell.kind)} at {Name(r, c)} points at ({cell.linkRow},{cell.linkCol}), which is {Name(Kind[other])}, not the {Name(wanted)} it needs");
                }
                Cell mate = board[cell.linkRow][cell.linkCol];
                if (mate.linkRow != r || mate.linkCol != c) {
                    throw Bad($"{Name(cell.kind)} at {Name(r, c)} points at ({cell.linkRow},{cell.linkCol}), which points at ({mate.linkRow},{mate.linkCol}) instead of back");
                }
                Partner[IdOf(r, c)] = other;
                Locked[IdOf(r, c)] = cell.kind == GATE;
                PairCount++;
            }
        }
        PairCount /= 2; // every pair is met from both of its cells
    }

    // The rules an instance has to obey before any fence set can be asked about it.
    private void CheckInstance() {
        if (Start < 0) {
            throw Bad($"the board has no {HORSE} cell to start the horse on");
        }
        if (GrassCount == 0) {
            throw Bad("the board has no grass cell, so no fence can be placed and no pen can score");
        }
        // The empty fence set has to lose, or "{}" would have two meanings: the certificate grammar writes a pen of
        // no fences as "{}" and the API hands out "{}" for "there is no answer". A board the horse cannot escape
        // from on its own is a puzzle that is already solved, so the instance grammar asks for one it can.
        if (!Analyse(new bool[Cells]).Escaped) {
            throw Bad("the horse cannot reach the edge of the board even with no fences at all, so there is nothing to enclose");
        }
        if (FenceBudget > Cells) {
            // Fencing more cells than the board has is either a typo or an attempt to make |K| enormous for the
            // precheck; either way it buys the player nothing, so the instance grammar does not allow it.
            throw Bad($"the fence budget K={FenceBudget} is more than the {Cells} cells of the board");
        }
        if (Math.Abs((long)TargetScore) > MaxMagnitude) {
            throw Bad($"the score target T={TargetScore} is outside [+/-]{MaxMagnitude}");
        }
        if ((long)GrassCount * MaxWeight > int.MaxValue) {
            throw Bad($"the grass of this board can score past the range of an int ({GrassCount} cells worth up to {MaxWeight} each)");
        }
    }

    private ProblemParseException Bad(string detail) => new(problemName, instance, detail);

    private static string Name(char kind) => kind switch {
        GRASS => "grass cell",
        WATER => "water cell",
        BLOCK => "obstacle",
        HORSE => "horse",
        PORTAL => "portal",
        GATE => "gate",
        PLATE => "pressure plate",
        _ => $"cell '{kind}'",
    };

    private static string Name(int row, int col) => $"({row},{col})";

    // --- Parsing ---

    // One cell of a board, as its text token reads: its kind, the points its grass is worth, and, for the three
    // kinds that reach across the board, the coordinate it is wired to.
    internal readonly record struct Cell(char kind, int weight, int linkRow, int linkCol, int row, int col);

    /*
     * The instance grammar, read by hand: SPADE does not parse a nested grid yet (as of 12-18-2026), and the
     * cells of this one carry an optional weight and an optional coordinate pair, so neither a plain character
     * grid nor SPADE would do.
     *
     *   input   ::= '(' row ( ',' row )* ( '|' named )* ')'
     *   row     ::= '(' cell ( ',' cell )* ')'
     *   cell    ::= '.' int? | 'F' | 'A' | 'B' | '~' | 'O' | 'H'
     *             | 'P' '(' int ',' int ')' | 'g' '(' int ',' int ')' | 'p' '(' int ',' int ')'
     *   named   ::= 'K' '=' int | 'T' '=' int
     *
     * Whitespace between tokens is ignored, K and T may come in either order, and every coordinate is written
     * by row then column, 0-indexed, as the cells of the board are numbered.
     */
    private static (Cell[][] board, int budget, int target) Parse(string input) {
        if (string.IsNullOrWhiteSpace(input)) {
            throw new ProblemParseException("Online Enclose Horse", input, "instance is empty");
        }
        Scanner scan = new(input, detail => new ProblemParseException("Online Enclose Horse", input, detail));
        scan.Expect('(');

        var rows = new List<Cell[]>();
        int index = 0;
        scan.SkipWhitespace();
        if (scan.Peek == '(') {
            do {
                rows.Add(scan.ReadRow(index++));
            } while (scan.TryConsume(','));
        }
        int budget = -1, target = int.MinValue;
        while (scan.TryConsume('|')) {
            string part = scan.ReadWord();
            scan.Expect('=');
            int value = scan.ReadNumber($"the value of {part}");
            switch (part) {
                case "K":
                    if (budget >= 0) throw scan.Fail("the instance gives a fence budget twice");
                    budget = value;
                    break;
                case "T":
                    if (target != int.MinValue) throw scan.Fail("the instance gives a score target twice");
                    target = value;
                    break;
                default:
                    throw scan.Fail($"unknown part '{part}'; the only named parts are K, the fence budget, and T, the score target");
            }
        }
        scan.Expect(')');
        scan.SkipWhitespace();
        if (!scan.AtEnd) {
            throw scan.Fail($"unexpected trailing characters at {scan.Location()}");
        }

        if (rows.Count == 0) {
            throw scan.Fail("the board has no rows; write it as (.,.,.)(.,H,.)-style rows inside one pair of parentheses");
        }
        if (budget < 0) {
            throw scan.Fail("the instance does not say how many fences are allowed; write |K=6 after the rows");
        }
        if (target == int.MinValue) {
            throw scan.Fail("the instance does not say what score the pen must reach; write |T=3 after the rows");
        }
        int cols = rows[0].Length;
        if (rows.Count > MaxRows || cols > MaxCols) {
            throw scan.Fail($"the board is {rows.Count} x {cols}; at most {MaxRows} rows and {MaxCols} columns are allowed");
        }
        for (int r = 1; r < rows.Count; r++) {
            if (rows[r].Length != cols) {
                throw scan.Fail($"row {r} has {rows[r].Length} cells but row 0 has {cols}; every row must be the same width");
            }
        }
        return (rows.ToArray(), budget, target);
    }

    // Rewrites instance text as a single line, for the one-line example in `instanceFormat`.
    internal static string Compact(string input) =>
        string.Concat(input.Split('\n').Select(line => line.Trim())).Replace(" ", "");

    /// <summary>A position-tracking reader over instance or certificate text, shared by both parsers.</summary>
    private sealed class Scanner {
        private readonly string _input;
        private readonly Func<string, Exception> _fail;
        private int _pos;

        internal Scanner(string input, Func<string, Exception> fail) {
            _input = input;
            _fail = fail;
        }

        internal Exception Fail(string detail) => _fail($"{detail} (at {Location()})");

        internal void SkipWhitespace() {
            while (_pos < _input.Length && char.IsWhiteSpace(_input[_pos])) {
                _pos++;
            }
        }

        /// <summary>The next character that is not whitespace, or '\0' at the end of the input.</summary>
        internal char Peek {
            get {
                SkipWhitespace();
                return _pos < _input.Length ? _input[_pos] : '\0';
            }
        }

        internal bool AtEnd {
            get {
                SkipWhitespace();
                return _pos >= _input.Length;
            }
        }

        // 1-based line and column of the current position, so a message matches what the caller sees,
        // including a multi-line instance.
        internal string Location() {
            int line = 1, lineStart = 0;
            for (int i = 0; i < _pos && i < _input.Length; i++) {
                if (_input[i] == '\n') {
                    line++;
                    lineStart = i + 1;
                }
            }
            return $"line {line}, column {_pos - lineStart + 1}";
        }

        internal void Expect(char c) {
            SkipWhitespace();
            if (_pos >= _input.Length || _input[_pos] != c) {
                throw Fail($"expected '{c}' but found {(_pos >= _input.Length ? "end of input" : $"'{_input[_pos]}'")}");
            }
            _pos++;
        }

        internal bool TryConsume(char c) {
            SkipWhitespace();
            if (_pos < _input.Length && _input[_pos] == c) {
                _pos++;
                return true;
            }
            return false;
        }

        internal string ReadWord() {
            SkipWhitespace();
            int start = _pos;
            while (_pos < _input.Length && char.IsLetter(_input[_pos])) {
                _pos++;
            }
            if (_pos == start) {
                throw Fail($"expected a part name (K or T) but found {(_pos >= _input.Length ? "end of input" : $"'{_input[_pos]}'")}");
            }
            return _input[start.._pos];
        }

        /// <summary>Reads a signed integer, bounded so no later sum can overflow.</summary>
        internal int ReadNumber(string what) {
            SkipWhitespace();
            int start = _pos;
            if (_pos < _input.Length && (_input[_pos] == '-' || _input[_pos] == '+')) {
                _pos++;
            }
            int digits = _pos;
            while (_pos < _input.Length && char.IsAsciiDigit(_input[_pos])) {
                _pos++;
            }
            if (_pos == digits) {
                _pos = start;
                throw Fail($"expected a number for {what} but found {(_pos >= _input.Length ? "end of input" : $"'{_input[_pos]}'")}");
            }
            string text = _input[start.._pos];
            if (!int.TryParse(text, out int value) || Math.Abs((long)value) > MaxMagnitude) {
                throw Fail($"{what} is '{text}', which must be an integer inside [+/-]{MaxMagnitude}");
            }
            return value;
        }

        /// <summary>Reads "(row,col)" and hands back the two numbers without judging them.</summary>
        internal (int row, int col) ReadCoordinates(string what) {
            Expect('(');
            int row = ReadNumber($"{what} row");
            Expect(',');
            int col = ReadNumber($"{what} column");
            Expect(')');
            return (row, col);
        }

        // Reads one cell token. `row` and `col` place it, for the error messages and for the Cell itself.
        private Cell ReadCell(int row, int col) {
            SkipWhitespace();
            if (_pos >= _input.Length) {
                throw Fail($"row {row} ends before cell {col}");
            }
            char c = _input[_pos];
            switch (c) {
                case GRASS:
                    _pos++;
                    return new Cell(GRASS, ReadWeightSuffix(), -1, -1, row, col);
                case 'F':
                    _pos++;
                    return new Cell(GRASS, CHERRY, -1, -1, row, col);
                case 'A':
                    _pos++;
                    return new Cell(GRASS, GOLDEN_APPLE, -1, -1, row, col);
                case 'B':
                    _pos++;
                    return new Cell(GRASS, BEE, -1, -1, row, col);
                case WATER:
                case BLOCK:
                case HORSE:
                    _pos++;
                    if (PeekIsDigit()) {
                        throw Fail($"'{c}' names a {Name(c)}, which cannot carry a score; only a '{GRASS}' cell can");
                    }
                    return new Cell(c, 0, -1, -1, row, col);
                case PORTAL:
                case GATE:
                case PLATE: {
                        _pos++;
                        (int linkRow, int linkCol) = ReadCoordinates($"the cell the '{c}' at ({row},{col}) points at");
                        return new Cell(c, 0, linkRow, linkCol, row, col);
                    }
                default:
                    throw Fail($"invalid cell character '{c}' in row {row}, cell {col}; allowed: '{GRASS}' grass, F, A, B, '{WATER}' water, '{BLOCK}' obstacle, '{HORSE}' horse, P(r,c) portal, g(r,c) gate, p(r,c) plate");
            }
        }

        private bool PeekIsDigit() {
            SkipWhitespace();
            return _pos < _input.Length && (char.IsAsciiDigit(_input[_pos]) || ((_input[_pos] == '-' || _input[_pos] == '+') && _pos + 1 < _input.Length && char.IsAsciiDigit(_input[_pos + 1])));
        }

        // A grass cell may carry its score: ".-5" is grass worth -5, a bare "." is worth 1.
        private int ReadWeightSuffix() {
            if (!PeekIsDigit()) {
                return 1;
            }
            return ReadNumber("the score of a grass cell");
        }

        // Reads "(.,.,H)" and returns its cells. The row keeps its text position so a bad cell can be named.
        internal Cell[] ReadRow(int index) {
            Expect('(');
            var cells = new List<Cell>();
            do {
                cells.Add(ReadCell(index, cells.Count));
            } while (TryConsume(','));
            Expect(')');
            if (cells.Count == 0) {
                throw Fail($"row {index} has no cells");
            }
            return cells.ToArray();
        }

        /// <summary>
        /// Reads a certificate: <c>"{(r,c),(r,c),..."}</c>, or <c>"{}"</c> (and the empty string, which the API hands
        /// a verifier before it looks) for the empty set. Coordinates are handed back unjudged.
        /// </summary>
        internal List<(int row, int col)> ReadCoordinateSet(string what) {
            var cells = new List<(int row, int col)>();
            SkipWhitespace();
            if (_input.Length == 0 || AtEnd) {
                return cells;
            }
            Expect('{');
            SkipWhitespace();
            if (TryConsume('}')) {
                return cells;
            }
            do {
                cells.Add(ReadCoordinates(what));
            } while (TryConsume(','));
            Expect('}');
            SkipWhitespace();
            if (!AtEnd) {
                throw Fail($"unexpected trailing characters after the {what}");
            }
            return cells;
        }
    }

    /// <summary>
    /// A board built cell by cell instead of from text, for the reduction and for tests: start from grass, place
    /// the horse, water, rocks, items and portal pairs, then hand <see cref="Build(int, int)"/> the budget and the
    /// target. It writes the same instance text a person would, so whatever it produces goes through the parser.
    /// </summary>
    internal sealed class BoardBuilder {
        private readonly Cell[,] _cells;

        internal int Rows { get; }
        internal int Cols { get; }

        internal BoardBuilder(int rows, int cols) {
            if (rows < 1 || cols < 1 || rows > MaxRows || cols > MaxCols) {
                throw new ArgumentException($"a board is between 1 x 1 and {MaxRows} x {MaxCols} cells, received {rows} x {cols}");
            }
            Rows = rows;
            Cols = cols;
            _cells = new Cell[rows, cols];
            for (int r = 0; r < rows; r++) {
                for (int c = 0; c < cols; c++) {
                    _cells[r, c] = new Cell(GRASS, 1, -1, -1, r, c);
                }
            }
        }

        internal Cell At(int row, int col) => _cells[row, col];

        /// <summary>Puts a cell of some kind at (row, column); grass is worth <paramref name="weight"/> points.</summary>
        internal BoardBuilder Set(int row, int col, char kind, int weight = 1) {
            if (row < 0 || row >= Rows || col < 0 || col >= Cols) {
                throw new ArgumentOutOfRangeException(nameof(row), $"({row},{col}) is outside a {Rows} x {Cols} board");
            }
            _cells[row, col] = new Cell(kind, kind == GRASS ? weight : 0, -1, -1, row, col);
            return this;
        }

        /// <summary>Makes (row, column) grass worth <paramref name="weight"/> points.</summary>
        internal BoardBuilder Score(int row, int col, int weight) => Set(row, col, GRASS, weight);

        /// <summary>Places the horse.</summary>
        internal BoardBuilder Horse(int row, int col) => Set(row, col, HORSE);

        /// <summary>Places a portal pair: each cell teleports the horse to the other.</summary>
        internal BoardBuilder Portal(int row1, int col1, int row2, int col2) {
            _cells[row1, col1] = new Cell(PORTAL, 0, row2, col2, row1, col1);
            _cells[row2, col2] = new Cell(PORTAL, 0, row1, col1, row2, col2);
            return this;
        }

        /// <summary>Places a gate and the plate that opens it. The gate may be entered once the plate can be stood on.</summary>
        internal BoardBuilder Gate(int gateRow, int gateCol, int plateRow, int plateCol) {
            _cells[gateRow, gateCol] = new Cell(GATE, 0, plateRow, plateCol, gateRow, gateCol);
            _cells[plateRow, plateCol] = new Cell(PLATE, 0, gateRow, gateCol, plateRow, plateCol);
            return this;
        }

        /// <summary>The instance text for this board, its fence budget and its score target.</summary>
        internal string ToInput(int budget, int target) {
            var sb = new StringBuilder("(");
            for (int r = 0; r < Rows; r++) {
                if (r > 0) sb.Append(',');
                sb.Append('(');
                for (int c = 0; c < Cols; c++) {
                    if (c > 0) sb.Append(',');
                    sb.Append(Token(_cells[r, c]));
                }
                sb.Append(')');
            }
            return sb.Append($"|K={budget}|T={target})").ToString();
        }

        private static string Token(Cell cell) => cell.kind switch {
            GRASS => cell.weight == 1 ? $"{GRASS}" : $"{GRASS}{cell.weight}",
            PORTAL => $"P({cell.linkRow},{cell.linkCol})",
            GATE => $"g({cell.linkRow},{cell.linkCol})",
            PLATE => $"p({cell.linkRow},{cell.linkCol})",
            _ => $"{cell.kind}",
        };

        /// <summary>Builds the instance, which is parsed back through <see cref="ENCLOSEHORSE(string)"/>.</summary>
        internal ENCLOSEHORSE Build(int budget, int target) => new(ToInput(budget, target));
    }
}

/// <summary>
/// What a fence set leaves the horse: the cells it can stand on (<see cref="Reached"/>, with <see cref="Parent"/>
/// recording how the walk first got to each), the edge cell it escapes through if any (<see cref="EscapeAt"/>),
/// the grass it scores (<see cref="Score"/>) and the most a smaller pen of it could ever score
/// (<see cref="Potential"/>). Produced by <see cref="ENCLOSEHORSE.Analyse"/>.
/// </summary>
internal sealed class Enclosure(bool[] reached, int escapeAt, int score, int potential, int[] parent) {
    /// <summary>One entry per cell id: true where the horse can stand.</summary>
    internal bool[] Reached { get; } = reached;

    /// <summary>
    /// The id of an edge cell the walk reached, which is where the horse gets off the board; -1 when the pen holds.
    /// </summary>
    internal int EscapeAt { get; } = escapeAt;

    /// <summary>True when the pen reaches a cell of the outer ring, which is an escape.</summary>
    internal bool Escaped => EscapeAt >= 0;

    /// <summary>Points of the reachable grass.</summary>
    internal int Score { get; } = score;

    /// <summary>
    /// The best score any pen inside this one can reach: the reachable grass counting only its positive cells.
    /// Fencing more cells can only shrink the pen, and the way to shrink a pen's losses is to fence its bees, so no
    /// set of extra fences can beat this. It is what lets a solver give up on a branch that cannot pay.
    /// </summary>
    internal int Potential { get; } = potential;

    /// <summary>
    /// The walk's forest: cell id to the cell it was first reached from, -1 where the horse cannot stand (and for
    /// the start itself). Following it back from <see cref="EscapeAt"/> gives one route the horse can take out.
    /// </summary>
    internal int[] Parent { get; } = parent;
}
