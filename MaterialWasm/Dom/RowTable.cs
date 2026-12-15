using System;
using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>
/// The row makers of the long lists, by the id the page calls back with. A row
/// maker holds its list and the control that made it, so the table must let it go
/// when the list leaves the page. Otherwise a removed list keeps its control for
/// the life of the app.
/// </summary>
internal sealed class RowTable
{
    // The box of each row maker, by its id. The box is a handle in the
    // ahead-of-time build and an element in the tests, so the type is object.
    private readonly Dictionary<int, (object Items, Func<int, object> Build)> _rows = new();

    private int _next;

    /// <summary>How many row makers the table holds now.</summary>
    internal int Count => _rows.Count;

    /// <summary>Keeps a row maker and gives the id the page calls back with.</summary>
    internal int Add(object items, Func<int, object> build)
    {
        var id = ++_next;
        _rows[id] = (items, build);
        return id;
    }

    /// <summary>True when the id still has a row maker. It gives the box and the maker.</summary>
    internal bool TryFind(int id, out object items, out Func<int, object>? build)
    {
        if (_rows.TryGetValue(id, out var row))
        {
            items = row.Items;
            build = row.Build;
            return true;
        }

        items = null!;
        build = null;
        return false;
    }

    /// <summary>The id of the row maker of one box, or 0 when the box has none.</summary>
    internal int IdOf(object items)
    {
        foreach (var pair in _rows)
        {
            if (Equals(pair.Value.Items, items)) return pair.Key;
        }

        return 0;
    }

    /// <summary>Lets go of one row maker, for a list that leaves the page.</summary>
    internal void Forget(int id) => _rows.Remove(id);

    /// <summary>Lets go of every row maker of one box, for a box that is removed.</summary>
    internal void ForgetItems(object items)
    {
        if (_rows.Count == 0) return;

        // The names go in a list first, because a map may not change while it is
        // walked.
        List<int>? gone = null;
        foreach (var pair in _rows)
        {
            if (!Equals(pair.Value.Items, items)) continue;
            (gone ??= new List<int>()).Add(pair.Key);
        }

        if (gone is null) return;

        foreach (var id in gone) _rows.Remove(id);
    }

    /// <summary>Lets go of every row maker, so a test starts from nothing.</summary>
    internal void Clear() => _rows.Clear();
}
