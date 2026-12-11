using System;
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
    public void AClickHandlerDoesNotAskForText()
    {
        var callback = EventCallback.Factory.Create(this, () => { });

        Assert.False(callback.WantsText);
    }

    [Fact]
    public void AnUnknownParameterStopsTheBuild()
    {
        var error = Assert.Throws<InvalidOperationException>(() => new ComponentTree().Build(new WrongHost()));

        Assert.Contains("Label", error.Message);
        Assert.Contains("Nope", error.Message);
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
