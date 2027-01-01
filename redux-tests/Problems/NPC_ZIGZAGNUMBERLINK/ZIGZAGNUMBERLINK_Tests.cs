using API.Interfaces;
using API.Problems.NPComplete.NPC_ZIGZAGNUMBERLINK;
using API.Problems.NPComplete.NPC_ZIGZAGNUMBERLINK.Solvers;
using API.Problems.NPComplete.NPC_ZIGZAGNUMBERLINK.Verifiers;
using Xunit;

namespace redux_tests;
#pragma warning disable CS1591

public class ZIGZAGNUMBERLINK_Tests {

    private const string Default = "0,0,0,0,0,0,0;\n0,0,0,0,0,1,0;\n0,0,2,0,0,0,0;\n0,0,0,0,0,0,0;\n2,0,3,0,0,0,0;\n4,0,1,0,5,4,3;\n0,0,0,0,0,0,5;";

    // The previous 5x5 default, kept as a small regression instance.
    private const string Legacy5x5 = "1,0,0,2,3;\n0,0,0,4,0;\n0,0,4,0,0;\n0,2,3,0,5;\n0,1,5,0,0;";
    private const string DefaultSolution = "2D,2L,2L,2L,2L,2L,2L;\n2D,1D,1L,1L,1L,1L,2U;\n2D,1D,2R,2R,2R,2R,2U;\n2D,1D,3R,3R,3R,3R,3D;\n2F,1D,3U,4R,4R,4D,3D;\n4D,1R,1F,4U,5D,4F,3F;\n4R,4R,4R,4U,5R,5R,5F;";

    // 3 columns x 4 rows, a single pair at the top-left and bottom-left corners
    private const string Snake = "2,0,0;0,0,0;0,0,0;2,0,0;";
    private const string SnakeSolution = "2R, 2R, 2D\n2D, 2L, 2L\n2R, 2R, 2D\n2F, 2L, 2L";

    // ---------------- Problem parsing ----------------

    [Fact]
    public void DefaultInstance_Parses() {
        var p = new ZIGZAGNUMBERLINK();
        Assert.Equal(7, p.spanX);
        Assert.Equal(7, p.spanY);
        Assert.Equal(new[] { 1, 2, 3, 4, 5 }, p.pairIds);
        Assert.Equal((5, 1, 2, 5), p.endpoints[1]);   // (x, y) of both endpoints, row-major order
        Assert.Equal(1, p.at(5, 1));
        Assert.Equal(0, p.at(0, 0));
        Assert.Equal(-1, p.at(7, 0));
    }

    [Fact]
    public void Instance_AcceptsNewlineOnlySeparators() {
        var p = new ZIGZAGNUMBERLINK("1,0\n1,0");
        Assert.Equal(2, p.spanY);
        Assert.Equal(2, p.spanX);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("1,x;1,0")]
    [InlineData("-1,0;-1,0")]
    [InlineData("1,0;0,0")]        // 1 appears once
    [InlineData("1,1;1,0")]        // 1 appears three times
    [InlineData("1,0,0;1,0")]      // ragged rows
    [InlineData("1,,0;1,0,0")]     // empty cell
    public void MalformedInstance_Throws(string instance) {
        Assert.Throws<ProblemParseException>(() => new ZIGZAGNUMBERLINK(instance));
    }

    // ---------------- Verifier ----------------

    [Fact]
    public void DocumentedCertificateExample_VerifiesAgainstDefault() {
        Assert.Equal(DefaultSolution, NumberlinkVerifier.CertificateExample);
        Assert.True(new NumberlinkVerifier().verify(new ZIGZAGNUMBERLINK(Default), NumberlinkVerifier.CertificateExample));
    }

    [Fact]
    public void Verifier_AcceptsSnake_WithSpacesAndNewlines() {
        Assert.True(new NumberlinkVerifier().verify(new ZIGZAGNUMBERLINK(Snake), SnakeSolution));
    }

    [Fact]
    public void Verifier_AcceptsPathWrittenFromEitherEndpoint() {
        // The snake with the F placed at the top-left, so the path is walked from the bottom-left.
        const string reversed = "2F,2L,2L;2R,2R,2U;2U,2L,2L;2R,2R,2U;";
        Assert.True(new NumberlinkVerifier().verify(new ZIGZAGNUMBERLINK(Snake), reversed));
    }

    [Theory]
    [InlineData("2D,2D,2D;2D,2D,2D;2D,2D,2D;2F,2D,2D")]   // only column 0 is a path; other cells uncovered
    [InlineData("2R,2R,2D;2D,2L,2L;2R,2R,2D;2L,2L,2L")]   // no finish; walks off the grid
    [InlineData("2R,2L,2D;2D,2L,2L;2R,2R,2D;2F,2L,2L")]   // cycle between two cells
    [InlineData("2U,2R,2D;2D,2L,2L;2R,2R,2D;2F,2L,2L")]   // leaves the grid at the start
    [InlineData("2F,2R,2D;2D,2L,2L;2R,2R,2D;2F,2L,2L")]   // both endpoints marked F
    [InlineData("2R,2R,2D;2D,2L,2L;2R,2R,2D;3F,2L,2L")]   // given number changed
    [InlineData("2R,2R,2D;2D,2L,2L;2R,2R,2D;2F,2L,0L")]   // blank (0) cell
    public void Verifier_RejectsInvalidSnakeCertificates(string cert) {
        Assert.False(new NumberlinkVerifier().verify(new ZIGZAGNUMBERLINK(Snake), cert));
    }

    [Fact]
    public void Verifier_RejectsUncoveredCell() {
        // 2x3 with both 1s on the top row: the path skips (1,0) although the cell is labelled.
        var p = new ZIGZAGNUMBERLINK("1,0,1;0,0,0;");
        Assert.False(new NumberlinkVerifier().verify(p, "1D,1R,1F;1R,1R,1U"));
    }

    [Theory]
    [InlineData("1R,1F,5F,5L,5L;")]                                  // wrong number of rows
    [InlineData("")]
    [InlineData("2R,2R;2D,2L;2R,2R;2F,2L")]                          // wrong number of columns
    [InlineData("2Q,2R,2D;2D,2L,2L;2R,2R,2D;2F,2L,2L")]              // bad direction letter
    [InlineData("R,2R,2D;2D,2L,2L;2R,2R,2D;2F,2L,2L")]               // missing number
    [InlineData("2R,,2D;2D,2L,2L;2R,2R,2D;2F,2L,2L")]                // empty cell
    [InlineData("-2R,2R,2D;2D,2L,2L;2R,2R,2D;2F,2L,2L")]             // negative number
    public void Verifier_MalformedCertificate_Throws(string cert) {
        Assert.Throws<CertificateParseException>(() => new NumberlinkVerifier().verify(new ZIGZAGNUMBERLINK(Snake), cert));
    }

    [Theory]
    [InlineData("2D,2L,2L,2L,2L,2L,2L;\n2D,1D,1L,1L,1L,1R,2U;\n2D,1D,2R,2R,2R,2R,2U;\n2D,1D,3R,3R,3R,3R,3D;\n2F,1D,3U,4R,4R,4D,3D;\n4D,1R,1F,4U,5D,4F,3F;\n4R,4R,4R,4U,5R,5R,5F;")]  // path 1 runs into a 2
    [InlineData("2D,2L,2L,2L,2L,2L,2L;\n2D,1D,1L,1L,1L,1L,2U;\n2D,1D,2R,2R,2R,2R,2U;\n2D,1D,3R,3R,3R,3R,3D;\n2F,1D,3U,4D,4R,4D,3D;\n4D,1R,1F,4U,5D,4F,3F;\n4R,4R,4R,4U,5R,5R,5F;")]  // path 4 loops back on itself
    [InlineData("2D,2L,2L,2L,2L,2L,2L;\n2D,1D,1L,1L,1L,1L,2U;\n2D,1D,3R,2R,2R,2R,2U;\n2D,1D,3R,3R,3R,3R,3D;\n2F,1D,3U,4R,4R,4D,3D;\n4D,1R,1F,4U,5D,4F,3F;\n4R,4R,4R,4U,5R,5R,5F;")]  // given number changed
    [InlineData("2D,2L,2L,0L,2L,2L,2L;\n2D,1D,1L,1L,1L,1L,2U;\n2D,1D,2R,2R,2R,2R,2U;\n2D,1D,3R,3R,3R,3R,3D;\n2F,1D,3U,4R,4R,4D,3D;\n4D,1R,1F,4U,5D,4F,3F;\n4R,4R,4R,4U,5R,5R,5F;")]  // blank cell
    public void Verifier_RejectsBrokenDefaultSolutions(string cert) {
        Assert.False(new NumberlinkVerifier().verify(new ZIGZAGNUMBERLINK(Default), cert));
    }

    // ---------------- Solvers ----------------

    public static IEnumerable<object[]> SmallInstances() {
        yield return new object[] { "1,1;2,2;", true };
        yield return new object[] { "1,2;1,2;", true };
        yield return new object[] { "1,0;0,1;", false };
        yield return new object[] { "1,0,1;0,0,0;", false };
        yield return new object[] { Snake, true };
        yield return new object[] { "1,0,2;0,0,0;1,0,2;", false };
        yield return new object[] { "1,0,0,1;0,0,0,0;", true };
        yield return new object[] { "1,0,0;2,0,0;0,0,1;0,0,2;", true };
        yield return new object[] { "1,2,0;0,0,0;2,1,0;", false };
        yield return new object[] { "1,0,0;0,2,0;0,0,0;2,0,1;", true };
        yield return new object[] { "1,2,3;0,0,0;3,2,1;", false };
        yield return new object[] { "1,2,3;0,0,0;1,2,3;", true };
        yield return new object[] { "1;0;1;2;2;", true };       // one cell wide
        yield return new object[] { "1;0;1;0;", false };
        yield return new object[] { "1,0,1,2,2;", true };       // one cell high
        yield return new object[] { "1,1;0,0;", true };         // the path runs next to itself
    }

    private static void AssertSolverResult(ISolver<ZIGZAGNUMBERLINK> solver, string instance, bool solvable) {
        var problem = new ZIGZAGNUMBERLINK(instance);
        string result = solver.solve(problem);
        if (solvable) {
            Assert.True(new NumberlinkVerifier().verify(problem, result), $"{solver.solverName} returned an invalid solution: {result}");
        } else {
            Assert.Equal("No solution", result);
        }
    }

    [Theory]
    [MemberData(nameof(SmallInstances))]
    public void BruteForce_SolvesSmallInstances(string instance, bool solvable) =>
        AssertSolverResult(new NumberlinkBruteForceSolver(), instance, solvable);

    [Theory]
    [MemberData(nameof(SmallInstances))]
    public void Intelligent_SolvesSmallInstances(string instance, bool solvable) =>
        AssertSolverResult(new NumberlinkIntelligentSolver(), instance, solvable);

    [Theory]
    [MemberData(nameof(SmallInstances))]
    public void MRV_SolvesSmallInstances(string instance, bool solvable) =>
        AssertSolverResult(new NumberlinkMRVBacktracking(), instance, solvable);

    // Random grids: the two search solvers must agree on whether there is a solution, and every solution must verify.
    [Fact]
    public void SearchSolvers_AgreeOnRandomGrids() {
        var random = new Random(1126);
        int solvable = 0;
        for (int i = 0; i < 300; i++) {
            int w = random.Next(1, 6), h = random.Next(1, 6);
            if (w * h < 2) continue;
            int pairs = random.Next(1, Math.Min(4, w * h / 2) + 1);
            int[] cells = Enumerable.Range(0, w * h).OrderBy(_ => random.Next()).Take(2 * pairs).ToArray();
            string instance = string.Join(";", Enumerable.Range(0, h).Select(y => string.Join(",",
                Enumerable.Range(0, w).Select(x => Array.IndexOf(cells, y * w + x) / 2 + (cells.Contains(y * w + x) ? 1 : 0)))));
            bool hasSolution = new NumberlinkIntelligentSolver().solve(new ZIGZAGNUMBERLINK(instance)) != "No solution";
            if (hasSolution) solvable++;
            AssertSolverResult(new NumberlinkIntelligentSolver(), instance, hasSolution);
            AssertSolverResult(new NumberlinkMRVBacktracking(), instance, hasSolution);
        }
        Assert.InRange(solvable, 30, 270);
    }

    [Fact]
    public void Intelligent_SolvesDefaultInstance() =>
        AssertSolverResult(new NumberlinkIntelligentSolver(), Default, true);

    // The default instance has exactly one solution, and every solver orients each path the same way
    // (start at the first endpoint in row-major order), so both must return the documented certificate.
    [Fact]
    public void DefaultInstance_SolversReturnTheUniqueDocumentedSolution() {
        var p = new ZIGZAGNUMBERLINK(Default);
        Assert.Equal(DefaultSolution, new NumberlinkIntelligentSolver().solve(p));
        Assert.Equal(DefaultSolution, new NumberlinkMRVBacktracking().solve(p));
    }

    [Fact]
    public void Intelligent_SolvesLegacy5x5() =>
        AssertSolverResult(new NumberlinkIntelligentSolver(), Legacy5x5, true);

    [Fact]
    public void DefaultSolver_SolvesDefaultInstance() {
        var p = new ZIGZAGNUMBERLINK();
        Assert.True(p.defaultVerifier.verify(p, p.defaultSolver.solve(p)));
    }

    [Fact]
    public void Solvers_ReturnTimeout_WhenTimerHasExpired() {
        var p = new ZIGZAGNUMBERLINK(Default);
        Assert.Equal(SolveRun.TimedOutAnswer, new NumberlinkBruteForceSolver { timerHasExpired = true }.solve(p));
        Assert.Equal(SolveRun.TimedOutAnswer, new NumberlinkIntelligentSolver { timerHasExpired = true }.solve(p));
        Assert.Equal(SolveRun.TimedOutAnswer, new NumberlinkMRVBacktracking { timerHasExpired = true }.solve(p));
    }

    [Fact]
    public void Solvers_RejectInstanceWithNoPairs() {
        var p = new ZIGZAGNUMBERLINK("0,0;0,0;");
        Assert.Equal("No solution", new NumberlinkBruteForceSolver().solve(p));
        Assert.Equal("No solution", new NumberlinkIntelligentSolver().solve(p));
        Assert.Equal("No solution", new NumberlinkMRVBacktracking().solve(p));
    }

    // The 3SAT reduction hands its target the grid it built instead of having it read the text back, so the two must agree.
    [Theory]
    [InlineData("(x1 | !x2 | x3) & (!x1 | x3 | x1) & (x2 | !x3 | x1)")]
    [InlineData("(a | b | c)")]
    [InlineData("(a | !b)")]
    public void ReductionTarget_IsTheSameAsItsTextParsed(string formula) {
        ZIGZAGNUMBERLINK target = new API.Problems.NPComplete.NPC_SAT3.ReduceTo.NPC_ZIGZAGNUMBERLINK.AdcockSat3Numberlink(formula).reductionTo;
        var parsed = new ZIGZAGNUMBERLINK(target.instance);
        Assert.Equal((parsed.spanX, parsed.spanY), (target.spanX, target.spanY));
        Assert.Equal(parsed.grid, target.grid);
        Assert.Equal(parsed.pairIds, target.pairIds);
        Assert.Equal(parsed.endpoints, target.endpoints);
    }
}
