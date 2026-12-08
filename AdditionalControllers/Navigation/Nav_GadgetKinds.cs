using Microsoft.AspNetCore.Mvc;
using System.Text.Json;
using API.Interfaces;
using API.Interfaces.JSON_Objects;

// Every gadget kind's label, description and display order (#1104), read from GadgetKind's [Display] attributes the
// same way /Navigation/TagVocabulary reads the tag enums (TagVocabulary.Options), so clients need no copy of their own.
// A separate list, not part of TagVocabulary: a gadget kind describes a part of one reduction's construction, not a
// tag anything is filtered by.

// Get the label, description and display order of every gadget kind.
[ApiController]
[Route("Navigation/[controller]")]
[Tags("- Navigation (Enums)")]
#pragma warning disable CS1591

public class GadgetKindsController : ControllerBase {
#pragma warning restore CS1591

    // camelCase option fields (name, label, description, group), as /Navigation/TagVocabulary writes them.
    private static readonly JsonSerializerOptions JsonOptions = new() {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    /// <summary>
    /// The gadget kinds in display order, each named by the exact string a reduction's gadgets send as their
    /// <c>gadgetKind</c> ("edgeRule"), which GadgetKind's own converter writes, so the two can't differ.
    /// </summary>
    internal static IReadOnlyList<TagOption> Kinds() =>
        TagVocabulary.Options(typeof(GadgetKind), zeroIsNone: false)
            .Select(option => option with { Name = JsonSerializer.Deserialize<string>(JsonSerializer.Serialize(Enum.Parse<GadgetKind>(option.Name)))! })
            .ToList();

    ///<summary>Returns every gadget kind in display order with its label (the plural heading its gadgets are listed under), plain-words description and group (always null). name is the value a reduction's gadgets send as gadgetKind ("bound", "edgeRule", ...).</summary>
    ///<response code="200">Returns an array of { name, label, description, group }</response>

    [ProducesResponseType(typeof(TagOption[]), 200)]
    [HttpGet]
    public IActionResult Get() => Content(JsonSerializer.Serialize(Kinds(), JsonOptions), "application/json");
}
