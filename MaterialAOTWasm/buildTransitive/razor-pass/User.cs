// The session and API calls a page may make. The pass compiles a page against
// these, and the app compiles the same calls against the real types in
// MaterialAOTWasm.Base. Nothing here ships to the browser.

using System;
using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>One person who signed in: an id, a name, the roles and the claims.</summary>
public sealed class User
{
    public User(string name, string id = "", IEnumerable<string>? roles = null)
    {
        Name = name;
        Id = id;
    }

    public string Name { get; }

    public string Id { get; }

    public IReadOnlyList<string> Roles { get; } = Array.Empty<string>();

    public IReadOnlyDictionary<string, string> Claims { get; } = new Dictionary<string, string>();

    public bool InRole(string role) => false;

    public string? Claim(string name) => null;

    public static User? FromToken(string? token) => null;

    public static User? FromJson(string? text) => null;
}
