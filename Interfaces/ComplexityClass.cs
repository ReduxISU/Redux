using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace API.Interfaces;

/// <summary>
/// The computational complexity class a problem is declared to belong to. Declared,
/// not derived: the <c>Problems/&lt;Folder&gt;/</c> on-disk layout is a filing
/// convention only, and <c>Problems/NPComplete/</c> misfiles at least twelve of its
/// entries (e.g. six actually-P problems, one NP-intermediate problem, and five
/// quantum-complexity problems that aren't classical-hierarchy citizens at all).
/// This enum is the source of truth instead. Consumers building membership-in-NP
/// filters must special-case <see cref="NPComplete"/> onto <see cref="NP"/> (see the
/// doc comment on <see cref="NP"/>) — no other pair of values here implies another.
/// <para>
/// The quantum members (<see cref="BQP"/>, <see cref="EQP"/>, <see cref="QMA"/>,
/// <see cref="QCMA"/>, <see cref="QIP"/>, <see cref="MIPStar"/>) are a second,
/// incomparable hierarchy in the same enum rather than a separate field: a problem
/// declares whichever single class it actually belongs to, classical or quantum, and
/// nothing here implies membership across the two families. Reduction-validity checks
/// against the classical P/NP hierarchy must skip any problem declaring one of these —
/// see <c>ReductionValidity_Tests.Rank</c> (redux-tests/Metadata), which omits them
/// for exactly this reason.
/// </para>
/// <para>
/// Each member's label, meaning and group (Classical or Quantum) are in its <c>[Display]</c> attribute (see
/// <see cref="TagVocabulary"/>); a member's summary adds only what a developer needs beyond that. Display order is
/// <c>Display.Order</c>, not value order: P, NP, NP-Complete, NP-Hard, then the quantum classes from EQP up to MIP*
/// (Redux_Frontend#288). The values themselves are left as they are, since a value may already be stored or
/// compared, so <c>Order</c> gives the display order without a second list.
/// </para>
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<ComplexityClass>))]
public enum ComplexityClass {
    /// <summary>No complexity class has been declared for this problem yet.</summary>
    Unclassified = 0,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(GroupName = "Classical", Order = 1,
        Description = "Can be solved in polynomial time: the work grows at most like a fixed power of the input size.")]
    P,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Name = "NP-Complete", GroupName = "Classical", Order = 3,
        Description = "In NP, and every problem in NP reduces to it in polynomial time, which makes it one of the hardest problems in NP.")]
    NPComplete,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Name = "NP-Hard", GroupName = "Classical", Order = 4,
        Description = "At least as hard as every problem in NP: every NP problem reduces to it in polynomial time. Unlike NP-Complete, it need not be in NP itself (an optimization problem, for example).")]
    NPHard,
    /// <summary>
    /// Every <see cref="NPComplete"/> problem is in NP too, by definition, so consumers filtering "is this in NP?"
    /// should treat NPComplete as a match rather than testing this value for exact equality.
    /// </summary>
    [Display(GroupName = "Classical", Order = 2,
        Description = "A proposed solution can be checked in polynomial time. This tag marks problems in NP that are not known to be in P or to be NP-Complete (integer factorization, for example).")]
    NP,
    /// <summary>
    /// The quantum analog of BPP; the error bound is typically amplified to at most 1/3 by repetition.
    /// Simon's problem and Grover/UNSTRUCTUREDSEARCH belong here — both need repeated
    /// sampling or tuned iteration counts to drive their error probability down, so
    /// neither succeeds with certainty on a single run.
    /// </summary>
    [Display(GroupName = "Quantum", Order = 6,
        Description = "Bounded-error Quantum Polynomial time: solvable by a quantum computer in polynomial time, with a small chance of error on every input.")]
    BQP,
    /// <summary>
    /// Deutsch, Deutsch-Jozsa, and Bernstein-Vazirani belong here:
    /// each solves its promise problem with a single oracle query and no failure
    /// probability, the textbook examples of EQP separating from classical P in the
    /// query-complexity model.
    /// </summary>
    [Display(GroupName = "Quantum", Order = 5,
        Description = "Exact Quantum Polynomial time: solvable by a quantum computer in polynomial time with no chance of error. The quantum analog of P.")]
    EQP,
    /// <summary>
    /// The quantum analog of MA as well. A "no" instance has no witness the verifier accepts with more than small
    /// probability.
    /// </summary>
    [Display(GroupName = "Quantum", Order = 8,
        Description = "Quantum Merlin-Arthur, the quantum analog of NP: a \"yes\" answer has a short quantum proof that a quantum computer can check in polynomial time with high probability.")]
    QMA,
    /// <summary>Like <see cref="QMA"/>, but Merlin's witness is classical bits rather than a quantum state.</summary>
    [Display(GroupName = "Quantum", Order = 7,
        Description = "Quantum Classical Merlin-Arthur: a \"yes\" answer has a short proof, made of ordinary bits, that a quantum computer can check in polynomial time with high probability.")]
    QCMA,
    /// <summary>The quantum analog of IP.</summary>
    [Display(GroupName = "Quantum", Order = 9,
        Description = "Quantum Interactive Polynomial time: a polynomial-time quantum checker is convinced of a \"yes\" answer by exchanging a polynomial number of messages with one all-powerful quantum prover.")]
    QIP,
    /// <summary>
    /// The quantum analog of MIP. Named with a trailing <c>Star</c> rather than <c>*</c> because C# enum members must
    /// be valid identifiers.
    /// </summary>
    [Display(Name = "MIP*", GroupName = "Quantum", Order = 10,
        Description = "Multi-prover Interactive Proofs with entanglement: several all-powerful provers, who cannot talk to each other but share quantum entanglement, convince a polynomial-time checker of a \"yes\" answer by exchanging messages with it.")]
    MIPStar,
}
