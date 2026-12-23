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

    [Fact]
    public void AQueryValueReachesThePageAsAString()
    {
        Session.SignIn(new User("Ada", "u1", new[] { "Admin" }));

        using (var mounted = new MountedApp("#/query?sort=name"))
        {
            var page = FindByAttribute(mounted.Host, "data-sort")!;
            Assert.Equal("name", page.Attributes["data-sort"]);
            Assert.Equal(string.Empty, page.Attributes["data-filter"]);
        }

        using (var mounted = new MountedApp("#/query?SORT=a+b%20c&sort=other"))
        {
            var page = FindByAttribute(mounted.Host, "data-sort")!;
            Assert.Equal("a b c", page.Attributes["data-sort"]);
        }

        using (var mounted = new MountedApp("#/query?sort"))
        {
            var page = FindByAttribute(mounted.Host, "data-sort")!;
            Assert.Equal(string.Empty, page.Attributes["data-sort"]);
        }

        using (var mounted = new MountedApp("#/query?sort="))
        {
            var page = FindByAttribute(mounted.Host, "data-sort")!;
            Assert.Equal(string.Empty, page.Attributes["data-sort"]);
        }

        using (var mounted = new MountedApp("#/query"))
        {
            var page = FindByAttribute(mounted.Host, "data-sort")!;
            Assert.Equal(string.Empty, page.Attributes["data-sort"]);
        }

        Assert.Empty(DomBackend.Messages);
        Session.SignOut();
    }

    [Fact]
    public void AQueryChangeUpdatesThePageAndTheRouteValueWins()
    {
        Session.SignIn(new User("Ada", "u1", new[] { "Admin" }));
        using (var mounted = new MountedApp("#/query?sort=name"))
        {
            var page = FindByAttribute(mounted.Host, "data-sort")!;
            Assert.Equal("name", page.Attributes["data-sort"]);

            Dom.SetHash("#/query?sort=date");
            page = FindByAttribute(mounted.Host, "data-sort")!;
            Assert.Equal("date", page.Attributes["data-sort"]);

            Dom.SetHash("#/query");
            page = FindByAttribute(mounted.Host, "data-sort")!;
            Assert.Equal(string.Empty, page.Attributes["data-sort"]);
        }

        using (var mounted = new MountedApp("#/orders/42?id=99"))
        {
            Assert.Contains("Order 42", TextOf(mounted.Host));
        }

        Assert.Empty(DomBackend.Messages);
        Session.SignOut();
    }

    [Fact]
    public void ARouteLinkSetsAHashHrefAndMarksTheActiveRoute()
    {
        DomBackend.Created.Clear();
        DomBackend.Messages.Clear();
        Dom.SetHash("#/orders");
        using var renderer = new FrameRenderer(new LinkHost(), Dom.Div());
        renderer.Mount("#app");

        var links = Anchors(DomBackend.Created[0]);

        Assert.Equal("#/orders", links[0].Attributes["href"]);
        Assert.True(links[0].HasClass("md-route-link--active"));
        Assert.Equal("page", links[0].Attributes["aria-current"]);
        Assert.Equal("Orders", TextOf(links[0]));

        Assert.Equal("#/orders/42", links[1].Attributes["href"]);
        Assert.False(links[1].HasClass("md-route-link--active"));
        Assert.False(links[1].Attributes.ContainsKey("aria-current"));
        Assert.Equal("Order 42", TextOf(links[1]));
        Assert.Empty(DomBackend.Messages);
    }

    [Fact]
    public void ARouteLinkMovesItsActiveStateWhenTheRouteChanges()
    {
        DomBackend.Created.Clear();
        DomBackend.Messages.Clear();
        Dom.SetHash("#/orders");
        using var renderer = new FrameRenderer(new LinkHost(), Dom.Div());
        renderer.Mount("#app");
        var links = Anchors(DomBackend.Created[0]);

        Dom.SetHash("#/orders/42");

        Assert.False(links[0].HasClass("md-route-link--active"));
        Assert.True(links[1].HasClass("md-route-link--active"));
        Assert.Equal("page", links[1].Attributes["aria-current"]);
        Assert.False(links[0].Attributes.ContainsKey("aria-current"));

        Dom.SetHash("#details");

        Assert.False(links[0].HasClass("md-route-link--active"));
        Assert.True(links[1].HasClass("md-route-link--active"));
        Assert.Empty(DomBackend.Messages);
    }

    private static FakeElement? FindByAttribute(FakeElement element, string name)
    {
        if (element.Attributes.ContainsKey(name)) return element;
        foreach (var child in element.Children)
        {
            if (FindByAttribute(child, name) is { } found) return found;
        }

        return null;
    }

    private static List<FakeElement> Anchors(FakeElement element)
    {
        var result = new List<FakeElement>();
        void Walk(FakeElement node)
        {
            if (node.Tag == "a") result.Add(node);
            foreach (var child in node.Children) Walk(child);
        }

        Walk(element);
        return result;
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

    public sealed class LinkHost : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<RouteLink>(0);
            builder.AddComponentParameter(1, nameof(RouteLink.Href), "/orders");
            builder.AddComponentParameter(2, nameof(RouteLink.Text), "Orders");
            builder.CloseComponent();

            builder.OpenComponent<RouteLink>(3);
            builder.AddComponentParameter(4, nameof(RouteLink.Href), "#/orders/42");
            builder.AddComponentParameter(5, nameof(RouteLink.ChildContent),
                (RenderFragment)(b => b.AddContent(0, "Order 42")));
            builder.CloseComponent();
        }
    }
}
