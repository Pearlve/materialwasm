using System;
using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>A Material 3 button with an optional leading icon.</summary>
public sealed class Button
{
    private readonly DomNode _label;

    public DomNode Root { get; }

    public Button(string label, ButtonVariant variant = ButtonVariant.Filled, Action? onClick = null, string? icon = null)
    {
        Root = Dom.Create("button", "md-button " + VariantClass(variant));
        ControlSizeCss.ApplyDefault(Root);
        Root.SetAttr("type", "button");
        if (icon is not null) Root.Add(Icons.Create(icon, "md-icon md-button__icon"));
        _label = Dom.Span("md-button__label", label);
        Root.Add(_label);
        if (onClick is not null) Root.On("click", onClick);
    }

    /// <summary>Changes the text of the button, as a language change does.</summary>
    internal void SetLabel(string label) => _label.SetText(label);

    public Button OnClick(Action handler)
    {
        Root.On("click", handler);
        return this;
    }

    public Button Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

    public Button Small() => Size(ControlSize.Small);

    public Button Large() => Size(ControlSize.Large);

    public Button FullWidth()
    {
        Root.Class("md-button--full");
        return this;
    }

    public Button Disabled()
    {
        Root.SetDisabled(true);
        return this;
    }

    /// <summary>The type of the button: button or submit.</summary>
    public Button Type(ButtonType type)
    {
        Root.SetAttr("type", type == ButtonType.Submit ? "submit" : "button");
        return this;
    }

    public Button Submit() => Type(ButtonType.Submit);

    public Button Id(string id)
    {
        Root.Id(id);
        return this;
    }

    public Button Tooltip(string text)
    {
        Root.WithTooltip(text);
        return this;
    }

    private static string VariantClass(ButtonVariant variant) => variant switch
    {
        ButtonVariant.Tonal => "md-button--tonal",
        ButtonVariant.Outlined => "md-button--outlined",
        ButtonVariant.Text => "md-button--text",
        ButtonVariant.Elevated => "md-button--elevated",
        _ => "md-button--filled",
    };
}

/// <summary>A 40px circular icon action.</summary>
public sealed class IconButton
{
    private readonly DomNode _icon;

    public DomNode Root { get; }

    public IconButton(string icon, string label, Action? onClick = null, IconButtonVariant variant = IconButtonVariant.Standard)
    {
        Root = Dom.Create("button", "md-icon-button" + VariantClass(variant));
        ControlSizeCss.ApplyDefault(Root);
        Root.SetAttr("type", "button").SetAttr("aria-label", label).SetAttr("title", label);
        _icon = Icons.Create(icon);
        Root.Add(_icon);
        if (onClick is not null) Root.On("click", onClick);
    }

    public IconButton SetIcon(string name)
    {
        _icon.SetHtml(Icons.Svg(name));
        return this;
    }

    public IconButton SetLabel(string label)
    {
        Root.SetAttr("aria-label", label).SetAttr("title", label);
        return this;
    }

    public IconButton OnClick(Action handler)
    {
        Root.On("click", handler);
        return this;
    }

    public IconButton Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

    public IconButton Small() => Size(ControlSize.Small);

    public IconButton Large() => Size(ControlSize.Large);

    public IconButton Selected(bool selected)
    {
        Root.ToggleClass("md-icon-button--selected", selected);
        Root.Aria("pressed", selected ? "true" : "false");
        return this;
    }

    private static string VariantClass(IconButtonVariant variant) => variant switch
    {
        IconButtonVariant.Filled => " md-icon-button--filled",
        IconButtonVariant.Tonal => " md-icon-button--tonal",
        IconButtonVariant.Outlined => " md-icon-button--outlined",
        _ => string.Empty,
    };
}

/// <summary>A floating action button, optionally extended with a label.</summary>
public sealed class Fab
{
    public DomNode Root { get; }

    public Fab(string icon, string? label = null, Action? onClick = null)
    {
        Root = Dom.Create("button", label is null ? "md-fab" : "md-fab md-fab--extended");
        ControlSizeCss.ApplyDefault(Root);
        Root.SetAttr("type", "button").SetAttr("aria-label", label ?? icon);
        Root.Add(Icons.Create(icon, "md-icon md-fab__icon"));
        if (label is not null) Root.Add(Dom.Span("md-fab__label", label));
        if (onClick is not null) Root.On("click", onClick);
    }

    public Fab Bottom()
    {
        Root.Class("md-fab--bottom");
        return this;
    }

    public Fab Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

    public Fab Small() => Size(ControlSize.Small);

    public Fab Large() => Size(ControlSize.Large);
}

/// <summary>A primary action joined to a menu of related actions.</summary>
public sealed class SplitButton
{
    private readonly Button _main;
    private readonly Button _toggle;

    public DomNode Root { get; }

    public Menu Menu { get; }

    public SplitButton(string label, Action? onClick = null, string? icon = null, ButtonVariant variant = ButtonVariant.Filled)
    {
        Root = Dom.Div("md-split");
        ControlSizeCss.ApplyDefault(Root);

        _main = new Button(label, variant, onClick, icon);
        _main.Root.Class("md-split__main");
        Root.Add(_main.Root);

        _toggle = new Button(string.Empty, variant, null, "expand_more");
        _toggle.Root.Class("md-split__toggle").SetAttr("aria-label", "More actions").SetAttr("title", "More actions");

        Menu = new Menu(_toggle.Root);
        Menu.Root.Class("md-split__anchor");
        Menu.MenuNode.Class("md-split__menu");
        Root.Add(Menu.Root);
    }

    public SplitButton AddItem(string label, string? icon, Action action)
    {
        Menu.AddItem(label, icon, action);
        return this;
    }

    public SplitButton AddDivider()
    {
        Menu.AddDivider();
        return this;
    }

    public SplitButton Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        _main.Size(size);
        _toggle.Size(size);
        return this;
    }
}

/// <summary>A row of buttons that share one variant and size, joined at the edges.</summary>
public sealed class ButtonGroup
{
    private readonly ButtonVariant _variant;
    private readonly List<Button> _buttons = new();

    public DomNode Root { get; }

    public ButtonGroup(ButtonVariant variant = ButtonVariant.Outlined, bool vertical = false)
    {
        _variant = variant;
        Root = Dom.Div("md-button-group");
        if (vertical) Root.Class("md-button-group--vertical");
    }

    /// <summary>Adds a button to the end of the group.</summary>
    public ButtonGroup Add(string label, Action? onClick = null, string? icon = null)
    {
        var button = new Button(label, _variant, onClick, icon);
        _buttons.Add(button);
        Root.Add(button.Root);
        return this;
    }

    /// <summary>Makes the group fill the width of its box. Each button shares the width.</summary>
    public ButtonGroup FullWidth()
    {
        Root.Class("md-button-group--full");
        return this;
    }

    /// <summary>Sets the size of every button in the group.</summary>
    public ButtonGroup Size(ControlSize size)
    {
        foreach (var button in _buttons) button.Size(size);
        return this;
    }
}

/// <summary>An icon button that switches between the light and dark schemes.</summary>
/// <summary>A floating action button that expands into a short list of actions.</summary>
public sealed class SpeedDial
{
    private readonly DomNode _actions;
    private readonly DomNode _toggle;
    private bool _open;

    public DomNode Root { get; }

    public SpeedDial(string icon = "add", string label = "Quick actions")
    {
        Root = Dom.Div("md-speed-dial");
        ControlSizeCss.ApplyDefault(Root);
        _actions = Dom.Div("md-speed-dial__actions");
        Root.Add(_actions);

        _toggle = Dom.Create("button", "md-fab md-speed-dial__toggle");
        _toggle.SetAttr("type", "button")
            .Aria("label", label)
            .Aria("expanded", "false")
            .Aria("haspopup", "true");
        _toggle.Add(Icons.Create(icon));
        _toggle.On("click", Toggle);
        Root.On("close", Close);
        Root.Add(_toggle);
    }

    public SpeedDial AddAction(string icon, string label, Action action)
    {
        var item = Dom.Create("button", "md-speed-dial__item");
        item.SetAttr("type", "button").Aria("label", label);
        item.Add(Dom.Span("md-speed-dial__label", label));
        var badge = Dom.Span("md-speed-dial__icon");
        badge.Add(Icons.Create(icon));
        item.Add(badge);
        item.On("click", () =>
        {
            Close();
            action();
        });
        _actions.Add(item);
        return this;
    }

    public SpeedDial Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

    public void Open() => Set(true);

    public void Close() => Set(false);

    private void Toggle() => Set(!_open);

    private void Set(bool open)
    {
        _open = open;
        Root.ToggleClass("md-speed-dial--open", open);
        _toggle.Aria("expanded", open ? "true" : "false");
    }
}

public sealed class ThemeToggle
{
    public IconButton Button { get; }

    public ThemeToggle()
    {
        Button = new IconButton(IconFor(MaterialTheme.Mode), LabelFor(MaterialTheme.Mode));
        Button.Root.WithTooltip("Toggle color theme");
        Button.OnClick(() =>
        {
            MaterialTheme.ToggleMode();
            Sync();
        });
    }

    /// <summary>Refreshes the icon after the theme was changed elsewhere.</summary>
    public void Sync()
    {
        Button.SetIcon(IconFor(MaterialTheme.Mode));
        Button.SetLabel(LabelFor(MaterialTheme.Mode));
    }

    private static string IconFor(ThemeMode mode) => mode == ThemeMode.Dark ? "light_mode" : "dark_mode";

    private static string LabelFor(ThemeMode mode) => mode == ThemeMode.Dark ? "Switch to light theme" : "Switch to dark theme";
}
