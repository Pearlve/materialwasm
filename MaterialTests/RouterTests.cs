using System;
using System.Collections.Generic;
using System.Text;
using MaterialWasm;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace MaterialTests;

/// <summary>
/// The hash router, the route link and the layout base, on the repo's own
/// PageRenderer with the fake page in memory.
/// </summary>
[Collection("session")]
public sealed class RouterTests
{
    [Fact]
    public void TheRouterShowsThePageForTheCurrentHash()
    {
        var routes = new[] { HomeRoute(), OrderRoute() };

        using var page = new Mounted(new RouterHost { Routes = routes }, string.Empty);

        Assert.Equal("Home", TextOf(page.Heading()));

        // A hash path such as #/orders/42 matches the parameter route, and the
        // query values reach the page with the route values.
        Router.Navigate("/orders/42?sort=name");

        Assert.Equal("Order 42 by name", TextOf(page.Heading()));
    }

    [Fact]
    public void AnIntConstraintMatchesWholeNumbers()
    {
        object? seen = null;
        var routes = new[]
        {
            new RouteEntry("/tickets/{id:int}", null, values => builder =>
            {
                seen = values["id"];
                builder.OpenComponent<TicketPage>(0);
                builder.AddComponentParameter(1, "Id", values["id"]);
                builder.CloseComponent();
            }),
            HomeRoute(),
        };

        using var page = new Mounted(new RouterHost { Routes = routes }, "#/tickets/42");

        Assert.Equal("Ticket 42", TextOf(page.Heading()));
        Assert.IsType<int>(seen);

        using (var bad = new Mounted(new RouterHost { Routes = routes }, "#/tickets/none"))
            Assert.Equal("No page matches this address.", TextOf(bad.Find("p")));

        using (var big = new Mounted(new RouterHost { Routes = routes }, "#/tickets/2147483648"))
            Assert.Equal("No page matches this address.", TextOf(big.Find("p")));
    }

    [Fact]
    public void AnOptionalSegmentMayBeLeftOut()
    {
        var route = OptionalOrderRoute();

        using (var page = new Mounted(new RouterHost { Routes = new[] { route } }, "#/orders"))
        {
            Assert.Equal("All orders", TextOf(page.Heading()));

            Dom.SetHash("#/orders/42");

            Assert.Equal("Order 42", TextOf(page.Heading()));
        }

        using (var trailing = new Mounted(new RouterHost { Routes = new[] { route } }, "#/orders/"))
            Assert.Equal("All orders", TextOf(trailing.Heading()));
    }

    [Fact]
    public void OptionalValuesClearWhenTheyGoMissing()
    {
        var route = OptionalOrderRoute();

        using var page = new Mounted(new RouterHost { Routes = new[] { route } }, "#/orders/42");

        Assert.Equal("Order 42", TextOf(page.Heading()));

        Dom.SetHash("#/orders/");

        Assert.Equal("All orders", TextOf(page.Heading()));

        Dom.SetHash("#/orders/7");

        Assert.Equal("Order 7", TextOf(page.Heading()));
    }

    [Fact]
    public void ACatchAllSegmentTakesTheRestOfThePath()
    {
        var route = new RouteEntry("/files/{*path}", null, values => builder =>
        {
            builder.OpenComponent<FilePage>(0);
            builder.AddComponentParameter(1, "Path", values["path"]);
            builder.CloseComponent();
        });

        using var page = new Mounted(new RouterHost { Routes = new[] { route } }, "#/files/docs/readme.md");

        Assert.Equal("File docs/readme.md", TextOf(page.Heading()));

        Dom.SetHash("#/files/a/b/c.txt");

        Assert.Equal("File a/b/c.txt", TextOf(page.Heading()));

        Dom.SetHash("#/files");

        Assert.Equal("File ", TextOf(page.Heading()));

        using (var other = new Mounted(new RouterHost { Routes = new[] { route } }, "#/other/docs/readme.md"))
            Assert.Equal("No page matches this address.", TextOf(other.Find("p")));
    }

    [Fact]
    public void AGuardStopsAPageBeforeItRenders()
    {
        SecretPage.Made = 0;
        var allowed = false;
        var routes = new[] { HomeRoute(), SecretRoute() };
        var guards = new NavigationGuard[]
        {
            (path, _) => path == "/secret" && !allowed ? NavigationResult.Stop : NavigationResult.Allow,
        };

        using var page = new Mounted(new RouterHost
        {
            Routes = routes,
            Guards = guards,
            Stopped = builder =>
            {
                builder.OpenElement(0, "p");
                builder.AddContent(1, "Sign in first");
                builder.CloseElement();
            },
        }, "#/secret");

        Assert.Equal("Sign in first", TextOf(page.Find("p")));
        Assert.Equal(0, SecretPage.Made);
        Assert.Equal("#/secret", Dom.CurrentHash());

        allowed = true;
        Dom.SetHash("#/secret");

        Assert.Equal(1, SecretPage.Made);
    }

    [Fact]
    public void AGuardGetsTheRouteAndQueryValues()
    {
        string? seen = null;
        var routes = new[] { HomeRoute(), OrderRoute() };
        var guards = new NavigationGuard[]
        {
            (_, values) =>
            {
                seen = values["id"] + ":" + (values.TryGetValue("open", out var open) ? open : "none");
                return NavigationResult.Allow;
            },
        };

        using var page = new Mounted(new RouterHost { Routes = routes, Guards = guards }, "#/orders/42?open=1");

        Assert.Equal("Order 42", TextOf(page.Heading()));
        Assert.Equal("42:1", seen);
    }

    [Fact]
    public void AGuardCanRedirectASignInGate()
    {
        AccountPage.Made = 0;
        var allowed = false;
        var routes = new[] { HomeRoute(), AccountRoute(), SignInRoute() };
        var guards = new NavigationGuard[]
        {
            (path, _) => path == "/account" && !allowed
                ? NavigationResult.Redirect("/sign-in")
                : NavigationResult.Allow,
        };

        using (var page = new Mounted(new RouterHost { Routes = routes, Guards = guards }, "#/account"))
        {
            Assert.Equal("Sign in", TextOf(page.Heading()));
            Assert.Equal("#/sign-in", Dom.CurrentHash());
            Assert.Equal(0, AccountPage.Made);
        }

        allowed = true;

        using (var page = new Mounted(new RouterHost { Routes = routes, Guards = guards }, "#/account"))
        {
            Assert.Equal("Account", TextOf(page.Heading()));
            Assert.Equal(1, AccountPage.Made);
        }
    }

    [Fact]
    public void ARedirectSendsAnOldPathToANewOne()
    {
        var routes = new[] { HomeRoute(), OrderRoute() };
        var redirects = new Dictionary<string, string> { ["/old-orders"] = "/orders/42" };

        using var page = new Mounted(new RouterHost { Routes = routes, Redirects = redirects }, "#/old-orders");

        Assert.Equal("#/orders/42", Dom.CurrentHash());
        Assert.Equal("Order 42", TextOf(page.Heading()));
    }

    [Fact]
    public void ARedirectLoopStopsBeforeItHangs()
    {
        var routes = new[] { HomeRoute() };
        var redirects = new Dictionary<string, string> { ["/a"] = "/b", ["/b"] = "/a" };

        using var page = new Mounted(new RouterHost { Routes = routes, Redirects = redirects }, "#/a");

        Assert.Equal("No page matches this address.", TextOf(page.Find("p")));
    }

    [Fact]
    public void ALiteralRouteWinsOverAParameterRoute()
    {
        var routes = new[]
        {
            new RouteEntry("/orders/new", null, _ => builder =>
            {
                builder.OpenComponent<NewOrderPage>(0);
                builder.CloseComponent();
            }),
            OrderRoute(),
        };

        using var page = new Mounted(new RouterHost { Routes = routes }, "#/orders/new");

        Assert.Equal("New order", TextOf(page.Heading()));

        Dom.SetHash("#/orders/7");

        Assert.Equal("Order 7", TextOf(page.Heading()));
    }

    [Fact]
    public void TheRouterWrapsThePageInItsLayout()
    {
        string? layoutSeen = null;
        Func<string?, RenderFragment, RenderFragment> layouts = (name, body) =>
        {
            layoutSeen = name;
            return builder =>
            {
                builder.OpenComponent<TestLayout>(0);
                builder.AddComponentParameter(1, "Body", body);
                builder.CloseComponent();
            };
        };

        var route = new RouteEntry("/", "Main", _ => builder =>
        {
            builder.OpenComponent<HomePage>(0);
            builder.CloseComponent();
        });

        using var page = new Mounted(new RouterHost
        {
            Routes = new[] { route },
            Layouts = layouts,
        }, "#/");

        Assert.Equal("Main", layoutSeen);
        Assert.Equal("Header", TextOf(page.Find("header")));
        Assert.Contains("Home", TextOf(page.Find("main")));
        Assert.Equal("Footer", TextOf(page.Find("footer")));
    }

    [Fact]
    public void ALayoutRendersItsChromeAndNoBodyWhenBodyIsNull()
    {
        using var page = new Mounted(new LayoutHost(), "#/");

        Assert.Equal("Header", TextOf(page.Find("header")));
        Assert.Equal(string.Empty, TextOf(page.Find("main")));
        Assert.Equal("Footer", TextOf(page.Find("footer")));
    }

    [Fact]
    public void AHashChangeSwapsThePageAndDisposesTheOldOne()
    {
        HomePage.Made = 0;
        HomePage.Disposed = 0;

        var routes = new[] { HomeRoute(), NextRoute() };

        using var page = new Mounted(new RouterHost { Routes = routes }, "#/");

        Assert.Equal(1, HomePage.Made);
        Assert.Equal(0, HomePage.Disposed);
        Assert.Equal("Home", TextOf(page.Heading()));

        Dom.SetHash("#/next");

        Assert.Equal("Next", TextOf(page.Heading()));
        Assert.Equal(1, HomePage.Disposed);
    }

    [Fact]
    public void APlainAnchorHashKeepsTheCurrentPage()
    {
        HomePage.Made = 0;
        HomePage.Disposed = 0;

        using var page = new Mounted(new RouterHost { Routes = new[] { HomeRoute() } }, "#/");
        var heading = page.Heading();

        Dom.SetHash("#details");

        Assert.Equal("Home", TextOf(page.Heading()));
        Assert.Equal(1, HomePage.Made);
        Assert.Equal(0, HomePage.Disposed);
        Assert.Equal(0, heading.FocusCount);
    }

    [Fact]
    public void AnUnknownPathShowsTheNotFoundContent()
    {
        using (var page = new Mounted(new RouterHost
        {
            Routes = new[] { HomeRoute() },
            NotFound = builder =>
            {
                builder.OpenElement(0, "p");
                builder.AddContent(1, "Missing page");
                builder.CloseElement();
            },
        }, "#/nowhere"))
        {
            Assert.Equal("Missing page", TextOf(page.Find("p")));
        }

        using (var page = new Mounted(new RouterHost { Routes = new[] { HomeRoute() } }, "#/nowhere"))
        {
            Assert.Equal("No page matches this address.", TextOf(page.Find("p")));
        }
    }

    [Fact]
    public void AQueryChangeKeepsFocusAndScrollButANewRouteMovesThem()
    {
        var routes = new[] { HomeRoute(), OrderRoute(), NextRoute() };

        using var page = new Mounted(new RouterHost { Routes = routes }, "#/orders/42?sort=name");

        var heading = page.Heading();
        Assert.Equal("Order 42 by name", TextOf(heading));
        var scrolls = DomBackend.ScrollTops;

        Router.SetQuery("sort", "date");

        Assert.Equal("#/orders/42?sort=date", Dom.CurrentHash());
        Assert.Equal("Order 42 by date", TextOf(page.Heading()));
        Assert.Equal(0, heading.FocusCount);
        Assert.Equal(scrolls, DomBackend.ScrollTops);

        Router.SetQuery("sort", null);

        Assert.Equal("#/orders/42", Dom.CurrentHash());
        Assert.Equal("Order 42", TextOf(page.Heading()));
        Assert.Equal(0, heading.FocusCount);

        Router.Navigate("/next");

        Assert.Equal("Next", TextOf(page.Heading()));
        Assert.Equal(1, heading.FocusCount);
        Assert.Equal(scrolls + 1, DomBackend.ScrollTops);
    }

    [Fact]
    public void ARouteLinkSetsItsHrefAndActiveState()
    {
        var host = new LinksHost();
        host.Links.Add(new LinkSpec { Href = "/orders", Text = "Orders", ClassName = "extra" });
        host.Links.Add(new LinkSpec { Href = "/orders/42", Text = "Detail" });
        host.Links.Add(new LinkSpec { Href = "/orders", Text = "Orders menu", Match = RouteLinkMatch.Prefix, ActiveClass = "on" });
        host.Links.Add(new LinkSpec { Href = "/accounts", Text = "Accounts", Match = RouteLinkMatch.Prefix });

        using var page = new Mounted(host, "#/orders");

        var links = page.Links();
        Assert.Equal(4, links.Count);

        Assert.Equal("#/orders", links[0].Attributes["href"]);
        Assert.True(links[0].HasClass("md-route-link"));
        Assert.True(links[0].HasClass("md-route-link--active"));
        Assert.True(links[0].HasClass("extra"));
        Assert.Equal("page", links[0].Attributes["aria-current"]);
        Assert.Equal("Orders", TextOf(links[0]));

        Assert.Equal("#/orders/42", links[1].Attributes["href"]);
        Assert.False(links[1].HasClass("md-route-link--active"));
        Assert.False(links[1].Attributes.ContainsKey("aria-current"));

        Assert.True(links[2].HasClass("on"));
        Assert.Equal("page", links[2].Attributes["aria-current"]);

        Assert.False(links[3].HasClass("md-route-link--active"));
        Assert.False(links[3].Attributes.ContainsKey("aria-current"));
    }

    [Fact]
    public void ARouteLinkUpdatesItsActiveStateOnAHashChange()
    {
        var host = new LinksHost();
        host.Links.Add(new LinkSpec { Href = "/orders", Text = "Orders" });
        host.Links.Add(new LinkSpec { Href = "/orders", Text = "Orders menu", Match = RouteLinkMatch.Prefix });
        host.Links.Add(new LinkSpec { Href = "/accounts", Text = "Accounts", Match = RouteLinkMatch.Prefix });

        using var page = new Mounted(host, "#/orders");
        var links = page.Links();

        Assert.True(links[0].HasClass("md-route-link--active"));
        Assert.True(links[1].HasClass("md-route-link--active"));
        Assert.False(links[2].HasClass("md-route-link--active"));

        Dom.SetHash("#/accounts");

        Assert.False(links[0].HasClass("md-route-link--active"));
        Assert.False(links[1].HasClass("md-route-link--active"));
        Assert.True(links[2].HasClass("md-route-link--active"));
        Assert.Equal("page", links[2].Attributes["aria-current"]);
        Assert.False(links[0].Attributes.ContainsKey("aria-current"));

        Dom.SetHash("#/orders/42");

        Assert.False(links[0].HasClass("md-route-link--active"));
        Assert.True(links[1].HasClass("md-route-link--active"));
        Assert.False(links[2].HasClass("md-route-link--active"));
    }

    [Fact]
    public void ARouteLinkRendersItsContentAndKeepsTheQueryWhenAsked()
    {
        var host = new LinksHost();
        host.Links.Add(new LinkSpec
        {
            Href = "/orders",
            KeepQuery = true,
            ChildContent = builder =>
            {
                builder.OpenElement(0, "strong");
                builder.AddContent(1, "Orders child");
                builder.CloseElement();
            },
        });
        host.Links.Add(new LinkSpec { Href = "/search?q=dotnet", Text = "Search", KeepQuery = true });
        host.Links.Add(new LinkSpec { Href = "/home", Text = "Home" });

        using var page = new Mounted(host, "#/orders/42?sort=name&page=2");
        var links = page.Links();

        Assert.Equal("#/orders?sort=name&page=2", links[0].Attributes["href"]);
        Assert.Equal("Orders child", TextOf(page.Find("strong")));

        Assert.Equal("#/search?q=dotnet", links[1].Attributes["href"]);
        Assert.Equal("#/home", links[2].Attributes["href"]);
    }

    private static RouteEntry HomeRoute() => new("/", null, _ => builder =>
    {
        builder.OpenComponent<HomePage>(0);
        builder.CloseComponent();
    });

    private static RouteEntry OrderRoute() => new("/orders/{id}", null, values => builder =>
    {
        builder.OpenComponent<OrderPage>(0);
        builder.AddComponentParameter(1, "Id", values["id"]);
        builder.AddComponentParameter(2, "Sort", values.TryGetValue("sort", out var sort) ? sort : string.Empty);
        builder.CloseComponent();
    });

    private static RouteEntry OptionalOrderRoute() => new("/orders/{id?}", null, values => builder =>
    {
        builder.OpenComponent<OptionalOrderPage>(0);
        builder.SetKey("/orders/{id?}|" + (values.TryGetValue("id", out var key) ? key : string.Empty));
        if (values.TryGetValue("id", out var id)) builder.AddComponentParameter(1, "Id", id);
        builder.CloseComponent();
    });

    private static RouteEntry NextRoute() => new("/next", null, _ => builder =>
    {
        builder.OpenComponent<NextPage>(0);
        builder.CloseComponent();
    });

    private static RouteEntry SecretRoute() => new("/secret", null, _ => builder =>
    {
        builder.OpenComponent<SecretPage>(0);
        builder.CloseComponent();
    });

    private static RouteEntry AccountRoute() => new("/account", null, _ => builder =>
    {
        builder.OpenComponent<AccountPage>(0);
        builder.CloseComponent();
    });

    private static RouteEntry SignInRoute() => new("/sign-in", null, _ => builder =>
    {
        builder.OpenComponent<SignInPage>(0);
        builder.CloseComponent();
    });

    private static string TextOf(FakeElement element)
    {
        var text = new StringBuilder();
        Collect(element, text);
        return text.ToString();
    }

    private static void Collect(FakeElement element, StringBuilder text)
    {
        text.Append(element.Text);
        foreach (var child in element.Children) Collect(child, text);
    }

    /// <summary>A mounted page in memory. Dispose takes the page off the screen.</summary>
    private sealed class Mounted : IDisposable
    {
        private readonly PageRenderer _renderer;

        public Mounted(ComponentBase host, string hash)
        {
            DomBackend.Created.Clear();
            Dom.SetHash(hash);
            _renderer = new PageRenderer(host);
            _renderer.Mount("#app");
            Made = new List<FakeElement>(DomBackend.Created);
        }

        public List<FakeElement> Made { get; }

        public FakeElement Heading() => Find("h1");

        public FakeElement Find(string tag)
        {
            foreach (var item in Made)
            {
                if (item.Tag == tag && !item.Removed) return item;
            }

            throw new InvalidOperationException("No " + tag + " element on the page.");
        }

        public List<FakeElement> Links()
        {
            var links = new List<FakeElement>();
            foreach (var item in Made)
            {
                if (item.Tag == "a" && !item.Removed) links.Add(item);
            }

            return links;
        }

        public void Dispose()
        {
            _renderer.Dispose();
            Dom.SetHash(string.Empty);
        }
    }

    /// <summary>A page that shows the router with the tables the app would give it.</summary>
    private sealed class RouterHost : ComponentBase
    {
        public IReadOnlyList<RouteEntry> Routes { get; set; } = Array.Empty<RouteEntry>();

        public Func<string?, RenderFragment, RenderFragment>? Layouts { get; set; }

        public RenderFragment? NotFound { get; set; }

        public RenderFragment? Stopped { get; set; }

        public IReadOnlyDictionary<string, string>? Redirects { get; set; }

        public IReadOnlyList<NavigationGuard>? Guards { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<Router>(0);
            builder.AddComponentParameter(1, "Routes", Routes);
            if (Layouts is not null) builder.AddComponentParameter(2, "Layouts", Layouts);
            if (NotFound is not null) builder.AddComponentParameter(3, "NotFound", NotFound);
            if (Stopped is not null) builder.AddComponentParameter(4, "Stopped", Stopped);
            if (Redirects is not null) builder.AddComponentParameter(5, "Redirects", Redirects);
            if (Guards is not null) builder.AddComponentParameter(6, "Guards", Guards);
            builder.CloseComponent();
        }
    }

    /// <summary>A page that shows the layout base with a body, or with none.</summary>
    private sealed class LayoutHost : ComponentBase
    {
        public RenderFragment? Body { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<TestLayout>(0);
            if (Body is not null) builder.AddComponentParameter(1, "Body", Body);
            builder.CloseComponent();
        }
    }

    /// <summary>A page with a list of route links.</summary>
    private sealed class LinksHost : ComponentBase
    {
        public List<LinkSpec> Links { get; } = new();

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            for (var i = 0; i < Links.Count; i++)
            {
                var link = Links[i];
                var sequence = i * 10;
                builder.OpenComponent<RouteLink>(sequence);
                builder.AddComponentParameter(sequence + 1, "Href", link.Href);
                if (link.Text is not null) builder.AddComponentParameter(sequence + 2, "Text", link.Text);
                if (link.ChildContent is not null) builder.AddComponentParameter(sequence + 3, "ChildContent", link.ChildContent);
                if (link.ClassName is not null) builder.AddComponentParameter(sequence + 4, "ClassName", link.ClassName);
                if (link.ActiveClass is not null) builder.AddComponentParameter(sequence + 5, "ActiveClass", link.ActiveClass);
                if (link.Match != RouteLinkMatch.Exact) builder.AddComponentParameter(sequence + 6, "Match", link.Match);
                if (link.KeepQuery) builder.AddComponentParameter(sequence + 7, "KeepQuery", true);
                builder.CloseComponent();
            }
        }
    }

    private sealed class LinkSpec
    {
        public string? Href { get; set; }

        public string? Text { get; set; }

        public RenderFragment? ChildContent { get; set; }

        public string? ClassName { get; set; }

        public string? ActiveClass { get; set; }

        public RouteLinkMatch Match { get; set; } = RouteLinkMatch.Exact;

        public bool KeepQuery { get; set; }
    }

    /// <summary>A layout that shows its chrome around its body.</summary>
    private sealed class TestLayout : LayoutComponentBase
    {
        static TestLayout()
        {
            Typed.Setter<TestLayout>((layout, name, value) =>
            {
                if (name == "Body") { layout.Body = (RenderFragment?)value; return; }
                ComponentParameters.Missing(layout, name);
            });
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "header");
            builder.AddContent(1, "Header");
            builder.CloseElement();

            builder.OpenElement(2, "main");
            builder.AddContent(3, Body);
            builder.CloseElement();

            builder.OpenElement(4, "footer");
            builder.AddContent(5, "Footer");
            builder.CloseElement();
        }
    }

    private sealed class HomePage : ComponentBase, IDisposable
    {
        public static int Made;
        public static int Disposed;

        protected override void OnInitialized() => Made++;

        public void Dispose() => Disposed++;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "h1");
            builder.AddContent(1, "Home");
            builder.CloseElement();
        }
    }

    private sealed class OrderPage : ComponentBase
    {
        static OrderPage()
        {
            Typed.Setter<OrderPage>((page, name, value) =>
            {
                if (name == "Id") { page.Id = (string)value!; return; }
                if (name == "Sort") { page.Sort = (string)value!; return; }
                ComponentParameters.Missing(page, name);
            });
        }

        [Parameter]
        public string Id { get; set; } = string.Empty;

        [Parameter]
        public string Sort { get; set; } = string.Empty;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            var text = string.IsNullOrEmpty(Sort) ? "Order " + Id : "Order " + Id + " by " + Sort;

            builder.OpenElement(0, "h1");
            builder.AddContent(1, text);
            builder.CloseElement();
        }
    }

    private sealed class TicketPage : ComponentBase
    {
        static TicketPage()
        {
            Typed.Setter<TicketPage>((page, name, value) =>
            {
                if (name == "Id") { page.Id = (int)value!; return; }
                ComponentParameters.Missing(page, name);
            });
        }

        [Parameter]
        public int Id { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "h1");
            builder.AddContent(1, "Ticket " + Id);
            builder.CloseElement();
        }
    }

    private sealed class OptionalOrderPage : ComponentBase
    {
        static OptionalOrderPage()
        {
            Typed.Setter<OptionalOrderPage>((page, name, value) =>
            {
                if (name == "Id") { page.Id = (string)value!; return; }
                ComponentParameters.Missing(page, name);
            });
        }

        [Parameter]
        public string Id { get; set; } = string.Empty;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            var text = Id.Length == 0 ? "All orders" : "Order " + Id;
            builder.OpenElement(0, "h1");
            builder.AddContent(1, text);
            builder.CloseElement();
        }
    }

    private sealed class FilePage : ComponentBase
    {
        static FilePage()
        {
            Typed.Setter<FilePage>((page, name, value) =>
            {
                if (name == "Path") { page.Path = (string)value!; return; }
                ComponentParameters.Missing(page, name);
            });
        }

        [Parameter]
        public string Path { get; set; } = string.Empty;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "h1");
            builder.AddContent(1, "File " + Path);
            builder.CloseElement();
        }
    }

    private sealed class SecretPage : ComponentBase
    {
        public static int Made;

        protected override void OnInitialized() => Made++;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "h1");
            builder.AddContent(1, "Secret");
            builder.CloseElement();
        }
    }

    private sealed class AccountPage : ComponentBase
    {
        public static int Made;

        protected override void OnInitialized() => Made++;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "h1");
            builder.AddContent(1, "Account");
            builder.CloseElement();
        }
    }

    private sealed class SignInPage : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "h1");
            builder.AddContent(1, "Sign in");
            builder.CloseElement();
        }
    }

    private sealed class NewOrderPage : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "h1");
            builder.AddContent(1, "New order");
            builder.CloseElement();
        }
    }

    private sealed class NextPage : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "h1");
            builder.AddContent(1, "Next");
            builder.CloseElement();
        }
    }
}
