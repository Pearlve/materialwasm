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

        public ScratchApp(string[]? passExtra = null)
        {
            _passExtra = passExtra ?? Array.Empty<string>();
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
