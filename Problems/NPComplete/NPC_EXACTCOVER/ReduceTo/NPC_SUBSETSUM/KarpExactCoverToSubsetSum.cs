using System.Text.Json.Serialization;
using API.Interfaces;
using API.Problems.NPComplete.NPC_SUBSETSUM;

namespace API.Problems.NPComplete.NPC_EXACTCOVER.ReduceTo.NPC_SUBSETSUM;

class KarpExactCoverToSubsetSum : IReduction<EXACTCOVER, SUBSETSUM> {

    // --- Fields ---
    public string reductionName { get; } = "Karp's Subset Sum Reduction";
    public string reductionDefinition { get; } = "Karp's Reduction from Exact Cover to Subset Sum";
    public string source { get; } = "Karp, Richard M. Reducibility among combinatorial problems. Complexity of computer computations. Springer, Boston, MA, 1972. 85-103.";
    public string sourceFile { get; } = SourceFile.Path();
    public string sourceLink { get; } = "https://cgi.di.uoa.gr/~sgk/teaching/grad/handouts/karp.pdf";
    public string[] contributors { get; } = { "Andrija Sevaljevic" };
    // The e[j,i] loop is |S| x |X|, and each of the |S| output numbers needs a full
    // |X|-digit base-(|S|+1) positional encoding regardless of how sparse each set is
    // — total output (string) size is O(|S| * |X|), even though the element COUNT of
    // the output (|S| numbers) is only O(|S|).
    public ReductionCost cost { get; } = ReductionCost.Quadratic;

    // Declared, not derived. The base-(|S|+1) positional encoding requires every
    // digit position to share a common base so sums can't carry into each other --
    // a global coordination constraint, not an independent per-element replacement.
    public ReductionType reductionType { get; } = ReductionType.ComponentDesign;
    // Declared, not derived. The e[j,i] loop is |S| x |X|.
    public ReductionComplexityBucket complexityBucket { get; } = ReductionComplexityBucket.Polynomial;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? complexity { get; set; } = "O(|S| * |X|), S = subsets, X = universal set";
    private Dictionary<Object, Object> _gadgetMap = new Dictionary<Object, Object>();

    private EXACTCOVER _reductionFrom;
    private SUBSETSUM _reductionTo;


    // --- Properties ---
    public Dictionary<Object, Object> gadgetMap {
        get {
            return _gadgetMap;
        }
        set {
            _gadgetMap = value;
        }
    }
    public EXACTCOVER reductionFrom {
        get {
            return _reductionFrom;
        }
        set {
            _reductionFrom = value;
        }
    }
    public SUBSETSUM reductionTo {
        get {
            return _reductionTo;
        }
        set {
            _reductionTo = value;
        }
    }



    // --- Methods Including Constructors ---
    public KarpExactCoverToSubsetSum(EXACTCOVER from) {
        _reductionFrom = from;
        _reductionTo = reduce();

    }
    public KarpExactCoverToSubsetSum(string instance) : this(new EXACTCOVER(instance)) { }
    public KarpExactCoverToSubsetSum() : this(new EXACTCOVER()) { }
    public SUBSETSUM reduce() {
        EXACTCOVER ExactCoverInstance = _reductionFrom;
        SUBSETSUM reducedSUBSETSUM = new SUBSETSUM();

        int r = reductionFrom.S.Count;
        int d = r + 1;
        int[,] e = new int[reductionFrom.S.Count, reductionFrom.X.Count];

        for (int j = 0; j < reductionFrom.S.Count; j++) {
            for (int i = 0; i < reductionFrom.X.Count; i++) {
                if (reductionFrom.S[j].Contains(reductionFrom.X[i])) e[j, i] = 1;
                else e[j, i] = 0;
            }
        }

        // The target is the number whose |X| base-d digits are all 1, and every set's number is at most that, so when the
        // target fits Subset Sum's numbers (int) they all do. It grows as (|S|+1)^|X|, so a modest instance can pass it;
        // that is refused with reduction_too_large rather than written out in floating point (#927).
        // Summed digit by digit rather than as (d^|X| - 1) / (d - 1): with no sets, d is 1 and that formula divides by
        // zero, while the sum is |X|, which no subset of the empty S reaches (unless X is empty too, and then both are 0).
        System.Numerics.BigInteger target = 0, digit = 1;
        for (int i = 0; i < reductionFrom.X.Count; i++, digit *= d)
            target += digit;
        if (target > int.MaxValue)
            throw new ReductionTooLargeException(this, reducedSUBSETSUM.problemName,
                $"Karp's encoding writes each set as a {reductionFrom.X.Count}-digit number in base {d} (|X| = {reductionFrom.X.Count}, |S| + 1 = {d}), "
                + $"so the target would be {target:N0}, more than Subset Sum's largest number, {int.MaxValue:N0}.");

        List<string> subsetSumS = new List<string>();
        for (int j = 0; j < reductionFrom.S.Count; j++) {
            long sum = 0, place = 1;
            for (int i = 0; i < reductionFrom.X.Count; i++) {
                sum += e[j, i] * place;
                place *= d;
            }
            subsetSumS.Add(sum.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        string K = target.ToString(System.Globalization.CultureInfo.InvariantCulture);
        string instance = "({" + string.Join(",", subsetSumS) + "}," + K + ")";

        reducedSUBSETSUM.S = subsetSumS;
        reducedSUBSETSUM.T = (int)target;
        reducedSUBSETSUM.instance = instance;

        reductionTo = reducedSUBSETSUM;
        return reducedSUBSETSUM;
    }

    /// <summary>
    /// Maps an Exact Cover answer to a Subset Sum answer (#828): each chosen set becomes its number. The sets of an exact
    /// cover hold every element once, so their numbers have a 1 in every digit and add up to T. A set S does not have is a 400.
    /// </summary>
    public string mapSolutions(string reductionFromSolution) {
        var used = new bool[reductionFrom.S.Count];
        var numbers = new List<string>();
        foreach (var listed in ReadSets(reductionFromSolution)) {
            int j = Enumerable.Range(0, reductionFrom.S.Count).FirstOrDefault(k => !used[k] && reductionFrom.S[k].ToHashSet(StringComparer.Ordinal).SetEquals(listed), -1);
            if (j < 0)
                throw new ReductionInputException(this, reductionFromSolution, reductionFrom.certificateFormat, $"'{{{string.Join(",", listed)}}}' is not a set of S");
            used[j] = true;
            numbers.Add(reductionTo.S[j]);
        }
        return "{" + string.Join(",", numbers) + "}";
    }

    // An Exact Cover answer, {{2,3},{4,1}}: the chosen sets by their elements.
    private List<HashSet<string>> ReadSets(string certificate) {
        string text = certificate.Trim();
        try {
            if (text.Length < 2 || text[0] != '{' || text[^1] != '}') throw new FormatException();
            return new SPADE.UtilCollection(text).ToList().Select(s => s.ToList().Select(e => e.ToString()).ToHashSet(StringComparer.Ordinal)).ToList();
        } catch (Exception ex) when (ParseGuard.IsCertificateParseFailure(ex)) {
            throw new ReductionInputException(this, certificate, reductionFrom.certificateFormat, $"'{certificate}' is not a set of sets like {{{{2,3}},{{4,1}}}}", ex);
        }
    }

}
