using System.Text.Json.Serialization;
using API.Interfaces;
using API.Problems.NPComplete.NPC_PARTITION;

namespace API.Problems.NPComplete.NPC_SUBSETSUM.ReduceTo.NPC_PARTITION;

class SubsetSumToPartitionReduction : IReduction<SUBSETSUM, PARTITION> {

    // --- Fields ---
    public string reductionName { get; } = "Partition Reduction";
    public string reductionDefinition { get; } = "Karp's Reduction from Subset Sum to Partition";
    public string source { get; } = "Karp, Richard M. Reducibility among combinatorial problems. Complexity of computer computations. Springer, Boston, MA, 1972. 85-103.";
    public string sourceFile { get; } = SourceFile.Path();
    public string sourceLink { get; } = "https://cgi.di.uoa.gr/~sgk/teaching/grad/handouts/karp.pdf";
    public string[] contributors { get; } = { "Andrija Sevaljevic" };
    // reduce() copies S (one pass) and appends exactly 2 derived numbers — O(n).
    public ReductionCost cost { get; } = ReductionCost.Linear;

    // Declared, not derived. Reuses S essentially unchanged, appending two padding
    // numbers to force the partition point -- a minimal augmentation, not a gadget
    // construction.
    public ReductionType reductionType { get; } = ReductionType.Restriction;
    // Declared, not derived. One pass copying S plus two appended derived numbers.
    public ReductionComplexityBucket complexityBucket { get; } = ReductionComplexityBucket.Linear;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? complexity { get; set; } = "O(n), n = |SUBSETSUM.S|";
    private Dictionary<Object, Object> _gadgetMap = new Dictionary<Object, Object>();

    private SUBSETSUM _reductionFrom;
    private PARTITION _reductionTo;


    // --- Properties ---
    public Dictionary<Object, Object> gadgetMap {
        get {
            return _gadgetMap;
        }
        set {
            _gadgetMap = value;
        }
    }
    public SUBSETSUM reductionFrom {
        get {
            return _reductionFrom;
        }
        set {
            _reductionFrom = value;
        }
    }
    public PARTITION reductionTo {
        get {
            return _reductionTo;
        }
        set {
            _reductionTo = value;
        }
    }



    // --- Methods Including Constructors ---
    public SubsetSumToPartitionReduction(SUBSETSUM from) {
        _reductionFrom = from;
        _reductionTo = reduce();

    }
    public SubsetSumToPartitionReduction(string instance) : this(new SUBSETSUM(instance)) { }
    public SubsetSumToPartitionReduction() : this(new SUBSETSUM()) { }
    public PARTITION reduce() {
        SUBSETSUM SUBSETSUMInstance = _reductionFrom;
        PARTITION reducedPARTITION = new PARTITION();

        int sum = 0;
        string instance = "{";
        List<string> partitionNumbers = new List<string>();

        foreach (var i in SUBSETSUMInstance.S) {
            partitionNumbers.Add(i);
            instance += i + ",";
            sum += int.Parse(i);
        }

        partitionNumbers.Add((SUBSETSUMInstance.T + 1).ToString());
        instance += (SUBSETSUMInstance.T + 1).ToString() + ",";
        partitionNumbers.Add((sum - SUBSETSUMInstance.T + 1).ToString());
        instance += (sum - SUBSETSUMInstance.T + 1).ToString() + "}";

        reducedPARTITION.S = partitionNumbers;
        reducedPARTITION.instance = instance;

        reductionTo = reducedPARTITION;
        return reducedPARTITION;
    }

    // S became S + {T+1, sum-T+1}, so each side of a split must total sum+1. A subset A of S that sums to T maps to the
    // split A + {sum-T+1} | (S - A) + {T+1}, in PartitionBruteForce's form "{(..),(..)}" (#817). An answer that isn't
    // drawn from S, such as "{}" (none found), maps to Partition's "{}".
    public string mapSolutions(string problemFromSolution) {
        List<string> chosen;
        try {
            chosen = new SPADE.UtilCollection(problemFromSolution).ToList().Select(x => x.ToString()).ToList();
        } catch {
            return "{}";
        }
        var rest = new List<string>(reductionFrom.S);
        foreach (string number in chosen)
            if (!rest.Remove(number))
                return "{}";
        if (chosen.Count == 0)
            return "{}";
        int n = reductionTo.S.Count;
        string forChosen = reductionTo.S[n - 1], forRest = reductionTo.S[n - 2];
        return "{(" + string.Join(",", chosen.Append(forChosen)) + "),(" + string.Join(",", rest.Append(forRest)) + ")}";
    }
}