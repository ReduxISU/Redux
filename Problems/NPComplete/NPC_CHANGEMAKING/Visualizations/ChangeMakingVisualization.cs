using API.Interfaces;
using API.Interfaces.JSON_Objects;
using API.Interfaces.Packing;
using API.Interfaces.Steps;
using API.Problems.NPComplete.NPC_CHANGEMAKING.Solvers;
using SPADE;

namespace API.Problems.NPComplete.NPC_CHANGEMAKING.Visualizations;

/// <summary>
/// Change-Making as the Packing picture (format=frames): each coin once with how many are used, the change held to exactly X and
/// at most K coins, and the table of the fewest coins for each amount, step by step for the selected solver. The list format
/// draws the set of coins, those used marked Solution. It is the problem's default visualization.
/// </summary>
class ChangeMakingVisualization : IVisualization<CHANGEMAKING, API_SET>, IChangeVisualization<CHANGEMAKING>, IOptInVisualization {
    public string visualizationName { get; } = "Change-Making Visualization";
    public string visualizationDefinition { get; } = "Draws the coins, the change being made against X and against K coins, and the table of the fewest coins for each amount. It shows the selected solver filling the table, then following it back from X, putting one coin in the change at a time. The table is drawn when X is at most 100.";
    public string source { get; } = "";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Michael Trosper" };
    public VisualizationType visualizationType { get; } = VisualizationType.SetD3;
    public ISolver solver { get; } = new ChangeMakingDP();

    // The Packing picture (format=frames only). Implemented explicitly so it is not part of /info.
    ChangeSpec IChangeVisualization<CHANGEMAKING>.Describe(CHANGEMAKING problem) => new(Coins(problem), problem.X, problem.K);
    Change IChangeVisualization<CHANGEMAKING>.ParseAnswer(CHANGEMAKING problem, string answer) => ParseAnswer(problem, answer);

    // The solvers use each value once however often it is listed.
    private static List<int> Coins(CHANGEMAKING problem) => problem.C.Distinct().ToList();

    /// <summary>A certificate <c>{(25,1),(7,2)}</c> as how many of each coin it uses; no coins for text that is no answer.</summary>
    internal static Change ParseAnswer(CHANGEMAKING problem, string answer) {
        var coins = Coins(problem);
        var counts = new int[coins.Count];
        try {
            StringParser parser = new("{P | P subset int cross int}");
            parser.parse(answer);
            foreach (UtilCollection pair in parser["P"].ToList()) {
                int i = coins.IndexOf(int.Parse(pair[0].ToString()));
                if (i >= 0) counts[i] += int.Parse(pair[1].ToString());
            }
        } catch (Exception) {
            return new Change(new int[coins.Count]);
        }
        return new Change(counts);
    }

    public ChangeMakingVisualization() { }

    // Each coin with the Packing picture's item id by position (I1, I2, ...).
    public API_SET visualize(CHANGEMAKING problem) => API_SET.KeepingRepeats(Coins(problem).Select(PackingFrames.Num).ToList()).UseItemIds();

    public API_JSON SolvedVisualization(CHANGEMAKING problem, string solution) {
        API_SET set = visualize(problem);
        var counts = ParseAnswer(problem, solution).Counts;
        var list = set.data.list ?? [];
        for (int i = 0; i < Math.Min(list.Count, counts.Length); i++)
            if (counts[i] > 0) list[i].color = "Solution";
        return set;
    }
}
