using System.Net;
using System.Reflection;
using System.Text.Json;
using API.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace redux_tests;
#pragma warning disable CS1591

// /Navigation/TagVocabulary (#931) serves TagVocabulary: every registered tag enum, each value with its label, description
// and group. These tests hold it to TagVocabulary, and hold the older bare name lists (Nav_Enums.cs, VisualizationTypes)
// to the registry, so the labelled list and the bare lists can't disagree and no served enum goes without labels.
public class TagVocabulary_Endpoint_Tests : IClassFixture<AppFactory> {
    private readonly AppFactory _factory;
    private readonly HttpClient _client;

    public TagVocabulary_Endpoint_Tests(AppFactory factory) {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private async Task<string> GetBody(string url) {
        var response = await _client.GetAsync(url, TestContext.Current.CancellationToken);
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{url}: {body}");
        return body;
    }

    private async Task<Dictionary<string, TagOption[]>> Vocabulary() =>
        JsonSerializer.Deserialize<Dictionary<string, TagOption[]>>(await GetBody("/Navigation/TagVocabulary"), JsonSerializerOptions.Web)!;

    private static string Key(Type tagEnum) => JsonNamingPolicy.CamelCase.ConvertName(tagEnum.Name);

    // Every parameterless Navigation GET documented as a string array, called the way a client sees every value
    // (includePictures=true where the endpoint takes it), with the enum whose names it serves if it serves one's.
    // Found from the app's routes rather than listed, so a new enum list endpoint is checked without being added here.
    private async Task<List<(string Url, string[] Names, Type? Enum)>> NameLists() {
        var enums = typeof(TagVocabulary).Assembly.GetTypes().Where(t => t.IsEnum).ToList();
        var lists = new List<(string, string[], Type?)>();
        var actions = _factory.Services.GetRequiredService<IActionDescriptorCollectionProvider>()
            .ActionDescriptors.Items.OfType<ControllerActionDescriptor>();
        foreach (var action in actions) {
            var template = action.AttributeRouteInfo?.Template;
            var parameters = action.MethodInfo.GetParameters();
            if (template == null || !template.StartsWith("Navigation/", StringComparison.Ordinal)
                || action.MethodInfo.GetCustomAttribute<HttpGetAttribute>() == null
                || !action.MethodInfo.GetCustomAttributes<ProducesResponseTypeAttribute>().Any(p => p.Type == typeof(string[]))
                || parameters.Any(p => !p.HasDefaultValue))
                continue;
            string url = "/" + template + (parameters.Any(p => p.Name == "includePictures") ? "?includePictures=true" : "");
            var names = JsonSerializer.Deserialize<string[]>(await GetBody(url))!;
            lists.Add((url, names, enums.FirstOrDefault(e => Enum.GetNames(e).Order(StringComparer.Ordinal).SequenceEqual(names))));
        }
        return lists;
    }

    // ── The labelled list ─────────────────────────────────────────────────────

    [Fact]
    public async Task ServesOneEntryPerRegisteredEnum_EqualToItsOptions() {
        var vocabulary = await Vocabulary();
        Assert.Equal(TagVocabulary.Enums.Select(Key), vocabulary.Keys);
        foreach (var tagEnum in TagVocabulary.Enums)
            Assert.Equal(TagVocabulary.Options(tagEnum), vocabulary[Key(tagEnum)]);
    }

    // The JSON a client reads: camelCase keys and exactly the four option fields, with "group": null when ungrouped.
    [Fact]
    public async Task EachOption_HasExactlyNameLabelDescriptionAndGroup() {
        using var doc = JsonDocument.Parse(await GetBody("/Navigation/TagVocabulary"));
        foreach (var entry in doc.RootElement.EnumerateObject())
            foreach (var option in entry.Value.EnumerateArray())
                Assert.Equal(["name", "label", "description", "group"], option.EnumerateObject().Select(p => p.Name));
        var bruteForce = doc.RootElement.GetProperty("solverType").EnumerateArray()
            .Single(o => o.GetProperty("name").GetString() == nameof(SolverType.BruteForce));
        Assert.Equal(JsonValueKind.Null, bruteForce.GetProperty("group").ValueKind);
    }

    [Fact]
    public async Task SpotChecks_WhatAReaderSees() {
        var vocabulary = await Vocabulary();
        Assert.Equal(
            new (string, string, string?)[] { ("P", "P", "Classical"), ("PComplete", "P-Complete", "Classical"),
                ("NP", "NP", "Classical"), ("NPComplete", "NP-Complete", "Classical"), ("NPHard", "NP-Hard", "Classical") },
            vocabulary["complexityClass"].Take(5).Select(o => (o.Name, o.Label, o.Group)));
        Assert.Contains(vocabulary["complexityClass"], o => o.Name == "SharpP" && o.Label == "#P");
        Assert.Contains(vocabulary["solverType"], o => o.Name == "BruteForce" && o.Label == "Brute Force");
        Assert.Equal(["Decision", "Optimization", "Counting"], vocabulary["problemVariant"].Select(o => o.Name));
        Assert.Contains(vocabulary["problemVariant"], o => o.Name == "Counting" && o.Description.StartsWith("Asks how many solutions"));
        Assert.DoesNotContain(vocabulary["solverType"], o => o.Name == nameof(SolverType.Unclassified));
    }

    // ── The bare name lists ───────────────────────────────────────────────────

    // Replaces a hand list of the served enums: any Navigation list that serves an enum's names serves a registered one,
    // so its values have labels, descriptions and a place in /Navigation/TagVocabulary, or a superseded one kept for an
    // older client (TagVocabulary.Superseded), whose names are checked against its replacement below.
    [Fact]
    public async Task EveryEnumANavigationListServes_IsRegistered() {
        var served = (await NameLists()).Where(l => l.Enum != null).ToList();
        Assert.NotEmpty(served);
        var missing = served.Where(l => !TagVocabulary.Enums.Contains(l.Enum!) && !TagVocabulary.Superseded.ContainsKey(l.Enum!))
            .Select(l => $"{l.Enum!.Name} ({l.Url})").ToList();
        Assert.True(missing.Count == 0,
            $"Served by a Navigation list but missing from TagVocabulary.Enums: {string.Join(", ", missing)}. " +
            "Add each to that list (Interfaces/TagVocabulary.cs) and give its members [Display] descriptions.");
    }

    // The labelled list and a bare list of the same enum name the same values, apart from the bare list's zero member.
    // A superseded enum's bare list names only values of its replacement, so a client finds each one's label there.
    [Fact]
    public async Task TheLabelledListAndEachBareList_NameTheSameValues() {
        var vocabulary = await Vocabulary();
        foreach (var (url, names, tagEnum) in (await NameLists()).Where(l => l.Enum != null)) {
            if (TagVocabulary.Superseded.TryGetValue(tagEnum!, out var replacement)) {
                var replacementNames = vocabulary[Key(replacement)].Select(o => o.Name).Append(Enum.GetName(replacement, 0)!).ToList();
                Assert.All(names, n => Assert.Contains(n, replacementNames));
                continue;
            }
            var labelled = vocabulary[Key(tagEnum!)].Select(o => o.Name).ToList();
            Assert.All(labelled, n => Assert.Contains(n, names));
            Assert.Equal([Enum.GetName(tagEnum!, 0)!], names.Except(labelled));
        }
    }

    // Every superseded enum is still served by a bare list (else its entry and the enum can go), is no longer
    // registered, and is replaced by a registered enum.
    [Fact]
    public async Task EverySupersededEnum_IsStillServedAndReplacedByARegisteredOne() {
        var served = (await NameLists()).Where(l => l.Enum != null).Select(l => l.Enum!).ToHashSet();
        Assert.All(TagVocabulary.Superseded, entry => {
            Assert.True(served.Contains(entry.Key),
                $"{entry.Key.Name} is in TagVocabulary.Superseded but no Navigation list serves it any more: remove the entry.");
            Assert.DoesNotContain(entry.Key, TagVocabulary.Enums);
            Assert.Contains(entry.Value, TagVocabulary.Enums);
        });
    }
}
