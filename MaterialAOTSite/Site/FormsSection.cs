using MaterialWasm;

namespace MaterialSite;

internal static class FormsSection
{
    public static DomNode Create()
    {
        var section = new Section("forms", "md-doc-page");
        var container = Container.Create();
        container.Add(Ui.SectionHead(
            "Form controls",
            "A real form, not a mockup.",
            "Native inputs, floating labels, validation, date and file pickers. Submit runs in C# through the page host and reports through a snackbar."));

        var grid = Dom.Div("md-form-grid");
        grid.Add(ContactForm());
        grid.Add(Summary());
        container.Add(grid);
        section.Add(container);
        return section.Root;
    }

    private static DomNode ContactForm()
    {
        var card = new Card(CardVariant.Outlined);
        card.Title("Start a project");
        card.Subtitle("Tell us what you are building");

        var form = new MaterialForm("project-form");

        var names = Dom.Div("md-form__row");
        var firstName = new TextField("First name", leadingIcon: "person").Required();
        var lastName = new TextField("Last name").Required();
        names.Add(firstName.Root);
        names.Add(lastName.Root);
        form.Add(names);

        var email = new TextField("Work email", TextFieldType.Email, FieldVariant.Outlined, "We reply within one business day", "mail").Required();
        form.Add(email.Root);

        var topic = new SelectField(
            "What do you need?",
            new[] { "A design system", "A marketing site", "An internal tool", "Something else" });
        form.Add(topic.Root);

        var details = new TextArea("Project details", 4).Required();
        form.Add(details.Root);

        var planning = Dom.Div("md-form__row");
        var launch = new TextField("Target launch", TextFieldType.Date, FieldVariant.Outlined, null, "calendar_today");
        var budget = new SelectField("Budget", new[] { "Under $10k", "$10k – $50k", "$50k and up", "Not sure yet" });
        planning.Add(launch.Root);
        planning.Add(budget.Root);
        form.Add(planning);

        form.Add(new FileField("Attach a brief", "application/pdf,image/*").Required().Root);

        form.Add(new Checkbox("Send me the MaterialWasm newsletter").Root);
        var privacy = new Checkbox("I agree to the privacy policy").Required();
        form.Add(privacy.Root);

        var errors = new ValidationProvider(form);
        errors.Required(firstName, "Enter your first name.");
        errors.Check(firstName, value => value.Length == 0 || value.Trim().Length >= 2 ? null : "Use at least two characters.");
        errors.Required(lastName, "Enter your last name.");
        errors.Required(email, "Enter your work email.");
        errors.Email(email);
        errors.Required(topic, "Choose what you need.");
        errors.Required(details, "Tell us about the project.");
        errors.Check(details, value => value.Length == 0 || value.Trim().Length >= 20 ? null : "Add a little more detail (20 characters or more).");
        errors.Required(privacy, "Accept the privacy policy to continue.");

        var actions = Dom.Div("md-form__actions");
        actions.Add(new Button("Send request", ButtonVariant.Filled, null, "send").Submit().Root);
        actions.Add(new Button("Reset", ButtonVariant.Text, () =>
        {
            form.Reset();
            errors.Clear();
        }).Root);
        actions.Add(Dom.Span("md-text-xs md-muted", "No data leaves this demo page."));
        form.Add(actions);

        form.OnSubmit(() =>
        {
            if (!errors.Validate())
            {
                Ui.Notify("Please fix the highlighted fields.");
                return;
            }

            var name = firstName.Value.Length > 0 ? firstName.Value : "there";
            Ui.Notify("Thanks, " + name + ". Your request is on its way.");
            form.Reset();
        });

        card.Body(form.Root);
        return card.Root;
    }

    private static DomNode Summary()
    {
        var card = new Card(CardVariant.Filled);
        card.Root.Class("md-form-aside");
        card.Title("What you get");

        var list = new MaterialList();
        list.Add(new ListItem("A working Material 3 site", "Responsive shell, drawer and app bar", "check_circle"));
        list.Add(new ListItem("Every control wired up", "Dialogs, menus, tables and forms", "check_circle"));
        list.Add(new ListItem("Themeable tokens", "Light, dark and eight accent palettes", "check_circle"));
        list.Add(new ListItem("One wasm artifact", "No JavaScript framework runtime", "check_circle"));
        card.Body(list.Root);

        card.Body(Divider.Create());

        var progressLabel = Dom.Div("md-row md-row--between");
        progressLabel.Add(Dom.Span("md-text-sm", "Discovery"));
        progressLabel.Add(Dom.Span("md-text-xs md-muted", "Step 2 of 4"));
        card.Body(progressLabel);
        card.Body(new LinearProgress(50).Root);
        card.Body(new Stepper(new[] { "Brief", "Scope", "Design", "Build" }, 1).Root);

        card.Body(Divider.Create());
        card.Body(new Alert("Demo only", "This form validates and reports in the browser. It does not send network requests.", AlertSeverity.Info).Root);

        return card.Root;
    }
}
