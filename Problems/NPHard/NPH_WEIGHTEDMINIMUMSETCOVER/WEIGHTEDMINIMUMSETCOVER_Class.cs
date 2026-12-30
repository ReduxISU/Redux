using System.Globalization;
using System.Text.RegularExpressions;
using API.Interfaces;
using SPADE;

namespace API.Problems.NPHard.NPH_WEIGHTEDMINIMUMSETCOVER;

internal sealed class WEIGHTEDMINIMUMSETCOVER : IProblem {
    public string problemName { get; } = "Weighted Minimum Set Cover";
    public string problemLink { get; } = "https://en.wikipedia.org/wiki/Set_cover_problem";
    public string formalDefinition { get; } = "Minimize sum(w(s), s in C) over C subset S such that union(C) = U, with w(s) nonnegative integers.";
    public string problemDefinition { get; } = "Choose subsets covering the universe with minimum total weight. Subsets have distinct identifiers, even when their contents coincide. Unit weights recover Minimum Set Cover. Empty sets and zero weights are allowed; valid instances need not have a feasible cover.";
    public string inputDescription { get; } = "A universe U and a list S of (identifier,subset,weight) triples. Each subset contains only elements of U.";
    public string outputDescription { get; } = "Selected subset identifiers and their total weight. {} means no feasible cover; ({},0) is the valid empty cover of an empty universe.";
    public string source { get; } = "Chvatal, V. (1979). A Greedy Heuristic for the Set-Covering Problem. Mathematics of Operations Research 4(3), 233-235.";
    public string sourceLink { get; } = "https://doi.org/10.1287/moor.4.3.233";
    public string sourceFile { get; } = SourceFile.Path();
    public string wikiName { get; } = "Set_cover_problem";
    public string[] contributors { get; } = { "Corbin Hay" };
    public ComplexityClass complexityClass { get; } = ComplexityClass.NPHard;
    public ProblemVariant problemVariant { get; } = ProblemVariant.Optimization;
    public ProblemType problemType { get; } = ProblemType.SetsAndPartitions;

    public const string InstanceGrammar = "{(U,S) | U is set, S is list}";
    public const string DefaultInstance = "({a,b,c,d},((s1,{a,b,c},5),(s2,{a,b},2),(s3,{c,d},3),(s4,{d},2)))";
    public const string InfeasibleAnswer = "{}";
    public string defaultInstance { get; } = DefaultInstance;
    public string instanceFormat { get; } = $"Format: {InstanceGrammar}. S contains (identifier,subset,weight) triples with unique case-sensitive identifiers. Identifiers and universe elements are nonempty scalar tokens without whitespace, control/format characters, commas or collection delimiters. Repeated elements within sets have set semantics. Weights are ASCII decimal integers without signs between 0 and {long.MaxValue}; their sum must also fit this range. Whitespace is allowed between tokens. Empty: ({{}},()). Singleton: ({{a}},((s1,{{a}},2))). Example: {DefaultInstance}";
    public string certificateFormat { get; } = "({s1,s2,...},totalWeight): distinct known subset identifiers and their nonnegative signed 64-bit total weight. Solvers emit identifiers in ordinal order. Coverage and objective consistency do not imply optimality. Example: ({s2,s3},5). Empty cover: ({},0). Infeasible solver result: {} (not a feasible certificate).";

    public string instance { get; }
    public IReadOnlyList<string> universe { get; }
    public IReadOnlyList<WeightedSetCoverSubset> subsets { get; }
    public long totalSubsetWeight { get; }
    private readonly Dictionary<string, int> _subsetIndices;
    private readonly IReadOnlyList<int>[] _elements;
    internal int SubsetIndex(string identifier) => _subsetIndices.GetValueOrDefault(identifier, -1);
    internal IReadOnlyList<int> Elements(int subset) => _elements[subset];

    // Guard the complete shallow grammar before SPADE can discard trailing text or
    // empty comma entries. SPADE remains the collection parser and set domain model.
    internal const string AtomSyntax = @"[^\s\p{C}(){},]+";
    private const string SetSyntax = @"\{\s*(?:" + AtomSyntax + @"(?:\s*,\s*" + AtomSyntax + @")*)?\s*\}";
    private const string TripleSyntax = @"\(\s*" + AtomSyntax + @"\s*,\s*" + SetSyntax + @"\s*,\s*[0-9]+\s*\)";
    private static readonly Regex InstanceSyntax = new(
        @"\A\s*\(\s*" + SetSyntax + @"\s*,\s*\(\s*(?:" + TripleSyntax + @"(?:\s*,\s*" + TripleSyntax + @")*)?\s*\)\s*\)\s*\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    public WEIGHTEDMINIMUMSETCOVER() : this(DefaultInstance) { }

    public WEIGHTEDMINIMUMSETCOVER(string input) {
        try {
            if (input is null || !InstanceSyntax.IsMatch(input))
                throw new FormatException("expected (U,((identifier,subset,weight),...)); check delimiters, scalar tokens and unsigned decimal weights");
            StringParser parser = new("{I | I is list}");
            parser.parse(string.Concat(input.Where(c => !char.IsWhiteSpace(c))));
            UtilCollection root = parser["I"];
            universe = root[0].ToList().Select(e => e.ToString()).Order(StringComparer.Ordinal).ToList().AsReadOnly();
            var elementIndices = universe.Select((name, index) => (name, index))
                .ToDictionary(e => e.name, e => e.index, StringComparer.Ordinal);
            _subsetIndices = new(StringComparer.Ordinal);
            var parsed = new List<WeightedSetCoverSubset>();
            var elements = new List<IReadOnlyList<int>>();
            long total = 0;
            foreach (UtilCollection entry in root[1].ToList()) {
                string identifier = entry[0].ToString();
                if (!_subsetIndices.TryAdd(identifier, parsed.Count))
                    throw new FormatException($"duplicate subset identifier '{identifier}'");
                var members = entry[1].ToList().Select(e => e.ToString()).Order(StringComparer.Ordinal).ToList();
                if (members.Any(e => !elementIndices.ContainsKey(e)))
                    throw new FormatException($"subset '{identifier}' contains an element outside U");
                long weight = NonnegativeInteger(entry[2]);
                total = checked(total + weight);
                parsed.Add(new(identifier, members.AsReadOnly(), weight));
                elements.Add(members.Select(e => elementIndices[e]).ToList().AsReadOnly());
            }
            subsets = parsed.AsReadOnly();
            _elements = elements.ToArray();
            totalSubsetWeight = total;
            instance = input;
        } catch (OverflowException ex) {
            throw new ProblemParseException(problemName, input, $"sum of subset weights must not exceed {long.MaxValue}", ex);
        } catch (Exception ex) when (ex is not OutOfMemoryException && ex is not ProblemParseException) {
            throw new ProblemParseException(problemName, input, ex.Message, ex);
        }
    }

    public IReadOnlyList<SizeMeasure> SizeMeasures() => [SizeMeasure.Count("U", universe.Count), SizeMeasure.Count("S", subsets.Count)];

    internal bool IsCover(IReadOnlyList<int> selected) {
        var seen = new HashSet<int>();
        var covered = new HashSet<int>();
        foreach (int index in selected) {
            if (index < 0 || index >= subsets.Count || !seen.Add(index)) return false;
            covered.UnionWith(Elements(index));
        }
        return covered.Count == universe.Count;
    }

    internal long Value(IReadOnlyList<int> selected) {
        long value = 0;
        var seen = new HashSet<int>();
        foreach (int index in selected) {
            if (index < 0 || index >= subsets.Count || !seen.Add(index))
                throw new ArgumentException("subset indices must be distinct and in range", nameof(selected));
            value = checked(value + subsets[index].Weight);
        }
        return value;
    }

    internal string FormatCertificate(IReadOnlyList<int> selected) =>
        "({" + string.Join(",", selected.Select(i => subsets[i].Identifier).Order(StringComparer.Ordinal))
        + "}," + Value(selected).ToString(CultureInfo.InvariantCulture) + ")";

    internal static long NonnegativeInteger(UtilCollection entry) {
        string text = entry.ToString();
        if (!entry.IsValue() || text.Length == 0 || text.Any(c => c is < '0' or > '9')
            || !long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out long value))
            throw new FormatException($"weights must be nonnegative decimal integers no greater than {long.MaxValue}");
        return value;
    }
}

internal sealed record WeightedSetCoverSubset(string Identifier, IReadOnlyList<string> Elements, long Weight);
