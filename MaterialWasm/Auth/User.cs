using System;
using System.Collections.Generic;

namespace MaterialWasm;

/// <summary>
/// One person who signed in: an id, a name, the roles and the claims. A page
/// reads it through <see cref="Session"/>, and the API is the one that says who
/// the person is: this type only carries what the API said.
/// </summary>
public sealed class User
{
    private readonly List<string> _roles = new();
    private readonly Dictionary<string, string> _claims = new(StringComparer.OrdinalIgnoreCase);

    public User(string name, string id = "", IEnumerable<string>? roles = null)
    {
        Name = name ?? string.Empty;
        Id = id ?? string.Empty;

        if (roles is not null)
        {
            foreach (var role in roles)
            {
                if (!string.IsNullOrEmpty(role)) _roles.Add(role);
            }
        }
    }

    /// <summary>The name the page shows.</summary>
    public string Name { get; }

    /// <summary>The id the API knows, as the <c>sub</c> claim carries it.</summary>
    public string Id { get; }

    /// <summary>The roles the API gave, as <c>role</c> or <c>roles</c> carries them.</summary>
    public IReadOnlyList<string> Roles => _roles;

    /// <summary>Every other claim the token carries, with one value each.</summary>
    public IReadOnlyDictionary<string, string> Claims => _claims;

    /// <summary>True when the person has the role, with no regard to the case.</summary>
    public bool InRole(string role)
    {
        if (string.IsNullOrEmpty(role)) return false;

        foreach (var known in _roles)
        {
            if (string.Equals(known, role, StringComparison.OrdinalIgnoreCase)) return true;
        }

        return false;
    }

    /// <summary>The value of a claim, or null.</summary>
    public string? Claim(string name) => _claims.TryGetValue(name, out var value) ? value : null;

    /// <summary>Gives one claim a value, for a page that knows more than the token says.</summary>
    public User WithClaim(string name, string value)
    {
        if (!string.IsNullOrEmpty(name)) _claims[name] = value ?? string.Empty;
        return this;
    }

    /// <summary>Gives the person one more role.</summary>
    public User WithRole(string role)
    {
        if (!string.IsNullOrEmpty(role) && !InRole(role)) _roles.Add(role);
        return this;
    }

    /// <summary>
    /// The person that a token names, or null when the text is not a token. The
    /// page does not check the signature: the API does that on every call, and
    /// this text only says what the user may see.
    /// </summary>
    public static User? FromToken(string? token)
    {
        if (string.IsNullOrEmpty(token)) return null;

        var parts = token!.Split('.');
        if (parts.Length < 2) return null;

        var payload = Json.DecodeBase64Url(parts[1]);
        if (payload is null) return null;

        var claims = Json.ReadObject(payload);
        if (claims is null) return null;

        return FromClaims(claims);
    }

    /// <summary>
    /// The person that the answer of the API names: a token, or a flat object
    /// with <c>id</c>, <c>name</c> and <c>roles</c>.
    /// </summary>
    public static User? FromJson(string? text)
    {
        if (string.IsNullOrEmpty(text)) return null;

        var trimmed = text!.TrimStart();
        if (trimmed.Length == 0) return null;
        if (trimmed[0] != '{') return FromToken(text);

        var claims = Json.ReadObject(trimmed);
        if (claims is null) return null;

        // A token in the object wins: it carries the roles the API gave.
        if (claims.TryGetValue("token", out var tokens) && tokens.Count > 0)
        {
            var fromToken = FromToken(tokens[0]);
            if (fromToken is not null) return fromToken;
        }

        return FromClaims(claims);
    }

    /// <summary>Makes the person from the claims of a token or an answer.</summary>
    private static User FromClaims(Dictionary<string, List<string>> claims)
    {
        var name = First(claims, "name") ?? First(claims, "preferred_username") ?? First(claims, "unique_name") ?? First(claims, "given_name") ?? First(claims, "sub");
        var id = First(claims, "sub") ?? First(claims, "nameid") ?? string.Empty;
        var user = new User(name ?? string.Empty, id);

        AddRoles(claims, "role", user);
        AddRoles(claims, "roles", user);

        foreach (var pair in claims)
        {
            if (IsKnown(pair.Key)) continue;
            if (pair.Value.Count != 1) continue;

            user._claims[pair.Key] = pair.Value[0];
        }

        return user;
    }

    private static bool IsKnown(string name) =>
        name.Equals("role", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("roles", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("name", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("preferred_username", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("unique_name", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("given_name", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("sub", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("nameid", StringComparison.OrdinalIgnoreCase);

    private static void AddRoles(Dictionary<string, List<string>> claims, string name, User user)
    {
        if (!claims.TryGetValue(name, out var values)) return;

        foreach (var value in values)
        {
            // A token may put several roles in one text, with a comma or a space.
            foreach (var role in value.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                user.WithRole(role.Trim());
            }
        }
    }

    private static string? First(Dictionary<string, List<string>> claims, string name) =>
        claims.TryGetValue(name, out var values) && values.Count > 0 ? values[0] : null;

    /// <summary>The person, as the page reads it in a message.</summary>
    public override string ToString() => Name.Length > 0 ? Name : Id;
}
