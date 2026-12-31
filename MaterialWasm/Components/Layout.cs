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
        ControlSizeCss.ApplyDefault(Root);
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

    /// <summary>Sets the size of the control.</summary>
    public TopAppBar Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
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
        ControlSizeCss.ApplyDefault(Root);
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
    private Action<bool>? _toggled;

    public DomNode Root { get; }

    public DomNode Header { get; }

    public DomNode Items { get; }

    public DomNode Footer { get; }

    public NavigationDrawer()
    {
        Root = Dom.Create("aside", "md-drawer");
        ControlSizeCss.ApplyDefault(Root);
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

    /// <summary>True while the drawer is open and its scrim shows.</summary>
    public bool IsOpen => _open;

    /// <summary>Runs when the drawer opens or closes, with the new state.</summary>
    public NavigationDrawer OnToggle(Action<bool> handler)
    {
        _toggled = handler;
        return this;
    }

    public void Open() => Shown(true);

    public void Close() => Shown(false);

    /// <summary>Expands or collapses the drawer, and reports the change once.</summary>
    private void Shown(bool open)
    {
        var changed = _open != open;
        _open = open;
        Root.ToggleClass("md-drawer--open", open);
        _scrim.ToggleClass("md-scrim--open", open);
        Root.Aria("hidden", open ? "false" : "true");

        // A call that leaves the state as it was is no change, so the page hears
        // nothing: a handler that opens the drawer again cannot loop.
        if (changed) _toggled?.Invoke(open);
    }

    /// <summary>
    /// Takes the mobile scrim off the page and frees its click handler, for a page
    /// that builds the drawer again.
    /// </summary>
    public NavigationDrawer RemoveScrim()
    {
        _scrim.Remove();
        return this;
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

    /// <summary>Sets the size of the control.</summary>
    public NavigationDrawer Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

}

public static class Divider
{
    public static DomNode Create(string className = "") => Dom.Div(("md-divider " + className).Trim());
}

/// <summary>A gap that fills the free space of a row or a stack.</summary>
public static class Spacer
{
    public static DomNode Create(string className = "") => Dom.Div(("md-spacer " + className).Trim());
}

/// <summary>A padded page section with a consistent vertical rhythm.</summary>
public sealed class Section
{
    public DomNode Root { get; }

    public Section(string id, string className = "")
    {
        Root = Dom.Create("section", ("md-section " + className).Trim());
        ControlSizeCss.ApplyDefault(Root);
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

/// <summary>A plain surface panel with padding, for one group of content.</summary>
public sealed class Paper
{
    public DomNode Root { get; }

    public Paper(PaperVariant variant = PaperVariant.Elevated, string className = "")
    {
        Root = Dom.Div(("md-paper md-paper--" + VariantClass(variant) + " " + className).Trim());
        ControlSizeCss.ApplyDefault(Root);
    }

    public Paper Add(DomNode node)
    {
        Root.Add(node);
        return this;
    }

    public Paper Add(params DomNode[] nodes)
    {
        Root.Add(nodes);
        return this;
    }

    private static string VariantClass(PaperVariant variant) => variant switch
    {
        PaperVariant.Filled => "filled",
        PaperVariant.Outlined => "outlined",
        _ => "elevated",
    };
}

/// <summary>A group of related fields with a legend.</summary>
public sealed class Fieldset
{
    public DomNode Root { get; }

    public DomNode Legend { get; }

    public DomNode Body { get; }

    public Fieldset(string legend, string className = "")
    {
        Root = Dom.Create("fieldset", ("md-fieldset " + className).Trim());
        ControlSizeCss.ApplyDefault(Root);
        Legend = Dom.Create("legend", "md-fieldset__legend", legend);
        Body = Dom.Div("md-fieldset__body");
        Root.Add(Legend, Body);
    }

    public Fieldset Add(DomNode node)
    {
        Body.Add(node);
        return this;
    }

    public Fieldset Add(params DomNode[] nodes)
    {
        Body.Add(nodes);
        return this;
    }

    public Fieldset Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }
}

/// <summary>A panel that opens and closes with a slide, for content that is not always needed.</summary>
public sealed class Collapse
{
    private readonly DomNode _inner;
    private bool _open;
    private Action<bool>? _onToggle;

    public DomNode Root { get; }

    public Collapse(DomNode content, bool open = false)
    {
        _open = open;
        Root = Dom.Div(open ? "md-collapse md-collapse--open" : "md-collapse");
        ControlSizeCss.ApplyDefault(Root);
        Root.Aria("hidden", open ? "false" : "true");

        _inner = Dom.Div("md-collapse__inner");
        _inner.Add(content);
        Root.Add(_inner);
    }

    /// <summary>True while the content shows.</summary>
    public bool IsOpen => _open;

    /// <summary>Adds content to the panel.</summary>
    public Collapse Add(DomNode content)
    {
        _inner.Add(content);
        return this;
    }

    /// <summary>Runs when the panel opens or closes, with the new state.</summary>
    public Collapse OnToggle(Action<bool> handler)
    {
        _onToggle = handler;
        return this;
    }

    public Collapse Open()
    {
        Set(true);
        return this;
    }

    public Collapse Close()
    {
        Set(false);
        return this;
    }

    public Collapse Toggle()
    {
        Set(!_open);
        return this;
    }

    private void Set(bool open)
    {
        if (_open == open) return;
        _open = open;
        Root.ToggleClass("md-collapse--open", open);
        Root.Aria("hidden", open ? "false" : "true");
        _onToggle?.Invoke(open);
    }
}

/// <summary>A group with one gap between its children.</summary>
public sealed class Stack
{
    public DomNode Root { get; }

    public Stack(StackDirection direction = StackDirection.Vertical, string gap = "12px")
    {
        Root = Dom.Div(direction == StackDirection.Horizontal ? "md-stack md-stack--row" : "md-stack");
        ControlSizeCss.ApplyDefault(Root);
        Root.Style("gap", gap);
    }

    public Stack Add(DomNode node)
    {
        Root.Add(node);
        return this;
    }

    public Stack Add(params DomNode[] nodes)
    {
        Root.Add(nodes);
        return this;
    }

    /// <summary>Lets a horizontal stack move onto a second line.</summary>
    public Stack Wrap()
    {
        Root.Class("md-stack--wrap");
        return this;
    }
}

/// <summary>A row that wraps: chips, pills and small buttons.</summary>
public sealed class Cluster
{
    public DomNode Root { get; }

    public Cluster(string gap = "8px")
    {
        Root = Dom.Div("md-cluster");
        ControlSizeCss.ApplyDefault(Root);
        Root.Style("gap", gap);
    }

    public Cluster Add(DomNode node)
    {
        Root.Add(node);
        return this;
    }

    public Cluster Add(params DomNode[] nodes)
    {
        Root.Add(nodes);
        return this;
    }
}

/// <summary>Two or more equal columns that fold to one on a narrow page.</summary>
public sealed class Columns
{
    public DomNode Root { get; }

    public Columns(int count = 2, string gap = "16px")
    {
        Root = Dom.Div("md-columns");
        ControlSizeCss.ApplyDefault(Root);
        Root.Style("--md-columns", (count < 1 ? 1 : count).ToString());
        Root.Style("gap", gap);
    }

    public Columns Add(DomNode node)
    {
        Root.Add(node);
        return this;
    }

    public Columns Add(params DomNode[] nodes)
    {
        Root.Add(nodes);
        return this;
    }
}

/// <summary>One cell of a <see cref="Grid"/>.</summary>
public sealed class GridItem
{
    private readonly string[] _widths = { "", "", "", "", "", "" };

    public DomNode Root { get; }

    public GridItem(DomNode content)
    {
        Root = Dom.Div("md-grid__item");
        ControlSizeCss.ApplyDefault(Root);
        Root.Add(content);
    }

    public GridItem Add(DomNode node)
    {
        Root.Add(node);
        return this;
    }

    /// <summary>The number of columns at every width, from 1 to 12. Zero leaves it unset.</summary>
    public GridItem Xs(int span) => Width(0, "xs", span);

    /// <summary>The number of columns from the small width, 600px and wider.</summary>
    public GridItem Sm(int span) => Width(1, "sm", span);

    /// <summary>The number of columns from the medium width, 960px and wider.</summary>
    public GridItem Md(int span) => Width(2, "md", span);

    /// <summary>The number of columns from the large width, 1280px and wider.</summary>
    public GridItem Lg(int span) => Width(3, "lg", span);

    /// <summary>The number of columns from the extra large width, 1920px and wider.</summary>
    public GridItem Xl(int span) => Width(4, "xl", span);

    /// <summary>The number of columns from the extra extra large width, 2560px and wider.</summary>
    public GridItem Xxl(int span) => Width(5, "xxl", span);

    private GridItem Width(int index, string breakpoint, int span)
    {
        if (_widths[index].Length > 0)
        {
            Root.RemoveClass(_widths[index]);
            _widths[index] = string.Empty;
        }

        if (span == 0) return this;
        _widths[index] = "md-grid__item--" + breakpoint + "-" + span;
        Root.Class(_widths[index]);
        return this;
    }
}

internal static class BreakpointCss
{
    public static string Name(Breakpoint breakpoint) => breakpoint switch
    {
        Breakpoint.Small => "small",
        Breakpoint.Medium => "medium",
        _ => "large",
    };
}

/// <summary>Shows a node only on one side of a breakpoint. No JavaScript.</summary>
public static class Show
{
    /// <summary>Shows the node above or below the breakpoint.</summary>
    public static DomNode Mode(VisibilityMode mode, Breakpoint breakpoint, DomNode node) =>
        mode == VisibilityMode.Below ? Below(breakpoint, node) : Above(breakpoint, node);

    /// <summary>Shows the node at the breakpoint and above.</summary>
    public static DomNode Above(Breakpoint breakpoint, DomNode node) =>
        Visibility.Wrap("md-show--above-", breakpoint, node);

    /// <summary>Shows the node below the breakpoint.</summary>
    public static DomNode Below(Breakpoint breakpoint, DomNode node) =>
        Visibility.Wrap("md-show--below-", breakpoint, node);
}

/// <summary>Hides a node on one side of a breakpoint. No JavaScript.</summary>
public static class Hide
{
    /// <summary>Hides the node above or below the breakpoint.</summary>
    public static DomNode Mode(VisibilityMode mode, Breakpoint breakpoint, DomNode node) =>
        mode == VisibilityMode.Below ? Below(breakpoint, node) : Above(breakpoint, node);

    /// <summary>Hides the node at the breakpoint and above.</summary>
    public static DomNode Above(Breakpoint breakpoint, DomNode node) =>
        Visibility.Wrap("md-hide--above-", breakpoint, node);

    /// <summary>Hides the node below the breakpoint.</summary>
    public static DomNode Below(Breakpoint breakpoint, DomNode node) =>
        Visibility.Wrap("md-hide--below-", breakpoint, node);
}

internal static class Visibility
{
    public static DomNode Wrap(string prefix, Breakpoint breakpoint, DomNode node)
    {
        var wrap = Dom.Div(prefix + BreakpointCss.Name(breakpoint));
        wrap.Add(node);
        return wrap;
    }
}

/// <summary>
/// Two panes side by side with a divider. Under 900px the panes stack. The
/// divider is fixed: C# has no pointer position, so it cannot be dragged.
/// </summary>
public sealed class SplitPane
{
    public DomNode Root { get; }

    public DomNode Start { get; }

    public DomNode End { get; }

    /// <param name="ratio">The share of the width that the first pane takes, from 0 to 1.</param>
    public SplitPane(DomNode start, DomNode end, double ratio = 0.5)
    {
        var share = ratio < 0.1 ? 10 : (ratio > 0.9 ? 90 : (long)(ratio * 100));

        Root = Dom.Div("md-split-pane");
        ControlSizeCss.ApplyDefault(Root);
        Root.Style("--md-split-start", Numbers.Digits(share) + "%");

        Start = Dom.Div("md-split-pane__start");
        Start.Add(start);

        End = Dom.Div("md-split-pane__end");
        End.Add(end);

        Root.Add(Start, End);
    }
}

/// <summary>A top bar, an optional rail, and the main area.</summary>
public sealed class AppShell
{
    private readonly DomNode _railSlot;

    public DomNode Root { get; }

    public DomNode Body { get; }

    /// <summary>The main area. Add page content here.</summary>
    public DomNode Content { get; }

    public AppShell(DomNode topBar, DomNode? content = null)
    {
        Root = Dom.Div("md-shell");
        ControlSizeCss.ApplyDefault(Root);
        Body = Dom.Div("md-shell__body");
        _railSlot = Dom.Div("md-shell__rail-slot");
        Content = Dom.Create("main", "md-shell__main");

        Root.Add(topBar, Body);
        Body.Add(_railSlot, Content);
        if (content is not null) Content.Add(content);
    }

    /// <summary>Puts a navigation rail on the left. The rail hides on a narrow page.</summary>
    public AppShell Rail(NavigationRail rail)
    {
        rail.Root.Class("md-shell__rail");
        _railSlot.Add(rail.Root);
        return this;
    }

    public AppShell Add(DomNode node)
    {
        Content.Add(node);
        return this;
    }

    /// <summary>Removes the padding of the main area.</summary>
    public AppShell Flush()
    {
        Root.Class("md-shell--flush");
        return this;
    }

    /// <summary>Fixes the height, for a shell that sits inside a card.</summary>
    public AppShell Demo()
    {
        Root.Class("md-shell--demo");
        return this;
    }
}

internal static class GridCss
{
    public static string JustifyName(Justify justify) => justify switch
    {
        Justify.Center => "center",
        Justify.FlexEnd => "end",
        Justify.SpaceBetween => "space-between",
        Justify.SpaceAround => "space-around",
        Justify.SpaceEvenly => "space-evenly",
        _ => "start",
    };
}

/// <summary>
/// A twelve-column grid, laid out as MudBlazor lays out its grid. The grid is a
/// flex row that wraps its cells, with a gap in steps of 4px. A cell takes a
/// number of columns at each screen width.
/// </summary>
public sealed class Grid
{
    private string _spacingClass = string.Empty;
    private string _justifyClass = string.Empty;

    public DomNode Root { get; }

    /// <param name="spacing">The gap between cells in steps of 4px. The default is 6, or 24px. The most is 20.</param>
    /// <param name="justify">How the cells sit across the row.</param>
    public Grid(int spacing = 6, Justify justify = MaterialWasm.Justify.FlexStart)
    {
        Root = Dom.Div("md-grid");
        ControlSizeCss.ApplyDefault(Root);
        SetSpacing(spacing);
        SetJustify(justify);
    }

    /// <summary>Adds a cell with no width yet. Set its width with Xs, Sm, Md, Lg, Xl or Xxl.</summary>
    public Grid Add(DomNode node) => Add(new GridItem(node));

    public Grid Add(GridItem item)
    {
        Root.Add(item.Root);
        return this;
    }

    /// <summary>The gap between cells in steps of 4px. The default is 6, or 24px. The most is 20.</summary>
    public Grid Spacing(int spacing) => SetSpacing(spacing);

    /// <summary>How the cells sit across the row.</summary>
    public Grid Justify(Justify justify) => SetJustify(justify);

    private Grid SetSpacing(int spacing)
    {
        if (_spacingClass.Length > 0) Root.RemoveClass(_spacingClass);
        _spacingClass = "md-grid--spacing-" + spacing;
        Root.Class(_spacingClass);
        return this;
    }

    private Grid SetJustify(Justify justify)
    {
        if (_justifyClass.Length > 0) Root.RemoveClass(_justifyClass);
        _justifyClass = "md-grid--justify-" + GridCss.JustifyName(justify);
        Root.Class(_justifyClass);
        return this;
    }
}
