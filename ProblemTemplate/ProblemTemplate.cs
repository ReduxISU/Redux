using Microsoft.AspNetCore.Mvc;
using System.IO.Compression;
using System.Text.RegularExpressions;

[ApiController]
[Route("[controller]")]
[Tags("Problem Template")]
#pragma warning disable CS1591
public class ProblemTemplate : ControllerBase {
#pragma warning restore CS1591

    // Templates ship alongside the app (see the <Content> include in API.csproj),
    // so resolve them relative to the running assembly rather than the build-time
    // source path — the latter does not exist on a deployed/containerized server.
    static readonly string templatePath = Path.Combine(AppContext.BaseDirectory, "ProblemTemplate", "Templates");

    ///<summary>Returns generated files zipped together for the user to implement.</summary>
    ///<param name="problemName" example="Traveling Sales Person">Problem name</param>
    ///<response code="200">Returns the problem template with the given name.</response>
    [ProducesResponseType(typeof(ActionResult), 200)]
    [HttpGet]
    public ActionResult DownloadProblemTemplate([FromQuery] string problemName) {
        string problemNameUpper = ToUpperCase(problemName);
        string problemNamePascal = ToPascalCase(problemName);

        byte[] zip = ZipFiles(
            new Dictionary<string, string>{
                {"README.md", System.IO.File.ReadAllText($"{templatePath}/README.md")},
                {$"NPC_{problemNameUpper}/{problemNameUpper}_Class.cs", GenerateProblemTemplate(problemName, System.IO.File.ReadAllText($"{templatePath}/PROBLEM_Class.txt"))},
                {$"NPC_{problemNameUpper}/Solvers/{problemNamePascal}Solver.cs", GenerateSolverTemplate(problemNameUpper, $"{problemName} Solver", System.IO.File.ReadAllText($"{templatePath}/Solvers/ProblemSolver.txt"), isDefault: true)},
                {$"NPC_{problemNameUpper}/Verifiers/{problemNamePascal}Verifier.cs", GenerateVerifierTemplate(problemNameUpper, $"{problemName} Solution Verifier", System.IO.File.ReadAllText($"{templatePath}/Verifiers/ProblemVerifier.txt"), $"{problemName} Verifier", isDefault: true)},
                {$"NPC_{problemNameUpper}/Visualizations/{problemNamePascal}Visualization.cs", GenerateVisualizationTemplate(problemNameUpper, $"{problemName} Visualization", System.IO.File.ReadAllText($"{templatePath}/Visualizations/PROBLEMVisualization.txt"), isDefault: true)},
                {$"redux-tests/Problems/NPC_{problemNameUpper}/{problemNameUpper}_Tests.cs", GenerateProblemTemplate(problemName, System.IO.File.ReadAllText($"{templatePath}/Tests/PROBLEM_Tests.txt"))}
            }
        );

        return File(zip, "application/force-download", "ProblemTemplate.zip");
    }

    ///<summary>Returns generated files zipped together for the user to implement.</summary>
    ///<param name="problemFrom" example="SAT3">Reduce from problem</param>
    ///<param name="problemTo" example="CLIQUE">Reduce to problem</param>
    ///<param name="reductionName" example="Clique to 3 SAT reduction">Reduction name</param>
    ///<response code="200">Returns the reduction template with the given name.</response>
    [ProducesResponseType(typeof(ActionResult), 200)]
    [HttpGet("reduction")]
    public ActionResult DownloadReductionTemplate([FromQuery] string problemFrom, [FromQuery] string problemTo, [FromQuery] string reductionName) {
        string reductionNamePascal = ToPascalCase(reductionName);

        byte[] zip = ZipFiles(
            new Dictionary<string, string>{
                {$"{ProblemFolder(problemFrom)}/ReduceTo/{ProblemFolder(problemTo)}/{reductionNamePascal}.cs", GenerateReductionTemplate(problemFrom, problemTo, reductionName, System.IO.File.ReadAllText($"{templatePath}/ReduceTo/NPC_PROBLEM/Reduction.txt"))},
            }
        );

        return File(zip, "application/force-download", "ReductionTemplate.zip");
    }

    ///<summary>Returns generated files zipped together for the user to implement.</summary>
    ///<param name="problemName" example="CLIQUE">Problem name</param>
    ///<param name="solverName" example="My Clique Solver">Solver name</param>
    ///<response code="200">Returns the solver template with the given name.</response>
    [ProducesResponseType(typeof(ActionResult), 200)]
    [HttpGet("solver")]
    public ActionResult DownloadSolverTemplate([FromQuery] string problemName, [FromQuery] string solverName) {
        string solverNamePascal = ToPascalCase(solverName);

        byte[] zip = ZipFiles(
            new Dictionary<string, string>{
                {$"{ProblemFolder(problemName)}/Solvers/{solverNamePascal}.cs", GenerateSolverTemplate(problemName, solverName, System.IO.File.ReadAllText($"{templatePath}/Solvers/ProblemSolver.txt"))},
                {"README.md", System.IO.File.ReadAllText($"{templatePath}/README.md")},
            }
        );

        return File(zip, "application/force-download", "SolverTemplate.zip");
    }

    ///<summary>Returns generated files zipped together for the user to implement.</summary>
    ///<param name="problemName" example="CLIQUE">Problem name</param>
    ///<param name="verifierName" example="Clique Solution Verifier">Verifier name. It must be "&lt;problem name&gt; Solution Verifier" or "&lt;problem name&gt; Optimality Verifier" (checked by NamingConvention_Tests).</param>
    ///<response code="200">Returns the verifier template with the given name.</response>
    [ProducesResponseType(typeof(ActionResult), 200)]
    [HttpGet("verifier")]
    public ActionResult DownloadVerifierTemplate([FromQuery] string problemName, [FromQuery] string verifierName) {
        string verifierNamePascal = ToPascalCase(verifierName);

        byte[] zip = ZipFiles(
            new Dictionary<string, string>{
                {$"{ProblemFolder(problemName)}/Verifiers/{verifierNamePascal}.cs", GenerateVerifierTemplate(problemName, verifierName, System.IO.File.ReadAllText($"{templatePath}/Verifiers/ProblemVerifier.txt"))},
                {"README.md", System.IO.File.ReadAllText($"{templatePath}/README.md")},
            }
        );

        return File(zip, "application/force-download", "VerifierTemplate.zip");
    }

    ///<summary>Returns generated files zipped together for the user to implement.</summary>
    ///<param name="problemName" example="CLIQUE">Problem name</param>
    ///<param name="visualizationName" example="My Clique Visualization">Visualization name</param>
    ///<response code="200">Returns the visualization template with the given name.</response>
    [ProducesResponseType(typeof(ActionResult), 200)]
    [HttpGet("visualization")]
    public ActionResult DownloadVisualizationTemplate([FromQuery] string problemName, [FromQuery] string visualizationName) {
        string visualizationNamePascal = ToPascalCase(visualizationName);

        byte[] zip = ZipFiles(
            new Dictionary<string, string>{
                {$"{ProblemFolder(problemName)}/Visualizations/{visualizationNamePascal}.cs", GenerateVisualizationTemplate(problemName, visualizationName, System.IO.File.ReadAllText($"{templatePath}/Visualizations/PROBLEMVisualization.txt"))},
                {"README.md", System.IO.File.ReadAllText($"{templatePath}/README.md")},
            }
        );

        return File(zip, "application/force-download", "VisualizationTemplate.zip");
    }

    // The namespace of a problem's own folder, e.g. API.Problems.P.P_DFA. A helper problem nested deeper
    // (API.Problems.NPComplete.NPC_CLIQUE.Inherited) counts as its parent folder's. A problem Redux doesn't
    // have yet gets the NP-complete namespace, where new problems start.
    static string ProblemNamespace(string problemName) {
        if (ProblemProvider.Problems.TryGetValue(problemName.ToLower(), out var type)) {
            string[] parts = (type.Namespace ?? "").Split('.');
            if (parts is ["API", "Problems", _, _, ..])
                return string.Join('.', parts[..4]);
        }
        return $"API.Problems.NPComplete.NPC_{problemName}";
    }

    // The problem's folder, e.g. P_DFA: the last part of its namespace.
    static string ProblemFolder(string problemName) => ProblemNamespace(problemName).Split('.')[^1];

    static string GenerateProblemTemplate(string problemName, string template) {
        if (string.IsNullOrEmpty(problemName)) {
            problemName = "Problem";
        }

        return template
            .Replace("{NAME_UPPERCASE}", ToUpperCase(problemName))
            .Replace("{NAME_PASCAL_CASE}", ToPascalCase(problemName))
            .Replace("{NAME_CAMEL_CASE}", ToCamelCase(problemName))
            .Replace("{NAME}", problemName);
    }

    // The {DEFAULT_FOR} line. A new problem's own solver/verifier/visualization are its defaults. One
    // downloaded on its own is usually an extra for a problem that already has a default, and a second
    // [DefaultFor] for the same problem fails DefaultFor_Tests, so it only gets a comment saying how.
    static string DefaultForLine(string problemName, string kind, bool isDefault) => isDefault
        ? $"[DefaultFor(typeof({problemName}))]"
        : $"// To make this {problemName}'s default {kind}, add [DefaultFor(typeof({problemName}))] above the class.\n" +
          $"// Only for a problem that implements plain IProblem and has no default {kind} yet.";

    static string GenerateSolverTemplate(string problemName, string solverName, string template, bool isDefault = false) {
        if (string.IsNullOrEmpty(problemName)) {
            problemName = "Problem";
        }
        if (string.IsNullOrEmpty(solverName)) {
            solverName = "Problem";
        }

        return template
            .Replace("{DEFAULT_FOR}", DefaultForLine(problemName, "solver", isDefault))
            .Replace("{PROBLEM_NAMESPACE}", ProblemNamespace(problemName))
            .Replace("{PROBLEM}", problemName)
            .Replace("{SOLVER}", solverName)
            .Replace("{SOLVER_PASCAL_CASE}", ToPascalCase(solverName));
    }

    // className overrides the name the class (and its file) are derived from; by default it is the display name.
    static string GenerateVerifierTemplate(string problemName, string verifierName, string template, string? className = null, bool isDefault = false) {
        if (string.IsNullOrEmpty(problemName)) {
            problemName = "Problem";
        }
        if (string.IsNullOrEmpty(verifierName)) {
            verifierName = "Problem";
        }

        return template
            .Replace("{DEFAULT_FOR}", DefaultForLine(problemName, "verifier", isDefault))
            .Replace("{PROBLEM_NAMESPACE}", ProblemNamespace(problemName))
            .Replace("{PROBLEM}", problemName)
            .Replace("{VERIFIER}", verifierName)
            .Replace("{VERIFIER_PASCAL_CASE}", ToPascalCase(className ?? verifierName));
    }

    static string GenerateVisualizationTemplate(string problemName, string visualizationName, string template, bool isDefault = false) {
        if (string.IsNullOrEmpty(problemName)) {
            problemName = "Problem";
        }
        if (string.IsNullOrEmpty(visualizationName)) {
            visualizationName = "Problem";
        }

        return template
            .Replace("{DEFAULT_FOR}", DefaultForLine(problemName, "visualization", isDefault))
            .Replace("{PROBLEM_NAMESPACE}", ProblemNamespace(problemName))
            .Replace("{PROBLEM}", problemName)
            .Replace("{VISUALIZATION}", visualizationName)
            .Replace("{VISUALIZATION_PASCAL_CASE}", ToPascalCase(visualizationName));
    }

    static string GenerateReductionTemplate(string problemFrom, string problemTo, string reductionName, string template) {
        if (string.IsNullOrEmpty(reductionName)) {
            reductionName = "Reduction";
        }
        if (string.IsNullOrEmpty(problemFrom)) {
            problemFrom = "ReduceFrom";
        }
        if (string.IsNullOrEmpty(problemTo)) {
            problemTo = "ReduceTo";
        }

        return template
            .Replace("{REDUCE_FROM_NAMESPACE}", ProblemNamespace(problemFrom))
            .Replace("{REDUCE_TO_NAMESPACE}", ProblemNamespace(problemTo))
            .Replace("{REDUCE_TO_FOLDER}", ProblemFolder(problemTo))
            .Replace("{REDUCE_FROM}", problemFrom)
            .Replace("{REDUCE_TO}", problemTo)
            .Replace("{REDUCTION_PASCAL_CASE}", ToPascalCase(reductionName))
            .Replace("{REDUCTION}", reductionName);
    }

    static byte[] ZipFiles(Dictionary<string, string> files) {
        using var memoryStream = new MemoryStream();
        using (var archive = new ZipArchive(memoryStream, ZipArchiveMode.Create, true)) {
            foreach (var file in files) {
                var entry = archive.CreateEntry(file.Key);
                using var entryStream = entry.Open();
                using var streamWriter = new StreamWriter(entryStream);
                streamWriter.Write(file.Value);
            }
        }

        memoryStream.Seek(0, SeekOrigin.Begin);
        return memoryStream.ToArray();
    }

    // String manipulation

    static string RemoveInvalidIdentifierChars(string name) {
        return new string((
            from c in name
            where char.IsLetterOrDigit(c) || c == '_'
            select c
       ).ToArray());
    }

    // These name classes, and a C# class name can't start with a digit, so "3SAT to Sudoku" gets a leading _.
    static string ToPascalCase(string name) {
        string pascal = FirstToUpper(RemoveInvalidIdentifierChars(Regex.Replace(name, " [a-z]", m => m.Value.ToUpper()[1..])));
        return pascal.Length > 0 && char.IsDigit(pascal[0]) ? $"_{pascal}" : pascal;
    }

    static string ToCamelCase(string name) {
        return FirstToLower(ToPascalCase(name));
    }

    static string ToUpperCase(string s) {
        return RemoveInvalidIdentifierChars(s).ToUpper();
    }

    static string FirstToUpper(string s) {
        if (string.IsNullOrEmpty(s)) {
            return s;
        }
        return s.First().ToString().ToUpper() + s[1..];
    }

    static string FirstToLower(string s) {
        if (string.IsNullOrEmpty(s)) {
            return s;
        }
        return s.First().ToString().ToLower() + s[1..];
    }
}
