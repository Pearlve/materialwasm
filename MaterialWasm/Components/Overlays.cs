using System;
using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>A panel under a node you click. Escape or a click outside closes it.</summary>
public sealed class Popover
{
    private readonly Subscription _binding;
    private readonly DomNode _anchor;
    private Action? _opened;
    private Action? _closed;
    private bool _bound;

    public DomNode Root { get; }

    public DomNode Panel { get; }

    public Popover(DomNode anchor, DomNode content)
    {
        Root = Dom.Div("md-popover-anchor");
        ControlSizeCss.ApplyDefault(Root);
        Root.Add(anchor);
        _anchor = anchor;
        anchor.Aria("expanded", "false");

        Panel = Dom.Div("md-popover");
        Panel.Add(content);
        Root.Add(Panel);

        // The menu binding opens on a click of the anchor and closes on Escape
        // or a click outside, so a popover needs no new JavaScript.
        _binding = Dom.BindMenu(anchor.Handle, Panel.Handle);
    }

    /// <summary>Runs when the panel opens, by a click on the anchor or <see cref="Open"/>.</summary>
    public Popover OnOpen(Action handler)
    {
        _opened = handler;
        BindOpenState();
        return this;
    }

    /// <summary>Runs when the panel closes, by Escape, a click outside or <see cref="Close"/>.</summary>
    public Popover OnClose(Action handler)
    {
        _closed = handler;
        BindOpenState();
        return this;
    }

    public Popover Open()
    {
        Panel.Class("md-menu--open");
        _anchor.Aria("expanded", "true");

        // A click on the anchor is reported by the binding, and a call from the
        // page is reported here, so the handler runs for both.
        _opened?.Invoke();
        return this;
    }

    public Popover Close()
    {
        Dom.CloseMenu(Panel.Handle);
        return this;
    }

    /// <summary>
    /// Frees the open and close binding, then takes the popover off the page. The
    /// anchor holds the trigger, so the trigger goes with it. Handlers on the
    /// content stay: dispose the content yourself when it has work to undo.
    /// </summary>
    public Popover Remove()
    {
        _binding.Dispose();
        Root.Remove();
        return this;
    }

    /// <summary>
    /// The binding reports the open and the close on the panel, because the
    /// Escape key and the click outside never reach C#.
    /// </summary>
    private void BindOpenState()
    {
        if (_bound) return;
        _bound = true;
        Panel.On("md-menu-open", () => _opened?.Invoke());
        Panel.On("md-menu-close", () => _closed?.Invoke());
    }
}

/// <summary>
/// Toasts that wait their turn. Each toast goes away on its own, then the next
/// one shows. A CSS animation sets the time, so there is no timer in C#.
/// </summary>
public sealed class ToastQueue
{
    private readonly DomNode _root;
    private readonly List<string> _pending = new();
    private readonly int _max;
    private readonly int _milliseconds;
    private Action? _dismissed;
    private int _showing;

    public DomNode Root => _root;

    /// <summary>How many toasts wait behind the ones on screen.</summary>
    public int Pending => _pending.Count;

    public ToastQueue(int max = 3, int milliseconds = 4000)
    {
        _max = max < 1 ? 1 : max;
        _milliseconds = milliseconds < 500 ? 500 : milliseconds;

        _root = Dom.Div("md-toasts");
        ControlSizeCss.ApplyDefault(_root);
        _root.Role("status");
        _root.Aria("live", "polite");
        Dom.AppendToBody(_root);
    }

    /// <summary>Runs when a toast leaves the screen, by its time or its close button.</summary>
    public ToastQueue OnDismiss(Action handler)
    {
        _dismissed = handler;
        return this;
    }

    public ToastQueue Show(string text)
    {
        if (_showing >= _max)
        {
            _pending.Add(text);
            return this;
        }

        ShowNow(text);
        return this;
    }

    private void ShowNow(string text)
    {
        _showing++;

        var toast = Dom.Div("md-toast");
        toast.Style("animation-duration", _milliseconds + "ms");
        toast.Add(Dom.Span("md-toast__text", text));

        var close = new IconButton("close", "Dismiss");
        close.Root.On("click", () => Dismiss(toast, close.Root));
        toast.Add(close.Root);

        // The end of the animation is the time-out. A click and the animation
        // can both arrive, so the class marks a toast that is already gone.
        toast.On("animationend", () => Dismiss(toast, close.Root));
        _root.Add(toast);
    }

    private void Dismiss(DomNode toast, DomNode close)
    {
        if (toast.HasClass("md-toast--gone")) return;
        toast.Class("md-toast--gone");

        // Free the two handlers before the node leaves, so a page that shows
        // many toasts does not keep a handler for each of them.
        toast.Dispose();
        close.Dispose();
        toast.Remove();
        if (_showing > 0) _showing--;
        _dismissed?.Invoke();
        if (_pending.Count == 0) return;

        var next = _pending[0];
        _pending.RemoveAt(0);
        ShowNow(next);
    }
}

/// <summary>
/// A search over commands, in a dialog. The page opens it, for example from a
/// button or its own shortcut handler.
/// </summary>
public sealed class CommandPalette
{
    private readonly DomNode _input;
    private readonly DomNode _list;
    private readonly List<(string Label, Action Run)> _actions = new();
    private readonly List<DomNode> _items = new();
    private Action? _opened;
    private Action? _closed;

    public DomNode Root { get; }

    public CommandPalette(string placeholder = "Type a command")
    {
        Root = Dom.Create("dialog", "md-palette");
        ControlSizeCss.ApplyDefault(Root);
        Root.Aria("label", placeholder);

        var box = Dom.Div("md-palette__box");
        var field = new TextField(placeholder, leadingIcon: "search");
        _input = field.Input;
        _input.OnValue("input", Filter);
        _input.OnKey(key =>
        {
            if (key == "Enter") RunFirst();
        });
        box.Add(field.Root);

        _list = Dom.Div("md-palette__list");
        _list.Role("listbox");
        box.Add(_list);

        Root.Add(box);
        Dom.AppendToBody(Root);

        // The dialog reports its own close, so Escape reaches the page too.
        Root.On("close", () => _closed?.Invoke());
    }

    /// <summary>Runs on every <see cref="Open"/>.</summary>
    public CommandPalette OnOpen(Action handler)
    {
        _opened = handler;
        return this;
    }

    /// <summary>Runs when the palette closes, by Escape, a command or <see cref="Close"/>.</summary>
    public CommandPalette OnClose(Action handler)
    {
        _closed = handler;
        return this;
    }

    public CommandPalette Add(string label, string? icon, Action run)
    {
        _actions.Add((label, run));

        var item = Dom.Create("button", "md-palette__item");
        item.SetAttr("type", "button");
        if (icon is not null) item.Add(Icons.Create(icon));
        item.Add(Dom.Span("md-palette__label", label));
        item.On("click", () =>
        {
            Close();
            run();
        });

        _list.Add(item);
        _items.Add(item);
        return this;
    }

    public CommandPalette Open()
    {
        Dom.SetDialog(Root.Handle, true);
        Filter(string.Empty);
        _input.Focus();
        _opened?.Invoke();
        return this;
    }

    public CommandPalette Close()
    {
        Dom.SetDialog(Root.Handle, false);
        return this;
    }

    /// <summary>
    /// Takes the palette off the page and frees the handlers of its field, its
    /// items and the dialog, so a palette made again and again leaves nothing on
    /// the body. A removed palette cannot be opened again.
    /// </summary>
    public CommandPalette Remove()
    {
        Dom.SetDialog(Root.Handle, false);

        foreach (var item in _items) item.Dispose();
        _input.Dispose();
        _list.Dispose();
        Root.Dispose();
        Root.Remove();
        return this;
    }

    private void Filter(string text)
    {
        var query = (text ?? string.Empty).Trim();

        for (var i = 0; i < _items.Count; i++)
        {
            var match = query.Length == 0 ||
                _actions[i].Label.Contains(query, StringComparison.OrdinalIgnoreCase);
            _items[i].ToggleClass("md-palette__item--hidden", !match);
        }
    }

    private void RunFirst()
    {
        for (var i = 0; i < _items.Count; i++)
        {
            if (_items[i].HasClass("md-palette__item--hidden")) continue;

            var run = _actions[i].Run;
            Close();
            run();
            return;
        }
    }
}

/// <summary>One call for a yes or no question.</summary>
public static class Confirm
{
    public static Dialog Ask(
        string title,
        string message,
        Action onYes,
        string yesLabel = "Confirm",
        string noLabel = "Cancel")
    {
        var dialog = new Dialog(
            title,
            Dom.Paragraph("md-text", message),
            new DialogAction(noLabel),
            new DialogAction(yesLabel, onYes, true));

        // The dialog takes itself off the page on any close, so a page that asks
        // again and again keeps one dialog at most.
        dialog.OnClose(() => dialog.Remove());

        dialog.Open();
        return dialog;
    }
}

/// <summary>
/// A layer above the page that holds content of your own, with a dim behind it.
/// A click on the dim closes the layer, and a click on the content does not. The
/// layer leaves the page while it is closed, so the content under it stays
/// reachable. The engine of the panel is the stylesheet, so the layer costs no
/// handler of its own beside the dim.
/// </summary>
public sealed class Overlay
{
    private readonly DomNode _backdrop;
    private readonly DomNode _content;
    private Action? _opened;
    private Action? _closed;
    private bool _open;

    public DomNode Root { get; }

    /// <summary>The box the content sits in.</summary>
    public DomNode Content => _content;

    /// <summary>True while the layer is on the page.</summary>
    public bool IsOpen => _open;

    public Overlay(DomNode content)
    {
        Root = Dom.Div("md-overlay");
        ControlSizeCss.ApplyDefault(Root);

        // The dim is a sibling of the content, not its parent, so a click on the
        // content never reaches the handler of the dim.
        _backdrop = Dom.Div("md-overlay__backdrop");
        _backdrop.On("click", BackdropClicked);
        Root.Add(_backdrop);

        _content = Dom.Div("md-overlay__content");
        _content.Add(content);
        Root.Add(_content);

        Dom.AppendToBody(Root);
        Hide();
    }

    /// <summary>Runs on every <see cref="Open"/>.</summary>
    public Overlay OnOpen(Action handler)
    {
        _opened = handler;
        return this;
    }

    /// <summary>
    /// Runs once when the layer closes, whatever closed it: the dim, a call of
    /// <see cref="Close"/>, or Escape through the page's own handler.
    /// </summary>
    public Overlay OnClose(Action handler)
    {
        _closed = handler;
        return this;
    }

    public Overlay Open()
    {
        if (_open) return this;

        _open = true;
        Root.RemoveAttr("hidden");
        _opened?.Invoke();
        return this;
    }

    public Overlay Close()
    {
        if (!_open) return this;

        _open = false;
        Hide();
        _closed?.Invoke();
        return this;
    }

    /// <summary>Where the content sits: center, top, bottom, start or end.</summary>
    public Overlay Placement(OverlayPlacement placement)
    {
        Root.RemoveClass("md-overlay--top")
            .RemoveClass("md-overlay--bottom")
            .RemoveClass("md-overlay--start")
            .RemoveClass("md-overlay--end");

        if (placement != OverlayPlacement.Center)
            Root.Class("md-overlay--" + placement.ToString().ToLowerInvariant());
        return this;
    }

    /// <summary>
    /// True keeps the dim behind the content, and a click on it closes the layer.
    /// False takes the dim away and lets the page under the layer take its clicks.
    /// </summary>
    public Overlay Backdrop(bool on)
    {
        _backdrop.Style("display", on ? string.Empty : "none");
        Root.ToggleClass("md-overlay--clear", !on);
        return this;
    }

    /// <summary>True makes the dim lighter, for a layer over a picture.</summary>
    public Overlay Light(bool on)
    {
        Root.ToggleClass("md-overlay--light", on);
        return this;
    }

    /// <summary>The level of the layer. 0 or less keeps the level of the stylesheet.</summary>
    public Overlay ZIndex(int level)
    {
        Root.Style("z-index", level > 0 ? Numbers.Digits(level) : string.Empty);
        return this;
    }

    /// <summary>Scales the content, with small, normal and large.</summary>
    public Overlay Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

    public Overlay Small() => Size(ControlSize.Small);

    public Overlay Large() => Size(ControlSize.Large);

    /// <summary>
    /// Takes the layer off the page and frees the handlers of the dim, the
    /// content box and the layer, so a page that makes one for each message
    /// leaves nothing on the body. The content you passed in keeps its own
    /// handlers: dispose it yourself when it has work to undo.
    /// </summary>
    public Overlay Remove()
    {
        _backdrop.Dispose();
        _content.Dispose();
        Root.Dispose();
        Root.Remove();
        return this;
    }

    private void BackdropClicked() => Close();

    private void Hide() => Root.SetAttr("hidden", string.Empty);
}
