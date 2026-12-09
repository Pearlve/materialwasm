using System;

namespace MaterialWasm;

public enum CardVariant
{
    Elevated,
    Filled,
    Outlined,
}

/// <summary>A Material card. Content is added in call order.</summary>
public sealed class Card
{
    private DomNode? _content;

    public DomNode Root { get; }

    public DomNode Content
    {
        get
        {
            if (_content is null)
            {
                _content = Dom.Div("md-card__content");
                Root.Add(_content);
            }
            return _content;
        }
    }

    public Card(CardVariant variant = CardVariant.Elevated, string tag = "article")
    {
        Root = Dom.Create(tag, "md-card md-card--" + VariantClass(variant));
    }

    public Card Media(DomNode media)
    {
        var wrap = Dom.Div("md-card__media");
        wrap.Add(media);
        Root.Add(wrap);
        return this;
    }

    public Card Image(string src, string alt)
    {
        var image = Dom.Create("img", "md-card__image");
        image.SetAttr("src", src).SetAttr("alt", alt).SetAttr("loading", "lazy");
        return Media(image);
    }

    public Card Title(string text)
    {
        Content.Add(Dom.Create("h3", "md-card__title", text));
        return this;
    }

    public Card Subtitle(string text)
    {
        Content.Add(Dom.Span("md-card__subtitle", text));
        return this;
    }

    public Card Body(string text)
    {
        Content.Add(Dom.Paragraph("md-card__body", text));
        return this;
    }

    public Card Body(DomNode node)
    {
        Content.Add(node);
        return this;
    }

    public Card Actions(params DomNode[] actions)
    {
        var bar = Dom.Div("md-card__actions");
        foreach (var action in actions) bar.Add(action);
        Root.Add(bar);
        return this;
    }

    public Card Id(string id)
    {
        Root.Id(id);
        return this;
    }

    private static string VariantClass(CardVariant variant) => variant switch
    {
        CardVariant.Filled => "filled",
        CardVariant.Outlined => "outlined",
        _ => "elevated",
    };
}

/// <summary>A single list row with optional leading icon and trailing node.</summary>
public sealed class ListItem
{
    public DomNode Root { get; }

    public ListItem(string headline, string? supporting = null, string? leadingIcon = null, DomNode? trailing = null, Action? onClick = null)
    {
        Root = Dom.Create(onClick is not null ? "button" : "div", "md-list-item");
        if (onClick is not null)
        {
            Root.SetAttr("type", "button");
            Root.On("click", onClick);
        }

        if (leadingIcon is not null) Root.Add(Icons.Create(leadingIcon, "md-icon md-list-item__leading"));

        var text = Dom.Div("md-list-item__text");
        text.Add(Dom.Span("md-list-item__headline", headline));
        if (supporting is not null) text.Add(Dom.Span("md-list-item__support", supporting));
        Root.Add(text);

        if (trailing is not null) Root.Add(trailing);
    }
}

/// <summary>A vertical Material list.</summary>
public sealed class MaterialList
{
    public DomNode Root { get; }

    public MaterialList()
    {
        Root = Dom.Div("md-list");
    }

    public MaterialList Add(ListItem item)
    {
        Root.Add(item.Root);
        return this;
    }

    public MaterialList Add(DomNode node)
    {
        Root.Add(node);
        return this;
    }
}

/// <summary>A table with a header row and string or node cells.</summary>
public sealed class Table
{
    public DomNode Root { get; }

    public DomNode Element { get; }

    public DomNode Body { get; }

    public Table(params string[] headers)
    {
        Root = Dom.Div("md-table-wrap");
        Element = Dom.Create("table", "md-table");

        var head = Dom.Create("thead");
        var row = Dom.Create("tr");
        foreach (var header in headers)
        {
            var cell = Dom.Create("th");
            cell.SetAttr("scope", "col").SetText(header);
            row.Add(cell);
        }
        head.Add(row);

        Body = Dom.Create("tbody");
        Element.Add(head, Body);
        Root.Add(Element);
    }

    public DomNode AddRow(params string[] cells)
    {
        var row = Dom.Create("tr");
        foreach (var value in cells)
        {
            var cell = Dom.Create("td");
            cell.SetText(value);
            row.Add(cell);
        }
        Body.Add(row);
        return row;
    }

    public DomNode AddRow(params DomNode[] cells)
    {
        var row = Dom.Create("tr");
        foreach (var value in cells)
        {
            var cell = Dom.Create("td");
            cell.Add(value);
            row.Add(cell);
        }
        Body.Add(row);
        return row;
    }

    public Table Id(string id)
    {
        Root.Id(id);
        return this;
    }
}

/// <summary>An expandable card for grouping secondary content.</summary>
public sealed class ExpansionCard
{
    public DomNode Root { get; }

    public ExpansionCard(string title, DomNode content, bool open = false)
    {
        Root = Dom.Create("details", "md-card md-card--outlined md-expansion");
        if (open) Root.SetAttr("open", "");
        var summary = Dom.Create("summary", "md-expansion__summary");
        summary.Add(Dom.Span("md-expansion__title", title));
        summary.Add(Icons.Create("expand_more", "md-icon md-expansion__icon"));
        var body = Dom.Div("md-expansion__body");
        body.Add(content);
        Root.Add(summary, body);
    }
}
