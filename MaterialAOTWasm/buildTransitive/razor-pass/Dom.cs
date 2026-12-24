// The timer calls a page may make. The pass compiles a page against these, and
// the app compiles the same calls against the real Dom in MaterialAOTWasm.Base.
// Nothing here ships to the browser.

using System;
using Microsoft.AspNetCore.Components;

namespace MaterialWasm;

/// <summary>A stub of the DOM node, so a page that reads one compiles in the pass.</summary>
public sealed class DomNode : IDisposable
{
    public object Handle => null!;

    public DomNode Class(string name) => this;

    public DomNode RemoveClass(string name) => this;

    public DomNode ToggleClass(string name, bool on) => this;

    public DomNode Id(string id) => this;

    public DomNode SetAttr(string name, string? value) => this;

    public DomNode RemoveAttr(string name) => this;

    public DomNode Aria(string name, string value) => this;

    public DomNode Role(string role) => this;

    public DomNode SetText(string? text) => this;

    public DomNode SetHtml(string html) => this;

    public DomNode Style(string property, string value) => this;

    public DomNode Add(DomNode child) => this;

    public DomNode Add(params DomNode[] children) => this;

    public DomNode Add(string text) => this;

    public DomNode Prepend(DomNode child) => this;

    public DomNode Remove() => this;

    public DomNode Detach() => this;

    public DomNode On(string eventName, Action handler) => this;

    public DomNode OnEventData(string eventName, Action<string> handler) => this;

    public DomNode OnValue(string eventName, Action<string> handler) => this;

    public DomNode OnChecked(string eventName, Action<bool> handler) => this;

    public DomNode OnSubmit(Action handler) => this;

    public DomNode OnEnter(Action handler) => this;

    public DomNode OnKey(Action<string> handler) => this;

    public DomNode OnKeyDown(string key, Action handler) => this;

    public bool HasClass(string name) => false;

    public string Value { get; set; } = string.Empty;

    public bool Checked { get; set; }

    public DomNode SetDisabled(bool disabled) => this;

    public DomNode Focus() => this;

    public DomNode ScrollIntoView() => this;

    public DomNode WithTooltip(string text) => this;

    public void Dispose()
    {
    }
}

/// <summary>Reads the DOM node behind an element reference.</summary>
public static class ElementReferenceNodeExtensions
{
    public static DomNode Node(this ElementReference element) => null!;
}

/// <summary>A stub of a subscription, so a page that names the type compiles in the pass.</summary>
public sealed class Subscription : IDisposable
{
    public Subscription(Action stop)
    {
    }

    public void Dispose()
    {
    }
}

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

    public static int[] ChildHeights(object element) => Array.Empty<int>();

    public static string CurrentHash() => string.Empty;

    public static string CurrentPath() => string.Empty;

    public static string BaseUrl() => "http://localhost/";

    public static string GetStorage(string key) => string.Empty;

    public static void SetStorage(string key, string value)
    {
    }
}

/// <summary>A stub of the library's browser HttpClient handler, so a page that loads a file compiles in the pass.</summary>
public sealed class BrowserHttpHandler : System.Net.Http.HttpMessageHandler
{
    public static System.Net.Http.HttpClient CreateClient() => new System.Net.Http.HttpClient();

    protected override System.Threading.Tasks.Task<System.Net.Http.HttpResponseMessage> SendAsync(
        System.Net.Http.HttpRequestMessage request,
        System.Threading.CancellationToken cancellationToken) =>
        throw new NotSupportedException();
}
