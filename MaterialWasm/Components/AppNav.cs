using System;
using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>
/// One list of links, shown as a rail on a wide page and as a bottom bar on a
/// narrow one. The switch is CSS, so there is no resize handler.
/// </summary>
public sealed class ResponsiveNav
{
    private readonly NavigationBar _bar = new();
    private readonly NavigationRail _rail = new();

    public DomNode Root { get; }

    /// <summary>The bottom bar, for a narrow page.</summary>
    public DomNode Bar => _bar.Root;

    /// <summary>The rail, for a wide page.</summary>
    public DomNode Rail => _rail.Root;

    public ResponsiveNav()
    {
        Root = Dom.Div("md-responsive-nav");
        ControlSizeCss.ApplyDefault(Root);
        Root.Add(Show.Above(Breakpoint.Medium, _rail.Root));
        Root.Add(Show.Below(Breakpoint.Medium, _bar.Root));
    }

    public ResponsiveNav AddItem(string icon, string label, string targetId, bool active = false)
    {
        _bar.AddItem(icon, label, targetId, active);
        _rail.AddItem(icon, label, targetId, active);
        return this;
    }

    /// <summary>Runs when a destination is chosen, with its target id.</summary>
    public ResponsiveNav OnSelect(Action<string> handler)
    {
        _bar.OnSelect(handler);
        _rail.OnSelect(handler);
        return this;
    }
}

/// <summary>
/// A page contents list. A click marks a link. It does not follow the scroll
/// position: the page calls <see cref="SetActive"/> when it knows the section.
/// </summary>
public sealed class TableOfContents
{
    private readonly DomNode _list;
    private readonly Dictionary<string, DomNode> _links = new();

    public DomNode Root { get; }

    public TableOfContents(string title = "On this page")
    {
        Root = Dom.Create("nav", "md-toc");
        ControlSizeCss.ApplyDefault(Root);
        Root.Aria("label", title);
        Root.Add(Dom.Span("md-toc__title", title));

        _list = Dom.Create("ul", "md-toc__list");
        Root.Add(_list);
    }

    public TableOfContents Add(string label, string targetId)
    {
        var link = Dom.Create("a", "md-toc__link", label);
        link.SetAttr("href", "#" + targetId);
        link.On("click", () => SetActive(targetId));

        var item = Dom.Create("li");
        item.Add(link);
        _list.Add(item);

        _links[targetId] = link;
        return this;
    }

    public TableOfContents SetActive(string targetId)
    {
        foreach (var pair in _links) pair.Value.ToggleClass("md-toc__link--active", pair.Key == targetId);
        return this;
    }

    /// <summary>Sets the size of the control.</summary>
    public TableOfContents Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

}

/// <summary>A sticky row of anchors, with a horizontal scroll on a narrow page.</summary>
public sealed class AnchorBar
{
    public DomNode Root { get; }

    public AnchorBar(string label = "On this page")
    {
        Root = Dom.Create("nav", "md-anchorbar");
        ControlSizeCss.ApplyDefault(Root);
        Root.Aria("label", label);
    }

    public AnchorBar Add(string label, string targetId)
    {
        var link = Dom.Create("a", "md-anchorbar__link", label);
        link.SetAttr("href", "#" + targetId);
        Root.Add(link);
        return this;
    }
}

/// <summary>Steps, one page at a time, and a Back and Next button.</summary>
public sealed class Wizard
{
    private readonly string[] _titles;
    private readonly List<DomNode> _pages = new();
    private readonly DomNode _steps;
    private readonly DomNode _back;
    private readonly DomNode _next;
    private readonly Action? _finish;
    private Action<int>? _onStep;
    private Action? _onBack;
    private Action? _onCancel;
    private int _step;

    public DomNode Root { get; }

    public int Step => _step;

    /// <summary>The number of pages added so far.</summary>
    public int Count => _pages.Count;

    public Wizard(string[] titles, Action? onFinish = null)
    {
        _titles = titles;
        _finish = onFinish;

        Root = Dom.Div("md-wizard");
        ControlSizeCss.ApplyDefault(Root);
        _steps = Dom.Div("md-wizard__steps");
        var body = Dom.Div("md-wizard__body");
        var footer = Dom.Div("md-wizard__footer");

        _back = new Button("Back", ButtonVariant.Text, () => Back()).Root;
        _next = new Button("Next", ButtonVariant.Filled, () => Next()).Root;
        footer.Add(_back, _next);

        Root.Add(_steps, body, footer);

        Body = body;
        Render();
    }

    /// <summary>Holds the pages. Add one page for each title.</summary>
    public DomNode Body { get; }

    public Wizard Add(DomNode page)
    {
        page.Class("md-wizard__page");
        _pages.Add(page);
        Body.Add(page);
        Render();
        return this;
    }

    public Wizard GoTo(int step)
    {
        if (step < 0 || step >= _pages.Count) return this;
        if (step == _step) return this;

        _step = step;
        Render();
        _onStep?.Invoke(_step);
        return this;
    }

    /// <summary>Runs after the wizard moves to another step, with the step number.</summary>
    public Wizard OnStep(Action<int> handler)
    {
        _onStep = handler;
        return this;
    }

    /// <summary>Runs when Back moves to the step before.</summary>
    public Wizard OnBack(Action handler)
    {
        _onBack = handler;
        return this;
    }

    /// <summary>Runs after <see cref="Cancel"/>. Call Cancel when the user backs out.</summary>
    public Wizard OnCancel(Action handler)
    {
        _onCancel = handler;
        return this;
    }

    /// <summary>Tells the page that the user left the wizard.</summary>
    public Wizard Cancel()
    {
        _onCancel?.Invoke();
        return this;
    }

    /// <summary>Moves on, or calls the finish action on the last page.</summary>
    public Wizard Next()
    {
        if (_step >= _pages.Count - 1)
        {
            _finish?.Invoke();
            return this;
        }

        return GoTo(_step + 1);
    }

    public Wizard Back()
    {
        if (_step == 0) return this;

        GoTo(_step - 1);
        _onBack?.Invoke();
        return this;
    }

    private void Render()
    {
        // The stepper has no state of its own, so it is made again for each
        // step. It holds no handlers, so nothing piles up.
        _steps.SetHtml(string.Empty);
        _steps.Add(new Stepper(_titles, _step).Root);

        for (var i = 0; i < _pages.Count; i++)
        {
            _pages[i].ToggleClass("md-wizard__page--active", i == _step);
        }

        _back.SetDisabled(_step == 0);
        _next.SetDisabled(_pages.Count == 0);
    }

    /// <summary>Sets the size of the control.</summary>
    public Wizard Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

}
