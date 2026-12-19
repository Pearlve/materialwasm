using MaterialWasm;

namespace MaterialSite;

internal static class InstallSection
{
    public static DomNode Create()
    {
        var section = new Section("install", "md-doc-page");
        var container = Container.Create();
        container.Add(Ui.SectionHead(
            "Get started",
            "Installation",
            "Add MaterialWasm to a new app or an existing one. Every app publishes to one WebAssembly module."));

        var card = new Card(CardVariant.Outlined);
        card.Root.Class("md-theme-card");

        Step(card,
            "Requirements",
            "Use .NET SDK 11 for the templates: Debug builds target net11.0 and Release builds target net10.0. Install the wasm tools once.",
            "dotnet workload install wasm-tools");

        Step(card,
            "Start a new app",
            "Install the templates, create an app, and run it. Debug runs as standard .NET WebAssembly (Mono) for C# debugging; Release publishes one NativeAOT-LLVM .wasm module.",
            "dotnet new install MaterialAOTWasm.Templates\ndotnet new mataot -n MyApp\ncd MyApp\ndotnet run");

        Step(card,
            "Debug and publish",
            "Debug (default) uses the .NET 11 Mono browser-wasm runtime with the normal browser debug proxy, so VS/VS Code can debug C# (including .razor). Release publishes the NativeAOT-LLVM single-wasm output.",
            "dotnet run                      # Debug: Mono, C# debugging\ndotnet publish -c Release -o out  # Release: one .wasm, no _framework");

        Step(card,
            "Choose a template",
            "mataotrazor makes a .razor page. matcontrols makes a .razor page whose controls come from one DLL. Install MaterialAOTWasm.Controls.Template before matcontrols.",
            "dotnet new mataotrazor -n MyApp\n\ndotnet new install MaterialAOTWasm.Controls.Template\ndotnet new matcontrols -n MyApp");

        Step(card,
            "Publish to a folder",
            "dotnet publish writes the static site to out/. Serve it with any static host that sends application/wasm.",
            "dotnet publish -c Release -o out");

        Step(card,
            "Add to an existing C# app",
            "Add the control package and the ahead-of-time compiler. Use runtime.linux-x64.Microsoft.DotNet.ILCompiler.LLVM on Linux.",
            "dotnet add package MaterialAOTWasm\ndotnet add package Microsoft.DotNet.ILCompiler.LLVM --version \"10.0.0-*\"\ndotnet add package runtime.win-x64.Microsoft.DotNet.ILCompiler.LLVM --version \"10.0.0-*\"");

        Step(card,
            "Add to an existing .razor app",
            "MaterialAOTWasm.Web gives you the controls as .razor source. MaterialAOTWasm.Controls gives you the same controls as one DLL. Add the compiler packages above too.",
            "# .razor controls as source\ndotnet add package MaterialAOTWasm.Web\n\n# .razor controls as one DLL\ndotnet add package MaterialAOTWasm.Controls");

        Step(card,
            "Add the page shell",
            "An existing app needs index.html and material.css in the publish folder. The package targets add the rest of the wasm build.",
            "<Content Include=\"index.html\" CopyToPublishDirectory=\"PreserveNewest\" />\n<Content Include=\"$(MaterialAOTWasmCss)\" Link=\"material.css\"\n         CopyToPublishDirectory=\"PreserveNewest\" />");

        Step(card,
            "Use a control in C#",
            "Build a control, add a handler, and put its root on the page.",
            "var button = new Button(\"Save\", ButtonVariant.Filled);\nbutton.OnClick(() => Aot.Log(\"Saved.\"));\npage.Add(button.Root);");

        Step(card,
            "Use a control in Razor",
            "Name the control in markup. The .razor templates already set up the page and the renderer.",
            "<Button Variant=\"filled\" OnClick=\"Save\">Save</Button>");

        var next = Dom.Div("md-row");
        next.Add(Dom.Link("md-button md-button--filled", "components", "Explore controls"));
        next.Add(Dom.Link("md-button md-button--outlined", "theming", "Theming"));
        next.Add(Dom.Link("md-button md-button--outlined", "size", "Global size"));
        card.Root.Add(next);

        container.Add(card.Root);
        section.Add(container);
        return section.Root;
    }

    private static void Step(Card card, string title, string text, string code)
    {
        var label = Dom.Div("md-theme-label");
        label.Add(Dom.Create("strong", string.Empty, title));
        label.Add(Dom.Span(string.Empty, text));
        card.Root.Add(label);
        card.Root.Add(Ui.Snippet(code));
    }
}
