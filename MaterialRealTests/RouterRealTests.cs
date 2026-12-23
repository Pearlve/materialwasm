using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using MaterialRazorSite;
using MaterialWasm;
using MaterialWasm.Real;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Xunit;

namespace MaterialRealTests;

/// <summary>
/// The hash router and the generated tables on the real component model and the
/// in-memory page. The sample layout holds PageGate around @Body, so these tests
/// prove the gate sits once in the layout and covers every page with it.
/// </summary>
public sealed class RouterRealTests
{
    [Fact]
    public void AGeneratedRouteShowsItsPageInsideTheLayout()
    {
        Session.SignIn(new User("Ada", "u1", new[] { "Admin" }));
        using var mounted = new MountedApp("#/orders");

        Assert.Contains("All orders.", TextOf(mounted.Host));
        Assert.Contains("Accounts", TextOf(mounted.Host));
        Assert.Empty(DomBackend.Messages);
        Session.SignOut();
    }

    [Fact]
    public void ARouteValueReachesThePageAsAParameter()
    {
        Session.SignIn(new User("Ada", "u1", new[] { "Admin" }));
        using var mounted = new MountedApp("#/orders/42");

        Assert.Contains("Order 42", TextOf(mounted.Host));
        Assert.Empty(DomBackend.Messages);
        Session.SignOut();
    }

    [Fact]
    public void TheGateInMainLayoutShowsTheCardUntilThePersonSignsIn()
    {
        Session.SignOut();
        AuthApi.BaseUrl = string.Empty;
        using var mounted = new MountedApp("#/orders/9");

        // The layout stays, and the gate holds the page back with the card.
        Assert.Contains("Accounts", TextOf(mounted.Host));
        Assert.Contains("Sign in", TextOf(mounted.Host));
        Assert.DoesNotContain("Order 9", TextOf(mounted.Host));
        Assert.Empty(DomBackend.Messages);
    }

    [Fact]
    public void APageWithoutALayoutStaysOpen()
    {
        Session.SignOut();
        AuthApi.BaseUrl = string.Empty;
        using var mounted = new MountedApp("#/public");

        Assert.Contains("Public page.", TextOf(mounted.Host));
        Assert.DoesNotContain("Sign in", TextOf(mounted.Host));
        Assert.Empty(DomBackend.Messages);
    }

    [Fact]
    public void AHashChangeMovesToTheNewPage()
    {
        Session.SignIn(new User("Ada", "u1", new[] { "Admin" }));
        using var mounted = new MountedApp("#/orders");
        Assert.Contains("All orders.", TextOf(mounted.Host));

        Dom.SetHash("#/orders/7");

        Assert.Contains("Order 7", TextOf(mounted.Host));
        Assert.DoesNotContain("All orders.", TextOf(mounted.Host));
        Assert.Empty(DomBackend.Messages);
        Session.SignOut();
    }

    [Fact]
    public void AnUnknownPathShowsTheMissingMessage()
    {
        Session.SignOut();
        AuthApi.BaseUrl = string.Empty;
        using var mounted = new MountedApp("#/nowhere");

        Assert.Contains("No page matches this address.", TextOf(mounted.Host));
        Assert.Empty(DomBackend.Messages);
    }

    [Fact]
    public void APageWithTwoRoutesShowsAtBoth()
    {
        Session.SignIn(new User("Ada", "u1", new[] { "Admin" }));
        using var mounted = new MountedApp("#/list");

        Assert.Contains("All orders.", TextOf(mounted.Host));
        Assert.Empty(DomBackend.Messages);
        Session.SignOut();
    }

    [Fact]
    public void ALiteralRouteWinsOverAParameterRoute()
    {
        Session.SignIn(new User("Ada", "u1", new[] { "Admin" }));
        var routes = new List<RouteEntry>(MaterialRouteTable.All);
        routes.Reverse();
        using var mounted = new MountedApp("#/orders/new", routes);

        Assert.Contains("New order", TextOf(mounted.Host));
        Assert.DoesNotContain("Order new", TextOf(mounted.Host));
        Assert.Empty(DomBackend.Messages);
        Session.SignOut();
    }

    [Fact]
    public void APlainAnchorHashKeepsTheCurrentPage()
    {
        Session.SignIn(new User("Ada", "u1", new[] { "Admin" }));
        using var mounted = new MountedApp("#/orders");
        Assert.Contains("All orders.", TextOf(mounted.Host));

        Dom.SetHash("#details");

        Assert.Contains("All orders.", TextOf(mounted.Host));
        Assert.DoesNotContain("No page matches this address.", TextOf(mounted.Host));
        Assert.Empty(DomBackend.Messages);
        Session.SignOut();
    }

    private static string TextOf(FakeElement element)
    {
        var text = element.Text;
        if (!string.IsNullOrEmpty(element.Html)) text += Regex.Replace(element.Html, "<[^>]+>", " ");
        foreach (var child in element.Children) text += " " + TextOf(child);
        return Regex.Replace(text, @"\s+", " ").Trim();
    }

    /// <summary>Mounts the router with the generated tables and removes it again.</summary>
    private sealed class MountedApp : IDisposable
    {
        private readonly FrameRenderer _renderer;

        public MountedApp(string hash, IReadOnlyList<RouteEntry>? routes = null)
        {
            DomBackend.Created.Clear();
            DomBackend.Messages.Clear();
            Dom.SetHash(hash);
            _renderer = new FrameRenderer(new Shell { Routes = routes ?? MaterialRouteTable.All }, Dom.Div());
            _renderer.Mount("#app");
            Host = DomBackend.Created[0];
        }

        public FakeElement Host { get; }

        public void Dispose() => _renderer.Dispose();
    }

    public sealed class Shell : ComponentBase
    {
        public IReadOnlyList<RouteEntry> Routes { get; set; } = MaterialRouteTable.All;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<Router>(0);
            builder.AddComponentParameter(1, nameof(Router.Routes), Routes);
            builder.AddComponentParameter(2, nameof(Router.Layouts), (Func<string?, RenderFragment, RenderFragment>)MaterialLayoutTable.Wrap);
            builder.CloseComponent();
        }
    }
}
