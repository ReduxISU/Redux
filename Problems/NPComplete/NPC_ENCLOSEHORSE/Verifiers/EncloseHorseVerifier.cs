using System.Text.Json.Serialization;
using API.Interfaces;

namespace API.Problems.NPComplete.NPC_ENCLOSEHORSE.Verifiers;

/// <summary>
/// Reads a fence set and plays it out: the horse's pen is whatever it can reach once those fences stand, and the
/// certificate wins when the pen holds no edge cell and scores enough grass. All of the rules live in
/// <see cref="ENCLOSEHORSE.IsSolution"/>, so the verifier cannot drift away from the solvers.
/// </summary>
[DefaultFor(typeof(ENCLOSEHORSE))]
class EncloseHorseVerifier : IVerifier<ENCLOSEHORSE> {

    // --- Fields ---
    public string verifierName { get; } = "Online Enclose Horse Solution Verifier";
    public string verifierDefinition { get; } = "Reads the certificate as the set of fenced grass cells {(r,c),...}, rejects it if any fence stands on water, a rock, a portal, a gate, a plate or the horse itself, and otherwise walks every cell the horse can reach from its start - through the grid, across portal pairs, and through a gate only once the plate it is wired to has been reached. The certificate is accepted when that walk never touches a cell of the board's outer ring, uses at most the K fences the instance allows, and leaves grass worth at least T inside.";
    public string source { get; } = "The rules of Enclose Horse as published by the developer: https://enclosehorse.com/how-to-play";
    public string sourceLink { get; } = "https://enclosehorse.com/how-to-play";
    public string sourceFile { get; } = SourceFile.Path();
    public string[] contributors { get; } = { "Andrija Sevaljevic" };
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? complexity { get; set; } = "O(|B| * (|B| + |P|)), |B| = cells, |P| = portal and gate pairs";
    private string _certificate = CertificateExample;

    public string certificate {
        get {
            return _certificate;
        }
    }

    /// <summary>The solvers' answer when the instance has no solution. Well-formed, but never a solution.</summary>
    public const string NoSolution = "{}";

    /// <summary>The grammar a certificate is written in, quoted in <see cref="ENCLOSEHORSE.certificateFormat"/>.</summary>
    public const string CertificateGrammar = "{(r,c),...} set of fenced grass cells, 0-indexed, \"{}\" for no solution";

    /// <summary>A solution of the default instance, as that instance numbers its cells.</summary>
    public const string CertificateExample = "{(1,2),(1,3),(2,1),(3,1),(3,4),(4,2),(4,3)}";

    // --- Methods Including Constructors ---
    public EncloseHorseVerifier() {

    }

    /// <summary>
    /// True when <paramref name="certificate"/> seals <paramref name="problem"/> for its target. Returns false for
    /// readable text that does not: a fence on a cell the game will not fence, more fences than the budget, a pen the
    /// horse can walk out of, a pen that is worth too little, and the "{}" no-solution answer. Throws
    /// <see cref="CertificateParseException"/> for text that is not a set of coordinates at all.
    /// </summary>
    public bool verify(ENCLOSEHORSE problem, string certificate) {
        if (string.IsNullOrWhiteSpace(certificate) || certificate.Trim() == NoSolution) {
            return false;
        }

        bool[]? fenced = problem.ParseFences(certificate);
        return fenced != null && problem.IsSolution(fenced);
    }
}
