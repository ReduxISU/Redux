using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace API.Interfaces;

/// <summary>
/// The computational complexity classes a problem is declared to belong to. Declared,
/// not derived: the <c>Problems/&lt;Folder&gt;/</c> on-disk layout is a filing
/// convention only, and <c>Problems/NPComplete/</c> misfiles at least twelve of its
/// entries (e.g. six actually-P problems, one NP-intermediate problem, and five
/// quantum-complexity problems that aren't classical-hierarchy citizens at all).
/// This enum is the source of truth instead. A "-Complete" member implies the class it
/// completes, so consumers filtering on membership must count it as a match: NP-Complete
/// onto NP (see the doc comment on <see cref="NP"/>), P-Complete onto P, co-NP-Complete
/// onto co-NP, #P-Complete onto #P and APX-Complete onto APX. No other pair implies another.
/// <para>
/// A tag set (Redux#1109, like <see cref="SolverType"/>; see <see cref="Tags"/>): a problem declares every class
/// it belongs to, joined with <c>|</c>, e.g. <c>ComplexityClass.NPHard | ComplexityClass.APXComplete</c> for
/// minimum vertex cover. Declare only the tightest class of each implied pair (NP-Complete, not NP-Complete and NP),
/// and at most one of P, P-Complete, NP, NP-Complete and NP-Hard, since any two of those are redundant or
/// contradictory. NP and co-NP together are fine (NP ∩ co-NP, e.g. integer factorization).
/// ComplexityClass_Tests checks each problem's set. The API lists the classes in display order (<c>Display.Order</c>,
/// below) as <c>complexityClasses</c>, and the deprecated single <c>complexityClass</c> field holds the first of them;
/// the P/NP classes come first in that order, so that field shows the P/NP class (<c>NPHard</c> for the example above,
/// <c>PComplete</c> for <c>PComplete | BQP</c>, though BQP has the lower bit).
/// </para>
/// <para>
/// The quantum members (<see cref="BQP"/>, <see cref="EQP"/>, <see cref="QMA"/>,
/// <see cref="QCMA"/>, <see cref="QIP"/>, <see cref="MIPStar"/>) are a second,
/// incomparable hierarchy in the same enum rather than a separate field: nothing here
/// implies membership across the two families. Reduction-validity checks against the
/// classical P/NP hierarchy compare only each endpoint's P/NP class and skip a problem
/// that has none, such as one declaring only a quantum class — see
/// <c>ReductionValidity_Tests.Rank</c> (redux-tests/Metadata).
/// </para>
/// <para>
/// Each member's label, meaning and group (Classical or Quantum) are in its <c>[Display]</c> attribute (see
/// <see cref="TagVocabulary"/>); a member's summary adds only what a developer needs beyond that. Display order is
/// <c>Display.Order</c>, not value order: P, P-Complete, NP, NP-Complete, NP-Hard, co-NP, co-NP-Complete, BPP, #P,
/// #P-Complete, APX, APX-Complete, then the quantum classes from EQP up to MIP* (Redux_Frontend#288). The values
/// are bits in declared order, as <see cref="Tags"/> requires, and a new member takes the next bit at the end, so
/// <c>Order</c> gives the display order without a second list. The groups name the kind of machine:
/// every class that runs on an ordinary computer, randomized, counting and approximation ones included, is
/// Classical. A new kind of question gets a new member, not a new group.
/// </para>
/// </summary>
[Flags]
[JsonConverter(typeof(TagJsonConverter<ComplexityClass>))]
public enum ComplexityClass {
    /// <summary>No complexity class has been declared for this problem yet.</summary>
    Unclassified = 0,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(GroupName = "Classical", Order = 1,
        Description = "Can be solved in polynomial time: the work grows at most like a fixed power of the input size.")]
    P = 1 << 0,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Name = "NP-Complete", GroupName = "Classical", Order = 4,
        Description = "In NP, and every problem in NP reduces to it in polynomial time, which makes it one of the hardest problems in NP.")]
    NPComplete = 1 << 1,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Name = "NP-Hard", GroupName = "Classical", Order = 5,
        Description = "At least as hard as every problem in NP: every NP problem reduces to it in polynomial time. Unlike NP-Complete, it need not be in NP itself (an optimization problem, for example).")]
    NPHard = 1 << 2,
    /// <summary>
    /// Every <see cref="NPComplete"/> problem is in NP too, by definition, so consumers filtering "is this in NP?"
    /// should treat NPComplete as a match rather than testing this value for exact equality.
    /// </summary>
    [Display(GroupName = "Classical", Order = 3,
        Description = "A proposed solution can be checked in polynomial time. This tag marks problems in NP that are not known to be in P or to be NP-Complete (integer factorization, for example).")]
    NP = 1 << 3,
    /// <summary>
    /// The quantum analog of BPP; the error bound is typically amplified to at most 1/3 by repetition.
    /// Simon's problem and Grover/UNSTRUCTUREDSEARCH belong here — both need repeated
    /// sampling or tuned iteration counts to drive their error probability down, so
    /// neither succeeds with certainty on a single run.
    /// </summary>
    [Display(GroupName = "Quantum", Order = 14,
        Description = "Bounded-error Quantum Polynomial time: solvable by a quantum computer in polynomial time, with a small chance of error on every input.")]
    BQP = 1 << 4,
    /// <summary>
    /// Deutsch, Deutsch-Jozsa, and Bernstein-Vazirani belong here:
    /// each solves its promise problem with a single oracle query and no failure
    /// probability, the textbook examples of EQP separating from classical P in the
    /// query-complexity model.
    /// </summary>
    [Display(GroupName = "Quantum", Order = 13,
        Description = "Exact Quantum Polynomial time: solvable by a quantum computer in polynomial time with no chance of error. The quantum analog of P.")]
    EQP = 1 << 5,
    /// <summary>
    /// The quantum analog of MA as well. A "no" instance has no witness the verifier accepts with more than small
    /// probability.
    /// </summary>
    [Display(GroupName = "Quantum", Order = 16,
        Description = "Quantum Merlin-Arthur, the quantum analog of NP: a \"yes\" answer has a short quantum proof that a quantum computer can check in polynomial time with high probability.")]
    QMA = 1 << 6,
    /// <summary>Like <see cref="QMA"/>, but Merlin's witness is classical bits rather than a quantum state.</summary>
    [Display(GroupName = "Quantum", Order = 15,
        Description = "Quantum Classical Merlin-Arthur: a \"yes\" answer has a short proof, made of ordinary bits, that a quantum computer can check in polynomial time with high probability.")]
    QCMA = 1 << 7,
    /// <summary>The quantum analog of IP.</summary>
    [Display(GroupName = "Quantum", Order = 17,
        Description = "Quantum Interactive Polynomial time: a polynomial-time quantum checker is convinced of a \"yes\" answer by exchanging a polynomial number of messages with one all-powerful quantum prover.")]
    QIP = 1 << 8,
    /// <summary>
    /// The quantum analog of MIP. Named with a trailing <c>Star</c> rather than <c>*</c> because C# enum members must
    /// be valid identifiers.
    /// </summary>
    [Display(Name = "MIP*", GroupName = "Quantum", Order = 18,
        Description = "Multi-prover Interactive Proofs with entanglement: several all-powerful provers, who cannot talk to each other but share quantum entanglement, convince a polynomial-time checker of a \"yes\" answer by exchanging messages with it.")]
    MIPStar = 1 << 9,
    /// <summary>
    /// Implies <see cref="P"/>. "Reduces" here means a log-space reduction, since every problem in P reduces to every
    /// other one under polynomial-time reductions. The circuit value problem and Horn-SAT are the textbook examples.
    /// </summary>
    [Display(Name = "P-Complete", GroupName = "Classical", Order = 2,
        Description = "In P, and every problem in P reduces to it using very little memory, which makes it one of the hardest problems in P to speed up by splitting the work across many processors.")]
    PComplete = 1 << 10,
    /// <summary>
    /// Every <see cref="CoNPComplete"/> problem is in co-NP too, so a "is this in co-NP?" filter should count it as a
    /// match, the same way <see cref="NP"/> treats <see cref="NPComplete"/>.
    /// </summary>
    [Display(Name = "co-NP", GroupName = "Classical", Order = 6,
        Description = "A \"no\" answer has a short proof that can be checked in polynomial time: the mirror image of NP. This tag marks problems in co-NP that are not known to be in P or to be co-NP-Complete.")]
    CoNP = 1 << 11,
    /// <summary>Implies <see cref="CoNP"/>.</summary>
    [Display(Name = "co-NP-Complete", GroupName = "Classical", Order = 7,
        Description = "In co-NP, and every problem in co-NP reduces to it in polynomial time. Deciding that a formula has no satisfying assignment at all (unsatisfiability) is the classic example.")]
    CoNPComplete = 1 << 12,
    /// <summary>
    /// <see cref="P"/> is inside BPP, so declare BPP only for a problem with a randomized polynomial-time algorithm and
    /// no known deterministic one, such as polynomial identity testing. Primality is <see cref="P"/> (AKS, 2002) even
    /// though Miller-Rabin is randomized: the algorithm is a <see cref="SolverType.Stochastic"/> solver, while the class
    /// belongs to the problem.
    /// </summary>
    [Display(GroupName = "Classical", Order = 8,
        Description = "Bounded-error Probabilistic Polynomial time: solvable in polynomial time by an algorithm that makes random choices and is right with probability at least 2/3 on every input. Running it again and taking the majority answer makes errors as rare as you like.")]
    BPP = 1 << 13,
    /// <summary>
    /// Named <c>SharpP</c> because C# enum members must be valid identifiers. A counting problem is neither a decision
    /// nor an optimization problem, so it will also need a counting <see cref="ProblemVariant"/> (see Redux#1109).
    /// Every <see cref="SharpPComplete"/> problem is in #P too.
    /// </summary>
    [Display(Name = "#P", GroupName = "Classical", Order = 9,
        Description = "Asks how many solutions an NP problem has (\"how many satisfying assignments are there?\"), not just whether one exists. This tag marks counting problems that are not known to be #P-Complete.")]
    SharpP = 1 << 14,
    /// <summary>Implies <see cref="SharpP"/>.</summary>
    [Display(Name = "#P-Complete", GroupName = "Classical", Order = 10,
        Description = "In #P, and every problem in #P reduces to it in polynomial time. Counting the satisfying assignments of a formula (#SAT) and counting the perfect matchings of a bipartite graph are classic examples.")]
    SharpPComplete = 1 << 15,
    /// <summary>
    /// About how well a problem can be approximated, not how hard it is to solve exactly, so an APX problem is usually
    /// <see cref="NPHard"/> as well: declare it together with that class, e.g.
    /// <c>ComplexityClass.NPHard | ComplexityClass.APXComplete</c>, rather than instead of it. Every APX-Complete
    /// problem is in APX too, so declare only one of the two.
    /// </summary>
    [Display(GroupName = "Classical", Order = 11,
        Description = "An optimization problem with a polynomial-time algorithm whose answer is always within a fixed factor of the best one (for example, never more than twice the best).")]
    APX = 1 << 16,
    /// <summary>Implies <see cref="APX"/>. Reductions here are approximation-preserving (PTAS reductions).</summary>
    [Display(Name = "APX-Complete", GroupName = "Classical", Order = 12,
        Description = "In APX, and every problem in APX reduces to it in a way that preserves how close an answer is to the best, so unless P = NP no polynomial-time algorithm can get as close to the best answer as you like. Minimum vertex cover and Max-3SAT are examples.")]
    APXComplete = 1 << 17,
}
