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

        Assert.Equal(new[] { "parameters", "render" }, Ordered.Steps);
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
    public void AHandlerThatAsksForAPaintDuringAPaintGetsOneMore()
    {
        // A control runs a page handler from its parameter step, which is inside
        // the paint, so the page's tree for that pass is already built. The
        // renderer must paint once more, or the page shows the value it had
        // before the handler ran.
        var page = new RepaintHost();

        MountPage(page);

        Assert.Equal(2, page.Paints);
        Assert.Equal(1, page.Closed);
    }

    [Fact]
    public void AHandlerThatAlwaysAsksForAPaintStopsAfterTwoMore()
    {
        // The extra paint is capped, so a page that always changes cannot paint
        // for ever.
        var page = new AlwaysRepaintHost();

        MountPage(page);

        Assert.Equal(3, page.Paints);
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
        public static readonly List<string> Steps = new();

        [Parameter]
        public string Text { get; set; } = string.Empty;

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

    /// <summary>A page whose child asks for a paint once, from its parameter step.</summary>
    private sealed class RepaintHost : ComponentBase
    {
        public int Paints { get; private set; }

        public int Closed { get; private set; }

        public void ClosedOnce() => Closed++;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            Paints++;

            builder.OpenComponent<RepaintChild>(0);
            builder.AddComponentParameter(1, "OnClose", EventCallback.Factory.Create(this, ClosedOnce));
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

    /// <summary>A control that runs the page's handler once, then asks for a paint.</summary>
    private sealed class RepaintChild : ComponentBase
    {
        [Parameter]
        public EventCallback OnClose { get; set; }

        private bool _asked;

        protected override void OnParametersSet()
        {
            if (_asked) return;

            _asked = true;
            _ = OnClose.InvokeAsync();
            StateHasChanged();
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, "child");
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
