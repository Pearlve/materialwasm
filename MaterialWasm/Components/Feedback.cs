using System;
using System.Collections.Generic;
using System.Runtime.InteropServices.JavaScript;

namespace MaterialWasm;

/// <summary>One action in a dialog footer.</summary>
public sealed class DialogAction
{
    public string Label { get; }

    public Action? Handler { get; }

    public bool Primary { get; }

    public DialogAction(string label, Action? handler = null, bool primary = false)
    {
        Label = label;
        Handler = handler;
        Primary = primary;
    }
}

/// <summary>A modal dialog backed by the native dialog element.</summary>
public sealed class Dialog
{
    public DomNode Root { get; }

    public DomNode Body { get; }

    private readonly Subscription _backdrop;
    private readonly List<DomNode> _buttons = new();
    private Action? _closed;
    private bool _closeOnAction = true;
    private bool _closeOnEscape = true;
    private bool _closeOnOutsideClick = true;

    public Dialog(string title, DomNode content, params DialogAction[] actions)
    {
        Root = Dom.Create("dialog", "md-dialog");
        ControlSizeCss.ApplyDefault(Root);
        Root.Aria("label", title);
        Root.SetAttr("data-close-on-escape", "true").SetAttr("data-close-on-outside-click", "true");
        var wrap = Dom.Div("md-dialog__content");
        var header = Dom.Div("md-dialog__header");
        header.Add(Dom.Create("h2", "md-dialog__title", title));
        wrap.Add(header);
        Body = Dom.Div("md-dialog__body");
        Body.Add(content);
        wrap.Add(Body);
        Root.Add(wrap);

        if (actions.Length > 0)
        {
            var bar = Dom.Div("md-dialog__actions");
            foreach (var action in actions)
            {
                var captured = action;
                var button = new Button(
                    captured.Label,
                    captured.Primary ? ButtonVariant.Filled : ButtonVariant.Text,
                    () =>
                    {
                        captured.Handler?.Invoke();
                        if (_closeOnAction) Close();
                    });
                bar.Add(button.Root);
                _buttons.Add(button.Root);
            }
            Root.Add(bar);
        }

        Dom.AppendToBody(Root);
        _backdrop = Dom.BindDialogBackdrop(Root.Handle, Finish);

        // A button runs Close. Escape is a key press, and the backdrop listener
        // above reports its own click. The native close event stays as a safety
        // net; Finish does nothing when it has already run.
        Root.OnKey(key =>
        {
            if (key == "Escape" && _closeOnEscape) Close();
        });
        Root.On("close", Finish);
    }

    /// <summary>True closes the dialog on a click in the footer. False lets code close it.</summary>
    public Dialog CloseOnAction(bool closeOnAction = true)
    {
        _closeOnAction = closeOnAction;
        return this;
    }

    /// <summary>True closes the dialog on Escape. False keeps it open until an action or code closes it.</summary>
    public Dialog CloseOnEscape(bool closeOnEscape = true)
    {
        _closeOnEscape = closeOnEscape;
        Root.SetAttr("data-close-on-escape", closeOnEscape ? "true" : "false");
        return this;
    }

    /// <summary>True closes the dialog on a click behind it. False keeps it open until an action or code closes it.</summary>
    public Dialog CloseOnOutsideClick(bool closeOnOutsideClick = true)
    {
        _closeOnOutsideClick = closeOnOutsideClick;
        Root.SetAttr("data-close-on-outside-click", closeOnOutsideClick ? "true" : "false");
        return this;
    }

    public void Open() => Dom.SetDialog(Root.Handle, true);

    public void Close()
    {
        Dom.SetDialog(Root.Handle, false);
        Finish();
    }

    /// <summary>Runs once when the dialog closes, whatever closed it.</summary>
    public Dialog OnClose(Action handler)
    {
        _closed = handler;
        return this;
    }

    private void Finish()
    {
        var handler = _closed;
        _closed = null;
        handler?.Invoke();
    }

    /// <summary>
    /// Takes the dialog off the page and frees the handlers of the dialog and
    /// its buttons, so dialogs made again and again do not pile up.
    /// </summary>
    public Dialog Remove()
    {
        Dom.SetDialog(Root.Handle, false);

        foreach (var button in _buttons) button.Dispose();
        Body.Dispose();
        Root.Dispose();
        _backdrop.Dispose();
        Root.Remove();
        return this;
    }

    /// <summary>Sets the size of the dialog and its actions.</summary>
    public Dialog Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        foreach (var button in _buttons) ControlSizeCss.Apply(button, size);
        return this;
    }

    /// <summary>True keeps the header in view while the dialog body scrolls.</summary>
    public Dialog FixedHeader(bool fixedHeader = true)
    {
        Root.ToggleClass("md-dialog--fixed-header", fixedHeader);
        return this;
    }

    /// <summary>True keeps the footer actions in view while the dialog body scrolls.</summary>
    public Dialog FixedFooter(bool fixedFooter = true)
    {
        Root.ToggleClass("md-dialog--fixed-footer", fixedFooter);
        return this;
    }

}

/// <summary>A transient status message fixed to the bottom of the page.</summary>
public sealed class Snackbar
{
    private readonly DomNode _message;
    private DomNode? _action;
    private Action? _dismissed;
    private bool _bound;

    public DomNode Root { get; }

    public Snackbar(string message, string? actionLabel = null, Action? onAction = null)
    {
        Root = Dom.Div("md-snackbar");
        ControlSizeCss.ApplyDefault(Root);
        Root.SetAttr("role", "status").Aria("live", "polite");
        _message = Dom.Span("md-snackbar__message", message);
        Root.Add(_message);

        if (actionLabel is not null)
        {
            _action = Dom.Create("button", "md-snackbar__action", actionLabel);
            _action.SetAttr("type", "button");
            _action.On("click", () =>
            {
                onAction?.Invoke();
                Hide();
            });
            Root.Add(_action);
        }

        Dom.AppendToBody(Root);
    }

    public Snackbar SetMessage(string message)
    {
        _message.SetText(message);
        return this;
    }

    /// <summary>
    /// Runs when the snackbar leaves the screen, whether its time ran out or a
    /// call closed it. A page that reuses one snackbar uses it to make the next.
    /// </summary>
    public Snackbar OnDismiss(Action handler)
    {
        _dismissed = handler;

        // The time-out runs in the browser, so the browser reports the dismiss.
        if (_bound) return this;
        _bound = true;
        Root.On("md-snackbar-hide", () => _dismissed?.Invoke());
        return this;
    }

    public void Show(int milliseconds = 4200) => Dom.ShowSnackbar(Root.Handle, milliseconds);

    public void Hide() => Dom.HideSnackbar(Root.Handle);

    /// <summary>
    /// Hides the snackbar, takes it off the page and frees its handlers. A page
    /// that makes a snackbar for each message calls this instead of reusing one.
    /// </summary>
    public Snackbar Remove()
    {
        Hide();
        _action?.Dispose();
        Root.Remove();
        return this;
    }

    /// <summary>Sets the size of the control.</summary>
    public Snackbar Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

}

/// <summary>A menu that opens beside its trigger and closes on outside clicks.</summary>
public sealed class Menu
{
    public DomNode Root { get; }

    public DomNode MenuNode { get; }

    private readonly Subscription _subscription;
    private readonly List<DomNode> _items = new();
    private Action? _opened;
    private Action? _closed;
    private bool _bound;

    public Menu(DomNode trigger)
    {
        Root = Dom.Div("md-menu-anchor");
        Root.Add(trigger);
        MenuNode = Dom.Div("md-menu");
        ControlSizeCss.ApplyDefault(MenuNode);
        MenuNode.SetAttr("role", "menu");
        trigger.Aria("haspopup", "menu").Aria("expanded", "false");
        Root.Add(MenuNode);
        _subscription = Dom.BindMenu(trigger.Handle, MenuNode.Handle);
    }

    public Menu AddItem(string label, string? icon, Action action)
    {
        var item = Dom.Create("button", "md-menu__item");
        item.SetAttr("type", "button").SetAttr("role", "menuitem");
        if (icon is not null) item.Add(Icons.Create(icon));
        item.Add(Dom.Span("md-menu__item-label", label));
        item.On("click", () =>
        {
            action();
            Dom.CloseMenu(MenuNode.Handle);
        });
        MenuNode.Add(item);
        _items.Add(item);
        return this;
    }

    public Menu AddDivider()
    {
        MenuNode.Add(Divider.Create("md-menu__divider"));
        return this;
    }

    public Menu Close()
    {
        Dom.CloseMenu(MenuNode.Handle);
        return this;
    }

    /// <summary>Runs when the menu opens, by the trigger.</summary>
    public Menu OnOpen(Action handler)
    {
        _opened = handler;
        Bind();
        return this;
    }

    /// <summary>Runs when the menu closes, by Escape, a click outside, an item or <see cref="Close"/>.</summary>
    public Menu OnClose(Action handler)
    {
        _closed = handler;
        Bind();
        return this;
    }

    /// <summary>
    /// Frees the open and close binding and the handlers of the items, then takes
    /// the menu off the page. The anchor holds the trigger, so the trigger goes
    /// with it.
    /// </summary>
    public Menu Remove()
    {
        _subscription.Dispose();
        foreach (var item in _items) item.Dispose();
        Root.Remove();
        return this;
    }

    /// <summary>
    /// The binding reports the open and the close on the menu itself, because
    /// the Escape key and the click outside never reach C#.
    /// </summary>
    private void Bind()
    {
        if (_bound) return;
        _bound = true;
        MenuNode.On("md-menu-open", () => _opened?.Invoke());
        MenuNode.On("md-menu-close", () => _closed?.Invoke());
    }

    /// <summary>Sets the size of the control.</summary>
    public Menu Size(ControlSize size)
    {
        ControlSizeCss.Apply(MenuNode, size);
        return this;
    }

}

/// <summary>A menu that opens at the pointer when a target is right-clicked.</summary>
public sealed class ContextMenu
{
    private readonly Subscription _subscription;
    private readonly List<DomNode> _items = new();
    private Action? _opened;
    private Action? _closed;
    private bool _bound;

    public DomNode Root { get; }

    public ContextMenu(DomNode target)
    {
        Root = Dom.Div("md-menu md-menu--context");
        ControlSizeCss.ApplyDefault(Root);
        Root.SetAttr("role", "menu");
        Dom.AppendToBody(Root);
        _subscription = Dom.BindContextMenu(target.Handle, Root.Handle);
    }

    public ContextMenu AddItem(string label, string? icon, Action action)
    {
        var item = Dom.Create("button", "md-menu__item");
        item.SetAttr("type", "button").SetAttr("role", "menuitem");
        if (icon is not null) item.Add(Icons.Create(icon));
        item.Add(Dom.Span("md-menu__item-label", label));
        item.On("click", () =>
        {
            action();
            Dom.CloseMenu(Root.Handle);
        });
        Root.Add(item);
        _items.Add(item);
        return this;
    }

    public ContextMenu AddDivider()
    {
        Root.Add(Divider.Create("md-menu__divider"));
        return this;
    }

    public ContextMenu Close()
    {
        Dom.CloseMenu(Root.Handle);
        return this;
    }

    /// <summary>Runs when the right click opens the menu.</summary>
    public ContextMenu OnOpen(Action handler)
    {
        _opened = handler;
        Bind();
        return this;
    }

    /// <summary>Runs when the menu closes, by Escape, a click outside, an item or <see cref="Close"/>.</summary>
    public ContextMenu OnClose(Action handler)
    {
        _closed = handler;
        Bind();
        return this;
    }

    private void Bind()
    {
        if (_bound) return;
        _bound = true;
        Root.On("md-menu-open", () => _opened?.Invoke());
        Root.On("md-menu-close", () => _closed?.Invoke());
    }

    /// <summary>
    /// Takes the menu off the page and frees the handlers of its items and of the
    /// right-click binding.
    /// </summary>
    public ContextMenu Remove()
    {
        _subscription.Dispose();
        foreach (var item in _items) item.Dispose();
        Root.Remove();
        return this;
    }

    /// <summary>Sets the size of the control.</summary>
    public ContextMenu Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

}

/// <summary>A determinate or indeterminate linear progress bar.</summary>
public sealed class LinearProgress
{
    private readonly DomNode _bar;

    public DomNode Root { get; }

    public LinearProgress(int value = 0, bool indeterminate = false)
    {
        Root = Dom.Div(indeterminate ? "md-progress md-progress--indeterminate" : "md-progress");
        ControlSizeCss.ApplyDefault(Root);
        Root.SetAttr("role", "progressbar");
        if (indeterminate)
        {
            Root.Aria("label", "Loading");
            _bar = Dom.Div("md-progress__bar");
            Root.Add(_bar);
        }
        else
        {
            _bar = Dom.Div("md-progress__bar");
            Root.Add(_bar);
            Set(value);
        }
    }

    public void Set(int value)
    {
        var clamped = Math.Clamp(value, 0, 100);
        _bar.Style("width", Numbers.Digits(clamped) + "%");
        Root.Aria("valuenow", Numbers.Digits(clamped));
    }
}

/// <summary>An indeterminate circular progress indicator.</summary>
public sealed class CircularProgress
{
    public DomNode Root { get; }

    public CircularProgress(string label = "Loading")
    {
        Root = Dom.Div("md-spinner");
        ControlSizeCss.ApplyDefault(Root);
        Root.SetAttr("role", "progressbar").Aria("label", label);
    }
}

/// <summary>An inline highlighted message.</summary>
public sealed class Alert
{
    public DomNode Root { get; }

    public Alert(string title, string message, AlertSeverity severity = AlertSeverity.Info)
    {
        Root = Dom.Div("md-alert md-alert--" + SeverityClass(severity));
        ControlSizeCss.ApplyDefault(Root);
        Root.Add(Icons.Create(IconFor(severity), "md-icon md-alert__icon"));
        var text = Dom.Div("md-alert__text");
        text.Add(Dom.Create("strong", "md-alert__title", title));
        text.Add(Dom.Span("md-alert__message", message));
        Root.Add(text);
    }

    /// <summary>The look of the alert: text, filled or outlined.</summary>
    public Alert Variant(ButtonVariant variant)
    {
        // ButtonVariant has values an alert does not take. They fall back to text.
        var filled = variant == ButtonVariant.Filled;
        var outlined = variant == ButtonVariant.Outlined;
        Root.ToggleClass("md-alert--filled", filled);
        Root.ToggleClass("md-alert--outlined", outlined);
        return this;
    }

    private static string SeverityClass(AlertSeverity severity) => severity switch
    {
        AlertSeverity.Success => "success",
        AlertSeverity.Warning => "warning",
        AlertSeverity.Error => "error",
        _ => "info",
    };

    private static string IconFor(AlertSeverity severity) => severity switch
    {
        AlertSeverity.Success => "check_circle",
        AlertSeverity.Warning => "warning",
        AlertSeverity.Error => "error",
        _ => "info",
    };

    /// <summary>Sets the size of the control.</summary>
    public Alert Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

}

/// <summary>A full-width message that stays in the page flow.</summary>
public sealed class Banner
{
    private readonly DomNode _actions;

    public DomNode Root { get; }

    public Banner(string title, string message, AlertSeverity severity = AlertSeverity.Info)
    {
        Root = Dom.Div("md-banner md-banner--" + SeverityName(severity));
        ControlSizeCss.ApplyDefault(Root);
        Root.SetAttr("role", severity == AlertSeverity.Error ? "alert" : "status");
        Root.Add(Icons.Create(IconName(severity), "md-icon md-banner__icon"));

        var text = Dom.Div("md-banner__text");
        text.Add(Dom.Create("strong", "md-banner__title", title));
        text.Add(Dom.Span("md-banner__message", message));
        Root.Add(text);

        _actions = Dom.Div("md-banner__actions");
        Root.Add(_actions);
    }

    public Banner Action(string label, Action onClick)
    {
        _actions.Add(new Button(label, ButtonVariant.Text, onClick).Root);
        return this;
    }

    public Banner Dismiss(Action? onDismiss = null)
    {
        var close = new IconButton("close", "Dismiss", () =>
        {
            Root.Remove();
            onDismiss?.Invoke();
        });
        close.Small();
        _actions.Add(close.Root);
        return this;
    }

    private static string SeverityName(AlertSeverity severity) => severity switch
    {
        AlertSeverity.Success => "success",
        AlertSeverity.Warning => "warning",
        AlertSeverity.Error => "error",
        _ => "info",
    };

    private static string IconName(AlertSeverity severity) => severity switch
    {
        AlertSeverity.Success => "check_circle",
        AlertSeverity.Warning => "warning",
        AlertSeverity.Error => "error",
        _ => "info",
    };

    /// <summary>Sets the size of the control.</summary>
    public Banner Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

}

/// <summary>Places a count badge over a child node.</summary>
public sealed class Badge
{
    public DomNode Root { get; }

    public Badge(DomNode child, string text)
    {
        Root = Dom.Span("md-badge-wrap");
        ControlSizeCss.ApplyDefault(Root);
        Root.Add(child);
        Root.Add(Dom.Span("md-badge", text));
    }

    /// <summary>Sets the size of the control.</summary>
    public Badge Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

}

/// <summary>A circular initials or icon avatar.</summary>
public sealed class Avatar
{
    public DomNode Root { get; }

    public Avatar(string initials, string? icon = null)
    {
        Root = Dom.Span("md-avatar");
        ControlSizeCss.ApplyDefault(Root);
        if (icon is not null) Root.Add(Icons.Create(icon));
        else Root.SetText(initials);
    }

    /// <summary>Sets the size of the control.</summary>
    public Avatar Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

}

/// <summary>A tip on hover and on focus. Attach stays for code that used it.</summary>
public sealed class Tooltip
{
    public DomNode Root { get; }

    public Tooltip(DomNode node, string text)
    {
        Root = node.WithTooltip(text);
        ControlSizeCss.ApplyDefault(Root);
    }

    /// <summary>Where the tip sits: top, bottom, start or end.</summary>
    public Tooltip Placement(OverlayPlacement placement)
    {
        // OverlayPlacement has values a tooltip does not take. They fall back to top.
        Root.RemoveClass("md-tooltip--bottom")
            .RemoveClass("md-tooltip--start")
            .RemoveClass("md-tooltip--end");

        if (placement is OverlayPlacement.Bottom or OverlayPlacement.Start or OverlayPlacement.End)
            Root.Class("md-tooltip--" + placement.ToString().ToLowerInvariant());
        return this;
    }

    public static DomNode Attach(DomNode node, string text) => node.WithTooltip(text);

    /// <summary>Sets the size of the control.</summary>
    public Tooltip Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

}

/// <summary>A shimmering placeholder shown while real content loads.</summary>
public sealed class Skeleton
{
    public DomNode Root { get; }

    public Skeleton(SkeletonShape shape = SkeletonShape.Text, string? width = null, string? height = null)
    {
        Root = Dom.Create("span", "md-skeleton md-skeleton--" + ShapeName(shape));
        ControlSizeCss.ApplyDefault(Root);
        Root.Aria("hidden", "true");
        if (width is not null) Root.Style("width", width);
        if (height is not null) Root.Style("height", height);
    }

    /// <summary>A stack of text lines that stands in for a paragraph.</summary>
    public static DomNode Paragraph(int lines = 3)
    {
        var group = Dom.Div("md-skeleton md-skeleton--lines");
        group.Aria("hidden", "true");

        for (var i = 0; i < lines; i++)
        {
            var line = Dom.Span("md-skeleton md-skeleton--text");
            if (i == lines - 1) line.Style("width", "62%");
            group.Add(line);
        }

        return group;
    }

    private static string ShapeName(SkeletonShape shape) => shape switch
    {
        SkeletonShape.Circle => "circle",
        SkeletonShape.Rect => "rect",
        _ => "text",
    };
}

/// <summary>A centered placeholder for a collection with no content.</summary>
public sealed class EmptyState
{
    public DomNode Root { get; }

    public EmptyState(string icon, string title, string body, DomNode? action = null)
    {
        Root = Dom.Div("md-empty");
        ControlSizeCss.ApplyDefault(Root);

        var badge = Dom.Div("md-empty__icon");
        badge.Add(Icons.Create(icon));
        Root.Add(badge);
        Root.Add(Dom.Span("md-empty__title", title));
        Root.Add(Dom.Paragraph("md-empty__body", body));

        if (action is not null)
        {
            var row = Dom.Div("md-empty__action");
            row.Add(action);
            Root.Add(row);
        }
    }

    /// <summary>Sets the size of the control.</summary>
    public EmptyState Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

}

/// <summary>A modal sheet that slides up from the bottom edge.</summary>
public sealed class BottomSheet
{
    public DomNode Root { get; }

    public DomNode Body { get; }

    private readonly Subscription _backdrop;
    private readonly List<DomNode> _buttons = new();
    private Action? _closed;

    public BottomSheet(string title, DomNode content, params DialogAction[] actions)
    {
        Root = Dom.Create("dialog", "md-sheet");
        ControlSizeCss.ApplyDefault(Root);
        Root.Aria("label", title);
        Root.Add(Dom.Div("md-sheet__handle"));

        var wrap = Dom.Div("md-sheet__content");
        wrap.Add(Dom.Create("h2", "md-sheet__title", title));
        Body = Dom.Div("md-sheet__body");
        Body.Add(content);
        wrap.Add(Body);
        Root.Add(wrap);

        if (actions.Length > 0)
        {
            var bar = Dom.Div("md-sheet__actions");
            foreach (var action in actions)
            {
                var captured = action;
                var button = new Button(
                    captured.Label,
                    captured.Primary ? ButtonVariant.Filled : ButtonVariant.Text,
                    () =>
                    {
                        captured.Handler?.Invoke();
                        Close();
                    });
                bar.Add(button.Root);
                _buttons.Add(button.Root);
            }
            Root.Add(bar);
        }

        Dom.AppendToBody(Root);
        _backdrop = Dom.BindDialogBackdrop(Root.Handle, Finish);

        Root.OnKey(key =>
        {
            if (key == "Escape") Close();
        });
        Root.On("close", Finish);
    }

    public void Open() => Dom.SetDialog(Root.Handle, true);

    public void Close()
    {
        Dom.SetDialog(Root.Handle, false);
        Finish();
    }

    /// <summary>Runs once when the sheet closes, whatever closed it.</summary>
    public BottomSheet OnClose(Action handler)
    {
        _closed = handler;
        return this;
    }

    private void Finish()
    {
        var handler = _closed;
        _closed = null;
        handler?.Invoke();
    }

    /// <summary>
    /// Takes the sheet off the page and frees the handlers of the sheet and its
    /// buttons, so a sheet made again and again does not pile up.
    /// </summary>
    public BottomSheet Remove()
    {
        Dom.SetDialog(Root.Handle, false);

        foreach (var button in _buttons) button.Dispose();
        Body.Dispose();
        Root.Dispose();
        _backdrop.Dispose();
        Root.Remove();
        return this;
    }

    /// <summary>Sets the size of the control.</summary>
    public BottomSheet Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        foreach (var button in _buttons) ControlSizeCss.Apply(button, size);
        return this;
    }

}

/// <summary>A modal sheet that slides in from the side edge.</summary>
public sealed class SideSheet
{
    public DomNode Root { get; }

    public DomNode Body { get; }

    private readonly Subscription _backdrop;
    private readonly List<DomNode> _buttons = new();
    private Action? _closed;

    public SideSheet(string title, DomNode content, params DialogAction[] actions)
    {
        Root = Dom.Create("dialog", "md-side-sheet");
        ControlSizeCss.ApplyDefault(Root);
        Root.Aria("label", title);

        var wrap = Dom.Div("md-side-sheet__content");
        wrap.Add(Dom.Create("h2", "md-side-sheet__title", title));
        Body = Dom.Div("md-side-sheet__body");
        Body.Add(content);
        wrap.Add(Body);
        Root.Add(wrap);

        if (actions.Length > 0)
        {
            var bar = Dom.Div("md-side-sheet__actions");
            foreach (var action in actions)
            {
                var captured = action;
                var button = new Button(
                    captured.Label,
                    captured.Primary ? ButtonVariant.Filled : ButtonVariant.Text,
                    () =>
                    {
                        captured.Handler?.Invoke();
                        Close();
                    });
                bar.Add(button.Root);
                _buttons.Add(button.Root);
            }
            Root.Add(bar);
        }

        Dom.AppendToBody(Root);
        _backdrop = Dom.BindDialogBackdrop(Root.Handle, Finish);

        Root.OnKey(key =>
        {
            if (key == "Escape") Close();
        });
        Root.On("close", Finish);
    }

    public SideSheet Side(SheetSide side)
    {
        Root.ToggleClass("md-side-sheet--start", side == SheetSide.Start);
        return this;
    }

    public void Open() => Dom.SetDialog(Root.Handle, true);

    public void Close()
    {
        Dom.SetDialog(Root.Handle, false);
        Finish();
    }

    /// <summary>Runs once when the sheet closes, whatever closed it.</summary>
    public SideSheet OnClose(Action handler)
    {
        _closed = handler;
        return this;
    }

    private void Finish()
    {
        var handler = _closed;
        _closed = null;
        handler?.Invoke();
    }

    /// <summary>
    /// Takes the sheet off the page and frees the handlers of the sheet and its
    /// buttons, so a sheet made again and again does not pile up.
    /// </summary>
    public SideSheet Remove()
    {
        Dom.SetDialog(Root.Handle, false);

        foreach (var button in _buttons) button.Dispose();
        Body.Dispose();
        Root.Dispose();
        _backdrop.Dispose();
        Root.Remove();
        return this;
    }

    /// <summary>Sets the size of the control.</summary>
    public SideSheet Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        foreach (var button in _buttons) ControlSizeCss.Apply(button, size);
        return this;
    }

}
