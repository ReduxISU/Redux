using API.Interfaces;
using API.Interfaces.JSON_Objects;
using API.Interfaces.JSON_Objects.Graphs;
using API.Interfaces.Logic;
using API.Problems.NPComplete.NPC_CIRCUITSAT.Solvers;

namespace API.Problems.NPComplete.NPC_CIRCUITSAT.Visualizations;

/// <summary>
/// CircuitSAT as the Boolean Circuit picture (format=frames): the inputs on the left, the gates in evaluation order and the output
/// on the right, with the 0 or 1 on every wire as the selected solver evaluates one assignment after another. The list format
/// draws the wires as a graph, the inputs an answer sets to True marked Solution. It is the problem's default visualization.
/// </summary>
class CircuitSatVisualization : IVisualization<CIRCUITSAT, API_GraphJSON>, ICircuitVisualization<CIRCUITSAT>, IOptInVisualization {
    public string visualizationName { get; } = "CircuitSAT Visualization";
    public string visualizationDefinition { get; } = "Draws the circuit from its inputs on the left to its output on the right, and shows the selected solver trying input assignments. Each assignment is evaluated gate by gate, with the value on every wire: 1 for True, 0 for False. An assignment works when the output is 1.";
    public string source { get; } = "";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Michael Trosper" };
    public VisualizationType visualizationType { get; } = VisualizationType.GraphD3;
    public ISolver solver { get; } = new CircuitSatBruteForceSolver();

    // The Boolean Circuit picture (format=frames only; /info keeps GraphD3). Implemented explicitly so it is not part of /info.
    BooleanCircuit ICircuitVisualization<CIRCUITSAT>.Describe(CIRCUITSAT problem) => problem.circuit;

    public CircuitSatVisualization() { }

    // One node per wire, and an arrow from each wire to every gate that reads it.
    public API_GraphJSON visualize(CIRCUITSAT problem) => new(problem.circuit.Wires.ToList(),
        problem.circuit.Gates.SelectMany(g => g.Inputs.Distinct().Select(i => new KeyValuePair<string, string>(i, g.Output))).ToList());

    public API_JSON SolvedVisualization(CIRCUITSAT problem, string solution) {
        API_GraphJSON graph = visualize(problem);
        var values = CircuitFrames.ParseAnswer(problem.circuit, solution).Values;
        foreach (var node in graph.nodes)
            node.color = problem.circuit.Inputs.Contains(node.name) && values.GetValueOrDefault(node.name) ? "Solution" : "Background";
        return graph;
    }
}
