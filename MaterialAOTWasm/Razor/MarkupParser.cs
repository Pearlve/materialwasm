using System.Collections.Generic;
using System.Text;
using Microsoft.AspNetCore.Components.Rendering;

namespace MaterialWasm;

/// <summary>
/// Reads the markup the Razor compiler folds into one string, for example
/// "&lt;p&gt;Positive&lt;/p&gt;", into tree nodes. A small reader on purpose: tags,
/// attributes, text, comments, and a closing tag. An entity such as &amp;amp; is
/// read as the character it names, as the browser would show it.
/// </summary>
public static class MarkupParser
{
    /// <summary>
    /// The tags that never hold children. The Razor compiler writes <c>br</c>
    /// without a slash, so without this list the text after it becomes its
    /// child and the rest of the block is lost.
    /// </summary>
    private static readonly HashSet<string> VoidTags = new(System.StringComparer.OrdinalIgnoreCase)
    {
        "area", "base", "br", "col", "embed", "hr", "img", "input", "link",
        "meta", "param", "source", "track", "wbr",
    };

    public static List<RenderNode> Parse(string markup)
    {
        var root = new List<RenderNode>();
        var stack = new Stack<List<RenderNode>>();
        var current = root;
        var index = 0;

        while (index < markup.Length)
        {
            var open = markup.IndexOf('<', index);

            if (open < 0)
            {
                AddText(current, markup.Substring(index));
                break;
            }

            if (open > index) AddText(current, markup.Substring(index, open - index));

            // A comment holds no content the page shows, so it is skipped whole.
            if (Starts(markup, open, "<!--"))
            {
                var end = markup.IndexOf("-->", open + 4, System.StringComparison.Ordinal);
                index = end < 0 ? markup.Length : end + 3;
                continue;
            }

            var close = TagEnd(markup, open);
            if (close < 0)
            {
                AddText(current, markup.Substring(open));
                break;
            }

            var body = markup.Substring(open + 1, close - open - 1).Trim();
            index = close + 1;

            if (body.StartsWith("/", System.StringComparison.Ordinal))
            {
                if (stack.Count > 0) current = stack.Pop();
                continue;
            }

            var selfClosing = body.EndsWith("/", System.StringComparison.Ordinal);
            if (selfClosing) body = body.Substring(0, body.Length - 1).Trim();

            var element = Element(body);
            current.Add(element);
            if (selfClosing || VoidTags.Contains(element.Tag)) continue;

            stack.Push(current);
            current = element.Children;
        }

        return root;
    }

    private static bool Starts(string markup, int index, string text) =>
        index + text.Length <= markup.Length
        && string.CompareOrdinal(markup, index, text, 0, text.Length) == 0;

    /// <summary>
    /// The index of the '&gt;' that ends the tag. A '&gt;' inside a quoted value
    /// belongs to the value, as in title="a &gt; b".
    /// </summary>
    private static int TagEnd(string markup, int open)
    {
        var quote = '\0';

        for (var i = open + 1; i < markup.Length; i++)
        {
            var c = markup[i];

            if (quote != '\0')
            {
                if (c == quote) quote = '\0';
                continue;
            }

            if (c == '"' || c == '\'')
            {
                quote = c;
                continue;
            }

            if (c == '>') return i;
        }

        return -1;
    }

    private static ElementNode Element(string body)
    {
        var space = body.IndexOfAny(new[] { ' ', '\t', '\n', '\r' });
        var name = space < 0 ? body : body.Substring(0, space);
        var element = new ElementNode(name);

        if (space < 0) return element;

        foreach (var part in Attributes(body.Substring(space + 1)))
        {
            var equals = part.IndexOf('=');
            if (equals < 0)
            {
                element.Attributes.Add(new AttributeEntry(part, true));
                continue;
            }

            var attributeName = part.Substring(0, equals).Trim();
            var value = Decode(part.Substring(equals + 1).Trim().Trim('"', '\''));
            element.Attributes.Add(new AttributeEntry(attributeName, value));
        }

        return element;
    }

    /// <summary>Splits "class=\"a\" id='b'" on the spaces that sit outside quotes.</summary>
    private static List<string> Attributes(string text)
    {
        var parts = new List<string>();
        var start = 0;
        var quote = '\0';

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quote != '\0')
            {
                if (c == quote) quote = '\0';
                continue;
            }

            if (c == '"' || c == '\'')
            {
                quote = c;
                continue;
            }

            if (c == ' ' || c == '\t' || c == '\n' || c == '\r')
            {
                if (i > start) parts.Add(text.Substring(start, i - start));
                start = i + 1;
            }
        }

        if (start < text.Length) parts.Add(text.Substring(start));
        return parts;
    }

    private static void AddText(List<RenderNode> parent, string text)
    {
        if (text.Length == 0) return;
        parent.Add(new TextNode(Decode(text)));
    }

    /// <summary>
    /// The named entities a page uses, and the numbered ones, as the characters
    /// they name. The browser shows "&amp;amp;" as "&amp;", so the tree holds "&amp;".
    /// </summary>
    private static string Decode(string text)
    {
        if (text.IndexOf('&') < 0) return text;

        // Read by hand, not with a Regex: the pattern engine adds a lot of code
        // to an ahead-of-time module, and this reader runs in the browser.
        var builder = new StringBuilder(text.Length);
        var index = 0;

        while (index < text.Length)
        {
            var amp = text.IndexOf('&', index);
            if (amp < 0)
            {
                builder.Append(text, index, text.Length - index);
                break;
            }

            builder.Append(text, index, amp - index);

            var end = text.IndexOf(';', amp + 1);
            if (end < 0)
            {
                builder.Append(text, amp, text.Length - amp);
                break;
            }

            var name = text.Substring(amp + 1, end - amp - 1);
            var decoded = Entity(name);

            if (decoded is null)
            {
                builder.Append('&');
                index = amp + 1;
                continue;
            }

            builder.Append(decoded);
            index = end + 1;
        }

        return builder.ToString();
    }

    /// <summary>The character an entity names, or null when it names none.</summary>
    private static string? Entity(string name)
    {
        switch (name)
        {
            case "amp": return "&";
            case "lt": return "<";
            case "gt": return ">";
            case "quot": return "\"";
            case "apos": return "'";
            case "nbsp": return "\u00a0";
        }

        if (name.Length < 2 || name[0] != '#') return null;

        var hex = name[1] == 'x' || name[1] == 'X';
        var digits = name.Substring(hex ? 2 : 1);
        if (digits.Length == 0) return null;

        var number = 0;
        foreach (var c in digits)
        {
            var value = hex ? HexValue(c) : c >= '0' && c <= '9' ? c - '0' : -1;
            if (value < 0) return null;

            number = number * (hex ? 16 : 10) + value;
            if (number > 0x10FFFF) return null;
        }

        return number > 0 ? char.ConvertFromUtf32(number) : null;
    }

    private static int HexValue(char c) =>
        c >= '0' && c <= '9' ? c - '0'
        : c >= 'a' && c <= 'f' ? c - 'a' + 10
        : c >= 'A' && c <= 'F' ? c - 'A' + 10
        : -1;
}
