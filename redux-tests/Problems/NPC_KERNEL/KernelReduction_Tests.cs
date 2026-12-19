using API.Problems.NPComplete.NPC_KERNEL.ReduceTo.NPC_SAT;
using API.Problems.NPComplete.NPC_SAT.Solvers;
﻿using API.Problems.NPComplete.NPC_SAT3.ReduceTo.NPC_KERNEL;
using Xunit;

namespace redux_tests;
#pragma warning disable CS1591

public class KernelReduction_Tests {
    [Fact]
    public void Maps_individually_parenthesized_assignments() {
        var reduction = new ChvatalReduceToKernel("(x1 | x2) & (!x2)");
        Assert.Equal("{0,3}", reduction.mapSolutions("(x1:True),(x2:False)"));
    }

    [Fact]
    public void Kernel_to_sat_preserves_satisfiability() {
        var solver = new SATDPLLSolver();
        foreach (var graph in KernelTestCases.SmallGraphs()) {
            var reduction = new KernelReduceToSat(graph);
            var sat = reduction.reductionTo;
            bool exists = false;
            foreach (var subset in KernelTestCases.Subsets(graph)) {
                if (!KernelTestCases.IsKernel(graph, subset)) continue;
                exists = true;
                var assignment = reduction.mapSolutions("{" + string.Join(",", subset) + "}");
                Assert.True(sat.defaultVerifier.verify(sat, assignment), graph.instance);
            }
            var answer = solver.solve(sat);
            if (exists) Assert.True(sat.defaultVerifier.verify(sat, answer), graph.instance);
            else Assert.Equal("No solution exists", answer);
        }
    }

    [Theory]
    [InlineData("(x)", true)]
    [InlineData("(x) & (!x)", false)]
    [InlineData("(x | !x)", true)]
    [InlineData("(x | x | x) & (!x)", false)]
    [InlineData("(x | y) & (!x | y) & (x | !y) & (!x | !y)", false)]
    [InlineData("(x | y) & (!x | y) & (x | !y)", true)]
    public void Graph_has_kernel_exactly_when_formula_is_satisfiable(string formula, bool expected) {
        var reduction = new ChvatalReduceToKernel(formula);
        var graph = reduction.reductionTo;
        int[] vertices = graph.vertices.ToArray();
        bool found = false;
        for (int mask = 0; mask < (1 << vertices.Length); mask++) {
            string candidate = "{" + string.Join(",", vertices.Where((_, i) => (mask & (1 << i)) != 0)) + "}";
            if (graph.defaultVerifier.verify(graph, candidate)) { found = true; break; }
        }
        Assert.Equal(expected, found);
    }

    [Fact]
    public void Satisfying_assignment_maps_to_a_verified_kernel_and_reduce_is_repeatable() {
        var reduction = new ChvatalReduceToKernel("(x | !y | x) & (!x | y)");
        string certificate = reduction.mapSolutions("(x:True,y:True)");
        Assert.True(reduction.reductionTo.defaultVerifier.verify(reduction.reductionTo, certificate));
        var again = reduction.reduce();
        Assert.True(again.defaultVerifier.verify(again, certificate));
    }
}
