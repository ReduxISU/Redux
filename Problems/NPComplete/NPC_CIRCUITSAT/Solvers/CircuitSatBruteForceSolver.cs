using API.Interfaces;
using API.Interfaces.Logic;
using API.Interfaces.Steps;

namespace API.Problems.NPComplete.NPC_CIRCUITSAT.Solvers;

// Exhaustive search over the 2^n input assignments of the circuit, evaluating the
// circuit once per assignment. Mirrors SATBruteForceSolver, including its documented
// return values: the certificate on success, "No solution exists" when the circuit is
// unsatisfiable, and SolveRun.TimedOutAnswer when the run-time timer fires (#935: one
// timeout answer for every solver, never a bare "timeout" that looks like an answer).
class CircuitSatBruteForceSolver : ISolver<CIRCUITSAT, CircuitValues> {

    // --- Fields ---
    public string solverName { get; } = "CircuitSAT Brute Force";
    public string solverDefinition { get; } = "This is a simple brute force solver for CircuitSAT: it tries every input assignment, counting through them like a binary number, and evaluates the circuit under each.";
    public string source { get; } = "";
    public string sourceFile { get; } = SourceFile.Path();
    public bool timerHasExpired { get; set; }
    // Declared, not derived. Unpruned exhaustive enumeration of all 2^n assignments.
    public SolverType solverType { get; } = SolverType.BruteForce;
    public SolverComplexityBucket complexityBucket { get; } = SolverComplexityBucket.Exponential;
    // Declared, not derived. Enumerates all 2^|I| input assignments; for each it copies the
    // |I| input values and evaluates the |G| gates. The names are CIRCUITSAT's size measures,
    // so the Big-O precheck (#843) can check it.
    public MathematicalFunction timeComplexity { get; } = new("2^|I| * (|I| + |G|)", ", |I| = number of input wires, |G| = number of gates");
    public string[] contributors { get; } = { "Andrija Sevaljevic" };

    // --- Methods Including Constructors ---
    public CircuitSatBruteForceSolver() {

    }

    // What a step shows: the wires that have a value so far, and the gate it evaluates (null: none).
    private static RunSteps<(Dictionary<string, bool> Values, string? Gate), CircuitValues> NewSteps(StepRecorder<CircuitValues> rec) => new(rec,
        partial: s => new CircuitValues(s.Values),
        focus: s => s.Gate == null ? [] : [s.Gate]);

    public string solve(CIRCUITSAT problem) => Solve(problem, StepRecorder<CircuitValues>.Off);

    // Records a Try per assignment, an Update per gate it evaluates, then a Reject or an Accept for the output.
    public string Solve(CIRCUITSAT problem, StepRecorder<CircuitValues> rec) {
        var steps = NewSteps(rec);
        BooleanCircuit circuit = problem.circuit;
        IReadOnlyList<string> inputs = circuit.Inputs;
        bool[] values = new bool[inputs.Count];
        long tries = 0;

        while (true) {
            if (timerHasExpired)
                return SolveRun.TimedOutAnswer;

            tries++;
            var wires = new Dictionary<string, bool>(circuit.Wires.Count, StringComparer.Ordinal);
            for (int i = 0; i < inputs.Count; i++) {
                wires[inputs[i]] = values[i];
            }
            steps.Try((wires, null), $"Try {Assigned(inputs, wires)}.");
            foreach (CircuitGate gate in circuit.Gates) {
                bool result = wires[gate.Output] = gate.Evaluate(wires);
                steps.Update((wires, gate.Output), $"Evaluate {gate.Output}, the {CircuitFrames.Op(gate.Kind)} of {Words.List(gate.Inputs.Select(i => Assigned(i, wires)).ToList())}: it gives {Bit(result)}.");
            }
            if (wires[circuit.Output]) {
                steps.Accept((wires, circuit.Output), $"The output {circuit.Output} is 1, so this assignment works.");
                steps.Done(new CircuitValues(wires), true, $"With {Assigned(inputs, wires)}, the output {circuit.Output} is 1, so the circuit is satisfiable. Found on try {Words.Number(tries)}.");
                return TruthAssignment.ToCertificate(inputs, wires);
            }
            steps.Reject((wires, circuit.Output), $"The output {circuit.Output} is 0, so this assignment fails.");

            // Advance to the next assignment; wrapping back to all-false means all were tried
            // (the last input is the low bit, counting up from all-False, as in SAT).
            int bit = values.Length - 1;
            while (bit >= 0 && values[bit]) {
                values[bit] = false;
                bit--;
            }
            if (bit < 0) {
                steps.Done(new CircuitValues([]), false, $"None of the {Words.Number(tries)} assignments makes the output {circuit.Output} 1, so no solution exists.");
                return "No solution exists";
            }
            values[bit] = true;
        }
    }

    // The captions write values as the picture does, 1 for True and 0 for False.
    private static string Bit(bool value) => value ? "1" : "0";
    private static string Assigned(string wire, Dictionary<string, bool> values) => $"{wire} = {Bit(values[wire])}";
    private static string Assigned(IEnumerable<string> wires, Dictionary<string, bool> values) => string.Join(", ", wires.Select(w => Assigned(w, values)));
}
