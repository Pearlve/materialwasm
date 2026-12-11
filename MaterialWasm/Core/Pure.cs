using System;

namespace MaterialWasm;

/// <summary>
/// The logic that needs no page: number text, the email check, grid paging and
/// the calendar offset. The test project compiles this file alone.
/// </summary>
internal static class Numbers
{
    public static string Digits(long value)
    {
        if (value == 0) return "0";

        Span<char> buffer = stackalloc char[20];
        var index = buffer.Length;
        while (value > 0 && index > 0)
        {
            buffer[--index] = (char)('0' + (int)(value % 10));
            value /= 10;
        }
        return new string(buffer[index..]);
    }

    // A small reader and writer for numbers. double.TryParse and ToString pull in
    // the full number code of the runtime, which is tens of KB in a wasm module.
    public static bool TryNumber(string text, out double value)
    {
        value = 0;
        var negative = false;
        var index = 0;

        if (text.Length > 0 && (text[0] == '-' || text[0] == '+'))
        {
            negative = text[0] == '-';
            index = 1;
        }

        var digits = 0;
        var scale = 1.0;
        var dot = false;

        for (; index < text.Length; index++)
        {
            var c = text[index];
            if (c == '.' && !dot)
            {
                dot = true;
                continue;
            }
            if (c < '0' || c > '9') return false;

            digits++;
            if (dot)
            {
                scale *= 10;
                value += (c - '0') / scale;
            }
            else
            {
                value = value * 10 + (c - '0');
            }
        }

        if (digits == 0) return false;
        if (negative) value = -value;
        return true;
    }

    public static string Format(double value)
    {
        var scaled = (long)Math.Round(value * 1000);
        var negative = scaled < 0;
        if (negative) scaled = -scaled;

        var text = Digits(scaled / 1000);
        var part = scaled % 1000;
        if (part > 0)
        {
            var fraction = Digits(part);
            while (fraction.Length < 3) fraction = "0" + fraction;
            while (fraction.Length > 0 && fraction[fraction.Length - 1] == '0')
            {
                fraction = fraction.Substring(0, fraction.Length - 1);
            }
            text = text + "." + fraction;
        }

        return negative ? "-" + text : text;
    }
}

/// <summary>The text checks that need no page.</summary>
internal static class TextRules
{
    public static bool IsEmail(string text)
    {
        var at = text.IndexOf('@');
        if (at <= 0 || at == text.Length - 1) return false;
        if (text.IndexOf(' ') >= 0) return false;
        var dot = text.IndexOf('.', at);
        return dot > at + 1 && dot < text.Length - 1;
    }
}

/// <summary>The paging numbers of a grid. A page size of 0 means one page.</summary>
internal static class Paging
{
    public static int PageCount(int total, int pageSize)
    {
        var count = pageSize > 0 ? (total + pageSize - 1) / pageSize : 1;
        return count < 1 ? 1 : count;
    }

    public static int Start(int page, int pageSize) => pageSize > 0 ? (page - 1) * pageSize : 0;

    public static int End(int start, int pageSize, int total) =>
        pageSize > 0 ? Math.Min(start + pageSize, total) : total;
}

/// <summary>The calendar offset of the first of a month, with Monday first.</summary>
internal static class CalendarMath
{
    public static int MondayOffset(DateTime month) => ((int)month.DayOfWeek + 6) % 7;
}
