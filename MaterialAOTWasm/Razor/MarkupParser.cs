using System.Collections.Generic;
using Microsoft.AspNetCore.Components.Rendering;

namespace MaterialWasm;

/// <summary>
/// Reads the markup the Razor compiler folds into one string, for example
/// "&lt;p&gt;Positive&lt;/p&gt;", into tree nodes. A small reader on purpose: tags,
/// attributes, text, and a closing tag. An entity such as &amp;amp; stays as it
/// is, because the spike has none.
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

            var close = markup.IndexOf('>', open);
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
            var value = part.Substring(equals + 1).Trim().Trim('"', '\'');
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
        parent.Add(new TextNode(text));
    }
}
