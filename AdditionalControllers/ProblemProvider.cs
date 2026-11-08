using Microsoft.AspNetCore.Mvc;
using System.Text.Json;
using API.Interfaces;
using API.Interfaces.Steps;
using API.Interfaces.JSON_Objects.Graphs;
using Microsoft.AspNetCore.Mvc.Diagnostics;
using API.Interfaces.Tools;
using API.Interfaces.JSON_Objects;
using API.Tools;
using Antlr4.Runtime;
using API.Tools.ApiParameters;
using System.Dynamic;

/// <summary>
/// Core controller for Problems.
/// </summary>
[ApiController]
[Route("[controller]")]
[Tags("Problem Provider")]
public partial class ProblemProvider : ControllerBase {
    /// <summary>
    /// The older configuration key for the time budget of a solve that records steps for a picture (#885). The one
    /// limit for every compute request is now <see cref="ComputeLimits.TimeLimitKey"/>; this key, when it is set
    /// explicitly, still decides the visualize limit, so a deployment that set it keeps what it chose.
    /// </summary>
    public const string SolveTimeLimitKey = "Visualization:SolveTimeLimitSeconds";
    /// <summary>The budget used when neither key is set.</summary>
    public const double DefaultSolveTimeLimitSeconds = ComputeLimits.DefaultTimeLimitSeconds;

    private readonly IConfiguration? _configuration;
    private readonly ILogger<ProblemProvider>? _logger;

    /// <summary>
    /// Creates the controller; <paramref name="configuration"/> supplies the solve time limit, <paramref name="logger"/>
    /// records server-side failures (such as a solver answer the backward map cannot read).
    /// </summary>
    public ProblemProvider(IConfiguration? configuration = null, ILogger<ProblemProvider>? logger = null) {
        _configuration = configuration;
        _logger = logger;
    }

    /// <summary>
    /// The time budget for the visualize endpoint: <see cref="SolveTimeLimitKey"/> when it is set, else
    /// <see cref="ComputeLimits.TimeLimitKey"/> (seconds, default <see cref="DefaultSolveTimeLimitSeconds"/>). Zero or
    /// less means no limit. See <see cref="ISolver.Run"/> for how a solver is stopped.
    /// </summary>
    private TimeSpan? SolveTimeLimit {
        get {
            double? old = _configuration?.GetValue<double?>(SolveTimeLimitKey);
            return old is { } seconds ? ComputeLimits.FromSeconds(seconds) : ComputeLimit;
        }
    }

    /// <summary>The time limit of every other compute request, from <see cref="ComputeLimits.TimeLimitKey"/>.</summary>
    private TimeSpan? ComputeLimit => ComputeLimits.TimeLimit(_configuration);

    /// <summary>
    /// <see cref="ComputeLimits.WithBackstop{T}"/> with this request's slot in the cap on jobs running at once (#936), so
    /// work the backstop gives up on keeps the slot until it finishes.
    /// </summary>
    private Task<(bool Finished, T? Result)> Backstop<T>(Func<T> work, TimeSpan? backstop) =>
        ComputeLimits.WithBackstop(work, backstop, HttpContext?.Items[ComputeJob.ItemKey] as ComputeJob);

    /// <summary>The backstop for a request whose solver stops itself at <paramref name="limit"/> (see <see cref="ComputeLimits.SolverBackstopGrace"/>).</summary>
    private static TimeSpan? SolverBackstop(TimeSpan? limit) => limit is { } l ? l + ComputeLimits.SolverBackstopGrace : null;

    /// <summary>HTTP 422 with the <c>time_limit</c> body (#935); see <see cref="ComputeLimits.TimeLimitBody"/>.</summary>
    private IActionResult TimeLimitError(string job, TimeSpan limit, string detail, string hint, IReadOnlyDictionary<string, object?>? context = null) =>
        UnprocessableEntity(ComputeLimits.TimeLimitBody(job, limit, detail, hint, context));

    /// <summary>The time-limit error of a solve, naming the solver, its problem and the problem's other solvers.</summary>
    private IActionResult SolveTimeLimitError(string job, Type solverType, TimeSpan limit, string detail) {
        Type? problemType = ProblemTypeOf(solverType, typeof(ISolver<>));
        var others = problemType == null ? new List<string>() : Solvers.Values
            .Where(t => t != solverType && ProblemTypeOf(t, typeof(ISolver<>)) == problemType)
            .Select(t => t.Name).OrderBy(n => n, StringComparer.Ordinal).ToList();
        string? problemName = null;
        try { problemName = problemType == null ? null : (Activator.CreateInstance(problemType) as IProblem)?.problemName; } catch { /* unnamed */ }
        string hint = others.Count > 0
            ? $"Try a smaller instance, or a faster solver for this problem: {string.Join(", ", others)}."
            : "Try a smaller instance.";
        return TimeLimitError(job, limit, detail, hint, new Dictionary<string, object?> {
            ["solver"] = solverType.Name,
            ["problem"] = problemName,
            ["options"] = others,
        });
    }

    /// <summary>The time-limit error of a reduction (or a chain of them, separated by dashes).</summary>
    private IActionResult ReductionTimeLimitError(TimeSpan limit, string reduction) =>
        TimeLimitError("reduction", limit, ComputeLimits.BackstopDetail, "Try a smaller instance.",
            new Dictionary<string, object?> { ["reduction"] = reduction });

    // Buckets every loaded type into its marker-interface dictionary in a single pass over
    // AppDomain.GetAssemblies().SelectMany(GetTypes()) instead of one full assembly scan per
    // dictionary. .Add (not the indexer) preserves the original ToDictionary behavior of
    // throwing on a duplicate lowercased type name within the same bucket.
    private static (
        Dictionary<string, Type> Problems,
        Dictionary<string, Type> Verifiers,
        Dictionary<string, Type> Solvers,
        Dictionary<string, Type> Visualizers,
        Dictionary<string, Type> Reductions
    ) ScanTypes() {
        Dictionary<string, Type> problems = new();
        Dictionary<string, Type> verifiers = new();
        Dictionary<string, Type> solvers = new();
        Dictionary<string, Type> visualizers = new();
        Dictionary<string, Type> reductions = new();

        foreach (Type type in AppDomain.CurrentDomain.GetAssemblies().SelectMany(s => s.GetTypes())) {
            if (!type.IsClass) continue;
            string key = type.Name.ToLower();

            if (typeof(IProblem).IsAssignableFrom(type)) problems.Add(key, type);
            if (typeof(IVerifier).IsAssignableFrom(type)) verifiers.Add(key, type);
            if (typeof(ISolver).IsAssignableFrom(type)) solvers.Add(key, type);
            if (typeof(IVisualization).IsAssignableFrom(type)) visualizers.Add(key, type);
            if (typeof(IReduction).IsAssignableFrom(type)) reductions.Add(key, type);
        }

        return (problems, verifiers, solvers, visualizers, reductions);
    }

    private static readonly (
        Dictionary<string, Type> Problems,
        Dictionary<string, Type> Verifiers,
        Dictionary<string, Type> Solvers,
        Dictionary<string, Type> Visualizers,
        Dictionary<string, Type> Reductions
    ) _typeMaps = ScanTypes();

    /// <summary>A dictionary of all of the problems mapped to their C# type.</summary>
    public static readonly Dictionary<string, Type> Problems = _typeMaps.Problems;

    /// <summary>A dictionary of all of the graph problems in Redux mapped to their C# type.</summary>
    public static readonly Dictionary<string, Type> GraphProblems = Problems.Where(p => typeof(IGraphProblem).IsAssignableFrom(p.Value)).ToDictionary(x => x.Key, x => x.Value);

    /// <summary>A dictionary of all verifiers in Redux mapped to their C# type.</summary>
    public static readonly Dictionary<string, Type> Verifiers = _typeMaps.Verifiers;

    /// <summary>A dictionary of all solvers in Redux mapped to their C# type.</summary>
    public static readonly Dictionary<string, Type> Solvers = _typeMaps.Solvers;

    /// <summary>A dictionary of all visualizers in Redux mapped to their C# type.</summary>
    public static readonly Dictionary<string, Type> Visualizers = _typeMaps.Visualizers;

    /// <summary>A dictionary of all reductions in Redux mapped to their C# type.</summary>
    public static readonly Dictionary<string, Type> Reductions = _typeMaps.Reductions;

    /// <summary>A dictionary of all problems, verifiers, solvers, visualizers and reductions in Redux mapped to their C# type.</summary>
    public static readonly Dictionary<string, Type> Interfaces = (new[] { Problems, Verifiers, Solvers, Visualizers, Reductions }).SelectMany(d => d).ToDictionary(x => x.Key, x => x.Value);

    /// <summary>
    /// Serializer options for the <c>info</c> and <c>problemInstance</c> endpoints, which reflect over an
    /// arbitrary problem/interface object. <see cref="JsonSerializerOptions.IncludeFields"/> is enabled so that
    /// public fields (e.g. <c>ARCSET.K</c>, the <c>UtilCollectionGraph.Nodes</c>/<c>Edges</c> fields) are emitted,
    /// matching the previous Newtonsoft.Json output which serialized public fields by default. Also writes the
    /// defaults a plain-IProblem problem inherits (<see cref="ProblemDefaultsJson"/>) and the tag lists
    /// (<see cref="TagListJson"/>).
    /// </summary>
    private static readonly JsonSerializerOptions ReflectedObjectJsonOptions =
        TagListJson.Apply(ProblemDefaultsJson.Apply(new() {
            IncludeFields = true,
            // Every visualization also says which picture type it serves under format=frames (#841).
            TypeInfoResolver = PictureTypes.Resolver(),
        }));

    // The reduce endpoint's options, one object so GuiView.Options makes its copy once. No IncludeFields and no
    // ProblemDefaultsJson (the reduction is written through IReduction, as it always was), but the tag lists, as
    // every response that carries a tag has them beside its single field.
    private static readonly JsonSerializerOptions ReduceJsonOptions = TagListJson.Apply(new() { WriteIndented = true });

#pragma warning disable CS8603 // Possible null reference return.
    static IProblem Problem(string name) {
        return Activator.CreateInstance(Problems[name.ToLower()]) as IProblem; // guaranteed success by `IsAssignableFrom`
    }

    static IProblem ProblemInstance(string name, string instance) {
        return ParseGuard.CreateProblem(Problems[name.ToLower()], instance);
    }

    static IGraphProblem GraphProblem(string name, string instance) {
        return (IGraphProblem)ParseGuard.CreateProblem(GraphProblems[name.ToLower()], instance);
    }

    static IVerifier Verifier(string name) {
        return Activator.CreateInstance(Verifiers[name.ToLower()]) as IVerifier; // guaranteed success by `IsAssignableFrom`
    }

    static ISolver Solver(string name) {
        return Activator.CreateInstance(Solvers[name.ToLower()]) as ISolver; // guaranteed success by `IsAssignableFrom`
    }

    static IVisualization Visualization(string name) {
        return Activator.CreateInstance(Visualizers[name.ToLower()]) as IVisualization;
    }

    // A reduction's constructor parses the source-problem instance and then runs the reduction, so
    // a failure there is not necessarily bad input. When the constructor throws anything other than
    // a parse exception, re-parse the instance with the source problem's own constructor: if that
    // fails the input was malformed (ReductionInputException -> 400); if it succeeds the failure is
    // inside the reduction itself and propagates unchanged.
    static IReduction Reduction(string name, string instance) => Reduction(name, instance, null);

    // rec, when given, is passed to the constructor that records the construction (IRecordedReduction); the caller has
    // checked the reduction has one.
    static IReduction Reduction(string name, string instance, StepRecorder<BuildDelta>? rec) {
        Type type = Reductions[name.ToLower()];
        try {
            object[] args = rec == null ? [instance] : [instance, rec];
            return (IReduction)Activator.CreateInstance(type, args)!;
        } catch (Exception ex) when (ex is not OutOfMemoryException && !IsParseError(ex)) {
            IReduction? template = null;
            try { template = Activator.CreateInstance(type) as IReduction; } catch { /* no default instance to describe */ }
            if (template != null) {
                try {
                    ParseGuard.CreateProblem(template.reductionFrom.GetType(), instance);
                } catch (ProblemParseException parseFailure) {
                    throw new ReductionInputException(template, instance, template.reductionFrom.instanceFormat, parseFailure.Message, parseFailure);
                }
            }
            throw;
        }
    }

    // mapSolutions parses the certificate and maps it in one method, so parsing cannot be guarded on
    // its own; only the exception types malformed text produces are translated (see ParseGuard).
    static string MapSolutions(IReduction red, string solution) {
        try {
            return red.mapSolutions(solution);
        } catch (Exception ex) when (ParseGuard.IsCertificateParseFailure(ex)) {
            throw new ReductionInputException(red, solution, red.reductionFrom.certificateFormat, ex.Message, ex);
        }
    }

    /// <summary>
    /// The reduction built from <paramref name="instance"/> and the construction steps recorded while it was built, so the
    /// one build gives both: the steps describe the very target and gadgets the reduction holds. Steps are null when the
    /// reduction records none. A recorded reduction without the recording constructor (see <see cref="IRecordedReduction{T, U}"/>)
    /// falls back to <see cref="IReduction.BuildRun"/>, which builds a second time.
    /// </summary>
    internal static (IReduction Reduction, IReadOnlyList<SolverStep<BuildDelta>>? Steps) RecordedReduction(string name, string instance) {
        Type type = Reductions[name.ToLower()];
        if (type.GetConstructor([typeof(string), typeof(StepRecorder<BuildDelta>)]) == null) {
            IReduction plain = Reduction(name, instance);
            return (plain, plain.hasBuildSteps() ? plain.BuildRun(true)!.Steps : null);
        }
        // Every step is recorded (no cap) and the ones past the usual cap are folded into one, as BuildRun does.
        var rec = new StepRecorder<BuildDelta>(cap: int.MaxValue);
        IReduction red = Reduction(name, instance, rec);
        return (red, ConstructionSteps.Limit(rec.Steps));
    }

    // The backward map reads B's answer, so malformed text is reported against B's certificate format
    // (and B's name), not A's. Same translation as MapSolutions above.
    static SolveRun MapSolutionsBack(IReduction red, string solution, bool withSteps) {
        try {
            return red.MapBackRun(solution, withSteps)!;
        } catch (Exception ex) when (ParseGuard.IsCertificateParseFailure(ex)) {
            throw new ReductionInputException(red, solution, red.reductionTo.certificateFormat, ex.Message, ex, red.reductionTo.problemName);
        }
    }

    static IReduction Reduction(string name) {
        return Activator.CreateInstance(Reductions[name.ToLower()]) as IReduction;
    }

#pragma warning restore CS8603 // Possible null reference return.

    /// <summary>
    /// Takes a problem instance, a solution certificate, and returns if that is a correct solution
    /// </summary>
    /// <param name="verifier" example = "cliqueverifier">the verifier to use</param>
    /// <param name="verify">The certificate and problem instance</param>
    /// <returns>true or false</returns>
    [ProducesResponseType(typeof(bool), 200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(422)]
    [HttpPost("verify")]
    [ComputeJob]
    public async Task<IActionResult> verify(string verifier, [FromBody] Verify verify) {
        try {
            // Verifiers have no time checks of their own, so the backstop is the limit itself (see ComputeLimits).
            TimeSpan? limit = ComputeLimit;
            var (finished, verdict) = await Backstop(
                () => Verifier(verifier).verify(verify.ProblemInstance, verify.Certificate), limit);
            if (!finished)
                return TimeLimitError("verification", limit!.Value, ComputeLimits.BackstopDetail,
                    "Try a smaller instance or a shorter certificate.", new Dictionary<string, object?> { ["verifier"] = verifier });
            string result = JsonSerializer.Serialize(
                verdict.ToString(),
                new JsonSerializerOptions { WriteIndented = true }
            );
            return Content(result, "application/json");
        } catch (ProblemParseException ex) {
            return BadRequest(ParseErrorBody("instance_parse_error", ex.ProblemName,
                LookupInstanceFormat(ex.ProblemName), ex.Received, ex.Message));
        } catch (CertificateParseException ex) {
            return BadRequest(ParseErrorBody("certificate_parse_error", ex.Problem.problemName,
                ex.Problem.certificateFormat, ex.Received, ex.Message));
        } catch (API.DummyClasses.NoVerifierException ex) {
            return BadRequest(new { error = "no_verifier", received = verifier, detail = ex.Message });
        } catch (ExactSearchLimitExceededException ex) {
            return ExactSearchLimitError(ex);
        }
    }

    private static object ParseErrorBody(string error, string problemName, string expected, string received, string detail) {
        return new {
            error,
            problem = problemName,
            expected,
            received,
            detail
        };
    }

    // --- Parse-error handling shared across endpoints -----------------------
    // Reflective construction (Activator.CreateInstance) wraps constructor
    // exceptions in TargetInvocationException; direct calls (e.g. mapSolutions,
    // verify) throw the parse exception unwrapped. Unwrap normalizes both so
    // callers can pattern-match on the real exception type.
    private static Exception Unwrap(Exception ex) =>
        ex is System.Reflection.TargetInvocationException { InnerException: { } inner } ? inner : ex;

    /// <summary>True when <paramref name="ex"/> (once unwrapped) is a parse error we translate to HTTP 400.</summary>
    private static bool IsParseError(Exception ex) =>
        Unwrap(ex) is ProblemParseException or ReductionInputException or CertificateParseException;

    private static bool IsExactSearchLimitError(Exception ex) =>
        Unwrap(ex) is ExactSearchLimitExceededException;

    private IActionResult ExactSearchLimitError(Exception ex) {
        var limit = (ExactSearchLimitExceededException)Unwrap(ex);
        return BadRequest(new {
            error = "exact_search_limit_exceeded",
            variableCount = limit.VariableCount,
            maxVariables = limit.MaxVariables,
            detail = limit.Message
        });
    }

    /// <summary>Maps a parse exception to a 400 BadRequest with the matching structured body.</summary>
    private IActionResult ParseError(Exception ex) => Unwrap(ex) switch {
        ProblemParseException p => BadRequest(ParseErrorBody("instance_parse_error", p.ProblemName,
                                           LookupInstanceFormat(p.ProblemName), p.Received, p.Message)),
        ReductionInputException r => BadRequest(ReductionParseErrorBody("reduction_input_parse_error",
                                           r.Reduction, r.ExpectedFormat, r.Received, r.Message, r.ProblemName)),
        CertificateParseException c => BadRequest(ParseErrorBody("certificate_parse_error",
                                           c.Problem.problemName, c.Problem.certificateFormat, c.Received, c.Message)),
        _ => throw ex,
    };

    private static string LookupInstanceFormat(string problemName) {
        // problemName may be either the class name (Problems key) or the
        // friendly problemName property — scan both. Error path: O(N) is fine.
        if (Problems.TryGetValue(problemName.ToLower(), out var type)) {
            try { return (Activator.CreateInstance(type) as IProblem)?.instanceFormat ?? ""; } catch { /* fall through */ }
        }
        foreach (var kv in Problems) {
            try {
                if (Activator.CreateInstance(kv.Value) is IProblem p
                    && string.Equals(p.problemName, problemName, StringComparison.OrdinalIgnoreCase)) {
                    return p.instanceFormat;
                }
            } catch { /* skip */ }
        }
        return "";
    }

    /// <summary>
    /// Takes a problem instance and a solver and returns the solution
    /// </summary>
    /// <param name="solver" example = "Sat3BacktrackingSolver">The solver to use</param>
    /// <param name="problemInstance" example = "(x1 | !x2 | x3) &amp; (!x1 | x3 | x1) &amp; (x2 | !x3 | x1)">The instance of the problem to solve</param>
    /// <returns>solution certificate</returns>
    [HttpPost("solve")]
    [ComputeJob]
    [ProducesResponseType(400)]
    [ProducesResponseType(422)]
    public async Task<IActionResult> solve(string solver, [FromBody] string problemInstance) {
        if (!Solvers.TryGetValue(solver.ToLower(), out var solverType))
            return BadRequest(new { error = "unknown_solver", received = solver });
        try {
            // The solver stops itself at the limit (ISolver.Run: the recorder of a typed solver, the timerHasExpired
            // flag of a legacy one), and the run is then marked TimedOut; the backstop answers a little later for a
            // solver that does not stop (#935). With no limit this is solve(problemInstance), as before.
            TimeSpan? limit = ComputeLimit;
            ISolver chosen = Solver(solver);
            var (finished, run) = await Backstop(
                () => limit == null ? new SolveRun(chosen.solve(problemInstance), new List<object>(), null)
                                    : chosen.Run(problemInstance, withSteps: false, limit),
                SolverBackstop(limit));
            if (!finished || run!.TimedOut)
                return SolveTimeLimitError("solve", solverType, limit!.Value,
                    finished ? ComputeLimits.StoppedBySolverDetail : ComputeLimits.BackstopDetail);
            return Content(
                JsonSerializer.Serialize(
                    run.Answer,
                    new JsonSerializerOptions { WriteIndented = true }),
                "application/json");
        } catch (Exception ex) when (IsParseError(ex)) {
            return ParseError(ex);
        } catch (Exception ex) when (IsExactSearchLimitError(ex)) {
            return ExactSearchLimitError(ex);
        }
    }

    /// <summary>
    /// Gets info about a particular object
    /// </summary>
    /// <param name="interface" example = "SAT3">the name of the object to get the info of</param>
    /// <param name="includePictures">True for a client that draws the redesigned visualizations: a problem's default and a visualization's type are its own. Default false, what Redux_GUI reads: what they were before the redesign (see GuiView).</param>
    /// <returns>an object instance</returns>
    [ProducesResponseType(typeof(object), 200)]
    [ProducesResponseType(400)]
    [HttpGet("info")]
    public IActionResult info(string @interface, [FromQuery] bool includePictures = false) {
        if (string.IsNullOrEmpty(@interface) || !Interfaces.TryGetValue(@interface.ToLower(), out var type))
            return BadRequest(new { error = "unknown_interface", received = @interface });
        object? obj = Activator.CreateInstance(type);
        // Serialize by the runtime type: System.Text.Json serializes by the declared type, and `object`/`IProblem`
        // would emit an empty `{}` instead of the concrete object's members.
        return Content(JsonSerializer.Serialize(obj, obj?.GetType() ?? type, GuiView.Options(ReflectedObjectJsonOptions, includePictures)), "application/json");
    }

    /// <summary>
    /// Makes an instance of a problem from an instance string
    /// </summary>
    /// <param name="problem" example = "3SAT">problem name</param>
    /// <param name="problemInstance" example = "(x1 | !x2 | x3) &amp; (!x1 | x3 | x1) &amp; (x2 | !x3 | x1)">instance string</param>
    /// <param name="includePictures">True for a client that draws the redesigned visualizations; default false, what Redux_GUI reads (see GuiView).</param>
    /// <returns>object instance</returns>
    [ProducesResponseType(typeof(IProblem), 200)]
    [ProducesResponseType(400)]
    [HttpPost("problemInstance")]
    public IActionResult problemInstance(string problem, [FromBody] string problemInstance, [FromQuery] bool includePictures = false) {
        try {
            IProblem p = ProblemInstance(problem, problemInstance);
            // Serialize by the runtime type; see the note in `info`.
            return Content(
                JsonSerializer.Serialize(p, p.GetType(), GuiView.Options(ReflectedObjectJsonOptions, includePictures)),
                "application/json");
        } catch (System.Reflection.TargetInvocationException tie) when (tie.InnerException is ProblemParseException ex) {
            return BadRequest(ParseErrorBody("instance_parse_error", ex.ProblemName,
                LookupInstanceFormat(ex.ProblemName), ex.Received, ex.Message));
        } catch (ProblemParseException ex) {
            return BadRequest(ParseErrorBody("instance_parse_error", ex.ProblemName,
                LookupInstanceFormat(ex.ProblemName), ex.Received, ex.Message));
        }
    }

    private static bool IsEmptyVisualization(API_JSON item) {
        if (item is API_empty) return true;

        if (item is API_QUANTUMCIRCUIT circuit) {
            bool hasSolution = !string.IsNullOrWhiteSpace(circuit.solution);
            bool hasQasm = !string.IsNullOrWhiteSpace(circuit.qasm);
            bool hasD3 = circuit.d3.HasValue && circuit.d3.Value.ValueKind != JsonValueKind.Undefined && circuit.d3.Value.ValueKind != JsonValueKind.Null;

            return !(hasSolution || hasQasm || hasD3);
        }

        return false;
    }

    internal static JsonSerializerOptions VisualizeJsonOptions() {
        var options = new JsonSerializerOptions {
            WriteIndented = true,
        };
        options.Converters.Add(new API_JSON_Converter());
        return options;
    }

    /// <summary>
    /// Builds the non-empty visualization items in display order: the initial visual, any solver steps, then the
    /// solved visual. The initial visual is returned separately so each response shape can place it.
    /// <para>
    /// For a run stopped by the time limit (<paramref name="stopped"/>) there is no answer to draw: the frames are
    /// the recorded steps only (ending with the stopped Done step, for a visualization that draws Done), and
    /// <paramref name="unsolvedLast"/> asks for the unsolved picture in place of the solved one (the list format).
    /// </para>
    /// </summary>
    private static (API_JSON? Initial, List<API_JSON> Frames) buildFrames(IVisualization visualization, List<Object> steps, string solution, string instance, bool stopped = false, bool unsolvedLast = false, TimeSpan? timeLimit = null) {
        API_JSON visual = visualization.visualize(instance);
        List<API_JSON> apiSteps = visualization.StepsVisualization(instance, steps, timeLimit);

        List<API_JSON> frames = new List<API_JSON>();
        frames.AddRange(apiSteps.Where(step => !IsEmptyVisualization(step)));
        if (!stopped || unsolvedLast) {
            API_JSON last = stopped ? visualization.visualize(instance) : visualization.SolvedVisualization(instance, solution);
            if (!IsEmptyVisualization(last))
                frames.Add(last);
        }

        return (IsEmptyVisualization(visual) ? null : visual, frames);
    }

    private string getVisualize(IVisualization visualization, List<Object> steps, string solution, string instance, bool stopped = false, TimeSpan? timeLimit = null) {
        var (initial, frames) = buildFrames(visualization, steps, solution, instance, stopped, unsolvedLast: true, timeLimit);
        List<API_JSON> list = new List<API_JSON>();
        if (initial != null)
            list.Add(initial);
        list.AddRange(frames);
        return JsonSerializer.Serialize(list, VisualizeJsonOptions());
    }

    // Declared-type properties (not object) so payload/frames go through API_JSON_Converter exactly like list items.
    private sealed record VisualizeFramesResponse(
        [property: System.Text.Json.Serialization.JsonPropertyName("type")] string Type,
        [property: System.Text.Json.Serialization.JsonPropertyName("payload")] API_JSON? Payload,
        [property: System.Text.Json.Serialization.JsonPropertyName("frames")] List<API_JSON> Frames);

    private string getVisualizeFrames(IVisualization visualization, List<Object> steps, string solution, string instance, bool stopped = false, TimeSpan? timeLimit = null) {
        var (initial, frames) = buildFrames(visualization, steps, solution, instance, stopped, timeLimit: timeLimit);
        var body = new VisualizeFramesResponse(Tags.First(visualization.visualizationType), initial, frames);
        return JsonSerializer.Serialize(body, VisualizeJsonOptions());
    }

    // The T of the first ISolver<T> (or IVisualization<U>'s U) a type implements, if any.
    internal static Type? ProblemTypeOf(Type type, Type openGeneric) =>
        type.GetInterfaces()
            .FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == openGeneric)
            ?.GetGenericArguments()[0];

    /// <summary>
    /// Whether a solver can build its problem from instance text. A solver for an interface or abstract problem type
    /// (DummySolver solves IProblem) cannot, so running it fails as if the instance were malformed (#768).
    /// </summary>
    private static bool SolverCanRun(Type solverType) {
        Type? solverProblem = ProblemTypeOf(solverType, typeof(ISolver<>));
        return solverProblem == null || !(solverProblem.IsInterface || solverProblem.IsAbstract);
    }

    /// <summary>
    /// Whether a solver can run on the problem a visualization draws. A solver that cannot run at all never matches.
    /// Otherwise the visualization's own solver always matches, and any other solver must declare its problem through
    /// ISolver&lt;T&gt;; if either problem type cannot be determined, the solver is rejected.
    /// </summary>
    internal static bool SolverMatchesVisualization(Type solverType, IVisualization vis) {
        if (!SolverCanRun(solverType))
            return false;
        // A picture may refuse a solver of its own problem whose run it cannot draw (the Search Tree and a randomized solver, #932).
        if (vis is IFramesVisualization frames && !frames.DrawsSolver(solverType))
            return false;
        if (solverType == vis.solver.GetType())
            return true;
        Type? solverProblem = ProblemTypeOf(solverType, typeof(ISolver<>));
        Type? visProblem = ProblemTypeOf(vis.GetType(), typeof(IVisualization<>))
            ?? ProblemTypeOf(vis.solver.GetType(), typeof(ISolver<>));
        if (solverProblem == null || visProblem == null)
            return false;
        return solverProblem == visProblem || solverProblem.IsAssignableFrom(visProblem);
    }

    /// <summary>
    /// Gets the visualization of an object
    /// </summary>
    /// <param name="visualization" example = "Sat3DefaultVisualization">The visualization to use</param>
    /// <param name="instance" example = "(x1 | !x2 | x3) &amp; (!x1 | x3 | x1) &amp; (x2 | !x3 | x1)">the instance of the problem</param>
    /// <param name="solver" example = "Sat3BacktrackingSolver">Optional. The solver whose steps and solution are visualized. Defaults to the visualization's own solver. Must solve the same problem as the visualization</param>
    /// <param name="format" example = "frames">Optional. "list" (default) returns a flat list of [initial, ...steps, solved]. "frames" returns an object with "type" (the visualization type), "payload" (the initial visual, or null) and "frames" (the steps followed by the solved visual). A picture type that builds its own frames (type "Graph") returns its own payload and frames instead</param>
    /// <param name="seed" example = "12345">Optional. The seed of a randomized solver (WalkSAT): the same seed on the same instance gives the same steps and answer. Without it a seed is chosen. A picture type that builds its own frames reports the seed used as "seed" (randomized solvers only); the list format reports nothing. Other solvers ignore it (#932)</param>
    /// <returns>the basic visualization, any steps from the solver, and the solved visualization, shaped by <paramref name="format"/></returns>
    [HttpPost("visualize")]
    [ComputeJob]
    [ProducesResponseType(400)]
    [ProducesResponseType(422)]
    public async Task<IActionResult> visualize(string visualization, [FromBody] string instance, string? solver = null, string? format = null, int? seed = null) {
        if (!Visualizers.TryGetValue(visualization.ToLower(), out _))
            return BadRequest(new { error = "unknown_visualization", received = visualization });
        bool asFrames;
        if (string.IsNullOrEmpty(format) || format.Equals("list", StringComparison.OrdinalIgnoreCase))
            asFrames = false;
        else if (format.Equals("frames", StringComparison.OrdinalIgnoreCase))
            asFrames = true;
        else
            return BadRequest(new { error = "unknown_format", received = format });
        var vis = Visualization(visualization);
        ISolver chosen = vis.solver;
        if (!string.IsNullOrEmpty(solver)) {
            if (!Solvers.TryGetValue(solver.ToLower(), out var solverType))
                return BadRequest(new { error = "unknown_solver", received = solver });
            if (!SolverMatchesVisualization(solverType, vis))
                return BadRequest(new { error = "solver_mismatch", received = solver, visualization });
            chosen = Solver(solver);
        }
        RandomizedSolvers.Apply(chosen, seed);
        try {
            // A solver that runs past the time limit is stopped and its run comes back with TimedOut set (a typed one by
            // its recorder, a legacy one by its timerHasExpired flag); the stopped run is drawn, not reported as an
            // error (#885). Only a solve or a drawing that does not stop runs into the backstop, which answers time_limit.
            TimeSpan? limit = SolveTimeLimit;
            var (finished, body) = await Backstop(() => {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                var run = chosen.Run(instance, withSteps: true, limit);
                // A picture type that builds its own frames serves them only for format=frames.
                if (asFrames && vis is IFramesVisualization framesVis)
                    return JsonSerializer.Serialize(framesVis.BuildFrames(instance, run) with { Seed = run.Seed }, FramesResponse.JsonOptions);
                // A visualization that does slow work of its own while drawing the steps (the NFA run table) gets what
                // is left of the limit, so the whole request stays within it (#764).
                TimeSpan? left = limit is { } total ? (total > clock.Elapsed ? total - clock.Elapsed : TimeSpan.Zero) : null;
                // The list format is the old frontends' contract. A visualization with a frames hook declares a typed
                // step shape for that hook only; its list methods keep getting the steps they always did: none of the typed ones,
                // unless they were already drawing them (ListReadsTypedSteps).
                var steps = run.StepsFor(vis is IFramesVisualization framesOnly && !framesOnly.ListReadsTypedSteps() ? null : vis.StepShape);
                var solution = run.Answer;
                return asFrames
                    ? getVisualizeFrames(vis, steps, solution, instance, run.TimedOut, left)
                    : getVisualize(vis, steps, solution, instance, run.TimedOut, left);
            }, SolverBackstop(limit));
            if (!finished)
                return SolveTimeLimitError("visualization", chosen.GetType(), limit!.Value, ComputeLimits.BackstopDetail);
            return Content(body!, "application/json");
        } catch (Exception ex) when (IsParseError(ex)) {
            return ParseError(ex);
        } catch (Exception ex) when (IsExactSearchLimitError(ex)) {
            return ExactSearchLimitError(ex);
        }
    }

    /// <summary>
    /// Reduces a problem and returns the visualization of the reduction
    /// </summary>
    /// <param name="reduction" example = "SipserReduceToCliqueStandard">List of reductions to use, separated by a dash. Can use a single reduction</param>
    /// <param name="solution" example = "(x1:True,x2:True)">The solution to visualize</param>
    /// <param name="instance" example = "(x1 | !x2 | x3) &amp; (!x1 | x3 | x1) &amp; (x2 | !x3 | x1)">the instance string of the problem</param>
    /// <param name="includePictures">True for a client that draws the redesigned visualizations: the target's own default is drawn. Default false, what Redux_GUI reads: an opt-in default is drawn as the placeholder (see GuiView).</param>
    /// <returns>a list containing the basic visualization, any steps from the solver, and the solved visualization</returns>
    [HttpPost("visualizeReduction")]
    [ComputeJob]
    [ProducesResponseType(400)]
    [ProducesResponseType(422)]
    public async Task<IActionResult> visualizeReduction(string reduction, string solution, [FromBody] string instance, [FromQuery] bool includePictures = false) {
        List<string> reds = reduction.Split("-").ToList();
        foreach (string r in reds)
            if (!Reductions.TryGetValue(r.ToLower(), out _))
                return BadRequest(new { error = "unknown_reduction", received = r });

        // Reductions have no time checks of their own, so the backstop is the limit itself (see ComputeLimits).
        TimeSpan? limit = ComputeLimit;
        bool finished;
        string? body;
        try {
            (finished, body) = await Backstop(() => {
                IReduction? red = null;
                foreach (string reductionname in reds) {
                    red = Reduction(reductionname, instance);
                    solution = MapSolutions(red, solution);
                    instance = red.reductionTo.instance;
                }
                return red is null ? null : getVisualize(GuiView.Shown(red.visualization, includePictures), new List<Object>(), solution, instance);
            }, limit);
        } catch (Exception ex) when (IsParseError(ex)) {
            return ParseError(ex);
        }
        if (!finished)
            return ReductionTimeLimitError(limit!.Value, reduction);

        if (body is null)
            return BadRequest(new { error = "no_reductions_provided" });

        return Content(body, "application/json");
    }

    /// <summary>
    /// returns the reduction of a problem
    /// </summary>
    /// <param name="reduction" example = "SipserReduceToCliqueStandard">the reduction to use</param>
    /// <param name="instance" example = "(x1 | !x2 | x3) &amp; (!x1 | x3 | x1) &amp; (x2 | !x3 | x1)">instance of a problem</param>
    /// <param name="includePictures">True for a client that draws the redesigned visualizations; default false, what Redux_GUI reads (see GuiView).</param>
    /// <returns>reduction</returns>
    [HttpPost("reduce")]
    [ComputeJob]
    [ProducesResponseType(400)]
    [ProducesResponseType(422)]
    public async Task<IActionResult> reduce(string reduction, [FromBody] string instance, [FromQuery] bool includePictures = false) {
        if (!Reductions.TryGetValue(reduction.ToLower(), out _))
            return BadRequest(new { error = "unknown_reduction", received = reduction });
        try {
            // The reduction runs in its constructor, and serializing it can run more (computed members), so both are
            // inside the backstop, which is the limit itself: reductions have no time checks (see ComputeLimits).
            TimeSpan? limit = ComputeLimit;
            var (finished, body) = await Backstop(
                () => JsonSerializer.Serialize(Reduction(reduction, instance), GuiView.Options(ReduceJsonOptions, includePictures)), limit);
            if (!finished)
                return ReductionTimeLimitError(limit!.Value, reduction);
            return Content(body!, "application/json");
        } catch (Exception ex) when (IsParseError(ex)) {
            return ParseError(ex);
        }
    }

    /// <summary>
    /// Maps the solution from one problem to another
    /// </summary>
    /// <param name="reduction" example = "SipserReduceToCliqueStandard">reduction to use</param>
    /// <param name="solution" example = "(x1:True)">solution certificate</param>
    /// <param name="instance" example = "(x1 | !x2 | x3) &amp; (!x1 | x3 | x1) &amp; (x2 | !x3 | x1)">instance of the problem</param>
    /// <returns>solution certificate of the reduction</returns>
    [HttpPost("mapSolution")]
    [ComputeJob]
    [ProducesResponseType(400)]
    [ProducesResponseType(422)]
    public async Task<IActionResult> mapSolution(string reduction, string solution, [FromBody] string instance) {
        if (!Reductions.TryGetValue(reduction.ToLower(), out _))
            return BadRequest(new { error = "unknown_reduction", received = reduction });
        try {
            TimeSpan? limit = ComputeLimit;
            var (finished, mappedSolution) = await Backstop(
                () => MapSolutions(Reduction(reduction, instance), solution), limit);
            if (!finished)
                return ReductionTimeLimitError(limit!.Value, reduction);
            return Content(
                JsonSerializer.Serialize(mappedSolution, new JsonSerializerOptions() { WriteIndented = true }),
                "application/json");
        } catch (Exception ex) when (IsParseError(ex)) {
            return ParseError(ex);
        }
    }

    /// <summary>
    /// Maps an answer for the target problem back to an answer for the source problem, the direction
    /// students need after solving the target. The body is the SOURCE instance (the reduction is rebuilt from it,
    /// so the backward map knows the construction); <c>solution</c> is the target problem's certificate.
    /// "{}" (no answer) maps to "{}", unless the empty set is itself a valid answer for the target instance
    /// (e.g. the empty cover of an edgeless graph); then it is mapped like any other answer. Not every reduction has a backward map yet: those answer 400 with
    /// <c>no_backward_map</c> (a request this reduction cannot serve, like <c>unknown_reduction</c>, rather
    /// than a server fault). With <c>steps=true</c> the response is <c>{ answer, steps }</c> instead of the bare string.
    /// </summary>
    /// <param name="reduction" example = "SipserReduceToCliqueStandard">reduction to use</param>
    /// <param name="solution" example = "{x1_0,x1_1,x1_2}">solution certificate of the TARGET problem</param>
    /// <param name="steps" example = "false">true to also return the steps that mapped the answer back</param>
    /// <param name="instance" example = "(x1 | !x2 | x3) &amp; (!x1 | x3 | x1) &amp; (x2 | !x3 | x1)">instance of the SOURCE problem</param>
    /// <returns>solution certificate of the source problem, or { answer, steps }</returns>
    [HttpPost("mapSolutionBack")]
    [ComputeJob]
    [ProducesResponseType(400)]
    public IActionResult mapSolutionBack(string reduction, string solution, [FromBody] string instance, bool steps = false) {
        if (!Reductions.TryGetValue(reduction.ToLower(), out _))
            return BadRequest(new { error = "unknown_reduction", received = reduction });
        try {
            IReduction red = Reduction(reduction, instance);
            if (!red.hasBackwardMap())
                return BadRequest(new { error = "no_backward_map", reduction });
            SolveRun run = MapSolutionsBack(red, solution, steps);
            object body = steps ? new { answer = run.Answer, steps = run.Steps } : run.Answer;
            return Content(
                JsonSerializer.Serialize(body, new JsonSerializerOptions() { WriteIndented = true }),
                "application/json");
        } catch (Exception ex) when (IsParseError(ex)) {
            return ParseError(ex);
        }
    }

    /// <summary>
    /// The steps a reduction took to build its target, one per gadget it builds ("clause C2 becomes nodes
    /// x1_1, !x2_1, x3_1"), in both problems' words. The body is the SOURCE instance. Each step is a
    /// <c>SolverStep</c> whose partial is a delta (what the step added, in target ids; see BuildDelta) and
    /// whose focus is the target nodes being looked at; the partial's <c>sourceFocus</c> names the source ids. Edges carry
    /// their two ends. Past 150 steps the rest are combined into one step (its caption says so) before the closing Done
    /// step, so replaying every step always gives the whole target that <c>/reduce</c> returns.
    /// Not every reduction records them yet: those answer 400 with <c>no_build_steps</c>.
    /// </summary>
    /// <param name="reduction" example = "SipserReduceToCliqueStandard">reduction to use</param>
    /// <param name="instance" example = "(x1 | !x2 | x3) &amp; (!x1 | x3 | x1) &amp; (x2 | !x3 | x1)">instance of the SOURCE problem</param>
    /// <returns>{ steps }</returns>
    [HttpPost("buildSteps")]
    [ProducesResponseType(400)]
    public IActionResult buildSteps(string reduction, [FromBody] string instance) {
        if (!Reductions.TryGetValue(reduction.ToLower(), out _))
            return BadRequest(new { error = "unknown_reduction", received = reduction });
        try {
            var (_, steps) = RecordedReduction(reduction, instance);
            if (steps == null)
                return BadRequest(new { error = "no_build_steps", reduction });
            return Content(
                JsonSerializer.Serialize(new { steps }, new JsonSerializerOptions() { WriteIndented = true }),
                "application/json");
        } catch (Exception ex) when (IsParseError(ex)) {
            return ParseError(ex);
        }
    }

    /// <summary>
    /// The Reduction View of a reduction: the source and target instances, each drawn with its own problem's picture, the
    /// gadget map between them, and one list of frames in three phases - <c>build</c> (the construction steps), <c>solve</c> (the
    /// target's solver) and <c>map</c> (the answer mapped back). The body is the SOURCE instance. Only a reduction that records
    /// construction steps AND has a backward map can be shown; the rest answer 400 with <c>no_build_steps</c> or
    /// <c>no_backward_map</c>. See <c>Interfaces/Steps/ReductionView.cs</c> for the payload.
    /// </summary>
    /// <param name="reduction" example = "SipserReduceToCliqueStandard">reduction to use</param>
    /// <param name="solver" example = "CliqueBruteForceSolver">Optional. The TARGET problem's solver for the solve phase. Defaults to the solver the reduction names for its view (3SAT to Graph Coloring and to 3-Dimensional Matching name their backtracking solvers), else the target's default solver. Must solve the target problem</param>
    /// <param name="instance" example = "(x1 | !x2 | x3) &amp; (!x1 | x3 | x1) &amp; (x2 | !x3 | x1)">instance of the SOURCE problem</param>
    /// <param name="sourceVisualization" example = "Sat3DefaultVisualization">Optional. The visualization (class name) the SOURCE side is drawn with. Defaults to the source problem's default visualization. Must be a frames picture of the source problem that draws answers, not a solver's search (400 <c>unknown_visualization</c>, <c>visualization_mismatch</c>, <c>no_source_picture</c>)</param>
    /// <param name="targetVisualization" example = "CliqueDefaultVisualization">Optional. The visualization (class name) the TARGET side is drawn with. Defaults to the target problem's default visualization. Must be a frames picture of the target problem (400 <c>unknown_visualization</c>, <c>visualization_mismatch</c>, <c>no_target_picture</c>). Without <c>solver</c>, the solve phase runs that picture's own solver</param>
    /// <param name="seed" example = "12345">Optional. The seed of a randomized solver in the solve phase (WalkSAT): the same seed on the same instance gives the same view. Without it a seed is chosen; the view reports the seed used as "seed" (randomized solvers only). Other solvers ignore it (#932)</param>
    /// <returns>{ type: "Reduction", kind, reduction, reductionName, solver, seed (randomized solvers only), source: { problem, instance, visualization, picture }, target: { ..., visualization, picture, buildOrder }, gadgets, frames }</returns>
    [HttpPost("reductionView")]
    [ComputeJob]
    [ProducesResponseType(400)]
    public IActionResult reductionView(string reduction, [FromBody] string instance, string? solver = null,
        string? sourceVisualization = null, string? targetVisualization = null, int? seed = null) {
        if (!Reductions.TryGetValue(reduction.ToLower(), out _))
            return BadRequest(new { error = "unknown_reduction", received = reduction });
        try {
            var (red, buildSteps) = RecordedReduction(reduction, instance);
            if (buildSteps == null)
                return BadRequest(new { error = "no_build_steps", reduction });
            if (!red.hasBackwardMap())
                return BadRequest(new { error = "no_backward_map", reduction });
            if (ChooseViewPicture(red.reductionFrom, sourceVisualization, "source", reduction, out var sourceVis) is { } sourceError)
                return sourceError;
            if (ChooseViewPicture(red.reductionTo, targetVisualization, "target", reduction, out var targetVis) is { } targetError)
                return targetError;
            // A reduction may name the solver its view runs by default (IReduction.ReductionViewSolver, #814). It is chosen for
            // the target's default picture; another picture the caller chose runs its own solver, which it can draw (#912).
            bool defaultTarget = targetVis.GetType() == red.reductionTo.defaultVisualization?.GetType();
            ISolver chosen = (defaultTarget ? red.ReductionViewSolver() : null) ?? targetVis.solver;
            if (!string.IsNullOrEmpty(solver)) {
                if (!Solvers.TryGetValue(solver.ToLower(), out var solverType))
                    return BadRequest(new { error = "unknown_solver", received = solver });
                if (!SolverMatchesVisualization(solverType, targetVis))
                    return BadRequest(new { error = "solver_mismatch", received = solver, problem = red.reductionTo.problemName });
                chosen = Solver(solver);
            }
            RandomizedSolvers.Apply(chosen, seed);
            var view = ReductionView.Create(red, instance, buildSteps, chosen, sourceVis, targetVis, answer => MapSolutionsBack(red, answer, true), SolveTimeLimit,
                ReductionView.SolveStepCap);
            // Which picture each side was drawn with, so a client that asked for one can tell it got it (#912).
            view["source"]!["visualization"] = sourceVis.GetType().Name;
            view["target"]!["visualization"] = targetVis.GetType().Name;
            return Content(view.ToJsonString(FramesResponse.JsonOptions), "application/json");
        } catch (ReductionViewException ex) {
            return BadRequest(new { error = ex.Error, reduction, detail = ex.Message });
        } catch (SolverAnswerUnmappableException ex) {
            return SolverAnswerUnmappable(reduction, ex);
        } catch (Exception ex) when (IsParseError(ex)) {
            return ParseError(ex);
        }
    }

    /// <summary>The most hops <see cref="reductionChainView"/> draws.</summary>
    public const int MaxChainHops = 6;

    /// <summary>
    /// The Reduction View of a chain of reductions A → B → C ...: one view per hop (<c>hops</c>), each the same body
    /// <c>reductionView</c> gives for that hop, drawn with both problems' default pictures unless <c>visualizations</c> chooses
    /// others (below). Only the last hop solves: it has the
    /// phases <c>build</c>, <c>solve</c> and <c>map</c>. Every earlier hop has <c>build</c>, then one <c>handoff</c> frame (the
    /// answer the next hop mapped back, drawn on its target picture) in place of <c>solve</c>, then <c>map</c>, which maps exactly
    /// that answer. Played in order: build hop 1 to hop n, solve hop n, then handoff and map from hop n back to hop 1. The body is
    /// the FIRST problem's instance. Every hop must record construction steps and have a backward map (400
    /// <c>no_build_steps</c>, <c>no_backward_map</c>, naming the hop); hop k's target must be hop k+1's source (400
    /// <c>chain_mismatch</c>); a hop that cannot reduce the instance it is handed answers 400 <c>hop_failed</c>. See
    /// <c>Interfaces/Steps/ReductionView.cs</c> for each hop's payload.
    /// <para>
    /// <c>visualizations</c> chooses the picture each problem is drawn with, one entry per problem of the chain in order (a chain
    /// of n reductions has n + 1 problems); an empty entry keeps that problem's default. A problem's picture is used in both hops
    /// it is part of: as the target of the hop into it and the source of the hop out of it, so the answer handed between them
    /// is drawn on one picture. Each entry is checked as <c>reductionView</c> checks its pictures (400
    /// <c>unknown_visualization</c>, <c>visualization_mismatch</c>, <c>no_source_picture</c> / <c>no_target_picture</c>), with
    /// <c>position</c> (the problem's place in <c>problems</c>, from 1) and <c>problem</c> added. Only the LAST problem may have a
    /// picture of a solver's search (a Search Tree): the other problems run no solver, they only show the answer handed back
    /// (400 <c>search_picture_not_last</c>). The wrong number of entries is 400 <c>visualization_count</c> { expected, received }.
    /// Without <c>solver</c> the last hop runs the solver <c>reductionView</c> would with that target picture: the reduction's
    /// own view solver (or the default) for the default picture, else the chosen picture's own solver. With
    /// <c>visualizations</c> the response adds <c>visualizations</c>: the picture used for each problem, defaults filled in.
    /// Without it the response has no such field (each hop's <c>source.visualization</c> and <c>target.visualization</c> still
    /// name its pictures). All entries empty (<c>visualizations=,,</c>) draws every default picture, as no parameter does, and
    /// adds the field. <c>GET /ProblemProvider/reductionChainPictures</c> lists the pictures each problem of a chain can have.
    /// </para>
    /// </summary>
    /// <param name="instance" example = "({1,2,3},{{1},{2,3},{1,2}})">instance of the FIRST problem</param>
    /// <param name="path" example = "KarpExactCoverToSubsetSum,SubsetSumToPartitionReduction">The reductions (class names) in order, separated by commas, at most 6. Takes precedence over <paramref name="from"/> and <paramref name="to"/></param>
    /// <param name="from" example = "EXACTCOVER">Without <paramref name="path"/>: the first problem (class name); the chain is the first path <c>/Navigation/NPC_NavGraph/reductionPath</c> gives (the first reduction of each hop). 400 <c>no_path</c> when there is none</param>
    /// <param name="to" example = "PARTITION">Without <paramref name="path"/>: the last problem (class name)</param>
    /// <param name="solver" example = "PartitionBruteForce">Optional. The LAST problem's solver. Defaults to the solver <c>reductionView</c> runs for the last hop with the last problem's picture. Must solve the last problem and be one that picture can draw (400 <c>solver_mismatch</c>)</param>
    /// <param name="seed" example = "12345">Optional. The seed of a randomized solver (WalkSAT), as in <c>reductionView</c>; reported as "seed" (randomized solvers only)</param>
    /// <param name="visualizations" example = ",SubsetSumFormulaVisualization,">Optional. The visualization (class name) of each problem of the chain, in order, separated by commas: one more entry than there are reductions; an empty entry keeps that problem's default. Only the last problem's picture may be a solver's search (Search Tree)</param>
    /// <returns>{ type: "ReductionChain", path, problems, visualizations (only when asked for), solver, seed (randomized solvers only), answer, ok, timedOut, hops: [ reductionView body, ... ] }</returns>
    [HttpPost("reductionChainView")]
    [ComputeJob]
    [ProducesResponseType(400)]
    public IActionResult reductionChainView([FromBody] string instance, string? path = null, string? from = null, string? to = null,
        string? solver = null, int? seed = null, string? visualizations = null) {
        if (ChainPath(path, from, to, out var names) is { } pathError)
            return pathError;

        // One picture per problem (null: the problem's default), checked hop by hop below, where each problem is known.
        string?[]? chosenPictures = null;
        if (visualizations != null) {
            chosenPictures = visualizations.Split(',', StringSplitOptions.TrimEntries).Select(v => v.Length == 0 ? null : v).ToArray();
            if (chosenPictures.Length != names.Count + 1)
                return BadRequest(new {
                    error = "visualization_count", expected = names.Count + 1, received = chosenPictures.Length,
                    detail = $"A chain of {names.Count} reductions has {names.Count + 1} problems: give one visualization for each, in order (an empty entry keeps that problem's default)."
                });
        }

        string at = names[0];
        try {
            // Build every hop in order, each from the target instance of the one before it.
            var hops = new List<(IReduction Red, IReadOnlyList<SolverStep<BuildDelta>> Steps, string Instance, IFramesVisualization SourceVis, IFramesVisualization TargetVis)>();
            string current = instance;
            for (int k = 0; k < names.Count; k++) {
                at = names[k];
                IReduction red;
                IReadOnlyList<SolverStep<BuildDelta>>? steps;
                try {
                    (red, steps) = RecordedReduction(at, current);
                } catch (Exception ex) when (k > 0 && ex is not OutOfMemoryException) {
                    // The instance came from the hop before, not the caller: the chain cannot go through this hop.
                    return BadRequest(new { error = "hop_failed", hop = k + 1, reduction = at, received = current, detail = Unwrap(ex).Message });
                }
                if (steps == null)
                    return BadRequest(new { error = "no_build_steps", hop = k + 1, reduction = at });
                if (!red.hasBackwardMap())
                    return BadRequest(new { error = "no_backward_map", hop = k + 1, reduction = at });
                // Problem k is this hop's source and problem k + 1 its target; a middle problem is checked as both, once per hop.
                if (ChainPicture(red.reductionFrom, chosenPictures, k, names.Count, "source", at, out var sourceVis) is { } sourceError)
                    return sourceError;
                if (ChainPicture(red.reductionTo, chosenPictures, k + 1, names.Count, "target", at, out var targetVis) is { } targetError)
                    return targetError;
                hops.Add((red, steps, current, sourceVis, targetVis));
                current = red.reductionTo.instance;
            }

            // The last hop solves, with the solver reductionView would run for it with its target picture: the reduction's own
            // view solver for the default picture (#814), else the picture's own solver (#912).
            var last = hops[^1];
            bool defaultTarget = last.TargetVis.GetType() == last.Red.reductionTo.defaultVisualization?.GetType();
            ISolver chosen = (defaultTarget ? last.Red.ReductionViewSolver() : null) ?? last.TargetVis.solver;
            if (!string.IsNullOrEmpty(solver)) {
                if (!Solvers.TryGetValue(solver.ToLower(), out var solverType))
                    return BadRequest(new { error = "unknown_solver", received = solver });
                if (!SolverMatchesVisualization(solverType, last.TargetVis))
                    return BadRequest(new { error = "solver_mismatch", received = solver, problem = last.Red.reductionTo.problemName });
                chosen = Solver(solver);
            }
            RandomizedSolvers.Apply(chosen, seed);

            var views = new System.Text.Json.Nodes.JsonObject[hops.Count];
            at = names[^1];
            ReductionHop hopRun = ReductionView.CreateHop(last.Red, last.Instance, last.Steps, chosen, null, last.SourceVis, last.TargetVis,
                answer => MapSolutionsBack(last.Red, answer, true), SolveTimeLimit, ReductionView.SolveStepCap);
            views[^1] = hopRun.View;
            // Every earlier hop is handed the answer the hop after it mapped back, and maps exactly that.
            for (int k = hops.Count - 2; k >= 0; k--) {
                at = names[k];
                var hop = hops[k];
                string nextProblem = hops[k + 1].Red.reductionTo.problemName, thisProblem = hop.Red.reductionTo.problemName;
                string? handed = hopRun.Mapped?.Answer;
                string caption = handed == null
                    ? $"The solver had not finished, so there is no {nextProblem} answer to map back to {thisProblem}."
                    : $"The answer from {nextProblem}, mapped back to {thisProblem}: {handed}.";
                hopRun = ReductionView.CreateHop(hop.Red, hop.Instance, hop.Steps, chosen,
                    new ReductionHandoff(handed ?? "{}", hopRun.AnswerPartial, handed == null, caption), hop.SourceVis, hop.TargetVis,
                    answer => MapSolutionsBack(hop.Red, answer, true));
                views[k] = hopRun.View;
            }
            for (int k = 0; k < hops.Count; k++) {
                views[k]["source"]!["visualization"] = hops[k].SourceVis.GetType().Name;
                views[k]["target"]!["visualization"] = hops[k].TargetVis.GetType().Name;
            }

            string? firstAnswer = hopRun.Mapped?.Answer;
            bool? ok = null;
            if (firstAnswer != null) {
                try { ok = hops[0].Red.reductionFrom.defaultVerifier.verify(instance, firstAnswer); } catch { /* unreadable: null */ }
            }
            var body = new System.Text.Json.Nodes.JsonObject {
                ["type"] = "ReductionChain",
                ["path"] = new System.Text.Json.Nodes.JsonArray(names.Select(n => (System.Text.Json.Nodes.JsonNode?)n).ToArray()),
                ["problems"] = new System.Text.Json.Nodes.JsonArray(hops.Select(h => h.Red.reductionFrom.problemName)
                    .Append(last.Red.reductionTo.problemName).Select(n => (System.Text.Json.Nodes.JsonNode?)n).ToArray()),
            };
            // Only when the caller chose pictures, so a chain without them answers exactly as before.
            if (chosenPictures != null)
                body["visualizations"] = new System.Text.Json.Nodes.JsonArray(hops.Select(h => h.SourceVis.GetType().Name)
                    .Append(last.TargetVis.GetType().Name).Select(n => (System.Text.Json.Nodes.JsonNode?)n).ToArray());
            body["solver"] = chosen.solverName;
            if (views[^1]["seed"] is { } usedSeed) body["seed"] = usedSeed.DeepClone();
            body["answer"] = firstAnswer;
            body["ok"] = ok;
            body["timedOut"] = firstAnswer == null;
            body["hops"] = new System.Text.Json.Nodes.JsonArray(views.Select(v => (System.Text.Json.Nodes.JsonNode?)v).ToArray());
            return Content(body.ToJsonString(FramesResponse.JsonOptions), "application/json");
        } catch (ReductionViewException ex) {
            return BadRequest(new { error = ex.Error, reduction = at, detail = ex.Message });
        } catch (SolverAnswerUnmappableException ex) {
            return SolverAnswerUnmappable(at, ex);
        } catch (Exception ex) when (IsParseError(ex)) {
            return ParseError(ex);
        }
    }

    /// <summary>
    /// The pictures each problem of a chain of reductions can be drawn with in <c>reductionChainView</c>'s
    /// <c>visualizations</c>. The chain is given as there (<c>path</c>, or <c>from</c> and <c>to</c>, with the same 400s). For each
    /// problem, in order: its <c>position</c> (from 1), <c>problem</c>, <c>default</c> (its default visualization's class name)
    /// and <c>pictures</c>, every visualization of the problem the Reduction View can draw (a frames picture), in the problem's
    /// own order (the default first). Each picture has its <c>visualization</c> (class name), <c>pictureType</c> (as /info
    /// gives it), <c>drawsAnswers</c> (false for a picture of a solver's search, the Search Tree, which draws nothing from an
    /// answer alone) and <c>allowed</c>: whether this problem may have it in the chain (a search picture only on the last
    /// problem). No instance and no solver are needed: nothing runs.
    /// </summary>
    /// <param name="path" example = "KarpExactCoverToSubsetSum,SubsetSumToPartitionReduction">The reductions (class names) in order, separated by commas, at most 6</param>
    /// <param name="from" example = "EXACTCOVER">Without <paramref name="path"/>: the first problem (class name)</param>
    /// <param name="to" example = "PARTITION">Without <paramref name="path"/>: the last problem (class name)</param>
    /// <returns>{ path, problems: [{ position, problem, default, pictures: [{ visualization, pictureType, drawsAnswers, allowed }] }] }</returns>
    [HttpGet("reductionChainPictures")]
    [ProducesResponseType(400)]
    public IActionResult reductionChainPictures(string? path = null, string? from = null, string? to = null) {
        if (ChainPath(path, from, to, out var names) is { } pathError)
            return pathError;
        var problems = new List<IProblem>();
        for (int k = 0; k < names.Count; k++) {
            IReduction? red = null;
            try { red = Reduction(names[k]); } catch { /* reported below */ }
            if (red == null)
                return BadRequest(new { error = "no_default_instance", hop = k + 1, reduction = names[k], detail = $"{names[k]} cannot be built on its own default instance." });
            if (k == 0) problems.Add(red.reductionFrom);
            problems.Add(red.reductionTo);
        }
        var list = problems.Select((problem, p) => new {
            position = p + 1,
            problem = problem.problemName,
            @default = problem.defaultVisualization?.GetType().Name,
            pictures = VisualizationsOf(problem.GetType())
                .Select(name => Visualization(name))
                .OfType<IFramesVisualization>()
                .Where(frames => frames.StepShape != null)
                .Select(frames => new {
                    visualization = frames.GetType().Name,
                    pictureType = PictureTypes.Of(frames),
                    drawsAnswers = frames.DrawsAnswerAlone(),
                    allowed = p == names.Count || frames.DrawsAnswerAlone(),
                })
                .ToList(),
        }).ToList();
        return Ok(new { path = names, problems = list });
    }

    /// <summary>
    /// The reductions of a chain (<c>reductionChainView</c>, <c>reductionChainPictures</c>), by their class names: <paramref name="path"/>,
    /// else the first path from <paramref name="from"/> to <paramref name="to"/>. Returns the 400 to answer with when there is no
    /// usable chain: <c>empty_path</c>, <c>no_path</c>, <c>unknown_reduction</c>, <c>chain_too_long</c>, <c>chain_mismatch</c>.
    /// </summary>
    private IActionResult? ChainPath(string? path, string? from, string? to, out List<string> names) {
        names = [];
        if (!string.IsNullOrWhiteSpace(path)) {
            names = path.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();
        } else if (!string.IsNullOrWhiteSpace(from) || !string.IsNullOrWhiteSpace(to)) {
            if (string.IsNullOrWhiteSpace(from) || string.IsNullOrWhiteSpace(to))
                return BadRequest(new { error = "empty_path", from, to, detail = "Give both from and to, or path." });
            var found = ReductionGraphData.PathBetween(from, to);
            if (found.Count == 0 || found.Any(hop => hop.Count == 0))
                return BadRequest(new { error = "no_path", from, to, detail = $"No chain of reductions leads from {from} to {to}." });
            names = found.Select(hop => hop[0]).ToList();
        } else {
            names = [];
        }
        if (names.Count == 0)
            return BadRequest(new { error = "empty_path", detail = "Give path (reduction class names separated by commas), or from and to (problem names)." });
        foreach (string r in names)
            if (!Reductions.TryGetValue(r.ToLower(), out _))
                return BadRequest(new { error = "unknown_reduction", received = r });
        if (names.Count > MaxChainHops)
            return BadRequest(new {
                error = "chain_too_long", hops = names.Count, most = MaxChainHops,
                detail = $"A chain can have at most {MaxChainHops} reductions; this one has {names.Count}."
            });
        names = names.Select(r => Reductions[r.ToLower()].Name).ToList();

        // Each hop's target must be the next hop's source, checked on the reductions' default instances before any work.
        for (int k = 0; k + 1 < names.Count; k++) {
            IReduction? a = null, b = null;
            try { a = Reduction(names[k]); b = Reduction(names[k + 1]); } catch { /* no default instance: the build below says what is wrong */ }
            if (a != null && b != null && a.reductionTo.GetType() != b.reductionFrom.GetType())
                return BadRequest(new {
                    error = "chain_mismatch", hop = k + 1, reduction = names[k], target = a.reductionTo.problemName,
                    next = names[k + 1], source = b.reductionFrom.problemName,
                    detail = $"{names[k]} reduces to {a.reductionTo.problemName}, but {names[k + 1]} reduces from {b.reductionFrom.problemName}."
                });
        }
        return null;
    }

    /// <summary>
    /// The picture problem <paramref name="position"/> (from 0) of a chain of <paramref name="hops"/> reductions is drawn with, on
    /// one <paramref name="side"/> of a hop: the caller's choice (<paramref name="chosen"/>, one entry per problem, null for the
    /// default) or the default, checked as <see cref="ChooseViewPicture"/> checks it. Every problem but the last runs no solver,
    /// so its picture must draw answers, not a solver's search (400 <c>search_picture_not_last</c>). With pictures chosen, an
    /// error also names the problem's <c>position</c> (from 1) and <c>problem</c>; without, it is exactly ChooseViewPicture's.
    /// </summary>
    private IActionResult? ChainPicture(IProblem problem, string?[]? chosen, int position, int hops, string side, string reduction, out IFramesVisualization picture) {
        string? name = chosen?[position];
        if (!string.IsNullOrEmpty(name) && position < hops && Visualizers.TryGetValue(name.ToLower(), out var type)
            && VisualizationsOf(problem.GetType()).Contains(type.Name)
            && Visualization(type.Name) is IFramesVisualization frames && frames.StepShape != null && !frames.DrawsAnswerAlone()) {
            picture = null!;
            return BadRequest(new {
                error = "search_picture_not_last", received = name, position = position + 1, problem = problem.problemName,
                detail = $"{type.Name} draws a solver's search, so it can only be the last problem's picture: only the last hop runs a solver, and {problem.problemName} is problem {position + 1} of {hops + 1}."
            });
        }
        var error = ChooseViewPicture(problem, name, side, reduction, out picture);
        if (error == null || chosen == null || error is not ObjectResult { Value: { } value }
            || JsonSerializer.SerializeToNode(value) is not System.Text.Json.Nodes.JsonObject body)
            return error;
        body["position"] = position + 1;
        if (!body.ContainsKey("problem")) body["problem"] = problem.problemName;
        return BadRequest(body);
    }

    /// <summary>
    /// The picture one side of the Reduction View is drawn with (#912): <paramref name="name"/>, or the problem's default when it is
    /// omitted. Returns the 400 to answer with when it cannot be used: <c>unknown_visualization</c> (no such class),
    /// <c>visualization_mismatch</c> (it draws another problem), or <c>no_source_picture</c> / <c>no_target_picture</c> (it has
    /// no frames picture, or its frames draw no typed steps, so the view cannot draw it; or, on the source side, it draws a
    /// solver's search, which never runs there).
    /// </summary>
    private IActionResult? ChooseViewPicture(IProblem problem, string? name, string side, string reduction, out IFramesVisualization picture) {
        picture = null!;
        string noPicture = $"no_{side}_picture";
        if (string.IsNullOrEmpty(name)) {
            if (problem.defaultVisualization is not IFramesVisualization fallback)
                return BadRequest(new { error = noPicture, reduction, problem = problem.problemName });
            picture = fallback;
            return null;
        }
        if (!Visualizers.TryGetValue(name.ToLower(), out var type))
            return BadRequest(new { error = "unknown_visualization", received = name, side });
        if (!VisualizationsOf(problem.GetType()).Contains(type.Name))
            return BadRequest(new {
                error = "visualization_mismatch", received = name, side, problem = problem.problemName,
                detail = $"{type.Name} does not draw {problem.problemName}."
            });
        if (Visualization(type.Name) is not IFramesVisualization frames || frames.StepShape == null)
            return BadRequest(new {
                error = noPicture, reduction, problem = problem.problemName, received = name,
                detail = $"{type.Name} has no frames picture the Reduction View can draw."
            });
        // The source side runs no search: it shows the instance and the answer mapped back. A picture of a solver's search
        // (the Search Tree) would stay empty there.
        if (side == "source" && !frames.DrawsAnswerAlone())
            return BadRequest(new {
                error = noPicture, reduction, problem = problem.problemName, received = name,
                detail = $"{type.Name} draws a solver's search, and the source side runs no search."
            });
        picture = frames;
        return null;
    }

    /// <summary>
    /// The 500 for a solver answer the backward map cannot read: the caller's input was fine, so it is not reported as a parse
    /// error of theirs. Logged, since it is a disagreement between two parts of the server (the solver and the backward map).
    /// </summary>
    internal IActionResult SolverAnswerUnmappable(string reduction, SolverAnswerUnmappableException ex) {
        _logger?.LogError(ex, "Reduction View {Reduction}: the backward map cannot read solver {Solver}'s answer {Answer}: {Detail}",
            reduction, ex.Solver, ex.Answer, ex.Message);
        return StatusCode(StatusCodes.Status500InternalServerError,
            new { error = "solver_answer_unmappable", reduction, solver = ex.Solver, answer = ex.Answer, detail = ex.Message });
    }

    private static object ReductionParseErrorBody(string error, IReduction reduction, string expected, string received, string detail, string? problem = null) {
        return new {
            error,
            reduction = reduction.reductionName,
            problem = problem ?? reduction.reductionFrom.problemName,
            expected,
            received,
            detail
        };
    }


    /// <summary>
    /// Gets the gadget map of a reduction
    /// </summary>
    /// <param name="reduction" example = "SipserReduceToCliqueStandard">reduction to use</param>
    /// <param name="instance" example = "(x1 | !x2 | x3) &amp; (!x1 | x3 | x1) &amp; (x2 | !x3 | x1)">the instance of the problem</param>
    /// <returns>gadget map</returns>
    [HttpPost("gadgets")]
    [ComputeJob]
    [ProducesResponseType(400)]
    [ProducesResponseType(422)]
    public async Task<IActionResult> gadgets(string reduction, [FromBody] string instance) {
        if (!Reductions.TryGetValue(reduction.ToLower(), out _))
            return BadRequest(new { error = "unknown_reduction", received = reduction });
        try {
            TimeSpan? limit = ComputeLimit;
            var (finished, body) = await Backstop(
                () => JsonSerializer.Serialize(Reduction(reduction, instance).gadgets, new JsonSerializerOptions() { WriteIndented = true }), limit);
            if (!finished)
                return ReductionTimeLimitError(limit!.Value, reduction);
            return Content(body!, "application/json");
        } catch (Exception ex) when (IsParseError(ex)) {
            return ParseError(ex);
        }
    }
}
