using System.ComponentModel.DataAnnotations;
using MaterialWasm;

namespace MaterialTests;

/// <summary>
/// A form model binds controls to one object, and its data annotations show
/// their messages on the control that holds the broken value.
/// </summary>
public sealed class FormModelTests
{
    private static FakeElement Store(DomNode node) => (FakeElement)node.Handle;

    private static FakeElement? Find(FakeElement root, string className)
    {
        if (root.HasClass(className)) return root;

        foreach (var child in root.Children)
        {
            var found = Find(child, className);
            if (found is not null) return found;
        }

        return null;
    }

    private sealed class Account
    {
        public string Name { get; set; } = "Ada Lovelace";
        public string Email { get; set; } = "ada@pearlve.dev";
        public double Seats { get; set; } = 3;
        public int Score { get; set; } = 2;
    }

    [Fact]
    public void DataAnnotationsShowTheFirstBrokenMessage()
    {
        var model = new Account { Email = string.Empty };
        var errors = new ErrorProvider();
        var email = new TextField("Email");

        var form = new FormModel<Account>(model)
            .ErrorsOn(errors)
            .Bind(email, m => m.Email, (m, value) => m.Email = value)
            .Annotations(m => m.Email, email.Input,
                new RequiredAttribute { ErrorMessage = "An email is required." },
                new EmailAddressAttribute { ErrorMessage = "This is not an email address." });

        Store(email.Input).Value = string.Empty;
        Assert.False(form.Validate());
        Assert.True(form.HasErrors);
        Assert.Equal("An email is required.", errors.Message(email.Input));

        Store(email.Input).Value = "not-an-email";
        Assert.False(form.Validate());
        Assert.Equal("This is not an email address.", errors.Message(email.Input));

        Store(email.Input).Value = "ada@pearlve.dev";
        Assert.True(form.Validate());
        Assert.False(form.HasErrors);
        Assert.Null(errors.Message(email.Input));
        Assert.Equal("ada@pearlve.dev", model.Email);
    }

    [Fact]
    public void RangeAndCustomAnnotationsCheckTheModelValue()
    {
        var model = new Account { Seats = 99 };
        var errors = new ErrorProvider();
        var seats = new NumberField("Seats", 1, 100, 99);
        var score = new Slider("Score", 0, 5, 2);

        var form = new FormModel<Account>(model)
            .ErrorsOn(errors)
            .Bind(seats, m => m.Seats, (m, value) => m.Seats = value)
            .Bind(score, m => m.Score, (m, value) => m.Score = value)
            .Annotations(m => m.Seats, seats.Input,
                new RangeAttribute(1, 50) { ErrorMessage = "Seats must be 1 to 50." })
            .Annotations(m => m.Score, score.Input,
                new MinimumAttribute(3) { ErrorMessage = "Give three points or more." });

        Assert.False(form.Validate());
        Assert.Equal("Seats must be 1 to 50.", errors.Message(seats.Input));
        Assert.Equal("Give three points or more.", errors.Message(score.Input));

        Store(seats.Input).Value = "12";
        Store(seats.Input).Input("12");
        Store(score.Input).Value = "4";
        Store(score.Input).Input("4");

        Assert.True(form.Validate());
        Assert.Equal(12, model.Seats);
        Assert.Equal(4, model.Score);
        Assert.False(form.HasErrors);
    }

    [Fact]
    public void NumberFieldBindingWritesBothWays()
    {
        var model = new Account { Seats = 4 };
        var seats = new NumberField("Seats", 1, 50, 1);
        var form = new FormModel<Account>(model).Bind(seats, m => m.Seats, (m, value) => m.Seats = value);

        Assert.Equal(4, model.Seats);
        Assert.Equal("4", Store(seats.Input).Value);

        var steps = Find(Store(seats.Root), "md-number__steps");
        Assert.NotNull(steps);
        steps.Children[1].Click();
        Assert.Equal(5, model.Seats);
        Assert.Equal("5", Store(seats.Input).Value);

        Store(seats.Input).Value = "12";
        Store(seats.Input).Input("12");
        Assert.Equal(12, model.Seats);

        form.SetModel(new Account { Seats = 7 });
        Assert.Equal("7", Store(seats.Input).Value);
    }

    [Fact]
    public void IsValidAndErrorsFollowValidate()
    {
        var model = new Account { Email = string.Empty };
        var errors = new ErrorProvider();
        var email = new TextField("Email");

        var form = new FormModel<Account>(model)
            .ErrorsOn(errors)
            .Bind(email, m => m.Email, (m, value) => m.Email = value)
            .Annotations(m => m.Email, email.Input,
                new RequiredAttribute { ErrorMessage = "An email is required." });

        Assert.True(form.IsValid);
        Assert.Empty(form.Errors);

        Store(email.Input).Value = string.Empty;
        Assert.False(form.Validate());
        Assert.False(form.IsValid);
        Assert.Equal(new[] { "An email is required." }, form.Errors);

        Store(email.Input).Value = "ada@pearlve.dev";
        Assert.True(form.Validate());
        Assert.True(form.IsValid);
        Assert.Empty(form.Errors);
    }

    [Fact]
    public void SetErrorAddsToErrorsAndClearErrorsRemovesIt()
    {
        var model = new Account();
        var errors = new ErrorProvider();
        var email = new TextField("Email");
        var form = new FormModel<Account>(model)
            .ErrorsOn(errors)
            .Bind(email, m => m.Email, (m, value) => m.Email = value);

        form.SetError(email.Input, "This email is already registered.");
        Assert.False(form.IsValid);
        Assert.True(form.HasErrors);
        Assert.Equal(new[] { "This email is already registered." }, form.Errors);
        Assert.Equal("This email is already registered.", errors.Message(email.Input));

        form.ClearErrors();
        Assert.True(form.IsValid);
        Assert.False(form.HasErrors);
        Assert.Empty(form.Errors);
        Assert.Null(errors.Message(email.Input));
    }

    [Fact]
    public void ResetRestoresTheBoundValuesAndClearsErrors()
    {
        var model = new Account { Name = "Ada Lovelace", Seats = 3 };
        var errors = new ErrorProvider();
        var name = new TextField("Name");
        var seats = new NumberField("Seats", 1, 50, 1);
        var changed = 0;

        var form = new FormModel<Account>(model)
            .ErrorsOn(errors)
            .Bind(name, m => m.Name, (m, value) => m.Name = value)
            .Bind(seats, m => m.Seats, (m, value) => m.Seats = value)
            .Annotations(m => m.Name, name.Input,
                new RequiredAttribute { ErrorMessage = "Enter a name." })
            .OnChange(_ => changed++);

        Assert.Equal("Ada Lovelace", Store(name.Input).Value);
        Assert.Equal("3", Store(seats.Input).Value);

        Store(name.Input).Value = string.Empty;
        Store(name.Input).Input(string.Empty);
        Store(seats.Input).Value = "7";
        Store(seats.Input).Input("7");
        Assert.Equal(string.Empty, model.Name);
        Assert.Equal(7, model.Seats);
        Assert.False(form.Validate());
        Assert.False(form.IsValid);

        changed = 0;
        form.Reset();
        Assert.Equal("Ada Lovelace", model.Name);
        Assert.Equal(3, model.Seats);
        Assert.Equal("Ada Lovelace", Store(name.Input).Value);
        Assert.Equal("3", Store(seats.Input).Value);
        Assert.True(form.IsValid);
        Assert.Empty(form.Errors);
        Assert.Null(errors.Message(name.Input));
        Assert.Equal(1, changed);
    }

    /// <summary>A rule of the test's own: the score must reach the least value.</summary>
    private sealed class MinimumAttribute : ValidationAttribute
    {
        private readonly int _least;

        public MinimumAttribute(int least) => _least = least;

        protected override ValidationResult? IsValid(object? value, ValidationContext context) =>
            value is int score && score >= _least
                ? ValidationResult.Success
                : new ValidationResult(ErrorMessage);
    }
}
