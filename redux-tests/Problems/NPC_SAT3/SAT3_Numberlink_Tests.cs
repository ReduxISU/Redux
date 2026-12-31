using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Xunit;
using API.Interfaces;
using API.Problems.NPComplete.NPC_SAT3;
using API.Problems.NPComplete.NPC_SAT3.Solvers;
using API.Problems.NPComplete.NPC_SAT3.ReduceTo.NPC_ZIGZAGNUMBERLINK;
using API.Problems.NPComplete.NPC_ZIGZAGNUMBERLINK;
using API.Problems.NPComplete.NPC_ZIGZAGNUMBERLINK.Verifiers;

namespace redux_tests;
#pragma warning disable CS1591

// Tests for the 3SAT -> Zig-Zag Numberlink reduction (AdcockSat3Numberlink).
//
// What these tests can and cannot show: the reduction output is far too large for the Numberlink solvers in this repository
// (even the smallest instance has thousands of cells), so "unsatisfiable maps to unsolvable" cannot be checked by running a
// solver. The yes-direction is checked end to end: a satisfying assignment is mapped to a full Numberlink certificate and
// accepted by NumberlinkVerifier. The no-direction was checked once outside this repository: an independent SAT solver
// found no solution for the grids of "(x1) & (!x1)" and "(x1 | x2) & (!x1) & (!x2)" (#1126).
public class SAT3_Numberlink_Tests {

    private const string DefaultSat3 = "(x1 | !x2 | x3) & (!x1 | x3 | x1) & (x2 | !x3 | !x1)";

    private static bool Satisfies(SAT3 sat, System.Collections.Generic.Dictionary<string, bool> assignment) {
        return sat.clauses.All(clause => clause.Any(literal => {
            bool negative = literal.StartsWith("!");
            string name = negative ? literal.Substring(1) : literal;
            return assignment[name] != negative;
        }));
    }

    private static string Certificate(System.Collections.Generic.Dictionary<string, bool> assignment) {
        return "(" + string.Join(",", assignment.Select(kv => kv.Key + ":" + (kv.Value ? "True" : "False"))) + ")";
    }

    // ---------------- Structure ----------------

    // rows = variable rows after the ordering step (3 per variable occurring with both signs, else 1),
    // clauses = clauses after the ordering step (original clauses plus two per mixed variable);
    // the grid has 22 * rows + 10 lines and 72 * clauses + 10 columns.
    [Theory]
    [InlineData("(x1)", 1, 1)]
    [InlineData("(x1 | x2 | x3)", 3, 1)]
    [InlineData("(x1 | x2 | x3) & (!x1 | x2 | x3)", 5, 4)]
    [InlineData("(x1) & (!x1)", 3, 4)]
    [InlineData(DefaultSat3, 9, 9)]
    public void Reduction_Dimensions_Follow_The_Construction(string sat3, int rows, int clauses) {
        var reduction = new AdcockSat3Numberlink(sat3);
        Assert.Equal(rows, reduction.rowCount);
        Assert.Equal(3 * clauses, reduction.columnCount);
        Assert.Equal(22 * rows + 10, reduction.reductionTo.spanY);
        Assert.Equal(72 * clauses + 10, reduction.reductionTo.spanX);
    }

    [Fact]
    public void Reduction_Default_Constructor_Reduces_The_Default_3SAT_Instance() {
        var reduction = new AdcockSat3Numberlink();
        Assert.Equal(new SAT3().instance, reduction.reductionFrom.instance);
        Assert.Equal(22 * reduction.rowCount + 10, reduction.reductionTo.spanY);
        Assert.Equal(24 * reduction.columnCount + 10, reduction.reductionTo.spanX);
    }

    // Pins the exact output (pair numbering included) so that any change to the construction is noticed.
    [Theory]
    [InlineData("(x1)", "64354dd5ae071d3cbdd00ae656d91d97603f52554f8bfc0c37f31980ca3045de")]
    [InlineData("(x1 | x2 | x3)", "1928470831dc55b84528a3e7c0e78645ac39e9b5247e73648a6080bf7beb2949")]
    [InlineData("(x1) & (!x1)", "c4aacaf6c2a23fa8d738c51b7b2b6221fae657087f1558b21e7e1814613ccb44")]
    public void Reduction_Output_Matches_The_Reference_Construction(string sat3, string expectedSha256) {
        var reduction = new AdcockSat3Numberlink(sat3);
        string actual = System.Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(reduction.reductionTo.instance))).ToLowerInvariant();
        Assert.Equal(expectedSha256, actual);
    }

    // ---------------- Polynomial size ----------------

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(8)]
    public void Reduction_Size_Is_Linear_In_The_Number_Of_Clauses_For_Fixed_Variables(int copies) {
        string sat3 = string.Join(" & ", Enumerable.Repeat("(x1 | x2 | x3)", copies));
        var reduction = new AdcockSat3Numberlink(sat3);
        Assert.Equal(76, reduction.reductionTo.spanY);
        Assert.Equal(72 * copies + 10, reduction.reductionTo.spanX);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Reduction_Size_Is_Quadratic_In_The_Input_Size(int k) {
        // k single-literal clauses on k different variables: k rows and k clauses.
        string sat3 = string.Join(" & ", Enumerable.Range(1, k).Select(i => "(x" + i + ")"));
        var reduction = new AdcockSat3Numberlink(sat3);
        Assert.Equal((22 * k + 10) * (72 * k + 10), reduction.reductionTo.spanY * reduction.reductionTo.spanX);
    }

    // ---------------- Solution mapping (yes-instances) ----------------

    [Fact]
    public void MapSolutions_Maps_The_Solver_Output_For_The_Default_Instance_To_A_Valid_Certificate() {
        var sat3 = new SAT3();
        var reduction = new AdcockSat3Numberlink(sat3);
        string sat3Solution = new Sat3BacktrackingSolver().solve(sat3);
        string certificate = reduction.mapSolutions(sat3Solution);
        Assert.True(new NumberlinkVerifier().verify(reduction.reductionTo, certificate));
    }

    [Theory]
    [InlineData(DefaultSat3, "(x1:False,x2:False,x3:False)")]
    [InlineData(DefaultSat3, "(x1:True,x2:True,x3:True)")]
    [InlineData("(x1 | x2 | x3) & (!x1 | x2 | x3)", "(x1:True,x2:True,x3:False)")]
    [InlineData("(x1) & (x2 | !x1)", "(x1:True,x2:True)")]
    [InlineData("(x1 | !x1 | x2)", "(x1:False,x2:False)")]
    [InlineData("(x1 | !x1 | x2)", "x1 = True, x2 = False")]
    public void MapSolutions_Maps_Satisfying_Assignments_To_Valid_Certificates(string sat3, string assignment) {
        var reduction = new AdcockSat3Numberlink(sat3);
        string certificate = reduction.mapSolutions(assignment);
        Assert.True(new NumberlinkVerifier().verify(reduction.reductionTo, certificate));
    }

    // Every one of the 8 assignments of a formula in which every variable occurs with both signs: the satisfying ones
    // map to certificates the Numberlink verifier accepts, the others are refused.
    [Fact]
    public void MapSolutions_Handles_Every_Assignment_Of_A_Formula_With_Mixed_Variables() {
        const string formula = "(x1 | !x2) & (x2 | x3) & (!x1 | !x3)";
        var reduction = new AdcockSat3Numberlink(formula);
        var verifier = new NumberlinkVerifier();
        string[] names = { "x1", "x2", "x3" };
        int satisfying = 0;
        for (int bits = 0; bits < 8; bits++) {
            var assignment = new System.Collections.Generic.Dictionary<string, bool>();
            for (int v = 0; v < 3; v++) assignment[names[v]] = ((bits >> v) & 1) == 1;
            if (Satisfies(reduction.reductionFrom, assignment)) {
                satisfying++;
                Assert.True(verifier.verify(reduction.reductionTo, reduction.mapSolutions(Certificate(assignment))), "assignment " + bits);
            } else {
                Assert.Throws<ReductionInputException>(() => reduction.mapSolutions(Certificate(assignment)));
            }
        }
        Assert.True(satisfying > 0);
    }

    // ---------------- No-instances and malformed input ----------------

    [Theory]
    [InlineData("(x1) & (!x1)", "(x1:True)")]
    [InlineData("(x1) & (!x1)", "(x1:False)")]
    [InlineData("(x1 | x2 | x3)", "(x1:False,x2:False,x3:False)")]
    public void MapSolutions_Rejects_Assignments_That_Do_Not_Satisfy_The_Formula(string sat3, string assignment) {
        var reduction = new AdcockSat3Numberlink(sat3);
        Assert.Throws<ReductionInputException>(() => reduction.mapSolutions(assignment));
    }

    [Fact]
    public void MapSolutions_Throws_ReductionInputException_On_A_Malformed_Certificate() {
        var reduction = new AdcockSat3Numberlink(DefaultSat3);
        Assert.Throws<ReductionInputException>(() => reduction.mapSolutions("x1;x2;x3"));
    }

    [Fact]
    public void Constructor_Throws_ProblemParseException_On_A_Malformed_Instance() {
        Assert.Throws<ProblemParseException>(() => new AdcockSat3Numberlink(""));
    }
}
