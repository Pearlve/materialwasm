using System;
using System.Collections.Generic;
using System.Text;
using MaterialWasm;

namespace MaterialTests;

/// <summary>
/// The session, the view that shows one part to one person, the card that signs
/// a person in, and the token. The test back end answers the requests of the
/// page, so a test reads what the page sent and says what the API says.
/// </summary>
[Collection("session")]
public sealed class AuthTests
{
    public AuthTests()
    {
        // Every test starts with a guest, an address and no answer.
        Session.SignOut();
        Policies.Clear();
        AuthApi.BaseUrl = "https://api.example";
        AuthApi.UseCookie();
        AuthApi.Send = SendWithFetch;
        DomBackend.Fetches.Clear();
        DomBackend.Answer = null;
    }

    private static void SendWithFetch(AuthRequest request, Action<AuthAnswer> done) =>
        Dom.Fetch(request.Method, request.Url, request.Body, request.Cookie, request.Token,
            (status, body) => done(new AuthAnswer { Status = status, Body = body }));

    private static FakeElement Element(DomNode node) => (FakeElement)node.Handle;

    /// <summary>The text of one part of a token, in the form a token writes it.</summary>
    private static string Base64Url(string text) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static void Type(SignInCard card, string email, string password)
    {
        card.Email(email);
        Element(card.PasswordInput).Value = password;
    }

    [Fact]
    public void APanelIsHiddenForAGuestAndShownAfterSignIn()
    {
        DomBackend.Answer = call => call.Url.EndsWith("/auth/login", StringComparison.Ordinal)
            ? (200, "{\"id\":\"u1\",\"name\":\"Ada\",\"roles\":[\"Admin\"]}")
            : (401, string.Empty);

        var panel = Dom.Div("md-panel");
        var view = new AuthorizeView();
        view.Add(panel);

        Assert.False(view.Allowed);
        Assert.Empty(Element(view.Root).Children);
        Assert.False(Session.IsAuthenticated);

        var card = new SignInCard("Sign in");
        Type(card, "ada@example.com", "s3cret");
        card.Submit();

        // The API said yes, so the panel shows, with no page handler at all.
        Assert.True(Session.IsAuthenticated);
        Assert.Equal("Ada", Session.Current!.Name);
        Assert.Equal("Admin", Session.Roles[0]);
        Assert.True(view.Allowed);
        Assert.Single(Element(view.Root).Children);
        Assert.Same(panel.Handle, Element(view.Root).Children[0]);

        // The call carried the cookie of the page, and no token.
        var call = DomBackend.Fetches[0];
        Assert.Equal("POST", call.Method);
        Assert.Equal("https://api.example/auth/login", call.Url);
        Assert.True(call.Cookie);
        Assert.Null(call.Token);
        Assert.Contains("ada@example.com", call.Body);
        Assert.DoesNotContain("s3cret", call.Url);
    }

    [Fact]
    public void ARoleGateShowsTheOtherPartToAPersonInAnotherRole()
    {
        Session.SignIn(new User("Ada", "u1", new[] { "User" }));

        var allowed = Dom.Div("md-allowed");
        var denied = Dom.Div("md-denied");
        var view = new AuthorizeView().Roles("Admin").Add(allowed).NotAuthorized(denied);

        Assert.False(view.Allowed);
        Assert.Single(Element(view.Root).Children);
        Assert.True(Element(view.Root).Children[0].HasClass("md-denied"));

        // A second sign-in changes the part that shows, with no other call.
        Session.SignIn(new User("Grace", "u2", new[] { "Admin", "User" }));

        Assert.True(view.Allowed);
        Assert.Single(Element(view.Root).Children);
        Assert.True(Element(view.Root).Children[0].HasClass("md-allowed"));
    }

    [Fact]
    public void APolicyDecidesWhatTheViewShows()
    {
        Policies.Add("admin.only", user => user is not null && user.InRole("Admin"));

        Session.SignIn(new User("Ada", "u1", new[] { "User" }));
        var view = new AuthorizeView().Policy("admin.only").Add(Dom.Div("md-admin"));

        Assert.False(view.Allowed);

        Session.SignIn(new User("Grace", "u2", new[] { "Admin" }));
        Assert.True(view.Allowed);

        // A name that no rule holds says no, so a wrong name shows less.
        Assert.False(Policies.Fits("nobody.knows", Session.Current));
    }

    [Fact]
    public void ATokenNamesThePersonAndTheRoles()
    {
        var payload = Base64Url("{\"sub\":\"42\",\"name\":\"Ada\",\"role\":[\"Admin\",\"User\"],\"exp\":4102444800}");
        var token = "header." + payload + ".signature";

        Assert.True(Session.SignInToken(token));

        Assert.Equal("Ada", Session.Current!.Name);
        Assert.Equal("42", Session.Current.Id);

        // The case of a role is no matter, as the API checks it.
        Assert.True(Session.InRole("admin"));
        Assert.Equal("Bearer " + token, Session.Authorization);
        Assert.NotNull(Session.Expires);
        Assert.False(Session.EndsSoon());
    }

    [Fact]
    public void ABrokenTokenSignsNobodyIn()
    {
        Assert.False(Session.SignInToken("not-a-token"));
        Assert.False(Session.SignInToken(string.Empty));
        Assert.False(Session.SignInToken(null));

        Assert.False(Session.IsAuthenticated);
        Assert.Null(Session.Authorization);
    }

    [Fact]
    public void AUserAnswerSignsInAndTheCookieGoesWithTheCall()
    {
        DomBackend.Answer = call => call.Url.EndsWith("/auth/me", StringComparison.Ordinal)
            ? (200, "{\"id\":\"u9\",\"name\":\"Grace\",\"roles\":[\"Admin\"]}")
            : (204, string.Empty);

        var card = new SignInCard();
        Type(card, "grace@example.com", "s3cret");

        // The API answers the sign-in with nothing, so the page asks who it is.
        card.Submit();

        Assert.Equal(2, DomBackend.Fetches.Count);
        Assert.EndsWith("/auth/me", DomBackend.Fetches[1].Url, StringComparison.Ordinal);
        Assert.True(DomBackend.Fetches[1].Cookie);
        Assert.Equal("Grace", Session.Current!.Name);
        Assert.True(card.Error is null);
    }

    [Fact]
    public void ATokenModeAppSendsTheHeaderAndNoCookie()
    {
        AuthApi.UseToken();

        var payload = Base64Url("{\"sub\":\"7\",\"name\":\"Grace\",\"roles\":\"Admin\"}");
        var token = "h." + payload + ".s";
        Assert.True(Session.SignInToken(token));

        DomBackend.Answer = call => (200, "{\"sub\":\"7\",\"name\":\"Grace\",\"roles\":\"Admin\"}");
        DomBackend.Fetches.Clear();

        AuthApi.Me();

        var call = DomBackend.Fetches[0];
        Assert.False(call.Cookie);
        Assert.Equal("Bearer " + token, call.Token);
    }

    [Fact]
    public void TheCardSaysWhenTheApiSaysNo()
    {
        DomBackend.Answer = call => (401, string.Empty);

        var card = new SignInCard();
        var shown = new List<string>();
        card.OnError(shown.Add);
        Type(card, "ada@example.com", "wrong");

        card.Submit();

        Assert.False(Session.IsAuthenticated);
        Assert.Equal("The email or the password is not right.", card.Error);
        Assert.Single(shown);
        Assert.False(card.Busy);
    }

    [Fact]
    public void TheCardAsksForBothFieldsFirst()
    {
        var card = new SignInCard();

        card.Submit();

        Assert.Equal("Enter your email and your password.", card.Error);
        Assert.Empty(DomBackend.Fetches);
    }

    [Fact]
    public void SigningOutHidesThePanelAgain()
    {
        DomBackend.Answer = call => (200, "{\"id\":\"u1\",\"name\":\"Ada\",\"roles\":[\"Admin\"]}");

        var view = new AuthorizeView().Add(Dom.Div("md-panel"));
        var card = new SignInCard();
        Type(card, "ada@example.com", "s3cret");
        card.Submit();

        Assert.True(view.Allowed);

        Session.SignOut();

        Assert.False(view.Allowed);
        Assert.Empty(Element(view.Root).Children);
    }

    [Fact]
    public void ADisposedViewLetsGoOfTheListenerAndThePage()
    {
        var panel = Dom.Div("md-panel");
        var view = new AuthorizeView().Add(panel);

        Session.SignIn(new User("Ada", "u1", new[] { "Admin" }));
        Assert.True(view.Allowed);

        view.Dispose();

        // The root left the page, and the part it showed went with it.
        Assert.True(Element(view.Root).Removed);
        Assert.Null(Element(panel).Parent);

        // A sign-out after Dispose does not reach the view, so it keeps what it
        // showed; a view still listening would have gone back to the guest.
        Session.SignOut();
        Assert.True(view.Allowed);
        Assert.True(Element(view.Root).Removed);
    }

    [Fact]
    public void TheGateShowsTheLoginCardToAGuestAndThePageAfterSignIn()
    {
        DomBackend.Answer = call => call.Url.EndsWith("/auth/login", StringComparison.Ordinal)
            ? (200, "{\"id\":\"u1\",\"name\":\"Ada\",\"roles\":[\"Admin\"]}")
            : (401, string.Empty);

        var page = Dom.Div("md-page");
        var gate = new PageGate().Add(page);

        // A guest sees the sign-in card and nothing of the page.
        Assert.False(gate.Open);
        Assert.Single(Element(gate.Root).Children);
        Assert.True(Element(gate.Root).Children[0].HasClass("md-signin"));

        var card = new SignInCard();
        Type(card, "ada@example.com", "s3cret");
        card.Submit();

        // The same sign-in that fills the session opens the gate.
        Assert.True(gate.Open);
        Assert.Single(Element(gate.Root).Children);
        Assert.Same(page.Handle, Element(gate.Root).Children[0]);

        gate.Remove();
    }

    [Fact]
    public void A401FromTheApiReturnsTheGateToTheLogin()
    {
        Session.SignIn(new User("Ada", "u1", new[] { "Admin" }));

        var page = Dom.Div("md-page");
        var gate = new PageGate().Add(page);
        Assert.True(gate.Open);
        Assert.Same(page.Handle, Element(gate.Root).Children[0]);

        // The session ended in the API, so the next call comes back a 401.
        DomBackend.Answer = call => (401, string.Empty);
        AuthApi.Me();

        Assert.False(Session.IsAuthenticated);
        Assert.False(gate.Open);
        Assert.Single(Element(gate.Root).Children);
        Assert.True(Element(gate.Root).Children[0].HasClass("md-signin"));

        // A gate that leaves the page stops listening to the session.
        gate.Remove();
        Session.SignIn(new User("Grace", "u2", new[] { "Admin" }));
        Assert.False(gate.Open);
    }

    [Fact]
    public void ADisposedGateLetsGoOfTheListenerAndThePage()
    {
        var page = Dom.Div("md-page");
        var gate = new PageGate().Add(page);

        Session.SignIn(new User("Ada", "u1", new[] { "Admin" }));
        Assert.True(gate.Open);

        gate.Dispose();

        // The root left the page, and the page it showed went with it.
        Assert.True(Element(gate.Root).Removed);
        Assert.Null(Element(page).Parent);

        // A sign-out after Dispose does not reach the gate, so it keeps its
        // state; a gate still listening would have closed and shown the card.
        Session.SignOut();
        Assert.True(gate.Open);
        Assert.True(Element(gate.Root).Removed);
    }

    [Fact]
    public void TheSignInCardTakesExtraControlsOfThePage()
    {
        var gate = new PageGate().Add(Dom.Div("md-page"));
        var passkey = new Button("Use a passkey", ButtonVariant.Outlined, () => { });

        gate.Card.Extras.Add(passkey.Root);

        // The page adds a second way in to the card a guest sees, so it needs no
        // screen of its own. The card stays the same, and the extra sits in its
        // own slot under the two fields.
        Assert.Same(passkey.Root.Handle, Element(gate.Card.Extras).Children[0]);
        Assert.Contains(Element(gate.Root).Children, child => child.HasClass("md-signin"));

        gate.Remove();
    }

    [Fact]
    public void ARefusedAnswerEndsTheSessionAndAGoodOneKeepsIt()
    {
        Session.SignIn(new User("Ada", "u1", new[] { "Admin" }));

        Assert.False(AuthApi.Refused(new AuthAnswer { Status = 200 }));
        Assert.True(Session.IsAuthenticated);

        Assert.True(AuthApi.Refused(new AuthAnswer { Status = 403 }));
        Assert.False(Session.IsAuthenticated);
    }
}
