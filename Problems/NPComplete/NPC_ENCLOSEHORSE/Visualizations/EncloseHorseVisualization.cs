using API.Interfaces;
using API.Interfaces.JSON_Objects;
using API.Interfaces.JSON_Objects.Tables;
using API.Problems.NPComplete.NPC_ENCLOSEHORSE.Solvers;

namespace API.Problems.NPComplete.NPC_ENCLOSEHORSE.Visualizations;

/// <summary>
/// Draws the meadow as a table with one cell per tile, using the shared DynamicTable renderer. Grass is a dot (or the
/// points it is worth), fences are drawn where the certificate put them, and in the solved view the grass the pen
/// still holds is shaded so a player can see both what the horse can reach and what it is worth.
/// </summary>
[DefaultFor(typeof(ENCLOSEHORSE))]
class EncloseHorseVisualization : IVisualization<ENCLOSEHORSE, API_TableJSON> {
    public string visualizationName { get; } = "Enclose Horse Visualization";
    public string visualizationDefinition { get; } = "Shows the meadow as a grid: grass as a dot, or as its points when a cell is worth something else, with water, rocks, portals, gates and plates each drawn as their own mark and the horse on its start tile. The solved view adds a fence on every fenced cell and shades the grass the horse can still reach, which is the pen the fences bought.";
    public string source { get; } = "The rules of Enclose Horse as published by the developer: https://enclosehorse.com/how-to-play";
    public string sourceLink { get; } = "https://enclosehorse.com/how-to-play";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Andrija Sevaljevic" };
    public VisualizationType visualizationType { get; } = VisualizationType.DynamicTable;
    public ISolver solver { get; } = new EncloseHorseBranchAndBound();

    // VisColorsArray keys understood by the GUI.
    private const string FenceColor = "ClauseHighlight";
    private const string PenColor = "Solution";
    private const string WaterColor = "Sand";
    private const string BlockedColor = "ElementHighlight";
    private const string EscapeColor = "SolutionAlt";

    // What each tile is drawn as. The two-cell kinds carry no mark of their own: a portal shows as its pair and a
    // gate as the wall it is in, and the solved view is where the pen's outline appears.
    private const string GrassText = "\u00B7";
    private const string FenceText = "\U0001F6A7";
    private const string WaterText = "\u2248";
    private const string BlockText = "\u25A0";
    private const string HorseText = "\U0001F434";
    private const string PortalText = "\u25C8";
    private const string GateText = "\u256B";
    private const string PlateText = "\u25CE";
    // Cells are made taller by padding their text with non-breaking-space lines above and below.
    private const int PadLines = 1;

    // --- Methods Including Constructors ---
    public EncloseHorseVisualization() {

    }

    public API_TableJSON visualize(ENCLOSEHORSE instance) => Draw(instance, null);

    /// <summary>
    /// The board with the certificate's fences drawn on it and the pen they buy shaded. Text that is not a fence set
    /// for this board (empty, "{}", a coordinate off the grid) has nothing to draw, so the bare board comes back.
    /// </summary>
    public API_JSON SolvedVisualization(ENCLOSEHORSE instance, string solution) {
        bool[]? fenced = ReadFences(instance, solution);
        return fenced == null ? visualize(instance) : Draw(instance, fenced);
    }

    // The fence set a certificate describes, or null when it describes none.
    private static bool[]? ReadFences(ENCLOSEHORSE instance, string solution) {
        if (string.IsNullOrWhiteSpace(solution) || solution.Trim() == SolveRun.TimedOutAnswer) {
            return null;
        }
        try {
            return instance.ParseFences(solution);
        } catch (Exception) {
            return null; // a picture is not the place to report a bad certificate; the verifier does that
        }
    }

    // Surrounds a cell's text with PadLines lines holding a non-breaking space, so every cell is the same height.
    private static string Pad(string text) {
        string above = string.Concat(Enumerable.Repeat("\u00A0\n", PadLines));
        string below = string.Concat(Enumerable.Repeat("\n\u00A0", PadLines));
        return above + text + below;
    }

    private static API_TableJSON Draw(ENCLOSEHORSE instance, bool[]? fenced) {
        var table = new API_TableJSON();
        for (int c = 0; c < instance.Cols; c++) {
            table.columns.Add(new TableColumn { key = c.ToString(), label = (c + 1).ToString() });
        }

        // Where the fences of this certificate leave the horse: the shaded grass is what it can still reach, which is
        // also what the certificate scores. Escaped boards shade nothing, so a losing pen reads as an open one.
        Enclosure? pen = fenced == null ? null : instance.Analyse(fenced);
        bool[]? reached = pen == null || pen.Escaped ? null : pen.Reached;

        for (int r = 0; r < instance.Rows; r++) {
            var row = new TableRow { id = (r + 1).ToString(), cellColors = new Dictionary<string, string>() };
            for (int c = 0; c < instance.Cols; c++) {
                int id = instance.IdOf(r, c);
                string key = c.ToString();
                char kind = instance.Kind[id];
                bool isFenced = fenced != null && fenced[id] && instance.Buildable[id];

                if (isFenced) {
                    row.cells[key] = Pad(FenceText);
                    row.cellColors[key] = FenceColor;
                    continue;
                }
                if (pen is { Escaped: true } && id == pen.EscapeAt) {
                    // The tile the certificate forgot to wall in: from here the horse is off the board.
                    row.cells[key] = Pad(ENCLOSEHORSE.ESCAPE.ToString());
                    row.cellColors[key] = EscapeColor;
                    continue;
                }
                switch (kind) {
                    case ENCLOSEHORSE.HORSE:
                        row.cells[key] = Pad(HorseText);
                        row.cellColors[key] = PenColor;
                        break;
                    case ENCLOSEHORSE.WATER:
                        row.cells[key] = Pad(WaterText);
                        row.cellColors[key] = WaterColor;
                        break;
                    case ENCLOSEHORSE.BLOCK:
                        row.cells[key] = Pad(BlockText);
                        row.cellColors[key] = BlockedColor;
                        break;
                    case ENCLOSEHORSE.PORTAL:
                        row.cells[key] = Pad(PortalText);
                        row.cellColors[key] = BlockedColor;
                        break;
                    case ENCLOSEHORSE.GATE:
                        row.cells[key] = Pad(GateText);
                        row.cellColors[key] = BlockedColor;
                        break;
                    case ENCLOSEHORSE.PLATE:
                        row.cells[key] = Pad(PlateText);
                        row.cellColors[key] = BlockedColor;
                        break;
                    default:
                        // Grass: its points where it has any, a dot where it is worth the usual one.
                        int weight = instance.Weight[id];
                        row.cells[key] = Pad(weight == 1 ? GrassText : weight.ToString());
                        if (reached != null && reached[id]) {
                            row.cellColors[key] = PenColor;
                        }
                        break;
                }
            }
            table.rows.Add(row);
        }

        table.title = Caption(instance, fenced, pen);
        return table;
    }

    // What the picture is worth, in the game's own terms: fences spent and points held, or where the horse got out.
    private static string? Caption(ENCLOSEHORSE instance, bool[]? fenced, Enclosure? pen) {
        if (fenced == null) {
            return $"Enclose the horse with at most {instance.FenceBudget} fences and hold {instance.TargetScore} points";
        }
        if (pen == null) {
            return null;
        }
        int used = ENCLOSEHORSE.CountTrue(fenced);
        if (pen.Escaped) {
            return $"{used} fences: the horse reaches the edge at {instance.CellName(pen.EscapeAt)}";
        }
        string verdict = pen.Score >= instance.TargetScore ? "sealed" : "too little grass";
        return $"{used}/{instance.FenceBudget} fences, {pen.Score} points ({instance.TargetScore} needed): {verdict}";
    }
}
