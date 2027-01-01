using System.Diagnostics.CodeAnalysis;

// The library compiles the same source files as the API, whose tests already measure them. Counting them here again would
// report nearly all of them as untested and halve the coverage in the rbs report.
[assembly: ExcludeFromCodeCoverage]
