using System.ComponentModel;
using System.Text.Json.Serialization;
using API.Interfaces;
using API.Problems.NPComplete.NPC_EXACTCOVER;
using SPADE;
using Microsoft.Net.Http.Headers;

namespace API.Problems.NPComplete.NPC_HITTINGSET.ReduceTo.NPC_EXACTCOVER;

class reduceToEXACTCOVER : IReduction<HITTINGSET, EXACTCOVER> {

    // --- Fields ---
    public string reductionName { get; } = "Exact Cover Reduction";
    public string reductionDefinition { get; } = "Reduction from Exact Hitting Set to Exact Cover by transposing which elements belong to which subsets. Karp (1972, p. 99) gives the same transpose in the other direction, from Exact Cover to Hitting Set.";
    public string source { get; } = "Karp, Richard M. Reducibility among combinatorial problems. Complexity of computer computations. Springer, Boston, MA, 1972. 85-103.";
    public string sourceFile { get; } = SourceFile.Path();
    public string sourceLink { get; } = "https://cgi.di.uoa.gr/~sgk/teaching/grad/handouts/karp.pdf";
    public string[] contributors { get; } = { "Russell Phillips" };
    // reduce() transposes the input's own subset/element incidence structure (one
    // output entry per (item, subset) pair where the item IS a member) — that
    // incidence count is already what the HITTINGSET instance's own encoding lists,
    // so output size tracks input size rather than blowing up beyond it.
    public ReductionCost cost { get; } = ReductionCost.Linear;

    // Declared, not derived. Transposes the input's own subset/element incidence
    // structure into EXACTCOVER's shape -- the same combinatorial object re-expressed,
    // no new gadgetry built.
    public ReductionType reductionType { get; } = ReductionType.Restriction;
    // Declared, not derived. One pass over subsets to number them, then one pass over
    // universalSet x subSets to transpose the incidence relation.
    public ReductionComplexityBucket complexityBucket { get; } = ReductionComplexityBucket.Polynomial;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? complexity { get; set; } = "O(subSets * universalSet), sizes of HITTINGSET's own sets";


    private HITTINGSET _reductionFrom;
    private EXACTCOVER _reductionTo;


    // --- Properties ---
    public HITTINGSET reductionFrom {
        get {
            return _reductionFrom;
        }
        set {
            _reductionFrom = value;
        }
    }
    public EXACTCOVER reductionTo {
        get {
            return _reductionTo;
        }
        set {
            _reductionTo = value;
        }
    }



    // --- Methods Including Constructors ---
    public reduceToEXACTCOVER(HITTINGSET from) {
        _reductionFrom = from;
        _reductionTo = reduce();

    }
    public reduceToEXACTCOVER(string instance) : this(new HITTINGSET(instance)) { }
    public reduceToEXACTCOVER() : this(new HITTINGSET()) { }
    public EXACTCOVER reduce() {
        UtilCollection universal = new UtilCollection("{}");
        Dictionary<UtilCollection, int> setsToElement = new Dictionary<UtilCollection, int>();
        int elementNum = 1;
        foreach (UtilCollection set in _reductionFrom.subSets) {
            setsToElement.Add(set, elementNum);
            universal.Add(new UtilCollection(elementNum.ToString()));
            elementNum++;
        }

        UtilCollection subsets = new UtilCollection("{}");
        foreach (UtilCollection item in _reductionFrom.universalSet) {
            UtilCollection newSubset = new UtilCollection("{}");
            foreach (UtilCollection set in _reductionFrom.subSets) {
                if (set.Contains(item)) {
                    newSubset.Add(new UtilCollection(setsToElement.GetValueOrDefault(set).ToString()));
                }
            }
            subsets.Add(newSubset);
        }

        string input = "(" + universal.ToString() + "," + subsets.ToString() + ")";
        reductionTo = new EXACTCOVER(input);

        return reductionTo;
    }

    /// <summary>
    /// Maps a Hitting Set answer to an Exact Cover answer (#828): each chosen item becomes its set, the numbers of the
    /// subsets that hold it. An exact hitting set meets every subset once, so those sets hold every subset's number once.
    /// An item U does not have is a 400.
    /// </summary>
    public string mapSolutions(string problemFromSolution) {
        string text = problemFromSolution.Trim();
        List<UtilCollection> items;
        try {
            if (text.Length < 2 || text[0] != '{' || text[^1] != '}') throw new FormatException();
            items = new UtilCollection(text).ToList();
        } catch (Exception ex) when (ParseGuard.IsCertificateParseFailure(ex)) {
            throw new ReductionInputException(this, problemFromSolution, reductionFrom.certificateFormat, $"'{problemFromSolution}' is not a set of items like {{1,2}}", ex);
        }
        var subsets = _reductionFrom.subSets.ToList();
        var sets = new List<string>();
        foreach (UtilCollection item in items) {
            if (!_reductionFrom.universalSet.Contains(item))
                throw new ReductionInputException(this, problemFromSolution, reductionFrom.certificateFormat, $"'{item}' is not an item of U");
            var hit = Enumerable.Range(0, subsets.Count).Where(i => subsets[i].Contains(item)).Select(i => (i + 1).ToString());
            sets.Add("{" + string.Join(",", hit) + "}");
        }
        return "{" + string.Join(",", sets) + "}";
    }
}