using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace API.Interfaces;

/// <summary>
/// The renderer contract between this API and the GUI. Every member Redux_GUI is shown
/// (VisualizationTypeCatalog.GuiWireValues) except <see cref="Unimplemented"/> must have a matching key in
/// Redux_GUI/components/Visualization/svgs/Visualizations.js, which the Redux_GUI repo checks
/// with `npm run check:visualizations`, and those members are exactly the ones in
/// Documentation/visualization-types.json (checked by VisualizationType_Tests.ManifestMatchesEnum). A picture type added
/// for the visualization redesign stays out of both until Redux_GUI can draw it: it is listed only for clients that ask
/// with includePictures=true.
/// <para>
/// A tag set (#914): a visualization declares every member that fits, joined with <c>|</c>, in any order. The
/// values are powers of two in declared order; the API lists them in that order as <c>visualizationTypes</c>, and the
/// deprecated single <c>visualizationType</c> field holds the first of them. See <see cref="Tags"/>.
/// </para>
/// <para>
/// Each member's label and meaning are in its <c>[Display]</c> attribute (see <see cref="TagVocabulary"/>);
/// a member's summary adds only what a developer needs beyond that.
/// </para>
/// </summary>
[Flags]
[JsonConverter(typeof(TagJsonConverter<VisualizationType>))]
public enum VisualizationType {
    /// <summary>No renderer is claimed. The GUI shows an explicit "not renderable" state.</summary>
    Unimplemented = 0,
    /// <summary>Force-directed D3 graph.</summary>
    [Display(Name = "Graph (D3)", Description = "Draws the instance as a graph of nodes and edges, laid out with D3.")]
    GraphD3 = 1 << 0,
    /// <summary>TikZ/LaTeX-rendered graph.</summary>
    [Display(Name = "Graph (LaTeX)", Description = "Draws the instance as a graph typeset with LaTeX.")]
    GraphLaTeX = 1 << 1,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Name = "Set (D3)", Description = "Draws a set or a family of sets with D3.")]
    SetD3 = 1 << 2,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Description = "Shows a Boolean formula in conjunctive normal form (CNF), clause by clause.")]
    BooleanSatisfiability = 1 << 3,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Name = "Quantum Circuit (D3)", Description = "Draws a quantum circuit with D3.")]
    QuantumCircuitD3 = 1 << 4,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Name = "Quantum Circuit (Q.js)", Description = "Draws a quantum circuit from its QASM code with the Q.js library.")]
    QuantumCircuitQjs = 1 << 5,
    /// <summary>See its <c>[Display]</c> description.</summary>
    [Display(Description = "Shows a pump schedule as a timeline.")]
    PumpSchedule = 1 << 6,
    /// <summary>Backed by API_TableJSON.</summary>
    [Display(Description = "Shows a table that fills in step by step, such as a dynamic-programming table.")]
    DynamicTable = 1 << 7,
    /// <summary>
    /// A static payload plus one frame of named states per solver step. Reported only
    /// in the <c>format=frames</c> response of <c>/ProblemProvider/visualize</c>; visualizations keep reporting their legacy
    /// type (<see cref="GraphD3"/>, <see cref="GraphLaTeX"/>) in /info so old frontends are unaffected.
    /// </summary>
    [Display(Description = "The shared graph picture: the graph drawn once, with the state of each node and edge at every solver step.")]
    Graph = 1 << 8,
}
