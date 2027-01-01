using API.Interfaces;
using API.Tools;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace API.Problems.NPComplete.NPC_UNSTRUCTUREDSEARCH.Solvers;

class UnstructuredGroverSolver : ISolver<UNSTRUCTUREDSEARCH> {

    // --- Fields ---
    public string solverName { get; } = "Grover's Algorithm";
    public string solverDefinition { get; } = "This solver represents f(x) has a boolean circuit and then use Grover's algorithm to locate x such that f(x) = 1.";
    public string source { get; } = "Grover L.K.: A fast quantum mechanical algorithm for database search, Proceedings, 28th Annual ACM Symposium on the Theory of Computing, (May 1996) p. 212.";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Jason L. Wright" };
    public bool timerHasExpired { get; set; }
    // Declared, not derived. Delegates to the external quantum-simulator service.
    public SolverType solverType { get; } = SolverType.Quantum;
    // Grover's algorithm finds a marked item among N = 2^n candidates in O(sqrt(N)) oracle
    // queries; this solver reduces to a SAT instance and makes one call to the quantum
    // endpoint that runs that Grover search.
    public MathematicalFunction timeComplexity { get; } = new("sqrt(2^n)", " oracle queries");

    // --- Methods Including Constructors ---
    public UnstructuredGroverSolver() {
    }

    static public int PowerOfTwo(int n) {
        if (n > 0 && (n & (n - 1)) == 0)
            return (int)Math.Log2(n);
        throw new ArithmeticException("not a power of two");
    }

    public string solve(UNSTRUCTUREDSEARCH problem) {
        // We have to convert the function values into a SAT problem
        int nbits = PowerOfTwo(problem.funcValues.Count);
        var exprs = new List<string>();
        for (int i = 0; i < problem.funcValues.Count; i++) {
            if (problem.funcValues[i] != 0) {
                var expr = "(";
                var sep = "";
                for (int b = 0; b < nbits; b++) {
                    if ((i & (1 << b)) != 0)
                        expr += $"{sep}x{b}";
                    else
                        expr += $"{sep}!x{b}";
                    sep = " & ";
                }
                expr += ")";
                exprs.Add(expr);
            }
        }

        var satproblem = String.Join(" | ", exprs);
        return SolveAsSat(problem, satproblem, nbits);
    }

    /// <summary>
    /// The variables of <paramref name="formula"/> in the quantum service's order: every distinct name, sorted by code point
    /// (ReduxISU/quantumsolver, sat_quantum.py: <c>sorted(list(set(re.findall(r"[A-Za-z0-9_]+", expr))))</c>).
    /// </summary>
    public static List<string> ServiceVariableOrder(string formula) =>
        Regex.Matches(formula, "[A-Za-z0-9_]+").Select(m => m.Value).Distinct().OrderBy(v => v, StringComparer.Ordinal).ToList();

    /// <summary>
    /// The item the service's <paramref name="bits"/> name: character i is variable i of the service's order
    /// (<see cref="ServiceVariableOrder"/>), and variable xb is bit b of the item. From 11
    /// variables up that order is not x0, x1, ...: x10 comes before x2 (#883). With no variable named (nothing is marked, so
    /// the formula is empty), character i is bit i.
    /// </summary>
    public static int Item(string formula, string bits) {
        List<string> order = ServiceVariableOrder(formula);
        int item = 0;
        for (int i = 0; i < bits.Length; i++)
            if (bits[i] == '1')
                item |= 1 << (i < order.Count ? int.Parse(order[i][1..]) : i);
        return item;
    }

    public class JSON_Sat_Problem {
        public string boolexpr { get; set; }
        public JSON_Sat_Problem(string expr) {
            boolexpr = expr;
        }
    }

    // On any failure of the quantum service, including a response with no `answer_bitstring` (#538) or one that is not
    // `nbits` binary digits, this throws SolverUnavailableException (HTTP 503 solver_unavailable) rather than an
    // unhandled error or a made-up answer (#625). The bit string is checked and converted inside Ask, so a malformed one
    // fails the same way as a missing one. Returns the index of the marked item.
    private string SolveAsSat(UNSTRUCTUREDSEARCH problem, string problemInstance, int nbits) {
        var requestBody = new JSON_Sat_Problem(problemInstance);

        return QuantumServerAPI.Ask(this, problem.problemName, client => {
            // Make the API call to the quantum endpoint
            string response = client.PostAsync("/sat-quantum", requestBody).Result;

            // Parse the JSON response and extract just the answer
            using JsonDocument doc = JsonDocument.Parse(response);
            JsonElement root = doc.RootElement;

            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("qasm", out JsonElement circuitElement)) {
                problem.circuit = circuitElement.GetString() ?? "";
            }
            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("answer_bitstring", out JsonElement answerElement)
                && answerElement.ValueKind == JsonValueKind.String) {
                string bits = answerElement.GetString() ?? "";
                if (bits.Length == 0 || bits.Length != nbits || bits.Any(c => c != '0' && c != '1'))
                    throw new InvalidDataException($"its 'answer_bitstring' is not {nbits} binary digits: {response}");
                return Item(problemInstance, bits).ToString();
            }

            throw QuantumServerAPI.MissingAnswer("answer_bitstring", response);
        });
    }

}
