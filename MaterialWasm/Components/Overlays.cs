using System;
using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>A panel under a node you click. Escape or a click outside closes it.</summary>
public sealed class Popover
{
    private readonly Subscription _binding;

    public DomNode Root { get; }

    public DomNode Panel { get; }

    public Popover(DomNode anchor, DomNode content)
    {
        Root = Dom.Div("md-popover-anchor");
        Root.Add(anchor);

        Panel = Dom.Div("md-popover");
        Panel.Add(content);
        Root.Add(Panel);

        // The menu binding opens on a click of the anchor and closes on Escape
        // or a click outside, so a popover needs no new JavaScript.
        _binding = Dom.BindMenu(anchor.Handle, Panel.Handle);
    }

    public Popover Open()
    {
        Panel.Class("md-menu--open");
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
    private int _showing;

    public DomNode Root => _root;

    /// <summary>How many toasts wait behind the ones on screen.</summary>
    public int Pending => _pending.Count;

    public ToastQueue(int max = 3, int milliseconds = 4000)
    {
        _max = max < 1 ? 1 : max;
        _milliseconds = milliseconds < 500 ? 500 : milliseconds;

        _root = Dom.Div("md-toasts");
        _root.Role("status");
        _root.Aria("live", "polite");
        Dom.AppendToBody(_root);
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

    public DomNode Root { get; }

    public CommandPalette(string placeholder = "Type a command")
    {
        Root = Dom.Create("dialog", "md-palette");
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
