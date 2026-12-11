using System;
using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>
/// One row per item, matched by a key. A change to the items keeps the rows that
/// are still there and moves only the rows that are out of order, so a filter or
/// a new item costs a few DOM calls instead of a rebuild.
/// </summary>
public sealed class ForEach<T> : IDisposable
{
    private readonly DomNode _parent;
    private readonly Func<T, string> _key;
    private readonly Func<T, DomNode> _create;
    private readonly Action<DomNode, T>? _update;
    private readonly List<string> _keys = new();
    private readonly List<DomNode> _rows = new();
    private readonly IDisposable _subscription;

    private bool _disposed;

    /// <summary>
    /// Binds the items to the parent, and builds the rows now. The rows belong to
    /// the parent: removing the parent removes them.
    /// </summary>
    public ForEach(
        DomNode parent,
        IReadSignal<T[]> items,
        Func<T, string> key,
        Func<T, DomNode> create,
        Action<DomNode, T>? update = null)
    {
        _parent = parent;
        _key = key;
        _create = create;
        _update = update;
        _subscription = items.Subscribe(Refresh);
        parent.Keep(this);
    }

    /// <summary>How many rows are in the list.</summary>
    public int Count => _rows.Count;

    public void Dispose()
    {
        if (_disposed) return;

        _disposed = true;
        _subscription.Dispose();
        foreach (var row in _rows) row.Remove();
        _rows.Clear();
        _keys.Clear();
    }

    private void Refresh(T[] items)
    {
        if (_disposed) return;

        var oldCount = _rows.Count;
        var kept = new bool[oldCount];
        var order = new List<DomNode>(oldCount);
        var next = new DomNode[items.Length];
        var keys = new string[items.Length];

        for (var i = 0; i < items.Length; i++)
        {
            var key = _key(items[i]);
            keys[i] = key;

            var at = -1;
            for (var j = 0; j < oldCount; j++)
            {
                if (!kept[j] && string.Equals(_keys[j], key, StringComparison.Ordinal))
                {
                    at = j;
                    break;
                }
            }

            if (at >= 0)
            {
                kept[at] = true;
                next[i] = _rows[at];
            }
            else
            {
                next[i] = _create(items[i]);
            }

            if (_update is not null) _update(next[i], items[i]);
        }

        // A row keeps its place among the rows that stay.
        for (var j = 0; j < oldCount; j++)
        {
            if (kept[j]) order.Add(_rows[j]);
            else _rows[j].Remove();
        }

        Place(order, next);

        _rows.Clear();
        _keys.Clear();
        foreach (var row in next) _rows.Add(row);
        foreach (var key in keys) _keys.Add(key);
    }

    /// <summary>
    /// Puts the rows in order, and moves only a row that sits before the row it
    /// must follow.
    /// </summary>
    private void Place(List<DomNode> order, DomNode[] next)
    {
        DomNode? anchor = null;
        var anchorAt = -1;

        foreach (var row in next)
        {
            var at = order.IndexOf(row);

            if (anchor is null)
            {
                // The first row comes after the parent's other children, and
                // before the first row that stays.
                if (at != 0)
                {
                    if (order.Count > 0) Dom.InsertBefore(_parent.Handle, row.Handle, order[0].Handle);
                    else _parent.Add(row);
                }
            }
            else if (at < 0 || (anchorAt >= 0 && at < anchorAt))
            {
                Dom.InsertAfter(_parent.Handle, row.Handle, anchor.Handle);
            }

            anchor = row;
            anchorAt = at;
        }
    }
}
