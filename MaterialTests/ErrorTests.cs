using System;
using System.Collections.Generic;
using MaterialWasm;

namespace MaterialTests;

/// <summary>
/// The error state of the C# controls. Each test checks the error class, the
/// aria-invalid state and the support line, then checks that a null message
/// clears them again.
/// </summary>
[Collection("session")]
public sealed class ErrorTests
{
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

    private static FakeElement? Find(FakeElement root, string className)
    {
        foreach (var child in root.Children)
        {
            if (HasClass(child, className)) return child;
            var found = Find(child, className);
            if (found is not null) return found;
        }
        return null;
    }

    private static List<FakeElement> FindAll(FakeElement root, string className)
    {
        var found = new List<FakeElement>();
        Collect(root, className, found);
        return found;
    }

    private static void Collect(FakeElement root, string className, List<FakeElement> found)
    {
        foreach (var child in root.Children)
        {
            if (HasClass(child, className)) found.Add(child);
            Collect(child, className, found);
        }
    }

    private static void AssertInvalid(FakeElement element, bool invalid) =>
        Assert.Equal(invalid ? "true" : "false", element.Attributes["aria-invalid"]);

    private static void AssertErrorLifecycle(
        FakeElement root, string errorClass, string supportClass, string message,
        Action<string?> setError, params FakeElement[] invalid)
    {
        setError(message);
        Assert.True(HasClass(root, errorClass));
        foreach (var target in invalid) AssertInvalid(target, true);

        var support = Find(root, supportClass);
        Assert.NotNull(support);
        Assert.Equal(message, support!.Text);
        var errorId = support.Attributes["id"];
        Assert.False(string.IsNullOrEmpty(errorId));
        Assert.Equal("polite", support.Attributes["aria-live"]);
        foreach (var target in invalid) Assert.Equal(errorId, target.Attributes["aria-describedby"]);
        if (invalid.Length == 0) Assert.Equal(errorId, root.Attributes["aria-describedby"]);

        setError(null);
        Assert.False(HasClass(root, errorClass));
        foreach (var target in invalid)
        {
            AssertInvalid(target, false);
            Assert.False(target.Attributes.ContainsKey("aria-describedby"));
        }
        Assert.False(root.Attributes.ContainsKey("aria-describedby"));
        var cleared = Find(root, supportClass);
        if (cleared is not null)
        {
            Assert.False(cleared.Attributes.ContainsKey("aria-live"));
            Assert.False(cleared.Attributes.ContainsKey("id"));
        }
    }

    [Fact]
    public void ATextFieldShowsAndClearsAnError()
    {
        var field = new TextField("Email", supporting: "Hint");
        var root = Element(field.Root);
        var input = Element(field.Input);

        AssertErrorLifecycle(root, "md-field--error", "md-field__support--error", "Bad email",
                             message => field.Error(message), input);

        var support = Find(root, "md-field__support")!;
        Assert.Equal("Hint", support.Text);
        Assert.False(HasClass(support, "md-field__support--error"));
    }

    [Fact]
    public void ATextAreaShowsAndClearsAnError()
    {
        var area = new TextArea("Notes");
        var root = Element(area.Root);
        var input = Element(area.Input);

        AssertErrorLifecycle(root, "md-field--error", "md-field__support--error", "Too long",
                             message => area.Error(message), input);
        Assert.Null(Find(root, "md-field__support"));
    }

    [Fact]
    public void ASelectFieldShowsAndClearsAnError()
    {
        var select = new SelectField("Team", new[] { "A", "B" });
        var root = Element(select.Root);
        var input = Element(select.Select);

        AssertErrorLifecycle(root, "md-field--error", "md-field__support--error", "Pick a team",
                             message => select.Error(message), input);
        Assert.Null(Find(root, "md-field__support"));
    }

    [Fact]
    public void AnAutocompleteShowsAndClearsAnError()
    {
        var combo = new Autocomplete("Team", new[] { "A", "B" });
        var root = Element(combo.Root);
        var input = Find(root, "md-field__input")!;
        var fieldRoot = input.Parent!.Parent!;

        AssertErrorLifecycle(fieldRoot, "md-field--error", "md-field__support--error", "Pick a team",
                             message => combo.Error(message), input);
        Assert.Null(Find(fieldRoot, "md-field__support"));
    }

    [Fact]
    public void ASearchBarShowsAndClearsAnError()
    {
        var search = new SearchBar();
        var root = Element(search.Root);
        var input = Element(search.Input);

        AssertErrorLifecycle(root, "md-search--error", "md-search__support--error", "Bad search",
                             message => search.Error(message), input);
        Assert.Null(Find(root, "md-search__support"));
    }

    [Fact]
    public void AFileFieldShowsAndClearsAnError()
    {
        var file = new FileField("Resume");
        var root = Element(file.Root);
        var input = Element(file.Input);

        AssertErrorLifecycle(root, "md-upload--error", "md-upload__support--error", "Pick a PDF",
                             message => file.Error(message), input);
        Assert.Null(Find(root, "md-upload__support"));
    }

    [Fact]
    public void AnOtpFieldShowsAndClearsAnError()
    {
        var otp = new OtpField("Code", 4, supporting: "Hint");
        var root = Element(otp.Root);
        var cells = FindAll(root, "md-otp__cell");
        var invalid = new List<FakeElement> { root };
        invalid.AddRange(cells);

        AssertErrorLifecycle(root, "md-otp--error", "md-otp__support--error", "Bad code",
                             message => otp.Error(message), invalid.ToArray());

        var support = Find(root, "md-otp__support")!;
        Assert.Equal("Hint", support.Text);
        Assert.False(HasClass(support, "md-otp__support--error"));
    }

    [Fact]
    public void ANumberFieldShowsAndClearsAnError()
    {
        var number = new NumberField("Seats");
        var input = Element(number.Input);
        var fieldRoot = input.Parent!.Parent!;

        AssertErrorLifecycle(fieldRoot, "md-field--error", "md-field__support--error", "Too high",
                             message => number.Error(message), input);
        Assert.Null(Find(fieldRoot, "md-field__support"));
    }

    [Fact]
    public void ATagInputShowsAndClearsAnError()
    {
        var tags = new TagInput("Labels");
        var root = Element(tags.Root);
        var fieldRoot = Find(root, "md-field")!;
        var input = Find(fieldRoot, "md-field__input")!;

        AssertErrorLifecycle(fieldRoot, "md-field--error", "md-field__support--error", "Too many tags",
                             message => tags.Error(message), input);

        var support = Find(fieldRoot, "md-field__support")!;
        Assert.Equal("Press Enter to add a tag", support.Text);
        Assert.False(HasClass(support, "md-field__support--error"));
    }

    [Fact]
    public void AMaskedFieldShowsAndClearsAnError()
    {
        var masked = new MaskedField("Phone", "###-###-####");
        var root = Element(masked.Root);
        var input = Element(masked.Input);

        AssertErrorLifecycle(root, "md-field--error", "md-field__support--error", "Bad number",
                             message => masked.Error(message), input);

        var support = Find(root, "md-field__support")!;
        Assert.Equal("###-###-####", support.Text);
        Assert.False(HasClass(support, "md-field__support--error"));
    }

    [Fact]
    public void AFieldShowsAndClearsAnError()
    {
        var field = new Field("Label", Dom.Div("content"), "Hint");
        var root = Element(field.Root);

        AssertErrorLifecycle(root, "md-field-wrap--error", "md-field-wrap__support", "Bad value",
                             message => field.Error(message));
        Assert.Equal("Hint", Find(root, "md-field-wrap__support")!.Text);
    }

    [Fact]
    public void ARangeSliderShowsAndClearsAnError()
    {
        var range = new RangeSlider("Price", 0, 100, 20, 80);
        var root = Element(range.Root);
        var inputs = FindAll(root, "md-slider");

        AssertErrorLifecycle(root, "md-range--error", "md-range__support--error", "Bad range",
                             message => range.Error(message), inputs.ToArray());
        Assert.Null(Find(root, "md-range__support"));
    }

    [Fact]
    public void AColorFieldShowsAndClearsAnError()
    {
        var color = new ColorField("Colour", "#6750a4");
        var root = Element(color.Root);

        AssertErrorLifecycle(root, "md-field--error", "md-field__support--error", "Pick a colour",
                             message => color.Error(message), root);
        Assert.Null(Find(root, "md-field__support"));
    }

    [Fact]
    public void ACheckboxShowsAndClearsAnError()
    {
        var check = new Checkbox("Accept");
        var root = Element(check.Root);
        var input = Element(check.Input);

        AssertErrorLifecycle(root, "md-check--error", "md-check__error", "Required",
                             message => check.Error(message), input);
        Assert.Null(Find(root, "md-check__error"));
    }

    [Fact]
    public void ARadioGroupShowsAndClearsAnError()
    {
        var group = new RadioGroup("plan", new[] { "Free", "Team" });
        var root = Element(group.Root);

        AssertErrorLifecycle(root, "md-field--error", "md-field__support--error", "Pick a plan",
                             message => group.Error(message), root);
        Assert.Null(Find(root, "md-field__support"));
    }

    [Fact]
    public void ASwitchShowsAndClearsAnError()
    {
        var toggle = new Switch("Dark mode");
        var root = Element(toggle.Root);
        var input = Element(toggle.Input);

        AssertErrorLifecycle(root, "md-field--error", "md-field__support--error", "Must be on",
                             message => toggle.Error(message), input);
        Assert.Null(Find(root, "md-field__support"));
    }

    [Fact]
    public void ASliderShowsAndClearsAnError()
    {
        var slider = new Slider("Volume", 0, 100, 10);
        var root = Element(slider.Root);
        var input = Element(slider.Input);

        AssertErrorLifecycle(root, "md-field--error", "md-field__support--error", "Too low",
                             message => slider.Error(message), input);
        Assert.Null(Find(root, "md-field__support"));
    }

    [Fact]
    public void ARatingShowsAndClearsAnError()
    {
        var rating = new Rating(3);
        var root = Element(rating.Root);

        AssertErrorLifecycle(root, "md-field--error", "md-field__support--error", "Rate us",
                             message => rating.Error(message), root);
        Assert.Null(Find(root, "md-field__support"));
    }

    [Fact]
    public void AColorPickerShowsAndClearsAnError()
    {
        var picker = new ColorPicker("Accent", "#6750a4");
        var root = Element(picker.Root);
        var input = Element(picker.Input);

        AssertErrorLifecycle(root, "md-field--error", "md-color-picker__hint--error", "Bad colour",
                             message => picker.Error(message), input);
        Assert.Null(Find(root, "md-color-picker__hint--error"));
    }

    [Fact]
    public void ADatePickerShowsAndClearsAnError()
    {
        var picker = new DatePicker();
        var root = Element(picker.Root);

        AssertErrorLifecycle(root, "md-datepicker--error", "md-datepicker__support--error", "Bad date",
                             message => picker.Error(message), root);
        Assert.Null(Find(root, "md-datepicker__support"));
    }

    [Fact]
    public void ATimePickerShowsAndClearsAnError()
    {
        var picker = new TimePicker();
        var root = Element(picker.Root);

        AssertErrorLifecycle(root, "md-clock--error", "md-clock__support--error", "Bad time",
                             message => picker.Error(message), root);
        Assert.Null(Find(root, "md-clock__support"));
    }

    [Fact]
    public void ADateRangePickerShowsAndClearsAnError()
    {
        var span = new DateRangePicker("From", "To").Supporting("Hint");
        var root = Element(span.Root);
        var inputs = FindAll(root, "md-field__input");

        AssertErrorLifecycle(root, "md-range--error", "md-range__support--error", "Bad span",
                             message => span.Error(message), inputs.ToArray());

        var support = Find(root, "md-range__support")!;
        Assert.Equal("Hint", support.Text);
        Assert.False(HasClass(support, "md-range__support--error"));
        Assert.False(support.Attributes.ContainsKey("hidden"));
    }
}
