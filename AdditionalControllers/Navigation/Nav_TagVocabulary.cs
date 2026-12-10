using Microsoft.AspNetCore.Mvc;
using System.Text.Json;
using API.Interfaces;

// Every tag value's label, description and group, for every tag enum (#931): the labelled counterpart of the bare
// name lists in Nav_Enums.cs. The response is built from TagVocabulary alone (Interfaces/TagVocabulary.cs), so an enum
// added to TagVocabulary.Enums, or a member added to one, is served here with no change to this file, and clients
// need no label table of their own.

// Get the label, description and group of every tag value.
[ApiController]
[Route("Navigation/[controller]")]
[Tags("- Navigation (Enums)")]
#pragma warning disable CS1591

public class TagVocabularyController : ControllerBase {
#pragma warning restore CS1591

    // camelCase for the enum keys ("SolverType" → "solverType") and the option fields (name, label, description, group).
    // An option without a group keeps "group": null, so every option has the same four fields.
    private static readonly JsonSerializerOptions JsonOptions = new() {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DictionaryKeyPolicy = JsonNamingPolicy.CamelCase,
    };

    ///<summary>Returns every value of every tag enum with its display label, plain-words description and group, one entry per enum keyed by the enum's name in camelCase (solverType, complexityClass, ...). Each entry lists the values in display order, every value whether or not anything uses it yet, without the zero "none declared" value (Unclassified, Unimplemented). group is null for an enum whose values are not grouped.</summary>
    ///<response code="200">Returns an object of arrays of { name, label, description, group }</response>

    [ProducesResponseType(typeof(Dictionary<string, TagOption[]>), 200)]
    [HttpGet]
    public IActionResult Get() {
        var vocabulary = new OrderedDictionary<string, IReadOnlyList<TagOption>>();
        foreach (var tagEnum in TagVocabulary.Enums)
            vocabulary.Add(tagEnum.Name, TagVocabulary.Options(tagEnum));
        return Content(JsonSerializer.Serialize(vocabulary, JsonOptions), "application/json");
    }
}
