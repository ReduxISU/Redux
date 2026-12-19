using System.Globalization;
using System.Text;

namespace API.Problems.NPComplete.NPC_ZIGZAG_NUMBERLINK;

/// <summary>
/// Shared helpers for the Numberlink certificate format: a grid in which every cell is
/// "{pathNumber}{direction}" where direction is R, L, D, U (toward the next cell on the
/// path) or F (the path's finishing endpoint).
/// </summary>
internal static class NumberlinkCertificate {
    public const string NoSolution = "No solution";
    public const string Timeout = "timeout";

    // Index-aligned with Letters: R, L, D, U
    public static readonly int[] Dx = { 1, -1, 0, 0 };
    public static readonly int[] Dy = { 0, 0, 1, -1 };
    public const string Letters = "RLDU";

    public static char Letter(int dx, int dy) {
        for (int i = 0; i < Dx.Length; i++) {
            if (Dx[i] == dx && Dy[i] == dy) return Letters[i];
        }
        throw new InvalidOperationException("Cells on a path must be orthogonally adjacent.");
    }

    /// <summary>
    /// Builds a certificate string. Each path is a list of flat cell indices (y * width + x)
    /// ordered from the starting endpoint to the finishing endpoint.
    /// </summary>
    public static string Build(ZIGZAGNUMBERLINK problem, IReadOnlyDictionary<int, List<int>> paths) {
        int w = problem.spanX, h = problem.spanY;
        var cells = new string[h, w];
        foreach (var (id, path) in paths) {
            for (int i = 0; i < path.Count; i++) {
                int x = path[i] % w, y = path[i] / w;
                char letter = 'F';
                if (i + 1 < path.Count) {
                    int nx = path[i + 1] % w, ny = path[i + 1] / w;
                    letter = Letter(nx - x, ny - y);
                }
                cells[y, x] = id.ToString(CultureInfo.InvariantCulture) + letter;
            }
        }

        var rows = new string[h];
        for (int y = 0; y < h; y++) {
            var sb = new StringBuilder();
            for (int x = 0; x < w; x++) {
                if (x > 0) sb.Append(',');
                sb.Append(cells[y, x]);
            }
            rows[y] = sb.ToString();
        }
        return string.Join(";\n", rows) + ";";
    }
}
