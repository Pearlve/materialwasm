# The `.razor` controls: size, binding and rules

A short reference for the three things every control of this package carries. The
control files are in `Razor/`, and an app compiles them with the Razor pass.

## Size

Every control takes one size name:

```razor
<Button Label="Save" Size="small" />
<Card Size="large">...</Card>
```

`Size` is `"small"`, `"normal"` or `"large"`. The control puts `md-size--small` or
`md-size--large` on its root, and `material.css` gives those classes a height, a
padding and a text size. `"normal"` puts no class on the root, and the control
keeps the size it has by default. `DataGrid` keeps `PageSize` for its rows, so
`Size` is free for its look.

A control with a size rule of its own, such as the field, the table or the list,
keeps it. Those rules name the control and the size class together, so they win
over the general rule and no text is scaled twice.

## Binding

A control that holds a value takes three parameters:

| Parameter | What it is |
|---|---|
| `Value` | The value the control shows. |
| `ValueChanged` | `EventCallback<T>`, which runs with the new value. |
| `ValueExpression` | The property the value binds to. `@bind-Value` gives it. |

So a page binds a field to a property of a model:

```razor
<TextField Label="Email" @bind-Value="_account.Email" />
<NumberField Label="Seats" @bind-Value="_account.Seats" />
<Switch Label="Release notes" @bind-Value="_account.Notes" />
```

The binder turns the text of the field into the type of the value, so a switch, a
number and an enum bind as well as text.

## Rules

`MaterialControl.RuleSet` holds the rules of a form, one set for each field. The
form checks the rules before it runs its submit.

```razor
<DataForm Rules="Rules" OnSubmit="Send">
    <TextField Label="Email" @bind-Value="_account.Email" Error="@Rules.Message("Email")" />
    <Button Label="Send" Type="submit" />
</DataForm>
<ValidationMessage Rules="Rules" />
```

```csharp
private readonly MaterialControl.RuleSet Rules = new MaterialControl.RuleSet()
    .Field("Email", () => _account.Email,
        value => string.IsNullOrWhiteSpace(value as string) ? "An email is required." : null,
        value => (value as string)?.EndsWith("@pearlve.dev") == true ? null : "Use a pearlve.dev email.");
```

A rule is a lambda: it gives the message of a broken value, or `null` when the
value is good. A data annotation goes in the same place, through `Annotations`:

```csharp
    .Annotations("Email", () => _account.Email, new RequiredAttribute(), new EmailAddressAttribute())
```

`OnInvalid` runs when a rule breaks, and `ValidationMessage` with no `Name` shows
every message, which is a summary.

### Two things to know

1. **An ahead-of-time build has no type metadata.** Reflection over a model type
   returns no properties in the browser. So a page gives the rules to the form,
   and the attributes cannot sit on the model and be read at run time.
2. **The data annotations cost wasm bytes.** `Annotations` brings in
   `ValidationAttribute`, `ValidationContext` and `ValidationResult`. In the site
   that was about 438 KB for one annotated field. Rules as lambdas cost almost
   nothing. Use `Annotations` when its rules pay for themselves.

## Settings

A `.razor` page reads the values of its deployment with `Env`, as a C# page does.
The templates ship three files beside `index.html`:

```text
appsettings.json             the values for every mode
appsettings.Development.json the values for development
appsettings.Production.json  the values for production
```

`settings.js` loads `appsettings.json`, then the file of the mode, and puts the
result in `window.MaterialEnv`. The page starts after the files load, so every
value is there at the first render. A value the page sets itself wins over both
files.

```razor
<p class="md-body">Mode: @Env.Mode</p>
<p class="md-body">API: @Env.Get("API_URL", "http://localhost:5000")</p>
```

`_Imports.razor` gives the page `@using MaterialWasm`, so the page names `Env`
alone. The Razor pass reads the calls from a stub, and the app compiles them
against the real `Env`, so the page reads the files at run time. `CONTROLS.md`
lists every member: `Mode`, `IsDevelopment`, `IsProduction`, `Get`, `GetBool`,
`GetInt`, `Require` and `Choose`.

## Events

A control reports what the user did with an `EventCallback` parameter, and the
members follow the C# controls of the package:

- Fields: `OnKeyDown`, `OnKeyUp`, `OnClearButtonClick` with `ShowClearButton`,
  and `DebounceInterval`, the wait before `ValueChanged` runs. 0 raises at
  once, and the newest keystroke is the one that runs. `TextField` also takes
  `OnInput`, which runs with the same wait.
- Select and autocomplete: `Open` and `OpenChanged`; the select adds `Multiple`
  with `SelectedValues` and `SelectedValuesChanged`.
- Check, switch, radio group, slider, range slider, rating and colour field:
  `Error`, `Supporting` and `ErrorChanged`, so a form shows a broken value the
  same way on every input.
- Date and time pickers: `PickerOpened` and `PickerClosed`.
- Menu, context menu, popover, dialog, side sheet and bottom sheet: `OnOpen`
  and `OnClose`, beside `Open` and `OpenChanged`. A click on a `DialogAction`
  of a dialog closes it.
- Data grid: `OnPageSize` and `OnRowDoubleClick`, beside `OnSort`, `OnPage`,
  `OnSearch`, `OnSelect`, `OnRowClick` and `OnDetailsToggle`.
- Table: `OnRowDoubleClick`, beside `OnSort`, `OnSelectionChanged`,
  `OnRowClick` and `OnDetailsToggle`. A tree item adds `OnActivate`.
- Wizard: `OnBack`, `OnCancel` and `StepChanged`. The stepper has
  `StepChanged`.
- Snackbar: `OnDismiss`; alert: `OnClick` and `CloseIconClicked`.
