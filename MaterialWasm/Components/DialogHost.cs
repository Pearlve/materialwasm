using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace MaterialWasm;

/// <summary>
/// One dialog at a time for a C# page. Call Show from any handler and await the
/// picked action; the page keeps no open flag of its own.
/// </summary>
public static class DialogHost
{
    private static Dialog? _dialog;
    private static IReadOnlyList<Action> _actions = Array.Empty<Action>();
    private static TaskCompletionSource<string?>? _pending;
    private static bool _picked;

    /// <summary>The size of the service dialogs. Null uses the global size.</summary>
    public static ControlSize? Size { get; set; }

    /// <summary>True keeps the title in view while the service dialog body scrolls.</summary>
    public static bool FixedHeader { get; set; }

    /// <summary>True keeps the action in view while the service dialog body scrolls.</summary>
    public static bool FixedFooter { get; set; }

    /// <summary>True closes the service dialog on Escape. False keeps it open until an action or code closes it.</summary>
    public static bool CloseOnEscape { get; set; } = true;

    /// <summary>True closes the service dialog on a click behind it. False keeps it open until an action or code closes it.</summary>
    public static bool CloseOnOutsideClick { get; set; } = true;

    /// <summary>One action of a service dialog.</summary>
    public sealed class Action
    {
        /// <summary>The text on the button, and the value that Show returns.</summary>
        public string Label { get; }

        /// <summary>Runs when the user picks this action, before the dialog closes.</summary>
        public Func<Task>? Handler { get; }

        /// <summary>True for the filled button, false for the text button.</summary>
        public bool Primary { get; }

        /// <summary>An action without a handler.</summary>
        public Action(string label, bool primary = false)
        {
            Label = label;
            Primary = primary;
        }

        /// <summary>An action with synchronous work before the dialog closes.</summary>
        public Action(string label, System.Action handler, bool primary = false)
            : this(label, Wrap(handler), primary)
        {
        }

        /// <summary>An action with async work before the dialog closes.</summary>
        public Action(string label, Func<Task> handler, bool primary = false)
        {
            Label = label;
            Handler = handler;
            Primary = primary;
        }

        private static Func<Task> Wrap(System.Action handler) => () =>
        {
            handler();
            return Task.CompletedTask;
        };
    }

    /// <summary>
    /// Shows a dialog with a title, one line of text and one action. Returns the
    /// text of the picked action, or null when the dialog closes without one.
    /// Null options use the service settings.
    /// </summary>
    public static Task<string?> Show(string title, string body, string action = "Close", bool? fixedHeader = null, bool? fixedFooter = null,
        ControlSize? size = null, bool? closeOnEscape = null, bool? closeOnOutsideClick = null)
        => Show(title, Text(body), new[] { new Action(action, true) }, fixedHeader, fixedFooter, size, closeOnEscape, closeOnOutsideClick);

    /// <summary>
    /// Shows a dialog with a title, one line of text and actions. Each action runs
    /// its own handler before the dialog closes. Returns the text of the picked
    /// action, or null when Escape, an outside click or Hide closes the dialog.
    /// Null options use the service settings.
    /// </summary>
    public static Task<string?> Show(string title, string body, IReadOnlyList<Action> actions, bool? fixedHeader = null, bool? fixedFooter = null,
        ControlSize? size = null, bool? closeOnEscape = null, bool? closeOnOutsideClick = null)
        => Show(title, Text(body), actions, fixedHeader, fixedFooter, size, closeOnEscape, closeOnOutsideClick);

    /// <summary>
    /// Shows a dialog with a title, custom content and one action. Returns the text
    /// of the picked action, or null when the dialog closes without one.
    /// </summary>
    public static Task<string?> Show(string title, DomNode body, string action = "Close", bool? fixedHeader = null, bool? fixedFooter = null,
        ControlSize? size = null, bool? closeOnEscape = null, bool? closeOnOutsideClick = null)
        => Show(title, body, new[] { new Action(action, true) }, fixedHeader, fixedFooter, size, closeOnEscape, closeOnOutsideClick);

    /// <summary>
    /// Shows a dialog with a title, custom content and actions. Each action runs
    /// its own handler before the dialog closes. Returns the text of the picked
    /// action, or null when Escape, an outside click or Hide closes the dialog.
    /// Null options use the service settings.
    /// </summary>
    public static Task<string?> Show(string title, DomNode body, IReadOnlyList<Action> actions, bool? fixedHeader = null, bool? fixedFooter = null,
        ControlSize? size = null, bool? closeOnEscape = null, bool? closeOnOutsideClick = null)
    {
        if (body is null || actions is null || actions.Count == 0) return Task.FromResult<string?>(null);

        Hide();

        var pending = new TaskCompletionSource<string?>();
        var dialogActions = new DialogAction[actions.Count];
        for (var i = 0; i < actions.Count; i++)
        {
            var index = i;
            dialogActions[i] = new DialogAction(actions[i].Label, () => { _ = PickAsync(index); }, actions[i].Primary);
        }

        var dialog = new Dialog(title, body, dialogActions)
            .CloseOnAction(false)
            .CloseOnEscape(closeOnEscape ?? CloseOnEscape)
            .CloseOnOutsideClick(closeOnOutsideClick ?? CloseOnOutsideClick);
        if (fixedHeader ?? FixedHeader) dialog.FixedHeader();
        if (fixedFooter ?? FixedFooter) dialog.FixedFooter();
        var useSize = size ?? Size;
        if (useSize is not null) dialog.Size(useSize.Value);

        _dialog = dialog;
        _pending = pending;
        _actions = actions;
        _picked = false;
        dialog.OnClose(() =>
        {
            if (ReferenceEquals(_pending, pending)) Finish(null);
        });
        dialog.Open();
        return pending.Task;
    }

    /// <summary>Closes the dialog the service shows. The waiting Show returns null.</summary>
    public static void Hide() => Finish(null);

    private static DomNode Text(string text) => Dom.Paragraph("md-text", text);

    private static async Task PickAsync(int index)
    {
        var pending = _pending;
        var dialog = _dialog;
        var actions = _actions;
        if (pending is null || dialog is null || _picked || index < 0 || index >= actions.Count) return;

        _picked = true;
        var action = actions[index];
        Exception? error = null;
        try
        {
            if (action.Handler is not null) await action.Handler();
        }
        catch (Exception ex)
        {
            error = ex;
        }

        // Hide, Escape, an outside click or a new Show took this dialog away.
        if (!ReferenceEquals(_pending, pending) || !ReferenceEquals(_dialog, dialog)) return;
        Finish(action.Label, error);
    }

    private static void Finish(string? result, Exception? error = null)
    {
        var pending = _pending;
        var dialog = _dialog;
        _pending = null;
        _dialog = null;
        _actions = Array.Empty<Action>();
        _picked = false;

        if (dialog is not null)
        {
            dialog.Close();
            dialog.Remove();
        }

        if (pending is null) return;
        if (error is not null) pending.TrySetException(error);
        else pending.TrySetResult(result);
    }
}
