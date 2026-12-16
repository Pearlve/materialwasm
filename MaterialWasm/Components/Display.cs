using System;
using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>
/// Text with each part that matches a term marked, as a search result shows it.
/// The .razor control of the same name draws the same markup.
/// </summary>
public sealed class Highlighter
{
    private readonly List<DomNode> _parts = new();
    private string _text = string.Empty;
    private string _term = string.Empty;
    private bool _caseSensitive;

    public DomNode Root { get; }

    public Highlighter(string text, string? term = null)
    {
        Root = Dom.Span("md-highlight");
        ControlSizeCss.ApplyDefault(Root);
        _text = text ?? string.Empty;
        _term = term ?? string.Empty;
        Split();
    }

    /// <summary>Sets the text to show.</summary>
    public Highlighter Text(string text)
    {
        var value = text ?? string.Empty;
        if (value == _text) return this;

        _text = value;
        Split();
        return this;
    }

    /// <summary>Sets the word to mark. An empty term marks nothing.</summary>
    public Highlighter Term(string? term)
    {
        var value = term ?? string.Empty;
        if (value == _term) return this;

        _term = value;
        Split();
        return this;
    }

    /// <summary>True marks only the letters of the same case.</summary>
    public Highlighter CaseSensitive(bool on)
    {
        if (on == _caseSensitive) return this;

        _caseSensitive = on;
        Split();
        return this;
    }

    /// <summary>Frees the parts and takes the control off the page.</summary>
    public Highlighter Remove()
    {
        foreach (var part in _parts) part.Remove();
        _parts.Clear();
        Root.Remove();
        return this;
    }

    /// <summary>Cuts the text into the parts that match and the parts that do not.</summary>
    private void Split()
    {
        foreach (var part in _parts) part.Remove();
        _parts.Clear();

        if (_text.Length == 0) return;

        if (_term.Length == 0)
        {
            Add(_text, false);
            return;
        }

        var comparison = _caseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        var at = 0;

        while (at < _text.Length)
        {
            var found = _text.IndexOf(_term, at, comparison);
            if (found < 0) break;

            if (found > at) Add(_text.Substring(at, found - at), false);
            Add(_text.Substring(found, _term.Length), true);
            at = found + _term.Length;
        }

        if (at < _text.Length) Add(_text.Substring(at), false);
    }

    /// <summary>Adds one run of the text, marked or not.</summary>
    private void Add(string text, bool marked)
    {
        var part = marked ? Dom.Create("mark", string.Empty, text) : Dom.Create("span", string.Empty, text);
        Root.Add(part);
        _parts.Add(part);
    }
}

/// <summary>
/// A picture with a shape and a frame, so the layout does not move while it
/// loads. The .razor control of the same name draws the same markup.
/// </summary>
public sealed class Image
{
    private string _radius = "normal";

    public DomNode Root { get; }

    public Image(string src, string alt = "")
    {
        Root = Dom.Create("img", "md-image md-image--normal");
        ControlSizeCss.ApplyDefault(Root);
        Root.SetAttr("src", src).SetAttr("alt", alt).SetAttr("loading", "lazy");
    }

    /// <summary>The text a reader hears, and the text a broken picture shows.</summary>
    public Image Alt(string alt)
    {
        Root.SetAttr("alt", alt);
        return this;
    }

    /// <summary>Any CSS length, such as <c>100%</c> or <c>160px</c>.</summary>
    public Image Width(string width)
    {
        Root.Style("width", width);
        return this;
    }

    public Image Height(string height)
    {
        Root.Style("height", height);
        return this;
    }

    /// <summary>"cover" fills the box, and "contain" keeps the whole picture in it.</summary>
    public Image Fit(string fit)
    {
        Root.ToggleClass("md-image--contain", fit == "contain");
        return this;
    }

    /// <summary>"none", "small", "normal", "large" or "circle".</summary>
    public Image Radius(string radius)
    {
        if (radius == _radius) return this;

        Root.RemoveClass("md-image--" + _radius);
        _radius = radius;
        Root.Class("md-image--" + _radius);
        return this;
    }

    /// <summary>"lazy" waits until the picture is near the screen.</summary>
    public Image Loading(string loading)
    {
        Root.SetAttr("loading", loading);
        return this;
    }

    /// <summary>Frees the handlers and takes the picture off the page.</summary>
    public Image Remove()
    {
        Root.Remove();
        return this;
    }
}

/// <summary>
/// A box for any content, as a link when it has an address. The .razor control
/// of the same name draws the same markup.
/// </summary>
public sealed class Element
{
    private readonly List<DomNode> _children = new();
    private readonly List<string> _classes = new();

    public DomNode Root { get; }

    public Element(string? href = null)
    {
        Root = href is null ? Dom.Div("md-element") : Dom.Create("a", "md-element").SetAttr("href", href);
        ControlSizeCss.ApplyDefault(Root);
    }

    /// <summary>The content inside the box.</summary>
    public Element Add(DomNode child)
    {
        Root.Add(child);
        _children.Add(child);
        return this;
    }

    /// <summary>Text inside the box, as a span.</summary>
    public Element Text(string text)
    {
        Root.Add(text);
        return this;
    }

    /// <summary>"_blank" opens the link in a new tab.</summary>
    public Element Target(string target)
    {
        Root.SetAttr("target", target);
        return this;
    }

    /// <summary>One class, or several with a space, beside <c>md-element</c>.</summary>
    public Element Class(string name)
    {
        // Class and RemoveClass take one token each, so the control keeps the
        // tokens it put on the box and takes them off one by one.
        foreach (var token in _classes) Root.RemoveClass(token);
        _classes.Clear();

        if (string.IsNullOrEmpty(name)) return this;

        foreach (var token in name.Split(' '))
        {
            if (token.Length == 0) continue;

            Root.Class(token);
            _classes.Add(token);
        }

        return this;
    }

    /// <summary>Frees the children and takes the box off the page.</summary>
    public Element Remove()
    {
        foreach (var child in _children) child.Dispose();
        _children.Clear();
        Root.Remove();
        return this;
    }
}

/// <summary>
/// A row of avatars that overlap, with a count for the people beyond the limit.
/// The .razor control of the same name draws the same markup.
/// </summary>
public sealed class AvatarGroup
{
    private readonly List<DomNode> _avatars = new();
    private DomNode? _more;
    private int _max;
    private int _count;

    public DomNode Root { get; }

    public AvatarGroup()
    {
        Root = Dom.Div("md-avatar-group");
        ControlSizeCss.ApplyDefault(Root);
    }

    /// <summary>Adds an avatar to the row, before the count.</summary>
    public AvatarGroup Add(DomNode avatar)
    {
        if (_more is null) Root.Add(avatar);
        else Dom.InsertBefore(Root.Handle, avatar.Handle, _more.Handle);

        _avatars.Add(avatar);
        return this;
    }

    /// <summary>The number of avatars to show before the count. 0 shows every one.</summary>
    public AvatarGroup Max(int max)
    {
        _max = max < 0 ? 0 : max;
        Sync();
        return this;
    }

    /// <summary>The whole number of people. 0 counts the avatars you added.</summary>
    public AvatarGroup Count(int count)
    {
        _count = count < 0 ? 0 : count;
        Sync();
        return this;
    }

    public AvatarGroup Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

    public AvatarGroup Small() => Size(ControlSize.Small);

    public AvatarGroup Large() => Size(ControlSize.Large);

    /// <summary>Frees the avatars and takes the row off the page.</summary>
    public AvatarGroup Remove()
    {
        foreach (var avatar in _avatars) avatar.Dispose();
        _avatars.Clear();
        _more?.Remove();
        _more = null;
        Root.Remove();
        return this;
    }

    /// <summary>Puts the count of the people the last avatar stands for at the end.</summary>
    private void Sync()
    {
        var hidden = _max > 0 && _count > _max ? _count - _max : 0;

        if (hidden == 0)
        {
            _more?.Remove();
            _more = null;
            return;
        }

        if (_more is null)
        {
            _more = Dom.Span("md-avatar md-avatar--more");
            Root.Add(_more);
        }

        _more.SetText("+" + Numbers.Digits(hidden));
    }
}

/// <summary>
/// A bar of actions across the top of a page or a panel. The .razor control of
/// the same name draws the same markup.
/// </summary>
public sealed class ToolBar
{
    private readonly DomNode _body;
    private DomNode? _start;
    private DomNode? _end;

    public DomNode Root { get; }

    public ToolBar(string? label = null)
    {
        Root = Dom.Div("md-toolbar");
        ControlSizeCss.ApplyDefault(Root);
        Root.Role("toolbar");
        if (!string.IsNullOrEmpty(label)) Root.Aria("label", label!);

        _body = Dom.Div("md-toolbar__body");
        Root.Add(_body);
    }

    /// <summary>A control at the start of the bar.</summary>
    public ToolBar AddStart(DomNode child)
    {
        if (_start is null)
        {
            _start = Dom.Div("md-toolbar__start");
            Root.Prepend(_start);
        }

        _start.Add(child);
        return this;
    }

    /// <summary>The title or a control in the middle of the bar.</summary>
    public ToolBar Add(DomNode child)
    {
        _body.Add(child);
        return this;
    }

    /// <summary>Text in the middle of the bar.</summary>
    public ToolBar Text(string text)
    {
        _body.Add(text);
        return this;
    }

    /// <summary>A control at the end of the bar.</summary>
    public ToolBar AddEnd(DomNode child)
    {
        if (_end is null)
        {
            _end = Dom.Div("md-toolbar__end");
            Root.Add(_end);
        }

        _end.Add(child);
        return this;
    }

    /// <summary>The name a reader hears for the bar.</summary>
    public ToolBar Label(string label)
    {
        Root.Aria("label", label);
        return this;
    }

    public ToolBar Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

    public ToolBar Small() => Size(ControlSize.Small);

    public ToolBar Large() => Size(ControlSize.Large);

    /// <summary>Frees the parts and takes the bar off the page.</summary>
    public ToolBar Remove()
    {
        _start?.Dispose();
        _body.Dispose();
        _end?.Dispose();
        _start?.Remove();
        _body.Remove();
        _end?.Remove();
        Root.Remove();
        return this;
    }
}

public enum TextStyle
{
    Body,
    Display,
    Headline,
    TitleLarge,
    Title,
    Lead,
    Label,
    Small,
    Caption,
}

/// <summary>
/// A piece of text in one Material type style, from display to caption.
/// The .razor control of the same name draws the same markup.
/// </summary>
public sealed class Typography
{
    public DomNode Root { get; }

    public Typography(string text, TextStyle style = TextStyle.Body, string className = "")
    {
        Root = Dom.Create(Tag(style), Css(style, className), text ?? string.Empty);
        ControlSizeCss.ApplyDefault(Root);
    }

    /// <summary>Sets the text to show.</summary>
    public Typography Text(string text)
    {
        Root.SetText(text ?? string.Empty);
        return this;
    }

    private static string Tag(TextStyle style) => style switch
    {
        TextStyle.Display => "h1",
        TextStyle.Headline => "h2",
        TextStyle.TitleLarge or TextStyle.Title => "h3",
        TextStyle.Label or TextStyle.Small or TextStyle.Caption => "span",
        _ => "p",
    };

    private static string Css(TextStyle style, string className)
    {
        var variant = style switch
        {
            TextStyle.Display => " md-display",
            TextStyle.Headline => " md-headline",
            TextStyle.TitleLarge => " md-title-lg",
            TextStyle.Title => " md-title",
            TextStyle.Lead => " md-lead",
            TextStyle.Label => " md-label",
            TextStyle.Small => " md-text-sm",
            TextStyle.Caption => " md-text-xs",
            _ => string.Empty,
        };
        return ("md-typography" + variant + " " + className).Trim();
    }
}
