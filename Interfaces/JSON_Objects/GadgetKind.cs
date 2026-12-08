using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace API.Interfaces.JSON_Objects;

/// <summary>
/// The one shared list of what a gadget can be, so every reduction describes its construction in
/// the same words and a Reduction View can style each kind once. Serialized as camelCase strings
/// ("element", "edgeRule", "orGadget", ...). Legacy clients never see this: they read
/// <see cref="Gadget.color"/>, which each kind maps onto (see the <see cref="Gadget"/> constructors).
/// <para>
/// Each member's label, description and display order are in its <c>[Display]</c> attribute, served at
/// <c>/Navigation/GadgetKinds</c> (#1104), so a client keeps no copy of them. The label names the group a client lists
/// that kind's gadgets under, so it is plural. Every member is a real kind, the zero one (<see cref="Element"/>)
/// included: there is no "none declared" member.
/// </para>
/// </summary>
[JsonConverter(typeof(GadgetKindConverter))]
public enum GadgetKind {
    /// <summary>One piece of A becomes one piece of B (legacy color <c>ElementHighlight</c>).</summary>
    [Display(Name = "Elements", Description = "One source piece and the one target piece it becomes.", Order = 4)]
    Element,
    /// <summary>One part of A becomes a group of pieces in B (legacy color <c>ClauseHighlight</c>).</summary>
    [Display(Name = "Groups", Description = "A source piece and every target piece built for it.", Order = 2)]
    Group,
    /// <summary>A rule that decides which pairs of B get an edge.</summary>
    [Display(Name = "Edge rules", Description = "Which target edges a source piece gets.", Order = 3)]
    EdgeRule,
    /// <summary>Fixed helper pieces every instance of B gets.</summary>
    [Display(Name = "Palette", Description = "Fixed helper pieces every target gets.", Order = 5)]
    Palette,
    /// <summary>A small structure that only works if a clause has a true literal.</summary>
    [Display(Name = "Or-gadgets", Description = "A small structure that only works when its clause has a true literal.", Order = 6)]
    OrGadget,
    /// <summary>How B's number K is computed from A.</summary>
    [Display(Name = "Bounds", Description = "How the target's number is set.", Order = 1)]
    Bound,
}

// JsonStringEnumConverter<T> takes its naming policy through the constructor, which the
// [JsonConverter] attribute cannot supply, hence this one-line subclass.
/// <summary>Writes <see cref="GadgetKind"/> as a camelCase string.</summary>
public sealed class GadgetKindConverter : JsonStringEnumConverter<GadgetKind> {
    /// <summary>Creates the converter used by the <see cref="GadgetKind"/> attribute.</summary>
    public GadgetKindConverter() : base(JsonNamingPolicy.CamelCase, allowIntegerValues: false) { }
}
