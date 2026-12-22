using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using MaterialWasm;

namespace MaterialAotRazorApp;

public static class Program
{
    /// <summary>
    /// Runs when the module loads. It hands the page a pointer to
    /// <see cref="Start"/>, so the page calls C# through
    /// <c>Module.onMaterialStart</c>.
    /// </summary>
    public static unsafe void Main()
    {
        Aot.SetStart(&Start);
        Aot.Log("Main ran.");
    }

    [UnmanagedCallersOnly]
    private static void Start() => _ = Begin();

    private static async Task Begin()
    {
        var settings = await AppSettings.LoadAsync();
        MaterialTheme.Apply(ThemeMode.Light, Accent.Violet);

        // The page is a .razor file. The app passes the settings into it.
        new PageRenderer(new App
        {
            Mode = settings.Mode,
            ApiUrl = settings.ApiUrl,
            AppName = settings.AppName,
        }).Mount("#app");

        Console.WriteLine("[app] mounted the page with the controls DLL");
    }
}
