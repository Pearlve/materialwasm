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
            "Use .NET SDK 11. Debug builds target net11.0 with the Mono browser-wasm runtime; Release builds target net10.0 with NativeAOT-LLVM. Install the wasm tools once.",
            "dotnet workload install wasm-tools");

        Step(card,
            "Start a new app",
            "Install the 0.5.0 templates, create an app, and run it. Debug starts WasmAppHost on the address in Properties/launchSettings.json: http://localhost:5201/ for mataot, 5202 for mataotrazor, 5203 for matcontrols, 5204 for mataotstarter, and 5205 for mataotpwa.",
            "dotnet new install MaterialAOTWasm.Templates::0.5.0\ndotnet new mataot -n MyApp\ncd MyApp\ndotnet run -c Debug          # Mono, http://localhost:5201/");

        Step(card,
            "Debug and release",
            "Debug uses the .NET 11 Mono runtime with the browser debug proxy, so VS or VS Code can debug C# and .razor through #line mapping. The templates include .vscode launch and task files and Properties/launchSettings.json; the task runs dotnet run -c Debug --launch-profile http. Release publishes one NativeAOT-LLVM .wasm module with no _framework folder; serve out/ with any static host that sends application/wasm. For Release DWARF debugging, publish with MaterialAOTWasmDebug=true to debug-out.",
            "dotnet run -c Debug --launch-profile http   # Mono, debug proxy\ndotnet publish -c Release -o out            # Release: one .wasm, no _framework");

        Step(card,
            "Choose a template",
            "mataotrazor makes a .razor page with the controls as source. matcontrols makes a .razor page whose controls come from one DLL; install its template package first. mataotstarter adds routing, an API helper and sign-in wiring, and mataotpwa adds a manifest, a service worker and an install button.",
            "dotnet new mataotrazor -n MyRazorApp\n\ndotnet new install MaterialAOTWasm.Controls.Template::0.5.0\ndotnet new matcontrols -n MyControlsApp");

        Step(card,
            "Compiler feed for existing apps",
            "The compiler package is a release candidate from the dotnet-experimental feed. The templates include this nuget.config; add the same feed to an existing app before you add the compiler packages.",
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<configuration>\n  <packageSources>\n    <clear />\n    <add key=\"dotnet-experimental\"\n         value=\"https://pkgs.dev.azure.com/dnceng/public/_packaging/dotnet-experimental/nuget/v3/index.json\" />\n    <add key=\"nuget\" value=\"https://api.nuget.org/v3/index.json\" />\n  </packageSources>\n</configuration>");

        Step(card,
            "Add to an existing C# app",
            "Add the 0.5.0 control package and the ahead-of-time compiler. Use runtime.linux-x64.Microsoft.DotNet.ILCompiler.LLVM on Linux. Set the project as in a template: RuntimeIdentifier browser-wasm, OutputType Exe, SelfContained true, PublishTrimmed true, TargetFramework net10.0 for Release or net11.0 for Debug. Debug imports Microsoft.NET.Sdk.WebAssembly; Release imports Microsoft.NET.Sdk.",
            "dotnet add package MaterialAOTWasm --version 0.5.0\ndotnet add package Microsoft.DotNet.ILCompiler.LLVM --version \"10.0.0-*\"\ndotnet add package runtime.win-x64.Microsoft.DotNet.ILCompiler.LLVM --version \"10.0.0-*\"");

        Step(card,
            "Add to an existing .razor app",
            "MaterialAOTWasm.Web gives you the controls as .razor source at 0.5.0. MaterialAOTWasm.Controls gives you the same controls as one DLL at 0.5.0. Add the compiler packages and project settings above too.",
            "# .razor controls as source\ndotnet add package MaterialAOTWasm.Web --version 0.5.0\n\n# .razor controls as one DLL\ndotnet add package MaterialAOTWasm.Controls --version 0.5.0");

        Step(card,
            "Add the page shell",
            "An existing app needs the page shell: index.html, settings.js, appsettings*.json and material.css, copied to the publish folder. The package targets stage these Content files for the Debug run and add the rest of the wasm build.",
            "<Content Include=\"index.html;settings.js;appsettings*.json\"\n         CopyToPublishDirectory=\"PreserveNewest\" />\n<Content Include=\"$(MaterialAOTWasmCss)\" Link=\"material.css\"\n         CopyToOutputDirectory=\"PreserveNewest\"\n         CopyToPublishDirectory=\"PreserveNewest\" />");

        Step(card,
            "Use a control in C#",
            "Build a control, add a handler, and put its root on the page.",
            "var button = new Button(\"Save\", ButtonVariant.Filled);\nbutton.OnClick(() => Aot.Log(\"Saved.\"));\npage.Add(button.Root);");

        Step(card,
            "Use a control in Razor",
            "Name the control in markup. The .razor templates already set up the page and the renderer.",
            "<Button Variant=\"ButtonVariant.Filled\" OnClick=\"Save\">Save</Button>");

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
