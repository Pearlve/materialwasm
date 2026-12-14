using System;
using System.Runtime.InteropServices;
using MaterialWasm;
#if MATERIAL_REAL_PATH
using MaterialWasm.Real;
#endif

namespace MaterialRazorSite;

public static unsafe class App
{
    public static void Main()
    {
        Aot.SetStart(&Start);
    }

    [UnmanagedCallersOnly]
    private static void Start()
    {
        MaterialTheme.Apply(ThemeMode.Light, Accent.Violet);

        // The demo has no API, so the page answers the sign-in itself. A real
        // app removes this and sets AuthApi.BaseUrl, or API_URL in the settings.
        AuthApi.BaseUrl = "demo";
        AuthApi.UseCookie();
        AuthApi.Send = (request, done) =>
        {
            if (request.Url.EndsWith("/auth/login", StringComparison.Ordinal))
            {
                done(request.Body is not null && request.Body.Contains("ada@example.com")
                    ? new AuthAnswer { Status = 200, Body = "{\"id\":\"1\",\"name\":\"Ada Lovelace\",\"roles\":[\"Admin\"]}" }
                    : new AuthAnswer { Status = 401 });
                return;
            }

            if (request.Url.EndsWith("/auth/logout", StringComparison.Ordinal))
            {
                done(new AuthAnswer { Status = 204 });
                return;
            }

            done(new AuthAnswer { Status = 401 });
        };

#if MATERIAL_REAL_PATH
        // The real component model, with the renderer that applies the edits of
        // each batch. The page is the same .razor file as the other path.
        new FrameRenderer(new Site(), Dom.Div()).Mount("#app");

        Console.WriteLine("[site] mounted the .razor control site on the real model");
#else
        new PageRenderer(new Site()).Mount("#app");

        Console.WriteLine("[site] mounted the .razor control site");
#endif
    }
}
