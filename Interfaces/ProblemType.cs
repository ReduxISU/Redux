using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace API.Interfaces;

/// <summary>
/// The subject-matter category a problem belongs to, following Garey &amp; Johnson's
/// classic NP-completeness taxonomy (extended with <see cref="Miscellaneous"/> as the
/// catch-all for problems that predate or fall outside that taxonomy, e.g. the quantum
/// query-complexity promise problems). Declared, not derived — same convention as
/// <see cref="ComplexityClass"/>.
/// <para>
/// A tag set (#914): a problem declares every member that fits, joined with <c>|</c>, in any order. The
/// values are powers of two in declared order; the API lists them in that order as <c>problemTypes</c>, and the
/// deprecated single <c>problemType</c> field holds the first of them. See <see cref="Tags"/>.
/// </para>
/// <para>
/// Each member's label and meaning are in its <c>[Display]</c> attribute (see <see cref="TagVocabulary"/>);
/// a member's summary adds only what a developer needs beyond that.
/// </para>
/// </summary>
[Flags]
[JsonConverter(typeof(TagJsonConverter<ProblemType>))]
public enum ProblemType {
    /// <summary>No problem type has been declared for this problem yet.</summary>
    Unclassified = 0,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Description = "Problems about the structure of a graph, such as covering, coloring, matching or ordering its vertices and edges.")]
    GraphTheory = 1 << 0,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Description = "Designing or analyzing a network, such as spanning trees, cuts and connectivity, routing, or flow.")]
    NetworkDesign = 1 << 1,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Name = "Sets and Partitions", Description = "Partitioning, covering or matching the elements of a set or of a family of sets.")]
    SetsAndPartitions = 1 << 2,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Name = "Storage and Retrieval", Description = "Storing, compressing or comparing data, such as strings and files.")]
    StorageAndRetrieval = 1 << 3,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Name = "Sequencing and Scheduling", Description = "Ordering or scheduling tasks or jobs over time or across limited resources.")]
    SequencingAndScheduling = 1 << 4,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Description = "Finding the best value of a goal under constraints, such as linear and integer programming.")]
    MathematicalProgramming = 1 << 5,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Name = "Algebra and Number Theory", Description = "Numeric and algebraic problems, such as factoring numbers and modular arithmetic.")]
    AlgebraAndNumberTheory = 1 << 6,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Name = "Games and Puzzles", Description = "Games and puzzles, such as Sudoku or placing queens on a chessboard.")]
    GamesAndPuzzles = 1 << 7,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Description = "Problems about Boolean formulas, such as satisfiability (SAT).")]
    Logic = 1 << 8,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Name = "Automata and Languages", Description = "Problems about formal languages and automata, such as whether a machine accepts a string.")]
    AutomataAndLanguages = 1 << 9,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Description = "Problems from compiling and optimizing programs, such as register allocation and code generation.")]
    ProgramOptimization = 1 << 10,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Description = "Problems about points, lines and shapes, such as the convex hull or the closest pair of points.")]
    ComputationalGeometry = 1 << 11,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Description = "Fits no other category, including problems from outside this classic taxonomy, such as the quantum promise problems.")]
    Miscellaneous = 1 << 12,
}
