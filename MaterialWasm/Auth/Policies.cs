using System;
using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>
/// The rules a page may name, as ASP.NET Core names a policy. A rule reads the
/// person, and says yes or no. The page names the rule, so the rule stays in one
/// place and the markup stays short.
/// </summary>
public static class Policies
{
    private static readonly Dictionary<string, Func<User?, bool>> Rules = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The names of the rules the page added.</summary>
    public static IReadOnlyCollection<string> Names => Rules.Keys;

    /// <summary>Adds a rule, or replaces the rule of the same name.</summary>
    public static void Add(string name, Func<User?, bool> rule)
    {
        if (string.IsNullOrEmpty(name) || rule is null) return;

        Rules[name] = rule;
    }

    /// <summary>
    /// True when the person fits the rule. A name that no rule holds says no,
    /// so a page that spells a rule wrong shows less and not more.
    /// </summary>
    public static bool Fits(string? name, User? user)
    {
        if (string.IsNullOrEmpty(name)) return true;
        if (user is null) return false;
        if (!Rules.TryGetValue(name!, out var rule)) return false;

        return rule(user);
    }

    public static void Remove(string name)
    {
        if (!string.IsNullOrEmpty(name)) Rules.Remove(name);
    }

    public static void Clear() => Rules.Clear();
}
