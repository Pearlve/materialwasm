using System;
using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>The responsive top app bar used by the site shell.</summary>
public sealed class TopAppBar
{
    public DomNode Root { get; }

    public DomNode Leading { get; }

    public DomNode Title { get; }

    public DomNode Nav { get; }

    public DomNode Actions { get; }

    public TopAppBar(string title, Action? onMenu = null)
    {
        Root = Dom.Create("header", "md-app-bar");
        Leading = Dom.Div("md-app-bar__leading");
        Title = Dom.Div("md-app-bar__title");
        Title.Add(Dom.Span("md-app-bar__title-text", title));
        Nav = Dom.Div("md-app-bar__nav");
        Actions = Dom.Div("md-app-bar__actions");

        if (onMenu is not null)
        {
            var menu = new IconButton("menu", "Open navigation", onMenu);
            menu.Root.Class("md-app-bar__menu");
            Leading.Add(menu.Root);
        }

        Root.Add(Leading, Title, Nav, Actions);
    }

    public TopAppBar Brand(DomNode brand)
    {
        Leading.Add(brand);
        return this;
    }

    public TopAppBar AddNav(string label, string targetId)
    {
        Nav.Add(Dom.Link("md-app-bar__link", "#" + targetId, label));
        return this;
    }

    public TopAppBar AddNavExternal(string label, string href)
    {
        var link = Dom.Link("md-app-bar__link", href, label);
        link.SetAttr("target", "_blank").SetAttr("rel", "noreferrer");
        Nav.Add(link);
        return this;
    }

    public TopAppBar AddAction(DomNode action)
    {
        Actions.Add(action);
        return this;
    }
}

/// <summary>A bar of icon actions at the bottom edge, with a slot for a FAB.</summary>
public sealed class BottomAppBar
{
    public DomNode Root { get; }

    public DomNode Actions { get; }

    public BottomAppBar()
    {
        Root = Dom.Create("nav", "md-bottom-app-bar");
        Root.Aria("label", "Bottom actions");
        Actions = Dom.Div("md-bottom-app-bar__actions");
        Root.Add(Actions);
    }

    public BottomAppBar AddAction(string icon, string label, Action? onClick = null, bool selected = false)
    {
        var button = new IconButton(icon, label, onClick);
        button.Root.Class("md-bottom-app-bar__action");
        if (selected)
        {
            button.Root.Class("md-bottom-app-bar__action--active").Aria("current", "page");
        }
        Actions.Add(button.Root);
        return this;
    }

    public BottomAppBar Fab(Fab fab)
    {
        var slot = Dom.Div("md-bottom-app-bar__fab");
        slot.Add(fab.Root);
        Root.Add(slot);
        return this;
    }
}

/// <summary>A fixed navigation drawer with a mobile scrim.</summary>
public sealed class NavigationDrawer
{
    private readonly DomNode _scrim;
    private readonly List<DomNode> _items = new();
    private bool _open;

    public DomNode Root { get; }

    public DomNode Header { get; }

    public DomNode Items { get; }

    public DomNode Footer { get; }

    public NavigationDrawer()
    {
        Root = Dom.Create("aside", "md-drawer");
        Root.Aria("label", "Site navigation");
        Header = Dom.Div("md-drawer__header");
        Items = Dom.Create("nav", "md-drawer__items");
        Footer = Dom.Div("md-drawer__footer");
        Root.Add(Header, Items, Footer);

        _scrim = Dom.Div("md-scrim");
        _scrim.On("click", Close);
        Dom.AppendToBody(_scrim);
    }

    public DomNode AddSection(string label)
    {
        var section = Dom.Create("div", "md-drawer__section", label);
        Items.Add(section);
        return section;
    }

    public DomNode AddItem(string icon, string label, string targetId, bool active = false)
    {
        var item = Dom.Create("a", "md-nav-item" + (active ? " md-nav-item--active" : string.Empty));
        item.SetAttr("href", "#" + targetId);
        item.Add(Icons.Create(icon, "md-icon md-nav-item__icon"));
        item.Add(Dom.Span("md-nav-item__label", label));
        item.On("click", () =>
        {
            SetActive(item);
            Close();
        });

        Items.Add(item);
        _items.Add(item);
        return item;
    }

    public DomNode AddExternalItem(string icon, string label, string href)
    {
        var item = Dom.Create("a", "md-nav-item");
        item.SetAttr("href", href).SetAttr("target", "_blank").SetAttr("rel", "noreferrer");
        item.Add(Icons.Create(icon, "md-icon md-nav-item__icon"));
        item.Add(Dom.Span("md-nav-item__label", label));
        item.Add(Icons.Create("open_in_new", "md-icon md-nav-item__external"));
        Items.Add(item);
        return item;
    }

    public void Open()
    {
        _open = true;
        Root.Class("md-drawer--open");
        _scrim.Class("md-scrim--open");
        Root.Aria("hidden", "false");
    }

    public void Close()
    {
        _open = false;
        Root.RemoveClass("md-drawer--open");
        _scrim.RemoveClass("md-scrim--open");
        Root.Aria("hidden", "true");
    }

    public void Toggle()
    {
        if (_open) Close();
        else Open();
    }

    private void SetActive(DomNode active)
    {
        foreach (var item in _items) item.RemoveClass("md-nav-item--active");
        active.Class("md-nav-item--active");
    }
}

public static class Divider
{
    public static DomNode Create(string className = "") => Dom.Div(("md-divider " + className).Trim());
}

/// <summary>A padded page section with a consistent vertical rhythm.</summary>
public sealed class Section
{
    public DomNode Root { get; }

    public Section(string id, string className = "")
    {
        Root = Dom.Create("section", ("md-section " + className).Trim());
        Root.Id(id);
    }

    public Section Add(DomNode node)
    {
        Root.Add(node);
        return this;
    }
}

/// <summary>Centered page width container.</summary>
public static class Container
{
    public static DomNode Create(string className = "") => Dom.Div(("md-container " + className).Trim());
}
