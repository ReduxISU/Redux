using System.Diagnostics;
using System.Globalization;
using API.Interfaces;
using API.Problems.NPComplete.NPC_CONSTRAINTSATISFACTION.Solvers;
using API.Problems.NPComplete.NPC_CONSTRAINTSATISFACTION.Verifiers;
using API.Problems.NPComplete.NPC_CONSTRAINTSATISFACTION;
using Xunit;

namespace redux_tests;
#pragma warning disable CS1591

public class CONSTRAINTSATISFACTION_Tests {
    [Fact]
    public void DefaultInstance_ParsesAndWiresExistingComponents() {
        var problem = new CONSTRAINTSATISFACTION();
        Assert.Equal(problem.defaultInstance, problem.instance);
        Assert.Equal(new[] { "x", "z", "y" }, problem.X.ToList().Select(v => v.ToString()));
        Assert.Equal(3, problem.D.Count());
        Assert.Equal(new[] { "0.5", "1.5" }, problem.D[0].ToList().Select(v => v.ToString()));
        Assert.Equal(new[] { "1.5", "2", "2.5" }, problem.D[1].ToList().Select(v => v.ToString()));
        Assert.Equal(new[] { "1.5", "2" }, problem.D[2].ToList().Select(v => v.ToString()));
        Assert.Equal(2, problem.C.Count());
        Assert.Contains("x+y>=3", problem.C[0].ToString());
        Assert.Contains("y!=z", problem.C[1].ToString());
        Assert.Equal(ComplexityClass.NPComplete, problem.complexityClass);
        Assert.Equal(ProblemType.MathematicalProgramming, problem.problemType);
        Assert.Equal(ProblemVariant.Decision, problem.problemVariant);
        Assert.NotNull(problem.defaultSolver);
        Assert.NotNull(problem.defaultVerifier);
        Assert.NotNull(problem.defaultVisualization);
    }

    [Theory]
    [InlineData("((a,b,c),({-1,0},{1,2,3},{42}),{\"a<b\",\"b<c\"})", 3, 2)]
    [InlineData(" ( (x) , ( {-2,0,3} ) , {} ) ", 1, 0)]
    [InlineData("((),(),{})", 0, 0)]
    [InlineData("((x),({1}),{\"f(x,1)=1\"})", 1, 1)]
    public void CustomInstance_PreservesVariablesDomainsAndConstraints(string instance, int variables, int constraints) {
        var problem = new CONSTRAINTSATISFACTION(instance);
        Assert.Equal(instance, problem.instance);
        Assert.Equal(variables, problem.X.Count());
        Assert.Equal(variables, problem.D.Count());
        Assert.Equal(constraints, problem.C.Count());
    }

    [Fact]
    public void Parsing_PreservesDomainPositionsAndQuotedConstraintText() {
        var problem = new CONSTRAINTSATISFACTION("((y,x),({-2,3},{1}),{\"f(y, x)=1\"})");
        Assert.Equal(new[] { "y", "x" }, problem.X);
        Assert.Equal(new decimal[] { -2, 3 }, problem.D[0]);
        Assert.Equal(new decimal[] { 1 }, problem.D[1]);
        Assert.Equal("f(y, x)=1", Assert.Single(problem.C));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("garbage")]
    [InlineData("((x),({1}))")]
    [InlineData("((x),({1}),{},extra)")]
    [InlineData("((x,x),({1},{2}),{})")]
    [InlineData("((1x),({1}),{})")]
    [InlineData("((x,y),({1}),{})")]
    [InlineData("((x),({}),{})")]
    [InlineData("((x),({a}),{})")]
    [InlineData("((x),({79228162514264337593543950336}),{})")]
    [InlineData("((x),({1,01}),{})")]
    [InlineData("((x),({1,}),{})")]
    [InlineData("((x),({1}),{x=1})")]
    [InlineData("((x),({1}),{\"\"})")]
    [InlineData("((x),({1}),{\"x=1})")]
    [InlineData("((x),({1]),{})")]
    [InlineData("((x),({1}),{}) trailing")]
    public void MalformedInstance_ThrowsProblemParseException(string? instance) {
        var error = Assert.Throws<ProblemParseException>(() => new CONSTRAINTSATISFACTION(instance!));
        Assert.Equal("General Finite-Domain Constraint Satisfaction Problem", error.ProblemName);
        Assert.Equal(instance, error.Received);
    }
}

public class CONSTRAINTSATISFACTION_Expression_Tests {
    private static ISolver<CONSTRAINTSATISFACTION>[] Solvers() => [
        new ConstraintSatisfactionBruteForce(), new ConstraintSatisfactionBacktracking(),
        new ConstraintSatisfactionIntelligent(), new ConstraintSatisfactionIntelligent { ForwardChecking = false }
    ];
    private static CONSTRAINTSATISFACTION Problem(string expression) =>
        new($"((x,y,z),({{2}},{{5}},{{3}}),{{\"{expression}\"}})");

    [Theory]
    [InlineData("x*y=10", true)]
    [InlineData("y/x>=2", true)]
    [InlineData("x+y*2<=15", true)]
    [InlineData("(x+y)*z!=20", true)]
    [InlineData("x/2=1", true)]
    [InlineData("x=2.0", true)]
    [InlineData("x+y*z=17", true)]
    [InlineData("(x+y)*z=21", true)]
    [InlineData("y-x-z=0", true)]
    [InlineData("12/x/z=2", true)]
    [InlineData("y/(x*z)=1", false)]
    [InlineData("-x*-y=10", true)]
    [InlineData("--x++y=7", true)]
    [InlineData("-(x+y)*z=-21", true)]
    [InlineData("x*-(y+z)=-16", true)]
    [InlineData(".1+.2=.3", true)]
    [InlineData("9007199254740993+2=9007199254740995", true)]
    [InlineData("x in {1,2,3}", true)]
    [InlineData("x IN {1,y-x,z}", false)]
    [InlineData("x not in {1,3}", true)]
    [InlineData("x NoT IN {2}", false)]
    [InlineData("x in {}", false)]
    [InlineData("x not in {}", true)]
    [InlineData("x+y in {x*y,7,z}", true)]
    [InlineData("x/10 in [.2,.5]", true)]
    [InlineData("x/10 in (.2,.5)", false)]
    [InlineData("x/10 in [.2,.5)", true)]
    [InlineData("x/10 in (.2,.5]", false)]
    [InlineData("x/10 not in [.2,.5]", false)]
    [InlineData("x/10 not in (.2,.5)", true)]
    [InlineData("x/10 not in [.2,.5)", false)]
    [InlineData("x/10 not in (.2,.5]", true)]
    [InlineData("x in [2,5]", true)]
    [InlineData("x in (2,5)", false)]
    [InlineData("x in [2,5)", true)]
    [InlineData("x in (2,5]", false)]
    [InlineData("y in [2,5]", true)]
    [InlineData("y in (2,5)", false)]
    [InlineData("y in [2,5)", false)]
    [InlineData("y in (2,5]", true)]
    [InlineData("x not in [2,5]", false)]
    [InlineData("x not in (2,5)", true)]
    [InlineData("x not in [2,5)", false)]
    [InlineData("x not in (2,5]", true)]
    [InlineData("x in [2,2]", true)]
    [InlineData("x in [2,2)", false)]
    [InlineData("x in (1.9,2.1)", true)]
    [InlineData("x in [y-z,y/z+1)", true)]
    public void Expressions_AgreeAcrossAllSolversAndVerifier(string expression, bool expected) {
        var problem = Problem(expression);
        Assert.Equal(expected, new ConstraintSatisfactionVerifier().verify(problem, "(x:2,y:5,z:3)"));
        foreach (var solver in Solvers()) {
            string answer = solver.solve(problem);
            Assert.Equal(expected, answer != "{}");
            if (expected) Assert.True(new ConstraintSatisfactionVerifier().verify(problem, answer));
        }
    }

    [Theory]
    [InlineData("x in [1,2,3]")]
    [InlineData("x in [1,2")]
    [InlineData("x in {1,}")]
    [InlineData("x not {1}")]
    [InlineData("x in [1,zUnknown]")]
    [InlineData("x in {missing}")]
    [InlineData("x**y=1")]
    [InlineData("x//y=1")]
    [InlineData("x=1..2")]
    [InlineData("x=2.")]
    [InlineData("x=NaN")]
    [InlineData("x=1e2")]
    [InlineData("x in {1} garbage")]
    [InlineData("x in [1,2] != 0")]
    [InlineData("x=0.12345678901234567890123456789")]
    public void InvalidExpressions_ThrowEvenAfterFalseConstraint(string expression) {
        var problem = new CONSTRAINTSATISFACTION($"((x,y),({{1}},{{2}}),{{\"1=2\",\"{expression}\"}})");
        foreach (var solver in Solvers()) Assert.Throws<ProblemParseException>(() => solver.solve(problem));
        Assert.Throws<ProblemParseException>(() => new ConstraintSatisfactionVerifier().verify(problem, "(x:1,y:2)"));
    }

    [Theory]
    [InlineData("x/(y-y)=1")]
    [InlineData("x in {2,1/0}")]
    [InlineData("x not in {1/0}")]
    [InlineData("x in [0,1/0]")]
    [InlineData("x in [5,2]")]
    [InlineData("x not in (5,2)")]
    public void UndefinedConstraint_IsNotSatisfied(string expression) {
        foreach (var solver in Solvers()) Assert.Equal("{}", solver.solve(Problem(expression)));
        Assert.False(new ConstraintSatisfactionVerifier().verify(Problem(expression), "(x:2,y:5,z:3)"));
    }

    // Undefined for some values only: every solver skips those values and gives the same answer.
    [Theory]
    [InlineData("((x),({1,0}),{\"1/x>0\"})", "(x:1)")]
    [InlineData("((x),({0,1}),{\"1/x>0\"})", "(x:1)")]
    [InlineData("((x,y),({0,1},{0,1}),{\"x>0\",\"y/x>1\"})", "{}")]
    [InlineData("((x,y),({0,1},{0,1,2}),{\"x>0\",\"y/x>1\"})", "(x:1, y:2)")]
    [InlineData("((x,y),({2},{1,2}),{\"x in [2,y]\"})", "(x:2, y:2)")]
    public void PartlyUndefinedConstraint_SolversAgree(string instance, string expected) {
        foreach (var solver in Solvers()) Assert.Equal(expected, solver.solve(new CONSTRAINTSATISFACTION(instance)));
    }

    [Fact]
    public void CertificateExample_SolvesTheDefaultInstance() {
        var problem = new CONSTRAINTSATISFACTION();
        string example = problem.certificateFormat[(problem.certificateFormat.IndexOf("Example: ", StringComparison.Ordinal) + "Example: ".Length)..];
        Assert.True(new ConstraintSatisfactionVerifier().verify(problem, example));
    }

    [Fact]
    public void Overflow_PropagatesWithoutReturningFalse() {
        var problem = new CONSTRAINTSATISFACTION("((x),({79228162514264337593543950335}),{\"x+1>x\"})");
        Assert.Throws<OverflowException>(() => new ConstraintSatisfactionVerifier().verify(problem, "(x:79228162514264337593543950335)"));
        foreach (var solver in Solvers()) Assert.Throws<OverflowException>(() => solver.solve(problem));
    }

    [Fact]
    public void PartialAssignments_DeferWholeConstraintUntilAllDependenciesExist() {
        var model = new ConstraintSatisfactionModel(Problem("x/y=z"));
        Assert.True(model.Consistent([2m, null, 3m]));
        Assert.True(model.Consistent([null, 0m, 3m]));
        Assert.False(model.Consistent([2m, 0m, 3m]));
        Assert.False(model.Consistent([2m, 5m, 3m]));
        var membership = new ConstraintSatisfactionModel(Problem("x in {2,y}"));
        Assert.True(membership.Consistent([1m, null, null]));
        Assert.False(membership.Consistent([1m, 5m, null]));
    }

    [Theory]
    [InlineData("(x:1,y:2,)")]
    [InlineData("(,x:1,y:2)")]
    [InlineData("(x:1,,y:2)")]
    [InlineData("(x:1 y:2)")]
    [InlineData("(x:,y:2)")]
    [InlineData("(x:NaN,y:2)")]
    [InlineData("(x:Infinity,y:2)")]
    [InlineData("(x:1:2,y:2)")]
    [InlineData("(1x:1,y:2)")]
    [InlineData("(x:1,y:2))")]
    [InlineData("((x:1,y:2)")]
    [InlineData("(x:1,y:2)garbage")]
    [InlineData("(x:1e0,y:2)")]
    [InlineData("(x:1.,y:2)")]
    [InlineData("(x:0.12345678901234567890123456789,y:2)")]
    [InlineData("{}")]
    public void CertificateSyntax_IsStrict(string certificate) {
        Assert.Throws<CertificateParseException>(() => new ConstraintSatisfactionVerifier().verify(new CONSTRAINTSATISFACTION(), certificate));
    }

    [Theory]
    [InlineData("((x,y),({.1,.2},{.2,.3}),{\"x+y=.5\",\"x*y=.06\"})")]
    [InlineData("((x),({2147483648,9007199254740993}),{\"x=9007199254740993\"})")]
    [InlineData("((x),({0.0000000000000000000000000001}),{\"x>0\"})")]
    [InlineData("((x,y,z),({1,2},{2,5},{3,4}),{\"x*y=10\",\"(x+y)*z!=20\",\"y/x>=2\"})")]
    [InlineData("((x,y,z),({1,2},{1,2},{1,2}),{\"x in {y}\",\"y not in {z}\"})")]
    public void DecimalAndNonlinearSolutions_RoundTrip(string instance) {
        var problem = new CONSTRAINTSATISFACTION(instance);
        foreach (var solver in Solvers()) Assert.True(new ConstraintSatisfactionVerifier().verify(problem, solver.solve(problem)));
    }

    [Theory]
    [InlineData("1,1.0")]
    [InlineData(".1,0.10")]
    [InlineData("0.12345678901234567890123456789")]
    [InlineData("79228162514264337593543950336")]
    [InlineData("1e2")]
    [InlineData("NaN")]
    public void InvalidDomains_AreRejected(string domain) =>
        Assert.Throws<ProblemParseException>(() => new CONSTRAINTSATISFACTION($"((x),({{{domain}}}),{{}})"));

    [Fact]
    public void DecimalCertificates_UseInvariantCultureAndNumericDomainEquality() {
        var previous = CultureInfo.CurrentCulture;
        try {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            var problem = new CONSTRAINTSATISFACTION("((x,y),({.1},{2}),{\"x+y=2.1\"})");
            Assert.True(new ConstraintSatisfactionVerifier().verify(problem, "( y:+2.00, x:0.10 )"));
            foreach (var solver in Solvers()) Assert.True(new ConstraintSatisfactionVerifier().verify(problem, solver.solve(problem)));
        } finally { CultureInfo.CurrentCulture = previous; }
    }

    [Fact]
    public void LargeDomains_AreSupported() {
        string domain = string.Join(",", Enumerable.Range(0, 10000));
        var problem = new CONSTRAINTSATISFACTION($"((x),({{{domain}}}),{{\"x=9999\"}})");
        foreach (var solver in Solvers()) Assert.True(new ConstraintSatisfactionVerifier().verify(problem, solver.solve(problem)));
    }

    [Fact]
    public void DeepExpressions_UseNoRecursiveParserOrEvaluator() {
        string expression = new string('(', 10000) + "x" + new string(')', 10000) + "=2";
        foreach (var solver in Solvers()) Assert.True(new ConstraintSatisfactionVerifier().verify(Problem(expression), solver.solve(Problem(expression))));
    }

    [Fact]
    public void TimeChecks_InterruptParsingAndEvaluation() {
        int checks = 0;
        Assert.Throws<OperationCanceledException>(() => new ConstraintSatisfactionModel(Problem(string.Join("+", Enumerable.Repeat("x", 1000)) + "=2"),
            () => { if (++checks == 50) throw new OperationCanceledException(); }));
        var model = new ConstraintSatisfactionModel(Problem(string.Join("+", Enumerable.Repeat("x", 1000)) + "=2"));
        checks = 0;
        Assert.Throws<OperationCanceledException>(() => model.Consistent([2m, 5m, 3m],
            () => { if (++checks == 50) throw new OperationCanceledException(); }));
    }

    [Fact]
    public void NonlinearSearch_AgreesWithIndependentDecimalOracle() {
        foreach (int target in Enumerable.Range(-4, 9)) {
            var problem = new CONSTRAINTSATISFACTION($"((x,y),({{-1,0,.5,1}},{{-1,.5,1}}),{{\"x*y={target}/2\",\"x not in (y,y+1)\"}})");
            bool exists = false;
            foreach (decimal x in new decimal[] { -1, 0, .5m, 1 }) foreach (decimal y in new decimal[] { -1, .5m, 1 }) {
                bool expected = x * y == target / 2m && !(x > y && x < y + 1);
                string certificate = "(x:" + x.ToString(CultureInfo.InvariantCulture) + ",y:" + y.ToString(CultureInfo.InvariantCulture) + ")";
                Assert.Equal(expected, new ConstraintSatisfactionVerifier().verify(problem, certificate));
                exists |= expected;
            }
            foreach (var solver in Solvers()) {
                string answer = solver.solve(problem);
                Assert.Equal(exists, answer != "{}");
                if (exists) Assert.True(new ConstraintSatisfactionVerifier().verify(problem, answer));
            }
        }
    }
}

public class CONSTRAINTSATISFACTION_Architecture_Tests {
    [Fact]
    public void Mrv_AndInputOrderRemainDistinctWithoutForwardChecking() {
        var problem = new CONSTRAINTSATISFACTION("((x,y),({1,2,3},{1,2}),{\"x+y=3\"})");
        string ordered = new ConstraintSatisfactionBacktracking().solve(problem);
        string mrv = new ConstraintSatisfactionIntelligent { ForwardChecking = false }.solve(problem);
        Assert.Equal("(x:1, y:2)", ordered);
        Assert.Equal("(x:2, y:1)", mrv);
        Assert.True(new ConstraintSatisfactionVerifier().verify(problem, ordered));
        Assert.True(new ConstraintSatisfactionVerifier().verify(problem, mrv));
    }

    [Fact]
    public void DecimalRounding_IsSharedAndExplicit() {
        var problem = new CONSTRAINTSATISFACTION("((x),({1}),{\"x/3=0.3333333333333333333333333333\",\"0.0000000000000000000000000001/2=0\"})");
        Assert.True(new ConstraintSatisfactionVerifier().verify(problem, "(x:1)"));
        Assert.True(new ConstraintSatisfactionVerifier().verify(problem, new ConstraintSatisfactionIntelligent().solve(problem)));
    }

    [Fact]
    public void DeepSearch_UsesExplicitFrames() {
        string[] names = Enumerable.Range(0, 2000).Select(i => $"x{i}").ToArray();
        var problem = new CONSTRAINTSATISFACTION($"(({string.Join(",", names)}),({string.Join(",", names.Select(_ => "{1}"))}),{{}})");
        var verifier = new ConstraintSatisfactionVerifier();
        Assert.True(verifier.verify(problem, new ConstraintSatisfactionBacktracking().solve(problem)));
        Assert.True(verifier.verify(problem, new ConstraintSatisfactionIntelligent().solve(problem)));
    }

    [Fact]
    public void NumericLiteralSizeLimit_IsValidatedInAllInputs() {
        string oversized = new string('0', 1024) + "1";
        Assert.Throws<ProblemParseException>(() => new CONSTRAINTSATISFACTION($"((x),({{{oversized}}}),{{}})"));
        var problem = new CONSTRAINTSATISFACTION($"((x),({{1}}),{{\"x={oversized}\"}})");
        Assert.Throws<ProblemParseException>(() => new ConstraintSatisfactionIntelligent().solve(problem));
        Assert.Throws<CertificateParseException>(() => new ConstraintSatisfactionVerifier().verify(new CONSTRAINTSATISFACTION(), $"(x:{oversized},y:2)"));
    }

    [Fact]
    public void SuccessfulEmptyCertificate_IsDistinctFromExhaustion() {
        var satisfiable = new CONSTRAINTSATISFACTION("((),(),{})");
        var unsatisfiable = new CONSTRAINTSATISFACTION("((),(),{\"1=2\"})");
        Assert.Equal("()", new ConstraintSatisfactionIntelligent().solve(satisfiable));
        Assert.Equal("{}", new ConstraintSatisfactionIntelligent().solve(unsatisfiable));
        Assert.True(new ConstraintSatisfactionVerifier().verify(satisfiable, "()"));
        Assert.False(new ConstraintSatisfactionVerifier().verify(unsatisfiable, "()"));
        Assert.Throws<CertificateParseException>(() => new ConstraintSatisfactionVerifier().verify(satisfiable, "{}"));
    }
}

public class CONSTRAINTSATISFACTION_SolverVerifier_Tests {
    private static ISolver<CONSTRAINTSATISFACTION>[] Solvers() => [
        new ConstraintSatisfactionBruteForce(), new ConstraintSatisfactionBacktracking(),
        new ConstraintSatisfactionIntelligent(), new ConstraintSatisfactionIntelligent { ForwardChecking = false }
    ];

    [Theory]
    [InlineData("((x,y),({1,2},{1,2}),{\"x!=y\"})", "(x:1,y:2)")]
    [InlineData("((x,y),({1,2},{1,2}),{\"x!=y\"})", " ( y:+2 , x:1 ) ")]
    [InlineData("((_a,A),({-2},{3}),{\"_a+A=1\"})", "(_a:-2,A:3)")]
    [InlineData("((),(),{})", "()")]
    [InlineData("((),(),{\"1<2\"})", "()")]
    [InlineData("((x),({-2147483648}),{\"-x=2147483648\"})", "(x:-2147483648)")]
    [InlineData("((x),({2147483647}),{\"x+x=4294967294\"})", "(x:2147483647)")]
    public void Verifier_AcceptsValidCertificates(string instance, string certificate) {
        var verifier = new ConstraintSatisfactionVerifier();
        Assert.True(verifier.verify(new CONSTRAINTSATISFACTION(instance), certificate));
        Assert.Equal(certificate, verifier.certificate);
    }

    [Theory]
    [InlineData("()")]
    [InlineData("(x:1)")]
    [InlineData("(x:1,y:3)")]
    [InlineData("(x:1,z:2)")]
    [InlineData("(X:1,y:2)")]
    [InlineData("(x:1,x:2,y:2)")]
    [InlineData("(x:1,y:2,z:2)")]
    public void Verifier_ThrowsOnInvalidAssignments(string certificate) {
        Assert.Throws<CertificateParseException>(() => new ConstraintSatisfactionVerifier().verify(new CONSTRAINTSATISFACTION(), certificate));
    }

    [Fact]
    public void Verifier_ReturnsFalseForValidUnsatisfiedAssignment() {
        Assert.False(new ConstraintSatisfactionVerifier().verify(new CONSTRAINTSATISFACTION(), "(x:0.5,z:1.5,y:1.5)"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("(x,1)")]
    [InlineData("{x=1}")]
    [InlineData("(x:1.0)")]
    [InlineData("(x:2147483648)")]
    [InlineData("{(x,1),}")]
    [InlineData("{,(x,1)}")]
    [InlineData("{(x,1)(y,2)}")]
    [InlineData("{(x,1),,(y,2)}")]
    [InlineData("(x:1) junk")]
    [InlineData("(x:1,y:no)")]
    public void Verifier_ThrowsOnMalformedCertificates(string? certificate) {
        Assert.Throws<CertificateParseException>(() => new ConstraintSatisfactionVerifier().verify(new CONSTRAINTSATISFACTION(), certificate!));
    }

    [Theory]
    [InlineData("x=y", false)]
    [InlineData("x==y", false)]
    [InlineData("x!=y", true)]
    [InlineData("x<y", true)]
    [InlineData("x<=y", true)]
    [InlineData("x>y", false)]
    [InlineData("x>=y", false)]
    [InlineData("-(x-(y+1))=2", true)]
    [InlineData("x--y=3", true)]
    [InlineData("x-(-(-y))=-1", true)]
    [InlineData("+(x)+(-y)=-1", true)]
    [InlineData("x-x=0", true)]
    [InlineData("x-x!=0", false)]
    [InlineData("1=2", false)]
    public void Verifier_EvaluatesExpressions(string constraint, bool expected) {
        var problem = new CONSTRAINTSATISFACTION($"((x,y),({{1}},{{2}}),{{\"{constraint}\"}})");
        Assert.Equal(expected, new ConstraintSatisfactionVerifier().verify(problem, "(x:1,y:2)"));
        foreach (var solver in Solvers()) Assert.Equal(expected, solver.solve(problem) != "{}");
    }

    [Theory]
    [InlineData("x%2=1")]
    [InlineData("x^2=1")]
    [InlineData("allDifferent(x,y)")]
    [InlineData("x<y && x>0")]
    [InlineData("0<x<3")]
    [InlineData("(x=y)")]
    [InlineData("z=1")]
    [InlineData("x===y")]
    [InlineData("x+")]
    [InlineData("x=()")]
    [InlineData("x=(1")]
    [InlineData("x=1)")]
    [InlineData("x=1 2")]
    [InlineData("x=1(2)")]
    public void UnsupportedConstraints_ThrowBeforeSearchOrVerification(string constraint) {
        var problem = new CONSTRAINTSATISFACTION($"((x,y),({{1}},{{2}}),{{\"1=2\",\"{constraint}\"}})");
        Assert.Throws<ProblemParseException>(() => new ConstraintSatisfactionVerifier().verify(problem, "(x:1,y:2)"));
        foreach (var solver in Solvers()) Assert.Throws<ProblemParseException>(() => solver.solve(problem));
    }

    [Theory]
    [InlineData("((x,y),({1,2},{1,2}),{\"x!=y\"})")]
    [InlineData("((x,y,z),({0,1},{0,1},{0,1}),{\"x+y+z=3\"})")]
    [InlineData("((x),({-1,0,1}),{\"x=1\"})")]
    [InlineData("((x,y,z),({1,2},{1,2},{1,2}),{\"x!=y\",\"y!=z\",\"x=z\"})")]
    // The first branch wipes out y's domain; a later branch must restore it.
    [InlineData("((x,y,z),({1,2},{1,2},{1,2}),{\"x+y+z=5\",\"x!=y\",\"y=z\"})")]
    [InlineData("((x,y),({1,2,3},{2}),{})")]
    [InlineData("((),(),{})")]
    [InlineData("((),(),{\"2>=1\"})")]
    public void EverySolver_FindsValidAssignment(string instance) {
        var problem = new CONSTRAINTSATISFACTION(instance);
        foreach (var solver in Solvers())
            Assert.True(new ConstraintSatisfactionVerifier().verify(problem, solver.solve(problem)), solver.GetType().Name);
    }

    [Theory]
    [InlineData("((x),({1}),{\"x!=1\"})")]
    [InlineData("((x,y,z),({1,2},{1,2},{1,2}),{\"x!=y\",\"y!=z\",\"x!=z\"})")]
    [InlineData("((x,y,z),({0,1},{0,1},{0,1}),{\"x+y+z=4\"})")]
    [InlineData("((x),({1,2}),{\"1>2\"})")]
    [InlineData("((),(),{\"1=2\"})")]
    public void EverySolver_ExhaustsUnsatisfiableInstances(string instance) {
        var problem = new CONSTRAINTSATISFACTION(instance);
        foreach (var solver in Solvers()) Assert.Equal("{}", solver.solve(problem));
        if (problem.X.Count == 0) Assert.False(new ConstraintSatisfactionVerifier().verify(problem, "()"));
        else Assert.Throws<CertificateParseException>(() => new ConstraintSatisfactionVerifier().verify(problem, "()"));
    }

    [Fact]
    public void Solvers_AgreeWithIndependentOracleForSmallIntegerProblems() {
        for (int target = -4; target <= 4; target++) {
            for (int limit = -2; limit <= 2; limit++) {
                var problem = new CONSTRAINTSATISFACTION($"((x,y,z),({{-1,0,1}},{{-1,0,1}},{{-1,0,1}}),{{\"x+y-z={target}\",\"x!=y\",\"y+z<={limit}\"}})");
                bool exists = false;
                for (int x = -1; x <= 1; x++)
                    for (int y = -1; y <= 1; y++)
                        for (int z = -1; z <= 1; z++) {
                            bool valid = x + y - z == target && x != y && y + z <= limit;
                            string certificate = $"(x:{x},y:{y},z:{z})";
                            Assert.Equal(valid, new ConstraintSatisfactionVerifier().verify(problem, certificate));
                            exists |= valid;
                        }
                foreach (var solver in Solvers()) {
                    string answer = solver.solve(problem);
                    Assert.Equal(exists, answer != "{}");
                    if (exists) Assert.True(new ConstraintSatisfactionVerifier().verify(problem, answer));
                }
            }
        }
    }

    [Fact]
    public void Solvers_RespectExpiredFlagsAndCanBeReused() {
        foreach (var solver in Solvers()) {
            solver.timerHasExpired = true;
            Assert.Equal(SolveRun.TimedOutAnswer, solver.solve(new CONSTRAINTSATISFACTION()));
            ((ISolver)solver).ResetTimer();
            Assert.Equal("{}", solver.solve(new CONSTRAINTSATISFACTION("((x),({1}),{\"x=2\"})")));
            Assert.True(new ConstraintSatisfactionVerifier().verify(new CONSTRAINTSATISFACTION(), solver.solve(new CONSTRAINTSATISFACTION())));
        }
    }

    [Fact]
    public void InterfaceDispatch_UsesExistingStringFormats() {
        IVerifier verifier = new ConstraintSatisfactionVerifier();
        foreach (ISolver solver in Solvers()) {
            string instance = new CONSTRAINTSATISFACTION().defaultInstance;
            Assert.True(verifier.verify(instance, solver.solve(instance)));
            Assert.Throws<CertificateParseException>(() => verifier.verify(instance, "bad"));
        }
    }

    [Theory]
    [InlineData("((x),({},),{})")]
    [InlineData("((x),({}),{})")]
    [InlineData("((x,x),({1},{2}),{})")]
    [InlineData("((x),({1,1}),{})")]
    [InlineData("((x,y),({1}),{})")]
    public void ExistingInstanceValidation_IsPreserved(string instance) {
        Assert.Throws<ProblemParseException>(() => new CONSTRAINTSATISFACTION(instance));
    }
}

[Collection(TimingCollection.Name)]
public class CONSTRAINTSATISFACTION_Timeout_Tests {
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void RunningSearch_StopsThroughReduxTimer(int algorithm) {
        ISolver solver = algorithm switch {
            0 => new ConstraintSatisfactionBruteForce(),
            1 => new ConstraintSatisfactionBacktracking(),
            2 => new ConstraintSatisfactionIntelligent(),
            _ => new ConstraintSatisfactionIntelligent { ForwardChecking = false }
        };
        // A global sum keeps all partial assignments undecided until the last variable;
        // proving it impossible requires an exponential search for all three algorithms.
        string[] names = Enumerable.Range(0, 32).Select(i => $"x{i}").ToArray();
        string instance = $"(({string.Join(",", names)}),({string.Join(",", names.Select(_ => "{0,1}"))}),{{\"{string.Join("+", names)}=33\"}})";
        var watch = Stopwatch.StartNew();
        SolveRun run = solver.Run(instance, withSteps: false, TimeSpan.FromMilliseconds(30));
        Assert.True(run.TimedOut);
        Assert.Equal(SolveRun.TimedOutAnswer, run.Answer);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(3));
        // Redux resets the flag at the start of the next limited run.
        SolveRun next = solver.Run(new CONSTRAINTSATISFACTION().defaultInstance, withSteps: false, TimeSpan.FromSeconds(1));
        Assert.False(next.TimedOut);
        Assert.True(new ConstraintSatisfactionVerifier().verify(new CONSTRAINTSATISFACTION(), next.Answer));
    }
}

// Exercise exactly what the webpage sends: remove spaces from otherwise valid
// constraints, then run every search strategy and independently verify the result.
public class CONSTRAINTSATISFACTION_CompactMembership_Tests {
    private static ISolver<CONSTRAINTSATISFACTION>[] Solvers() => [
        new ConstraintSatisfactionBruteForce(), new ConstraintSatisfactionBacktracking(),
        new ConstraintSatisfactionIntelligent(), new ConstraintSatisfactionIntelligent { ForwardChecking = false }
    ];

    [Theory]
    [InlineData("x in {2,5}", true)]
    [InlineData("x not in {2,5}", false)]
    [InlineData("x in {}", false)]
    [InlineData("x not in {}", true)]
    [InlineData("x in [2,5]", true)]
    [InlineData("x in (2,5)", false)]
    [InlineData("x in [2,5)", true)]
    [InlineData("x in (2,5]", false)]
    [InlineData("x not in [2,5]", false)]
    [InlineData("x not in (2,5)", true)]
    [InlineData("x not in [2,5)", false)]
    [InlineData("x not in (2,5]", true)]
    [InlineData("x IN {2}", true)]
    [InlineData("x NoT IN (2,5)", true)]
    [InlineData("x + y in {7, x*y}", true)]
    [InlineData("x + y not in [1,6]", true)]
    [InlineData("(x+y) in [7,8)", true)]
    [InlineData("(x+y) not in [7,8)", false)]
    [InlineData("x/10 in [.2,.5)", true)]
    [InlineData("x/10 not in (.2,.5)", true)]
    [InlineData("-x in {-2}", true)]
    [InlineData("-x not in [-2,-1]", false)]
    [InlineData("x in [y-z,y/z+1)", true)]
    [InlineData("x not in {y-z,z}", false)]
    [InlineData("2 in {2,3}", true)]
    [InlineData("2 not in (2,5)", true)]
    [InlineData(".2 not in (.2,.5)", true)]
    public void SpacedAndWebpageCompactedConstraints_Agree(string expression, bool expected) {
        foreach (string text in new[] { expression, expression.Replace(" ", "") }) {
            var problem = new CONSTRAINTSATISFACTION($"((x,y,z),({{2}},{{5}},{{3}}),{{\"{text}\"}})");
            var verifier = new ConstraintSatisfactionVerifier();
            Assert.Equal(expected, verifier.verify(problem, "(x:2,y:5,z:3)"));
            foreach (var solver in Solvers()) {
                string answer = solver.solve(problem);
                Assert.Equal(expected, answer != "{}");
                if (expected) Assert.True(verifier.verify(problem, answer));
            }
        }
    }

    [Theory]
    [InlineData("xin(2,5)", "(x:3)")]
    [InlineData("xnotin(2,5)", "(x:1)")]
    [InlineData("xin{2,5}", "(x:2)")]
    [InlineData("xnotin{2,5}", "(x:1)")]
    public void WebpageInput_SearchesDomainsAndReturnsVerifiableCertificate(string expression, string expected) {
        var problem = new CONSTRAINTSATISFACTION($"((x),({{1,2,3,4,5}}),{{\"{expression}\"}})");
        foreach (var solver in Solvers()) {
            string answer = solver.solve(problem);
            Assert.Equal(expected, answer);
            Assert.True(new ConstraintSatisfactionVerifier().verify(problem, answer));
        }
    }

    [Fact]
    public void DeclaredNamesContainingKeywords_ArePreserved() {
        // A complete name in a comparison is never split. A name ending in "in"
        // can also precede another membership operator without losing its suffix.
        var problem = new CONSTRAINTSATISFACTION(
            "((x,xnotin,index,within),({2},{3},{4},{5}),{\"xnotin=3\",\"index=4\",\"within=5\",\"xnotinin{3}\",\"withinnotin{2}\",\"xin{xnotin-1}\"})");
        foreach (var solver in Solvers()) {
            string answer = solver.solve(problem);
            Assert.Equal("(x:2, xnotin:3, index:4, within:5)", answer);
            Assert.True(new ConstraintSatisfactionVerifier().verify(problem, answer));
        }
    }

    [Theory]
    [InlineData("xnotin[2,5]")]
    [InlineData("xnotIN{2}")]
    public void AmbiguousCompactedNames_ThrowRatherThanGuess(string expression) {
        // The GUI erased the distinction between "x not in" and "xnot in".
        var problem = new CONSTRAINTSATISFACTION($"((x,xnot),({{2}},{{6}}),{{\"{expression}\"}})");
        Assert.Contains("parenthesize", Assert.Throws<ProblemParseException>(
            () => new ConstraintSatisfactionVerifier().verify(problem, "(x:2,xnot:6)")).Message);
        foreach (var solver in Solvers()) Assert.Throws<ProblemParseException>(() => solver.solve(problem));
    }

    [Theory]
    [InlineData("(x)notin(2,5)", true)]
    [InlineData("(xnot)in[2,5]", false)]
    [InlineData("(xnot)notin[2,5]", true)]
    [InlineData("xNoTiN{2}", false)]
    public void ParenthesizedLeftOperand_ResolvesCompactedNameAmbiguity(string expression, bool expected) {
        var problem = new CONSTRAINTSATISFACTION($"((x,xnot),({{2}},{{6}}),{{\"{expression}\"}})");
        Assert.Equal(expected, new ConstraintSatisfactionVerifier().verify(problem, "(x:2,xnot:6)"));
        foreach (var solver in Solvers()) Assert.Equal(expected, solver.solve(problem) != "{}");
    }

    [Theory]
    [InlineData("unknownnotin(2,5)")]
    [InlineData("Xnotin(2,5)")]
    [InlineData("xnot[2,5]")]
    [InlineData("xnotin[2,]")]
    [InlineData("xnotin{2,}")]
    [InlineData("xnotin[2,5]junk")]
    [InlineData("xnotin[2,5]in{1}")]
    [InlineData("x=yin(2,5)")]
    [InlineData("xin{yin(2,5)}")]
    [InlineData("xin[yin(2,5),5]")]
    public void InvalidCompactConstraints_StillThrow(string expression) {
        var problem = new CONSTRAINTSATISFACTION($"((x,y),({{2}},{{5}}),{{\"{expression}\"}})");
        Assert.Throws<ProblemParseException>(() => new ConstraintSatisfactionVerifier().verify(problem, "(x:2,y:5)"));
        foreach (var solver in Solvers()) Assert.Throws<ProblemParseException>(() => solver.solve(problem));
    }

    [Fact]
    public void CompactMembership_DefersUntilEveryDependencyIsAssigned() {
        var problem = new CONSTRAINTSATISFACTION("((x,y),({2},{5}),{\"xnotin{y-3}\"})");
        var model = new ConstraintSatisfactionModel(problem);
        Assert.True(model.Consistent([2m, null]));
        Assert.False(model.Consistent([2m, 5m]));
    }

    [Fact]
    public void CompactMembership_PreservesDecimalDomainsAndVerifierContract() {
        var problem = new CONSTRAINTSATISFACTION("((x),({.1,.2,.3}),{\"xnotin[.1,.2)\"})");
        var verifier = new ConstraintSatisfactionVerifier();
        Assert.True(verifier.verify(problem, "(x:.2)"));
        Assert.False(verifier.verify(problem, "(x:.1)"));
        Assert.Throws<CertificateParseException>(() => verifier.verify(problem, "(x:.4)"));
        Assert.Throws<CertificateParseException>(() => verifier.verify(problem, "()"));
        foreach (var solver in Solvers()) Assert.True(verifier.verify(problem, solver.solve(problem)));
    }
}
