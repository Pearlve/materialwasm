using System;
using MaterialTests.Razor;
using Microsoft.AspNetCore.Components;

namespace MaterialTests;

/// <summary>
/// The .razor form state: the rules of a form and the form that runs them. Both
/// give the same IsValid, Errors and Reset as the C# FormModel.
/// </summary>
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
}
