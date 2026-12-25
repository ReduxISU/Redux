using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Reflection;
using System.Text.Json;
using API.Interfaces;
using Xunit;

namespace redux_tests;
#pragma warning disable CS1591

// Guards for tag sets (#914, #842, Redux#1109): ProblemType, ProblemVariant, ComplexityClass, SolverType,
// ReductionType and VisualizationType are [Flags] enums, written as a list in enum order (problemTypes,
// complexityClasses, solverTypes, ...)
// next to a deprecated single field that holds the first tag. See Interfaces/Tags.cs.
[Trait("Category", "Metadata")]
public class Tags_Tests : IClassFixture<AppFactory> {
    private readonly HttpClient _client;

    public Tags_Tests(AppFactory factory) {
        _client = factory.CreateClient();
    }

    public static TheoryData<Type> TagEnums() => new(Tags.Sets.Keys);

    // ── The enums themselves ──────────────────────────────────────────────────

    // Tags.Names lists tags by value, so value order must be declared order, and each member one bit.
    [Theory]
    [MemberData(nameof(TagEnums))]
    public void TagEnum_IsFlagsWithOneBitPerMemberInDeclaredOrder(Type tagEnum) {
        Assert.True(tagEnum.IsDefined(typeof(FlagsAttribute)), $"{tagEnum.Name} must be [Flags].");

        var values = tagEnum.GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(f => Convert.ToUInt64(f.GetValue(null)))
            .ToList();
        Assert.Equal(0UL, values[0]);
        for (int i = 1; i < values.Count; i++) {
            Assert.True(ulong.IsPow2(values[i]), $"{tagEnum.Name} member {i} is {values[i]}, not a power of two.");
            Assert.True(values[i] > values[i - 1], $"{tagEnum.Name} members must be declared in ascending order.");
        }
    }

    // ── Tags.Names / Tags.First ───────────────────────────────────────────────

    [Fact]
    public void Names_AreInEnumOrderWhateverOrderTheFlagsAreWritten() {
        Assert.Equal(new[] { "Greedy", "Heuristic" }, Tags.Names(SolverType.Greedy | SolverType.Heuristic));
        Assert.Equal(new[] { "Greedy", "Heuristic" }, Tags.Names(SolverType.Heuristic | SolverType.Greedy));
        Assert.Equal(new[] { "Approximation", "Stochastic", "Parameterized" },
            Tags.Names(SolverType.Parameterized | SolverType.Approximation | SolverType.Stochastic));
    }

    [Fact]
    public void Names_OfAnEmptySetIsTheZeroMemberAlone() {
        Assert.Equal(new[] { "Unclassified" }, Tags.Names(SolverType.Unclassified));
        Assert.Equal(new[] { "Unclassified" }, Tags.Names(ProblemVariant.Unclassified));
        Assert.Equal(new[] { "Unimplemented" }, Tags.Names(VisualizationType.Unimplemented));
    }

    [Fact]
    public void First_IsTheFirstTagInEnumOrder() {
        Assert.Equal("Greedy", Tags.First(SolverType.Approximation | SolverType.Greedy));
        Assert.Equal("Restriction", Tags.First(ReductionType.ComponentDesign | ReductionType.Restriction));
        Assert.Equal("GraphTheory", Tags.First(ProblemType.Logic | ProblemType.GraphTheory));
        Assert.Equal("NPHard", Tags.First(ComplexityClass.APXComplete | ComplexityClass.NPHard));
    }

    // Never the comma-joined "NPHard, APXComplete" that ComplexityClass.ToString() gives.
    [Fact]
    public void Names_OfTwoComplexityClassesAreBothNamesInEnumOrder() {
        Assert.Equal(new[] { "NPHard", "APXComplete" }, Tags.Names(ComplexityClass.APXComplete | ComplexityClass.NPHard));
        Assert.Equal(new[] { "NP", "CoNP" }, Tags.Names(ComplexityClass.CoNP | ComplexityClass.NP));
        Assert.Equal(new[] { "Unclassified" }, Tags.Names(ComplexityClass.Unclassified));
    }

    // Corbin's case on #1112: PComplete has a higher bit than BQP, but the P/NP class leads both the list and the
    // deprecated single field, because ComplexityClass orders by [Display(Order)], not by bit.
    [Fact]
    public void ComplexityClass_PutsThePNPClassFirstWhateverItsBit() {
        Assert.True((ulong)ComplexityClass.BQP < (ulong)ComplexityClass.PComplete);
        Assert.Equal(new[] { "PComplete", "BQP" }, Tags.Names(ComplexityClass.PComplete | ComplexityClass.BQP));
        Assert.Equal("PComplete", Tags.First(ComplexityClass.PComplete | ComplexityClass.BQP));
    }

    // Every P/NP class comes before every other class, so the single field always shows the P/NP class when there is one.
    [Fact]
    public void ComplexityClass_EveryPNPClassComesBeforeEveryOtherClass() {
        ComplexityClass[] pnp = [ComplexityClass.P, ComplexityClass.PComplete, ComplexityClass.NP,
            ComplexityClass.NPComplete, ComplexityClass.NPHard];
        foreach (ComplexityClass c in pnp) {
            foreach (ComplexityClass other in Enum.GetValues<ComplexityClass>()) {
                if (other == ComplexityClass.Unclassified || pnp.Contains(other)) continue;
                Assert.Equal(c.ToString(), Tags.First(c | other));
            }
        }
    }

    [Fact]
    public void ListName_IsThePluralOfTheSingleField() {
        Assert.Equal("solverTypes", Tags.ListName("solverType"));
        Assert.Equal("complexityClasses", Tags.ListName("complexityClass"));
    }

    // ── Serialization ─────────────────────────────────────────────────────────

    private sealed class Tagged {
        public string name { get; init; } = "";
        public SolverType solverType { get; init; }
        public ProblemVariant problemVariant { get; init; }
        public int after { get; init; }
    }

    private sealed class Classed {
        public ComplexityClass complexityClass { get; init; }
        public int after { get; init; }
    }

    private static readonly JsonSerializerOptions WithLists = TagListJson.Apply(new JsonSerializerOptions());

    [Fact]
    public void Json_PutsTheListRightAfterTheSingleFieldAndDropsTheVariantSingleField() {
        var json = JsonSerializer.Serialize(new Tagged {
            name = "x",
            solverType = SolverType.Stochastic | SolverType.Heuristic,
            problemVariant = ProblemVariant.Optimization | ProblemVariant.Decision,
            after = 1,
        }, WithLists);

        Assert.Equal(
            """{"name":"x","solverType":"Heuristic","solverTypes":["Heuristic","Stochastic"],"problemVariants":["Decision","Optimization"],"after":1}""",
            json);
    }

    // A problem in two classes (Redux#1109): the single field Redux_GUI reads stays the P/NP class, and the
    // list holds both.
    [Fact]
    public void Json_TwoComplexityClassesWriteTheFirstAsTheSingleFieldAndBothAsComplexityClasses() {
        var json = JsonSerializer.Serialize(new Classed {
            complexityClass = ComplexityClass.APXComplete | ComplexityClass.NPHard,
            after = 1,
        }, WithLists);

        Assert.Equal(
            """{"complexityClass":"NPHard","complexityClasses":["NPHard","APXComplete"],"after":1}""",
            json);
    }

    [Fact]
    public void Json_IsByteIdenticalForTheSameSetWrittenInEitherOrder() {
        var a = JsonSerializer.Serialize(new Tagged { solverType = SolverType.Greedy | SolverType.Approximation }, WithLists);
        var b = JsonSerializer.Serialize(new Tagged { solverType = SolverType.Approximation | SolverType.Greedy }, WithLists);
        Assert.Equal(a, b);
    }

    // The converter alone (no TagListJson) writes the first tag, never JsonStringEnumConverter's "A, B".
    [Fact]
    public void Json_SingleFieldIsTheFirstTagEvenWithoutTheListModifier() {
        var json = JsonSerializer.Serialize(new Tagged { solverType = SolverType.Stochastic | SolverType.Heuristic });
        Assert.Contains("\"solverType\":\"Heuristic\"", json);
        Assert.DoesNotContain("Heuristic, Stochastic", json);
    }

    [Fact]
    public void Json_ReadsASingleNameOrACommaJoinedSet() {
        Assert.Equal(SolverType.Greedy, JsonSerializer.Deserialize<SolverType>("\"Greedy\""));
        Assert.Equal(SolverType.Greedy | SolverType.Heuristic, JsonSerializer.Deserialize<SolverType>("\"Heuristic, Greedy\""));
    }

    // ── Live endpoints ────────────────────────────────────────────────────────

    private static readonly Dictionary<string, Type> EnumOf = new() {
        ["problemType"] = typeof(ProblemType),
        ["problemVariant"] = typeof(ProblemVariant),
        ["complexityClass"] = typeof(ComplexityClass),
        ["solverType"] = typeof(SolverType),
        ["reductionType"] = typeof(ReductionType),
        ["visualizationType"] = typeof(VisualizationType),
    };

    // The order a list must follow: each member's [Display(Order)] where the enum gives one (ComplexityClass does), otherwise
    // its value. Read from the attributes here rather than through Tags, so the check stays independent of the code it checks.
    private static List<string> EnumOrder(Type type) =>
        Enum.GetNames(type).OrderBy(n => type.GetField(n)!.GetCustomAttribute<DisplayAttribute>()?.GetOrder() ?? int.MaxValue).ToList();

    // Every object in the tree that carries a tag: its single field (if any) is one name with no comma, has the
    // list beside it and equals the list's first entry, and the list is non-empty, known names, strictly in enum order.
    private static void CheckTags(JsonElement element, string path, List<string> failures, ref int checkedLists) {
        if (element.ValueKind == JsonValueKind.Array) {
            int i = 0;
            foreach (var item in element.EnumerateArray()) CheckTags(item, $"{path}[{i++}]", failures, ref checkedLists);
            return;
        }
        if (element.ValueKind != JsonValueKind.Object) return;

        foreach (var (single, type) in EnumOf) {
            bool hasSingle = element.TryGetProperty(single, out var singleValue);
            if (hasSingle && singleValue.ValueKind == JsonValueKind.String && singleValue.GetString()!.Contains(','))
                failures.Add($"{path}.{single} = \"{singleValue.GetString()}\" contains a comma.");
            if (single == "problemVariant" && hasSingle)
                failures.Add($"{path} has a single problemVariant field; it is written only as problemVariants.");
            if (!element.TryGetProperty(Tags.ListName(single), out var list)) {
                if (hasSingle) failures.Add($"{path}.{single} has no {Tags.ListName(single)} list beside it.");
                continue;
            }

            checkedLists++;
            var names = list.EnumerateArray().Select(n => n.GetString()!).ToList();
            var order = EnumOrder(type);
            if (names.Count == 0 || names.Any(n => !order.Contains(n)))
                failures.Add($"{path}.{Tags.ListName(single)} = [{string.Join(", ", names)}] is empty or has an unknown name.");
            else if (!names.Zip(names.Skip(1)).All(p => order.IndexOf(p.First) < order.IndexOf(p.Second)))
                failures.Add($"{path}.{Tags.ListName(single)} = [{string.Join(", ", names)}] is not in enum order.");
            if (hasSingle && names.Count > 0 && singleValue.GetString() != names[0])
                failures.Add($"{path}.{single} = \"{singleValue.GetString()}\" but {Tags.ListName(single)} starts with \"{names[0]}\".");
        }

        foreach (var property in element.EnumerateObject())
            CheckTags(property.Value, $"{path}.{property.Name}", failures, ref checkedLists);
    }

    // PComplete has the higher bit but the earlier display order, so this list is right as written and wrong reversed.
    [Fact]
    public void CheckTags_FollowsDisplayOrderNotBitOrder() {
        AssertTags(JsonSerializer.SerializeToElement(
            new Classed { complexityClass = ComplexityClass.PComplete | ComplexityClass.BQP }, WithLists), "PComplete | BQP");

        var failures = new List<string>();
        int checkedLists = 0;
        CheckTags(JsonDocument.Parse("""{"complexityClass":"BQP","complexityClasses":["BQP","PComplete"]}""").RootElement,
            "", failures, ref checkedLists);
        Assert.Contains("not in enum order", Assert.Single(failures));
    }

    private async Task<JsonDocument> GetJson(string url) {
        var response = await _client.GetAsync(url, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("/Navigation/Batch/allInfo")]
    [InlineData("/Navigation/Reductions")]
    public async Task Endpoint_TagListsMatchTheirSingleFieldsAndNeverHoldACommaJoinedValue(string url) {
        using var doc = await GetJson(url);
        var failures = new List<string>();
        int checkedLists = 0;
        CheckTags(doc.RootElement, "", failures, ref checkedLists);

        Assert.True(checkedLists > 0, $"Found no tag lists in {url}.");
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    private static void AssertTags(JsonElement root, string where) {
        var failures = new List<string>();
        int checkedLists = 0;
        CheckTags(root, "", failures, ref checkedLists);
        Assert.True(checkedLists > 0, $"Found no tag lists in {where}.");
        Assert.True(failures.Count == 0, where + ":\n" + string.Join("\n", failures));
    }

    private async Task<(HttpStatusCode Status, string Body)> Post(string url, string instance) {
        var content = new StringContent(JsonSerializer.Serialize(instance), System.Text.Encoding.UTF8, "application/json");
        var response = await _client.PostAsync(url, content, TestContext.Current.CancellationToken);
        return (response.StatusCode, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    // /reduce writes the reduction through IReduction with its own options (#945 review): every tag in it, the
    // problems' and their defaults' included, has its list, for both kinds of client.
    [Fact]
    public async Task Reduce_EveryReductionsTagsHaveTheirLists() {
        int reduced = 0;
        foreach (var (name, type) in ProblemProvider.Reductions) {
            string instance;
            try { instance = ((IReduction)Activator.CreateInstance(type)!).reductionFrom.defaultInstance; } catch { continue; }
            foreach (var includePictures in new[] { false, true }) {
                string url = $"/ProblemProvider/reduce?reduction={name}&includePictures={includePictures}";
                var (status, body) = await Post(url, instance);
                if (status != HttpStatusCode.OK) continue;
                using var doc = JsonDocument.Parse(body);
                AssertTags(doc.RootElement, url);
                reduced++;
            }
        }
        Assert.True(reduced > 20, $"Only {reduced} /reduce calls answered 200.");
    }

    [Fact]
    public async Task Reduce_HasEveryTagListOfTheReductionAndItsProblems() {
        var (status, body) = await Post("/ProblemProvider/reduce?reduction=SipserReduceToCliqueStandard",
            ((IReduction)Activator.CreateInstance(ProblemProvider.Reductions["sipserreducetocliquestandard"])!).reductionFrom.defaultInstance);
        Assert.Equal(HttpStatusCode.OK, status);
        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;
        Assert.Equal(root.GetProperty("reductionType").GetString(), root.GetProperty("reductionTypes")[0].GetString());
        Assert.Equal(root.GetProperty("visualization").GetProperty("visualizationType").GetString(),
            root.GetProperty("visualization").GetProperty("visualizationTypes")[0].GetString());
        foreach (var side in new[] { "reductionFrom", "reductionTo" }) {
            var problem = root.GetProperty(side);
            Assert.Equal(problem.GetProperty("problemType").GetString(), problem.GetProperty("problemTypes")[0].GetString());
            Assert.Equal(JsonValueKind.Array, problem.GetProperty("problemVariants").ValueKind);
            Assert.False(problem.TryGetProperty("problemVariant", out _));
            Assert.Equal(problem.GetProperty("defaultSolver").GetProperty("solverType").GetString(),
                problem.GetProperty("defaultSolver").GetProperty("solverTypes")[0].GetString());
        }
    }

    [Theory]
    [InlineData("/ProblemProvider/info?interface=VERTEXCOVER")]
    [InlineData("/ProblemProvider/info?interface=SipserReduceToCliqueStandard")]
    [InlineData("/ProblemProvider/info?interface=BinPackingFFD")]
    [InlineData("/ProblemProvider/info?interface=CliqueDefaultVisualization")]
    [InlineData("/Navigation/Batch/allInfo?includePictures=true")]
    public async Task Get_EveryTagHasItsList(string url) {
        using var doc = await GetJson(url);
        AssertTags(doc.RootElement, url);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProblemInstance_EveryTagHasItsList(bool includePictures) {
        string url = $"/ProblemProvider/problemInstance?problem=VERTEXCOVER&includePictures={includePictures}";
        var (status, body) = await Post(url, ((IProblem)Activator.CreateInstance(ProblemProvider.Problems["vertexcover"])!).defaultInstance);
        Assert.Equal(HttpStatusCode.OK, status);
        using var doc = JsonDocument.Parse(body);
        AssertTags(doc.RootElement, url);
    }

    [Fact]
    public async Task Info_HasEveryTagListOfAProblemAndItsDefaults() {
        using var doc = await GetJson("/ProblemProvider/info?interface=VERTEXCOVER");
        var root = doc.RootElement;
        Assert.Equal("GraphTheory", root.GetProperty("problemTypes")[0].GetString());
        Assert.Equal(JsonValueKind.Array, root.GetProperty("problemVariants").ValueKind);
        Assert.False(root.TryGetProperty("problemVariant", out _));
        Assert.Equal(JsonValueKind.Array, root.GetProperty("defaultSolver").GetProperty("solverTypes").ValueKind);
        Assert.Equal(JsonValueKind.Array, root.GetProperty("defaultVisualization").GetProperty("visualizationTypes").ValueKind);
    }

    // A multi-tag solver from #842: the list holds both, the single field the first in enum order.
    [Fact]
    public async Task Info_MultiTagSolverListsEveryTypeAndKeepsTheFirstAsTheSingleField() {
        using var doc = await GetJson("/ProblemProvider/info?interface=BinPackingFFD");
        var root = doc.RootElement;
        Assert.Equal(new[] { "Greedy", "Approximation" },
            root.GetProperty("solverTypes").EnumerateArray().Select(n => n.GetString()));
        Assert.Equal("Greedy", root.GetProperty("solverType").GetString());
    }

    // DummySolver leaves solverType to ISolver's default member, which System.Text.Json does not write;
    // the list is still there.
    [Fact]
    public async Task Info_ListIsWrittenForATagLeftToTheInterfaceDefault() {
        using var doc = await GetJson("/ProblemProvider/info?interface=DummySolver");
        Assert.Equal(new[] { "Unclassified" },
            doc.RootElement.GetProperty("solverTypes").EnumerateArray().Select(n => n.GetString()));
    }

    [Fact]
    public async Task Reductions_EdgesCarryReductionTypes() {
        using var doc = await GetJson("/Navigation/Reductions");
        var edge = doc.RootElement.GetProperty("VERTEXCOVER").GetProperty("SETCOVER")[0];
        Assert.Equal(edge.GetProperty("reductionType").GetString(), edge.GetProperty("reductionTypes")[0].GetString());
    }

    [Fact]
    public async Task ProblemVariants_VocabularyEndpointListsEveryMember() {
        using var doc = await GetJson("/Navigation/ProblemVariants");
        Assert.Equal(new[] { "Counting", "Decision", "Optimization", "Unclassified" },
            doc.RootElement.EnumerateArray().Select(n => n.GetString()));
    }

    // The single-value catalogs behind the navigation endpoints use the same rule as the JSON.
    [Fact]
    public void Catalogs_SingleValueIsTheFirstTag() {
        Assert.Equal("Greedy", SolverTypeCatalog.SolverTypeByClassName.Value["BinPackingFFD"]);
        Assert.Equal(new[] { "Greedy", "Approximation" }, SolverTypeCatalog.SolverTypesByClassName.Value["BinPackingFFD"]);
        Assert.DoesNotContain(SolverTypeCatalog.SolverTypeByClassName.Value.Values, v => v.Contains(','));
        Assert.DoesNotContain(ReductionTypeCatalog.ReductionTypeByClassName.Value.Values, v => v.Contains(','));
        Assert.DoesNotContain(VisualizationTypeCatalog.ByClassName.Value.Values, v => v.Contains(','));
        Assert.DoesNotContain(ComplexityClassCatalog.ByClassName.Value.Values, v => v.Contains(','));
        Assert.All(ComplexityClassCatalog.AllByClassName.Value,
            kv => Assert.Equal(kv.Value[0], ComplexityClassCatalog.ByClassName.Value[kv.Key]));
    }

    // #1011: a top-down dynamic program declares both DynamicProgramming and Memoization, and the API lists both.
    [Fact]
    public void ChangeMakingMemo_IsDynamicProgrammingAndMemoization() {
        Assert.Equal(new[] { "DynamicProgramming", "Memoization" }, SolverTypeCatalog.SolverTypesByClassName.Value["ChangeMakingMemo"]);
        Assert.Equal("DynamicProgramming", SolverTypeCatalog.SolverTypeByClassName.Value["ChangeMakingMemo"]);
        Assert.Equal(new[] { "DynamicProgramming" }, SolverTypeCatalog.SolverTypesByClassName.Value["ChangeMakingDP"]);
    }
}
