using System;

namespace MaterialWasm;

public static class MaterialLocale
{
    public static string Current => "en-US";

    public static readonly string[] Names = { "en-US", "en-GB", "de-DE", "fr-FR", "es-ES", "ja-JP", "ar-EG" };

    public static event Action? Changed;

    public static TextDirection Direction => TextDirection.Ltr;

    public static bool Use(string? locale) => false;

    public static string Number(double value, int decimals = 2) => value.ToString();

    public static string Date(DateTime date) => date.ToString();

    public static string Text(string key) => key;

    public static string Text(string key, params string[] args) => key;

    public static string Digits(string? text) => text ?? string.Empty;
}
