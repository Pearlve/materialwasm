using System;

namespace MaterialWasm;

/// <summary>
/// Values for one deployment. The page sets <c>window.MaterialEnv</c> before the
/// module starts, so the same build can run in development and in production
/// with a different file. <see cref="Mode"/> is <c>development</c> on a local
/// host and <c>production</c> everywhere else, unless the page says otherwise.
/// </summary>
public static class Env
{
    public const string Development = "development";

    public const string Production = "production";

    /// <summary>The mode of this page: <c>development</c>, <c>production</c> or a name you set.</summary>
    public static string Mode => DomBackend.EnvMode();

    public static bool IsDevelopment => string.Equals(Mode, Development, StringComparison.OrdinalIgnoreCase);

    public static bool IsProduction => string.Equals(Mode, Production, StringComparison.OrdinalIgnoreCase);

    /// <summary>True when the mode has this name, such as <c>staging</c>.</summary>
    public static bool Is(string mode) => string.Equals(Mode, mode, StringComparison.OrdinalIgnoreCase);

    /// <summary>True when the page sets the variable and it is not empty.</summary>
    public static bool Has(string key) => Get(key) is not null;

    /// <summary>The value, or null when the page does not set it.</summary>
    public static string? Get(string key)
    {
        var value = DomBackend.EnvValue(key);
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    public static string Get(string key, string fallback) => Get(key) ?? fallback;

    public static bool GetBool(string key, bool fallback = false)
    {
        var value = Get(key);
        if (value is null) return fallback;

        return value.ToLowerInvariant() switch
        {
            "true" or "1" or "yes" or "on" => true,
            "false" or "0" or "no" or "off" => false,
            _ => fallback,
        };
    }

    public static int GetInt(string key, int fallback = 0) =>
        Get(key) is { } value && int.TryParse(value, out var number) ? number : fallback;

    /// <summary>The value, and a throw with the name when the page does not set it.</summary>
    public static string Require(string key) =>
        Get(key) ?? throw new InvalidOperationException(
            "The page does not set " + key + ". Add it to window.MaterialEnv before the module starts.");

    /// <summary>One of two values, by the mode: the development one or the production one.</summary>
    public static T Choose<T>(T development, T production) => IsProduction ? production : development;
}
