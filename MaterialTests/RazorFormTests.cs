using System;
using MaterialTests.Data;
using MaterialTests.Razor;
using MaterialWasm;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace MaterialTests;

/// <summary>
/// The .razor form state: the rules of a form and the form that runs them. Both
/// give the same IsValid, Errors and Reset as the C# FormModel.
/// </summary>
[Collection("session")]
public sealed class RazorFormTests
{
    [Fact]
    public void RuleSetReportsIsValidErrorsAndHasErrors()
    {
        var email = string.Empty;
        var seats = 0d;
        var rules = new MaterialControl.RuleSet()
            .Field("Email", () => email,
                value => string.IsNullOrWhiteSpace(value as string) ? "An email is required." : null)
            .Field("Seats", () => seats,
                value => value is double count && count >= 1 ? null : "Seats must be 1 or more.");

        Assert.True(rules.IsValid);
        Assert.False(rules.HasErrors);
        Assert.Empty(rules.Errors);

        Assert.False(rules.Validate());
        Assert.False(rules.IsValid);
        Assert.True(rules.HasErrors);
        Assert.Equal(2, rules.Errors.Length);
        Assert.Contains("An email is required.", rules.Errors);
        Assert.Contains("Seats must be 1 or more.", rules.Errors);

        email = "ada@pearlve.dev";
        seats = 3;
        Assert.True(rules.Validate());
        Assert.True(rules.IsValid);
        Assert.False(rules.HasErrors);
        Assert.Empty(rules.Errors);

        email = string.Empty;
        Assert.False(rules.Validate());
        Assert.Same(rules, rules.Reset());
        Assert.True(rules.IsValid);
        Assert.False(rules.HasErrors);
        Assert.Empty(rules.Errors);
        Assert.Null(rules.Message("Email"));
    }

    [Fact]
    public void DataFormReportsTheStateOfItsRulesAndResets()
    {
        var email = string.Empty;
        var rules = new MaterialControl.RuleSet()
            .Field("Email", () => email,
                value => string.IsNullOrWhiteSpace(value as string) ? "An email is required." : null);
        var resets = 0;
        var form = new DataForm
        {
            Rules = rules,
            OnReset = EventCallback.Factory.Create(this, () => resets++),
        };

        Assert.True(form.IsValid);
        Assert.False(form.HasErrors);
        Assert.Empty(form.Errors);

        Assert.False(rules.Validate());
        Assert.False(form.IsValid);
        Assert.True(form.HasErrors);
        Assert.Equal(new[] { "An email is required." }, form.Errors);

        form.Reset();
        Assert.Equal(1, resets);
        Assert.True(form.IsValid);
        Assert.False(form.HasErrors);
        Assert.Empty(form.Errors);
        Assert.True(rules.IsValid);
        Assert.Null(rules.Message("Email"));
    }

    [Fact]
    public void AComponentReferenceCaptureGivesThePageTheFormInstance()
    {
        var page = new FormRefHost();
        var tree = new ComponentTree();

        tree.Build(page);
        Assert.NotNull(page.Form);
        Assert.Same(page.Form, page.Form);

        var first = page.Form;
        tree.Build(page);
        Assert.Same(first, page.Form);

        var resets = 0;
        page.Form!.OnReset = EventCallback.Factory.Create(this, () => resets++);
        page.Form.Reset();
        Assert.Equal(1, resets);
    }

    [Fact]
    public void AnElementReferenceGivesThePageTheDomNode()
    {
        DomBackend.Created.Clear();
        var page = new ElementRefPage();
        new PageRenderer(page).Mount("#app");

        var paragraph = DomBackend.Created.Find(item => item.Tag == "p");
        Assert.NotNull(paragraph);
        Assert.True(paragraph!.HasClass("md-note"));

        Assert.Equal("read", page.Read());
        Assert.Equal("true", paragraph.Attributes["data-read"]);

        PageRenderer.PaintIfMounted();
        Assert.Equal("read", page.Read());
    }

    [Fact]
    public void ADataFormWithNoRulesIsValidAndStillResets()
    {
        var resets = 0;
        var form = new DataForm
        {
            OnReset = EventCallback.Factory.Create(this, () => resets++),
        };

        Assert.True(form.IsValid);
        Assert.False(form.HasErrors);
        Assert.Empty(form.Errors);

        form.Reset();
        Assert.Equal(1, resets);
        Assert.True(form.IsValid);
    }

    /// <summary>A page that holds its form with @ref, as the Razor compiler writes it.</summary>
    private sealed class FormRefHost : ComponentBase
    {
        public DataForm? Form { get; private set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<DataForm>(0);
            builder.AddComponentReferenceCapture(1, value => Form = (DataForm)value);
            builder.CloseComponent();
        }
    }
}
