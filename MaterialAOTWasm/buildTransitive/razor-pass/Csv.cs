using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>A stub of the CSV builder, so a page that names the type compiles in the pass.</summary>
public static class Csv
{
    public static string Build(
        IReadOnlyList<string>? headers,
        IEnumerable<IReadOnlyList<string>>? rows,
        bool guardFormulas = true) => string.Empty;
}
