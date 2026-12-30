using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Reflection;
using System.Text.Json;
using API.Interfaces;
using API.Interfaces.JSON_Objects;
using Xunit;

namespace redux_tests;
#pragma warning disable CS1591

// /Navigation/GadgetKinds (#1104) serves GadgetKind's labels, descriptions and display order, so Redux_Frontend keeps
// no copy of them. These tests hold every member to having them, and hold the served names to the strings a
// reduction's gadgets actually send.
public class GadgetKinds_Endpoint_Tests : IClassFixture<AppFactory> {
    private readonly HttpClient _client;

    public GadgetKinds_Endpoint_Tests(AppFactory factory) {
        _client = factory.CreateClient();
    }

    private async Task<TagOption[]> Kinds() {
        var response = await _client.GetAsync("/Navigation/GadgetKinds", TestContext.Current.CancellationToken);
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, body);
        return JsonSerializer.Deserialize<TagOption[]>(body, JsonSerializerOptions.Web)!;
    }

    [Fact]
    public void EveryGadgetKind_HasALabelADescriptionAndAnOrder() {
        foreach (var field in typeof(GadgetKind).GetFields(BindingFlags.Public | BindingFlags.Static)) {
            var display = field.GetCustomAttribute<DisplayAttribute>();
            Assert.True(display != null, $"GadgetKind.{field.Name} needs a [Display] with Name, Description and Order");
            Assert.False(string.IsNullOrWhiteSpace(display.GetName()), $"GadgetKind.{field.Name} needs a Name");
            Assert.False(string.IsNullOrWhiteSpace(display.GetDescription()), $"GadgetKind.{field.Name} needs a Description");
            Assert.True(display.GetOrder() != null, $"GadgetKind.{field.Name} needs an Order");
        }
    }

    [Fact]
    public void GadgetKindOrders_AreAllDifferent() {
        var orders = typeof(GadgetKind).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(f => f.GetCustomAttribute<DisplayAttribute>()?.GetOrder()).ToList();
        Assert.Equal(orders.Count, orders.Distinct().Count());
    }

    [Fact]
    public async Task ServesEveryKind_ZeroIncluded_NamedByItsWireValue() {
        var kinds = await Kinds();
        // The names a gadget sends as gadgetKind, written by GadgetKind's own converter.
        var wireNames = Enum.GetValues<GadgetKind>().Select(k => JsonSerializer.Deserialize<string>(JsonSerializer.Serialize(k))!);
        Assert.Equal(wireNames.Order(StringComparer.Ordinal), kinds.Select(k => k.Name).Order(StringComparer.Ordinal));
        Assert.Contains(kinds, k => k.Name == "element");
    }

    [Fact]
    public async Task ServesKindsInDisplayOrder_WithTheirLabelsAndDescriptions() {
        var kinds = await Kinds();
        Assert.Equal(["bound", "group", "edgeRule", "element", "palette", "orGadget"], kinds.Select(k => k.Name));
        Assert.Equal(["Bounds", "Groups", "Edge rules", "Elements", "Palette", "Or-gadgets"], kinds.Select(k => k.Label));
        Assert.All(kinds, k => Assert.False(string.IsNullOrWhiteSpace(k.Description)));
        Assert.All(kinds, k => Assert.Null(k.Group));
    }

    [Fact]
    public async Task IsNotATag_SoTagVocabularyLeavesItOut() {
        var response = await _client.GetAsync("/Navigation/TagVocabulary", TestContext.Current.CancellationToken);
        var vocabulary = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement;
        Assert.False(vocabulary.TryGetProperty("gadgetKind", out _));
    }
}
