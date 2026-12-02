using System.Text;
using NCalc;

namespace API.Interfaces;

public sealed partial class MathematicalFunction {
    /// <summary>
    /// The <see cref="ComplexityGroup"/> of this function read as a worst-case Big-O (#1098): the fastest group whose
    /// bound still contains its growth. It walks the same parse as <see cref="Evaluate(IReadOnlyDictionary{string, double})"/>,
    /// growth only, never values:
    /// <list type="bullet">
    /// <item>A factorial of anything that grows (<c>|N|!</c>) is <see cref="ComplexityGroup.Factorial"/>.</item>
    /// <item>Otherwise anything that grows in an exponent (<c>2^|N|</c>, <c>K^|S|</c>, <c>2^K</c>), or a binomial
    /// <c>C(n, k)</c> whose k grows (worst case C(n, n/2), about 2^n), is <see cref="ComplexityGroup.Exponential"/>.</item>
    /// <item>Otherwise it is polynomial. A product adds its factors' degrees (<c>|N| * |E|</c> is degree 2), a sum
    /// takes its largest term (<c>|N| + |E|</c> is degree 1), and a logarithm is a log factor, not a degree. Then
    /// degree 0 is <see cref="ComplexityGroup.Constant"/>, or <see cref="ComplexityGroup.Logarithmic"/> with one log
    /// factor; degree 1 is <see cref="ComplexityGroup.Linear"/>, or <see cref="ComplexityGroup.LogLinear"/> with one
    /// log factor; degree 2 with no log is <see cref="ComplexityGroup.Quadratic"/>; anything more, n^2 log n included,
    /// is <see cref="ComplexityGroup.Polynomial"/>. Growth between two groups goes to the slower one: <c>sqrt(n)</c> is
    /// Linear, <c>(log n)^3</c> is Linear, <c>n log^2 n</c> is Quadratic.</item>
    /// </list>
    /// Every name grows like a size, except a number part of the problem (<paramref name="numberParts"/>: a bound K, a
    /// capacity w, the number i to factor), which is judged by its worst case, as the director asked for pruning and
    /// parameterized solvers. An instance holds a number in about log(value) digits, so a running time that grows with
    /// the number's value grows exponentially with the instance's length: <c>2^K * |N|</c>, the pseudo-polynomial
    /// <c>|i| * w</c> and trial division's <c>sqrt(i)</c> are all Exponential. A number bounded by a size is not:
    /// <c>min(K, |N|)</c> grows like |N|, and <c>log K</c>, the number's length, like a size.
    /// <para>
    /// Constants are left out (<c>30000 * |N|</c> is Linear), <c>min</c> takes the faster of its arguments
    /// (<c>min(10000, 2^|N|)</c> is Constant: at most 10,000 tries), <c>max</c> the slower, and a difference or a quotient
    /// is bounded by its first operand (a divisor is taken to be at least 1). A size raised to a growing power
    /// (<c>|N|^K</c>, <c>n^(n^2)</c>) is Exponential, though n^n grows about as fast as n!: only a written factorial is
    /// Factorial.
    /// </para>
    /// </summary>
    /// <param name="numberParts">The names that are number parts of the problem (<see cref="SizeMeasure.Number"/>), not
    /// set counts; none when omitted.</param>
    /// <exception cref="FormatException">The expression does not parse, or uses notation this reading does not cover
    /// (a logarithm of an exponential, <c>%</c>, a negative constant power, an unknown function).</exception>
    internal ComplexityGroup ClassifyGrowth(IReadOnlySet<string>? numberParts = null) =>
        new MathExpressionRewriter.GrowthReader(numberParts ?? new HashSet<string>()).Read(Function);

    private static partial class MathExpressionRewriter {
        /// <summary>The three growth families, slowest last.</summary>
        private enum Family { Polynomial, Exponential, Factorial }

        /// <summary>
        /// The growth of a subexpression. <see cref="Degree"/> and <see cref="Logs"/> matter only for
        /// <see cref="Family.Polynomial"/>: the growth n^Degree * (log n)^Logs.
        /// </summary>
        private readonly record struct Growth(Family Family, double Degree, double Logs) {
            public static readonly Growth Constant = new(Family.Polynomial, 0, 0);
            public static readonly Growth Size = new(Family.Polynomial, 1, 0);
            public static readonly Growth Exponential = new(Family.Exponential, 0, 0);
            public static readonly Growth Factorial = new(Family.Factorial, 0, 0);

            /// <summary>Which grows faster: the family first, then the degree, then the log factors.</summary>
            public static int Compare(Growth a, Growth b) =>
                a.Family != b.Family ? a.Family.CompareTo(b.Family)
                : a.Family != Family.Polynomial ? 0
                : a.Degree != b.Degree ? a.Degree.CompareTo(b.Degree)
                : a.Logs.CompareTo(b.Logs);

            public static Growth Max(Growth a, Growth b) => Compare(a, b) >= 0 ? a : b;
            public static Growth Min(Growth a, Growth b) => Compare(a, b) <= 0 ? a : b;

            public static Growth Times(Growth a, Growth b) =>
                a.Family == Family.Polynomial && b.Family == Family.Polynomial
                    ? new(Family.Polynomial, a.Degree + b.Degree, a.Logs + b.Logs)
                    : Max(a, b);

            /// <summary>
            /// This growth raised to a constant power <paramref name="power"/> (at least 0). Rounded, so that a power
            /// such as 1/3 taken three times is degree 1, not 0.9999999999999999.
            /// </summary>
            public Growth ToThe(double power) =>
                power == 0 ? Constant
                : Family == Family.Polynomial ? new(Family.Polynomial, Math.Round(Degree * power, 9), Math.Round(Logs * power, 9))
                : this;

            public ComplexityGroup Group() {
                if (Family == Family.Factorial) return ComplexityGroup.Factorial;
                if (Family == Family.Exponential) return ComplexityGroup.Exponential;
                // The fastest group whose bound contains n^Degree * (log n)^Logs. A fractional degree lies strictly
                // between two whole ones, so any log factors with it still fit under the next whole degree.
                if (Degree == 0) return Logs == 0 ? ComplexityGroup.Constant : Logs <= 1 ? ComplexityGroup.Logarithmic : ComplexityGroup.Linear;
                if (Degree < 1) return ComplexityGroup.Linear;
                if (Degree == 1) return Logs == 0 ? ComplexityGroup.Linear : Logs <= 1 ? ComplexityGroup.LogLinear : ComplexityGroup.Quadratic;
                if (Degree < 2) return ComplexityGroup.Quadratic;
                if (Degree == 2 && Logs == 0) return ComplexityGroup.Quadratic;
                return ComplexityGroup.Polynomial;
            }
        }

        /// <summary>Reads the growth of an expression, for one problem's number parts (see <see cref="ClassifyGrowth"/>).</summary>
        public sealed class GrowthReader(IReadOnlySet<string> numberParts) {
            public ComplexityGroup Read(string bigOExpression) => GrowthOf(ParseToAst(bigOExpression)).Group();

            private bool IsNumberPart(Node node) => node is IdentNode ident && numberParts.Contains(ident.Name);

            private Growth GrowthOf(Node node) {
                if (!Grows(node)) return Growth.Constant;
                switch (node) {
                    case IdentNode:
                        // A number's value is exponential in its length (see ClassifyGrowth).
                        return IsNumberPart(node) ? Growth.Exponential : Growth.Size;
                    case AbsNode or UnaryMinusNode:
                        return GrowthOf(((UnaryNode)node).Inner);
                    case FactorialNode:
                        return Growth.Factorial;
                    case BinOpNode { Op: "+" or "-" } sum:
                        return Growth.Max(GrowthOf(sum.Left), GrowthOf(sum.Right));
                    case BinOpNode { Op: "*" } product:
                        return Growth.Times(GrowthOf(product.Left), GrowthOf(product.Right));
                    case BinOpNode { Op: "/" } quotient:
                        return GrowthOf(quotient.Left);
                    case PowNode power:
                        return PowerGrowth(power);
                    case CallNode call:
                        return CallGrowth(call);
                    default:
                        throw new FormatException($"The complexity group of \"{Describe(node)}\" cannot be read.");
                }
            }

            private Growth PowerGrowth(PowNode power) {
                Growth baseGrowth = GrowthOf(power.Base);
                if (Grows(power.Exponent)) {
                    // Something that grows in the exponent: exponential, unless the base is a constant no bigger than 1.
                    if (!Grows(power.Base) && ValueOf(power.Base) <= 1) return Growth.Constant;
                    return Growth.Max(Growth.Exponential, baseGrowth);
                }
                double exponent = ValueOf(power.Exponent);
                if (exponent < 0) throw new FormatException($"A negative power in \"{Describe(power)}\" is not a growth.");
                return baseGrowth.ToThe(exponent);
            }

            private Growth CallGrowth(CallNode call) {
                var args = call.Args.Select(GrowthOf).ToList();
                switch (CanonicalFunctionName(call.Name)) {
                    case "Log" when args.Count == 1:
                        // The logarithm of a number part is its length, which grows like a size.
                        if (IsNumberPart(call.Args[0])) return Growth.Size;
                        // log(n^k) = k log n, and log(log n) is less than log n: one log factor either way.
                        if (args[0].Family != Family.Polynomial)
                            throw new FormatException($"The logarithm of an exponential in \"{Describe(call)}\" is not read; write the exponent.");
                        return new Growth(Family.Polynomial, 0, 1);
                    case "Sqrt" when args.Count == 1:
                        return args[0].ToThe(0.5);
                    case "Min" when args.Count > 0:
                        return args.Aggregate(Growth.Min);
                    case "Max" when args.Count > 0:
                        return args.Aggregate(Growth.Max);
                    case "C" when args.Count == 2:
                        // C(n, k) for a fixed k is about n^k; for a k that grows, its worst case C(n, n/2) is about 2^n.
                        if (!Grows(call.Args[0])) return Growth.Constant;
                        return Grows(call.Args[1]) ? Growth.Max(Growth.Exponential, args[0]) : args[0].ToThe(ValueOf(call.Args[1]));
                    default:
                        throw new FormatException($"The function in \"{Describe(call)}\" is not one the complexity group reads.");
                }
            }
        }

        /// <summary>True when the subexpression reads a name, so it grows with the instance.</summary>
        private static bool Grows(Node node) {
            var names = new List<string>();
            Collect(node, names, new HashSet<string>(StringComparer.Ordinal));
            return names.Count > 0;
        }

        /// <summary>The value of a subexpression that reads no name, worked out the way <see cref="Evaluate(IReadOnlyDictionary{string, double})"/> does.</summary>
        private static double ValueOf(Node constant) {
            var expression = new Expression(Describe(constant));
            RegisterFunctions(expression);
            return Convert.ToDouble(expression.Evaluate());
        }

        private static string Describe(Node node) {
            var syntax = new StringBuilder();
            Render(node, syntax);
            return syntax.ToString();
        }
    }
}
