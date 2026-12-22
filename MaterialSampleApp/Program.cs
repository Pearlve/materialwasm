using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using MaterialWasm;

namespace MaterialSampleApp;

public static class Program
{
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

        new PageRenderer(new App
        {
            Mode = settings.Mode,
            ApiUrl = settings.ApiUrl,
            AppName = settings.AppName,
        }).Mount("#app");

        Console.WriteLine("[sample] mounted with appsettings and HttpClient");
    }
}
