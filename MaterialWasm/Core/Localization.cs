using System;

namespace MaterialWasm;

/// <summary>
/// A small set of locales for an ahead-of-time page. Each locale gives the
/// direction of its script and the separators of its numbers and short dates,
/// with no culture data from the runtime. The list stays small so the module
/// stays small too.
/// </summary>
public static class MaterialLocale
{
    /// <summary>The locale in use. It starts as en-US.</summary>
    public static string Current { get; private set; } = "en-US";

    /// <summary>The names this helper knows, in a short and stable order.</summary>
    public static readonly string[] Names =
    {
        "en-US", "en-GB", "de-DE", "fr-FR", "es-ES", "ja-JP", "ar-EG",
    };

    public static event Action? Changed;

    /// <summary>
    /// Uses one of the known locales. A language with no region picks its
    /// first listed region: en picks en-US, de picks de-DE, ar picks ar-EG.
    /// A name outside the list leaves the locale as it was and returns false.
    /// </summary>
    public static bool Use(string? locale)
    {
        if (!TryFind(locale, out var name, out var info)) return false;

        Current = name;
        Dom.SetThemeOption("lang", name);
        MaterialTheme.SetDirection(info.Direction);
        Changed?.Invoke();
        return true;
    }

    /// <summary>The direction of the locale in use.</summary>
    public static TextDirection Direction => Find(Current).Direction;

    /// <summary>
    /// Formats a number with the separators of the locale in use. The number
    /// of decimals is fixed, from 0 to 6.
    /// </summary>
    public static string Number(double value, int decimals = 2)
    {
        var info = Find(Current);
        if (double.IsNaN(value) || double.IsInfinity(value)) value = 0;
        if (decimals < 0) decimals = 0;
        if (decimals > 6) decimals = 6;

        var negative = value < 0;
        if (negative) value = -value;

        long scale = 1;
        for (var i = 0; i < decimals; i++) scale *= 10;

        var scaled = (long)Math.Round(value * scale);
        var whole = scaled / scale;
        var fraction = scaled % scale;

        var integer = Group(Numbers.Digits(whole), info.Group);
        var text = integer;
        if (decimals > 0)
        {
            var part = Numbers.Digits(fraction);
            while (part.Length < decimals) part = "0" + part;
            text = integer + info.Decimal + part;
        }

        text = DigitsFor(text, info);
        return negative ? "-" + text : text;
    }

    /// <summary>
    /// Formats a short date in the order of the locale in use, such as
    /// 12/20/2026 for en-US and 20.12.2026 for de-DE.
    /// </summary>
    public static string Date(DateTime date)
    {
        var info = Find(Current);
        var day = Two(date.Day);
        var month = Two(date.Month);
        var year = Numbers.Digits(date.Year);

        string text;
        if (info.DateOrder == 0) text = month + info.DateSeparator + day + info.DateSeparator + year;
        else if (info.DateOrder == 1) text = day + info.DateSeparator + month + info.DateSeparator + year;
        else text = year + info.DateSeparator + month + info.DateSeparator + day;

        return DigitsFor(text, info);
    }

    private static string Two(int value) => value < 10 ? "0" + Numbers.Digits(value) : Numbers.Digits(value);

    private static string Group(string digits, string separator)
    {
        if (digits.Length <= 3) return digits;

        var first = digits.Length % 3;
        if (first == 0) first = 3;

        var text = digits.Substring(0, first);
        for (var i = first; i < digits.Length; i += 3)
        {
            text += separator + digits.Substring(i, 3);
        }
        return text;
    }

    private static string DigitsFor(string text, LocaleInfo info)
    {
        if (!info.ArabicDigits) return text;

        var digits = "٠١٢٣٤٥٦٧٨٩";
        var result = text.ToCharArray();
        for (var i = 0; i < result.Length; i++)
        {
            var c = result[i];
            if (c >= '0' && c <= '9') result[i] = digits[c - '0'];
        }
        return new string(result);
    }

    private static bool TryFind(string? locale, out string name, out LocaleInfo info)
    {
        name = string.Empty;
        info = default;

        if (string.IsNullOrWhiteSpace(locale))
        {
            name = "en-US";
            info = Find(name);
            return true;
        }

        var text = locale!.Trim().Replace('_', '-');
        for (var i = 0; i < Names.Length; i++)
        {
            if (string.Equals(Names[i], text, StringComparison.OrdinalIgnoreCase))
            {
                name = Names[i];
                info = Find(name);
                return true;
            }
        }

        // A language without a region picks the first listed locale of it.
        var dash = text.IndexOf('-');
        var language = dash > 0 ? text.Substring(0, dash) : text;
        for (var i = 0; i < Names.Length; i++)
        {
            var known = Names[i];
            var knownLanguage = known.Substring(0, known.IndexOf('-'));
            if (!string.Equals(knownLanguage, language, StringComparison.OrdinalIgnoreCase)) continue;

            name = known;
            info = Find(name);
            return true;
        }

        return false;
    }

    private static LocaleInfo Find(string name)
    {
        return name switch
        {
            "en-GB" => new LocaleInfo(",", ".", 1, "/", TextDirection.Ltr, false),
            "de-DE" => new LocaleInfo(".", ",", 1, ".", TextDirection.Ltr, false),
            "fr-FR" => new LocaleInfo("\u202f", ",", 1, "/", TextDirection.Ltr, false),
            "es-ES" => new LocaleInfo(".", ",", 1, "/", TextDirection.Ltr, false),
            "ja-JP" => new LocaleInfo(",", ".", 2, "/", TextDirection.Ltr, false),
            "ar-EG" => new LocaleInfo("٬", "٫", 1, "/", TextDirection.Rtl, true),
            _ => new LocaleInfo(",", ".", 0, "/", TextDirection.Ltr, false),
        };
    }

    /// <summary>The layout facts of one locale.</summary>
    private readonly struct LocaleInfo
    {
        public LocaleInfo(string group, string dec, int order, string dateSeparator,
                          TextDirection direction, bool arabicDigits)
        {
            Group = group;
            Decimal = dec;
            DateOrder = order;
            DateSeparator = dateSeparator;
            Direction = direction;
            ArabicDigits = arabicDigits;
        }

        public string Group { get; }
        public string Decimal { get; }
        public int DateOrder { get; }
        public string DateSeparator { get; }
        public TextDirection Direction { get; }
        public bool ArabicDigits { get; }
    }
}
