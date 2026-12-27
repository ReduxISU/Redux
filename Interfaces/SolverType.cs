using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace API.Interfaces;

/// <summary>
/// The algorithmic style a solver uses to produce (or attempt to produce) a solution.
/// Declared, not derived — nobody statically infers this from the solver's code, a
/// human reads <c>solve()</c>'s strategy and declares it here. Same "declared, not
/// derived" convention as <see cref="ComplexityClass"/>, <see cref="VisualizationType"/>,
/// and <see cref="ReductionCost"/>.
/// <para>
/// A tag set (#914): a solver declares every member that fits, joined with <c>|</c>, in any order. The
/// values are powers of two in declared order; the API lists them in that order as <c>solverTypes</c>, and the
/// deprecated single <c>solverType</c> field holds the first of them. See <see cref="Tags"/>.
/// </para>
/// <para>
/// Each member's label and meaning are in its <c>[Display]</c> attribute (see <see cref="TagVocabulary"/>);
/// a member's summary adds only what a developer needs beyond that.
/// </para>
/// </summary>
[Flags]
[JsonConverter(typeof(TagJsonConverter<SolverType>))]
public enum SolverType {
    /// <summary>No solver type has been declared for this solver yet.</summary>
    Unclassified = 0,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Description = "Tries every possible candidate solution, one by one, without skipping any.")]
    BruteForce = 1 << 0,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Description = "Builds a solution one step at a time, always taking the choice that looks best right now and never undoing it.")]
    Greedy = 1 << 1,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Description = "Splits the problem into overlapping smaller subproblems, solves each one once, and stores the answers in a table to build up the full solution.")]
    DynamicProgramming = 1 << 2,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Description = "Runs in polynomial time and returns a solution proven to be within a guaranteed factor of the best one.")]
    Approximation = 1 << 3,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Description = "Follows a rule of thumb that tends to work well in practice, with no guarantee on how good the answer is or how long it takes in the worst case.")]
    Heuristic = 1 << 4,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Name = "Divide and Conquer", Description = "Splits the problem into smaller independent pieces, solves each one recursively, and combines their answers.")]
    DivideAndConquer = 1 << 5,
    /// <summary>Delegates to the external quantum-simulator service.</summary>
    [Display(Description = "Solves the problem with a quantum algorithm, run on a quantum computer simulator.")]
    Quantum = 1 << 6,
    /// <summary>Distinct from <see cref="BruteForce"/> because it does not enumerate the entire candidate space, and distinct from <see cref="Backtracking"/> because it does not prune the search space.</summary>
    [Display(Description = "Reads the input step by step and moves between states according to fixed rules, like an automaton, until it reaches a final state.")]
    StateTransition = 1 << 7,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Name = "Breadth-First Search", Description = "Explores candidates level by level, visiting everything one step away before anything two steps away.")]
    BreadthFirstSearch = 1 << 8,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Name = "Depth-First Search", Description = "Explores candidates by following one path as deep as it goes before backing up to try the next one.")]
    DepthFirstSearch = 1 << 9,
    /// <summary>
    /// Covers branch-and-bound, dancing-links/Algorithm X and constraint backtracking. Distinct from
    /// <see cref="BruteForce"/> specifically because these prune the search space and brute force does not.
    /// </summary>
    [Display(Description = "Searches for an exact answer, but abandons a partial solution as soon as it cannot lead to a valid or better answer.")]
    Backtracking = 1 << 10,
    /// <summary>
    /// For example the explicit mod-12 N-Queens placement. Distinct from <see cref="Greedy"/> because there are no
    /// per-step candidate choices to make, and from <see cref="Backtracking"/> because nothing is ever tried and undone.
    /// </summary>
    [Display(Description = "Builds a valid solution directly from a formula or fixed rule, without searching or trying alternatives.")]
    Constructive = 1 << 11,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Description = "Makes random choices, so different runs can give different answers or take different amounts of time.")]
    Stochastic = 1 << 12,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Description = "Solves a hard problem exactly in time that is polynomial in the input size and exponential only in some small parameter of the input, such as the size of the answer.")]
    Parameterized = 1 << 13,
    /// <summary>
    /// A top-down way of solving overlapping subproblems (#1011): no table order has to be designed, since the
    /// recursion visits only the subproblems it needs. A memoized dynamic program declares both this and
    /// <see cref="DynamicProgramming"/>; memoization also combines with other strategies, such as <see cref="Backtracking"/>.
    /// </summary>
    [Display(Description = "Solves the problem recursively, and remembers the answer to each smaller subproblem the first time it is worked out, so no subproblem is solved twice.")]
    Memoization = 1 << 14
}
