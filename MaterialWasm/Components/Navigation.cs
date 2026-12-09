using System;
using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>A horizontal trail of links ending at the current page.</summary>
public sealed class Breadcrumbs
{
    public DomNode Root { get; }

    public Breadcrumbs(string[] labels, string?[]? targets = null)
    {
        Root = Dom.Create("nav", "md-breadcrumbs");
        Root.Aria("label", "Breadcrumb");
        var list = Dom.Create("ol", "md-breadcrumbs__list");

        for (var i = 0; i < labels.Length; i++)
        {
            var item = Dom.Create("li", "md-breadcrumbs__item");
            var isLast = i == labels.Length - 1;
            var target = targets is not null && i < targets.Length ? targets[i] : null;

            if (!isLast && target is not null)
            {
                item.Add(Dom.Link("md-breadcrumbs__link", "#" + target, labels[i]));
            }
            else
            {
                item.Add(Dom.Span(isLast ? "md-breadcrumbs__current" : "md-breadcrumbs__label", labels[i]));
            }

            if (!isLast) item.Add(Icons.Create("chevron_right", "md-icon md-breadcrumbs__sep"));
            list.Add(item);
        }

        Root.Add(list);
    }
}

/// <summary>Tab bar and panels that switch together.</summary>
public sealed class Tabs
{
    private readonly DomNode[] _tabs;
    private readonly DomNode[] _panels;
    private int _selected;

    public DomNode Root { get; }

    public Tabs(string[] labels, DomNode[] contents, int selected = 0)
    {
        Root = Dom.Div("md-tabs");
        var bar = Dom.Create("div", "md-tabs__bar");
        bar.SetAttr("role", "tablist");
        var panels = Dom.Div("md-tabs__panels");
        _tabs = new DomNode[labels.Length];
        _panels = new DomNode[labels.Length];

        for (var i = 0; i < labels.Length; i++)
        {
            var index = i;
            var tab = Dom.Create("button", "md-tab");
            tab.SetAttr("type", "button").SetAttr("role", "tab");
            tab.Add(Dom.Span("md-tab__label", labels[i]));
            tab.On("click", () => Select(index));
            _tabs[i] = tab;
            bar.Add(tab);

            var panel = Dom.Div("md-tab-panel");
            panel.SetAttr("role", "tabpanel");
            panel.Add(contents[i]);
            _panels[i] = panel;
            panels.Add(panel);
        }

        Root.Add(bar, panels);
        _selected = Math.Clamp(selected, 0, labels.Length - 1);
        Apply();
    }

    public void Select(int index)
    {
        if (index < 0 || index >= _tabs.Length) return;
        _selected = index;
        Apply();
    }

    private void Apply()
    {
        for (var i = 0; i < _tabs.Length; i++)
        {
            var active = i == _selected;
            _tabs[i].ToggleClass("md-tab--active", active);
            _tabs[i].Aria("selected", active ? "true" : "false");
            _panels[i].ToggleClass("md-tab-panel--active", active);
        }
    }
}

/// <summary>Numbered pagination with previous and next controls.</summary>
public sealed class Pagination
{
    private readonly DomNode[] _pages;
    private readonly Action<int>? _onSelect;
    private int _current;

    public DomNode Root { get; }

    public Pagination(int pages, int current = 1, Action<int>? onSelect = null)
    {
        _onSelect = onSelect;
        Root = Dom.Create("nav", "md-pagination");
        Root.Aria("label", "Pagination");
        _pages = new DomNode[pages];

        var previous = new IconButton("arrow_back", "Previous page");
        previous.OnClick(() => Select(_current - 1));
        Root.Add(previous.Root);

        for (var i = 0; i < pages; i++)
        {
            var index = i + 1;
            var page = Dom.Create("button", "md-pagination__page");
            page.SetAttr("type", "button");
            page.Add(Dom.Span("md-pagination__label", index.ToString()));
            page.On("click", () => Select(index));
            _pages[i] = page;
            Root.Add(page);
        }

        var next = new IconButton("arrow_forward", "Next page");
        next.OnClick(() => Select(_current + 1));
        Root.Add(next.Root);

        _current = Math.Clamp(current, 1, pages);
        Apply();
    }

    public int Current => _current;

    public void Select(int page)
    {
        if (page < 1 || page > _pages.Length) return;
        _current = page;
        Apply();
        _onSelect?.Invoke(page);
    }

    private void Apply()
    {
        for (var i = 0; i < _pages.Length; i++)
        {
            var active = i + 1 == _current;
            _pages[i].ToggleClass("md-pagination__page--active", active);
            if (active) _pages[i].Aria("current", "page");
            else _pages[i].RemoveAttr("aria-current");
        }
    }
}

/// <summary>A native details/summary accordion row.</summary>
public sealed class Accordion
{
    public DomNode Root { get; }

    public Accordion(string title, DomNode content, bool open = false)
    {
        Root = Dom.Create("details", "md-accordion");
        if (open) Root.SetAttr("open", "");

        var summary = Dom.Create("summary", "md-accordion__summary");
        summary.Add(Dom.Span("md-accordion__title", title));
        summary.Add(Icons.Create("expand_more", "md-icon md-accordion__icon"));

        var body = Dom.Div("md-accordion__body");
        body.Add(content);

        Root.Add(summary, body);
    }
}

/// <summary>A list of anchored steps.</summary>
public sealed class Stepper
{
    public DomNode Root { get; }

    public Stepper(string[] steps, int active = 0)
    {
        Root = Dom.Create("ol", "md-stepper");
        for (var i = 0; i < steps.Length; i++)
        {
            var item = Dom.Create("li", "md-stepper__item");
            if (i < active) item.Class("md-stepper__item--done");
            if (i == active) item.Class("md-stepper__item--active");
            item.Add(Dom.Span("md-stepper__marker", i < active ? "✓" : (i + 1).ToString()));
            item.Add(Dom.Span("md-stepper__label", steps[i]));
            Root.Add(item);
        }
    }
}

