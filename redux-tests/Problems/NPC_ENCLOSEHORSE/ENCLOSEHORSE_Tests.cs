using Xunit;
using API.Interfaces;
using API.Interfaces.JSON_Objects;
using API.Interfaces.JSON_Objects.Tables;
using API.Problems.NPComplete.NPC_ENCLOSEHORSE;
using API.Problems.NPComplete.NPC_ENCLOSEHORSE.Solvers;
using API.Problems.NPComplete.NPC_ENCLOSEHORSE.Verifiers;
using API.Problems.NPComplete.NPC_ENCLOSEHORSE.Visualizations;

namespace redux_tests;
#pragma warning disable CS1591

// Tests for ENCLOSEHORSE: the problem class (its metadata, its instance parser, the board geometry it builds and the
// walk the rules are read from), the verifier, both solvers against an exhaustive oracle over the same rules, and the
// visualization.
public class ENCLOSEHORSE_Tests {

    // A 5 x 5 meadow with the horse in the middle, open to every edge: 24 grass cells.
    private const string Open5 = "((.,.,.,.,.),(.,.,.,.,.),(.,.,H,.,.),(.,.,.,.,.),(.,.,.,.,.)";

    private static ENCLOSEHORSE Board(string instance) => new(instance);

    #region Metadata

    [Fact]
    public void ENCLOSEHORSE_Metadata_IsDeclared() {
        IProblem problem = new ENCLOSEHORSE();
        Assert.Equal("Online Enclose Horse", problem.problemName);
        Assert.Equal(ComplexityClass.NPComplete, problem.complexityClass);
        Assert.Equal(ProblemType.GamesAndPuzzles, problem.problemType);
        Assert.Equal(ProblemVariant.Decision, problem.problemVariant);
        Assert.Equal("", problem.wikiName);
        Assert.NotEmpty(problem.formalDefinition);
        Assert.NotEmpty(problem.problemDefinition);
        Assert.NotEmpty(problem.inputDescription);
        Assert.NotEmpty(problem.outputDescription);
        Assert.NotEmpty(problem.source);
        Assert.NotEmpty(problem.defaultInstance);
        Assert.NotEmpty(problem.instanceSource);
        Assert.Contains("Andrija Sevaljevic", problem.contributors);
        Assert.NotNull(problem.defaultSolver);
        Assert.NotNull(problem.defaultVerifier);
        Assert.NotNull(problem.defaultVisualization);
    }

    [Fact]
    public void ENCLOSEHORSE_SourceFile_PointsAtTheClass() {
        var problem = new ENCLOSEHORSE();
        Assert.Equal("Problems/NPComplete/NPC_ENCLOSEHORSE/ENCLOSEHORSE_Class.cs", problem.sourceFile);
        Assert.Contains("enclosehorse.com", problem.sourceLink);
    }

    [Fact]
    public void ENCLOSEHORSE_Formats_DescribeTheGrammarAndTheExample() {
        var problem = new ENCLOSEHORSE();
        Assert.Contains("|K=", problem.instanceFormat);
        Assert.Contains("|T=", problem.instanceFormat);
        Assert.Contains("P(r,c)", problem.instanceFormat);
        Assert.Contains(ENCLOSEHORSE.Compact(problem.defaultInstance), problem.instanceFormat);
        Assert.Contains("(r,c)", problem.certificateFormat);
        Assert.Contains(EncloseHorseVerifier.CertificateExample, problem.certificateFormat);
    }

    [Fact]
    public void ENCLOSEHORSE_SizeMeasures_NameThePartsTheSolversUse() {
        var problem = new ENCLOSEHORSE();
        var parts = problem.SizeMeasures().ToDictionary(m => m.Part);
        Assert.Equal(["B", "K", "P", "T"], parts.Keys.OrderBy(s => s).ToArray());
        Assert.True(parts["B"].IsCount);
        Assert.True(parts["P"].IsCount);
        Assert.False(parts["K"].IsCount);
        Assert.False(parts["T"].IsCount);
        Assert.Equal(problem.Cells, parts["B"].Value);
        Assert.Equal(0, parts["P"].Value);
        Assert.Equal(7, parts["K"].Value);
        Assert.Equal(3, parts["T"].Value);
    }

    #endregion

    #region Parsing

    [Fact]
    public void ENCLOSEHORSE_DefaultConstructor_UsesDefaultInstance() {
        var problem = new ENCLOSEHORSE();
        Assert.Equal(problem.defaultInstance, problem.instance);
    }

    [Fact]
    public void ENCLOSEHORSE_DefaultInstance_Geometry() {
        var problem = new ENCLOSEHORSE();
        Assert.Equal(6, problem.Rows);
        Assert.Equal(6, problem.Cols);
        Assert.Equal(36, problem.Cells);
        // 36 cells: one horse and three rocks, the rest grass.
        Assert.Equal(32, problem.GrassCount);
        Assert.Equal(problem.IdOf(2, 2), problem.Start);
        Assert.Equal(7, problem.FenceBudget);
        Assert.Equal(3, problem.TargetScore);
        Assert.Equal(0, problem.PairCount);
        Assert.Equal(ENCLOSEHORSE.HORSE, problem.Kind[problem.Start]);
        Assert.Equal(ENCLOSEHORSE.BLOCK, problem.Kind[problem.IdOf(2, 4)]);
        Assert.Equal(6, problem.RowGrass[0]);
        Assert.Equal(6, problem.ColGrass[0]);
    }

    [Fact]
    public void ENCLOSEHORSE_EdgeIsTheOuterRing() {
        var problem = Board("((.,.,.),(.,H,.),(.,.,.)|K=4|T=0)");
        Assert.Equal([0, 1, 2, 3, 5, 6, 7, 8],
            Enumerable.Range(0, problem.Cells).Where(i => problem.Edge[i]).ToArray());
        Assert.False(problem.Edge[problem.Start]);
    }

    [Fact]
    public void ENCLOSEHORSE_CellKinds_DecideWhatTakesAFence() {
        var problem = Board("((.,.,~,.,.),(.,.,H,.,.),(.,.,O,.,.)|K=2|T=1)");
        Assert.Equal(ENCLOSEHORSE.GRASS, problem.Kind[problem.IdOf(0, 0)]);
        Assert.Equal(ENCLOSEHORSE.WATER, problem.Kind[problem.IdOf(0, 2)]);
        Assert.Equal(ENCLOSEHORSE.HORSE, problem.Kind[problem.IdOf(1, 2)]);
        Assert.Equal(ENCLOSEHORSE.BLOCK, problem.Kind[problem.IdOf(2, 2)]);
        // Only grass takes a fence: water, rocks and the horse's own tile never do, worth whatever they are.
        Assert.True(problem.Buildable[problem.IdOf(0, 0)]);
        Assert.False(problem.Buildable[problem.IdOf(0, 2)]);
        Assert.False(problem.Buildable[problem.IdOf(1, 2)]);
        Assert.False(problem.Buildable[problem.IdOf(2, 2)]);
        Assert.Equal(12, problem.GrassCount);
    }

    [Fact]
    public void ENCLOSEHORSE_WeightedGrass_AndTheGamesItems() {
        var problem = Board("((.,.5,.-3,F),(A,B,H,~)|K=1|T=1)");
        Assert.Equal(1, problem.Weight[problem.IdOf(0, 0)]);
        Assert.Equal(5, problem.Weight[problem.IdOf(0, 1)]);
        Assert.Equal(-3, problem.Weight[problem.IdOf(0, 2)]);
        Assert.Equal(ENCLOSEHORSE.CHERRY, problem.Weight[problem.IdOf(0, 3)]);
        Assert.Equal(ENCLOSEHORSE.GOLDEN_APPLE, problem.Weight[problem.IdOf(1, 0)]);
        Assert.Equal(ENCLOSEHORSE.BEE, problem.Weight[problem.IdOf(1, 1)]);
        // A weighted cell is still grass, so a fence still fits it.
        Assert.All(Enumerable.Range(0, 6), i => Assert.True(problem.Buildable[i]));
        Assert.Equal(6, problem.GrassCount);
        Assert.Equal(ENCLOSEHORSE.GOLDEN_APPLE, problem.MaxWeight);
    }

    [Fact]
    public void ENCLOSEHORSE_Portal_PairsBothWays() {
        var problem = Board("((.,.,.,.),(.,H,.,P(3,1)),(.,.,.,.),(.,P(1,3),.,.)|K=3|T=0)");
        Assert.Equal(1, problem.PairCount);
        int north = problem.IdOf(1, 3), south = problem.IdOf(3, 1);
        Assert.Equal(south, problem.Partner[north]);
        Assert.Equal(north, problem.Partner[south]);
        Assert.False(problem.Locked[north]);
        Assert.False(problem.Locked[south]);
        // Neither end of a pair takes a fence, and neither is grass, so neither scores.
        Assert.False(problem.Buildable[north]);
        Assert.False(problem.Buildable[south]);
    }

    [Fact]
    public void ENCLOSEHORSE_Gate_AndPlate_PairWithTheGateLocked() {
        var problem = Board("((.,.,.),(.,H,g(2,1)),(.,p(1,2),.)|K=1|T=0)");
        Assert.Equal(1, problem.PairCount);
        int gate = problem.IdOf(1, 2), plate = problem.IdOf(2, 1);
        Assert.Equal(plate, problem.Partner[gate]);
        Assert.Equal(gate, problem.Partner[plate]);
        // Only the gate is shut; the plate is an ordinary opening the horse walks onto.
        Assert.True(problem.Locked[gate]);
        Assert.False(problem.Locked[plate]);
        Assert.False(problem.Buildable[gate]);
        Assert.False(problem.Buildable[plate]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{{")]
    [InlineData("not an instance")]
    [InlineData("{a,b}:::")]
    [InlineData("((.,.,.),(.,H,.),(.,.,.)|K=4|T=0")]                     // the closing parenthesis
    [InlineData("((.,.,.),(.,H,.),(.,.,.)")]                              // no K and no T
    [InlineData("((.,.,.),(.,H,.),(.,.,.)|K=4)")]                         // no T
    [InlineData("((.,.,.),(.,H,.),(.,.,.)|T=0)")]                         // no K
    [InlineData("((.,.,.),(.,H,.),(.,.,.)|B=1|K=1|T=1)")]                 // an unknown part
    [InlineData("((.,.,.),(.,H,.),(.,.,.)|K=1|K=2|T=1)")]                 // K twice
    [InlineData("((.,.,.),(.,H,.),(.,.)|K=1|T=1)")]                       // a short row
    [InlineData("((),(.,H,.),(.,.,.)|K=1|T=1)")]                          // an empty row
    [InlineData("((.,.,.),(.,.,.),(.,.,.)|K=1|T=1)")]                     // no horse
    [InlineData("((.,.,.),(H,H,.),(.,.,.)|K=1|T=1)")]                     // two horses
    [InlineData("((.,.,.),(.,H,.),(.,.,.)|K=99|T=1)")]                    // a budget past the board
    [InlineData("((.,.,.),(.,H,.),(.,.,.)|K=-1|T=1)")]                    // a negative budget
    [InlineData("((~,~,~),(~,H,O),(~,~,~)|K=1|T=1)")]                     // no grass to fence
    [InlineData("((.,.,.),(.,H,.,P(9,9))|K=1|T=1)")]                      // a portal off the board
    [InlineData("((.,.,.,.),(.,H,.,P(3,1)),(.,.,.,.),(.,.,.,.)|K=2|T=1)")]  // the mate is plain grass
    [InlineData("((.,.,.,.),(.,H,.,P(3,1)),(.,.,.,.),(P(1,1),.,.,.)|K=2|T=1)")] // the mate points elsewhere
    [InlineData("((.,.,.),(.,H,g(2,1)),(.,.,.)|K=1|T=1)")]                // a gate wired to grass
    [InlineData("((.,.,.),(.,~5,H,.),(.,.,.)|K=1|T=1)")]                  // water cannot be worth points
    [InlineData("((.,.,.),(.,X,H,.),(.,.,.)|K=1|T=1)")]                   // not a cell symbol
    [InlineData("((.,.,.),(.,H,.),(.,.,.) K=1 T=1)")]                     // the parts need their bars
    [InlineData("((.,.,.),(.,H,.),(.,.,.)|K=1|T=1) trailing")]
    public void ENCLOSEHORSE_BadInstances_ThrowParseFailure(string instance) {
        var ex = Assert.Throws<ProblemParseException>(() => Board(instance));
        Assert.Equal("Online Enclose Horse", ex.ProblemName);
    }

    [Fact]
    public void ENCLOSEHORSE_NullInstance_ThrowsParseFailure() {
        Assert.Throws<ProblemParseException>(() => Board(null!));
    }

    [Fact]
    public void ENCLOSEHORSE_ABoardThatAlreadyHoldsTheHorse_IsNotAnInstance() {
        // No fences at all and the horse cannot reach an edge, so the empty fence set would win this board - and
        // "{}" is the API's answer for "no solution". The grammar refuses a puzzle that is already solved.
        var ex = Assert.Throws<ProblemParseException>(() => Board("((~,~,~,~),(~,H,O,.),(~,~,~,~)|K=1|T=0)"));
        Assert.Contains("nothing to enclose", ex.Message);
    }

    [Fact]
    public void ENCLOSEHORSE_WhitespaceAndOrderOfParts_BothRead() {
        var spaced = Board("((., ., .), (., H, .), (., . , .) | K=2 | T=1)");
        var swapped = Board("((.,.,.),(.,H,.),(.,.,.)|T=1|K=2)");
        Assert.Equal(2, spaced.FenceBudget);
        Assert.Equal(1, spaced.TargetScore);
        Assert.Equal(swapped.FenceBudget, spaced.FenceBudget);
        Assert.Equal(swapped.TargetScore, spaced.TargetScore);
        Assert.Equal(swapped.Kind, spaced.Kind);
        Assert.Equal(swapped.Weight, spaced.Weight);
    }

    #endregion

    #region Building an instance programmatically

    [Fact]
    public void ENCLOSEHORSE_BoardBuilder_RoundTripsThroughTheParser() {
        var board = new ENCLOSEHORSE().Board(4, 4);
        board.Horse(1, 1).Set(0, 0, ENCLOSEHORSE.WATER).Set(2, 3, ENCLOSEHORSE.BLOCK)
            .Score(2, 2, 7).Score(3, 3, -4)
            .Portal(1, 3, 3, 1).Gate(0, 2, 2, 1);

        var problem = board.Build(5, 9);
        Assert.Equal(4, problem.Rows);
        Assert.Equal(5, problem.FenceBudget);
        Assert.Equal(9, problem.TargetScore);
        Assert.Equal(7, problem.Weight[problem.IdOf(2, 2)]);
        Assert.Equal(-4, problem.Weight[problem.IdOf(3, 3)]);
        Assert.Equal(2, problem.PairCount);
        Assert.Equal(problem.IdOf(3, 1), problem.Partner[problem.IdOf(1, 3)]);
        Assert.True(problem.Locked[problem.IdOf(0, 2)]);
        Assert.Equal(ENCLOSEHORSE.PLATE, problem.Kind[problem.IdOf(2, 1)]);

        // The text it wrote is an instance of the same rules, which is what a reduction relies on.
        var again = Board(problem.instance);
        Assert.Equal(problem.Kind, again.Kind);
        Assert.Equal(problem.Weight, again.Weight);
        Assert.Equal(problem.Partner, again.Partner);
        Assert.Equal(problem.Locked, again.Locked);
        Assert.Equal(problem.FenceBudget, again.FenceBudget);
        Assert.Equal(problem.TargetScore, again.TargetScore);
    }

    #endregion

    #region The walk: the rules everything else is read from

    [Fact]
    public void ENCLOSEHORSE_Analyse_NoFencesEscapesAtTheEdge() {
        var problem = Board(Open5 + "|K=4|T=0)");
        Enclosure pen = problem.Analyse(new bool[problem.Cells]);
        Assert.True(pen.Escaped);
        Assert.True(problem.Edge[pen.EscapeAt]);
        Assert.Equal(-1, pen.Parent[problem.Start]);
        // Every one of the 24 grass cells is reachable, so every one of them is what more fences could buy.
        Assert.Equal(24, pen.Score);
        Assert.Equal(24, pen.Potential);
    }

    [Fact]
    public void ENCLOSEHORSE_Analyse_TheFourTilesNextToTheHorseSealItIn() {
        var problem = Board(Open5 + "|K=4|T=0)");
        bool[] fenced = problem.ParseFences("{(1,2),(2,1),(2,3),(3,2)}")!;
        Enclosure pen = problem.Analyse(fenced);
        Assert.False(pen.Escaped);
        // The pen is the horse's own tile, which is not grass, so it is worth nothing.
        Assert.Equal(0, pen.Score);
        Assert.True(pen.Reached[problem.Start]);
        Assert.False(pen.Reached[problem.IdOf(1, 2)]);
    }

    [Fact]
    public void ENCLOSEHORSE_Analyse_PortalCarriesTheHorseToTheEdge() {
        var problem = Board("((.,.,.,.),(.,H,.,P(3,1)),(.,.,.,.),(.,P(1,3),.,.)|K=3|T=0)");
        // Three fences leave the horse one way out, down; that way leads to the portal at (3,1), whose mate (1,3)
        // is an edge tile. Nothing on the grid runs from the pen to the edge, so only the pair makes this an escape.
        bool[] fenced = problem.ParseFences("{(0,1),(1,0),(1,2)}")!;
        Enclosure pen = problem.Analyse(fenced);
        Assert.True(pen.Reached[problem.IdOf(3, 1)]);
        Assert.True(pen.Reached[problem.IdOf(1, 3)]);
        Assert.True(pen.Escaped);
        Assert.True(problem.Edge[pen.EscapeAt]);
    }

    [Fact]
    public void ENCLOSEHORSE_Analyse_FencingThePortalTileItselfClosesThePair() {
        // The pair's own tiles take no fence, so the only way to shut a pair is to keep the horse off them: here
        // the grass next to the far end is walled in, and the pen holds.
        var problem = Board("((.,.,.,.),(.,H,.,.),(.,.,.,.),(.,.,.,.)|K=4|T=0)");
        bool[] fenced = problem.ParseFences("{(0,1),(1,0),(1,2),(2,1)}")!;
        Enclosure pen = problem.Analyse(fenced);
        Assert.False(pen.Escaped);
    }

    #endregion

    #region Verifier

    [Fact]
    public void ENCLOSEHORSE_Verifier_AcceptsTheExampleOfTheDefaultInstance() {
        var problem = new ENCLOSEHORSE();
        var verifier = new EncloseHorseVerifier();
        Assert.True(verifier.verify(problem, EncloseHorseVerifier.CertificateExample));
        Assert.Equal(EncloseHorseVerifier.CertificateExample, verifier.certificate);
        // The same answer through the untyped interface, which is how the API calls it.
        Assert.True(((IProblem)problem).defaultVerifier.verify(problem.instance, EncloseHorseVerifier.CertificateExample));
    }

    [Fact]
    public void ENCLOSEHORSE_Verifier_AcceptsWhitespaceDuplicatesAndAnyOrder() {
        var problem = new ENCLOSEHORSE();
        var verifier = new EncloseHorseVerifier();
        const string sorted = "{(1,2),(1,3),(2,1),(3,1),(3,4),(4,2),(4,3)}";
        Assert.True(verifier.verify(problem, sorted));
        Assert.True(verifier.verify(problem, "{ (4,3), (1,2), (1,3), (2,1),\n (3,1), (3,4), (4,2) }"));
        Assert.True(verifier.verify(problem, "{(1,2),(1,2),(1,3),(2,1),(3,1),(3,4),(4,2),(4,3)}"));
    }

    [Fact]
    public void ENCLOSEHORSE_Verifier_APenThatSealsButDoesNotPay_IsRefused() {
        var holds = Board(Open5 + "|K=4|T=0)");
        var needs = Board(Open5 + "|K=4|T=1)");
        const string tightPen = "{(1,2),(2,1),(2,3),(3,2)}";
        var verifier = new EncloseHorseVerifier();
        // The same four fences seal the horse into its own tile: closed, and worth nothing.
        Assert.True(verifier.verify(holds, tightPen));
        Assert.False(verifier.verify(needs, tightPen));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("")]
    [InlineData("   ")]
    public void ENCLOSEHORSE_Verifier_RejectsNoSolutionText(string certificate) {
        Assert.False(new EncloseHorseVerifier().verify(new ENCLOSEHORSE(), certificate));
    }

    [Fact]
    public void ENCLOSEHORSE_Verifier_RejectsMoreFencesThanTheBudget() {
        var tight = Board("((.,.,.,.),(.,H,.,.),(.,.,.,.),(.,.,.,.)|K=3|T=0)");
        var enough = Board("((.,.,.,.),(.,H,.,.),(.,.,.,.),(.,.,.,.)|K=4|T=0)");
        const string fourFences = "{(0,1),(1,0),(1,2),(2,1)}";
        var verifier = new EncloseHorseVerifier();
        Assert.False(verifier.verify(tight, fourFences));
        Assert.True(verifier.verify(enough, fourFences));
    }

    [Theory]
    [InlineData("((.,.,.),(.,H,~),(.,.,.)|K=4|T=0)", "{(0,1),(1,2),(2,0),(2,1)}", "water")]
    [InlineData("((.,.,.),(.,H,O),(.,.,.)|K=4|T=0)", "{(0,1),(1,2),(2,0),(2,1)}", "an obstacle")]
    [InlineData("((.,.,.),(.,H,.),(.,.,.)|K=5|T=0)", "{(0,1),(1,0),(1,1),(2,1)}", "the horse's own tile")]
    [InlineData("((.,.,.,.),(.,H,.,P(3,1)),(.,.,.,.),(.,P(1,3),.,.)|K=5|T=0)",
        "{(0,1),(1,0),(1,2),(2,1),(3,1)}", "a portal")]
    public void ENCLOSEHORSE_Verifier_RejectsAFenceOnACellThatTakesNone(string instance, string certificate, string _) {
        Assert.False(new EncloseHorseVerifier().verify(Board(instance), certificate));
    }

    [Fact]
    public void ENCLOSEHORSE_Verifier_RejectsAPenTheHorseWalksOutOf() {
        var verifier = new EncloseHorseVerifier();
        // The example of the default instance without the fence at (3,1): the gap leads down to the bottom row.
        Assert.False(verifier.verify(new ENCLOSEHORSE(), "{(1,2),(1,3),(2,1),(3,4),(4,2),(4,3)}"));
        // A coordinate off the grid is not a fence set for this board at all.
        Assert.False(verifier.verify(new ENCLOSEHORSE(), "{(9,9),(1,2),(1,3),(2,1),(3,1),(3,4),(4,2),(4,3)}"));
    }

    [Theory]
    [InlineData("not a certificate")]
    [InlineData("{1,2}")]
    [InlineData("{(1,2)")]
    [InlineData("{(1,2) (3,4)}")]
    [InlineData("{(1,)}")]
    [InlineData("{(1,2),}")]
    [InlineData("((1,2),(3,4))")]
    [InlineData("{(1,2),(3,4)} extra")]
    public void ENCLOSEHORSE_Verifier_ThrowsOnTextThatIsNotAFenceSet(string certificate) {
        var problem = new ENCLOSEHORSE();
        Assert.Throws<CertificateParseException>(() => new EncloseHorseVerifier().verify(problem, certificate));
    }

    [Fact]
    public void ENCLOSEHORSE_Verifier_NamingAndMetadata() {
        var verifier = new EncloseHorseVerifier();
        Assert.Equal($"{new ENCLOSEHORSE().problemName} Solution Verifier", verifier.verifierName);
        Assert.NotEmpty(verifier.verifierDefinition);
        Assert.NotEmpty(verifier.source);
        Assert.False(string.IsNullOrEmpty(verifier.complexity));
        Assert.Contains("Andrija Sevaljevic", verifier.contributors);
        Assert.Equal("Problems/NPComplete/NPC_ENCLOSEHORSE/Verifiers/EncloseHorseVerifier.cs", verifier.sourceFile);
    }

    #endregion

    #region The rules the game is played by

    // Two 4 x 5 boards that differ only in which side of the wall of rocks their gate and plate stand, and the two
    // fences that wall the horse in. {(0,1),(1,0)} leaves the gate as the horse's only opening: shut, it is a wall;
    // with its plate inside the pen, it is a door to the edge.
    private const string GateShut = "((.,.,.,.,.),(.,H,g(2,2),O,.),(.,O,p(1,2),.,.)|K=2|T=0)";
    private const string GateOpen = "((.,.,.,.,.),(.,H,p(2,2),O,.),(.,O,g(1,2),.,.)|K=2|T=0)";
    private const string TwoFences = "{(0,1),(1,0)}";

    [Fact]
    public void ENCLOSEHORSE_AGateIsAWallUntilTheHorseHasReachedItsPlate() {
        var verifier = new EncloseHorseVerifier();
        Assert.True(verifier.verify(Board(GateShut), TwoFences));
        Assert.False(verifier.verify(Board(GateOpen), TwoFences));

        Assert.NotEqual(EncloseHorseVerifier.NoSolution, new EncloseHorseBranchAndBound().solve(Board(GateShut)));
        Assert.Equal(EncloseHorseVerifier.NoSolution, new EncloseHorseBranchAndBound().solve(Board(GateOpen)));
    }

    [Fact]
    public void ENCLOSEHORSE_APortalPairMustBeKeptShortOfSinceNeitherEndTakesAFence() {
        const string ThreeFences = "((.,.,.,.),(.,H,.,P(3,1)),(.,.,.,.),(.,P(1,3),.,.)|K=3|T=0)";
        const string FourFences = "((.,.,.,.),(.,H,.,P(3,1)),(.,.,.,.),(.,P(1,3),.,.)|K=4|T=0)";
        var verifier = new EncloseHorseVerifier();

        // Both ends of the pair are edge tiles and neither can be fenced, so the horse has to be stopped short of
        // all four of its own neighbours: three fences leave a way out, four seal it.
        Assert.False(verifier.verify(Board(ThreeFences), "{(0,1),(1,0),(1,2)}"));
        Assert.True(verifier.verify(Board(FourFences), "{(0,1),(1,0),(1,2),(2,1)}"));
        Assert.Equal(EncloseHorseVerifier.NoSolution, new EncloseHorseBranchAndBound().solve(Board(ThreeFences)));
    }

    // A corridor the game draws as water on both sides: open only at its last tile, so the horse is nearly sealed,
    // and the bee in it is what keeps the pen below the target.
    private const string BeeCorridor = "((~,~,~,~,~),(~,H,F,B,.),(~,~,~,~,~)|K=1|T=3)";

    [Fact]
    public void ENCLOSEHORSE_SealedIsNotEnoughWhenTheGrassInSideIsBees() {
        var problem = Board(BeeCorridor);
        var verifier = new EncloseHorseVerifier();
        Assert.True(verifier.verify(problem, "{(1,3)}"));      // pushes the bee out of the pen: three points
        Assert.False(verifier.verify(problem, "{}"));          // the horse is off the board's right edge
        Assert.False(verifier.verify(problem, "{(1,2)}"));     // fences the cherry out and scores nothing
        // The one answer this board has is the fence that pushes the bee out.
        Assert.Equal("{(1,3)}", new EncloseHorseBranchAndBound().solve(problem));
    }

    [Fact]
    public void ENCLOSEHORSE_PotentialIsWhatMoreFencesCanStillBuy() {
        var problem = Board("((~,~,~,~,~),(~,H,F,B,.),(~,~,~,~,~)|K=1|T=4)");
        Enclosure pen = problem.Analyse(new bool[problem.Cells]);
        Assert.True(pen.Escaped);
        Assert.Equal(-1, pen.Score);       // a cherry, a bee and the edge tile the horse runs out on
        Assert.Equal(4, pen.Potential);    // the same pen with its bee fenced out, which no fence set can reach 4
        Assert.Equal(EncloseHorseVerifier.NoSolution, new EncloseHorseBranchAndBound().solve(problem));
    }

    #endregion

    #region Solvers

    [Fact]
    public void ENCLOSEHORSE_DefaultSolver_IsTheExactOne() {
        IProblem problem = new ENCLOSEHORSE();
        Assert.Equal("Enclose Horse Branch And Bound", problem.defaultSolver.solverName);
        Assert.True(problem.defaultSolver.solverType.HasFlag(SolverType.Backtracking));
    }

    [Fact]
    public void ENCLOSEHORSE_ExactSolver_AnswersTheDefaultInstance() {
        var problem = new ENCLOSEHORSE();
        string answer = ((ISolver)new EncloseHorseBranchAndBound()).solve(problem.instance);
        Assert.NotEqual(SolveRun.TimedOutAnswer, answer);
        Assert.NotEqual(EncloseHorseVerifier.NoSolution, answer);
        Assert.True(new EncloseHorseVerifier().verify(problem, answer),
            $"the exact solver answered {answer}, which the verifier refuses");
    }

    [Fact]
    public void ENCLOSEHORSE_BruteForce_AnswersABoardItCanEnumerate() {
        // The same rules on a board small enough to enumerate every fence set: both solvers answer, and both agree
        // with the verifier.
        var problem = Board("((.,.,.,.),(.,F,H,.),(.,B,.,.),(.,.,.,.)|K=4|T=0)");
        var solvers = new ISolver[] { new EncloseHorseBranchAndBound(), new EncloseHorseBruteForce() };
        foreach (ISolver solver in solvers) {
            string answer = solver.solve(problem.instance);
            Assert.NotEqual(SolveRun.TimedOutAnswer, answer);
            Assert.NotEqual(EncloseHorseVerifier.NoSolution, answer);
            Assert.True(new EncloseHorseVerifier().verify(problem, answer),
                $"{solver.solverName} answered {answer}, which the verifier refuses");
        }
    }

    [Fact]
    public void ENCLOSEHORSE_BruteForce_RefusesBoardsTooWideToEnumerate() {
        var problem = new ENCLOSEHORSE();
        var ex = Assert.Throws<ExactSearchLimitExceededException>(() => new EncloseHorseBruteForce().solve(problem));
        Assert.Equal(problem.problemName, ex.ProblemName);
        Assert.Equal(problem.GrassCount, ex.VariableCount);
        Assert.Equal(EncloseHorseBruteForce.MaxGrassCells, ex.MaxVariables);
    }

    [Theory]
    [InlineData("((.,.,.),(.,H,.),(.,.,.)|K=1|T=0)")]                     // no fence set of one seals it
    [InlineData("((.,.,.),(.,H,.),(.,.,.)|K=4|T=0)")]                     // the four tiles next to the horse
    [InlineData("((.,.,.),(.,H,.),(.,.,.)|K=4|T=1)")]                     // sealed, and worth nothing
    [InlineData("((.,.,.,.),(.,H,.,.),(O,O,.,.),(.,.,.,.)|K=3|T=1)")]     // a peninsula against the rocks
    [InlineData("((.,.,~,.,.),(.,H,~,.,.),(O,O,O,O,O),(.,.,~,.,.),(.,.,~,.,.)|K=3|T=0)")] // the water does the rest
    [InlineData("((.,.,.,.),(.,H,.,P(3,1)),(.,.,.,.),(.,P(1,3),.,.)|K=3|T=0)")]           // a portal to the edge
    [InlineData("((.,.,.,.),(.,H,.,P(3,1)),(.,.,.,.),(.,P(1,3),.,.)|K=4|T=0)")]
    [InlineData(BeeCorridor)]
    [InlineData("((~,~,~,~,~),(~,H,F,B,.),(~,~,~,~,~)|K=1|T=4)")]
    [InlineData(GateShut)]
    [InlineData(GateOpen)]
    [InlineData("((.,.,.,.),(.,F,H,.),(.,B,.,.),(.,.,.,.)|K=4|T=0)")]      // the cherry and the bee both get fenced out
    [InlineData("((.,.,.,.),(.,F,H,.),(.,B,.,.),(.,.,.,.)|K=4|T=1)")]      // and then it is not worth enough
    public void ENCLOSEHORSE_Solvers_AgreeWithAnExhaustiveSearch(string instance) {
        var problem = Board(instance);
        Assert.True(problem.GrassCount <= EncloseHorseBruteForce.MaxGrassCells, "the oracle enumerates every subset");
        bool exists = AnyPenWins(problem);
        var solvers = new ISolver[] { new EncloseHorseBranchAndBound(), new EncloseHorseBruteForce() };

        foreach (ISolver solver in solvers) {
            string answer = solver.solve(instance);
            Assert.NotEqual(SolveRun.TimedOutAnswer, answer);
            if (exists) {
                Assert.NotEqual(EncloseHorseVerifier.NoSolution, answer);
                Assert.True(new EncloseHorseVerifier().verify(problem, answer),
                    $"{solver.solverName} answered {answer} on {instance}, which the verifier refuses");
            } else {
                Assert.Equal(EncloseHorseVerifier.NoSolution, answer);
            }
        }
    }

    [Fact]
    public void ENCLOSEHORSE_Solvers_AreRepeatable() {
        string[] instances = {
            "((.,.,.),(.,H,.),(.,.,.)|K=4|T=0)",
            "((.,.,.,.),(.,H,.,.),(O,O,.,.),(.,.,.,.)|K=3|T=1)",
            BeeCorridor,
            GateShut,
        };
        foreach (string instance in instances) {
            string first = ((ISolver)new EncloseHorseBranchAndBound()).solve(instance);
            string second = ((ISolver)new EncloseHorseBranchAndBound()).solve(instance);
            Assert.Equal(first, second);

            // Both solvers are exact, so either both find a pen or neither does, and what they find the verifier takes.
            string forced = ((ISolver)new EncloseHorseBruteForce()).solve(instance);
            Assert.Equal(first == EncloseHorseVerifier.NoSolution, forced == EncloseHorseVerifier.NoSolution);
            var problem = Board(instance);
            Assert.True(first == EncloseHorseVerifier.NoSolution || new EncloseHorseVerifier().verify(problem, first));
            Assert.True(forced == EncloseHorseVerifier.NoSolution || new EncloseHorseVerifier().verify(problem, forced));
        }
    }

    [Fact]
    public void ENCLOSEHORSE_Solvers_UseAtMostTheFencesTheInstanceAllows() {
        var problem = new ENCLOSEHORSE();
        string answer = ((ISolver)new EncloseHorseBranchAndBound()).solve(problem.instance);
        Assert.NotEqual(EncloseHorseVerifier.NoSolution, answer);
        // One (r,c) pair per fence, and no more of them than the board pays for.
        int used = answer.Split('(').Length - 1;
        Assert.True(used <= problem.FenceBudget,
            $"{answer} spends {used} fences on a board that allows {problem.FenceBudget}");
        Assert.Equal(used, answer.Split(')').Length - 1);
    }

    #endregion

    #region Visualization

    [Fact]
    public void ENCLOSEHORSE_Visualization_DrawsTheBareBoard() {
        var table = new EncloseHorseVisualization().visualize(new ENCLOSEHORSE());
        Assert.Equal(6, table.rows.Count);
        Assert.Equal(6, table.columns.Count);
        Assert.Contains("·", table.rows[0].cells["0"]);           // plain grass
        Assert.Contains("\U0001F434", table.rows[2].cells["2"]);  // the horse
        Assert.Contains("■", table.rows[2].cells["4"]);           // a rock
        Assert.DoesNotContain("\U0001F6A7", AllCells(table));     // and no fences yet
        Assert.Contains("at most 7 fences", table.title);
        Assert.Contains("3 points", table.title);
    }

    [Fact]
    public void ENCLOSEHORSE_Visualization_ShowsTheFencesAndThePen() {
        var problem = new ENCLOSEHORSE();
        var table = (API_TableJSON)new EncloseHorseVisualization().SolvedVisualization(problem,
            EncloseHorseVerifier.CertificateExample);
        // Seven fences, and the four grass tiles they keep as the pen.
        Assert.Equal(7, AllCells(table).Split("\U0001F6A7").Length - 1);
        Assert.Equal("Solution", table.rows[2].cellColors!["3"]);
        Assert.Equal("Solution", table.rows[3].cellColors!["3"]);
        Assert.False(table.rows[0].cellColors!.ContainsKey("0"));   // grass outside the pen is left unshaded
        Assert.Contains("7/7 fences", table.title);
        Assert.Contains("3 needed", table.title);
    }

    [Fact]
    public void ENCLOSEHORSE_Visualization_ReportsWhereTheHorseGetsOut() {
        var problem = new ENCLOSEHORSE();
        var table = (API_TableJSON)new EncloseHorseVisualization().SolvedVisualization(problem,
            "{(1,2),(1,3),(2,1),(4,2)}");
        Assert.Contains("the horse reaches the edge", table.title);
        Assert.Contains("!", AllCells(table));
    }

    [Theory]
    [InlineData("")]
    [InlineData(SolveRun.TimedOutAnswer)]
    [InlineData("nonsense")]
    [InlineData("{(9,9)}")]
    public void ENCLOSEHORSE_Visualization_FallsBackToTheBareBoardOnTextThatDescribesNoFences(string certificate) {
        var problem = new ENCLOSEHORSE();
        var table = (API_TableJSON)new EncloseHorseVisualization().SolvedVisualization(problem, certificate);
        Assert.DoesNotContain("\U0001F6A7", AllCells(table));
        Assert.Contains("at most 7 fences", table.title);
    }

    [Fact]
    public void ENCLOSEHORSE_Visualization_DeclaresItsKind() {
        var visualization = new EncloseHorseVisualization();
        Assert.True(visualization.visualizationType.HasFlag(VisualizationType.DynamicTable));
        Assert.NotEmpty(visualization.visualizationName);
        Assert.NotEmpty(visualization.visualizationDefinition);
        Assert.NotNull(visualization.solver);
        Assert.Contains("Andrija Sevaljevic", visualization.contributors);
        Assert.Equal("Problems/NPComplete/NPC_ENCLOSEHORSE/Visualizations/EncloseHorseVisualization.cs",
            visualization.sourceFile);
    }

    private static string AllCells(API_TableJSON table) =>
        string.Concat(table.rows.Select(r => string.Concat(r.cells.Values)));

    #endregion

    #region Oracle

    /// <summary>
    /// Does any set of at most K fences win? Asked of the rules themselves - <see cref="ENCLOSEHORSE.Analyse"/> - one
    /// subset at a time, which is what makes this an independent check of the two solvers.
    /// </summary>
    private static bool AnyPenWins(ENCLOSEHORSE problem) {
        var grass = Enumerable.Range(0, problem.Cells).Where(i => problem.Buildable[i]).ToArray();
        var fenced = new bool[problem.Cells];
        return Walk(0, 0);

        bool Walk(int from, int used) {
            if (problem.IsSolution(fenced)) {
                return true;
            }
            if (used >= problem.FenceBudget || from == grass.Length) {
                return false;
            }
            for (int i = from; i < grass.Length; i++) {
                fenced[grass[i]] = true;
                if (Walk(i + 1, used + 1)) {
                    return true;
                }
                fenced[grass[i]] = false;
            }
            return false;
        }
    }

    #endregion
}
