// The timer calls a page may make. The pass compiles a page against these, and
// the app compiles the same calls against the real Dom in MaterialAOTWasm.Base.
// Nothing here ships to the browser.

using System;

namespace MaterialWasm;

public static class Dom
{
    public static void After(Action handler)
    {
    }

    public static void After(int ms, Action handler)
    {
    }

    public static bool CopyText(string text) => false;

    public static void ScrollToTop()
    {
    }

    public static string CurrentHash() => string.Empty;

    public static string CurrentPath() => string.Empty;

    public static string GetStorage(string key) => string.Empty;

    public static void SetStorage(string key, string value)
    {
    }
}
