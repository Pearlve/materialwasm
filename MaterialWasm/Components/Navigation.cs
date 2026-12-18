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
        ControlSizeCss.ApplyDefault(Root);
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

    /// <summary>Sets the size of the control.</summary>
    public Breadcrumbs Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

}

/// <summary>Tab bar and panels that switch together.</summary>
public sealed class Tabs
{
    private readonly DomNode[] _tabs;
    private readonly DomNode[] _panels;
    private readonly string _prefix;
    private static int _instances;
    private int _selected;
    private Action<int>? _onSelect;

    public DomNode Root { get; }

    public Tabs(string[] labels, DomNode[] contents, int selected = 0)
    {
        Root = Dom.Div("md-tabs");
        ControlSizeCss.ApplyDefault(Root);
        var bar = Dom.Create("div", "md-tabs__bar");
        bar.SetAttr("role", "tablist");
        var panels = Dom.Div("md-tabs__panels");
        _tabs = new DomNode[labels.Length];
        _panels = new DomNode[labels.Length];
        // Each tab bar gets its own id prefix, so two bars on a page pair
        // their tabs to their panels and never to each other.
        _prefix = "md-tabs-" + Numbers.Digits(++_instances);

        for (var i = 0; i < labels.Length; i++)
        {
            var index = i;
            var tab = Dom.Create("button", "md-tab");
            tab.SetAttr("type", "button").SetAttr("role", "tab");
            tab.Id(_prefix + "tab-" + i);
            tab.SetAttr("aria-controls", _prefix + "panel-" + i);
            tab.Add(Dom.Span("md-tab__label", labels[i]));
            tab.On("click", () => Select(index));
            _tabs[i] = tab;
            bar.Add(tab);

            var panel = Dom.Div("md-tab-panel");
            panel.SetAttr("role", "tabpanel");
            panel.Id(_prefix + "panel-" + i);
            panel.SetAttr("aria-labelledby", _prefix + "tab-" + i);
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
        _onSelect?.Invoke(index);
    }

    /// <summary>
    /// Runs after a tab is chosen. A page with many tabs uses it to build a
    /// panel on its first open, and not before.
    /// </summary>
    public Tabs OnSelect(Action<int> handler)
    {
        _onSelect = handler;
        return this;
    }

    public Tabs Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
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
        ControlSizeCss.ApplyDefault(Root);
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

    public Pagination Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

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
    private Action<bool>? _onToggle;
    private bool _open;
    private bool _bound;

    public DomNode Root { get; }

    public Accordion(string title, DomNode content, bool open = false)
    {
        _open = open;
        Root = Dom.Create("details", "md-accordion");
        ControlSizeCss.ApplyDefault(Root);
        if (open) Root.SetAttr("open", "");

        var summary = Dom.Create("summary", "md-accordion__summary");
        summary.Add(Dom.Span("md-accordion__title", title));
        summary.Add(Icons.Create("expand_more", "md-icon md-accordion__icon"));

        var body = Dom.Div("md-accordion__body");
        body.Add(content);

        Root.Add(summary, body);
    }

    /// <summary>Runs when the row opens or closes, with the new state.</summary>
    public Accordion OnToggle(Action<bool> handler)
    {
        _onToggle = handler;

        // The details element reports the change itself, so the handler is tied
        // to the row only when a page asks for it.
        if (_bound) return this;
        _bound = true;
        Root.On("toggle", () =>
        {
            _open = !_open;
            _onToggle?.Invoke(_open);
        });
        return this;
    }

    /// <summary>Sets the size of the control.</summary>
    public Accordion Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

}

/// <summary>A compact vertical navigation rail for medium widths.</summary>
public sealed class NavigationRail
{
    private readonly List<DomNode> _items = new();
    private Action<string>? _onSelect;

    public DomNode Root { get; }

    public DomNode Header { get; }

    public DomNode Items { get; }

    public DomNode Footer { get; }

    public NavigationRail()
    {
        Root = Dom.Create("nav", "md-rail");
        ControlSizeCss.ApplyDefault(Root);
        Root.Aria("label", "Navigation rail");
        Header = Dom.Div("md-rail__header");
        Items = Dom.Div("md-rail__items");
        Footer = Dom.Div("md-rail__footer");
        Root.Add(Header, Items, Footer);
    }

    public DomNode AddItem(string icon, string label, string targetId, bool active = false)
    {
        var item = Dom.Create("a", "md-rail__item" + (active ? " md-rail__item--active" : string.Empty));
        item.SetAttr("href", "#" + targetId).Aria("label", label);

        var badge = Dom.Span("md-rail__icon");
        badge.Add(Icons.Create(icon));
        item.Add(badge);
        item.Add(Dom.Span("md-rail__label", label));
        item.On("click", () => SetActive(item, targetId));

        Items.Add(item);
        _items.Add(item);
        return item;
    }

    /// <summary>Runs when a destination is chosen, with its target id.</summary>
    public NavigationRail OnSelect(Action<string> handler)
    {
        _onSelect = handler;
        return this;
    }

    private void SetActive(DomNode active, string targetId)
    {
        foreach (var item in _items) item.RemoveClass("md-rail__item--active");
        active.Class("md-rail__item--active");
        _onSelect?.Invoke(targetId);
    }

    /// <summary>Sets the size of the control.</summary>
    public NavigationRail Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

}

/// <summary>A bottom navigation bar for compact, phone-sized layouts.</summary>
public sealed class NavigationBar
{
    private readonly List<DomNode> _items = new();
    private Action<string>? _onSelect;

    public DomNode Root { get; }

    public NavigationBar()
    {
        Root = Dom.Create("nav", "md-bottom-nav");
        ControlSizeCss.ApplyDefault(Root);
        Root.Aria("label", "Bottom navigation");
    }

    public DomNode AddItem(string icon, string label, string targetId, bool active = false)
    {
        var item = Dom.Create("a", "md-bottom-nav__item" + (active ? " md-bottom-nav__item--active" : string.Empty));
        item.SetAttr("href", "#" + targetId).Aria("label", label);

        var badge = Dom.Span("md-bottom-nav__icon");
        badge.Add(Icons.Create(icon));
        item.Add(badge);
        item.Add(Dom.Span("md-bottom-nav__label", label));
        item.On("click", () => SetActive(item, targetId));

        Root.Add(item);
        _items.Add(item);
        return item;
    }

    /// <summary>Runs when a destination is chosen, with its target id.</summary>
    public NavigationBar OnSelect(Action<string> handler)
    {
        _onSelect = handler;
        return this;
    }

    private void SetActive(DomNode active, string targetId)
    {
        foreach (var item in _items) item.RemoveClass("md-bottom-nav__item--active");
        active.Class("md-bottom-nav__item--active");
        _onSelect?.Invoke(targetId);
    }

    /// <summary>Sets the size of the control.</summary>
    public NavigationBar Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

}

/// <summary>A list of anchored steps.</summary>
public sealed class Stepper
{
    public DomNode Root { get; }

    public Stepper(string[] steps, int active = 0)
    {
        Root = Dom.Create("ol", "md-stepper");
        ControlSizeCss.ApplyDefault(Root);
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

    /// <summary>Sets the size of the control.</summary>
    public Stepper Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

}

/// <summary>A button in the corner of the page that shows after a scroll and goes back to the top.</summary>
public sealed class ScrollToTop
{
    public DomNode Root { get; }

    public ScrollToTop(string icon = "arrow_upward", string label = "Back to top")
    {
        Root = Dom.Create("button", "md-scroll-top");
        ControlSizeCss.ApplyDefault(Root);
        Root.SetAttr("type", "button").Aria("label", label).SetAttr("title", label);
        Root.Add(Icons.Create(icon));
        Root.On("click", () => Dom.ScrollToTop());
    }
}

/// <summary>A vertical menu of links, with optional groups that open and close.</summary>
public sealed class NavMenu
{
    private readonly List<(string Target, DomNode Node)> _links = new();
    private Action<string>? _onSelect;

    public DomNode Root { get; }

    public NavMenu(string? title = null, string? icon = null)
    {
        Root = Dom.Create("nav", "md-navmenu");
        ControlSizeCss.ApplyDefault(Root);
        Root.Aria("label", string.IsNullOrEmpty(title) ? "Navigation" : title);

        if (!string.IsNullOrEmpty(title))
        {
            var head = Dom.Div("md-navmenu__head");
            if (icon is not null) head.Add(Icons.Create(icon, "md-icon md-navmenu__head-icon"));
            head.Add(Dom.Span("md-navmenu__title", title));
            Root.Add(head);
        }
    }

    /// <summary>Adds a link. A click marks it active and reports its target id.</summary>
    public NavMenu Add(string icon, string label, string targetId, bool active = false)
    {
        Root.Add(Link(icon, label, targetId, active));
        return this;
    }

    /// <summary>Adds a group of links that opens and closes.</summary>
    public NavMenuGroup AddGroup(string label, string? icon = null, bool open = true)
    {
        var group = new NavMenuGroup(this, label, icon, open);
        Root.Add(group.Root);
        return group;
    }

    /// <summary>Runs when a link is chosen, with its target id.</summary>
    public NavMenu OnSelect(Action<string> handler)
    {
        _onSelect = handler;
        return this;
    }

    /// <summary>Marks one link active and clears the others. A click does this on its own.</summary>
    public NavMenu SetActive(string targetId)
    {
        foreach (var pair in _links)
        {
            pair.Node.ToggleClass("md-navmenu__item--active", pair.Target == targetId);
        }

        return this;
    }

    internal DomNode Link(string icon, string label, string targetId, bool active)
    {
        var link = Dom.Create("a", "md-navmenu__item" + (active ? " md-navmenu__item--active" : string.Empty));
        link.SetAttr("href", "#" + targetId);
        link.Add(Icons.Create(icon, "md-icon md-navmenu__item-icon"));
        link.Add(Dom.Span("md-navmenu__item-label", label));
        link.On("click", () =>
        {
            SetActive(targetId);
            _onSelect?.Invoke(targetId);
        });

        _links.Add((targetId, link));
        return link;
    }
}

/// <summary>A group of links inside a NavMenu that opens and closes.</summary>
public sealed class NavMenuGroup
{
    private readonly NavMenu _menu;
    private readonly DomNode _toggle;
    private readonly DomNode _items;
    private bool _open;

    public DomNode Root { get; }

    internal NavMenuGroup(NavMenu menu, string label, string? icon, bool open)
    {
        _menu = menu;
        _open = open;
        Root = Dom.Div("md-navmenu__group");
        ControlSizeCss.ApplyDefault(Root);

        _toggle = Dom.Create("button", "md-navmenu__group-toggle");
        _toggle.SetAttr("type", "button");
        if (icon is not null) _toggle.Add(Icons.Create(icon, "md-icon md-navmenu__item-icon"));
        _toggle.Add(Dom.Span("md-navmenu__group-label", label));
        _toggle.Add(Icons.Create("expand_more", "md-icon md-navmenu__group-arrow"));
        _toggle.On("click", () => Toggle());

        _items = Dom.Div("md-navmenu__group-items");
        Root.Add(_toggle, _items);
        Apply();
    }

    public bool IsOpen => _open;

    /// <summary>Adds a link to the group.</summary>
    public NavMenuGroup Add(string icon, string label, string targetId, bool active = false)
    {
        _items.Add(_menu.Link(icon, label, targetId, active));
        return this;
    }

    public NavMenuGroup Open()
    {
        Set(true);
        return this;
    }

    public NavMenuGroup Close()
    {
        Set(false);
        return this;
    }

    public NavMenuGroup Toggle()
    {
        Set(!_open);
        return this;
    }

    private void Set(bool open)
    {
        if (_open == open) return;
        _open = open;
        Apply();
    }

    private void Apply()
    {
        Root.ToggleClass("md-navmenu__group--closed", !_open);
        _toggle.Aria("expanded", _open ? "true" : "false");
    }
}

