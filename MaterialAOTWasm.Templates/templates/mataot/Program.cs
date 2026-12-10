using System.Runtime.InteropServices;
using MaterialWasm;

namespace MaterialAotApp;

public static unsafe class Program
{
    /// <summary>
    /// Runs when the module loads. It hands the page a pointer to
    /// <see cref="Start"/>, so the page calls C# through
    /// <c>Module.onMaterialStart</c>.
    /// </summary>
    public static void Main()
    {
        Aot.SetStart(&Start);
        Aot.Log("Main ran.");
    }

    [UnmanagedCallersOnly]
    private static void Start()
    {
        MaterialTheme.Apply(ThemeMode.Light, Accent.Violet);

        var page = Dom.Div();
        page.Style("max-width", "680px").Style("margin", "48px auto").Style("padding", "0 20px");

        page.Add(Dom.Create("h1", "md-headline-lg", "Hello from C#."));
        page.Add(Dom.Paragraph("md-lead",
            "This page is one WebAssembly module that the compiler made ahead of time."));

        var snackbar = new Snackbar("A snackbar from C#.", "Dismiss");
        var button = new Button("Show a snackbar", ButtonVariant.Filled, null, "notifications");
        button.OnClick(() =>
        {
            snackbar.SetMessage("A snackbar from C#.");
            snackbar.Show();
        });

        page.Add(button.Root);
        Dom.Mount("#app", page);
        Dom.AppendToBody(snackbar.Root);
    }
}
