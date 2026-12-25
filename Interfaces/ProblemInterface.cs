using System.Text.Json.Serialization;
using API.Interfaces.JSON_Objects;
using API.Interfaces.JSON_Objects.Graphs;

namespace API.Interfaces;

interface IProblem {
    string problemName { get; }
    // Link to information on the problem. [JsonIgnore] here only affects JSON written through an
    // IProblem-typed member (e.g. reductionFrom in /ProblemProvider/reduce), which never carried it;
    // /info serializes the concrete class, whose own property is unaffected.
    [JsonIgnore]
    string problemLink { get; }

    string formalDefinition { get; }
    string problemDefinition { get; }
    string inputDescription { get; }
    string outputDescription { get; }
    string source { get; }
    // Repo-relative path of the file declaring this class; see SourceFile.
    string sourceFile { get; }
    // Link to the formal citation in `source`. Optional (not every problem has one), so it defaults to "".
    // A default interface member is left out of /info, so a problem without one serializes as before;
    // [JsonIgnore] as for problemLink.
    [JsonIgnore]
    string sourceLink { get => ""; }
    string wikiName { get; }
    string defaultInstance { get; }
    // Credit for defaultInstance: where it came from (paper, textbook, dataset, or author). Optional, so it
    // defaults to ""; a default interface member is left out of /info, so a problem without one serializes
    // as before. [JsonIgnore] as for problemLink.
    [JsonIgnore]
    string instanceSource { get => ""; }
    string instance { get; }

    // Format descriptors consumed by /ProblemProvider/info. Each should be a
    // short descriptive sentence with an embedded concrete example so a
    // caller (LLM, GUI, or human) can construct a valid instance/certificate
    // without reading the verifier source. Defaults to "" on problems that
    // haven't been backfilled yet.
    string instanceFormat { get => ""; }
    string certificateFormat { get => ""; }

    // Declared, not derived. The Problems/<Folder>/ layout is a filing convention and is
    // wrong for at least a dozen problems; this is the source of truth. A tag set (Redux#1109): declare
    // every class the problem belongs to, e.g. ComplexityClass.NPHard | ComplexityClass.APXComplete, but only
    // the tightest of an implied pair and at most one of P, P-Complete, NP, NP-Complete and NP-Hard (see
    // ComplexityClass and Tags). The JSON lists them as complexityClasses; the single complexityClass field
    // is deprecated and holds the first of them.
    ComplexityClass complexityClass { get => ComplexityClass.Unclassified; }

    // Declared, not derived. Subject-matter category (Garey & Johnson's taxonomy) for
    // filtering/discovery, independent of complexityClass. A tag set: declare every category that
    // fits, e.g. ProblemType.GraphTheory | ProblemType.NetworkDesign (see Tags). The JSON lists them as
    // problemTypes; the single problemType field is deprecated and holds the first of them.
    ProblemType problemType { get => ProblemType.Unclassified; }

    // Declared, not derived (#616): Decision, Optimization, Counting, or more than one if the class supports them. Same
    // tag-set shape as problemType, but written only as the list problemVariants. [JsonIgnore] as for
    // problemLink, so JSON written through an IProblem-typed member doesn't gain a single field.
    [JsonIgnore]
    ProblemVariant problemVariant { get => ProblemVariant.Unclassified; }

    string[] contributors { get; }

    /// <summary>
    /// The sizes of this instance's parts, named as in the problem's instance grammar (see <see cref="SizeMeasure"/>),
    /// which the Big-O precheck evaluates a solver's <see cref="ISolver.timeComplexity"/> on (#843). The default reports
    /// none, so every solver of the problem is left to the time limit. A method, not a property, so /info and every
    /// other JSON written from a problem stay as they are.
    /// </summary>
    IReadOnlyList<SizeMeasure> SizeMeasures() => [];

    // A problem that implements IProblem<T, U, V> names its defaults itself. One that implements
    // plain IProblem gets them from [DefaultFor] on the solver/verifier/visualization classes, or a
    // placeholder for a kind with none, so a new problem compiles before those classes exist (#919).
    // Each problem object keeps its own: repeated access returns the same instances (see ProblemDefaults).
    ISolver defaultSolver { get => ProblemDefaults.Solver(this); }
    IVerifier defaultVerifier { get => ProblemDefaults.Verifier(this); }
    IVisualization defaultVisualization { get => ProblemDefaults.Visualization(this); }
}

interface IProblem<T, U, V> : IProblem where T : ISolver where U : IVerifier where V : IVisualization {
    new T defaultSolver { get; }
    ISolver IProblem.defaultSolver { get => defaultSolver; }
    new U defaultVerifier { get; }
    IVerifier IProblem.defaultVerifier { get => defaultVerifier; }
    new V defaultVisualization { get; }
    IVisualization IProblem.defaultVisualization { get => defaultVisualization; }
}

interface IGraphProblem : IProblem {
    Graph graph { get; }
}

interface IGraphProblem<T, U, V, W> : IProblem<T, U, V>, IGraphProblem where T : ISolver where U : IVerifier where V : IVisualization where W : Graph {
    new W graph { get; }
    Graph IGraphProblem.graph { get => graph; }
}
