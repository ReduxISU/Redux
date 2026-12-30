using API.Interfaces;
using API.Problems.NPComplete.NPC_SAT;
using API.Problems.NPComplete.NPC_SAT.Solvers;
using Xunit;

namespace redux_tests;
#pragma warning disable CS1591

public class SATDPLLSolver_Tests {
    [Fact]
    public void DPLL_handles_timeout_and_conflicts() {
        var solver = new SATDPLLSolver { timerHasExpired = true };
        var sat = new SAT("(a | b | c | d) & (!a) & (!b) & (!c)");
        Assert.Equal(SolveRun.TimedOutAnswer, solver.solve(sat));
        solver.timerHasExpired = false;
        Assert.True(sat.defaultVerifier.verify(sat, solver.solve(sat)));
        Assert.Equal("No solution exists", solver.solve(new SAT("(a | b) & (!a | b) & (a | !b) & (!a | !b)")));
    }
}
