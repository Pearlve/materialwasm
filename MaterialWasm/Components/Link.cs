using System;

namespace MaterialWasm;

/// <summary>
/// A text link, with the colour and the underline of Material 3. The .razor
/// control of the same name draws the same markup.
/// </summary>
public sealed class Link
{
    private string _href = string.Empty;
    private bool _disabled;

    public DomNode Root { get; }

    public Link(string text, string href)
    {
        Root = Dom.Create("a", "md-link");
        ControlSizeCss.ApplyDefault(Root);
        _href = href ?? string.Empty;
        Root.SetAttr("href", _href);
        Root.SetText(text ?? string.Empty);
    }

    /// <summary>The text of the link.</summary>
    public Link Text(string text)
    {
        Root.SetText(text ?? string.Empty);
        return this;
    }

    /// <summary>The address of the link.</summary>
    public Link Href(string href)
    {
        _href = href ?? string.Empty;
        if (!_disabled) Root.SetAttr("href", _href);
        return this;
    }

    /// <summary>"_blank" opens the link in a new tab.</summary>
    public Link Target(string target)
    {
        Root.SetAttr("target", target);
        return this;
    }

    /// <summary>True opens the link in a new tab, and keeps the new page from the old one.</summary>
    public Link External(bool on = true)
    {
        Root.SetAttr("target", on ? "_blank" : null);
        Root.SetAttr("rel", on ? "noopener noreferrer" : null);
        return this;
    }

    /// <summary>True draws the line under the text. False draws it on hover only.</summary>
    public Link Underline(bool on = true)
    {
        Root.ToggleClass("md-link--plain", !on);
        return this;
    }

    /// <summary>True keeps the user from the link, and takes its address away.</summary>
    public Link Disabled(bool on = true)
    {
        _disabled = on;
        Root.ToggleClass("md-link--disabled", on);
        Root.SetAttr("aria-disabled", on ? "true" : null);

        // A link with no address goes nowhere, so a disabled link has none.
        Root.SetAttr("href", on ? null : _href);
        return this;
    }

    /// <summary>Scales the text, with small, normal and large.</summary>
    public Link Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

    public Link Small() => Size(ControlSize.Small);

    public Link Large() => Size(ControlSize.Large);

    /// <summary>Takes the link off the page.</summary>
    public Link Remove()
    {
        Root.Remove();
        return this;
    }
}
