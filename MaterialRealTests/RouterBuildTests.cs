using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Xunit;

namespace MaterialRealTests;

/// <summary>
/// Build errors of the route and layout tables. A bad page stops the build with
/// a clear message, and the next build after a fix writes the tables again.
/// </summary>
public sealed class RouterBuildTests
{
    private const int BuildTimeoutSeconds = 120;

    private const string OrdersPage = """
        @page "/orders/{id}"

        <p>Order @Id</p>

        @code {
            [Parameter] public string Id { get; set; } = string.Empty;
        }
        """;

    [Fact]
    public void ABadRouteParameterStopsTheBuildAndTheNextBuildPasses()
    {
        using var app = new ScratchApp();
        var page = Path.Combine(app.Root, "Orders.razor");

        File.WriteAllText(page, """
            @page "/orders/{id}"

            <p>Order</p>
            """);

        var bad = app.Build();
        Assert.False(bad.Code == 0, "The build accepted a bad route parameter:\n" + bad.Output);
        Assert.Contains("MaterialRazorTables: route template \"/orders/{id}\" on ScratchApp.Orders needs a [Parameter] string property for \"id\": the page has no property with that name.", bad.Output);

        File.WriteAllText(page, OrdersPage);
        AssertNextBuildWritesOrdersRoute(app);
    }

    [Fact]
    public void ANonStringRouteParameterStopsTheBuildAndTheNextBuildPasses()
    {
        using var app = new ScratchApp();
        var page = Path.Combine(app.Root, "Orders.razor");

        File.WriteAllText(page, """
            @page "/orders/{id}"

            <p>Order @Id</p>

            @code {
                [Parameter] public int Id { get; set; }
            }
            """);

        var bad = app.Build();
        Assert.False(bad.Code == 0, "The build accepted a route parameter that is not a string:\n" + bad.Output);
        Assert.Contains("MaterialRazorTables: route template \"/orders/{id}\" on ScratchApp.Orders needs a [Parameter] string property for \"id\": the property must be a string, not Int32.", bad.Output);

        File.WriteAllText(page, OrdersPage);
        AssertNextBuildWritesOrdersRoute(app);
    }

    [Fact]
    public void AMissingParameterAttributeStopsTheBuildAndTheNextBuildPasses()
    {
        using var app = new ScratchApp();
        var page = Path.Combine(app.Root, "Orders.razor");

        File.WriteAllText(page, """
            @page "/orders/{id}"

            <p>Order @Id</p>

            @code {
                public string Id { get; set; } = string.Empty;
            }
            """);

        var bad = app.Build();
        Assert.False(bad.Code == 0, "The build accepted a route parameter without [Parameter]:\n" + bad.Output);
        Assert.Contains("MaterialRazorTables: route template \"/orders/{id}\" on ScratchApp.Orders needs a [Parameter] string property for \"id\": the property needs the [Parameter] attribute.", bad.Output);

        File.WriteAllText(page, OrdersPage);
        AssertNextBuildWritesOrdersRoute(app);
    }

    [Fact]
    public void ANonPublicRouteParameterSetterStopsTheBuildAndTheNextBuildPasses()
    {
        using var app = new ScratchApp();
        var page = Path.Combine(app.Root, "Orders.razor");

        File.WriteAllText(page, """
            @page "/orders/{id}"

            <p>Order @Id</p>

            @code {
                [Parameter] public string Id { get; private set; } = string.Empty;
            }
            """);

        var bad = app.Build();
        Assert.False(bad.Code == 0, "The build accepted a route parameter with a private setter:\n" + bad.Output);
        Assert.Contains("error BL0001: Component parameter 'ScratchApp.Orders.Id' should have a public setter.", bad.Output);

        File.WriteAllText(page, OrdersPage);
        AssertNextBuildWritesOrdersRoute(app);
    }

    [Fact]
    public void AMissingLayoutStopsTheBuildAndTheNextBuildPasses()
    {
        using var app = new ScratchApp();
        var page = Path.Combine(app.Root, "Home.razor");

        File.WriteAllText(page, """
            @page "/home"
            @layout LayoutComponentBase

            <p>Home.</p>
            """);

        var bad = app.Build();
        Assert.False(bad.Code == 0, "The build accepted a layout outside the pass assembly:\n" + bad.Output);
        Assert.Contains("MaterialRazorTables: layout \"Microsoft.AspNetCore.Components.LayoutComponentBase\" on ScratchApp.Home is not in the pass assembly.", bad.Output);

        File.WriteAllText(Path.Combine(app.Root, "MainLayout.razor"), """
            @inherits LayoutComponentBase

            @Body
            """);
        File.WriteAllText(page, """
            @page "/home"
            @layout MainLayout

            <p>Home.</p>
            """);

        var good = app.Build();
        Assert.True(good.Code == 0, "The next build failed after the layout was added:\n" + good.Output);
        Assert.True(File.Exists(app.RoutingFile), "The next build did not write the layout table:\n" + good.Output);
        Assert.Contains("ScratchApp.MainLayout", File.ReadAllText(app.RoutingFile));
    }

    [Fact]
    public void ADuplicateRouteTemplateStopsTheBuildAndTheNextBuildPasses()
    {
        using var app = new ScratchApp();
        File.WriteAllText(Path.Combine(app.Root, "Orders.razor"), OrdersPage);
        File.WriteAllText(Path.Combine(app.Root, "ZHome.razor"), """
            @page "/orders/{id}"

            <p>Another order page.</p>

            @code {
                [Parameter] public string Id { get; set; } = string.Empty;
            }
            """);

        var bad = app.Build();
        Assert.False(bad.Code == 0, "The build accepted two pages with the same route template:\n" + bad.Output);
        Assert.Contains("MaterialRazorTables: route template \"/orders/{id}\" is used by both ScratchApp.Orders and ScratchApp.ZHome. Keep one page for each route template.", bad.Output);

        File.Delete(Path.Combine(app.Root, "ZHome.razor"));
        AssertNextBuildWritesOrdersRoute(app);
    }

    [Fact]
    public void RouteTemplatesThatDifferOnlyByParameterNameOrCaseStopTheBuild()
    {
        using var app = new ScratchApp();
        File.WriteAllText(Path.Combine(app.Root, "Orders.razor"), """
            @page "/orders/{id:int?}"

            <p>Order @Id</p>

            @code {
                [Parameter] public int? Id { get; set; }
            }
            """);
        File.WriteAllText(Path.Combine(app.Root, "ZOrders.razor"), """
            @page "/Orders/{OrderId:int?}"

            <p>Order @OrderId</p>

            @code {
                [Parameter] public int? OrderId { get; set; }
            }
            """);

        var bad = app.Build();
        Assert.False(bad.Code == 0, "The build accepted two pages whose templates the Router matches the same way:\n" + bad.Output);
        Assert.Contains("MaterialRazorTables: route template \"/orders/{id:int?}\" on ScratchApp.Orders and \"/Orders/{OrderId:int?}\" on ScratchApp.ZOrders are the same route. Keep one page for each route template.", bad.Output);
    }

    [Fact]
    public void RouteTemplatesWithDifferentConstraintsOptionalOrCatchAllPartsBuild()
    {
        using var app = new ScratchApp();
        File.WriteAllText(Path.Combine(app.Root, "Orders.razor"), OrdersPage);
        File.WriteAllText(Path.Combine(app.Root, "NumberOrders.razor"), """
            @page "/orders/{id:int}"

            <p>Order @Id</p>

            @code {
                [Parameter] public int Id { get; set; }
            }
            """);
        File.WriteAllText(Path.Combine(app.Root, "OptionalOrders.razor"), """
            @page "/orders/{id?}"

            <p>Order @Id</p>

            @code {
                [Parameter] public string Id { get; set; } = string.Empty;
            }
            """);
        File.WriteAllText(Path.Combine(app.Root, "Files.razor"), """
            @page "/files/{*path}"

            <p>File @Path</p>

            @code {
                [Parameter] public string Path { get; set; } = string.Empty;
            }
            """);
        File.WriteAllText(Path.Combine(app.Root, "FilePath.razor"), """
            @page "/files/{path}"

            <p>File @Path</p>

            @code {
                [Parameter] public string Path { get; set; } = string.Empty;
            }
            """);

        var good = app.Build();
        Assert.True(good.Code == 0, "The build stopped on route templates that match different paths:\n" + good.Output);

        var table = File.ReadAllText(app.RoutingFile);
        Assert.Contains("/orders/{id}", table);
        Assert.Contains("/orders/{id:int}", table);
        Assert.Contains("/orders/{id?}", table);
        Assert.Contains("/files/{*path}", table);
        Assert.Contains("/files/{path}", table);
    }

    [Fact]
    public void APageCanUseRouteLink()
    {
        using var app = new ScratchApp();
        File.WriteAllText(Path.Combine(app.Root, "Links.razor"), """
            @page "/links"
            @using MaterialWasm

            <RouteLink Href="/orders/42" Text="Order 42" Match="RouteLinkMatch.Prefix" />
            """);

        var good = app.Build();
        Assert.True(good.Code == 0, "The build failed on a page that uses RouteLink:\n" + good.Output);
    }

    [Fact]
    public void APageCanUseAnAppModelThroughPassExtra()
    {
        // The app names a stub of its model in MaterialRazorPassExtra. The pass
        // compiles the stub, and the app compiles its own real model and the C#
        // the pass writes. No local copy of the pass project is needed.
        using var app = new ScratchApp(new[] { @"PassStubs\Order.cs" });
        Directory.CreateDirectory(Path.Combine(app.Root, "PassStubs"));
        File.WriteAllText(Path.Combine(app.Root, "PassStubs", "Order.cs"), """
            namespace ScratchApp;

            public sealed class Order
            {
                public string Name { get; set; } = string.Empty;
            }
            """);
        File.WriteAllText(Path.Combine(app.Root, "Order.cs"), """
            namespace ScratchApp;

            public sealed class Order
            {
                public string Name { get; set; } = string.Empty;

                public int Count { get; set; }
            }
            """);
        File.WriteAllText(Path.Combine(app.Root, "OrderPage.razor"), """
            @page "/order"

            <p>@Model.Name</p>

            @code {
                [Parameter] public Order Model { get; set; } = new();
            }
            """);

        var built = app.Build();
        Assert.True(built.Code == 0, "A page that uses an app model listed in MaterialRazorPassExtra must build:\n" + built.Output);

        var extras = Path.Combine(app.Root, "obj", "material-razor", "pass", "Extras.props");
        Assert.True(File.Exists(extras), "The pass did not get Extras.props.");
        Assert.Contains("Order.cs", File.ReadAllText(extras));

        var generated = Directory.GetFiles(app.Root, "OrderPage_razor.g.cs", SearchOption.AllDirectories);
        Assert.NotEmpty(generated);
        Assert.Contains("Model.Name", File.ReadAllText(generated[0]));

        var declaration = Directory.GetFiles(app.Root, "OrderPage_razor.decl.g.cs", SearchOption.AllDirectories);
        Assert.NotEmpty(declaration);
        Assert.Contains("Order Model", File.ReadAllText(declaration[0]));
    }

    [Fact]
    public void AMissingPassExtraStopsTheBuildEarly()
    {
        using var app = new ScratchApp(new[] { @"PassStubs\Missing.cs" });

        var bad = app.Build();
        Assert.False(bad.Code == 0, "The build accepted a missing MaterialRazorPassExtra file:\n" + bad.Output);
        Assert.Contains("MaterialRazorPassExtra: the file", bad.Output);
        Assert.Contains("does not exist. Fix the path or remove it from MaterialRazorPassExtra.", bad.Output);
        Assert.False(File.Exists(Path.Combine(app.Root, "obj", "material-razor", "pass", "Extras.props")),
            "The pass ran after a bad MaterialRazorPassExtra entry.");
    }

    [Fact]
    public void AMissingRazorRefStopsTheBuildEarly()
    {
        using var app = new ScratchApp(razorRefs: @"lib\MissingControls.dll");

        var bad = app.Build();
        Assert.False(bad.Code == 0, "The build accepted a missing MaterialRazorRefs file:\n" + bad.Output);
        Assert.Contains("MaterialRazorRefs: the file", bad.Output);
        Assert.Contains("does not exist. Fix the path or remove it from MaterialRazorRefs.", bad.Output);
        Assert.False(File.Exists(Path.Combine(app.Root, "obj", "material-razor", "pass", "Refs.props")),
            "The pass ran after a bad MaterialRazorRefs entry.");
    }

    [Fact]
    public void APassExtraThatIsAlsoAnExplicitAppCompileStopsTheBuildEarly()
    {
        using var app = new ScratchApp(new[] { @"PassStubs\Order.cs" });
        Directory.CreateDirectory(Path.Combine(app.Root, "PassStubs"));
        File.WriteAllText(Path.Combine(app.Root, "PassStubs", "Order.cs"), """
            namespace ScratchApp;

            public sealed class Order
            {
                public string Name { get; set; } = string.Empty;
            }
            """);

        var project = File.ReadAllText(app.Project);
        project = project.Replace(
            "<LangVersion>15.0</LangVersion>",
            "<LangVersion>15.0</LangVersion>\n    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>");
        project = project.Insert(project.IndexOf("<Import Project=", StringComparison.Ordinal), """
            <ItemGroup>
              <Compile Include="RouteEntryStub.cs" />
              <Compile Include="PassStubs\Order.cs" />
            </ItemGroup>
            """);
        File.WriteAllText(app.Project, project);

        var bad = app.Build();
        Assert.False(bad.Code == 0, "The build accepted a pass extra that is also an explicit app Compile item:\n" + bad.Output);
        Assert.Contains("MaterialRazorPassExtra: the file", bad.Output);
        Assert.Contains("is also compiled as an app source", bad.Output);
        Assert.False(File.Exists(Path.Combine(app.Root, "obj", "material-razor", "pass", "Extras.props")),
            "The pass ran after an explicit Compile conflict.");
    }

    [Fact]
    public void APassExtraThatRepeatsABuiltInTypeStopsTheBuildEarly()
    {
        using var app = new ScratchApp(new[] { @"PassStubs\Dom.cs" });
        Directory.CreateDirectory(Path.Combine(app.Root, "PassStubs"));
        File.WriteAllText(Path.Combine(app.Root, "PassStubs", "Dom.cs"), """
            namespace MaterialWasm;

            public static class Dom
            {
                public static bool CopyText(string text) => false;
            }
            """);

        var bad = app.Build();
        Assert.False(bad.Code == 0, "The build accepted a pass extra that repeats a built-in stub type:\n" + bad.Output);
        Assert.Contains("MaterialRazorPassExtra: the file", bad.Output);
        Assert.Contains("declares MaterialWasm.Dom, which already exists in the Razor pass stubs", bad.Output);
        Assert.False(File.Exists(Path.Combine(app.Root, "obj", "material-razor", "pass", "Extras.props")),
            "The pass ran after a duplicate built-in type.");
    }

    [Fact]
    public void APassRunsAgainWhenMaterialRazorRootNamespaceChanges()
    {
        using var app = new ScratchApp();
        File.WriteAllText(Path.Combine(app.Root, "Page.razor"), """
            @page "/page"

            <p>Page.</p>
            """);

        var first = app.Build();
        Assert.True(first.Code == 0, "The first build failed:\n" + first.Output);

        var generated = Directory.GetFiles(app.Root, "Page_razor.g.cs", SearchOption.AllDirectories).Single();
        Assert.Contains("namespace ScratchApp", File.ReadAllText(generated));

        var project = File.ReadAllText(app.Project);
        File.WriteAllText(app.Project, project.Replace(
            "<LangVersion>15.0</LangVersion>",
            "<LangVersion>15.0</LangVersion>\n    <MaterialRazorRootNamespace>OtherNs</MaterialRazorRootNamespace>"));

        var second = app.Build();
        Assert.True(second.Code == 0, "The pass did not rerun after MaterialRazorRootNamespace changed:\n" + second.Output);

        var settings = Path.Combine(app.Root, "obj", "material-razor", "razor-settings.txt");
        Assert.True(File.Exists(settings), "The pass did not write razor-settings.txt.");
        Assert.Contains("rootNamespace=OtherNs", File.ReadAllText(settings));
        Assert.Contains("namespace OtherNs", File.ReadAllText(generated));
    }

    [Fact]
    public void APassRunsAgainWhenMaterialRazorModelChanges()
    {
        using var app = new ScratchApp();
        File.WriteAllText(Path.Combine(app.Root, "Orders.razor"), OrdersPage);

        var first = app.Build();
        Assert.True(first.Code == 0, "The first build failed:\n" + first.Output);

        var settings = Path.Combine(app.Root, "obj", "material-razor", "razor-settings.txt");
        var parameters = Path.Combine(app.Root, "obj", "material-razor", "gen", "MaterialParameters.g.cs");
        Assert.Contains("setters=none", File.ReadAllText(settings));
        Assert.False(File.Exists(parameters), "The parameter setters were generated when setters are none.");

        var project = File.ReadAllText(app.Project);
        File.WriteAllText(app.Project, project.Replace(
            "<LangVersion>15.0</LangVersion>",
            "<LangVersion>15.0</LangVersion>\n    <MaterialRazorModel>own</MaterialRazorModel>"));

        var second = app.BuildRazorPass();
        Assert.True(second.Code == 0, "The pass did not rerun after MaterialRazorModel changed:\n" + second.Output);

        var text = File.ReadAllText(settings);
        Assert.Contains("model=own", text);
        Assert.Contains("setters=own", text);
        Assert.True(File.Exists(parameters), "The pass did not write MaterialParameters.g.cs after MaterialRazorModel changed to own.");
    }

    [Fact]
    public void APassRunsAgainWhenOneGeneratedPageFileIsGone()
    {
        using var app = new ScratchApp();
        File.WriteAllText(Path.Combine(app.Root, "Home.razor"), """
            @page "/home"

            <p>Home.</p>
            """);

        var first = app.Build();
        Assert.True(first.Code == 0, "The first build failed:\n" + first.Output);

        var page = Directory.GetFiles(app.Root, "Home_razor.g.cs", SearchOption.AllDirectories).Single();
        Assert.True(File.Exists(app.RoutingFile), "The first build did not write the routing file.");

        var outputs = Path.Combine(app.Root, "obj", "material-razor", "razor-outputs.txt");
        Assert.True(File.Exists(outputs), "The pass did not write razor-outputs.txt.");
        Assert.Contains("Home_razor.g.cs", File.ReadAllText(outputs));
        Assert.Contains("MaterialRouting.g.cs", File.ReadAllText(outputs));

        File.Delete(page);
        Assert.True(File.Exists(app.RoutingFile), "The test must keep the routing file.");

        var second = app.Build();
        Assert.True(second.Code == 0, "The build did not rerun the pass after one generated file was removed:\n" + second.Output);
        Assert.True(File.Exists(page), "The build skipped the pass and did not recreate Home_razor.g.cs.");
    }

    [Fact]
    public void APassRunsAgainWhenTheGeneratedOutputIsGone()
    {
        using var app = new ScratchApp();
        File.WriteAllText(Path.Combine(app.Root, "Home.razor"), """
            @page "/home"

            <p>Home.</p>
            """);

        var first = app.Build();
        Assert.True(first.Code == 0, "The first build failed:\n" + first.Output);
        Assert.True(File.Exists(app.RoutingFile), "The first build did not write the routing file.");

        var gen = Path.GetDirectoryName(app.RoutingFile)!;
        Directory.Delete(gen, true);
        Assert.False(File.Exists(app.RoutingFile));

        var second = app.Build();
        Assert.True(second.Code == 0, "The build did not rerun the pass after the generated output was removed:\n" + second.Output);
        Assert.True(File.Exists(app.RoutingFile), "The build skipped the pass and did not recreate MaterialRouting.g.cs.");
        Assert.NotEmpty(Directory.GetFiles(app.Root, "Home_razor.g.cs", SearchOption.AllDirectories));
    }

    [Fact]
    public void AMultiTargetAppKeepsThePassOutputPerFramework()
    {
        // Each target framework builds on its own node. A shared pass folder
        // makes both builds write the same MaterialRazorPass.dll, and one fails
        // with a file lock held by the compiler server.
        using var app = new ScratchApp();
        File.WriteAllText(Path.Combine(app.Root, "Home.razor"), "<p>Home.</p>");

        var project = File.ReadAllText(app.Project);
        File.WriteAllText(app.Project, project.Replace(
            "<TargetFramework>net10.0</TargetFramework>",
            "<TargetFrameworks>net10.0;net11.0</TargetFrameworks>"));

        var built = Run(app.Root, "build", app.Project, "-c", "Release", "-nologo", "-m");
        Assert.True(built.Code == 0, "The multi-target build failed:\n" + built.Output);

        foreach (var framework in new[] { "net10.0", "net11.0" })
        {
            var folder = Path.Combine(app.Root, "obj", "material-razor", framework);
            Assert.True(Directory.Exists(folder), "No pass work folder for " + framework + ":\n" + built.Output);
            Assert.NotEmpty(Directory.GetFiles(folder, "Home_razor.g.cs", SearchOption.AllDirectories));
        }

        Assert.False(Directory.Exists(Path.Combine(app.Root, "obj", "material-razor", "gen")),
            "The build wrote the pass output outside the folder of its target framework.");
    }

    private static void AssertNextBuildWritesOrdersRoute(ScratchApp app)
    {
        var good = app.Build();
        Assert.True(good.Code == 0, "The next build failed after the page was fixed:\n" + good.Output);
        Assert.True(File.Exists(app.RoutingFile), "The next build did not write the route table:\n" + good.Output);
        Assert.Contains("/orders/{id}", File.ReadAllText(app.RoutingFile));
    }

    /// <summary>A small app that uses the Razor pass and the table tool.</summary>
    private sealed class ScratchApp : IDisposable
    {
        private readonly string[] _passExtra;
        private readonly string? _razorRefs;

        public ScratchApp(string[]? passExtra = null, string? razorRefs = null)
        {
            _passExtra = passExtra ?? Array.Empty<string>();
            _razorRefs = razorRefs;
            Root = Path.Combine(Path.GetTempPath(), "material-router-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Root);
            Project = Path.Combine(Root, "ScratchApp.csproj");
            RoutingFile = Path.Combine(Root, "obj", "material-razor", "gen", "MaterialRouting.g.cs");

            File.WriteAllText(Path.Combine(Root, "_Imports.razor"), "@using Microsoft.AspNetCore.Components\n");
            File.WriteAllText(Path.Combine(Root, "RouteEntryStub.cs"), """
                using System;
                using System.Collections.Generic;
                using Microsoft.AspNetCore.Components;

                namespace MaterialWasm;

                public sealed class RouteEntry
                {
                    public RouteEntry(string template, string? layout, Func<IReadOnlyDictionary<string, string>, RenderFragment> render)
                    {
                    }
                }

                public enum RouteLinkMatch
                {
                    Exact,
                    Prefix,
                }

                public sealed class RouteLink : ComponentBase
                {
                    [Parameter] public string? Href { get; set; }

                    [Parameter] public string? Text { get; set; }

                    [Parameter] public RouteLinkMatch Match { get; set; }
                }
                """);
            File.WriteAllText(Project, $"""
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup>
                    <TargetFramework>net10.0</TargetFramework>
                    <OutputType>Library</OutputType>
                    <AssemblyName>ScratchApp</AssemblyName>
                    <RootNamespace>ScratchApp</RootNamespace>
                    <Nullable>enable</Nullable>
                    <LangVersion>15.0</LangVersion>
                  </PropertyGroup>
                  <ItemGroup>
                    <FrameworkReference Include="Microsoft.AspNetCore.App" />
                  </ItemGroup>
                  {(string.IsNullOrEmpty(_razorRefs) ? string.Empty : $"<PropertyGroup><MaterialRazorRefs>{_razorRefs}</MaterialRazorRefs></PropertyGroup>")}
                  <ItemGroup>
                    {string.Concat(_passExtra.Select(file => $"<MaterialRazorPassExtra Include=\"{file}\" />"))}
                  </ItemGroup>
                  <Import Project="{RepoFile("MaterialAOTWasm", "buildTransitive", "MaterialAOTWasm.Razor.targets")}" />
                </Project>
                """);
        }

        public string Root { get; }
        public string Project { get; }
        public string RoutingFile { get; }

        public (int Code, string Output) Build() => Run(Root, "build", Project, "-c", "Release", "-nologo");

        public (int Code, string Output) BuildRazorPass() =>
            Run(Root, "msbuild", Project, "-t:MaterialRazorCompile", "-p:Configuration=Release", "-nologo", "-v:q");

        public void Dispose()
        {
            try { Directory.Delete(Root, true); } catch (IOException) { }
        }
    }

    /// <summary>Runs dotnet in a folder and returns the exit code and the output.</summary>
    private static (int Code, string Output) Run(string folder, params string[] args)
    {
        var info = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = folder,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };

        foreach (var arg in args) info.ArgumentList.Add(arg);
        info.ArgumentList.Add("-nodeReuse:false");
        info.Environment["MSBUILDDISABLENODEREUSE"] = "1";

        using var process = Process.Start(info)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();

        if (!process.WaitForExit(BuildTimeoutSeconds * 1000))
        {
            try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            throw new TimeoutException("The build did not finish within " + BuildTimeoutSeconds + " seconds.");
        }

        var output = stdout.GetAwaiter().GetResult() + stderr.GetAwaiter().GetResult();
        return (process.ExitCode, output);
    }

    /// <summary>Finds a file of the repository from the test output folder.</summary>
    private static string RepoFile(params string[] parts)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(new[] { dir.FullName }.Concat(parts).ToArray());
            if (File.Exists(candidate)) return candidate;
        }

        throw new FileNotFoundException(string.Join(Path.DirectorySeparatorChar, parts));
    }
}
