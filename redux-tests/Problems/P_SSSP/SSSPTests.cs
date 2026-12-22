using API.Interfaces;
using API.Interfaces.JSON_Objects;
using API.Interfaces.JSON_Objects.Graphs;
using API.Interfaces.JSON_Objects.Tables;
using API.Problems.P.P_SPSP;
using API.Problems.P.P_SSSP;
using API.Problems.P.P_SSSP.Solvers;
using API.Problems.P.P_SSSP.Verifiers;
using API.Problems.P.P_SSSP.Visualizations;
using System;
using System.Linq;
using Xunit;

namespace redux_tests;
#pragma warning disable CS1591

public class SSSP_Tests {
    [Fact]
    public void SSSP_Default_Instantiation() {
        SSSP problem = new SSSP();
        Assert.Equal("({1,2,3,4,5},{((1,2),4),((1,3),2),((2,3),1),((3,5),7),((2,4),3),((4,5),9)},1)", problem.instance);
        Assert.Equal(problem.defaultInstance, problem.instance);
    }

    [Fact]
    public void SSSP_Custom_Instantiation() {
        string instance = "({1,2,3,4,5,6},{((1,2),2),((1,3),4),((2,4),7),((2,3),1),((3,5),3),((4,6),1),((5,4),2),((5,6),5)},1)";
        var problem = new SSSP(instance);
        Assert.Equal(instance, problem.instance);
    }

    [Theory]
    [InlineData("({1,2}, {((1,2),-1)}),1")]
    [InlineData("(({1,2}, {((1,2),-1)}),1")]
    public void SSSP_Rejects_Negative_Edge_Weights(string instance) {
        // Dijkstra's algorithm correctness depends on non-negative weights
        // The SSSP problem must reject problem instances with negative-weights during parse time
        Assert.Throws<InvalidOperationException>(() => new SSSP(instance));
    }

    [Fact]
    public void SPSP_Rejects_Source_Outside_Node_Set() {
        string instance = "(({1,2,3},{((1,2),1),((2,3),1)}),4)";
        Assert.Throws<InvalidOperationException>(() => new SPSP(instance));
    }

    // ----- Solver ----- //

    [Fact]
    public void SSSP_Solver_Default_Instantiation() {
        string instance = "({1,2,3,4,5},{((1,2),4),((1,3),2),((2,3),1),((3,5),7),((2,4),3),((4,5),9)},1)";
        SSSPSolver solver = new SSSPSolver();
        var problem = new SSSP(instance);
        string result = solver.solve(problem);
        Assert.Equal("{(1,{1}),(2,{1,2}),(3,{1,3}),(4,{1,2,4}),(5,{1,3,5})}", result);
    }

    [Fact]
    public void SSSP_Solver_Custom_Instantiation() {
        string instance = "({1,2,3,4,5,6},{((1,2),2),((1,3),4),((2,4),7),((2,3),1),((3,5),3),((4,6),1),((5,4),2),((5,6),5)},1)";
        SSSPSolver solver = new SSSPSolver();
        var problem = new SSSP(instance);
        string result = solver.solve(problem);
        Assert.Equal("{(1,{1}),(2,{1,2}),(3,{1,2,3}),(4,{1,2,3,5,4}),(5,{1,2,3,5}),(6,{1,2,3,5,4,6})}", result);
    }

    [Fact]
    public void SSSPSolver_Single_Node_No_Edges() {
        string instance = "({1},{},1)";
        SSSP problem = new SSSP(instance);
        SSSPSolver solver = new SSSPSolver();
        string result = solver.solve(problem);
        Assert.Equal("{(1,{1})}", result);
    }

    [Fact]
    public void SSSPSolver_Unreachable_Node_Returns_Empty_Path() {
        string instance = "({1,2,3},{((1,2),5)},1)";
        SSSP problem = new SSSP(instance);
        SSSPSolver solver = new SSSPSolver();
        string result = solver.solve(problem);
        Assert.Equal("{(1,{1}),(2,{1,2}),(3,{})}", result);
    }

    [Fact]
    public void SSSPSolver_Empty_Node_Set_Returns_Empty_Braces() {
        // No explicit source term and an empty node set: sourceNode resolves to "",
        // and solve() short-circuits on the nodes.Count == 0 check before touching sourceNode.
        string instance = "({},{})";
        SSSP problem = new SSSP(instance);
        SSSPSolver solver = new SSSPSolver();
        string result = solver.solve(problem);
        Assert.Equal("{}", result);
    }

    [Fact]
    public void SSSPSolver_Unweighted_Directed_Graph_Defaults_Edge_Weight_To_One() {
        // No weights supplied: BuildAdjacencyList's unweighted/ordered branch assigns weight 1.
        string instance = "({1,2,3},{(1,2),(2,3)},1)";
        SSSP problem = new SSSP(instance);
        SSSPSolver solver = new SSSPSolver();
        string result = solver.solve(problem);
        Assert.Equal("{(1,{1}),(2,{1,2}),(3,{1,2,3})}", result);
    }

    [Fact]
    public void SSSPSolver_Weighted_Undirected_Graph_Adds_Edge_In_Both_Directions() {
        // Undirected weighted edge {1,2} must be traversable from either endpoint.
        string instance = "({1,2,3},{({1,2},4),({2,3},1)},3)";
        SSSP problem = new SSSP(instance);
        SSSPSolver solver = new SSSPSolver();
        string result = solver.solve(problem);
        Assert.Equal("{(1,{3,2,1}),(2,{3,2}),(3,{3})}", result);
    }

    // Regression: SSSP.ParseGraph's unweighted-undirected grammar pattern was malformed
    // (missing the left-hand "N" operand of "unorderedcross" and its closing "}"), so no
    // unweighted, undirected SSSP instance could ever be constructed.
    [Fact]
    public void SSSPSolver_Unweighted_Undirected_Graph_Defaults_Edge_Weight_To_One() {
        string instance = "({1,2,3},{{1,2},{2,3}},1)";
        SSSP problem = new SSSP(instance);
        SSSPSolver solver = new SSSPSolver();
        string result = solver.solve(problem);
        Assert.Equal("{(1,{1}),(2,{1,2}),(3,{1,2,3})}", result);
    }

    [Fact]
    public void SSSPSolver_Output_Passes_Verifier_For_Undirected_Graph() {
        string instance = "({1,2,3},{({1,2},4),({2,3},1)},3)";
        SSSP problem = new SSSP(instance);
        string solution = new SSSPSolver().solve(problem);
        Assert.True(new SSSPVerifier().verify(problem, solution), $"Solver output failed verifier for: {instance}");
    }

    // ----- Solver: GetSteps ----- //

    [Fact]
    public void SSSPSolver_GetSteps_Returns_Empty_When_No_Nodes() {
        SSSP problem = new SSSP("({},{})");
        SSSPSolver solver = new SSSPSolver();
        var steps = SSSPSolver.GraphSteps(problem, ((ISolver<SSSP>)solver).GetSteps(problem));
        Assert.Empty(steps);
    }

    [Fact]
    public void SSSPSolver_GetSteps_Produces_One_Step_Per_Settled_Node() {
        string instance = "({1,2,3,4,5},{((1,2),4),((1,3),2),((2,3),1),((3,5),7),((2,4),3),((4,5),9)},1)";
        SSSP problem = new SSSP(instance);
        SSSPSolver solver = new SSSPSolver();
        var steps = SSSPSolver.GraphSteps(problem, ((ISolver<SSSP>)solver).GetSteps(problem)).Cast<SSSPSolver.SSSPGraphStep>().ToList();

        Assert.Equal(5, steps.Count);

        // First settled node is always the source, with no incoming edge yet.
        Assert.Equal("1", steps[0].currentNode);
        Assert.Null(steps[0].currentEdgeFrom);
        Assert.Contains("1", steps[0].knownNodes);
        Assert.Empty(steps[0].treeEdges);

        // Every node has been settled by the final step.
        Assert.Equal(5, steps[^1].knownNodes.Count);
    }

    // ----- Solver: GetTableSteps ----- //

    [Fact]
    public void SSSPSolver_GetTableSteps_Returns_Empty_When_No_Nodes() {
        SSSP problem = new SSSP("({},{})");
        SSSPSolver solver = new SSSPSolver();
        var steps = solver.GetTableSteps(problem);
        Assert.Empty(steps);
    }

    [Fact]
    public void SSSPSolver_GetTableSteps_First_Step_Has_No_Known_Nodes_And_Infinite_Displays() {
        string instance = "({1,2,3,4,5},{((1,2),4),((1,3),2),((2,3),1),((3,5),7),((2,4),3),((4,5),9)},1)";
        SSSP problem = new SSSP(instance);
        SSSPSolver solver = new SSSPSolver();
        var steps = solver.GetTableSteps(problem).Cast<SSSPSolver.SSSPTableStep>().ToList();

        var first = steps[0];
        Assert.Null(first.currentVertex);
        Assert.Equal("1", first.sourceVertex);
        Assert.Empty(first.knownSet);
        Assert.All(first.vertices.Where(v => v.name != "1"), v => {
            Assert.Equal("∞", v.display);
            Assert.Null(v.path);
            Assert.False(v.known);
            Assert.Equal("", v.order);
        });
    }

    [Fact]
    public void SSSPSolver_GetTableSteps_Emits_Two_Steps_Per_Reachable_Node_Plus_Initial() {
        // One "settled" step and one "post-relaxation" step per node that is dequeued,
        // in addition to the single initial-state step emitted before the loop starts.
        string instance = "({1,2,3,4,5},{((1,2),4),((1,3),2),((2,3),1),((3,5),7),((2,4),3),((4,5),9)},1)";
        SSSP problem = new SSSP(instance);
        SSSPSolver solver = new SSSPSolver();
        var steps = solver.GetTableSteps(problem).Cast<SSSPSolver.SSSPTableStep>().ToList();

        Assert.Equal(1 + 2 * 5, steps.Count);
    }

    [Fact]
    public void SSSPSolver_GetTableSteps_Final_Step_Has_Null_CurrentVertex_And_All_Nodes_Known() {
        // Once the priority queue empties out, isLastVertex is true and the trailing
        // relaxation step reports no "current" vertex.
        string instance = "({1,2,3,4,5},{((1,2),4),((1,3),2),((2,3),1),((3,5),7),((2,4),3),((4,5),9)},1)";
        SSSP problem = new SSSP(instance);
        SSSPSolver solver = new SSSPSolver();
        var steps = solver.GetTableSteps(problem).Cast<SSSPSolver.SSSPTableStep>().ToList();

        var last = steps[^1];
        Assert.Null(last.currentVertex);
        Assert.All(last.vertices, v => Assert.True(v.known));
    }

    [Fact]
    public void SSSPSolver_GetTableSteps_Intermediate_Relaxation_Step_Reports_Current_Vertex() {
        // Immediately after node "1" is settled and its neighbors relaxed, the queue still
        // has unvisited entries, so isLastVertex is false and currentVertex == "1".
        string instance = "({1,2,3,4,5},{((1,2),4),((1,3),2),((2,3),1),((3,5),7),((2,4),3),((4,5),9)},1)";
        SSSP problem = new SSSP(instance);
        SSSPSolver solver = new SSSPSolver();
        var steps = solver.GetTableSteps(problem).Cast<SSSPSolver.SSSPTableStep>().ToList();

        // steps[0] = initial, steps[1] = "1" settled, steps[2] = post-relax after "1"
        Assert.Equal("1", steps[2].currentVertex);
    }

    [Fact]
    public void SSSPSolver_GetTableSteps_Shows_Distance_Predecessor_And_Path_Once_Known() {
        string instance = "({1,2,3,4,5},{((1,2),4),((1,3),2),((2,3),1),((3,5),7),((2,4),3),((4,5),9)},1)";
        SSSP problem = new SSSP(instance);
        SSSPSolver solver = new SSSPSolver();
        var steps = solver.GetTableSteps(problem).Cast<SSSPSolver.SSSPTableStep>().ToList();

        var finalVertex2 = steps[^1].vertices.First(v => v.name == "2");
        Assert.Equal("4,1", finalVertex2.display);
        Assert.Equal("{1,2}", finalVertex2.path);
        Assert.True(finalVertex2.known);
        Assert.NotEqual("", finalVertex2.order);
    }

    [Fact]
    public void SSSPSolver_GetTableSteps_Unreachable_Node_Stays_Infinite_With_No_Path() {
        string instance = "({1,2,3},{((1,2),5)},1)";
        SSSP problem = new SSSP(instance);
        SSSPSolver solver = new SSSPSolver();
        var steps = solver.GetTableSteps(problem).Cast<SSSPSolver.SSSPTableStep>().ToList();

        var finalVertex3 = steps[^1].vertices.First(v => v.name == "3");
        Assert.Equal("∞", finalVertex3.display);
        Assert.Null(finalVertex3.path);
        Assert.False(finalVertex3.known);
        Assert.Equal("", finalVertex3.order);
    }

    // ----- Verifier ----- //

    [Theory]
    [InlineData("{(1,{1}),(2,{1,2}),(3,{1,3}),(4,{1,2,4}),(5,{1,3,5})}", true)]
    [InlineData("{(1,{1}),(2,{1,2}),(3,{1,3}),(4,{1,2,4}),(5,{1,2,4,5})}", false)]
    public void SSSPVerifier_Certificate_Validation(string certificate, bool expectedResult) {
        SSSP problem = new SSSP();
        SSSPVerifier verifier = new SSSPVerifier();
        Assert.Equal(expectedResult, verifier.verify(problem, certificate));
    }

    // ----- Format declarations ----- //

    [Fact]
    public void SSSP_Instance_Format_Described() {
        SSSP problem = new SSSP();
        Assert.NotNull(problem.instanceFormat);
        Assert.NotEmpty(problem.instanceFormat);
        Assert.Contains("N,E,s", problem.instanceFormat);
    }

    [Fact]
    public void SSSP_Certificate_Format_Described() {
        SSSP problem = new SSSP();
        Assert.NotNull(problem.certificateFormat);
        Assert.NotEmpty(problem.certificateFormat);
        Assert.Contains("node,path", problem.certificateFormat);
    }

    [Fact]
    public void SSSP_Certificate_Format_Example_Is_Actually_Valid() {
        // The example quoted in certificateFormat must be a real, verifiable
        // certificate for defaultInstance — not just descriptive prose.
        SSSP problem = new SSSP();
        SSSPVerifier verifier = new SSSPVerifier();
        Assert.True(verifier.verify(problem, SSSPVerifier.CertificateExample));
    }

    // ----- Visualization ----- //

    [Theory]
    [InlineData("({1,2,3,4,5},{((1,2),4),((1,3),2),((2,3),1),((3,5),7),((2,4),3),((4,5),9)},1)")]
    [InlineData("({1,2,3,4,5,6},{((1,2),2),((1,3),4),((2,4),7),((2,3),1),((3,5),3),((4,6),1),((5,4),2),((5,6),5)},1)")]
    public void SSSPVisualization_StepsVisualization_SettledTreeEdges_Accumulate_Without_Resetting(string instance) {
        SSSP problem = new SSSP(instance);
        var solver = new SSSPSolver();
        var visualization = new SSSPVisualization();

        var typedSteps = ((ISolver<SSSP>)solver).GetSteps(problem);
        var steps = SSSPSolver.GraphSteps(problem, typedSteps).Cast<object>().ToList();
        var visualSteps = visualization.StepsVisualization(problem, typedSteps);

        Assert.True(steps.Count >= 2);

        var previousSettledEdges = new HashSet<(string, string)>();
        foreach (var stepObj in steps) {
            var step = (SSSPSolver.SSSPGraphStep)stepObj;
            var knownNodes = new HashSet<string>(step.knownNodes);

            // Only edges pointing into already-settled nodes are guaranteed final;
            // edges into not-yet-settled nodes may still be relaxed away.
            var currentSettledEdges = new HashSet<(string, string)>(
                step.treeEdges.Where(e => knownNodes.Contains(e.to)));

            Assert.True(previousSettledEdges.IsSubsetOf(currentSettledEdges));

            previousSettledEdges = currentSettledEdges;
        }

        Assert.NotEmpty(previousSettledEdges);
    }

    // #781: in an undirected graph a tree edge can be walked against the order it is written in ({1,2} walked 2 -> 1),
    // weighted or not.
    [Theory]
    [InlineData("({1,2,3},{({1,2},1),({2,3},1)},3)")]
    [InlineData("({1,2,3},{{1,2},{2,3}},3)")]
    public void SSSP_UndirectedEdges_MakeAnUndirectedGraph(string instance) {
        Assert.False(new SSSP(instance).isDirected);
        Assert.True(new SSSP("({1,2,3},{((1,2),1),((2,3),1)},3)").isDirected);
    }

    [Theory]
    [InlineData("({1,2,3},{({1,2},1),({2,3},1)},3)")]
    [InlineData("({1,2,3},{{1,2},{2,3}},3)")]
    public void SSSPVisualization_SolvedVisualization_HighlightsTreeEdgesWalkedAgainstTheirWrittenOrder(string instance) {
        SSSP problem = new SSSP(instance);
        string answer = new SSSPSolver().solve(problem);
        Assert.Equal("{(1,{3,2,1}),(2,{3,2}),(3,{3})}", answer);

        var graph = (API_GraphJSON)new SSSPVisualization().SolvedVisualization(problem, answer);

        Assert.All(graph.links, link => Assert.Equal("Solution", link.color));
    }

    [Theory]
    [InlineData("({1,2,3},{({1,2},1),({2,3},1)},3)")]
    [InlineData("({1,2,3},{{1,2},{2,3}},3)")]
    public void SSSPVisualization_StepsVisualization_HighlightsTreeEdgesWalkedAgainstTheirWrittenOrder(string instance) {
        SSSP problem = new SSSP(instance);
        var steps = ((ISolver<SSSP>)new SSSPSolver()).GetSteps(problem);

        var last = (API_GraphJSON)new SSSPVisualization().StepsVisualization(problem, steps)[^1];

        // The last step settles 1 through the edge {1,2}: that edge is the current one, {2,3} is in the tree.
        Assert.Equal("ElementHighlight", last.links.Single(l => l.source == "1" && l.target == "2").color);
        Assert.Equal("Solution", last.links.Single(l => l.source == "2" && l.target == "3").color);
    }

    // #790 checked SSSP for the SPSP problem ({} accepted as a whole answer). It does not have it: an unreachable node's
    // path is {} inside a valid answer, and a bare {} is accepted only when the graph has no nodes (no pairs to give).
    [Fact]
    public void SSSP_Verifier_Accepts_An_Unreachable_Nodes_Empty_Path_But_Not_A_Bare_Empty_Answer() {
        SSSP problem = new SSSP("({1,2,3},{((1,2),5)},1)");
        string answer = new SSSPSolver().solve(problem);
        Assert.Equal("{(1,{1}),(2,{1,2}),(3,{})}", answer);
        Assert.True(new SSSPVerifier().verify(problem, answer));
        Assert.False(new SSSPVerifier().verify(problem, "{}"));
        Assert.True(new SSSPVerifier().verify(new SSSP("({},{})"), "{}"));
    }

    // The table picture's solved view is its last frame (#718): the run's frames end on the finished table, with every
    // vertex known, its final cost and predecessor, and no row highlighted. SolvedVisualization adds nothing after it.
    [Fact]
    public void SSSPTableVisualization_Frames_End_On_The_Solved_Table() {
        SSSP problem = new SSSP();
        var visualization = new SSSPTableVisualization();
        var typedSteps = ((ISolver<SSSP>)new SSSPSolver()).GetSteps(problem);

        var frames = visualization.StepsVisualization(problem, typedSteps);
        var last = Assert.IsType<API_TableJSON>(frames[^1]);

        var cost = last.rows.ToDictionary(r => r.id, r => r.cells["costPredecessor"]);
        Assert.Equal(new Dictionary<string, string> { ["1"] = "0", ["2"] = "4,1", ["3"] = "2,1", ["4"] = "7,2", ["5"] = "9,3" }, cost);
        Assert.Equal(["1", "3", "2", "4", "5"], last.rows.OrderBy(r => r.cells["order"]).Select(r => r.id));
        Assert.All(last.rows, r => Assert.Equal("\u2705", r.cells["known"]));
        Assert.All(last.rows, r => Assert.Null(r.cellColors));
        Assert.IsType<API_empty>(((IVisualization)visualization).SolvedVisualization(problem.instance, new SSSPSolver().solve(problem)));
    }
}
