using API.Interfaces;
using API.Interfaces.JSON_Objects.Graphs;
using API.Problems.NPComplete.NPC_CLIQUE;
using API.Problems.NPComplete.NPC_CLIQUE.ReduceTo.NPC_SUBGRAPHISOMORPHISM;
using API.Problems.NPComplete.NPC_CLIQUE.Solvers;
using API.Problems.NPComplete.NPC_SUBGRAPHISOMORPHISM;
using API.Problems.NPComplete.NPC_SUBGRAPHISOMORPHISM.Solvers;
using API.Problems.NPComplete.NPC_SUBGRAPHISOMORPHISM.Verifiers;
using API.Problems.NPComplete.NPC_SUBGRAPHISOMORPHISM.Visualizations;
using Xunit;

namespace redux_tests;
#pragma warning disable CS1591

public class SUBGRAPHISOMORPHISM_Tests {
    private const string Triangle = "({x,y,z},{{x,y},{y,z},{x,z}})";
    private const string Path3 = "({x,y,z},{{x,y},{y,z}})";
    private const string Square = "({1,2,3,4},{{1,2},{2,3},{3,4},{4,1}})";
    private const string Empty = "({},{})";

    private static readonly ISolver<SUBGRAPHISOMORPHISM>[] Solvers = { new SubgraphIsomorphismBruteForce(), new SubgraphIsomorphismUllmann() };

    private static string Instance(string g, string h) => $"({g},{h})";

    private static bool Verify(SUBGRAPHISOMORPHISM problem, string certificate) => new SubgraphIsomorphismVerifier().verify(problem, certificate);

    // --- Instance ---

    [Fact]
    public void DefaultInstance_ReadsBothGraphs() {
        var problem = new SUBGRAPHISOMORPHISM();
        Assert.Equal(["a", "b", "c", "d", "e", "f"], problem.nodes);
        Assert.Equal(7, problem.edges.Count);
        Assert.Equal(["W", "X", "Y", "Z"], problem.patternNodes);
        Assert.Equal(4, problem.patternEdges.Count);
        Assert.IsType<SubgraphIsomorphismUllmann>(((IProblem)problem).defaultSolver);
        Assert.IsType<SubgraphIsomorphismVerifier>(((IProblem)problem).defaultVerifier);
        Assert.IsType<SubgraphIsomorphismVisualization>(((IProblem)problem).defaultVisualization);
    }

    [Theory]
    [InlineData("")]
    [InlineData("({a,b},{{a,b}})")]                     // one graph only
    [InlineData("(({a,b},{{a,c}}),({x},{}))")]          // edge to a node G doesn't have
    [InlineData("(({a,b},{{a,b}}),({x},{{x,a}}))")]     // edge of H to a node of G
    [InlineData("(({a,b},{{a,a}}),({x},{}))")]          // loop
    [InlineData("(({a,b,c},{{a,b,c}}),({x},{}))")]      // three endpoints
    [InlineData("(({a,b},{(a,b)}),({x},{}))")]          // directed edge
    public void MalformedInstance_IsRefused(string instance) {
        Assert.Throws<ProblemParseException>(() => new SUBGRAPHISOMORPHISM(instance));
    }

    // --- Verifier ---

    [Theory]
    [InlineData("{(W,b),(X,c),(Y,e),(Z,d)}", true)]
    [InlineData("{(Z,d),(Y,e),(X,c),(W,b)}", true)]         // order doesn't matter
    [InlineData("{(W,a),(X,b),(Y,c),(Z,d)}", false)]        // Z-W would need the edge d-a
    [InlineData("{(W,b),(X,c),(Y,e)}", false)]              // Z has no match
    [InlineData("{(W,b),(X,c),(Y,b),(Z,c)}", false)]        // b and c used twice
    [InlineData("{(W,b),(X,c),(Y,e),(Z,d),(W,a)}", false)]  // W matched twice
    [InlineData("{(W,b),(X,c),(Y,e),(Q,d)}", false)]        // H has no Q
    [InlineData("{(W,b),(X,c),(Y,e),(Z,q)}", false)]        // G has no q
    [InlineData("{}", false)]
    public void Verifier_DefaultInstance(string certificate, bool expected) {
        Assert.Equal(expected, Verify(new SUBGRAPHISOMORPHISM(), certificate));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{W,b}")]
    [InlineData("{(W,b,c)}")]
    [InlineData("W : b, X : c, Y : e, Z : d")]
    public void Verifier_UnreadableCertificate_IsRefused(string certificate) {
        Assert.Throws<CertificateParseException>(() => Verify(new SUBGRAPHISOMORPHISM(), certificate));
    }

    // --- Solvers ---

    [Theory]
    [InlineData(Triangle, Path3, true)]    // the copy need not be induced: the triangle also has x-z
    [InlineData(Path3, Triangle, false)]
    [InlineData(Square, Path3, true)]
    [InlineData(Square, Triangle, false)]  // every degree is large enough, but there is no triangle
    [InlineData(Path3, Square, false)]     // H is larger than G
    [InlineData("({a,b,c,d,e},{{a,b},{c,d}})", "({x,y,z},{{x,y}})", true)] // a node of H with no edges
    [InlineData("({a,b},{})", "({x,y},{{x,y}})", false)]
    [InlineData(Empty, "({x},{})", false)]
    public void Solvers_AnswerKnownInstances(string g, string h, bool contains) {
        var problem = new SUBGRAPHISOMORPHISM(Instance(g, h));
        foreach (var solver in Solvers) {
            string answer = solver.solve(problem);
            if (contains) {
                Assert.True(Verify(problem, answer), $"{solver.solverName}: {answer}");
            } else {
                Assert.Equal("{}", answer);
            }
        }
    }

    // "{}" is also the right matching for a pattern with no nodes, and the verifier tells the two apart.
    [Theory]
    [InlineData(Triangle)]
    [InlineData(Empty)]
    public void EmptyPattern_IsFoundEverywhere(string g) {
        var problem = new SUBGRAPHISOMORPHISM(Instance(g, Empty));
        foreach (var solver in Solvers) {
            Assert.Equal("{}", solver.solve(problem));
        }
        Assert.True(Verify(problem, "{}"));
    }

    private static string RandomGraph(Random random, string name, int size, double density) {
        var edges = from i in Enumerable.Range(0, size)
                    from j in Enumerable.Range(i + 1, size - i - 1)
                    where random.NextDouble() < density
                    select $"{{{name}{i},{name}{j}}}";
        return $"({{{string.Join(",", Enumerable.Range(0, size).Select(i => name + i))}}},{{{string.Join(",", edges)}}})";
    }

    [Fact]
    public void Solvers_AgreeOnRandomGraphs() {
        var random = new Random(5);
        int found = 0;
        for (int round = 0; round < 300; round++) {
            string instance = Instance(RandomGraph(random, "g", random.Next(1, 7), 0.5), RandomGraph(random, "h", random.Next(1, 6), 0.6));
            var problem = new SUBGRAPHISOMORPHISM(instance);
            string[] answers = Solvers.Select(solver => solver.solve(problem)).ToArray();
            Assert.True(answers[0] == "{}" == (answers[1] == "{}"), $"{instance}: {string.Join(" and ", answers)}");
            if (answers[0] == "{}") continue;
            found++;
            Assert.All(answers, answer => Assert.True(Verify(problem, answer), $"{instance}: {answer}"));
        }
        Assert.InRange(found, 50, 250); // both answers come up often
    }

    [Fact]
    public void Ullmann_StopsWhenItsTimeIsUp() {
        var solver = new SubgraphIsomorphismUllmann { timerHasExpired = true };
        Assert.Equal(SolveRun.TimedOutAnswer, solver.solve(new SUBGRAPHISOMORPHISM()));
    }

    // --- Visualization ---

    [Fact]
    public void Visualization_DrawsBothGraphs_AndHighlightsTheCopy() {
        // Both graphs use the names 1 to 3.
        var problem = new SUBGRAPHISOMORPHISM("(({1,2,3,4},{{1,2},{2,3},{1,3},{3,4}}),({1,2,3},{{1,2},{2,3}}))");
        var visualization = new SubgraphIsomorphismVisualization();
        Assert.Equal(["1", "2", "3", "4", "H:1", "H:2", "H:3"], visualization.visualize(problem).nodes.Select(node => node.name));

        var solved = (API_GraphJSON)visualization.SolvedVisualization(problem, "{(1,1),(2,2),(3,3)}");
        Assert.Equal(["4"], solved.nodes.Where(node => node.color != "Solution").Select(node => node.name));
        // G's edge 1-3 joins two matched nodes, but no edge of H lands on it.
        Assert.Equal(["1-2", "2-3", "H:1-H:2", "H:2-H:3"],
            solved.links.Where(link => link.color == "Solution").Select(link => link.id).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("garbage")]
    [InlineData("{(1,4),(2,1),(3,2)}")] // H's edge 1-2 would need the edge 4-1
    public void Visualization_WrongAnswer_HighlightsNothing(string solution) {
        var problem = new SUBGRAPHISOMORPHISM("(({1,2,3,4},{{1,2},{2,3},{1,3},{3,4}}),({1,2,3},{{1,2},{2,3}}))");
        var picture = (API_GraphJSON)new SubgraphIsomorphismVisualization().SolvedVisualization(problem, solution);
        Assert.DoesNotContain(picture.nodes, node => node.color == "Solution");
        Assert.DoesNotContain(picture.links, link => link.color == "Solution");
    }

    // --- Clique to Subgraph Isomorphism ---

    [Fact]
    public void CliqueReduction_AsksForACompleteGraph() {
        var reduction = new CliqueToSubgraphIsomorphism("(({a,b,c,d},{{a,b},{b,c},{a,c},{c,d}}),3)");
        Assert.Equal("(({a,b,c,d},{{a,b},{b,c},{a,c},{c,d}}),({v1,v2,v3},{{v1,v2},{v1,v3},{v2,v3}}))", reduction.reductionTo.instance);
        string mapped = reduction.mapSolutions("{a,b,c}");
        Assert.Equal("{(v1,a),(v2,b),(v3,c)}", mapped);
        Assert.True(Verify(reduction.reductionTo, mapped));
        Assert.Throws<FormatException>(() => reduction.mapSolutions("{b,c,d}"));
        Assert.Equal(4, reduction.gadgets.Count);
        reduction.reduce();
        Assert.Equal(4, reduction.gadgets.Count);
    }

    // K is far larger than any pattern could be built for, or negative: still a small instance, whose answer is no.
    [Theory]
    [InlineData("3")]
    [InlineData("2000000000")]
    [InlineData("-1")]
    public void CliqueReduction_ImpossibleK_StaysSmallAndHasNoSolution(string k) {
        var target = new CliqueToSubgraphIsomorphism($"(({{a,b}},{{{{a,b}}}}),{k})").reductionTo;
        Assert.Equal(3, target.patternNodes.Count);
        Assert.Equal("{}", new SubgraphIsomorphismUllmann().solve(target));
        Assert.False(Verify(target, "{}"));
    }

    [Fact]
    public void CliqueReduction_EmptyClique_MapsToTheEmptyPattern() {
        var reduction = new CliqueToSubgraphIsomorphism("(({a,b},{{a,b}}),0)");
        Assert.Empty(reduction.reductionTo.patternNodes);
        Assert.True(Verify(reduction.reductionTo, reduction.mapSolutions("{}")));
    }

    // Clique's verifier reads a set, so a repeated node is accepted there and must be matched only once here.
    [Theory]
    [InlineData("{a,b,c,a}")]
    [InlineData("{ a, b, c, c, b }")]
    public void CliqueReduction_RepeatedCertificateNode_IsMappedOnce(string clique) {
        var reduction = new CliqueToSubgraphIsomorphism("(({a,b,c,d},{{a,b},{b,c},{a,c},{c,d}}),3)");
        string mapped = reduction.mapSolutions(clique);
        Assert.Equal("{(v1,a),(v2,b),(v3,c)}", mapped);
        Assert.True(Verify(reduction.reductionTo, mapped));
    }

    // Patterns past 26 nodes need names beyond the alphabet.
    [Fact]
    public void CliqueReduction_LargePattern_Parses() {
        string nodes = string.Join(",", Enumerable.Range(0, 40).Select(i => $"n{i}"));
        Assert.Equal(40, new CliqueToSubgraphIsomorphism($"(({{{nodes}}},{{}}),40)").reductionTo.patternNodes.Distinct().Count());
    }

    [Fact]
    public void CliqueReduction_KeepsTheAnswerOnRandomGraphs() {
        var random = new Random(7);
        int found = 0;
        for (int round = 0; round < 200; round++) {
            int size = random.Next(2, 8);
            string instance = $"({RandomGraph(random, "g", size, 0.6)},{random.Next(1, Math.Min(size, 5) + 1)})";
            string clique = new CliqueBruteForce().solve(new CLIQUE(instance));
            var reduction = new CliqueToSubgraphIsomorphism(instance);
            string copy = new SubgraphIsomorphismUllmann().solve(reduction.reductionTo);
            Assert.True(clique == "{}" == (copy == "{}"), $"{instance}: clique {clique}, copy {copy}");
            if (clique == "{}") continue;
            found++;
            Assert.True(Verify(reduction.reductionTo, copy), instance);
            Assert.True(Verify(reduction.reductionTo, reduction.mapSolutions(clique)), instance);
        }
        Assert.InRange(found, 50, 190);
    }
}
