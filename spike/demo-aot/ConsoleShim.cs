using System.Text;
using MaterialWasm;

namespace MaterialSite;

/// <summary>
/// A stand-in for <c>System.Console</c>. <c>System.Console</c> writes nothing in
/// this runtime, so every call here goes to the browser console through
/// <c>dom_log</c>.
///
/// A type in the enclosing namespace wins over a type that a using directive
/// imports, so the demo files in <c>MaterialSite</c> write <c>Console.WriteLine</c>
/// and reach this class, not <c>System.Console</c>. The shared library stays in
/// <c>MaterialWasm</c> and keeps <c>System.Console</c>; it logs with
/// <c>DomBackend.Log</c>.
/// </summary>
internal static class Console
{
    private static readonly StringBuilder Pending = new();

    /// <summary>Starts a line. The line leaves when <see cref="WriteLine"/> runs.</summary>
    public static void Write(string? text)
    {
        if (text is null) return;
        Pending.Append(text);
    }

    /// <summary>Ends the current line and sends it to the browser console.</summary>
    public static void WriteLine(string? text = null)
    {
        if (text is not null) Pending.Append(text);
        DomBackend.Log(Pending.ToString());
        Pending.Clear();
    }

    /// <summary>Sends a line to the browser console as an error.</summary>
    public static void Error(string? text) => DomBackend.Error(text ?? string.Empty);
}
