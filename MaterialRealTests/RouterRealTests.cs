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

    [Fact]
    public void APrefixRouteLinkStaysActiveOnChildRoutes()
    {
        DomBackend.Created.Clear();
        DomBackend.Messages.Clear();
        Dom.SetHash("#/orders/42?sort=name");
        using var renderer = new FrameRenderer(new PrefixLinkHost(), Dom.Div());
        renderer.Mount("#app");
        var links = Anchors(DomBackend.Created[0]);

        Assert.True(links[0].HasClass("md-route-link--active"));
        Assert.Equal("page", links[0].Attributes["aria-current"]);
        Assert.False(links[1].HasClass("md-route-link--active"));
        Assert.False(links[2].HasClass("md-route-link--active"));

        Dom.SetHash("#/orders");

        Assert.True(links[0].HasClass("md-route-link--active"));
        Assert.True(links[1].HasClass("md-route-link--active"));
        Assert.Equal("page", links[1].Attributes["aria-current"]);
        Assert.False(links[2].HasClass("md-route-link--active"));

        Dom.SetHash("#/list");

        Assert.False(links[0].HasClass("md-route-link--active"));
        Assert.False(links[1].HasClass("md-route-link--active"));
        Assert.False(links[2].HasClass("md-route-link--active"));
        Assert.Empty(DomBackend.Messages);
    }

    [Fact]
    public void TheQueryHelperSetsAndRemovesOneValue()
    {
        Session.SignIn(new User("Ada", "u1", new[] { "Admin" }));

        using (var mounted = new MountedApp("#/query?filter=open&sort=old&keep=1"))
        {
            Router.SetQuery("SORT", "new value");
            Assert.Equal("#/query?filter=open&keep=1&SORT=new%20value", Dom.CurrentHash());
            var page = FindByAttribute(mounted.Host, "data-sort")!;
            Assert.Equal("new value", page.Attributes["data-sort"]);
            Assert.Equal("open", page.Attributes["data-filter"]);

            Router.SetQuery("sort", null);
            Assert.Equal("#/query?filter=open&keep=1", Dom.CurrentHash());
            page = FindByAttribute(mounted.Host, "data-sort")!;
            Assert.Equal(string.Empty, page.Attributes["data-sort"]);

            Router.SetQuery("filter", string.Empty);
            Assert.Equal("#/query?keep=1&filter=", Dom.CurrentHash());
        }

        Assert.Empty(DomBackend.Messages);
        Session.SignOut();
    }

    [Fact]
    public void ARouteLinkCanKeepTheQueryValues()
    {
        DomBackend.Created.Clear();
        DomBackend.Messages.Clear();
        Dom.SetHash("#/orders?sort=name");
        using var renderer = new FrameRenderer(new KeepQueryHost(), Dom.Div());
        renderer.Mount("#app");
        var links = Anchors(DomBackend.Created[0]);

        Assert.Equal("#/orders/42?sort=name", links[0].Attributes["href"]);
        Assert.Equal("#/orders/42", links[1].Attributes["href"]);
        Assert.Equal("#/orders/42?tab=1", links[2].Attributes["href"]);

        Dom.SetHash("#/orders?sort=date&filter=open");

        Assert.Equal("#/orders/42?sort=date&filter=open", links[0].Attributes["href"]);

        Dom.SetHash("#/orders");

        Assert.Equal("#/orders/42", links[0].Attributes["href"]);
        Assert.Empty(DomBackend.Messages);
    }

    [Fact]
    public void ARouteChangeFocusesTheNewHeadingAndScrollsToTop()
    {
        var routes = new[]
        {
            new RouteEntry("/first", null, _ => Heading("First page")),
            new RouteEntry("/second", null, _ => Heading("Second page")),
        };
        DomBackend.ScrollTops = 0;
        using var mounted = new MountedApp("#/first", routes);

        var first = FindHeading(mounted.Host)!;
        Assert.Contains("First page", TextOf(first));
        Assert.Equal(0, first.FocusCount);
        Assert.Equal(0, DomBackend.ScrollTops);

        Dom.SetHash("#/second");

        var second = FindHeading(mounted.Host)!;
        Assert.Contains("Second page", TextOf(second));
        Assert.DoesNotContain("First page", TextOf(mounted.Host));
        Assert.Equal(1, second.FocusCount);
        Assert.Equal("-1", second.Attributes["tabindex"]);
        Assert.Equal(1, FocusTotal());
        Assert.Equal(1, DomBackend.ScrollTops);

        Dom.SetHash("#/second?sort=name");

        Assert.Equal(1, FocusTotal());
        Assert.Equal(1, DomBackend.ScrollTops);

        Dom.SetHash("#details");

        Assert.Equal(1, FocusTotal());
        Assert.Equal(1, DomBackend.ScrollTops);

        Dom.SetHash("#/first");

        var firstAgain = FindHeading(mounted.Host)!;
        Assert.Contains("First page", TextOf(firstAgain));
        Assert.Equal(2, firstAgain.FocusCount);
        Assert.Equal(2, FocusTotal());
        Assert.Equal(2, DomBackend.ScrollTops);
        Assert.Empty(DomBackend.Messages);
    }

    private static RenderFragment Heading(string text) => builder =>
    {
        builder.OpenElement(0, "h2");
        builder.AddContent(1, text);
        builder.CloseElement();
    };

    private static FakeElement? FindHeading(FakeElement element)
    {
        if (IsHeading(element.Tag)) return element;
        foreach (var child in element.Children)
        {
            if (FindHeading(child) is { } found) return found;
        }

        return null;
    }

    private static bool IsHeading(string tag) => tag.Length == 2 && tag[0] == 'h' && tag[1] >= '1' && tag[1] <= '6';

    private static int FocusTotal()
    {
        var total = 0;
        foreach (var element in DomBackend.Created)
        {
            if (IsHeading(element.Tag)) total += element.FocusCount;
        }

        return total;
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
            DomBackend.Mounted.Clear();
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

    public sealed class PrefixLinkHost : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<RouteLink>(0);
            builder.AddComponentParameter(1, nameof(RouteLink.Href), "/orders");
            builder.AddComponentParameter(2, nameof(RouteLink.Text), "All orders");
            builder.AddComponentParameter(3, nameof(RouteLink.Match), RouteLinkMatch.Prefix);
            builder.CloseComponent();

            builder.OpenComponent<RouteLink>(4);
            builder.AddComponentParameter(5, nameof(RouteLink.Href), "/orders");
            builder.AddComponentParameter(6, nameof(RouteLink.Text), "Orders exact");
            builder.CloseComponent();

            builder.OpenComponent<RouteLink>(7);
            builder.AddComponentParameter(8, nameof(RouteLink.Href), "/ord");
            builder.AddComponentParameter(9, nameof(RouteLink.Text), "Ord");
            builder.AddComponentParameter(10, nameof(RouteLink.Match), RouteLinkMatch.Prefix);
            builder.CloseComponent();
        }
    }

    public sealed class KeepQueryHost : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<RouteLink>(0);
            builder.AddComponentParameter(1, nameof(RouteLink.Href), "/orders/42");
            builder.AddComponentParameter(2, nameof(RouteLink.Text), "Order 42");
            builder.AddComponentParameter(3, nameof(RouteLink.KeepQuery), true);
            builder.CloseComponent();

            builder.OpenComponent<RouteLink>(4);
            builder.AddComponentParameter(5, nameof(RouteLink.Href), "/orders/42");
            builder.AddComponentParameter(6, nameof(RouteLink.Text), "Plain");
            builder.CloseComponent();

            builder.OpenComponent<RouteLink>(7);
            builder.AddComponentParameter(8, nameof(RouteLink.Href), "/orders/42?tab=1");
            builder.AddComponentParameter(9, nameof(RouteLink.Text), "Tab");
            builder.AddComponentParameter(10, nameof(RouteLink.KeepQuery), true);
            builder.CloseComponent();
        }
    }
}
