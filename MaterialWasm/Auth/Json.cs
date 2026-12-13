using System;
using System.Collections.Generic;
using System.Text;

namespace MaterialWasm;

/// <summary>
/// A small reader for the text that a token or an answer holds. It reads a flat
/// object: a name, and a text, a number, true, false, null, or a list of them.
/// A part that is itself an object is skipped, because a claim never needs it.
/// The reader is here and not a package, so a build carries no reflection and
/// the two paths read the same text the same way.
/// </summary>
internal static class Json
{
    /// <summary>Reads the object at the start of the text, or null.</summary>
    internal static Dictionary<string, List<string>>? ReadObject(string? text)
    {
        if (string.IsNullOrEmpty(text)) return null;

        var at = 0;
        var result = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        if (!ReadObject(text!, ref at, result)) return null;
        return result;
    }

    /// <summary>Reads one object into the map, so a nested object can be skipped.</summary>
    private static bool ReadObject(string text, ref int at, Dictionary<string, List<string>> into)
    {
        at = SkipSpace(text, at);
        if (at >= text.Length || text[at] != '{') return false;

        at++;

        while (true)
        {
            at = SkipSpace(text, at);
            if (at >= text.Length) return false;

            if (text[at] == '}') { at++; return true; }
            if (text[at] == ',') { at++; continue; }
            if (text[at] != '"') return false;

            var name = ReadText(text, ref at);
            if (name is null) return false;

            at = SkipSpace(text, at);
            if (at >= text.Length || text[at] != ':') return false;

            at = SkipSpace(text, at + 1);
            if (!ReadValue(text, ref at, name, into)) return false;
        }
    }

    /// <summary>Reads one value: a text, a number, a word, a list, or an object to skip.</summary>
    private static bool ReadValue(string text, ref int at, string name, Dictionary<string, List<string>> into)
    {
        if (at >= text.Length) return false;

        // A part that is itself an object is skipped: a claim holds no object.
        if (text[at] == '{')
        {
            return Skip(text, ref at, '{', '}');
        }

        if (text[at] == '[')
        {
            at++;

            while (true)
            {
                at = SkipSpace(text, at);
                if (at >= text.Length) return false;
                if (text[at] == ']') { at++; return true; }
                if (text[at] == ',') { at++; continue; }

                if (text[at] == '{')
                {
                    if (!Skip(text, ref at, '{', '}')) return false;
                    continue;
                }

                if (!ReadValue(text, ref at, name, into)) return false;
            }
        }

        if (text[at] == '"')
        {
            var value = ReadText(text, ref at);
            if (value is null) return false;

            Add(into, name, value);
            return true;
        }

        // A number, true, false or null, to the next comma or end of the object.
        var start = at;
        while (at < text.Length && text[at] != ',' && text[at] != '}' && text[at] != ']')
        {
            at++;
        }

        var word = text.Substring(start, at - start).Trim();
        if (word.Length == 0) return false;
        if (word == "null") return true;

        Add(into, name, word);
        return true;
    }

    /// <summary>Reads a text, with the letters that a text may carry escaped.</summary>
    private static string? ReadText(string text, ref int at)
    {
        if (at >= text.Length || text[at] != '"') return null;

        at++;
        var result = new StringBuilder();

        while (at < text.Length)
        {
            var c = text[at++];
            if (c == '"') return result.ToString();
            if (c != '\\')
            {
                result.Append(c);
                continue;
            }

            if (at >= text.Length) return null;

            var next = text[at++];
            switch (next)
            {
                case '"': result.Append('"'); break;
                case '\\': result.Append('\\'); break;
                case '/': result.Append('/'); break;
                case 'b': result.Append('\b'); break;
                case 'f': result.Append('\f'); break;
                case 'n': result.Append('\n'); break;
                case 'r': result.Append('\r'); break;
                case 't': result.Append('\t'); break;
                case 'u':
                    if (at + 4 > text.Length) return null;
                    if (!TryHex(text, at, out var code)) return null;
                    result.Append((char)code);
                    at += 4;
                    break;
                default: return null;
            }
        }

        return null;
    }

    /// <summary>Skips an object or a list, with the texts inside it in mind.</summary>
    private static bool Skip(string text, ref int at, char open, char close)
    {
        if (at >= text.Length || text[at] != open) return false;

        var depth = 0;

        while (at < text.Length)
        {
            var c = text[at];

            if (c == '"')
            {
                if (ReadText(text, ref at) is null) return false;
                continue;
            }

            at++;

            if (c == open) depth++;
            else if (c == close)
            {
                depth--;
                if (depth == 0) return true;
            }
        }

        return false;
    }

    private static int SkipSpace(string text, int at)
    {
        while (at < text.Length && (text[at] == ' ' || text[at] == '\n' || text[at] == '\r' || text[at] == '\t'))
        {
            at++;
        }

        return at;
    }

    private static void Add(Dictionary<string, List<string>> into, string name, string value)
    {
        if (!into.TryGetValue(name, out var values))
        {
            values = new List<string>();
            into[name] = values;
        }

        values.Add(value);
    }

    private static bool TryHex(string text, int at, out int code)
    {
        code = 0;

        for (var i = at; i < at + 4; i++)
        {
            var c = text[i];
            var digit = c >= '0' && c <= '9' ? c - '0'
                : c >= 'a' && c <= 'f' ? c - 'a' + 10
                : c >= 'A' && c <= 'F' ? c - 'A' + 10
                : -1;

            if (digit < 0) return false;
            code = code * 16 + digit;
        }

        return true;
    }

    /// <summary>
    /// The text a base64url part of a token holds. The part uses "-" and "_" and
    /// no padding, so those come back before the decode.
    /// </summary>
    internal static string? DecodeBase64Url(string text)
    {
        if (string.IsNullOrEmpty(text)) return null;

        var normal = new StringBuilder(text.Length + 3);

        foreach (var c in text)
        {
            normal.Append(c == '-' ? '+' : c == '_' ? '/' : c);
        }

        while (normal.Length % 4 != 0) normal.Append('=');

        try
        {
            var bytes = Convert.FromBase64String(normal.ToString());
            return Encoding.UTF8.GetString(bytes);
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
