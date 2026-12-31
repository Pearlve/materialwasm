using System.Collections.Generic;
using System.Linq;
using MaterialWasm;
using Microsoft.AspNetCore.Components;

namespace MaterialTests;

/// <summary>
/// The Fieldset control on both paths: a native fieldset with a legend and a
/// body that groups its children, with the shared size class.
/// </summary>
[Collection("session")]
public sealed class FieldsetTests
{
    [Fact]
    public void CSharpFieldsetGroupsContentWithALegend()
    {
        var group = new Fieldset("Notifications", "extra")
            .Add(Dom.Paragraph("md-text", "First"))
            .Add(Dom.Paragraph("md-text", "Second"));

        var root = (FakeElement)group.Root.Handle;
        var legend = root.Children[0];
        var body = root.Children[1];

        Assert.Equal("fieldset", root.Tag);
        Assert.True(HasClass(root, "md-fieldset"));
        Assert.True(HasClass(root, "extra"));
        Assert.Equal("legend", legend.Tag);
        Assert.True(legend.HasClass("md-fieldset__legend"));
        Assert.Equal("Notifications", legend.Text);
        Assert.Equal("div", body.Tag);
        Assert.True(body.HasClass("md-fieldset__body"));
        Assert.Equal(new[] { "First", "Second" }, body.Children.Select(child => child.Text).ToArray());

        group.Size(ControlSize.Large);

        Assert.True(HasClass(root, "md-size--large"));

        static bool HasClass(FakeElement element, string name) =>
            element.Classes.Any(classes => classes.Split(' ').Contains(name));
    }

    [Fact]
    public void RazorFieldsetGroupsContentWithALegend()
    {
        var group = new MaterialTests.Razor.Fieldset
        {
            Legend = "Notifications",
            ClassName = "extra",
            Size = ControlSize.Large,
            ChildContent = builder =>
            {
                builder.OpenElement(0, "p");
                builder.AddContent(1, "Inside");
                builder.CloseElement();
            },
        };

        DomBackend.Created.Clear();
        new PageRenderer(group).Mount("#app");

        var root = DomBackend.Created.Find(item => item.Tag == "fieldset")!;
        var legend = root.Children.First(child => child.Tag == "legend");
        var body = root.Children.First(child => child.Tag == "div");

        Assert.True(root.HasClass("md-fieldset"));
        Assert.True(root.HasClass("extra"));
        Assert.True(root.HasClass("md-size--large"));
        Assert.True(legend.HasClass("md-fieldset__legend"));
        Assert.Equal("Notifications", legend.Text);
        Assert.True(body.HasClass("md-fieldset__body"));
        Assert.Contains(body.Children, child => child.Tag == "p" && child.Text == "Inside");
    }
}
