using System;
using System.Collections.Generic;
using MaterialWasm;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;

namespace MaterialTests;

/// <summary>
/// A page that uses a copied .razor control needs three things from the renderer:
/// the child renders with the parameters the page gave it, the child keeps its
/// instance between paints, and a change handler reads the field text. A
/// parameter that no property takes must stop the build, not vanish.
/// </summary>
[Collection("session")]
public sealed class RendererTests
{
    [Fact]
    public void AChildComponentRendersWithItsParameters()
    {
        var nodes = new ComponentTree().Build(new Host());

        var span = Assert.IsType<ElementNode>(nodes[0]);
        Assert.Equal("span", span.Tag);

        var text = Assert.IsType<TextNode>(span.Children[0]);
        Assert.Equal("hello", text.Text);
    }

    [Fact]
    public void AChildComponentKeepsItsInstanceAcrossPaints()
    {
        Label.Made = 0;
        Label.Last = null;

        var tree = new ComponentTree();
        tree.Build(new Host());
        tree.Build(new Host());

        Assert.Equal(1, Label.Made);
        Assert.Equal(2, Label.Last!.Paints);
    }

    [Fact]
    public void AChangeHandlerGetsTheFieldText()
    {
        string? seen = null;
        var callback = EventCallback.Factory.Create<ChangeEventArgs>(
            this,
            (ChangeEventArgs args) => seen = args.Value?.ToString());

        Assert.True(callback.WantsText);

        callback.FireText("typed");

        Assert.Equal("typed", seen);
    }

    [Fact]
    public void AKeyHandlerGetsTheKey()
    {
        string? seen = null;
        var callback = EventCallback.Factory.Create<KeyboardEventArgs>(
            this,
            (KeyboardEventArgs args) => seen = args.Key);

        Assert.True(callback.WantsKey);

        callback.FireKey("Enter");

        Assert.Equal("Enter", seen);
    }

    [Fact]
    public void AToggleHandlerGetsTheOpenStateOfTheRow()
    {
        // A .razor row writes @ontoggle="Toggled". The renderer binds that event
        // and hands the handler the state the details element has now, so the
        // control reads the new state and never guesses it.
        var page = new ToggleHost();
        var made = MountPage(page);

        var details = made.Find(item => item.Tag == "details");
        Assert.NotNull(details);

        details!.Toggle(true);
        Assert.Equal("open", page.Last);

        details.Toggle(false);
        Assert.Equal("closed", page.Last);
    }

    [Fact]
    public void AControlThatLeavesThePageIsDisposedAndDropped()
    {
        // A gate or a view listens to the session for as long as it lives. When
        // the page stops rendering it, its clean-up must run once and the tree
        // must drop it, or the listener stays for the life of the app.
        Guest.Made = 0;
        Guest.Disposed = 0;

        var page = new GuestHost();
        DomBackend.Created.Clear();
        new PageRenderer(page).Mount("#app");

        Assert.Equal(1, Guest.Made);
        Assert.Equal(0, Guest.Disposed);

        page.Show = false;
        PageRenderer.PaintIfMounted();

        Assert.Equal(1, Guest.Disposed);

        // A second paint does not dispose it again.
        PageRenderer.PaintIfMounted();
        Assert.Equal(1, Guest.Disposed);

        // A return to the page makes a new instance, not the disposed one.
        page.Show = true;
        PageRenderer.PaintIfMounted();

        Assert.Equal(2, Guest.Made);
        Assert.Equal(1, Guest.Disposed);
    }

    [Fact]
    public void AnAuthorizeViewThatLeavesThePageStopsListeningToTheSession()
    {
        // The razor view listens to Session.Changed, so a sign-in shows at once.
        // When the page removes it, its Dispose must stop that listener, or a
        // dead view hears every sign-in for the life of the app. The test uses
        // the view of the package, not a stand-in.
        // The session is global, so no other test may leave a person in it.
        Session.SignOut();
        Policies.Clear();

        Assert.Empty(ListeningViews());

        var page = new ViewHost();
        DomBackend.Created.Clear();
        new PageRenderer(page).Mount("#app");

        var view = Assert.Single(ListeningViews());
        Assert.False(view.Allowed);

        // A second paint keeps the one listener, not two.
        PageRenderer.PaintIfMounted();
        Assert.Single(ListeningViews());

        page.Show = false;
        PageRenderer.PaintIfMounted();

        Assert.Empty(ListeningViews());

        // A paint with no view adds no listener.
        PageRenderer.PaintIfMounted();
        Assert.Empty(ListeningViews());

        // A return to the page makes a new view, and that one listens.
        page.Show = true;
        PageRenderer.PaintIfMounted();

        var again = Assert.Single(ListeningViews());
        Assert.NotSame(view, again);
    }

    /// <summary>The AuthorizeView controls that listen to the session now.</summary>
    private static List<MaterialTests.Razor.AuthorizeView> ListeningViews()
    {
        // The event keeps its listeners in one delegate. A view's handler points
        // at the view, so the list says which views are still on a page.
        var field = typeof(Session).GetField("Changed",
            System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);

        var views = new List<MaterialTests.Razor.AuthorizeView>();
        if (field?.GetValue(null) is not Action handlers) return views;

        foreach (var handler in handlers.GetInvocationList())
        {
            if (handler.Target is MaterialTests.Razor.AuthorizeView view) views.Add(view);
        }

        return views;
    }

    [Fact]
    public void AControlAndTheFirstControlItRendersKeepSeparateInstances()
    {
        // A shell and the control it renders first can take the same place in
        // the page. One key for both made each paint start both again, so they
        // lost their state. The page mounts once and paints twice.
        Wrapper.Made = 0;
        Inner.Made = 0;

        DomBackend.Created.Clear();
        new PageRenderer(new WrapperHost()).Mount("#app");
        PageRenderer.PaintIfMounted();

        Assert.Equal(1, Wrapper.Made);
        Assert.Equal(1, Inner.Made);
    }

    [Fact]
    public void AClickListenerCallsTheCallbackOfTheLatestPaint()
    {
        // A slot stays between paints, so a listener that kept the callback of
        // the first paint would act on a control that the page no longer shows.
        var page = new ChangingClickHost();
        var made = MountPage(page);

        var button = made.Find(item => item.Tag == "button");
        Assert.NotNull(button);

        page.Name = "second";
        PageRenderer.PaintIfMounted();

        button!.Click();

        Assert.Equal("second", ChangingClickHost.Last);
        Assert.Single(button.Clicks);
    }

    [Fact]
    public void AnElementThatLosesItsClickDropsTheListenerAndTheCallback()
    {
        // A control can show @onclick only while it can take a click, as a busy
        // button does. The fake back end keeps the listener and the callback of an
        // element in one list, so the list says whether both are still there.
        MaybeClickHost.Calls = 0;
        MaybeClickHost.Last = string.Empty;

        var page = new MaybeClickHost();
        var made = MountPage(page);

        var button = made.Find(item => item.Tag == "button");
        Assert.NotNull(button);
        Assert.Single(button!.Clicks);

        // The handler goes, so the listener and its callback go with it.
        page.Bound = false;
        PageRenderer.PaintIfMounted();

        Assert.Empty(button.Clicks);
        button.Click();
        Assert.Equal(0, MaybeClickHost.Calls);

        // A second paint with no handler adds nothing back.
        PageRenderer.PaintIfMounted();
        Assert.Empty(button.Clicks);

        // The handler stays, so one listener holds it, and a new paint adds no
        // second one to the element.
        page.Bound = true;
        PageRenderer.PaintIfMounted();
        PageRenderer.PaintIfMounted();

        Assert.Single(button.Clicks);
        button.Click();
        Assert.Equal(1, MaybeClickHost.Calls);

        // The listener that came back reads the callback of the latest paint, so
        // the callback of the old paint did not stay beside it.
        page.Name = "second";
        PageRenderer.PaintIfMounted();
        button.Click();

        Assert.Equal(1, button.Clicks.Count);
        Assert.Equal(2, MaybeClickHost.Calls);
        Assert.Equal("second", MaybeClickHost.Last);
    }

    [Fact]
    public void AClickHandlerDoesNotAskForText()
    {
        var callback = EventCallback.Factory.Create(this, () => { });

        Assert.False(callback.WantsText);
        Assert.False(callback.WantsKey);
    }

    [Fact]
    public void AnUnmatchedParameterGoesToTheAttributesProperty()
    {
        var nodes = new ComponentTree().Build(new TaggedHost());

        var span = Assert.IsType<ElementNode>(nodes[0]);
        var attribute = Assert.Single(span.Attributes);
        Assert.Equal("aria-label", attribute.Name);
        Assert.Equal("Save", attribute.Value);
    }

    [Fact]
    public void TwoUnmatchedParametersBothGoToTheAttributesProperty()
    {
        var nodes = new ComponentTree().Build(new TwoNamesHost());

        var span = Assert.IsType<ElementNode>(nodes[0]);
        Assert.Equal(2, span.Attributes.Count);
        Assert.Contains(span.Attributes, item => item.Name == "aria-label" && Equals(item.Value, "Save"));
        Assert.Contains(span.Attributes, item => item.Name == "data-kind" && Equals(item.Value, "primary"));
    }

    [Fact]
    public void AnUnknownParameterStopsTheBuildWhenTheControlTakesNoAttributes()
    {
        var error = Assert.Throws<InvalidOperationException>(() => new ComponentTree().Build(new WrongHost()));

        Assert.Contains("Label", error.Message);
        Assert.Contains("Nope", error.Message);
    }

    [Fact]
    public void AMarkupStringParameterReachesThePageAsMarkup()
    {
        var nodes = new ComponentTree().Build(new IconHost());

        var span = Assert.IsType<ElementNode>(nodes[0]);

        // The parameter is MarkupString?, so it arrives boxed. It must stay
        // markup: a TextNode here means the page shows the tags as text.
        var markup = Assert.IsType<MarkupNode>(span.Children[0]);

        var svg = Assert.IsType<ElementNode>(MarkupParser.Parse(markup.Markup)[0]);
        Assert.Equal("svg", svg.Tag);

        var path = Assert.IsType<ElementNode>(svg.Children[0]);
        Assert.Equal("path", path.Tag);
    }

    [Fact]
    public void AParametersSetStepRunsBeforeTheRender()
    {
        // A control that copies a parameter into its own state, such as a field's
        // value, reads it in OnParametersSet. The renderer must run that step
        // first, or the control paints the default it started with.
        Ordered.Steps.Clear();

        new ComponentTree().Build(new OrderedHost());

        // The setup step comes first, as it does in Blazor: a control that makes
        // its listener there needs it before the first paint.
        Assert.Equal(new[] { "initialized", "parameters", "render" }, Ordered.Steps);
    }

    [Fact]
    public void AnInitializedStepRunsOnceForEachControl()
    {
        // A control that listens in OnInitialized must not add a second listener
        // when it paints again. The renderer keeps the instance, so the step runs
        // one time for it.
        Ordered.Steps.Clear();

        var tree = new ComponentTree();
        var page = new OrderedHost();

        tree.Build(page);
        tree.Build(page);

        Assert.Equal(1, Ordered.Steps.FindAll(step => step == "initialized").Count);
    }

    [Fact]
    public void ASelectShowsTheOptionThePageChose()
    {
        // A browser drops a select's value when the options are not there yet, so
        // the renderer sets the value again after the options. Without that step
        // the page shows the first option, not the chosen one.
        var made = MountPage(new SelectHost());

        var select = made.Find(item => item.Tag == "select");
        Assert.NotNull(select);
        Assert.Equal(2, select!.Children.Count);
        Assert.Equal("Team", select.Value);
    }

    [Fact]
    public void APaintAskedForDuringAPaintIsDropped()
    {
        // A handler of a parameter change runs inside the paint, and the page's
        // tree for that pass is already built. The renderer drops the request, so
        // a page never paints from within a paint. A control that must show such
        // a change runs its handler after the paint, as the overlay does.
        var page = new AlwaysRepaintHost();

        MountPage(page);

        Assert.Equal(1, page.Paints);
    }

    /// <summary>
    /// Mounts a page and gives back the elements it made. The list of made
    /// elements belongs to this test, so a test that runs beside another one
    /// sees only its own.
    /// </summary>
    private static List<FakeElement> MountPage(ComponentBase page)
    {
        DomBackend.Created.Clear();
        new PageRenderer(page).Mount("#app");
        return new List<FakeElement>(DomBackend.Created);
    }

    [Fact]
    public void ABreakKeepsTheTextAfterIt()
    {
        // The Razor compiler writes <br> without a slash, so the parser has to
        // know it holds no children. Otherwise the text after it is lost.
        var p = Assert.IsType<ElementNode>(MarkupParser.Parse("<p>one<br>two</p>")[0]);

        Assert.Equal("p", p.Tag);
        Assert.Equal(3, p.Children.Count);

        Assert.Equal("one", Assert.IsType<TextNode>(p.Children[0]).Text);
        Assert.Equal("br", Assert.IsType<ElementNode>(p.Children[1]).Tag);
        Assert.Equal("two", Assert.IsType<TextNode>(p.Children[2]).Text);
    }

    /// <summary>A page that shows its guest only while Show is true.</summary>
    private sealed class GuestHost : ComponentBase
    {
        public bool Show { get; set; } = true;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            // A gate or a view sits under an element, as it does in a page. The
            // page renders it while it fills the element, not in Build.
            builder.OpenElement(0, "div");

            if (Show)
            {
                builder.OpenComponent<Guest>(1);
                builder.CloseComponent();
            }

            builder.CloseElement();
        }
    }

    private sealed class Guest : ComponentBase, IDisposable
    {
        public static int Made { get; set; }

        public static int Disposed { get; set; }

        protected override void OnInitialized() => Made++;

        public void Dispose() => Disposed++;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "span");
            builder.CloseElement();
        }
    }

    /// <summary>A page that shows the razor view only while Show is true.</summary>
    private sealed class ViewHost : ComponentBase
    {
        public bool Show { get; set; } = true;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            // The view sits under an element, as it does in a page.
            builder.OpenElement(0, "div");

            if (Show)
            {
                builder.OpenComponent<MaterialTests.Razor.AuthorizeView>(1);
                builder.AddAttribute(2, "Roles", "Admin");
                builder.AddAttribute(3, "ChildContent", (RenderFragment)(inner =>
                {
                    inner.OpenElement(0, "span");
                    inner.CloseElement();
                }));
                builder.CloseComponent();
            }

            builder.CloseElement();
        }
    }

    /// <summary>A page whose shell renders a wrapper in its first place.</summary>
    private sealed class WrapperHost : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<Shell>(0);
            builder.CloseComponent();
        }
    }

    /// <summary>A shell whose first rendered control is the wrapper.</summary>
    private sealed class Shell : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<Wrapper>(0);
            builder.AddAttribute(1, "Child", (RenderFragment)(inner =>
            {
                inner.OpenComponent<Inner>(0);
                inner.CloseComponent();
            }));
            builder.CloseComponent();
        }
    }

    private sealed class Wrapper : ComponentBase
    {
        static Wrapper()
        {
            Typed.Setter<Wrapper>((wrapper, name, value) =>
            {
                if (name == "Child") { wrapper.Child = (RenderFragment?)value; return; }
                ComponentParameters.Missing(wrapper, name);
            });
        }

        public static int Made { get; set; }

        [Parameter]
        public RenderFragment? Child { get; set; }

        protected override void OnInitialized() => Made++;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "section");
            builder.AddContent(1, Child);
            builder.CloseElement();
        }
    }

    private sealed class Inner : ComponentBase
    {
        public static int Made { get; set; }

        protected override void OnInitialized() => Made++;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "span");
            builder.CloseElement();
        }
    }

    /// <summary>A page whose click handler changes between paints.</summary>
    private sealed class ChangingClickHost : ComponentBase
    {
        public static string Last { get; set; } = string.Empty;

        public string Name { get; set; } = "first";

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            var name = Name;

            builder.OpenElement(0, "button");
            builder.AddAttribute(1, "onclick", EventCallback.Factory.Create(this, () => Last = name));
            builder.CloseElement();
        }
    }

    /// <summary>A page whose button shows its click handler only while Bound is true.</summary>
    private sealed class MaybeClickHost : ComponentBase
    {
        public static int Calls { get; set; }

        public static string Last { get; set; } = string.Empty;

        public bool Bound { get; set; } = true;

        public string Name { get; set; } = "first";

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            var name = Name;

            builder.OpenElement(0, "button");

            if (Bound)
            {
                builder.AddAttribute(1, "onclick", EventCallback.Factory.Create(this, () =>
                {
                    Calls++;
                    Last = name;
                }));
            }

            builder.CloseElement();
        }
    }

    /// <summary>A page whose row takes the toggle event, as @ontoggle does.</summary>
    private sealed class ToggleHost : ComponentBase
    {
        public string Last { get; private set; } = "none";

        public void Toggled(EventArgs args)
        {
            Last = args is ToggleEventArgs toggle && toggle.Open ? "open" : "closed";
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "details");
            builder.AddAttribute(1, "ontoggle", EventCallback.Factory.Create<EventArgs>(this, Toggled));
            builder.CloseElement();
        }
    }

    /// <summary>A control that notes the order of its two steps.</summary>
    private sealed class Ordered : ComponentBase
    {
        static Ordered()
        {
            Typed.Setter<Ordered>((ordered, name, value) =>
            {
                if (name == "Text") { ordered.Text = (string)value!; return; }
                ComponentParameters.Missing(ordered, name);
            });
        }

        public static readonly List<string> Steps = new();

        [Parameter]
        public string Text { get; set; } = string.Empty;

        protected override void OnInitialized() => Steps.Add("initialized");

        protected override void OnParametersSet() => Steps.Add("parameters");

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            Steps.Add("render");

            builder.OpenElement(0, "span");
            builder.AddContent(1, Text);
            builder.CloseElement();
        }
    }

    /// <summary>A page that uses the ordered control.</summary>
    private sealed class OrderedHost : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<Ordered>(0);
            builder.AddComponentParameter(1, "Text", "hello");
            builder.CloseComponent();
        }
    }

    /// <summary>A page with a select that has a chosen option.</summary>
    private sealed class SelectHost : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "select");
            builder.AddAttribute(1, "value", "Team");

            builder.OpenElement(2, "option");
            builder.AddAttribute(3, "value", "Starter");
            builder.AddContent(4, "Starter");
            builder.CloseElement();

            builder.OpenElement(5, "option");
            builder.AddAttribute(6, "value", "Team");
            builder.AddContent(7, "Team");
            builder.CloseElement();

            builder.CloseElement();
        }
    }

    /// <summary>A control that takes an icon as markup, as the copied ones do.</summary>
    private sealed class Icon : ComponentBase
    {
        static Icon()
        {
            Typed.Setter<Icon>((icon, name, value) =>
            {
                if (name == "Markup") { icon.Markup = (MarkupString?)value; return; }
                ComponentParameters.Missing(icon, name);
            });
        }

        [Parameter]
        public MarkupString? Markup { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "span");
            builder.AddContent(1, Markup);
            builder.CloseElement();
        }
    }

    /// <summary>A page that gives the control a nullable MarkupString.</summary>
    private sealed class IconHost : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<Icon>(0);
            builder.AddComponentParameter(1, "Markup",
                (MarkupString?)new MarkupString("<svg viewBox=\"0 0 24 24\"><path d=\"M0 0h24v24H0z\"/></svg>"));
            builder.CloseComponent();
        }
    }

    /// <summary>A control with one parameter, and a count of the paints it did.</summary>
    private sealed class Label : ComponentBase
    {
        static Label()
        {
            Typed.Setter<Label>((label, name, value) =>
            {
                if (name == "Text") { label.Text = (string)value!; return; }
                ComponentParameters.Missing(label, name);
            });
        }

        public static int Made;

        public static Label? Last;

        public Label()
        {
            Made++;
            Last = this;
        }

        [Parameter]
        public string Text { get; set; } = string.Empty;

        public int Paints { get; private set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            Paints++;

            builder.OpenElement(0, "span");
            builder.AddAttribute(1, "class", "label");
            builder.AddContent(2, Text);
            builder.CloseElement();
        }
    }

    /// <summary>A page that uses the control the way a copied .razor file does.</summary>
    private sealed class Host : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<Label>(0);
            builder.AddComponentParameter(1, "Text", "hello");
            builder.CloseComponent();
        }
    }

    /// <summary>A control that takes any other name as an attribute, as the copied ones do.</summary>
    private sealed class Tagged : ComponentBase
    {
        static Tagged()
        {
            Typed.Setter<Tagged>((tagged, name, value) =>
            {
                if (name == "Text") { tagged.Text = (string)value!; return; }
                ComponentParameters.Capture(tagged, tagged.Attributes, name, value, static (c, v) => c.Attributes = v);
            });
        }

        [Parameter]
        public string Text { get; set; } = string.Empty;

        [Parameter(CaptureUnmatchedValues = true)]
        public IReadOnlyDictionary<string, object>? Attributes { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "span");

            if (Attributes is not null)
            {
                foreach (var pair in Attributes) builder.AddAttribute(1, pair.Key, pair.Value);
            }

            builder.AddContent(2, Text);
            builder.CloseElement();
        }
    }

    /// <summary>A page that gives the control a name it does not know.</summary>
    private sealed class TaggedHost : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<Tagged>(0);
            builder.AddComponentParameter(1, "Text", "Save");
            builder.AddComponentParameter(2, "aria-label", "Save");
            builder.CloseComponent();
        }
    }

    /// <summary>A page that gives the control two names it does not know.</summary>
    private sealed class TwoNamesHost : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<Tagged>(0);
            builder.AddComponentParameter(1, "Text", "Save");
            builder.AddComponentParameter(2, "aria-label", "Save");
            builder.AddComponentParameter(3, "data-kind", "primary");
            builder.CloseComponent();
        }
    }

    /// <summary>A page whose child asks for a paint on every parameter step.</summary>
    private sealed class AlwaysRepaintHost : ComponentBase
    {
        public int Paints { get; private set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            Paints++;

            builder.OpenComponent<AlwaysRepaintChild>(0);
            builder.CloseComponent();
        }
    }

    /// <summary>A control that asks for a paint on every parameter step.</summary>
    private sealed class AlwaysRepaintChild : ComponentBase
    {
        protected override void OnParametersSet() => StateHasChanged();

        protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, "child");
    }

    /// <summary>A page with a parameter name that the control does not have.</summary>
    private sealed class WrongHost : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<Label>(0);
            builder.AddComponentParameter(1, "Nope", "x");
            builder.CloseComponent();
        }
    }
}
