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
    // split A + {sum-T+1} | (S - A) + {T+1}, in PartitionBruteForce's form "{(..),(..)}" (#817). "{}" (none found) maps
    // to Partition's "{}"; any other answer must be a solution, checked by Subset Sum's verifier, or there is no split
    // to map it to.
    public string mapSolutions(string problemFromSolution) {
        if (string.IsNullOrWhiteSpace(problemFromSolution) || problemFromSolution.Replace(" ", "") == "{}")
            return "{}";
        bool solves;
        try {
            solves = reductionFrom.defaultVerifier.verify(reductionFrom, problemFromSolution);
        } catch (CertificateParseException ex) {
            throw new ReductionInputException(this, problemFromSolution, reductionFrom.certificateFormat, ex.Message);
        }
        if (!solves)
            throw new ReductionInputException(this, problemFromSolution, reductionFrom.certificateFormat,
                $"the subset is not drawn from S or does not add up to {reductionFrom.T}, so there is no split to map it to");
        // Repeats kept (#628): {7,7} chooses both 7s of {7,7,1}. Each number takes one copy out of S by value, as the verifier
        // matches them, and is written as S writes it: {07,7} is the same choice as {7,7}.
        var chosen = new List<string>();
        var rest = new List<string>(reductionFrom.S);
        foreach (SPADE.UtilCollection element in new SPADE.UtilCollection(problemFromSolution).ElementsAsWritten()) {
            int number = int.Parse(element.ToString());
            int at = rest.FindIndex(s => int.Parse(s) == number);
            chosen.Add(rest[at]);
            rest.RemoveAt(at);
        }
        int n = reductionTo.S.Count;
        string forChosen = reductionTo.S[n - 1], forRest = reductionTo.S[n - 2];
        return "{(" + string.Join(",", chosen.Append(forChosen)) + "),(" + string.Join(",", rest.Append(forRest)) + ")}";
    }
}