using MaterialWasm;

namespace MaterialSite;

internal static class Ui
{
    private static Snackbar? _notifier;

    public static void UseNotifier(Snackbar notifier) => _notifier = notifier;

    public static void Notify(string message)
    {
        if (_notifier is null) return;
        _notifier.SetMessage(message);
        _notifier.Show();
    }

    public static DomNode SectionHead(string eyebrow, string title, string lead)
    {
        var head = Dom.Div("md-section-head");
        var label = Dom.Span("md-eyebrow");
        label.Add(Icons.Create("auto_awesome"));
        label.Add(Dom.Span(string.Empty, eyebrow));
        head.Add(label);
        head.Add(Dom.Create("h2", "md-headline", title));
        head.Add(Dom.Paragraph("md-lead", lead));
        return head;
    }

    public static Card Specimen(string icon, string title, string description, bool wide = false)
    {
        var card = new Card(CardVariant.Outlined);
        card.Root.Class("md-specimen");
        if (wide) card.Root.Class("md-span-2");

        var head = Dom.Div("md-specimen__head");
        var row = Dom.Div("md-specimen__title");
        row.Add(Icons.Create(icon));
        row.Add(Dom.Span(string.Empty, title));
        head.Add(row);
        head.Add(Dom.Paragraph("md-specimen__desc", description));
        card.Root.Add(head);
        return card;
    }

    public static DomNode Demo(Card card, bool stack = false)
    {
        var demo = Dom.Div(stack
            ? "md-specimen__demo md-specimen__demo--stack"
            : "md-specimen__demo");
        card.Root.Add(demo);
        return demo;
    }

    public static DomNode CodeBlock(string html)
    {
        return Dom.Create("pre", "md-code").SetHtml("<code>" + html + "</code>");
    }

    /// <summary>Plain C# in a code block, with the markup characters escaped.</summary>
    public static DomNode Snippet(string code)
    {
        var text = code
            .Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;");
        return CodeBlock(text);
    }

    public static DomNode Pill(string text, string variant = "")
    {
        return Dom.Span(("md-pill " + variant).Trim(), text);
    }
}
