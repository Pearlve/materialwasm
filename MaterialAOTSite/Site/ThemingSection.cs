using MaterialWasm;

namespace MaterialSite;

internal static class ThemingSection
{
    public static DomNode Create()
    {
        var section = new Section("theming", "md-doc-page");
        var container = Container.Create();
        container.Add(Ui.SectionHead(
            "Theming",
            "Change the whole system at once.",
            "Material 3 color roles are exposed as CSS custom properties. Switch the scheme or accent here; every component updates instantly."));

        var card = new Card(CardVariant.Outlined);
        card.Root.Class("md-theme-card");

        var modeRow = Dom.Div("md-theme-row");
        var modeCopy = Dom.Div("md-theme-label");
        modeCopy.Add(Dom.Create("strong", string.Empty, "Appearance"));
        modeCopy.Add(Dom.Span(string.Empty, "Light and dark use the same component tree."));
        modeRow.Add(modeCopy);
        var mode = new Segmented(
            new[] { "Light", "Dark" },
            MaterialTheme.Mode == ThemeMode.Dark ? 1 : 0,
            index =>
            {
                MaterialTheme.SetMode(index == 1 ? ThemeMode.Dark : ThemeMode.Light);
                Chrome.Toggle?.Sync();
            });
        MaterialTheme.Changed += () => mode.Select(MaterialTheme.Mode == ThemeMode.Dark ? 1 : 0);
        modeRow.Add(mode.Root);
        card.Root.Add(modeRow);

        var accentRow = Dom.Div("md-theme-row");
        var accentCopy = Dom.Div("md-theme-label");
        accentCopy.Add(Dom.Create("strong", string.Empty, "Accent"));
        accentCopy.Add(Dom.Span(string.Empty, "Primary, secondary and tertiary roles follow the seed."));
        accentRow.Add(accentCopy);

        var swatches = Dom.Div("md-swatches");
        var accentNames = new[] { "violet", "blue", "green", "orange", "rose" };
        var accentTitles = new[] { "Violet", "Blue", "Green", "Orange", "Rose" };
        var accents = new[] { Accent.Violet, Accent.Blue, Accent.Green, Accent.Orange, Accent.Rose };
        var swatchNodes = new DomNode[accents.Length];

        var preview = Dom.Div("md-accent-preview");
        var previewCopy = Dom.Div("md-accent-preview__copy");
        var previewTitle = Dom.Span("md-accent-preview__title", accentTitles[(int)MaterialTheme.CurrentAccent]);
        previewCopy.Add(previewTitle);
        previewCopy.Add(Dom.Span("md-accent-preview__body", "Primary, container and on-colors are derived from this accent."));
        preview.Add(previewCopy);
        preview.Add(new Button("Example", ButtonVariant.Filled).Root);

        for (var i = 0; i < accents.Length; i++)
        {
            var index = i;
            var swatch = Dom.Create(
                "button",
                "md-swatch" + (MaterialTheme.CurrentAccent == accents[i] ? " md-swatch--selected" : string.Empty));
            swatch.SetAttr("type", "button")
                .SetAttr("aria-label", "Use the " + accentNames[i] + " accent")
                .SetAttr("data-name", accentNames[i]);
            swatch.On("click", () =>
            {
                MaterialTheme.SetAccent(accents[index]);
                previewTitle.SetText(accentTitles[index]);
                for (var j = 0; j < swatchNodes.Length; j++)
                {
                    swatchNodes[j].ToggleClass("md-swatch--selected", j == index);
                }
                Chrome.Toggle?.Sync();
            });
            swatchNodes[i] = swatch;
            swatches.Add(swatch);
        }

        accentRow.Add(swatches);
        card.Root.Add(accentRow);
        card.Root.Add(preview);

        var tokenLabel = Dom.Div("md-theme-label");
        tokenLabel.Add(Dom.Create("strong", string.Empty, "Core tokens"));
        tokenLabel.Add(Dom.Span(string.Empty, "Override any --md-* property to extend the theme."));
        card.Root.Add(tokenLabel);

        var tokens = Dom.Div("md-token-grid");
        tokens.Add(Token("primary", "var(--md-primary)"));
        tokens.Add(Token("primary-container", "var(--md-primary-container)"));
        tokens.Add(Token("surface", "var(--md-surface)"));
        tokens.Add(Token("surface-container", "var(--md-surface-container)"));
        card.Root.Add(tokens);

        card.Root.Add(new Alert(
            "No reload, no JavaScript theme engine",
            "MaterialTheme writes data-theme and data-accent on the document element; CSS color-mix derives the rest.",
            AlertSeverity.Info).Root);

        container.Add(card.Root);
        section.Add(container);
        return section.Root;
    }

    private static DomNode Token(string name, string value)
    {
        var token = Dom.Div("md-token");
        token.Add(Dom.Div("md-token__chip").Style("--token", value));
        token.Add(Dom.Span("md-token__name", name));
        token.Add(Dom.Span("md-token__value", value));
        return token;
    }
}
