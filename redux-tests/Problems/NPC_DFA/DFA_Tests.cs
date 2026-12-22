using SPADE;
using Xunit;
using API.Problems.P.P_DFA;
using API.Interfaces;
using API.Interfaces.JSON_Objects.Tables;
using API.Interfaces.Steps;
using API.Problems.P.P_DFA.Solvers;
using API.Problems.P.P_DFA.Visualizations;
using API.Problems.P.P_DFA.Verifiers;
using System.Collections.Generic;
using System.Linq;

namespace redux_tests;
#pragma warning disable CS1591

public class DFA_Tests {
    private const string DefaultInstance =
        "(({1,2,3},{a,b},{(1,a,2),(1,b,3),(2,a,2),(2,b,2),(3,a,2),(3,b,3)},1,{2}),bba)";
    // The "contains an a" automaton on input "a" (the default before #938, which now runs it on "bba").
    private const string InputAInstance =
        "(({1,2,3},{a,b},{(1,a,2),(1,b,3),(2,a,2),(2,b,2),(3,a,2),(3,b,3)},1,{2}),a)";

    // -------------------------------------------------------------------------
    // Instantiation
    // -------------------------------------------------------------------------

    [Fact]
    public void DFA_Default_Instantiation() {
        DFA dfa = new DFA();
        Assert.Equal(DefaultInstance, dfa.defaultInstance);
        Assert.Equal(DefaultInstance, dfa.instance);
    }

    [Fact]
    public void DFA_Custom_Instantiation() {
        // Even-number-of-b's machine over {a,b}
        string instance = "(({even,odd},{a,b},{(even,a,even),(even,b,odd),(odd,a,odd),(odd,b,even)},even,{even}),bb)";
        DFA dfa = new DFA(instance);
        Assert.Equal(instance, dfa.instance);
        Assert.Equal(2, dfa.nodes.Count);
        Assert.Equal("even", dfa.startState);
        Assert.Contains("even", dfa.acceptStates);
    }

    // -------------------------------------------------------------------------
    // Parsing
    // -------------------------------------------------------------------------

    [Theory]
    [InlineData("(({1,2,3},{a,b},{(1,a,2),(1,b,3),(2,a,2),(2,b,2),(3,a,2),(3,b,3)},1,{2}),a)", 3)]
    [InlineData("(({even,odd},{a,b},{(even,a,even),(even,b,odd),(odd,a,odd),(odd,b,even)},even,{even}),bb)", 2)]
    public void DFA_Parses_Correct_Node_Count(string instance, int expectedCount) {
        DFA dfa = new DFA(instance);
        Assert.Equal(expectedCount, dfa.nodes.Count);
    }

    [Theory]
    [InlineData("(({1,2,3},{a,b},{(1,a,2),(1,b,3),(2,a,2),(2,b,2),(3,a,2),(3,b,3)},1,{2}),a)", 6)]
    [InlineData("(({even,odd},{a,b},{(even,a,even),(even,b,odd),(odd,a,odd),(odd,b,even)},even,{even}),bb)", 4)]
    public void DFA_Parses_Correct_Edge_Count(string instance, int expectedCount) {
        DFA dfa = new DFA(instance);
        Assert.Equal(expectedCount, dfa.edges.Count);
    }

    [Fact]
    public void DFA_Parses_Start_State() {
        DFA dfa = new DFA(InputAInstance);
        Assert.Equal("1", dfa.startState);
    }

    [Fact]
    public void DFA_Parses_Accept_States() {
        DFA dfa = new DFA(InputAInstance);
        Assert.Single(dfa.acceptStates);
        Assert.Contains("2", dfa.acceptStates);
    }

    [Fact]
    public void DFA_Parses_Alphabet() {
        DFA dfa = new DFA(InputAInstance);
        Assert.Equal(2, dfa.alphabet.Count);
        Assert.Contains('a', dfa.alphabet);
        Assert.Contains('b', dfa.alphabet);
    }

    [Fact]
    public void DFA_Parses_Input_String() {
        DFA dfa = new DFA(InputAInstance);
        Assert.Equal("a", dfa.inputString);
    }

    // -------------------------------------------------------------------------
    // Parsing — error cases
    // -------------------------------------------------------------------------

    [Fact]
    public void DFA_Rejects_NFA_Instance_With_Epsilon_Edge() {
        // ε is not in the DFA alphabet {a,b}, so parsing an NFA instance must throw. The grammar checks each edge
        // (p is N, s is A, q is N), so SPADE rejects it and names the symbol.
        string nfaInstance =
            "(({1,2,3},{a,b},{(1,a,2),(1,ε,2),(1,b,3),(2,a,2),(2,ε,3),(2,b,2),(3,a,2),(3,b,3)},1,{2}),a)";
        var e = Assert.Throws<SpadeParseException>(() => new DFA(nfaInstance));
        Assert.Equal("Constraint s is A failed: ε is not a member", e.Message);
    }

    // #779: a state with two moves on one symbol is an NFA, not a DFA. The solver used to follow whichever edge came first.
    [Theory]
    [InlineData("(({1,2,3},{a},{(1,a,2),(1,a,3)},1,{3}),a)")]
    [InlineData("(({1,2,3},{a,b},{(1,a,2),(1,b,3),(2,a,2),(2,a,3)},1,{3}),aa)")]
    public void DFA_Rejects_Two_Transitions_On_One_Symbol_From_One_State(string instance) {
        var ex = Assert.Throws<InvalidOperationException>(() => new DFA(instance));
        Assert.Contains("NFA", ex.Message);
    }

    [Fact]
    public void DFA_Accepts_The_Same_Transition_Written_Twice() {
        DFA dfa = new DFA("(({1,2},{a},{(1,a,2),(1,a,2)},1,{2}),a)");
        Assert.Equal("1,2", new DFASolver().solve(dfa));
    }

    // #780: a symbol is one character; "ab" used to be cut to "a" without a word.
    [Theory]
    [InlineData("(({1,2},{ab,c},{(1,c,2)},1,{2}),c)")]   // in the alphabet
    public void DFA_Rejects_Multi_Character_Symbol(string instance) {
        var ex = Assert.Throws<InvalidOperationException>(() => new DFA(instance));
        Assert.Contains("one character", ex.Message);
    }

    // In a transition, a symbol of more than one character is not in the alphabet, which SPADE 0.2.0 checks first (#1114).
    [Fact]
    public void DFA_Rejects_Multi_Character_Symbol_In_A_Transition() {
        var ex = Assert.Throws<SpadeParseException>(() => new DFA("(({1,2},{a,c},{(1,ab,2)},1,{2}),a)"));
        Assert.Equal("Constraint s is A failed: ab is not a member", ex.Message);
    }

    [Fact]
    public void DFA_Rejects_Edge_With_Symbol_Not_In_Alphabet() {
        string instance = "(({1,2},{a},{(1,c,2)},1,{2}),a)";
        var e = Assert.Throws<SpadeParseException>(() => new DFA(instance));
        Assert.Equal("Constraint s is A failed: c is not a member", e.Message);
    }

    [Fact]
    public void DFA_Rejects_Unknown_Start_State() {
        string instance = "(({1,2},{a},{(1,a,2)},9,{2}),a)";
        Assert.Throws<InvalidOperationException>(() => new DFA(instance));
    }

    [Fact]
    public void DFA_Rejects_Unknown_Accept_State() {
        string instance = "(({1,2},{a},{(1,a,2)},1,{9}),a)";
        Assert.Throws<InvalidOperationException>(() => new DFA(instance));
    }

    [Fact]
    public void DFA_Rejects_Edge_From_Unknown_Node() {
        string instance = "(({1,2},{a},{(9,a,2)},1,{2}),a)";
        var e = Assert.Throws<SpadeParseException>(() => new DFA(instance));
        Assert.Equal("Constraint p is N failed: 9 is not a member", e.Message);
    }

    [Fact]
    public void DFA_Rejects_Edge_To_Unknown_Node() {
        string instance = "(({1,2},{a},{(1,a,9)},1,{2}),a)";
        var e = Assert.Throws<SpadeParseException>(() => new DFA(instance));
        Assert.Equal("Constraint q is N failed: 9 is not a member", e.Message);
    }

    // -------------------------------------------------------------------------
    // Solver
    // -------------------------------------------------------------------------

    // #896: an empty input accepted by an accepting start state answers the one-state run, which the verifier takes.
    [Fact]
    public void DFA_Solver_Empty_Input_Answer_Is_A_Certificate() {
        DFA dfa = new DFA("(({1,2},{a},{(1,a,2)},1,{1}),ε)");
        string result = new DFASolver().solve(dfa);
        Assert.Equal("1", result);
        Assert.True(new DFAVerifier().verify(dfa, result), result);
    }

    [Fact]
    public void DFA_Solver_Accepts_Valid_Input() {
        // Input "a" → 1 →a→ 2 (accept state)
        DFA dfa = new DFA(InputAInstance);
        DFASolver solver = new DFASolver();
        string result = solver.solve(dfa);
        Assert.True(new DFAVerifier().verify(dfa, result), result);
        Assert.DoesNotContain("No Solution", result);
    }

    [Fact]
    public void DFA_Solver_Answers_The_Run_As_A_Certificate() {
        // The accepted answer is the run in the verifier's certificate format, so Check takes it as is (#896).
        Assert.Equal(DFAVerifier.CertificateExample, new DFASolver().solve(new DFA(DefaultInstance)));
    }

    [Fact]
    public void DFA_Solver_Rejects_Input_Ending_In_Non_Accept_State() {
        // Input "b": 1 →b→ 3 (non-accept state)
        string instance = "(({1,2,3},{a,b},{(1,a,2),(1,b,3),(2,a,2),(2,b,2),(3,a,2),(3,b,3)},1,{2}),b)";
        DFA dfa = new DFA(instance);
        DFASolver solver = new DFASolver();
        string result = solver.solve(dfa);
        Assert.Contains("No Solution", result);
    }

    [Theory]
    [InlineData("(({1,2,3},{a,b},{(1,a,2),(1,b,3),(2,a,2),(2,b,2),(3,a,2),(3,b,3)},1,{2}),ba)")]
    [InlineData("(({even,odd},{a,b},{(even,a,even),(even,b,odd),(odd,a,odd),(odd,b,even)},even,{even}),bb)")]
    public void DFA_Solver_Accepts_Multi_Step_Input(string instance) {
        DFA dfa = new DFA(instance);
        DFASolver solver = new DFASolver();
        string result = solver.solve(dfa);
        Assert.True(new DFAVerifier().verify(dfa, result), result);
        Assert.DoesNotContain("No Solution", result);
    }

    [Fact]
    public void DFA_Solver_Rejects_Character_Not_In_Alphabet() {
        DFA dfa = new DFA("(({1,2},{a},{(1,a,2)},1,{2}),c)");
        DFASolver solver = new DFASolver();
        string result = solver.solve(dfa);
        Assert.Contains("No Solution", result);
        Assert.Contains("'c'", result);
    }

    [Fact]
    public void DFA_Solver_Accepts_Empty_String_When_Start_Is_Accept() {
        // Start state q0 is accept; ε input represents the empty string
        DFA dfa = new DFA("(({q0,q1},{a},{(q0,a,q1)},q0,{q0}),ε)");
        DFASolver solver = new DFASolver();
        string result = solver.solve(dfa);
        Assert.True(new DFAVerifier().verify(dfa, result), result);
    }

    [Fact]
    public void DFA_Solver_Rejects_Empty_String_When_Start_Is_Not_Accept() {
        // Start state q0 is NOT accept; ε input cannot reach q1. The machine reads nothing and stays in q0,
        // so it ends in a non-accepting state: ε is the empty input, not a symbol outside the alphabet (#778).
        DFA dfa = new DFA("(({q0,q1},{a},{(q0,a,q1)},q0,{q1}),ε)");
        DFASolver solver = new DFASolver();
        string result = solver.solve(dfa);
        Assert.Equal("No Solution Exists: The DFA ended in a non-accepting state", result);
    }

    [Fact]
    public void DFA_Solver_Rejects_Input_With_No_Matching_Edge() {
        // Node "1" only has an edge for 'a'; input "b" is in the alphabet but has
        // no transition out of the start state, so the DFA stalls mid-string.
        DFA dfa = new DFA("(({1,2},{a,b},{(1,a,2)},1,{2}),b)");
        DFASolver solver = new DFASolver();
        string result = solver.solve(dfa);
        Assert.Contains("No Solution Exists: DFA cannot transition", result);
    }

    [Fact]
    public void DFA_Solver_Output_Contains_Correct_State_Path() {
        // Input "ba": 1 →b→ 3 →a→ 2; all three state labels must appear in output
        DFA dfa = new DFA("(({1,2,3},{a,b},{(1,a,2),(1,b,3),(2,a,2),(2,b,2),(3,a,2),(3,b,3)},1,{2}),ba)");
        DFASolver solver = new DFASolver();
        string result = solver.solve(dfa);
        Assert.Contains("1", result);
        Assert.Contains("3", result);
        Assert.Contains("2", result);
    }

    // -------------------------------------------------------------------------
    // Verifier
    // -------------------------------------------------------------------------

    // The default machine with another input string.
    private static string DefaultMachineWithInput(string input) =>
        "(({1,2,3},{a,b},{(1,a,2),(1,b,3),(2,a,2),(2,b,2),(3,a,2),(3,b,3)},1,{2})," + input + ")";

    [Theory]
    [InlineData("a", "1,2")]       // 1 →a→ 2 (accept)
    [InlineData("ba", "1,3,2")]    // 1 →b→ 3 →a→ 2 (accept)
    [InlineData("aa", "1, 2, 2")]  // spaces after the commas are fine
    public void DFA_Verifier_Accepts_Valid_Path(string input, string certificate) {
        DFA dfa = new DFA(DefaultMachineWithInput(input));
        DFAVerifier verifier = new DFAVerifier();
        Assert.True(verifier.verify(dfa, certificate));
    }

    // #777: the certificate must be the run on this input, not just any walk to an accept state.
    [Theory]
    [InlineData("b", "1,2")]      // on b, 1 goes to 3
    [InlineData("a", "1,3,2")]    // that run reads "ba"
    [InlineData("aa", "1,2")]     // reads one symbol of two
    [InlineData("a", "1,2,2")]    // reads two symbols of one
    [InlineData("ε", "1,2")]      // the empty input reads nothing
    public void DFA_Verifier_Rejects_Path_That_Does_Not_Follow_The_Input(string input, string certificate) {
        DFA dfa = new DFA(DefaultMachineWithInput(input));
        DFAVerifier verifier = new DFAVerifier();
        Assert.False(verifier.verify(dfa, certificate));
    }

    [Theory]
    [InlineData("1,3")]    // ends in non-accept state 3
    [InlineData("1,3,3")]  // ends in non-accept state 3 after self-loop
    public void DFA_Verifier_Rejects_Path_Not_Ending_In_Accept_State(string certificate) {
        DFA dfa = new DFA(InputAInstance);
        DFAVerifier verifier = new DFAVerifier();
        Assert.False(verifier.verify(dfa, certificate));
    }

    [Theory]
    [InlineData("2,2")]   // starts at "2", not the start state "1"
    [InlineData("3,2")]   // starts at "3", not the start state "1"
    public void DFA_Verifier_Rejects_Path_Not_Starting_At_Start_State(string certificate) {
        DFA dfa = new DFA(InputAInstance);
        DFAVerifier verifier = new DFAVerifier();
        Assert.False(verifier.verify(dfa, certificate));
    }

    [Fact]
    public void DFA_Verifier_Accepts_Single_Node_When_Start_Is_Accept() {
        // q0 is both start and accept; a one-node certificate "q0" is valid
        DFA dfa = new DFA("(({q0,q1},{a},{(q0,a,q1)},q0,{q0}),ε)");
        DFAVerifier verifier = new DFAVerifier();
        Assert.True(verifier.verify(dfa, "q0"));
    }

    // -------------------------------------------------------------------------
    // Solver — output content
    // -------------------------------------------------------------------------

    [Theory]
    [InlineData("(({1,2,3},{a,b},{(1,a,2),(1,b,3),(2,a,2),(2,b,2),(3,a,2),(3,b,3)},1,{2}),a)", "1,2")]
    [InlineData("(({1,2,3},{a,b},{(1,a,2),(1,b,3),(2,a,2),(2,b,2),(3,a,2),(3,b,3)},1,{2}),ba)", "1,3,2")]
    [InlineData("(({even,odd},{a,b},{(even,a,even),(even,b,odd),(odd,a,odd),(odd,b,even)},even,{even}),bb)", "even,odd,even")]
    public void DFA_Solver_Returns_Correct_State_Path_For_Accepted_Input(string instance, string expectedPath) {
        DFA dfa = new DFA(instance);
        DFASolver solver = new DFASolver();
        string result = solver.solve(dfa);
        Assert.Equal(expectedPath, result);
    }

    // -------------------------------------------------------------------------
    // Solver — typed steps / table visualization
    // -------------------------------------------------------------------------

    private static List<SolverStep<ActiveStates>> Steps(string instance) =>
        ((ISolver)new DFASolver()).Run(instance, withSteps: true).Steps.Cast<SolverStep<ActiveStates>>().ToList();

    private static List<string> TriedStates(string instance) =>
        Steps(instance).Where(s => s.Event == StepEvent.Try).Select(s => s.Partial.States[0]).ToList();

    // The table frames DFATableVisualization builds from the steps the solver recorded.
    private static List<API_TableJSON> TableFrames(string instance) {
        var run = ((ISolver)new DFASolver()).Run(instance, withSteps: true);
        var vis = (IVisualization)new DFATableVisualization();
        return vis.StepsVisualization(instance, run.StepsFor(vis.StepShape)).Cast<API_TableJSON>().ToList();
    }

    [Fact]
    public void DFA_Steps_Try_Each_State_Of_Path_For_Accepted_Input() {
        Assert.Equal(new List<string> { "1", "2" }, TriedStates(InputAInstance));
        var steps = Steps(InputAInstance);
        Assert.Equal("Read 'a': move from 1 to 2.", steps[1].Caption);
        Assert.Equal(StepEvent.Done, steps[^1].Event);
        Assert.True(steps[^1].Ok);
    }

    [Fact]
    public void DFA_Steps_Cover_Path_Then_Reject_When_No_Solution() {
        // The same automaton on input "b": 1 →b→ 3 (non-accept).
        string instance = "(({1,2,3},{a,b},{(1,a,2),(1,b,3),(2,a,2),(2,b,2),(3,a,2),(3,b,3)},1,{2}),b)";
        Assert.Equal(new List<string> { "1", "3" }, TriedStates(instance));
        var steps = Steps(instance);
        Assert.Equal(new[] { StepEvent.Try, StepEvent.Try, StepEvent.Reject, StepEvent.Done }, steps.Select(s => s.Event));
        Assert.False(steps[^1].Ok);
    }

    [Fact]
    public void DFA_TableFrames_One_Frame_Per_Row_For_Accepted_Input() {
        // Input "a": initial row (step 0) + one transition row (step 1)
        var frames = TableFrames(InputAInstance);

        Assert.Equal(2, frames.Count);
        // Every frame carries the full trace; only the highlight moves.
        Assert.All(frames, f => Assert.Equal(2, f.rows.Count));
        Assert.Null(frames[0].rows[1].cellColors);
        Assert.NotNull(frames[0].rows[0].cellColors);
        Assert.NotNull(frames[1].rows[1].cellColors);

        var rows = frames[0].rows;
        Assert.Equal("0", rows[0].cells["step"]);
        Assert.Equal("-", rows[0].cells["symbol"]);
        Assert.Equal("-", rows[0].cells["fromState"]);
        Assert.Equal("1", rows[0].cells["toState"]);
        Assert.Equal("❌", rows[0].cells["accepting"]);

        Assert.Equal("1", rows[1].cells["step"]);
        Assert.Equal("a", rows[1].cells["symbol"]);
        Assert.Equal("1", rows[1].cells["fromState"]);
        Assert.Equal("2", rows[1].cells["toState"]);
        Assert.Equal("✅", rows[1].cells["accepting"]);
    }

    [Fact]
    public void DFA_TableFrames_Stop_At_Single_Row_For_Epsilon_Accept() {
        // Start state is accept and input is ε: no transition row is added.
        var frames = TableFrames("(({q0,q1},{a},{(q0,a,q1)},q0,{q0}),ε)");

        Assert.Single(frames);
        Assert.Single(frames[0].rows);
        Assert.Equal("✅", frames[0].rows[0].cells["accepting"]);
    }

    [Fact]
    public void DFA_TableFrames_Stop_When_Character_Not_In_Alphabet() {
        // First char 'a' transitions normally; second char 'c' is not in the alphabet
        // so the trace stalls there and no further row is added.
        var frames = TableFrames("(({1,2,3},{a,b},{(1,a,2),(1,b,3),(2,a,2),(2,b,2),(3,a,2),(3,b,3)},1,{2}),ac)");

        Assert.Equal(2, frames.Count);
        Assert.Equal("2", frames[^1].rows[^1].cells["toState"]);
    }

    [Fact]
    public void DFA_TableFrames_Stop_When_No_Matching_Edge() {
        // First char 'a' transitions to node 2, which has no outgoing edge for 'b';
        // the trace stalls there and no further row is added.
        var frames = TableFrames("(({1,2},{a,b},{(1,a,2)},1,{2}),ab)");

        Assert.Equal(2, frames.Count);
        Assert.Equal("2", frames[^1].rows[^1].cells["toState"]);
    }

    // -------------------------------------------------------------------------
    // Format declarations
    // -------------------------------------------------------------------------

    [Fact]
    public void DFA_Instance_Format_Described() {
        DFA dfa = new DFA();
        Assert.NotNull(dfa.instanceFormat);
        Assert.NotEmpty(dfa.instanceFormat);
        Assert.Contains("N,A,E,S,F", dfa.instanceFormat);
    }

    [Fact]
    public void DFA_Certificate_Format_Described() {
        DFA dfa = new DFA();
        Assert.NotNull(dfa.certificateFormat);
        Assert.NotEmpty(dfa.certificateFormat);
        Assert.Contains("q0 = S", dfa.certificateFormat);
    }

    [Fact]
    public void DFA_Certificate_Format_Example_Is_Actually_Valid() {
        // The "Example: 1,3,3,2" quoted in certificateFormat must be a real, verifiable
        // certificate for defaultInstance — not just descriptive prose.
        DFA dfa = new DFA();
        DFAVerifier verifier = new DFAVerifier();
        Assert.True(verifier.verify(dfa, DFAVerifier.CertificateExample));
    }
}
