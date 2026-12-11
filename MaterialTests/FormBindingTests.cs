using MaterialWasm;

namespace MaterialTests;

/// <summary>
/// A control binding writes into the control, takes the control's value back, and
/// stops when the control is removed.
/// </summary>
public sealed class FormBindingTests
{
    private static FakeElement Store(DomNode node) => (FakeElement)node.Handle;

    [Fact]
    public void TextFieldWritesBothWays()
    {
        var name = new Signal<string>("Ada");
        var field = new TextField("Name");

        Binding.Bind(name, field);

        var input = Store(field.Input);
        Assert.Equal("Ada", input.Value);

        input.Input("Grace");
        Assert.Equal("Grace", name.Value);

        name.Set("Lin");
        Assert.Equal("Lin", input.Value);
    }

    [Fact]
    public void SwitchWritesBothWays()
    {
        var open = new Signal<bool>(false);
        var toggle = new Switch("Dark mode");

        Binding.Bind(open, toggle);

        var input = Store(toggle.Input);
        Assert.False(input.Checked);

        input.Change(true);
        Assert.True(open.Value);

        open.Set(false);
        Assert.False(input.Checked);
    }

    [Fact]
    public void CheckboxWritesBothWays()
    {
        var agreed = new Signal<bool>(true);
        var box = new Checkbox("I agree");

        Binding.Bind(agreed, box);

        var input = Store(box.Input);
        Assert.True(input.Checked);

        input.Change(false);
        Assert.False(agreed.Value);

        agreed.Set(true);
        Assert.True(input.Checked);
    }

    [Fact]
    public void SliderWritesBothWays()
    {
        var radius = new Signal<int>(16);
        var slider = new Slider("Radius", 0, 28, 16);

        Binding.Bind(radius, slider);

        var input = Store(slider.Input);
        Assert.Equal("16", input.Value);

        input.Input("24");
        Assert.Equal(24, radius.Value);

        // The control clamps its own top value.
        radius.Set(100);
        Assert.Equal("28", input.Value);
    }

    [Fact]
    public void SelectFieldWritesBothWays()
    {
        var plan = new Signal<string>("Team");
        var select = new SelectField("Plan", new[] { "Starter", "Team", "Enterprise" }, "Team");

        Binding.Bind(plan, select);

        var element = Store(select.Select);
        Assert.Equal("Team", element.Value);

        element.Input("Enterprise");
        Assert.Equal("Enterprise", plan.Value);

        plan.Set("Starter");
        Assert.Equal("Starter", element.Value);
    }

    [Fact]
    public void RatingWritesBothWays()
    {
        var score = new Signal<int>(3);
        var rating = new Rating(3);

        Binding.Bind(score, rating);

        // The stars run high to low, so the first child is the five-star button.
        var root = Store(rating.Root);
        root.Children[0].Click();
        Assert.Equal(5, score.Value);

        score.Set(2);
        Assert.Equal(2, rating.Value);
        Assert.True(root.Children[3].HasClass("md-rating__star--on"));
        Assert.False(root.Children[2].HasClass("md-rating__star--on"));
    }

    [Fact]
    public void AControlBindingStopsWhenTheControlIsRemoved()
    {
        var open = new Signal<bool>(false);
        var toggle = new Switch("Dark mode");
        Binding.Bind(open, toggle);

        var input = Store(toggle.Input);
        toggle.Root.Remove();
        input.Change(true);

        Assert.False(open.Value);
    }
}
