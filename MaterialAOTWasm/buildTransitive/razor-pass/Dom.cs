using System;

namespace MaterialWasm;

public static class Dom
{
    public static Subscription After(Action handler) => null!;

    public static Subscription After(int ms, Action handler) => null!;

    public static void Fetch(string method, string url, string? body, bool cookie, string? token,
                             Action<int, string> done)
    {
    }

    public static void FetchBytes(string method, string url, string? body, bool cookie, string? token,
                                  Action<int, byte[], string> done)
    {
    }

    public static bool CopyText(string text) => false;

    public static bool SaveText(string fileName, string text, string mime = "text/plain") => false;

    public static void ScrollToTop()
    {
    }

    public static int ScrollTopOf(object element) => 0;

    public static int ClientHeightOf(object element) => 0;

    public static int ScrollHeightOf(object element) => 0;

    public static void ScrollToEnd(object element)
    {
    }

    public static void ScrollBy(object element, int left, int top)
    {
    }

    public static void Focus(object element)
    {
    }

    public static void Reset(object form)
    {
    }

    public static int[] ChildHeights(object element) => Array.Empty<int>();

    public static string CurrentHash() => string.Empty;

    public static string CurrentPath() => string.Empty;

    public static string BaseUrl() => "http://localhost/";

    public static string[] FileNames(object input) => Array.Empty<string>();

    public static void ClearFile(object input)
    {
    }

    public static bool AudioLoad(object audio, object input) => false;

    public static void AudioPlay(object audio)
    {
    }

    public static void AudioPause(object audio)
    {
    }

    public static void AudioStop(object audio)
    {
    }

    public static string GetStorage(string key) => string.Empty;

    public static void SetStorage(string key, string value)
    {
    }
}
