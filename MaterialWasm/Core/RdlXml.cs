using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace MaterialWasm;

/// <summary>
/// One element of an RDLC report definition, with its attributes, its children
/// and its text. The reader drops namespace prefixes, so a report of any RDL
/// schema reads the same way.
/// </summary>
internal sealed class RdlNode
{
    public RdlNode(string name)
    {
        Name = name;
    }

    public string Name { get; }

    public Dictionary<string, string> Attributes { get; } = new(StringComparer.OrdinalIgnoreCase);

    public List<RdlNode> Children { get; } = new();

    public StringBuilder Text { get; } = new();

    public bool Is(string name) => Name.Equals(name, StringComparison.OrdinalIgnoreCase);

    public string? Attr(string? name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        return Attributes.TryGetValue(name!, out var value) ? value : null;
    }

    public RdlNode? Child(string name)
    {
        for (var i = 0; i < Children.Count; i++)
        {
            if (Children[i].Is(name)) return Children[i];
        }
        return null;
    }

    public List<RdlNode> All(string name)
    {
        var list = new List<RdlNode>();
        for (var i = 0; i < Children.Count; i++)
        {
            if (Children[i].Is(name)) list.Add(Children[i]);
        }
        return list;
    }

    public RdlNode? Path(params string[] names)
    {
        var node = this;
        for (var i = 0; i < names.Length; i++)
        {
            node = node.Child(names[i]);
            if (node is null) return null;
        }
        return node;
    }

    public string Value(string name)
    {
        var node = Child(name);
        return node is null ? string.Empty : node.TextValue();
    }

    public string TextValue() => Text.ToString().Trim();

    public bool Flag(string name)
    {
        var text = Value(name);
        return text.Equals("true", StringComparison.OrdinalIgnoreCase) || text == "1";
    }
}

/// <summary>
/// A small XML reader for report definitions. It reads elements, attributes,
/// comments, CDATA and the usual entities, and it needs no System.Xml.
/// </summary>
internal static class RdlXml
{
    public static RdlNode? Parse(string text)
    {
        if (string.IsNullOrEmpty(text)) return null;

        var stack = new Stack<RdlNode>();
        RdlNode? root = null;
        var i = 0;
        var length = text.Length;

        while (i < length)
        {
            var lt = text.IndexOf('<', i);
            if (lt < 0)
            {
                if (stack.Count > 0) stack.Peek().Text.Append(Decode(text.Substring(i)));
                break;
            }
            if (lt > i && stack.Count > 0) stack.Peek().Text.Append(Decode(text.Substring(i, lt - i)));
            if (lt + 1 >= length) return null;

            var next = text[lt + 1];
            if (next == '?')
            {
                var end = text.IndexOf("?>", lt + 2, StringComparison.Ordinal);
                if (end < 0) return null;
                i = end + 2;
                continue;
            }
            if (next == '!')
            {
                if (lt + 3 < length && string.CompareOrdinal(text, lt, "<!--", 0, 4) == 0)
                {
                    var end = text.IndexOf("-->", lt + 4, StringComparison.Ordinal);
                    if (end < 0) return null;
                    i = end + 3;
                    continue;
                }
                if (lt + 8 < length && string.CompareOrdinal(text, lt, "<![CDATA[", 0, 9) == 0)
                {
                    var end = text.IndexOf("]]>", lt + 9, StringComparison.Ordinal);
                    if (end < 0) return null;
                    if (stack.Count > 0) stack.Peek().Text.Append(text, lt + 9, end - lt - 9);
                    i = end + 3;
                    continue;
                }
                var gt = SkipDeclaration(text, lt + 2);
                if (gt < 0) return null;
                i = gt + 1;
                continue;
            }
            if (next == '/')
            {
                var gt = text.IndexOf('>', lt + 2);
                if (gt < 0 || stack.Count == 0) return null;
                stack.Pop();
                i = gt + 1;
                continue;
            }

            var pos = lt + 1;
            var name = ReadName(text, ref pos);
            if (name.Length == 0) return null;
            var node = new RdlNode(StripPrefix(name));
            var selfClosing = false;

            while (true)
            {
                SkipSpace(text, ref pos);
                if (pos >= length) return null;
                if (text[pos] == '/')
                {
                    selfClosing = true;
                    pos++;
                    SkipSpace(text, ref pos);
                    if (pos >= length || text[pos] != '>') return null;
                    pos++;
                    break;
                }
                if (text[pos] == '>')
                {
                    pos++;
                    break;
                }

                var attrName = ReadName(text, ref pos);
                if (attrName.Length == 0) return null;
                SkipSpace(text, ref pos);
                if (pos >= length || text[pos] != '=') return null;
                pos++;
                SkipSpace(text, ref pos);
                if (pos >= length) return null;
                var quote = text[pos];
                if (quote != '"' && quote != '\'') return null;
                pos++;
                var start = pos;
                while (pos < length && text[pos] != quote) pos++;
                if (pos >= length) return null;
                var raw = text.Substring(start, pos - start);
                pos++;

                var cleanName = StripPrefix(attrName);
                if (!cleanName.StartsWith("xmlns", StringComparison.OrdinalIgnoreCase))
                {
                    node.Attributes[cleanName] = Decode(raw);
                }
            }

            if (stack.Count > 0) stack.Peek().Children.Add(node);
            else
            {
                if (root is not null) return null;
                root = node;
            }

            if (!selfClosing) stack.Push(node);
            i = pos;
        }

        return stack.Count == 0 ? root : null;
    }

    private static void SkipSpace(string text, ref int pos)
    {
        while (pos < text.Length && (text[pos] == ' ' || text[pos] == '\t' || text[pos] == '\r' || text[pos] == '\n')) pos++;
    }

    private static string ReadName(string text, ref int pos)
    {
        var start = pos;
        while (pos < text.Length)
        {
            var c = text[pos];
            if (char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == ':' || c == '.') pos++;
            else break;
        }
        return pos > start ? text.Substring(start, pos - start) : string.Empty;
    }

    private static int SkipDeclaration(string text, int pos)
    {
        var depth = 0;
        while (pos < text.Length)
        {
            var c = text[pos];
            if (c == '[') depth++;
            else if (c == ']' && depth > 0) depth--;
            else if (c == '>' && depth == 0) return pos;
            pos++;
        }
        return -1;
    }

    private static string StripPrefix(string name)
    {
        if (name.StartsWith("xmlns", StringComparison.OrdinalIgnoreCase)) return name;
        var colon = name.IndexOf(':');
        return colon < 0 ? name : name.Substring(colon + 1);
    }

    private static string Decode(string text)
    {
        if (text.IndexOf('&') < 0) return text;

        var sb = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c != '&')
            {
                sb.Append(c);
                continue;
            }

            var end = text.IndexOf(';', i + 1);
            if (end < 0 || end - i > 12)
            {
                sb.Append('&');
                continue;
            }

            var name = text.Substring(i + 1, end - i - 1);
            if (name == "amp") sb.Append('&');
            else if (name == "lt") sb.Append('<');
            else if (name == "gt") sb.Append('>');
            else if (name == "quot") sb.Append('"');
            else if (name == "apos") sb.Append('\'');
            else if (name.Length > 1 && name[0] == '#')
            {
                var code = 0;
                var ok = true;
                if (name.Length > 2 && (name[1] == 'x' || name[1] == 'X'))
                {
                    for (var k = 2; k < name.Length; k++)
                    {
                        var digit = HexValue(name[k]);
                        if (digit < 0)
                        {
                            ok = false;
                            break;
                        }
                        code = code * 16 + digit;
                    }
                }
                else
                {
                    for (var k = 1; k < name.Length; k++)
                    {
                        var digit = name[k];
                        if (digit < '0' || digit > '9')
                        {
                            ok = false;
                            break;
                        }
                        code = code * 10 + (digit - '0');
                    }
                }

                if (ok && code > 0 && code <= 0x10FFFF)
                {
                    if (code <= 0xFFFF) sb.Append((char)code);
                    else sb.Append(char.ConvertFromUtf32(code));
                }
                else
                {
                    sb.Append('&').Append(name).Append(';');
                }
            }
            else
            {
                sb.Append('&').Append(name).Append(';');
            }

            i = end;
        }
        return sb.ToString();
    }

    private static int HexValue(char c)
    {
        if (c >= '0' && c <= '9') return c - '0';
        if (c >= 'a' && c <= 'f') return c - 'a' + 10;
        if (c >= 'A' && c <= 'F') return c - 'A' + 10;
        return -1;
    }
}

/// <summary>Report lengths in pixels at 96 dots per inch.</summary>
internal static class RdlUnits
{
    public static double Pixels(string? text, double fallback)
    {
        if (string.IsNullOrWhiteSpace(text)) return fallback;
        var s = text!.Trim();
        var end = s.Length;
        while (end > 0 && (char.IsLetter(s[end - 1]) || s[end - 1] == '%')) end--;
        var unit = s.Substring(end).ToLowerInvariant();
        var number = s.Substring(0, end).Trim();
        if (!Numbers.TryNumber(number, out var value)) return fallback;

        var factor = 1d;
        if (unit == "in") factor = 96d;
        else if (unit == "cm") factor = 96d / 2.54d;
        else if (unit == "mm") factor = 96d / 25.4d;
        else if (unit == "pt") factor = 96d / 72d;
        else if (unit == "pc") factor = 16d;
        return value * factor;
    }

    public static double Node(RdlNode? parent, string name, double fallback)
    {
        if (parent is null) return fallback;
        return Pixels(parent.Value(name), fallback);
    }
}

/// <summary>HTML and CSS text for the report renderer.</summary>
internal static class RdlHtml
{
    public static string Escape(string? text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        var sb = new StringBuilder(text!.Length + 8);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            switch (c)
            {
                case '&': sb.Append("&amp;"); break;
                case '<': sb.Append("&lt;"); break;
                case '>': sb.Append("&gt;"); break;
                case '"': sb.Append("&quot;"); break;
                case '\'': sb.Append("&#39;"); break;
                default: sb.Append(c); break;
            }
        }
        return sb.ToString();
    }

    public static string CssNumber(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value)) return "0";
        var rounded = Math.Round(value * 100d, MidpointRounding.AwayFromZero) / 100d;
        var negative = rounded < 0;
        if (negative) rounded = -rounded;
        var whole = (long)Math.Floor(rounded);
        var part = (long)Math.Round((rounded - whole) * 100d, MidpointRounding.AwayFromZero);
        if (part >= 100)
        {
            whole++;
            part = 0;
        }

        var sign = negative && (whole != 0 || part != 0) ? "-" : string.Empty;
        if (part == 0) return sign + Numbers.Digits(whole);
        if (part % 10 == 0) return sign + Numbers.Digits(whole) + "." + Numbers.Digits(part / 10);
        return sign + Numbers.Digits(whole) + "." + (part < 10 ? "0" + Numbers.Digits(part) : Numbers.Digits(part));
    }
}

/// <summary>Number and date patterns for report values.</summary>
internal static class RdlFormat
{
    private static readonly string[] Months =
    {
        "January", "February", "March", "April", "May", "June",
        "July", "August", "September", "October", "November", "December",
    };

    private static readonly string[] Days =
    {
        "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday",
    };

    public static string Number(double value, string? format)
    {
        if (double.IsNaN(value) || double.IsInfinity(value)) return string.Empty;
        var f = (format ?? string.Empty).Trim();
        if (f.Length == 0) return Plain(value);
        if (f.StartsWith("General", StringComparison.OrdinalIgnoreCase)) return Plain(value);

        if (char.IsLetter(f[0]))
        {
            var kind = char.ToUpperInvariant(f[0]);
            var suffix = f.Substring(1);
            var digits = 2;
            if (suffix.Length > 0 && Numbers.TryNumber(suffix, out var parsed))
            {
                digits = (int)Math.Round(parsed);
                if (digits < 0) digits = 0;
                if (digits > 9) digits = 9;
            }

            switch (kind)
            {
                case 'N':
                    return Fixed(value, digits, true, string.Empty, string.Empty, 1);
                case 'F':
                    return Fixed(value, digits, false, string.Empty, string.Empty, 1);
                case 'C':
                    return Fixed(value, digits, true, "$", string.Empty, 1);
                case 'P':
                    return Fixed(value * 100d, digits, false, string.Empty, "%", 1);
                case 'D':
                {
                    var rounded = Math.Round(value, MidpointRounding.AwayFromZero);
                    var negative = rounded < 0;
                    var text = Numbers.Digits((long)Math.Abs(rounded));
                    var want = suffix.Length > 0 && Numbers.TryNumber(suffix, out var d) ? (int)d : 1;
                    if (want > 12) want = 12;
                    while (text.Length < want) text = "0" + text;
                    return (negative ? "-" : string.Empty) + text;
                }
                case 'G':
                    return Plain(value);
            }
        }
        return Custom(value, f);
    }

    public static string Plain(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value)) return string.Empty;
        return Fixed(value, 6, false, string.Empty, string.Empty, 1, 0);
    }

    private static string Custom(double value, string pattern)
    {
        var section = pattern;
        var semi = pattern.IndexOf(';');
        if (semi >= 0) section = pattern.Substring(0, semi);
        var body = section;
        var suffix = string.Empty;
        if (body.EndsWith("%", StringComparison.Ordinal)) suffix = "%";

        var dot = body.IndexOf('.');
        var intPattern = dot >= 0 ? body.Substring(0, dot) : body;
        var decPattern = dot >= 0 ? body.Substring(dot + 1) : string.Empty;
        var grouping = intPattern.IndexOf(',') >= 0;
        var minInt = 0;
        for (var i = 0; i < intPattern.Length; i++)
        {
            if (intPattern[i] == '0') minInt++;
        }
        var maxDec = 0;
        var minDec = 0;
        for (var i = 0; i < decPattern.Length; i++)
        {
            if (decPattern[i] == '0')
            {
                maxDec++;
                minDec++;
            }
            else if (decPattern[i] == '#')
            {
                maxDec++;
            }
        }
        return Fixed(value, maxDec, grouping, string.Empty, suffix, minInt, minDec);
    }

    private static string Fixed(double value, int digits, bool grouping, string prefix, string suffix, int minInteger)
    {
        return Fixed(value, digits, grouping, prefix, suffix, minInteger, digits);
    }

    private static string Fixed(double value, int digits, bool grouping, string prefix, string suffix, int minInteger, int minDecimals)
    {
        if (digits < 0) digits = 0;
        if (digits > 9) digits = 9;
        if (minInteger < 1) minInteger = 1;

        var scale = 1d;
        for (var i = 0; i < digits; i++) scale *= 10d;
        var scaleLong = (long)scale;
        var negative = value < 0;
        var scaled = Math.Round(Math.Abs(value) * scale, MidpointRounding.AwayFromZero);
        if (scaled > 9e18) return string.Empty;
        var scaledLong = (long)scaled;
        var whole = scaledLong / scaleLong;
        var frac = scaledLong % scaleLong;
        if (negative && scaledLong == 0) negative = false;

        var wholeText = Numbers.Digits(whole);
        while (wholeText.Length < minInteger) wholeText = "0" + wholeText;
        if (grouping && wholeText.Length > 3)
        {
            var grouped = new StringBuilder();
            var first = wholeText.Length % 3;
            if (first == 0) first = 3;
            grouped.Append(wholeText.Substring(0, first));
            for (var i = first; i < wholeText.Length; i += 3)
            {
                grouped.Append(',');
                grouped.Append(wholeText.Substring(i, 3));
            }
            wholeText = grouped.ToString();
        }

        var text = new StringBuilder();
        if (negative) text.Append('-');
        text.Append(prefix);
        text.Append(wholeText);
        if (digits > 0)
        {
            var fracText = Numbers.Digits(frac);
            while (fracText.Length < digits) fracText = "0" + fracText;
            var keep = fracText.Length;
            if (minDecimals < 0) minDecimals = 0;
            while (keep > minDecimals && fracText[keep - 1] == '0') keep--;
            if (keep > 0)
            {
                text.Append('.');
                text.Append(fracText.Substring(0, keep));
            }
        }
        text.Append(suffix);
        return text.ToString();
    }

    public static bool TryDate(string? text, out DateTime value)
    {
        value = default;
        if (string.IsNullOrWhiteSpace(text)) return false;
        return DateTime.TryParse(text!.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.None, out value);
    }

    public static string Date(DateTime value, string? format)
    {
        var f = (format ?? string.Empty).Trim();
        if (f.Length == 0) return string.Empty;

        switch (f)
        {
            case "d": f = "MM/dd/yyyy"; break;
            case "D": f = "dddd, MMMM d, yyyy"; break;
            case "t": f = "HH:mm"; break;
            case "T": f = "HH:mm:ss"; break;
            case "f":
            case "F": f = "dddd, MMMM d, yyyy HH:mm"; break;
            case "g":
            case "G": f = "MM/dd/yyyy HH:mm"; break;
            case "s": f = "yyyy-MM-ddTHH:mm:ss"; break;
            case "m":
            case "M": f = "MMMM d"; break;
            case "y":
            case "Y": f = "yyyy MMMM"; break;
        }

        var sb = new StringBuilder();
        for (var i = 0; i < f.Length; i++)
        {
            var c = f[i];
            if (c == '\\' && i + 1 < f.Length)
            {
                sb.Append(f[++i]);
                continue;
            }
            if (c == '\'' || c == '"')
            {
                var close = c;
                i++;
                while (i < f.Length && f[i] != close)
                {
                    sb.Append(f[i]);
                    i++;
                }
                continue;
            }
            if (c == 'y')
            {
                var run = Run(f, i, 'y');
                i += run - 1;
                if (run >= 4)
                {
                    var year = Numbers.Digits(value.Year);
                    while (year.Length < 4) year = "0" + year;
                    sb.Append(year);
                }
                else
                {
                    sb.Append(Two(value.Year % 100));
                }
            }
            else if (c == 'M')
            {
                var run = Run(f, i, 'M');
                i += run - 1;
                if (run >= 4) sb.Append(Months[value.Month - 1]);
                else if (run == 3) sb.Append(Months[value.Month - 1].Substring(0, 3));
                else if (run == 2) sb.Append(Two(value.Month));
                else sb.Append(Numbers.Digits(value.Month));
            }
            else if (c == 'd')
            {
                var run = Run(f, i, 'd');
                i += run - 1;
                if (run >= 4) sb.Append(Days[(int)value.DayOfWeek]);
                else if (run == 3) sb.Append(Days[(int)value.DayOfWeek].Substring(0, 3));
                else if (run == 2) sb.Append(Two(value.Day));
                else sb.Append(Numbers.Digits(value.Day));
            }
            else if (c == 'H')
            {
                var run = Run(f, i, 'H');
                i += run - 1;
                sb.Append(run >= 2 ? Two(value.Hour) : Numbers.Digits(value.Hour));
            }
            else if (c == 'h')
            {
                var run = Run(f, i, 'h');
                i += run - 1;
                var hour = value.Hour % 12;
                if (hour == 0) hour = 12;
                sb.Append(run >= 2 ? Two(hour) : Numbers.Digits(hour));
            }
            else if (c == 'm')
            {
                var run = Run(f, i, 'm');
                i += run - 1;
                sb.Append(run >= 2 ? Two(value.Minute) : Numbers.Digits(value.Minute));
            }
            else if (c == 's')
            {
                var run = Run(f, i, 's');
                i += run - 1;
                sb.Append(run >= 2 ? Two(value.Second) : Numbers.Digits(value.Second));
            }
            else if (c == 'f')
            {
                var run = Run(f, i, 'f');
                i += run - 1;
                var ms = Two(value.Millisecond);
                sb.Append(run >= 2 ? ms : ms.Substring(0, 1));
            }
            else if (c == 't')
            {
                var run = Run(f, i, 't');
                i += run - 1;
                sb.Append(value.Hour < 12 ? "AM" : "PM");
            }
            else
            {
                sb.Append(c);
            }
        }
        return sb.ToString();
    }

    public static string Apply(string text, string? format)
    {
        var f = (format ?? string.Empty).Trim();
        if (f.Length == 0 || text.Length == 0) return text;
        var first = char.ToUpperInvariant(f[0]);
        var numeric = first == 'N' || first == 'F' || first == 'C' || first == 'P' || first == 'D' ||
                      first == 'G' || f.IndexOf('0') >= 0 || f.IndexOf('#') >= 0;
        if (numeric && Numbers.TryNumber(text.Trim(), out var number))
        {
            var result = Number(number, f);
            if (result.Length > 0) return result;
        }
        if (TryDate(text, out var date))
        {
            var result = Date(date, f);
            if (result.Length > 0) return result;
        }
        return text;
    }

    private static int Run(string text, int at, char c)
    {
        var end = at;
        while (end < text.Length && text[end] == c) end++;
        return end - at;
    }

    private static string Two(int value) => value < 10 ? "0" + Numbers.Digits(value) : Numbers.Digits(value);
}
