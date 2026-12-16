using MaterialWasm;

namespace MaterialSite;

internal static class SizeSection
{
    public static DomNode Create()
    {
        var section = new Section("size", "md-doc-page");
        var container = Container.Create();
        container.Add(Ui.SectionHead(
            "10 · Global size",
            "Global size",
            "Set one size for every control. Use the Small, Normal and Large switcher in the app bar, or call MaterialSize in code."));

        var card = new Card(CardVariant.Outlined);
        card.Root.Class("md-theme-card");

        var tryRow = Dom.Div("md-theme-row");
        var tryCopy = Dom.Div("md-theme-label");
        tryCopy.Add(Dom.Create("strong", string.Empty, "Try it"));
        tryCopy.Add(Dom.Span(string.Empty, "Pick a size in the app bar. The site saves it in browser storage, so it survives page changes and reloads."));
        tryRow.Add(tryCopy);
        tryRow.Add(Ui.Pill("Small · Normal · Large", "md-pill--primary"));
        card.Root.Add(tryRow);

        var setCopy = Dom.Div("md-theme-label");
        setCopy.Add(Dom.Create("strong", string.Empty, "Set the global size"));
        setCopy.Add(Dom.Span(string.Empty, "Use the enum or a size name. Reset goes back to normal."));
        card.Root.Add(setCopy);
        card.Root.Add(Ui.Snippet(
@"MaterialSize.SetGlobal(ControlSize.Small);
MaterialSize.SetGlobal(""large"");
MaterialSize.Reset();"));

        var overrideCopy = Dom.Div("md-theme-label");
        overrideCopy.Add(Dom.Create("strong", string.Empty, "Keep one control at its own size"));
        overrideCopy.Add(Dom.Span(string.Empty, "A control with its own size ignores the global size."));
        card.Root.Add(overrideCopy);
        card.Root.Add(Ui.Snippet(
@"MaterialSize.SetGlobal(ControlSize.Small);
page.Add(new Button(""Save"").Root);                             // small, from the global size
page.Add(new TextField(""Email"").Size(ControlSize.Large).Root); // fixed large"));

        var razorCopy = Dom.Div("md-theme-label");
        razorCopy.Add(Dom.Create("strong", string.Empty, "Razor controls"));
        razorCopy.Add(Dom.Span(string.Empty, "An empty Size uses the global size. A size name keeps that size."));
        card.Root.Add(razorCopy);
        card.Root.Add(Ui.Snippet(
"<Button Label=\"Save\" />\n<Button Label=\"Save\" Size=\"small\" />"));

        var saveCopy = Dom.Div("md-theme-label");
        saveCopy.Add(Dom.Create("strong", string.Empty, "Keep the choice across pages and reloads"));
        saveCopy.Add(Dom.Span(string.Empty, "Restore the size before the page builds its controls, then save it when the size changes."));
        card.Root.Add(saveCopy);
        card.Root.Add(Ui.Snippet(
@"// Restore before the page builds its controls.
MaterialSize.SetGlobal(Dom.GetStorage(""material-size""));

// Save when the user picks a size.
Dom.SetStorage(""material-size"", MaterialSize.Name(MaterialSize.Global));"));

        var reactCopy = Dom.Div("md-theme-label");
        reactCopy.Add(Dom.Create("strong", string.Empty, "Read and react to the size"));
        reactCopy.Add(Dom.Span(string.Empty, "MaterialSize.Global holds the current value. MaterialSize.Changed runs after each change."));
        card.Root.Add(reactCopy);
        card.Root.Add(Ui.Snippet(
@"var current = MaterialSize.Name(MaterialSize.Global);
MaterialSize.Changed += size => Aot.Log(""Size: "" + MaterialSize.Name(size));"));

        container.Add(card.Root);
        section.Add(container);
        return section.Root;
    }
}
