using System;
using System.Collections.Generic;
using System.Linq;
using MaterialWasm;
using Microsoft.AspNetCore.Components;

namespace MaterialTests;

/// <summary>
/// The multi-select SelectField and Autocomplete on both paths: ordered picks,
/// chips, limits, callbacks, keyboard use, ARIA state, disabled state, and the
/// required rule of the C# validation provider.
/// </summary>
[Collection("session")]
public sealed class MultiSelectTests
{
    [Fact]
    public void CSharpSelectFieldMultiShowsChipsAndReportsOrderedPicks()
    {
        var calls = new List<string[]>();
        var field = new SelectField("Environments", new[] { "Dev", "Staging", "Prod" })
            .Multi()
            .SetValues(new[] { "Dev", "Dev", "Unknown" })
            .OnSelectionChanged(values => calls.Add(values.ToArray()));

        var root = Element(field.Root);
        var trigger = Find(root, "md-select__trigger")!;

        Assert.True(root.HasClass("md-field--multi"));
        Assert.Equal("combobox", trigger.Attributes["role"]);
        Assert.Equal("listbox", trigger.Attributes["aria-haspopup"]);
        Assert.Equal("false", trigger.Attributes["aria-expanded"]);
        Assert.NotNull(trigger.Attributes["aria-controls"]);
        Assert.Equal(new[] { "Dev" }, field.Values);
        Assert.Empty(calls);

        var panel = Find(root, "md-combo__panel")!;
        Assert.Equal("listbox", panel.Attributes["role"]);
        Assert.Equal("true", panel.Attributes["aria-multiselectable"]);
        Assert.Equal(3, All(root, "md-combo__item").Count());
        Assert.Equal("true", Option(root, "Dev").Attributes["aria-selected"]);
        Assert.Equal("false", Option(root, "Staging").Attributes["aria-selected"]);

        trigger.Click();

        Assert.True(root.HasClass("md-combo--open"));
        Assert.Equal("true", trigger.Attributes["aria-expanded"]);
        Assert.Single(All(root, "md-chip"));

        Option(root, "Staging").Click();

        Assert.Equal(new[] { "Dev", "Staging" }, field.Values);
        Assert.Single(calls);
        Assert.Equal(new[] { "Dev", "Staging" }, calls[0]);
        Assert.Equal("true", Option(root, "Staging").Attributes["aria-selected"]);
        Assert.Equal(2, All(root, "md-chip").Count());
        Assert.Equal("2 selected", Find(root, "md-combo__status")!.Text);

        var remove = All(root, "md-chip__remove").First();
        Assert.Equal("Remove Dev", remove.Attributes["aria-label"]);
        remove.Click();

        Assert.Equal(new[] { "Staging" }, field.Values);
        Assert.Equal(2, calls.Count);
        Assert.Equal(new[] { "Staging" }, calls[1]);
        Assert.Single(All(root, "md-chip"));
        Assert.Equal("1 selected", Find(root, "md-combo__status")!.Text);
        Assert.Equal(1, trigger.FocusCount);

        Option(root, "Staging").Click();
        Assert.Empty(field.Values);
        Assert.Equal(3, calls.Count);
        Assert.Empty(All(root, "md-chip"));
    }

    [Fact]
    public void CSharpSelectFieldMultiUsesKeyboardAndStopsWhenDisabled()
    {
        var field = new SelectField("Environments", new[] { "Dev", "Staging", "Prod" }).Multi();
        var root = Element(field.Root);
        var trigger = Find(root, "md-select__trigger")!;

        trigger.Key("ArrowDown");

        Assert.True(root.HasClass("md-combo--open"));
        Assert.Equal("true", trigger.Attributes["aria-expanded"]);
        Assert.Equal(Option(root, "Dev").Attributes["id"], trigger.Attributes["aria-activedescendant"]);

        trigger.Key("ArrowDown");
        Assert.Equal(Option(root, "Staging").Attributes["id"], trigger.Attributes["aria-activedescendant"]);

        trigger.Key("Enter");
        Assert.Equal(new[] { "Staging" }, field.Values);
        Assert.Equal("true", Option(root, "Staging").Attributes["aria-selected"]);

        trigger.Key("Escape");
        Assert.False(root.HasClass("md-combo--open"));
        Assert.Equal("false", trigger.Attributes["aria-expanded"]);

        field.Disabled();
        Assert.True(root.HasClass("md-field--disabled"));
        Assert.False(trigger.Disabled);
        Assert.Equal("true", trigger.Attributes["aria-disabled"]);
        Assert.True(Option(root, "Dev").Disabled);
        Assert.True(Find(root, "md-chip__remove")!.Disabled);

        trigger.Click();
        trigger.Key("ArrowDown");
        trigger.Key("Enter");
        Option(root, "Dev").Click();
        Assert.Equal(new[] { "Staging" }, field.Values);
        Assert.False(root.HasClass("md-combo--open"));

        field.Disabled(false);
        Assert.False(root.HasClass("md-field--disabled"));
        Assert.False(trigger.Disabled);
        Assert.False(trigger.Attributes.ContainsKey("aria-disabled"));
    }

    [Fact]
    public void CSharpSelectFieldMultiRequiredRuleClearsOnPick()
    {
        var form = new MaterialForm();
        var field = new SelectField("Environments", new[] { "Dev", "Staging" }).Multi().Required();
        form.Add(field.Root);
        var rules = new ValidationProvider(form).Required(field);

        var root = Element(field.Root);
        var trigger = Find(root, "md-select__trigger")!;
        Assert.True(root.HasClass("md-field--required"));
        Assert.Equal("true", trigger.Attributes["aria-required"]);

        Assert.False(rules.Validate());
        var error = Find(root, "md-field__support--error");
        Assert.NotNull(error);
        Assert.Equal("Choose an option.", error!.Text);
        Assert.Equal("true", trigger.Attributes["aria-invalid"]);
        Assert.Equal(1, trigger.FocusCount);

        Option(root, "Dev").Click();

        Assert.Equal(new[] { "Dev" }, field.Values);
        Assert.Null(Find(root, "md-field__support--error"));
        Assert.True(rules.Validate());
    }

    [Fact]
    public void CSharpAutocompleteMultiKeepsPicksInOrderAndHonorsTheLimit()
    {
        var legacy = new List<string>();
        var calls = new List<string[]>();
        var combo = new Autocomplete("Reviewers", new[] { "Ada", "Grace", "Linus", "Margaret" },
                value => legacy.Add(value))
            .Multi(2)
            .OnSelectionChanged(values => calls.Add(values.ToArray()))
            .SetValues(new[] { "Ada", "Ada", "Unknown" });

        var root = Element(combo.Root);
        var input = Find(root, "md-field__input")!;

        Assert.Equal("combobox", input.Attributes["role"]);
        Assert.Equal("list", input.Attributes["aria-autocomplete"]);
        Assert.Equal("listbox", input.Attributes["aria-haspopup"]);
        Assert.Equal("false", input.Attributes["aria-expanded"]);
        Assert.NotNull(input.Attributes["aria-controls"]);
        Assert.Equal("listbox", Find(root, "md-combo__panel")!.Attributes["role"]);
        Assert.Equal("true", Find(root, "md-combo__panel")!.Attributes["aria-multiselectable"]);
        Assert.Equal(new[] { "Ada" }, combo.Values);
        Assert.Empty(calls);
        Assert.Empty(legacy);

        input.Input("a");
        input.Key("ArrowDown");
        Assert.NotNull(input.Attributes["aria-activedescendant"]);
        input.Key("Enter");

        Assert.Equal(new[] { "Ada", "Grace" }, combo.Values);
        Assert.Equal(new[] { "Ada", "Grace" }, calls[0]);
        Assert.Equal("Ada, Grace", legacy[0]);
        Assert.Equal("Ada, Grace", combo.Value);
        Assert.Equal("2 selected", Find(root, "md-combo__status")!.Text);
        Assert.Equal(2, All(root, "md-chip").Count());

        // A third pick is ignored, both from the list and from a direct choice.
        input.Input("Lin");
        var linus = Option(root, "Linus");
        linus.Click();
        Assert.Equal(new[] { "Ada", "Grace" }, combo.Values);
        Assert.Single(calls);

        combo.Value = "Ada, Grace";
        Assert.Equal(new[] { "Ada", "Grace" }, combo.Values);
        Assert.Single(calls);
        Assert.Equal(new[] { "Ada", "Grace" }, legacy.Count == 1 ? legacy[0].Split(", ") : Array.Empty<string>());

        input.Input(string.Empty);
        input.Key("Backspace");

        Assert.Equal(new[] { "Ada" }, combo.Values);
        Assert.Equal(2, calls.Count);
        Assert.Equal("Ada", calls[1].Single());
        Assert.Single(All(root, "md-chip"));
        Assert.True(input.FocusCount >= 1);

        Find(root, "md-chip__remove")!.Click();
        Assert.Empty(combo.Values);
        Assert.Equal(3, calls.Count);
        Assert.Equal(string.Empty, legacy[^1]);
    }

    [Fact]
    public void CSharpAutocompleteReopenKeepsTheTypedQuery()
    {
        var combo = new Autocomplete("Reviewers", new[] { "Ada", "Grace", "Linus" })
            .Multi(2)
            .SetValues(new[] { "Ada" });
        var root = Element(combo.Root);
        var input = Find(root, "md-field__input")!;

        input.Input("Gr");
        Assert.Single(AllVisibleOptions(root));

        input.Key("Escape");
        Assert.False(root.HasClass("md-combo--open"));

        input.Key("ArrowDown");
        Assert.True(root.HasClass("md-combo--open"));
        Assert.Equal(Option(root, "Grace").Attributes["id"], input.Attributes["aria-activedescendant"]);

        input.Key("Enter");

        Assert.Equal(new[] { "Ada", "Grace" }, combo.Values);
    }

    [Fact]
    public void CSharpAutocompleteRespectsMaxWhenSettingValues()
    {
        var combo = new Autocomplete("Reviewers", new[] { "Ada", "Grace", "Linus", "Margaret" })
            .Multi(2)
            .SetValues(new[] { "Unknown", "Ada", "Grace", "Linus", "Ada" });

        Assert.Equal(new[] { "Ada", "Grace" }, combo.Values);

        combo.Value = "Linus, Margaret, Ada";

        Assert.Equal(new[] { "Linus", "Margaret" }, combo.Values);
    }

    [Fact]
    public void CSharpAutocompleteMultiStopsWhenDisabled()
    {
        var combo = new Autocomplete("Reviewers", new[] { "Ada", "Grace" })
            .Multi()
            .SetValues(new[] { "Ada" })
            .Disabled();

        var root = Element(combo.Root);
        var input = Find(root, "md-field__input")!;

        Assert.True(input.Disabled);
        Assert.True(Find(root, "md-chip__remove")!.Disabled);

        input.Input("Gra");
        input.Key("ArrowDown");
        input.Key("Enter");
        Option(root, "Grace").Click();
        input.Key("Backspace");

        Assert.Equal(new[] { "Ada" }, combo.Values);
        Assert.False(input.Attributes.ContainsKey("aria-activedescendant"));
    }

    [Fact]
    public void RazorSelectFieldMultiplePicksRemovesAndUsesKeyboard()
    {
        var calls = new List<string[]>();
        var field = new MaterialTests.Razor.SelectField
        {
            Label = "Environments",
            Options = new[] { "Dev", "Staging", "Prod" },
            Multiple = true,
            SelectedValues = new[] { "Dev", "Unknown" },
        };
        field.SelectedValuesChanged = EventCallback.Factory.Create<IReadOnlyList<string>>(field, values =>
        {
            calls.Add(values.ToArray());
            field.SelectedValues = values;
        });

        DomBackend.Created.Clear();
        new PageRenderer(field).Mount("#app");

        var root = DomBackend.Created.Find(item => item.Tag == "div" && item.HasClass("md-field--multi"))!;
        var trigger = Find(root, "md-select__trigger")!;
        var panel = Find(root, "md-combo__panel")!;

        Assert.Equal("combobox", trigger.Attributes["role"]);
        Assert.Equal("listbox", trigger.Attributes["aria-haspopup"]);
        Assert.Equal(panel.Attributes["id"], trigger.Attributes["aria-controls"]);
        Assert.Equal("true", panel.Attributes["aria-multiselectable"]);
        Assert.Single(All(root, "md-chip"));

        trigger.Click();
        Assert.True(root.HasClass("md-combo--open"));
        Assert.Equal("true", trigger.Attributes["aria-expanded"]);

        Option(root, "Staging").Click();

        Assert.Single(calls);
        Assert.Equal(new[] { "Dev", "Staging" }, calls[0]);
        Assert.Equal(new[] { "Dev", "Staging" }, field.SelectedValues);
        Assert.Equal("true", Option(root, "Staging").Attributes["aria-selected"]);
        Assert.Equal("2 selected", Find(root, "md-combo__status")!.Text);

        All(root, "md-chip__remove").First().Click();

        Assert.Equal(2, calls.Count);
        Assert.Equal(new[] { "Staging" }, calls[1]);
        Assert.Single(All(root, "md-chip"));
        Assert.Equal(1, trigger.FocusCount);

        trigger.Key("Escape");
        Assert.False(root.HasClass("md-combo--open"));
        Assert.Equal("false", trigger.Attributes["aria-expanded"]);

        trigger.Key("ArrowDown");
        Assert.True(root.HasClass("md-combo--open"));
        Assert.Equal(Option(root, "Dev").Attributes["id"], trigger.Attributes["aria-activedescendant"]);
        trigger.Key("ArrowDown");
        Assert.Equal(Option(root, "Staging").Attributes["id"], trigger.Attributes["aria-activedescendant"]);
        trigger.Key("ArrowUp");
        Assert.Equal(Option(root, "Dev").Attributes["id"], trigger.Attributes["aria-activedescendant"]);
        trigger.Key("Enter");
        Assert.Equal(3, calls.Count);
        Assert.Equal(new[] { "Staging", "Dev" }, field.SelectedValues);

        trigger.Key("Escape");
        Assert.False(root.HasClass("md-combo--open"));
    }

    [Fact]
    public void RazorSelectFieldMultipleMarksRequiredAndError()
    {
        var field = new MaterialTests.Razor.SelectField
        {
            Label = "Environments",
            Options = new[] { "Dev", "Staging" },
            Multiple = true,
            Required = true,
            Error = "Choose at least one.",
        };

        DomBackend.Created.Clear();
        new PageRenderer(field).Mount("#app");

        var root = DomBackend.Created.Find(item => item.Tag == "div" && item.HasClass("md-field--multi"))!;
        var trigger = Find(root, "md-select__trigger")!;
        var error = Find(root, "md-field__support--error");

        Assert.True(root.HasClass("md-field--required"));
        Assert.True(root.HasClass("md-field--error"));
        Assert.Equal("true", trigger.Attributes["aria-required"]);
        Assert.Equal("true", trigger.Attributes["aria-invalid"]);
        Assert.NotNull(error);
        Assert.Equal("Choose at least one.", error!.Text);
        Assert.Equal(error.Attributes["id"], trigger.Attributes["aria-describedby"]);
    }

    [Fact]
    public void RazorAutocompleteRespectsMaxWhenSelectedValuesSet()
    {
        var combo = new MaterialTests.Razor.Autocomplete
        {
            Label = "Reviewers",
            Options = new[] { "Ada", "Grace", "Linus", "Margaret" },
            Multi = true,
            Max = 2,
            SelectedValues = new[] { "Unknown", "Ada", "Grace", "Linus", "Ada" },
        };

        DomBackend.Created.Clear();
        new PageRenderer(combo).Mount("#app");

        var root = DomBackend.Created.Find(item => item.Tag == "div" && item.HasClass("md-combo"))!;
        var chips = All(root, "md-chip").ToList();

        Assert.Equal(2, chips.Count);
        Assert.Contains(chips, chip => All(chip, "md-chip__label").Any(label => label.Text == "Ada"));
        Assert.Contains(chips, chip => All(chip, "md-chip__label").Any(label => label.Text == "Grace"));
        Assert.Equal("2 selected", Find(root, "md-combo__status")!.Text);
    }

    [Fact]
    public void RazorAutocompleteMultipleUsesSelectedValuesLimitAndKeyboard()
    {
        var calls = new List<string[]>();
        var combo = new MaterialTests.Razor.Autocomplete
        {
            Label = "Reviewers",
            Options = new[] { "Ada", "Grace", "Linus", "Margaret" },
            Multi = true,
            Max = 2,
            SelectedValues = new[] { "Ada" },
        };
        combo.SelectedValuesChanged = EventCallback.Factory.Create<IReadOnlyList<string>>(combo, values =>
        {
            calls.Add(values.ToArray());
            combo.SelectedValues = values;
        });

        DomBackend.Created.Clear();
        new PageRenderer(combo).Mount("#app");

        var root = DomBackend.Created.Find(item => item.Tag == "div" && item.HasClass("md-combo"))!;
        var input = Find(root, "md-field__input")!;
        var panel = Find(root, "md-combo__panel")!;

        Assert.Equal("combobox", input.Attributes["role"]);
        Assert.Equal("list", input.Attributes["aria-autocomplete"]);
        Assert.Equal(panel.Attributes["id"], input.Attributes["aria-controls"]);
        Assert.Equal("listbox", panel.Attributes["role"]);
        Assert.Equal("true", panel.Attributes["aria-multiselectable"]);
        Assert.Single(All(root, "md-chip"));

        input.Input("Gr");
        Assert.True(root.HasClass("md-combo--open"));
        Assert.Equal("true", input.Attributes["aria-expanded"]);
        Assert.Single(AllVisibleOptions(root));

        input.Key("ArrowDown");
        Assert.Equal(Option(root, "Grace").Attributes["id"], input.Attributes["aria-activedescendant"]);
        input.Key("Enter");

        Assert.Single(calls);
        Assert.Equal(new[] { "Ada", "Grace" }, calls[0]);
        Assert.Equal(new[] { "Ada", "Grace" }, combo.SelectedValues);
        Assert.Equal("2 selected", Find(root, "md-combo__status")!.Text);
        Assert.Equal(2, All(root, "md-chip").Count());

        // A third pick is ignored at the limit.
        input.Input("Lin");
        Option(root, "Linus").Click();
        Assert.Single(calls);
        Assert.Equal(new[] { "Ada", "Grace" }, combo.SelectedValues);

        input.Input(string.Empty);
        input.Key("Backspace");

        Assert.Equal(2, calls.Count);
        Assert.Equal(new[] { "Ada" }, calls[1]);
        Assert.Single(All(root, "md-chip"));
        Assert.True(input.FocusCount >= 1);

        input.Key("Escape");
        Assert.False(root.HasClass("md-combo--open"));
        All(root, "md-chip__remove").First().Click();
        Assert.Equal(3, calls.Count);
        Assert.Empty(combo.SelectedValues);
        Assert.Empty(All(root, "md-chip"));
        Assert.True(root.HasClass("md-combo--open"));
        Assert.Equal("true", input.Attributes["aria-expanded"]);
    }

    [Fact]
    public void CSharpSelectFieldLabelAndDisabledOrderWorkInBothModes()
    {
        var single = new SelectField("Plan", new[] { "Free", "Team" }, "Team");
        var singleRoot = Element(single.Root);
        var label = Find(singleRoot, "md-field__label")!;
        Assert.Equal("label", label.Tag);
        Assert.Equal(Element(single.Select).Attributes["id"], label.Attributes["for"]);

        var multi = new SelectField("Environments", new[] { "Dev", "Staging" }).Disabled().Multi();
        var root = Element(multi.Root);
        var trigger = Find(root, "md-select__trigger")!;
        Assert.False(Find(root, "md-field__label")!.Attributes.ContainsKey("for"));
        Assert.False(trigger.Disabled);
        Assert.Equal("true", trigger.Attributes["aria-disabled"]);
        Assert.True(Option(root, "Dev").Disabled);
    }

    [Fact]
    public void CSharpSelectFieldClosesOnCloseEvent()
    {
        var field = new SelectField("Environments", new[] { "Dev", "Staging" }).Multi();
        var root = Element(field.Root);
        var trigger = Find(root, "md-select__trigger")!;

        trigger.Click();
        Assert.True(root.HasClass("md-combo--open"));
        root.Close();

        Assert.False(root.HasClass("md-combo--open"));
        Assert.Equal("false", trigger.Attributes["aria-expanded"]);
    }

    [Fact]
    public void CSharpAutocompleteClosesOnCloseEventAndDisablesOptions()
    {
        var combo = new Autocomplete("Reviewers", new[] { "Ada", "Grace" })
            .Multi(2)
            .SetValues(new[] { "Ada" });
        var root = Element(combo.Root);
        var input = Find(root, "md-field__input")!;

        input.Input("Gr");
        Assert.True(root.HasClass("md-combo--open"));
        Assert.Equal("true", input.Attributes["aria-expanded"]);
        root.Close();

        Assert.False(root.HasClass("md-combo--open"));
        Assert.Equal("false", input.Attributes["aria-expanded"]);

        var off = new Autocomplete("Reviewers", new[] { "Ada", "Grace" }).Disabled().Multi(2);
        var offRoot = Element(off.Root);
        Assert.True(HasClass(offRoot, "md-field--disabled"));
        Assert.True(Find(offRoot, "md-field__input")!.Disabled);
        Assert.True(Option(offRoot, "Ada").Disabled);
    }

    [Fact]
    public void RazorSelectFieldMultipleClosesOnCloseEvent()
    {
        var field = new MaterialTests.Razor.SelectField
        {
            Label = "Environments",
            Options = new[] { "Dev", "Staging" },
            Multiple = true,
        };

        DomBackend.Created.Clear();
        new PageRenderer(field).Mount("#app");

        var root = DomBackend.Created.Find(item => item.Tag == "div" && item.HasClass("md-field--multi"))!;
        var trigger = Find(root, "md-select__trigger")!;
        trigger.Click();
        Assert.True(root.HasClass("md-combo--open"));

        root.Close();
        Assert.False(root.HasClass("md-combo--open"));
        Assert.Equal("false", trigger.Attributes["aria-expanded"]);
    }

    [Fact]
    public void RazorAutocompleteDisabledMarksRootAndOptions()
    {
        var combo = new MaterialTests.Razor.Autocomplete
        {
            Label = "Reviewers",
            Options = new[] { "Ada", "Grace" },
            Multi = true,
            Disabled = true,
        };

        DomBackend.Created.Clear();
        new PageRenderer(combo).Mount("#app");

        var root = DomBackend.Created.Find(item => item.Tag == "div" && item.HasClass("md-combo"))!;
        Assert.True(root.HasClass("md-field--disabled"));
        var input = Find(root, "md-field__input")!;
        Assert.True(input.Attributes.ContainsKey("disabled"));
        input.Input("A");
        Assert.True(Option(root, "Ada").Attributes.ContainsKey("disabled"));
    }

    private static FakeElement Element(DomNode node) => (FakeElement)node.Handle;

    private static bool HasClass(FakeElement element, string name)
    {
        foreach (var classes in element.Classes)
        {
            foreach (var part in classes.Split(' '))
            {
                if (part == name) return true;
            }
        }
        return false;
    }

    private static IEnumerable<FakeElement> All(FakeElement root, string className)
    {
        if (HasClass(root, className)) yield return root;
        foreach (var child in root.Children)
        {
            foreach (var found in All(child, className)) yield return found;
        }
    }

    private static IEnumerable<FakeElement> AllVisibleOptions(FakeElement root) =>
        All(root, "md-combo__item").Where(item =>
            !HasClass(item, "md-combo__item--hidden") &&
            item.Children.All(child => !child.HasClass("md-combo__item--hidden")));

    private static FakeElement? Find(FakeElement root, string className) =>
        All(root, className).FirstOrDefault();

    private static FakeElement Option(FakeElement root, string label) =>
        All(root, "md-combo__item").First(item =>
            All(item, "md-combo__item-label").Any(span => span.Text == label));
}
