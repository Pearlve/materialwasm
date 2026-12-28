using System;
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
            "Material 3 color roles are exposed as CSS custom properties. Switch the scheme, accent, density, shape, direction or seed here; every component updates instantly."));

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
        modeRow.Add(mode.Root);
        card.Root.Add(modeRow);

        var accentRow = Dom.Div("md-theme-row");
        var accentCopy = Dom.Div("md-theme-label");
        accentCopy.Add(Dom.Create("strong", string.Empty, "Accent"));
        accentCopy.Add(Dom.Span(string.Empty, "Primary, secondary and tertiary roles follow the seed."));
        accentRow.Add(accentCopy);

        var swatches = Dom.Div("md-swatches");
        var accentNames = new[] { "violet", "blue", "green", "orange", "rose", "teal", "indigo", "lime" };
        var accentTitles = new[] { "Violet", "Blue", "Green", "Orange", "Rose", "Teal", "Indigo", "Lime" };
        var accents = new[] { Accent.Violet, Accent.Blue, Accent.Green, Accent.Orange, Accent.Rose, Accent.Teal, Accent.Indigo, Accent.Lime };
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

        var densityRow = Dom.Div("md-theme-row");
        var densityCopy = Dom.Div("md-theme-label");
        densityCopy.Add(Dom.Create("strong", string.Empty, "Density"));
        densityCopy.Add(Dom.Span(string.Empty, "Compact, standard and comfortable spacing and control heights."));
        densityRow.Add(densityCopy);
        var density = new Segmented(
            new[] { "Compact", "Standard", "Comfortable" },
            (int)MaterialTheme.Density,
            index => MaterialTheme.SetDensity((ThemeDensity)index));
        densityRow.Add(density.Root);
        card.Root.Add(densityRow);

        var shapeRow = Dom.Div("md-theme-row");
        var shapeCopy = Dom.Div("md-theme-label");
        shapeCopy.Add(Dom.Create("strong", string.Empty, "Shape"));
        shapeCopy.Add(Dom.Span(string.Empty, "Small, default and large corner scales."));
        shapeRow.Add(shapeCopy);
        var shape = new Segmented(
            new[] { "Small", "Default", "Large" },
            (int)MaterialTheme.Shape,
            index => MaterialTheme.SetShape((ThemeShape)index));
        shapeRow.Add(shape.Root);
        card.Root.Add(shapeRow);

        var directionRow = Dom.Div("md-theme-row");
        var directionCopy = Dom.Div("md-theme-label");
        directionCopy.Add(Dom.Create("strong", string.Empty, "Direction"));
        directionCopy.Add(Dom.Span(string.Empty, "Left-to-right or right-to-left layout."));
        directionRow.Add(directionCopy);
        var direction = new Segmented(
            new[] { "LTR", "RTL" },
            MaterialTheme.Direction == TextDirection.Rtl ? 1 : 0,
            index => MaterialTheme.SetDirection(index == 1 ? TextDirection.Rtl : TextDirection.Ltr));
        directionRow.Add(direction.Root);
        card.Root.Add(directionRow);

        var seedRow = Dom.Div("md-row");
        seedRow.Style("align-items", "flex-end");
        var seedText = "#006c4c";
        var seedField = new TextField("Seed color", supporting: "Enter #rgb or #rrggbb, then press Apply seed.");
        seedField.SetValue(seedText);
        seedField.OnInput(text => seedText = text);
        seedRow.Add(seedField.Root);
        var seedStatus = Dom.Paragraph("md-text", "No custom seed. The accent above sets the color.");
        seedStatus.SetAttr("data-seed-status", "true");
        seedRow.Add(new Button("Apply seed", ButtonVariant.Filled, () =>
        {
            seedStatus.SetText(MaterialTheme.ApplySeed(seedText)
                ? "Seed applied: " + MaterialTheme.SeedColor
                : "Use #rgb or #rrggbb, such as #006c4c.");
        }).Root);
        seedRow.Add(new Button("Clear seed", ButtonVariant.Outlined, () =>
        {
            MaterialTheme.ClearSeed();
            seedStatus.SetText("No custom seed. The accent above sets the color.");
        }).Root);
        card.Root.Add(seedRow);
        card.Root.Add(seedStatus);

        var localeRow = Dom.Div("md-theme-row");
        var localeCopy = Dom.Div("md-theme-label");
        localeCopy.Add(Dom.Create("strong", string.Empty, "Language"));
        localeCopy.Add(Dom.Span(string.Empty, "Number and short-date formats for seven locales."));
        localeRow.Add(localeCopy);
        var locale = new Segmented(
            MaterialLocale.Names,
            Array.IndexOf(MaterialLocale.Names, MaterialLocale.Current),
            index => MaterialLocale.Use(MaterialLocale.Names[index]));
        localeRow.Add(locale.Root);
        card.Root.Add(localeRow);
        var localeSample = Dom.Paragraph("md-text", LocaleText());
        localeSample.SetAttr("data-locale-sample", "true");
        card.Root.Add(localeSample);

        var tokenLabel = Dom.Div("md-theme-label");
        tokenLabel.Add(Dom.Create("strong", string.Empty, "Core tokens"));
        tokenLabel.Add(Dom.Span(string.Empty, "Override any --md-* property to extend the theme, or copy the tokens below."));
        card.Root.Add(tokenLabel);

        var tokens = Dom.Div("md-token-grid");
        tokens.Add(Token("primary", "var(--md-primary)"));
        tokens.Add(Token("primary-container", "var(--md-primary-container)"));
        tokens.Add(Token("surface", "var(--md-surface)"));
        tokens.Add(Token("surface-container", "var(--md-surface-container)"));
        card.Root.Add(tokens);

        var tokenCode = Dom.Create("code");
        tokenCode.SetText(MaterialTheme.CssTokens());
        var tokenPre = Dom.Create("pre", "md-code");
        tokenPre.SetAttr("data-theme-tokens", "true");
        tokenPre.Add(tokenCode);
        var copyStatus = Dom.Span("md-text");
        var copyRow = Dom.Div("md-row");
        copyRow.Add(new Button("Copy theme tokens", ButtonVariant.Outlined, () =>
        {
            if (Dom.CopyText(MaterialTheme.CssTokens())) copyStatus.SetText("Theme tokens copied.");
        }).Root);
        copyRow.Add(copyStatus);
        card.Root.Add(copyRow);
        card.Root.Add(tokenPre);

        card.Root.Add(ProviderExample(
            "A dark part inside a light page",
            "The provider sets the tokens on its own box, so this part is dark and the rest of the page keeps its scheme.",
            ThemeMode.Dark,
            Accent.Blue));
        card.Root.Add(ProviderExample(
            "A light part with a rose accent",
            "The provider sets a light scheme and its own accent on this box, even when the page around it is dark.",
            ThemeMode.Light,
            Accent.Rose));

        MaterialTheme.Changed += () =>
        {
            mode.Select(MaterialTheme.Mode == ThemeMode.Dark ? 1 : 0);
            density.Select((int)MaterialTheme.Density);
            shape.Select((int)MaterialTheme.Shape);
            direction.Select(MaterialTheme.Direction == TextDirection.Rtl ? 1 : 0);
            locale.Select(Array.IndexOf(MaterialLocale.Names, MaterialLocale.Current));
            localeSample.SetText(LocaleText());
            tokenCode.SetText(MaterialTheme.CssTokens());
            seedStatus.SetText(MaterialTheme.HasSeed
                ? "Seed applied: " + MaterialTheme.SeedColor
                : "No custom seed. The accent above sets the color.");
            Chrome.Toggle?.Sync();
        };

        card.Root.Add(new Alert(
            "No reload, no JavaScript theme engine",
            "MaterialTheme writes data-theme, data-accent, data-density, data-shape and dir on the document element; CSS color-mix derives the rest.",
            AlertSeverity.Info).Root);

        container.Add(card.Root);
        section.Add(container);
        return section.Root;
    }

    private static DomNode ProviderExample(string title, string body, ThemeMode mode, Accent accent)
    {
        var provider = new ThemeProvider(mode, accent);
        provider.Root.Style("margin-top", "22px");
        provider.Add(Dom.Paragraph("md-eyebrow", "ThemeProvider"));
        provider.Add(Dom.Create("h3", string.Empty, title));
        provider.Add(Dom.Paragraph("md-text", body));
        var row = Dom.Div("md-row");
        row.Add(new Button("Filled").Root);
        row.Add(new Button("Outlined", ButtonVariant.Outlined).Root);
        row.Add(new Button("Text", ButtonVariant.Text).Root);
        provider.Add(row);
        return provider.Root;
    }

    private static string LocaleText()
    {
        return MaterialLocale.Number(1234.5) + " · " +
            MaterialLocale.Date(new DateTime(2026, 12, 20)) + " · " +
            MaterialLocale.Current + " (" + (MaterialLocale.Direction == TextDirection.Rtl ? "RTL" : "LTR") + ")";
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
