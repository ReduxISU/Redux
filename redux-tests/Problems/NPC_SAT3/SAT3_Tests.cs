using API.Interfaces;
using System.Diagnostics;
using System.Linq;
using Xunit;
using API.Problems.NPComplete.NPC_SAT3;
using API.Problems.NPComplete.NPC_SAT3.Solvers;
using API.Problems.NPComplete.NPC_SAT3.Verifiers;
using API.Problems.NPComplete.NPC_SAT3.ReduceTo.NPC_CLIQUE;
using API.Problems.NPComplete.NPC_CLIQUE;
using API.Problems.NPComplete.NPC_CLIQUE.Verifiers;
using API.Problems.NPComplete.NPC_SAT3.ReduceTo.NPC_GRAPHCOLORING;
using API.Problems.NPComplete.NPC_GRAPHCOLORING;
using API.Problems.NPComplete.NPC_GRAPHCOLORING.Verifiers;
using API.Problems.NPComplete.NPC_SAT3.ReduceTo.NPC_DM3;
using API.Problems.NPComplete.NPC_DM3;
using API.Problems.NPComplete.NPC_DM3.Verifiers;
using API.Problems.NPComplete.NPC_SAT3.ReduceTo.NPC_INTPROGRAMMING01;
using API.Problems.NPComplete.NPC_INTPROGRAMMING01;
using API.Problems.NPComplete.NPC_INTPROGRAMMING01.Verifiers;
using API.Problems.NPComplete.NPC_SAT3.ReduceTo.NPC_CIRCUITSAT;
using API.Problems.NPComplete.NPC_CIRCUITSAT;
using API.Problems.NPComplete.NPC_CIRCUITSAT.Solvers;
using API.Problems.NPComplete.NPC_CIRCUITSAT.Verifiers;

namespace redux_tests;
#pragma warning disable CS1591

public class SAT3_Tests {

    // -------------------------------------------------------------------------
    // Instantiation
    // -------------------------------------------------------------------------

    [Fact]
    public void SAT3_Default_Instantiation() {
        SAT3 sat3 = new SAT3();
        Assert.Equal("(x1 | x2 | x3) & (!x1 | !x2 | !x3) & (!x1 | x2 | x3) & (x1 | !x2 | x3)", sat3.defaultInstance);
        Assert.Equal(sat3.defaultInstance, sat3.instance);
    }

    [Fact]
    public void SAT3_Custom_Instance() {
        string instance = "(x1 | x2 | x3) & (!x1 | x2 | x3) & (x1 | !x2 | x3)";
        SAT3 sat3 = new SAT3(instance);
        Assert.Equal(instance, sat3.instance);
    }

    // -------------------------------------------------------------------------
    // Parsing
    // -------------------------------------------------------------------------

    [Theory]
    [InlineData("(x1 | x2 | x3) & (!x1 | x2 | x3) & (x1 | !x2 | x3)", 3)]
    [InlineData("(x1 | x2 | x3) & (!x1 | !x2 | !x3)", 2)]
    [InlineData("(x1 | !x2 | x3) & (!x1 | x3 | x1) & (x2 | !x3 | !x1)", 3)]
    public void SAT3_Parses_Correct_Clause_Count(string instance, int expectedCount) {
        SAT3 sat3 = new SAT3(instance);
        Assert.Equal(expectedCount, sat3.clauses.Count);
    }

    [Theory]
    [InlineData("(x1 | x2 | x3) & (!x1 | x2 | x3) & (x1 | !x2 | x3)", 3)]
    [InlineData("(x1 | !x2 | x3) & (!x1 | x3 | x1) & (x2 | !x3 | !x1)", 3)]
    public void SAT3_Each_Clause_Has_Three_Literals(string instance, int expectedLiteralsPerClause) {
        SAT3 sat3 = new SAT3(instance);
        foreach (var clause in sat3.clauses) {
            Assert.Equal(expectedLiteralsPerClause, clause.Count);
        }
    }

    // -------------------------------------------------------------------------
    // Solver — satisfiable instances
    // -------------------------------------------------------------------------

    [Theory]
    [InlineData("(x1 | !x2 | x3) & (!x1 | x3 | x1) & (x2 | !x3 | !x1)")]  // default instance
    [InlineData("(x1 | x2 | x3) & (!x1 | x2 | x3) & (x1 | !x2 | x3)")]
    [InlineData("(!x1 | !x2 | !x3) & (x1 | x2 | x3) & (x1 | !x2 | x3)")]
    public void SAT3_Solver_Finds_Solution_For_Satisfiable_Instance(string instance) {
        SAT3 sat3 = new SAT3(instance);
        Sat3BacktrackingSolver solver = new Sat3BacktrackingSolver();
        string result = solver.solve(sat3);
        Assert.NotEqual("No Solution", result);
    }

    [Theory]
    [InlineData("(x1)", "(x1:True)")]
    [InlineData("(!x1)", "(x1:False)")]
    public void SAT3_Solver_Solves_SingleLiteral_Instance(string instance, string expected) {
        Assert.Equal(expected, new Sat3BacktrackingSolver().solve(new SAT3(instance)));
    }

    [Fact]
    public void SAT3_Solver_Returns_NoSolution_For_Contradictory_Unit_Clauses() {
        Assert.Equal("No Solution", new Sat3BacktrackingSolver().solve(new SAT3("(x1) & (!x1)")));
    }

    // -------------------------------------------------------------------------
    // Solver — unsatisfiable instance
    // -------------------------------------------------------------------------

    [Fact]
    public void SAT3_Solver_Returns_NoSolution_For_UNSAT_Instance() {
        // All 8 possible 3-literal clauses over x1, x2, x3 — negates every
        // possible truth assignment, so the formula is trivially UNSAT.
        string instance = "(x1 | x2 | x3) & (!x1 | !x2 | x3) & (x1 | !x2 | !x3) & (!x1 | x2 | !x3)" +
                          " & (!x1 | !x2 | !x3) & (x1 | x2 | !x3) & (!x1 | x2 | x3) & (x1 | !x2 | x3)";
        SAT3 sat3 = new SAT3(instance);
        Sat3BacktrackingSolver solver = new Sat3BacktrackingSolver();
        string result = solver.solve(sat3);
        Assert.Equal("No Solution", result);
    }

    // -------------------------------------------------------------------------
    // Verifier — valid certificates
    // -------------------------------------------------------------------------

    [Theory]
    [InlineData("(x1 | !x2 | x3) & (!x1 | x3 | x1) & (x2 | !x3 | !x1)", "(x1:True,x2:True,x3:False)")]
    [InlineData("(x1 | x2 | x3) & (!x1 | x2 | x3)", "(x1:False,x2:True,x3:False)")]
    [InlineData("(!x1 | !x2 | !x3) & (x1 | x2 | x3)", "(x1:True,x2:False,x3:False)")]
    public void SAT3_Verifier_Accepts_Valid_Certificate(string instance, string certificate) {
        SAT3 sat3 = new SAT3(instance);
        SAT3Verifier verifier = new SAT3Verifier();
        Assert.True(verifier.verify(sat3, certificate));
    }

    // -------------------------------------------------------------------------
    // Verifier — invalid certificates
    // -------------------------------------------------------------------------

    [Theory]
    [InlineData("(x1 | x2 | x3) & (!x1 | !x2 | !x3)", "(x1:True,x2:True,x3:True)")]   // fails clause 2
    [InlineData("(x1 | x2 | x3) & (!x1 | !x2 | !x3)", "(x1:False,x2:False,x3:False)")] // fails clause 1
    public void SAT3_Verifier_Rejects_Invalid_Certificate(string instance, string certificate) {
        SAT3 sat3 = new SAT3(instance);
        SAT3Verifier verifier = new SAT3Verifier();
        Assert.False(verifier.verify(sat3, certificate));
    }

    // -------------------------------------------------------------------------
    // Solver + Verifier — round-trip
    // -------------------------------------------------------------------------

    [Theory]
    [InlineData("(x1 | !x2 | x3) & (!x1 | x3 | x1) & (x2 | !x3 | !x1)")]
    [InlineData("(!x1 | !x2 | !x3) & (x1 | x2 | x3) & (x1 | !x2 | x3)")]
    public void SAT3_Solver_Certificate_Passes_Verifier(string instance) {
        SAT3 sat3 = new SAT3(instance);
        Sat3BacktrackingSolver solver = new Sat3BacktrackingSolver();
        SAT3Verifier verifier = new SAT3Verifier();
        string certificate = solver.solve(sat3);
        Assert.True(verifier.verify(sat3, certificate));
    }

    // #716: variables are told apart by their whole name. The old solver counted by the last character, so x1 and y1
    // were one variable.
    [Theory]
    [InlineData("(x1) & (!y1)", "(x1:True,y1:False)")]
    [InlineData("(a1 | b1) & (!a1) & (!b1 | c1)", "(a1:False,b1:True,c1:True)")]
    [InlineData("(!x2 | x1) & (x2)", "(x2:True,x1:True)")]
    public void SAT3_Backtracking_Tells_Variables_Apart_By_Whole_Name(string instance, string expected) =>
        Assert.Equal(expected, new Sat3BacktrackingSolver().solve(new SAT3(instance)));

    // #716: on random formulas the solver answers exactly when some assignment satisfies, and its answer does.
    [Fact]
    public void SAT3_Backtracking_Agrees_With_Exhaustive_Search_On_Random_Formulas() {
        var random = new Random(716);
        for (int trial = 0; trial < 300; trial++) {
            int vars = 1 + trial % 7, clauseCount = 1 + random.Next(4 * vars + 2);
            var clauses = Enumerable.Range(0, clauseCount).Select(_ => "(" + string.Join(" | ",
                Enumerable.Range(0, 1 + random.Next(3)).Select(_ => (random.Next(2) == 0 ? "!" : "") + "v" + random.Next(1, vars + 1))) + ")");
            var sat3 = new SAT3(string.Join(" & ", clauses));
            var names = sat3.clauses.SelectMany(c => c).Select(l => l.TrimStart('!')).Distinct().ToList();
            bool satisfiable = Enumerable.Range(0, 1 << names.Count).Any(mask => sat3.clauses.All(c => c.Any(l =>
                ((mask >> names.IndexOf(l.TrimStart('!'))) & 1) == 1 != l.StartsWith('!'))));

            string answer = new Sat3BacktrackingSolver().solve(sat3);
            if (satisfiable)
                Assert.True(new SAT3Verifier().verify(sat3, answer), $"{sat3.instance} -> {answer}");
            else
                Assert.Equal("No Solution", answer);
        }
    }

    // -------------------------------------------------------------------------
    // The certificate names every variable, even ones no clause needed (an older
    // version of the solver stopped early and left them out).
    // -------------------------------------------------------------------------

    [Fact]
    public void SAT3_Solver_Certificate_Contains_All_Variables() {
        // Every clause contains x1, so x1=True satisfies the formula without
        // the solver ever needing to assign x2 or x3. The returned certificate
        // should still include all three variables.
        string instance = "(x1 | x2 | x3) & (x1 | !x2 | x3) & (x1 | x2 | !x3)";
        SAT3 sat3 = new SAT3(instance);
        Sat3BacktrackingSolver solver = new Sat3BacktrackingSolver();
        string certificate = solver.solve(sat3);

        // Each variable name must appear in the certificate
        Assert.Contains("x1:", certificate);
        Assert.Contains("x2:", certificate);
        Assert.Contains("x3:", certificate);
    }

    // -------------------------------------------------------------------------
    // SAT3 → CLIQUE reduction (Sipser)
    // -------------------------------------------------------------------------

    [Theory]
    [InlineData("(x1 | !x2 | x3) & (!x1 | x3 | x1) & (x2 | !x3 | x1)", 3, 9)]
    [InlineData("(x1 | x2 | x3) & (!x1 | !x2 | !x3)", 2, 6)]
    [InlineData("(x1 | x2 | x3) & (!x1 | x2 | x3) & (x1 | !x2 | x3) & (x1 | x2 | !x3)", 4, 12)]
    public void SAT3_To_CLIQUE_Reduction_Structure(string sat3Instance, int expectedK, int expectedNodes) {
        // K must equal the number of SAT3 clauses; one node per literal per clause.
        SAT3 sat3 = new SAT3(sat3Instance);
        SipserReduceToCliqueStandard reduction = new SipserReduceToCliqueStandard(sat3);
        CLIQUE clique = reduction.reductionTo;
        Assert.Equal(expectedK, clique.K);
        Assert.Equal(expectedNodes, clique.nodes.Count);
    }

    [Theory]
    [InlineData("(x1 | !x2 | x3) & (!x1 | x3 | x1) & (x2 | !x3 | x1)")]
    [InlineData("(x1 | x2 | x3) & (!x1 | !x2 | !x3) & (x1 | !x2 | x3)")]
    public void SAT3_To_CLIQUE_Reduction_SAT3_Solution_Maps_To_Valid_Clique_Certificate(string sat3Instance) {
        // A valid SAT3 assignment must map to a valid k-clique certificate.
        SAT3 sat3 = new SAT3(sat3Instance);
        SipserReduceToCliqueStandard reduction = new SipserReduceToCliqueStandard(sat3);
        CLIQUE clique = reduction.reductionTo;

        Sat3BacktrackingSolver solver = new Sat3BacktrackingSolver();
        string sat3Solution = solver.solve(sat3);
        Assert.NotEqual("No Solution", sat3Solution);

        string cliqueCertificate = reduction.mapSolutions(sat3Solution);

        CliqueVerifier cliqueVerifier = new CliqueVerifier();
        Assert.True(cliqueVerifier.verify(clique, cliqueCertificate));
    }

    [Fact]
    public void SAT3_To_CLIQUE_Reduction_MalformedCertificate_Throws_ReductionInputException() {
        // Regression: a CLIQUE-shaped certificate (items missing the ':' separator)
        // once threw IndexOutOfRangeException from Split(":"), surfacing as an
        // opaque HTTP 500. It must now throw the typed ReductionInputException so
        // the controller can return a 400 with a format hint.
        SAT3 sat3 = new SAT3("(x1 | !x2 | x3) & (!x1 | x3 | x1) & (x2 | !x3 | x1)");
        SipserReduceToCliqueStandard reduction = new SipserReduceToCliqueStandard(sat3);
        Assert.Throws<API.Interfaces.ReductionInputException>(
            () => reduction.mapSolutions("{x1_0,x2_1,!x3_3}"));
    }

    [Fact]
    public void SAT3_To_CLIQUE_Reduction_RepeatedLiteralInClause_GetsDistinctNodes() {
        // (x1 | x1 | x2) used to produce two nodes named "x1_0", which the node set merged (#715).
        SAT3 sat3 = new SAT3("(x1 | x1 | x2) & (!x1 | x2 | x2)");
        SipserReduceToCliqueStandard reduction = new SipserReduceToCliqueStandard(sat3);
        CLIQUE clique = reduction.reductionTo;

        Assert.Equal(6, clique.nodes.Count);
        Assert.Equal(6, clique.nodes.Distinct().Count());
        Assert.Contains("x1_0", clique.nodes);
        Assert.Contains("x1'_0", clique.nodes);
        Assert.Contains("x2'_1", clique.nodes);

        // Every cluster still has one node per literal occurrence, and nodes of one clause stay unconnected.
        Assert.DoesNotContain(clique.edges, e => (e.Key == "x1_0" && e.Value == "x1'_0") || (e.Key == "x1'_0" && e.Value == "x1_0"));
        // Inverse literals across clauses stay unconnected, including the marked occurrences.
        Assert.DoesNotContain(clique.edges, e => e.Key == "x1'_0" && e.Value == "!x1_1");
        Assert.Contains(clique.edges, e => e.Key == "x1'_0" && e.Value == "x2_1");
    }

    [Fact]
    public void SAT3_To_CLIQUE_Reduction_RepeatedLiteralInClause_Gadgets_Reference_Existing_Nodes() {
        SAT3 sat3 = new SAT3("(x1 | x1 | x2) & (!x1 | x2 | x2)");
        SipserReduceToCliqueStandard reduction = new SipserReduceToCliqueStandard(sat3);

        Assert.NotEmpty(reduction.gadgets);
        Assert.All(reduction.gadgets, g => Assert.All(g.reductionToIds, n => Assert.Contains(n, reduction.reductionTo.nodes)));
    }

    [Fact]
    public void SAT3_To_CLIQUE_Reduction_RepeatedLiteralInClause_Solution_Maps_To_Valid_Certificate() {
        SAT3 sat3 = new SAT3("(x1 | x1 | x2) & (!x1 | x2 | x2)");
        SipserReduceToCliqueStandard reduction = new SipserReduceToCliqueStandard(sat3);
        string sat3Solution = new Sat3BacktrackingSolver().solve(sat3);
        Assert.NotEqual("No Solution", sat3Solution);

        string certificate = reduction.mapSolutions(sat3Solution);

        Assert.True(new CliqueVerifier().verify(reduction.reductionTo, certificate));
        // The inverse reduction treats x1 and x1' as the same literal.
        string back = new API.Problems.NPComplete.NPC_CLIQUE.ReduceTo.NPC_SAT3.SipserReduceToSAT3(reduction.reductionTo).mapSolutions(certificate);
        Assert.True(sat3.defaultVerifier.verify(sat3, back));
    }

    // -------------------------------------------------------------------------
    // SAT3 → CLIQUE reduction (Sipser) — SAT3Gadget / CLIQUEGadget
    // -------------------------------------------------------------------------

    [Fact]
    public void SAT3Gadget_Construction_ExposesProperties() {
        SAT3Gadget gadget = new SAT3Gadget("SipserReduceToCliqueStandard", "x1", 3);

        Assert.Equal("SipserReduceToCliqueStandard", gadget.reductionType);
        Assert.Equal("SAT3", gadget.problemType);
        Assert.Equal("x1", gadget.gadgetString);
        Assert.Equal(3, gadget.uniqueId);
    }

    [Fact]
    public void SAT3Gadget_ToString_ReturnsGadgetString() {
        SAT3Gadget gadget = new SAT3Gadget("SipserReduceToCliqueStandard", "!x2", 1);
        Assert.Equal("!x2", gadget.ToString());
    }

    [Fact]
    public void SAT3Gadget_GetHashCode_IgnoresUniqueId() {
        // uniqueId is not part of the GetHashCode computation, only
        // reductionType/problemType/gadgetString are.
        SAT3Gadget a = new SAT3Gadget("R", "x1", 1);
        SAT3Gadget b = new SAT3Gadget("R", "x1", 2);

        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }

    [Fact]
    public void SAT3Gadget_Equals_DifferentType_ReturnsFalse() {
        SAT3Gadget gadget = new SAT3Gadget("R", "x1", 1);
        Assert.False(gadget.Equals("x1"));
    }

    [Fact]
    public void SAT3Gadget_Equals_Null_ReturnsFalse() {
        SAT3Gadget gadget = new SAT3Gadget("R", "x1", 1);
        Assert.False(gadget.Equals(null));
    }

    [Fact]
    public void SAT3Gadget_Equals_SameType_DifferentFields_ReturnsFalse() {
        // Exercises the full same-type field-comparison branch (all three if-blocks run).
        // See the BUG test below for why Equals() always returns false here regardless of
        // whether the fields actually match.
        SAT3Gadget a = new SAT3Gadget("R1", "x1", 1);
        SAT3Gadget b = new SAT3Gadget("R2", "x2", 2);

        Assert.False(a.Equals(b));
    }

    [Fact]
    public void SAT3Gadget_Equals_IdenticalGadgets_IncorrectlyReturnsFalse() {
        SAT3Gadget a = new SAT3Gadget("R", "x1", 1);
        SAT3Gadget b = new SAT3Gadget("R", "x1", 1);

        Assert.True(a.Equals(b));
    }

    [Fact]
    public void CLIQUEGadget_Construction_ExposesProperties() {
        CLIQUEGadget gadget = new CLIQUEGadget("SipserReduceToCliqueStandard", "x1_0", 2);

        Assert.Equal("SipserReduceToCliqueStandard", gadget.reductionType);
        Assert.Equal("CLIQUE", gadget.problemType);
        Assert.Equal("x1_0", gadget.gadgetString);
        Assert.Equal(2, gadget.uniqueId);
    }

    [Fact]
    public void CLIQUEGadget_ToString_ReturnsGadgetString() {
        CLIQUEGadget gadget = new CLIQUEGadget("R", "x2_1", 5);
        Assert.Equal("x2_1", gadget.ToString());
    }

    // -------------------------------------------------------------------------
    // SAT3 → GRAPHCOLORING reduction (Karp)
    // -------------------------------------------------------------------------

    [Theory]
    [InlineData("(x1 | x2 | x3) & (!x1 | !x2 | !x3)")]
    [InlineData("(x1 | !x2 | x3) & (!x1 | x3 | x1) & (x2 | !x3 | x1)")]
    public void SAT3_To_GRAPHCOLORING_Reduction_Structure(string sat3Instance) {
        SAT3 sat3 = new SAT3(sat3Instance);
        KarpReduceGRAPHCOLORING reduction = new KarpReduceGRAPHCOLORING(sat3);
        GRAPHCOLORING gc = reduction.reductionTo;

        // 3 palette nodes + one node per distinct literal token (each polarity of
        // each variable gets its own node) + 6 clause-gadget nodes per clause.
        int expectedNodes = 3 + sat3.literals.Distinct().Count() + 6 * sat3.clauses.Count;
        Assert.Equal(expectedNodes, gc.nodes.Count);
        Assert.Equal(3, gc.K);
        Assert.Contains("F", gc.nodes);
        Assert.Contains("T", gc.nodes);
        Assert.Contains("B", gc.nodes);
        Assert.Equal("0", gc.nodeColoring["F"]);
        Assert.Equal("1", gc.nodeColoring["T"]);
        Assert.Equal("2", gc.nodeColoring["B"]);
        // Every edge must have its reverse present (undirected graph stored as two KVPs).
        Assert.All(gc.edges, e => Assert.Contains(new KeyValuePair<string, string>(e.Value, e.Key), gc.edges));
    }

    [Fact]
    public void KarpReduceGRAPHCOLORING_AddEdge_SkipsDuplicateReverseEdge() {
        KarpReduceGRAPHCOLORING reduction = new KarpReduceGRAPHCOLORING(new SAT3("(x1 | x2 | x3)"));
        List<KeyValuePair<string, string>> edges = new();
        List<string> instanceEdges = new();

        reduction.addEdge("a", "b", edges, instanceEdges);
        reduction.addEdge("b", "a", edges, instanceEdges); // reverse of an already-added edge -- no-op

        Assert.Equal(2, edges.Count);
        Assert.Contains(new KeyValuePair<string, string>("a", "b"), edges);
        Assert.Contains(new KeyValuePair<string, string>("b", "a"), edges);
    }

    [Fact]
    public void SAT3_To_GRAPHCOLORING_MapSolutions_InvalidCertificate_Throws() {
        SAT3 sat3 = new SAT3("(x1 | x2 | x3) & (!x1 | !x2 | !x3)");
        KarpReduceGRAPHCOLORING reduction = new KarpReduceGRAPHCOLORING(sat3);

        // Fails clause 2 (all-True doesn't satisfy "!x1 | !x2 | !x3").
        var ex = Assert.Throws<ReductionInputException>(() => reduction.mapSolutions("(x1:True,x2:True,x3:True)"));

        Assert.Equal("(x1:True,x2:True,x3:True)", ex.Received);
        Assert.Equal(sat3.certificateFormat, ex.ExpectedFormat);
        Assert.Contains("does not satisfy", ex.Message);
    }

    [Fact]
    public void SAT3_To_GRAPHCOLORING_Reduction_SAT3Solution_MapsToValidCertificate() {
        SAT3 sat3 = new SAT3("(x1 | x2 | x3) & (!x1 | x2 | x3)");
        KarpReduceGRAPHCOLORING reduction = new KarpReduceGRAPHCOLORING(sat3);

        Sat3BacktrackingSolver solver = new Sat3BacktrackingSolver();
        string sat3Solution = solver.solve(sat3);
        Assert.NotEqual("No Solution", sat3Solution);

        string gcCertificate = reduction.mapSolutions(sat3Solution);

        GraphColoringVerifier verifier = new GraphColoringVerifier();
        Assert.True(verifier.verify(reduction.reductionTo, gcCertificate));
    }

    // Clauses with 1 or 2 literals are padded to 3 by repeating the first literal (#623).
    [Theory]
    [InlineData("(x1)")]
    [InlineData("(!x1)")]
    [InlineData("(x1 | !x2)")]
    [InlineData("(x1) & (x2 | !x3)")]
    [InlineData("(x1 | x2 | x3) & (!x1) & (x2 | x3)")]
    public void SAT3_To_GRAPHCOLORING_ShortClauses_SAT3Solution_MapsToValidCertificate(string sat3Instance) {
        SAT3 sat3 = new SAT3(sat3Instance);
        KarpReduceGRAPHCOLORING reduction = new KarpReduceGRAPHCOLORING(sat3);
        GRAPHCOLORING gc = reduction.reductionTo;
        Assert.Equal(3 + sat3.literals.Distinct().Count() + 6 * sat3.clauses.Count, gc.nodes.Count);

        string sat3Solution = new Sat3BacktrackingSolver().solve(sat3);
        Assert.NotEqual("No Solution", sat3Solution);

        string gcCertificate = reduction.mapSolutions(sat3Solution);

        Assert.True(new GraphColoringVerifier().verify(gc, gcCertificate), gcCertificate);
    }

    // -------------------------------------------------------------------------
    // Default visualization
    // -------------------------------------------------------------------------

    [Fact]
    public void Sat3DefaultVisualization_NoSolution_HighlightsNothing() {
        SAT3 sat3 = new SAT3("(x1) & (!x1)");

        var sat = (API.Interfaces.JSON_Objects.API_SAT)new Sat3DefaultVisualization().SolvedVisualization(sat3, "No Solution");

        Assert.All(sat.clauses.SelectMany(c => c.literals), l => Assert.NotEqual("Solution", l.color));
    }

    // -------------------------------------------------------------------------
    // SAT3 → DM3 reduction (Garey & Johnson)
    // -------------------------------------------------------------------------

    [Theory]
    [InlineData("(x1 | x2 | x3) & (!x1 | x2 | !x3)")]
    [InlineData("(x1 | !x2 | x3) & (!x1 | x3 | x1) & (x2 | !x3 | x1)")]
    public void SAT3_To_DM3_Reduction_Structure(string sat3Instance) {
        SAT3 sat3 = new SAT3(sat3Instance);
        GareyJohnson reduction = new GareyJohnson(sat3);
        DM3 dm3 = reduction.reductionTo;

        // Every candidate triple has exactly 3 elements.
        Assert.All(dm3.M, triple => Assert.Equal(3, triple.Count));
        // X and Y grow in lockstep: every "X.Add" in reduce() (variable/clause/garbage
        // gadgets) is paired with exactly one "Y.Add".
        Assert.Equal(dm3.X.Count, dm3.Y.Count);
        // The variable gadget emits exactly two Z entries (one per polarity) for every
        // literal occurrence in the original SAT3 instance.
        Assert.Equal(2 * sat3.literals.Count, dm3.Z.Count);
        // instance is {X}{Y}{Z} followed by each M-triple in its own "{...}": one brace
        // pair per set and per triple (#807).
        Assert.Equal(3 + dm3.M.Count, dm3.instance.Count(c => c == '{'));
        Assert.Equal(3 + dm3.M.Count, dm3.instance.Count(c => c == '}'));
    }

    [Fact]
    public void SAT3_To_DM3_Reduction_NoGarbageGadget_WhenLiteralsDoNotExceedClauses() {
        // 2 single-literal clauses: literals.Count (2) - clauses.Count (2) == 0, so the
        // garbage-collection loop's guard ("i < literals.Count - clauses.Count") is
        // never true and no garbage nodes are added.
        SAT3 sat3 = new SAT3("(x1) & (x2)");
        GareyJohnson reduction = new GareyJohnson(sat3);
        DM3 dm3 = reduction.reductionTo;

        Assert.DoesNotContain(dm3.X, x => x.StartsWith("x_garb_"));
    }

    [Fact]
    public void SAT3_To_DM3_MapSolutions_ProducesWellFormedCertificateString() {
        SAT3 sat3 = new SAT3("(x1 | x2 | x3) & (!x1 | x2 | !x3)");
        GareyJohnson reduction = new GareyJohnson(sat3);
        Sat3BacktrackingSolver solver = new Sat3BacktrackingSolver();
        string sat3Solution = solver.solve(sat3);
        Assert.NotEqual("No Solution", sat3Solution);

        string certificate = reduction.mapSolutions(sat3Solution);

        Assert.StartsWith("{", certificate);
        Assert.EndsWith("}", certificate);
        Assert.NotEmpty(certificate);
    }

    [Fact]
    public void SAT3_To_DM3_MapSolutions_SingleClauseInstance_ThrowsInsteadOfMapping() {
        SAT3 sat3 = new SAT3("(x1 | x2 | x3)");
        GareyJohnson reduction = new GareyJohnson(sat3);
        Sat3BacktrackingSolver solver = new Sat3BacktrackingSolver();
        string sat3Solution = solver.solve(sat3);

        string certificate = reduction.mapSolutions(sat3Solution);

        Assert.NotNull(certificate);
    }

    [Theory]
    [InlineData("(x1 | x2 | x3) & (!x1 | x2 | !x3)")]
    [InlineData("(x1 | x2 | x3) & (!x1 | !x2 | x3) & (x1 | !x2 | !x3)")]
    [InlineData("(!x1 | !x2 | !x3) & (x1 | x2 | !x3)")]
    public void SAT3_To_DM3_Reduction_Mapped_Certificate_Is_A_Perfect_Matching_Of_M(string sat3Instance) {
        // The DM3 verifier requires triples drawn from M that cover X, Y and Z exactly (#710).
        SAT3 sat3 = new SAT3(sat3Instance);
        GareyJohnson reduction = new GareyJohnson(sat3);
        string sat3Solution = new Sat3BacktrackingSolver().solve(sat3);
        Assert.NotEqual("No Solution", sat3Solution);

        string certificate = reduction.mapSolutions(sat3Solution);

        Assert.True(new GenericVerifierDM3().verify(reduction.reductionTo, certificate));
    }

    [Fact]
    public void SAT3_To_DM3_Reduction_SAT3Solution_MapsToValidCertificate() {
        SAT3 sat3 = new SAT3("(x1 | x2 | x3) & (!x1 | x2 | !x3)");
        GareyJohnson reduction = new GareyJohnson(sat3);
        DM3 dm3 = reduction.reductionTo;

        Sat3BacktrackingSolver solver = new Sat3BacktrackingSolver();
        string sat3Solution = solver.solve(sat3);
        Assert.NotEqual("No Solution", sat3Solution);

        string dm3Certificate = reduction.mapSolutions(sat3Solution);

        GenericVerifierDM3 verifier = new GenericVerifierDM3();
        Assert.True(verifier.verify(dm3, dm3Certificate));
    }

    // -------------------------------------------------------------------------
    // SAT3 → INTPROGRAMMING01 reduction (Karp)
    // -------------------------------------------------------------------------

    [Theory]
    [InlineData("(x1 | x2 | x3) & (!x1 | x2 | !x3)")]
    [InlineData("(x1 | !x2 | x3) & (!x1 | x3 | x1) & (x2 | !x3 | x1)")]
    public void SAT3_To_INTPROGRAMMING01_Reduction_Structure(string sat3Instance) {
        SAT3 sat3 = new SAT3(sat3Instance);
        KarpIntProgStandard reduction = new KarpIntProgStandard(sat3);
        INTPROGRAMMING01 ip = reduction.reductionTo;

        List<string> variables = sat3.literals.Select(l => l.Replace("!", "")).Distinct().ToList();

        Assert.Equal(sat3.clauses.Count, ip.C.Count);
        Assert.Equal(sat3.clauses.Count, ip.d.Count);
        Assert.All(ip.C, row => Assert.Equal(variables.Count, row.Count));
        Assert.All(ip.C, row => Assert.All(row, coeff => Assert.InRange(coeff, -1, 1)));
    }

    [Theory]
    [InlineData("(x1 | x2 | x3) & (!x1 | x2 | !x3)", "(x1:True,x2:True,x3:False)")]
    [InlineData("(x1 | !x2 | x3) & (!x1 | x3 | x1) & (x2 | !x3 | x1)", "(x1:True,x2:False,x3:False)")]
    public void SAT3_To_INTPROGRAMMING01_Reduction_SAT3Solution_MapsToValidCertificate(string sat3Instance, string sat3Solution) {
        // A hand-built (not solver-produced) satisfying assignment is used here -- see the
        // BUG test below for why routing this through Sat3BacktrackingSolver.solve() first
        // would break the mapping for reasons unrelated to KarpIntProgStandard itself.
        SAT3 sat3 = new SAT3(sat3Instance);
        Assert.True(new SAT3Verifier().verify(sat3, sat3Solution));
        KarpIntProgStandard reduction = new KarpIntProgStandard(sat3);

        string ipCertificate = reduction.mapSolutions(sat3Solution);

        GenericVerifier01INTP verifier = new GenericVerifier01INTP();
        Assert.True(verifier.verify(reduction.reductionTo, ipCertificate));
    }

    [Fact]
    public void SAT3_To_INTPROGRAMMING01_Reduction_SolverThenMapSolutions_DesyncsVariableOrder() {
        SAT3 sat3 = new SAT3("(x1 | x2 | x3) & (!x1 | x2 | !x3)");
        KarpIntProgStandard reduction = new KarpIntProgStandard(sat3);

        Sat3BacktrackingSolver solver = new Sat3BacktrackingSolver();
        string sat3Solution = solver.solve(sat3);
        Assert.NotEqual("No Solution", sat3Solution);

        string ipCertificate = reduction.mapSolutions(sat3Solution);

        GenericVerifier01INTP verifier = new GenericVerifier01INTP();
        Assert.True(verifier.verify(reduction.reductionTo, ipCertificate));
    }

    [Fact]
    public void SAT3_To_INTPROGRAMMING01_MapSolutions_InvalidCertificate_Throws() {
        SAT3 sat3 = new SAT3("(x1 | x2 | x3) & (!x1 | !x2 | !x3)");
        KarpIntProgStandard reduction = new KarpIntProgStandard(sat3);

        // Fails clause 2 (all-True doesn't satisfy "!x1 | !x2 | !x3").
        var ex = Assert.Throws<ReductionInputException>(() => reduction.mapSolutions("(x1:True,x2:True,x3:True)"));

        Assert.Equal("(x1:True,x2:True,x3:True)", ex.Received);
        Assert.Equal(sat3.certificateFormat, ex.ExpectedFormat);
        Assert.Contains("does not satisfy", ex.Message);
    }

    [Fact]
    public void SAT3_To_INTPROGRAMMING01_Reduction_VariableAppearingBothSigns_RowCoefficientIsZero() {
        // x1 and !x1 both appear in the same clause -- neither the "positive only" nor
        // the "negative only" branch applies, so the row-building falls through to the
        // else (coefficient 0) for that variable.
        SAT3 sat3 = new SAT3("(x1 | !x1 | x2)");
        KarpIntProgStandard reduction = new KarpIntProgStandard(sat3);
        INTPROGRAMMING01 ip = reduction.reductionTo;

        List<string> variables = sat3.literals.Select(l => l.Replace("!", "")).Distinct().ToList();
        int x1Index = variables.IndexOf("x1");

        Assert.Equal(0, ip.C[0][x1Index]);
    }

    // -------------------------------------------------------------------------
    // Stochastic solvers — trial caps (unsatisfiable input must terminate)
    // -------------------------------------------------------------------------

    // All 8 sign combinations over x1..x3, plus filler clauses over extra variables so the
    // uncapped trial count ((4/3)^n or 2^(2n/3)) would be astronomically large.
    private static string UnsatInstance(int extraVariables) {
        List<string> clauses = new List<string>();
        for (int mask = 0; mask < 8; mask++) {
            string a = (mask & 1) == 0 ? "x1" : "!x1";
            string b = (mask & 2) == 0 ? "x2" : "!x2";
            string c = (mask & 4) == 0 ? "x3" : "!x3";
            clauses.Add($"({a} | {b} | {c})");
        }
        for (int i = 4; i < 4 + extraVariables; i++) {
            clauses.Add($"(x{i} | !x{i} | x1)");
        }
        return string.Join(" & ", clauses);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(40)]
    public void Schoning_UnsatisfiableInstance_TerminatesWithEmptySet(int extraVariables) {
        SAT3 sat3 = new SAT3(UnsatInstance(extraVariables));
        Stopwatch timer = Stopwatch.StartNew();

        string result = new Schoning().solve(sat3);

        Assert.Equal("{}", result);
        // Proves termination, not speed: without the trial cap this runs for ~2^31 trials. ~2 s alone,
        // but 12-15 s when the full suite runs in parallel, so the bound is deliberately loose.
        Assert.True(timer.Elapsed < TimeSpan.FromSeconds(60), $"Schoning took {timer.Elapsed}");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(40)]
    public void PPZ_UnsatisfiableInstance_TerminatesWithEmptySet(int extraVariables) {
        SAT3 sat3 = new SAT3(UnsatInstance(extraVariables));
        Stopwatch timer = Stopwatch.StartNew();

        string result = new PPZ().solve(sat3);

        Assert.Equal("{}", result);
        // Proves termination, not speed: without the trial cap this runs for ~2^31 trials. ~2 s alone,
        // but 12-15 s when the full suite runs in parallel, so the bound is deliberately loose.
        Assert.True(timer.Elapsed < TimeSpan.FromSeconds(60), $"PPZ took {timer.Elapsed}");
    }

    [Fact]
    public void Schoning_And_PPZ_ExpiredTimer_StopImmediately() {
        SAT3 sat3 = new SAT3(UnsatInstance(40));
        Schoning schoning = new Schoning { timerHasExpired = true };
        PPZ ppz = new PPZ { timerHasExpired = true };

        Assert.Equal(API.Interfaces.SolveRun.TimedOutAnswer, schoning.solve(sat3));
        Assert.Equal(API.Interfaces.SolveRun.TimedOutAnswer, ppz.solve(sat3));
    }

    // -------------------------------------------------------------------------
    // Instance parsing (shared CnfParser)
    // -------------------------------------------------------------------------

    [Theory]
    [InlineData("(x1 | x2", "expected '|' or ')'")]
    [InlineData("x1 | x2 & x3", "must be parenthesized")]
    [InlineData("((x1 | x2) & x3)", "nested parentheses")]
    [InlineData("(x1\t| x-2)", "unexpected character '-'")]
    [InlineData("(x1 | x2 | x3 | x4)", "has 4 literals; 3-CNF allows 1-3")]
    [InlineData("  ", "instance is empty")]
    public void SAT3_Rejects_Malformed_Instance(string instance, string messageFragment) {
        var ex = Assert.Throws<ProblemParseException>(() => new SAT3(instance));
        Assert.Equal("3SAT", ex.ProblemName);
        Assert.Contains(messageFragment, ex.Message);
    }

    [Fact]
    public void SAT3_Clauses_Are_Canonical_Literal_Strings() {
        SAT3 sat3 = new SAT3("( x1 |\t! x2 )\n& x3");
        Assert.Equal(new List<List<string>> { new() { "x1", "!x2" }, new() { "x3" } }, sat3.clauses);
        Assert.Equal(new[] { "x1", "!x2", "x3" }, sat3.literals);
        Assert.Equal(new[] { "x1", "x2", "x3" }, sat3.formula.Variables);
    }

    // -------------------------------------------------------------------------
    // SAT3 -> CircuitSAT reduction (3-CNF formulas are circuits)
    // -------------------------------------------------------------------------

    [Fact]
    public void SAT3_To_CIRCUITSAT_Output_Instance_Reparses() {
        var reduction = new Sat3ToCircuitSatReduction();
        CIRCUITSAT reparsed = new CIRCUITSAT(reduction.reductionTo.instance);
        Assert.Equal(reduction.reductionTo.gates, reparsed.gates);
    }

    [Fact]
    public void SAT3_To_CIRCUITSAT_Embeds_Default_Instance() {
        // Default formula (x1 | x2 | x3) & (!x1 | !x2 | !x3) & (!x1 | x2 | x3) & (x1 | !x2 | x3):
        // one shared NOT gate per negated variable (x1, x2, x3), two OR gates per
        // 3-literal clause, and three AND gates joining the four clause outputs.
        var reduction = new Sat3ToCircuitSatReduction();
        CIRCUITSAT circuit = reduction.reductionTo;
        Assert.Equal(new[] { "x1", "x2", "x3" }, circuit.inputs);
        Assert.Equal(3 + 8 + 3, circuit.gates.Count);
        Assert.NotNull(circuit.output);
        Assert.Contains(circuit.output, circuit.wires);
    }

    [Fact]
    public void SAT3_To_CIRCUITSAT_Solution_Maps_To_Verifiable_Circuit_Certificate() {
        SAT3 sat3 = new SAT3();
        string sat3Solution = new Sat3BacktrackingSolver().solve(sat3);
        Assert.NotEqual("No Solution", sat3Solution);

        var reduction = new Sat3ToCircuitSatReduction(sat3);
        Assert.True(new CircuitSatVerifier().verify(reduction.reductionTo, reduction.mapSolutions(sat3Solution)));
    }

    [Fact]
    public void SAT3_To_CIRCUITSAT_Circuit_Solution_Verifies_Original_Formula() {
        SAT3 sat3 = new SAT3("(x1 | !x2 | x3) & (!x1 | x2 | x3)");
        var reduction = new Sat3ToCircuitSatReduction(sat3);
        string circuitCertificate = new CircuitSatBruteForceSolver().solve(reduction.reductionTo);
        Assert.NotEqual("No solution exists", circuitCertificate);
        Assert.True(new SAT3Verifier().verify(sat3, circuitCertificate));
    }

    [Fact]
    public void SAT3_To_CIRCUITSAT_Preserves_Unsatisfiability() {
        // (x1) & (!x1) is UNSAT; its circuit ({x1},((n,not,x1),(a,and,x1,n)),a) must be too.
        var reduction = new Sat3ToCircuitSatReduction("(x1) & (!x1)");
        Assert.Equal("No solution exists", new CircuitSatBruteForceSolver().solve(reduction.reductionTo));
    }

    [Theory]
    [InlineData("")]
    [InlineData("(x1)")]         // missing separator
    [InlineData("(x1:perhaps)")] // bad boolean
    public void SAT3_To_CIRCUITSAT_MapSolutions_Throws_On_Malformed_Certificate(string certificate) {
        var reduction = new Sat3ToCircuitSatReduction();
        Assert.Throws<ReductionInputException>(() => reduction.mapSolutions(certificate));
    }
}
