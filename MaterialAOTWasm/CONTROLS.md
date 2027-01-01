# Controls

Every control in this package, with the call that makes it and an example.
For the .razor controls, read [RAZOR.md](../MaterialAOTWasm.Web/RAZOR.md).
The controls planned next are in [CONTROLS-PLAN.md](CONTROLS-PLAN.md).

## Before you start

A page is one `DomNode` tree. `Main` hands the page the start method, and the
start method builds the tree and mounts it:

```csharp
using MaterialWasm;

public static unsafe class Program
{
    public static void Main() => Aot.SetStart(&Start);

    [UnmanagedCallersOnly]
    private static void Start()
    {
        MaterialTheme.Apply(ThemeMode.Light, Accent.Violet);

        var page = Dom.Div("md-page");
        Dom.Mount("#app", page);
    }
}
```

Each control is an object with a `Root` node. Add the root to a container:

```csharp
page.Add(new Button("Save").Root);
```

Three rules apply to every control:

- `Root` is a `DomNode`. Add it, or set attributes on it.
- A control is set up at creation. Most settings are chainable methods
  (`Size`, `Name`, `Required`), and each returns the control.
- `Dom` has the plain helpers: `Div`, `Span`, `Paragraph`, `Link`, `Icon`,
  `Create`, `Mount`, `AppendToBody`, `ScrollTo`, `CurrentHash`, `CurrentPath`,
  `GetStorage`, `SetStorage`, `SetTheme`, `SetAccent`, `SetTitle`.

A control reports what the user did through chainable `On*` methods. Each one
returns the control, so the calls sit with the settings, and the handler gets
the value it needs rather than the DOM event:

```csharp
var email = new TextField("Email")
    .OnInput(value => Aot.Log("typed: " + value))
    .OnBlur(value => Aot.Log("left with: " + value));
```

`DomNode` has the DOM calls: `Add`, `SetText`, `SetHtml`, `SetAttr`, `Class`,
`RemoveClass`, `ToggleClass`, `Id`, `Style`, `Role`, `Aria`, `On`,
`OnValue`, `OnChecked`, `OnSubmit`, `OnKey`, `OnKeyDown`, `OnEnter`, `Focus`,
`ScrollIntoView`, `WithTooltip`, `SetDisabled`, `Value`, `Checked`, `Remove`,
`Detach`, `Dispose`.

`Dom.After(handler)` runs a handler once, after the current work, so the page
paints first. `Dom.After(ms, handler)` waits a delay in milliseconds. Both back
ends have the call: the page uses `setTimeout`, and this build reaches the same
timer through `dom.js`. A long page builds its parts in small batches with it:

```csharp
var next = 0;
void Batch()
{
    for (var end = Math.Min(next + 12, rows.Length); next < end; next++)
        page.Add(rows[next]);
    if (next < rows.Length) Dom.After(1, Batch);
}
Dom.After(1, Batch);
```

A `.razor` page may make the same call. The handler of a timer runs outside an
event, so the page calls `StateHasChanged()` to paint the values it now holds:

```csharp
private void StartJob()
{
    _busy = true;
    Dom.After(1200, () =>
    {
        _busy = false;
        _result = "The job finished after 1.2 s.";
        StateHasChanged();
    });
}
```

Event handlers paint by themselves, so they need no `StateHasChanged()` call.

`Detach` takes the element off the page and keeps its handlers, for a node that
goes back on the page. `Remove` is for a node that is done.

`Remove` takes the element off the page and frees the handlers on that node and
on every node under it, so a control that goes away for good leaves nothing
behind. C# drops the handler of each of those listeners, so a child does not
keep its control. A node that you remove cannot go back on the page with its
handlers: make a new one.

## Sizes

```csharp
public enum ControlSize { Small, Normal, Large }
```

Every control takes the global size unless it sets its own. A control with a `Size`
method also takes one of these to set its own size:

```csharp
page.Add(new Button("Small", ButtonVariant.Filled).Small().Root);
page.Add(new Button("Large", ButtonVariant.Filled).Large().Root);
```

Set one global size for the controls that set no size of their own:

```csharp
MaterialSize.Global;                        // ControlSize.Normal at the start
MaterialSize.SetGlobal(ControlSize.Small);  // every control without a size of its own
MaterialSize.SetGlobal("large");            // the same, by name
MaterialSize.Reset();                       // back to normal
MaterialSize.Changed += size => Aot.Log("size changed");
```

A control with `.Size(...)`, `.Small()` or `.Large()` keeps that size instead of
the global size:

```csharp
MaterialSize.SetGlobal(ControlSize.Small);
page.Add(new Button("Small", ButtonVariant.Filled).Root);             // uses small
page.Add(new TextField("Email").Size(ControlSize.Large).Root);      // stays large
```

A change of the global size updates the controls that are already on the page
and the controls made after it. A control that sets its own size keeps that size.

## Theme

```csharp
public enum ThemeMode { Light, Dark }
public enum Accent { Violet, Blue, Green, Orange, Rose, Teal, Indigo, Lime }
```

```csharp
MaterialTheme.Apply(ThemeMode.Dark, Accent.Green);
MaterialTheme.SetMode(ThemeMode.Light);      // keeps the accent
MaterialTheme.SetAccent(Accent.Rose);        // keeps the mode
MaterialTheme.SetDensity(ThemeDensity.Compact);
MaterialTheme.SetShape(ThemeShape.Large);
MaterialTheme.SetDirection(TextDirection.Rtl);
MaterialTheme.ApplySeed("#006c4c");           // returns false for other text
MaterialTheme.ClearSeed();                   // back to the accent palette
MaterialTheme.Changed += () => Aot.Log("theme changed");
```

`ApplySeed` takes a `#rgb` or `#rrggbb` seed colour for the accent. `SeedColor`
is the current seed in lowercase hex, and `HasSeed` says whether a seed is in
use. `SetAccent` and `Apply` clear the seed. `CssTokens()` returns the current
theme tokens as a text block a page can copy into its own stylesheet.

`material.css` sets the colour roles on `:root` for the light scheme and on
`[data-theme="dark"]` for the dark scheme. The accent sets `--md-accent`, and
`color-mix` derives the other roles from it: `--md-primary`,
`--md-primary-container`, `--md-secondary-container`,
`--md-tertiary-container` and the `--md-surface` scale, each with its
`--md-on-*` pair, plus `--md-outline`, `--md-error`, `--md-success` and
`--md-warning` with their containers. Set `data-theme`, `data-accent`
(`violet`, `blue`, `green`, `orange`, `rose`, `teal`, `indigo`, `lime`),
`data-density`, `data-shape` or `dir` on an element to scope a theme to it, or
override any `--md-*` property in CSS.

`ThemeProvider` wraps a box in its own scheme and accent, so a dark panel can
sit inside a light page:

```csharp
var box = new ThemeProvider(ThemeMode.Dark, Accent.Blue);
box.Add(new Button("Inside").Root);
page.Add(box.Root);
```

`MaterialLocale` carries the locale in use. `Use("de-DE")` switches it and
returns false for a name outside the seven locales. `Text("datagrid.rows")`
returns a built-in phrase in that locale, and `Text(key, args)` fills each
`{0}` placeholder from the arguments. `Digits("2026")` writes ASCII digits in
the digits of the locale, and `Number` and `ShortDate` format values. A locale
change repaints the built-in text of `DataGrid` paging, export, row details and
group controls, the `Table` row details labels, the date and time pickers, the
multi-select `SelectField` and `Autocomplete`, and the scheduler month and
editor controls on the page. Custom labels stay as you set them.

The `.razor` path uses the same `MaterialTheme` calls and has a
`ThemeProvider` component; see [RAZOR.md](../MaterialAOTWasm.Web/RAZOR.md).
Both demo sites show a theme playground with density, shape, direction, seed
colour and the token block, and the ThemeProvider examples.

## Actions

### Button

A Material 3 button with an optional leading icon.

```csharp
public Button(string label, ButtonVariant variant = ButtonVariant.Filled,
              Action? onClick = null, string? icon = null)
public enum ButtonVariant { Filled, Tonal, Outlined, Text, Elevated }
public enum ButtonType { Button, Submit }
```

```csharp
page.Add(new Button("Save", ButtonVariant.Filled, () => Aot.Log("saved"), "check").Root);
page.Add(new Button("Cancel", ButtonVariant.Text).Root);
page.Add(new Button("Send", ButtonVariant.Filled).Type(ButtonType.Submit).Root);
```

Members: `OnClick(Action)`, `Disabled()`, `FullWidth()`, `Type(ButtonType)`, `Submit()`,
`Size(ControlSize)`, `Small()`, `Large()`, `Id(string)`, `Tooltip(string)`.

### ButtonGroup

A row of buttons that share one variant and size, joined at the edges.

```csharp
public ButtonGroup(ButtonVariant variant = ButtonVariant.Outlined, bool vertical = false)
```

```csharp
var group = new ButtonGroup(ButtonVariant.Outlined);
group.Add("Save", () => Aot.Log("save"));
group.Add("Publish", () => Aot.Log("publish"), "rocket_launch");
page.Add(group.Root);
```

Members: `Add(string label, Action? onClick = null, string? icon = null)`,
`FullWidth()`, `Size(ControlSize)`.

### IconButton

A round icon action. `label` is the accessible name, and the tooltip.

```csharp
public IconButton(string icon, string label, Action? onClick = null,
                  IconButtonVariant variant = IconButtonVariant.Standard)
public enum IconButtonVariant { Standard, Filled, Tonal, Outlined }
```

```csharp
page.Add(new IconButton("favorite", "Favorite", () => Aot.Log("liked")).Root);
```

Members: `SetIcon(string)`, `SetLabel(string)`, `OnClick(Action)`,
`Selected(bool)`, `Size(ControlSize)`.

### Fab

The floating action button.

```csharp
public Fab(string icon, string? label = null, Action? onClick = null)
```

```csharp
page.Add(new Fab("add", "New item", () => Aot.Log("new")).Root);
page.Add(new Fab("edit").Bottom().Root);   // fixed to the page corner
```

Members: `Bottom()`, `Size(ControlSize)`, `Small()`, `Large()`.

### SplitButton

A main button with a menu on the side.

```csharp
public SplitButton(string label, Action? onClick = null, string? icon = null,
                   ButtonVariant variant = ButtonVariant.Filled)
```

```csharp
var split = new SplitButton("Publish", () => Aot.Log("publish"));
split.AddItem("Publish and close", "check", () => Aot.Log("publish and close"));
split.AddDivider();
split.AddItem("Schedule", "schedule", () => Aot.Log("schedule"));
page.Add(split.Root);
```

Members: `Menu`, `AddItem(string, string?, Action)`, `AddDivider()`,
`Size(ControlSize)`.

### ProgressButton

A button that shows a spinner while its work runs and blocks a second click.

```csharp
public ProgressButton(string label, Action work, ButtonVariant variant = ButtonVariant.Filled)
```

```csharp
var save = new ProgressButton("Save", () => Aot.Log("saved"));
page.Add(save.Root);
```

Members: `Busy(bool)` for work that ends later, `IsBusy`, `Root`. The spinner
shows only while `IsBusy` is true, so work that returns at once is too quick to
see it.

### SpeedDial

A fan of actions behind one button.

```csharp
public SpeedDial(string icon = "add", string label = "Quick actions")
```

```csharp
var dial = new SpeedDial();
dial.AddAction("note_add", "New note", () => Aot.Log("note"));
dial.AddAction("photo_camera", "New photo", () => Aot.Log("photo"));
page.Add(dial.Root);
```

Members: `AddAction(string icon, string label, Action)`, `Open()`, `Close()`,
`Size(ControlSize)`.

### ThemeToggle

A ready-made button that switches between light and dark.

```csharp
public ThemeToggle()
```

```csharp
var toggle = new ThemeToggle();
page.Add(toggle.Button.Root);
toggle.Sync();   // match the current theme when the page changes it
```

## Inputs

### Field

A label and a helper or error line around any node.

```csharp
public Field(string label, DomNode content, string? supporting = null,
             string? error = null, string className = "")
```

```csharp
var field = new Field("Notifications", new Switch("Email alerts").Root,
                      "You can change this later.");
page.Add(field.Root);
```

Members: `Root`, `Content`. An `error` takes the place of `supporting` and
marks the line in the error colour.

### Fieldset

A group of related fields with a legend, as a native `fieldset`.

```csharp
public Fieldset(string legend, string className = "")
```

```csharp
var group = new Fieldset("Notifications")
    .Add(new Switch("Email alerts", true).Root)
    .Add(new Switch("Product news").Root);
page.Add(group.Root);
```

Members: `Root`, `Legend`, `Body`, `Add(DomNode)`, `Add(params DomNode[])`,
`Size(ControlSize)`. `Legend` and `Body` are the legend and the body node, so
a page can set attributes on them.

### TextField

One line of text, with a floating label.

```csharp
public TextField(string label, TextFieldType type = TextFieldType.Text,
                 FieldVariant variant = FieldVariant.Outlined,
                 string? supporting = null, string? leadingIcon = null)
public enum FieldVariant { Outlined, Filled }
public enum TextFieldType { Text, Email, Password, Number, Search, Tel, Url, Date, Time, Month, Week, DateTimeLocal, Color }
```

```csharp
var email = new TextField("Email", TextFieldType.Email, FieldVariant.Outlined, "Work address", "mail")
    .Name("email")
    .Required()
    .OnInput(value => Aot.Log("typed: " + value));
page.Add(email.Root);
```

Members: `SetValue(string)`, `OnInput(Action<string>)`, `OnFocus(Action)`,
`OnBlur(Action<string>)`, `OnEnter(Action)`, `Name(string)`,
`Id(string)`, `Required()`, `MaxLength(int)`, `Error(string?)`,
`TrailingIcon(string, Action?)`, `Autocomplete(string)`, `Focus()`,
`Attribute(string, string)`, `Size(ControlSize)`, `Value`, `Input`.

### TextArea

Several lines of text.

```csharp
public TextArea(string label, int rows = 4, FieldVariant variant = FieldVariant.Outlined)
```

```csharp
page.Add(new TextArea("Notes", 6).OnInput(text => Aot.Log(text)).Root);
```

Members: `Name`, `Required`, `MaxLength`, `Error`, `OnInput`, `OnFocus`,
`OnBlur`, `OnEnter`, `Focus`, `Size`.

### Autocomplete

A text field with a suggestion list.

```csharp
public Autocomplete(string label, string[] options,
                    Action<string>? onChange = null, string? leadingIcon = "search")
```

```csharp
var city = new Autocomplete("City", new[] { "Oslo", "Oulu", "Oulu region" },
                            value => Aot.Log("city: " + value));
page.Add(city.Root);
```

Members: `Value`, `Values`, `SetValues(IEnumerable<string>)`,
`OnSelectionChanged(Action<IReadOnlyList<string>>)`, `OnChange(Action<string>)`,
`Disabled(bool)`, `Name`, `Required`, `Error`, `Size`.

Arrow keys move in the list, Enter picks, Escape closes. The part of each
option that matches the typed text is bold. The input is a combobox linked to
the listbox, with a live status for the count of picks.

**`Source`** replaces the fixed array with a function. The function runs on
each keystroke and returns the options for that text.

```csharp
var city = new Autocomplete("City", cities)
    .Source(text => cities.Where(c => c.StartsWith(text, StringComparison.OrdinalIgnoreCase))
                          .ToArray());
page.Add(city.Root);
```

**`Multi`** turns a pick into a chip in the field and keeps the list open. The
second number is the limit; 0 means no limit. `Values` returns the picks in pick
order. `SetValues` sets the picks without a callback, ignores unknown or
repeated values, and stops at the `Max` limit. `OnSelectionChanged` runs with the new list after a user pick
or chip removal; the older `OnChange` receives the same picks as a comma list,
and `Value` reads and writes that comma list. The panel is a multiselectable
listbox, the chips have a group label, and each chip has a labelled remove
button. Backspace or Delete in an empty field removes the last chip.

```csharp
var tags = new Autocomplete("Labels", new[] { "Design", "Docs", "Build" }, value => Aot.Log(value))
    .Multi(3)
    .SetValues(new[] { "Design" })
    .OnSelectionChanged(values => Aot.Log(string.Join(", ", values)));
page.Add(tags.Root);
```

### NumberField

A number field with its minus and its plus inside the field, over its end, so the row holds one control and not three.

```csharp
public NumberField(string label, double min = 0, double max = 100, double value = 0,
                   double step = 1, Action<double>? onChange = null, string? supporting = null)
```

```csharp
var seats = new NumberField("Seats", 1, 20, 3, 1, value => Aot.Log("seats: " + value));
page.Add(seats.Root);
```

Members: `Value`, `Set(double)`, `Input`, `Size`. A value below `min` or above
`max` is moved to the limit.

### TagInput

A text field that turns what you type into a chip when you press Enter.

```csharp
public TagInput(string label, int max = 8, Action<string[]>? onChange = null,
                string[]? initial = null)
```

```csharp
var labels = new TagInput("Labels", 5, tags => Aot.Log(string.Join(",", tags)),
                          new[] { "Design" });
page.Add(labels.Root);
```

Members: `Values`, `Add(string)`, `Remove(string)`. An empty tag, a tag that is
already there, or a tag above the limit is ignored.

### CopyButton

An icon button that copies text and flashes a check mark. It calls `onCopied`
after the copy, so the page can show a snackbar.

```csharp
public CopyButton(string text, string label = "Copy", Action? onCopied = null)
```

```csharp
var copy = new CopyButton("dotnet add package MaterialAOTWasm", "Copy the install command",
                          () => Aot.Log("copied"));
page.Add(copy.Root);
```

Members: `Size`. The copy uses a hidden textarea, so it works without a secure
context and without a permission prompt. The check mark shows only when the
browser reports that the copy happened.

### MaskedField

A field with a fixed pattern. In the pattern a `#` is a digit, and any other
character is a literal. The text is put into shape on blur or on Enter, not on
each key, so the caret does not jump while you type.

```csharp
public MaskedField(string label, string pattern, Action<string>? onChange = null,
                   string? supporting = null)
```

```csharp
var phone = new MaskedField("Phone", "(###) ###-####", value => Aot.Log(value));
page.Add(phone.Root);
```

Members: `Value` (with the pattern), `Digits`, `SetValue(string)`, `Input`,
`Root`. The pattern is the supporting text unless you pass your own.

### ColorField

A row of colour buttons with one chosen.

```csharp
public ColorField(string label, string selected, Action<string>? onChange = null,
                  string[]? colors = null)
```

```csharp
var color = new ColorField("Accent colour", "#6750a4", value => Aot.Log(value));
page.Add(color.Root);
```

Members: `Value`, `Root`. Without `colors` the field shows six colours.

### ColorPicker

A row of colour swatches with one chosen, and a hex field beside them.

```csharp
public ColorPicker(string label, string value, Action<string>? onChange = null)
```

```csharp
var accent = new ColorPicker("Accent", "#6750a4", value => Aot.Log("accent: " + value));
accent.Colors("#6750a4", "#0b57d0", "#146c2e");
page.Add(accent.Root);
```

Members: `Value`, `OnChange(Action<string>)`, `Colors(params string[])`,
`ShowInput(bool)`, `Disabled(bool)`, `SetValue(string)`, `Size(ControlSize)`,
`Small()`, `Large()`, `Input`, `Root`. The field reports on Enter and on a move
away, and only for `#rgb` or `#rrggbb`; the short form grows to the long form.
Without `Colors` the picker shows six colours of the theme.

### SelectField

A list of options, with one value or several values shown as chips.

```csharp
public SelectField(string label, string[] options, string? selected = null,
                   Action<string>? onChange = null,
                   FieldVariant variant = FieldVariant.Outlined)
```

```csharp
var size = new SelectField("Size", new[] { "Small", "Normal", "Large" }, "Normal",
                           value => Aot.Log("size: " + value));
page.Add(size.Root);
```

Members: `Value`, `OnChange(Action<string>)`, `Multi()`, `Values`,
`SetValues(IEnumerable<string>)`, `OnSelectionChanged(Action<IReadOnlyList<string>>)`,
`Disabled(bool)`, `Name`, `Required`, `Error`, `Size`, `Select`.

Single mode is a native select. `Multi()` swaps it for a combobox trigger that
opens a multiselectable listbox, with one removable chip per pick below the
control. `Values` gives the picks in pick order. `SetValues` sets the picks
without a callback and ignores unknown or repeated values. `OnSelectionChanged`
runs with the new list after a user pick or chip removal. `Value` reads and
writes the picks as a comma list in multi mode. Arrow keys, Home, End, Enter,
Space and Escape work on the trigger; removing a chip returns focus to it. A
polite status reads the count of picks, and the required rule clears when a
pick is added.

```csharp
var envs = new SelectField("Environments", new[] { "Dev", "Staging", "Prod" })
    .Multi()
    .SetValues(new[] { "Dev" })
    .OnSelectionChanged(values => Aot.Log(string.Join(", ", values)));
page.Add(envs.Root);
```

### SearchBar

A search field with a submit action.

```csharp
public SearchBar(string placeholder = "Search", Action<string>? onInput = null,
                 Action? onSubmit = null)
```

```csharp
var search = new SearchBar("Search controls", null, () => Aot.Log("search"));
page.Add(search.Root);
```

Members: `Value`, `Size`.

### FileField

A file picker that shows the chosen names. It has a clear button, and an audio
file gets play, pause and stop controls.

```csharp
public FileField(string label, string accept = "*/*", bool multiple = false,
                 Action<string[]>? onChange = null)
```

```csharp
page.Add(new FileField("Images", "image/*", true,
                       names => Aot.Log(names.Length + " files")).Root);
```

Members: `Files`, which gives the name, the `Size` in bytes and the `Type` of
each file, `OnFiles(Action<PickedFile[]>)`, `Clear`, `Required`, `Name`,
`Size`.
`Clear()` empties the input, stops the audio and sends the empty lists to the
callbacks. After a clear the user can pick the same file again. A selected file
whose type starts with `audio/`, or whose name has an audio extension, shows
Play, Pause and Stop. `Required()` puts the `required` attribute on the input
and the star on the label, as a required text field does. A form reset also
clears the field, stops its audio and lets go of its object URL. This includes
`MaterialForm.Reset()`, a button with `type="reset"` and a direct `form.reset()`
call.

### OtpField

A box per digit of a code.

```csharp
public OtpField(string label = "Verification code", int length = 6,
                Action<string>? onChange = null, Action<string>? onComplete = null,
                string? supporting = null)
```

```csharp
var code = new OtpField("Code", 6, null, value => Aot.Log("code: " + value));
page.Add(code.Root);
```

Members: `Value`, `IsComplete`, `Name`, `Error`, `Size`, `Focus`, `Clear`.

### MaterialForm

A form that groups fields and runs one submit handler.

```csharp
public MaterialForm(string? id = null)
```

```csharp
var form = new MaterialForm("signup")
    .Add(email.Root)
    .Add(new Button("Send").Submit().Root)
    .OnSubmit(() => Aot.Log("sent"));
page.Add(form.Root);
```

Members: `Add(DomNode)`, `OnSubmit(Action)`, `OnReset(Action)`, `NoValidate()`,
`Validate()`, `Reset()`, `SetError(DomNode, string?)`, `ClearErrors()`,
`HasErrors`, `Errors`.
`Reset()` resets the fields of the form, clears every error and runs
`OnReset(Action)`, so the page can put its own values back. A native reset, from
a button with `type="reset"` or a direct `form.reset()` call, also clears each
`FileField`, stops its audio and releases its object URL.

`SetError` shows your own message under the control you name, such as an
answer from your server. The list of messages sits at the end of the form, and
it takes no space while it is empty. A null message clears that one message.

```csharp
form.OnSubmit(async () =>
{
    var taken = await Api.EmailTaken(email.Value);
    if (taken)
    {
        form.SetError(email.Input, "This email is already registered.");
        return;
    }
});

// Typing clears the message again.
name.OnInput(_ => form.SetError(name.Input, null));
```

### ValidationProvider

Rules for the fields of one form. `Validate()` shows the messages and returns
`true` when every rule passes.

```csharp
public ValidationProvider(MaterialForm form, bool clearOnInput = true)
```

```csharp
var rules = new ValidationProvider(form)
    .Required(email, "Enter your email.")
    .Email(email)
    .Required(agree);
page.Add(new Button("Send", ButtonVariant.Filled, () => rules.Validate()).Root);
```

Members: `Required(TextField | TextArea | SelectField | Checkbox, string?)`,
`Email(TextField, string?)`, `Check(TextField | TextArea, Func<string, string?>)`,
`Validate()`, `Clear()`, `SetError(DomNode, string?)`.

`SetError` passes a message that comes from outside the rules to the form, and
`Clear()` removes those messages with the ones of the rules.

### RequiredMark

The star that marks a label as required, with the word for screen readers.
The fields above add it for you. Use it on a label you make yourself.

```csharp
public RequiredMark(bool required = true)
```

```csharp
var label = Dom.Span("md-required-label", "Delivery address");
label.Add(new RequiredMark().Root);
page.Add(label);
```

Members: `Show(bool)`, `Root`.

### RequiredLabel

A label with the required star, for a control that makes no label of its own,
such as a segmented control or a group of chips.

```csharp
public RequiredLabel(string text, bool required = true)
```

```csharp
page.Add(new RequiredLabel("Team size").Root);
page.Add(new Segmented(new[] { "1-5", "6-20" }, 0).Root);
```

Members: `Show(bool)`, `Mark`, `Root`.

### ErrorProvider

One error message per control that you name, with an icon. Use it for the
controls that keep no error text of their own, like a tag input or a group;
`ValidationProvider` covers the fields it knows.

```csharp
public ErrorProvider()
```

```csharp
var errors = new ErrorProvider();
page.Add(tags.Root);
page.Add(errors.Root);
errors.SetError(tags.Root, tags.Values.Length == 0 ? "Add one tag." : null);
```

Members: `SetError(DomNode, string?)`, `Message(DomNode)`, `Clear()`,
`HasErrors`, `Root`. `SetError` marks the control with `aria-invalid` and
`aria-describedby`, and a null message clears both. Add `Root` just after the
control: it holds one line per message and a line that is cleared takes no
space. It does not keep its own list of rules, so call `SetError` when the
value changes.

### FormModel<T>

Two-way binding between one model object and the controls of a form. A `Bind`
call reads the model into the control now, and writes the control back into
the model when the user changes it. `Rule` adds a rule as a lambda,
`Annotations` adds .NET data annotations, and `Validate` shows the messages
through an `ErrorProvider`. `IsValid`, `Errors` and `Reset` hold the state of
the form, as `MudForm` does.

```csharp
public FormModel(T model) where T : class
```

```csharp
var errors = new ErrorProvider();
var model = new FormModel<Profile>(new Profile())
    .ErrorsOn(errors)
    .Bind(name, m => m.Name, (m, value) => m.Name = value)
    .Bind(plan, m => m.Plan, (m, value) => m.Plan = value)
    .Bind(news, m => m.News, (m, value) => m.News = value)
    .Annotations(m => m.Name, name.Input,
        new RequiredAttribute { ErrorMessage = "Enter your name." },
        new MinLengthAttribute(2))
    .OnChange(m => summary.SetText(m.Name));

form.Add(name.Root).Add(plan.Root).Add(news.Root).Add(errors.Root);
form.OnSubmit(() =>
{
    if (model.Validate()) Aot.Log("saved " + model.Read().Name);
});
```

Members:

- `Bind(TextField | TextArea | SelectField, Func<T, string> get, Action<T, string> set)`
- `Bind(Switch | Checkbox, Func<T, bool> get, Action<T, bool> set)`
- `Bind(Slider, Func<T, int> get, Action<T, int> set)`
- `Bind(NumberField, Func<T, double> get, Action<T, double> set)`
- `Bind(DatePicker, Func<T, DateTime?> get, Action<T, DateTime?> set)`
- `Rule(Func<T, string?> check, DomNode control)`, `ErrorsOn(ErrorProvider)`
- `Annotations(Func<T, object?> value, DomNode control, params ValidationAttribute[] rules)`
- `Read()`, `Write()`, `SetModel(T)`, `Value`, `OnChange(Action<T>)`
- `Validate()`, `ClearErrors()`, `HasErrors`, `IsValid`, `Errors`, `Reset()`
- `SetError(DomNode, string?)`

`Read()` copies the controls into the model and returns it. `SetModel` replaces
the model and writes it into every control. `Validate()` reads the controls,
runs each rule and puts the messages on the provider; it returns `false` while
any rule fails. Rules run in the order you add them, and a later rule for the
same control replaces the earlier message. `Annotations` takes the model value
and the data annotation objects, such as `RequiredAttribute`, `RangeAttribute`
or your own `ValidationAttribute`. An ahead-of-time build has no type metadata,
so the page passes the annotation objects; it cannot read the attributes from
the model type. `NumberField` reports a user change through its `OnChange`, so a
binding to it needs no DOM event from the page, as with `DatePicker`.

`IsValid` is true while the form holds no error, and starts true. `Validate()`
sets it, and `ClearErrors()` makes it true again. `Errors` gives the message of
each broken control, one message per control, from the last `Validate()` and
from `SetError`. `HasErrors` is the opposite of `IsValid`. `Reset()` puts the
values from when each field was bound back into the model and the controls,
clears every message and runs `OnChange`, so the form starts again as it did at
the first `Bind`. `ErrorsOn(provider)` names the `ErrorProvider` that shows the
messages on the page.

## Selection

### Checkbox

```csharp
public Checkbox(string label, bool isChecked = false, Action<bool>? onChange = null)
```

```csharp
var agree = new Checkbox("I agree", false, on => Aot.Log("agree: " + on));
page.Add(agree.Root);
```

Members: `IsChecked`, `Required`, `Name`, `Error`, `Size`.

### RadioGroup

```csharp
public RadioGroup(string name, string[] options, string? selected = null,
                  Action<string>? onChange = null)
```

```csharp
page.Add(new RadioGroup("plan", new[] { "Free", "Team", "Business" }, "Team",
                        plan => Aot.Log("plan: " + plan)).Root);
```

Members: `Direction`, `Size`. `Direction(StackDirection.Horizontal)` puts the
choices in one row; `StackDirection.Vertical` (the default) stacks them in one
column.

### Switch

```csharp
public Switch(string label, bool isChecked = false, Action<bool>? onChange = null)
```

```csharp
var alerts = new Switch("Email alerts", true, on => Aot.Log("alerts: " + on));
page.Add(alerts.Root);
```

Members: `IsChecked`, `Name`, `Size`.

### Slider

```csharp
public Slider(string label, int min, int max, int value,
              Action<int>? onInput = null, string suffix = "")
```

```csharp
var volume = new Slider("Volume", 0, 100, 40, v => Aot.Log("volume: " + v), "%");
page.Add(volume.Root);
```

Members: `Value`, `SetValue(int)`, `OnChange(Action<int>)` for the value the
user let go of, `Name`, `Size`.

### RangeSlider

Two sliders for a low and a high value. Each is a normal `Slider`, and the low
one cannot pass the high one.

```csharp
public RangeSlider(string label, int min, int max, int low, int high,
                   Action<int, int>? onChange = null, string suffix = "")
```

```csharp
var price = new RangeSlider("Price", 0, 1000, 200, 800,
                            (low, high) => Aot.Log(low + " to " + high), " kr");
page.Add(price.Root);
```

Members: `Low`, `High`, `OnChange(Action<int, int>)` for the two values the user
let go of, `Root`.

### Chip

```csharp
public Chip(string label, string? icon = null, bool selected = false,
            bool filter = false, bool removable = false,
            Action<bool>? onToggle = null, Action? onRemove = null)
```

```csharp
page.Add(new Chip("Design", "palette", false, true, false, on => Aot.Log("design: " + on)).Root);
page.Add(new Chip("Old tag", null, false, false, true, null, () => Aot.Log("removed")).Root);
```

Members: `IsSelected`, `SetSelected(bool)`, `Size`, `Remove()`. `Remove` takes the
chip off the page and frees the handlers on its own buttons; `TagInput` and a
multi `Autocomplete` use it to drop a tag.

### ChipSet

A row of chips.

```csharp
public ChipSet()
```

```csharp
var chips = new ChipSet();
chips.Add(new Chip("One", null, true, true));
chips.Add(new Chip("Two", null, false, true));
page.Add(chips.Root);
```

Members: `Add(Chip)`.

### Rating

```csharp
public Rating(int value = 0, int max = 5, Action<int>? onChange = null)
```

```csharp
var rating = new Rating(3, 5, stars => Aot.Log("stars: " + stars));
page.Add(rating.Root);
```

Members: `Value`, `OnChange(Action<int>)` (returns `IDisposable`), `Size`.

### Segmented

A row of choices, one selected.

```csharp
public Segmented(string[] labels, int selected = 0,
                 Action<int>? onSelect = null, string? icon = null)
```

```csharp
page.Add(new Segmented(new[] { "Day", "Week", "Month" }, 1,
                       index => Aot.Log("range: " + index)).Root);
```

Members: `Selected`, `Select(int)`, `Choose(int)`, `Size`.

## Navigation

### Breadcrumbs

```csharp
public Breadcrumbs(string[] labels, string?[]? targets = null)
```

```csharp
page.Add(new Breadcrumbs(new[] { "Home", "Products", "Detail" },
                         new[] { "#home", "#products", null }).Root);
```

Members: `Size(ControlSize)`.

### Tabs

```csharp
public Tabs(string[] labels, DomNode[] contents, int selected = 0,
            string?[]? icons = null, string?[]? badges = null, bool[]? disabled = null)
```

```csharp
var tabs = new Tabs(new[] { "Overview", "Details", "History" },
                    new[] { Dom.Paragraph("md-text", "One."),
                            Dom.Paragraph("md-text", "Two."),
                            Dom.Paragraph("md-text", "Three.") },
                    icons: new string?[] { "home", "info", "schedule" },
                    badges: new string?[] { null, "3", null },
                    disabled: new bool[] { false, false, true })
    .Border()
    .Scrollable();
page.Add(tabs.Root);
tabs.Select(1);
```

The tab bar is laid out as MudBlazor lays out its tabs: uppercase tabs on the
surface, a 2px primary slider under the active tab, and a panel view below or
beside the bar. The arrow keys move between the enabled tabs, Home and End jump
to the ends, and Enter or Space chooses the focused tab. A disabled tab stays
out of the focus order and a click on it does nothing.

Members: `SelectedIndex`, `Select(int)`, `Position(TabPosition)`, `Centered`,
`Grow`, `Scrollable`, `Border`, `Outlined`, `Rounded`, `HideSlider`,
`KeepPanelsAlive`, `Disabled(int, bool)`, `Disabled(bool)`, `OnSelect(Action<int>)`,
`Size`. `TabPosition` is `Top`, `Bottom`, `Start` or `End`. `KeepPanelsAlive` is
false by default: only the shown panel holds its content in the page.

### Pagination

```csharp
public Pagination(int pages, int current = 1, Action<int>? onSelect = null)
```

```csharp
page.Add(new Pagination(9, 1, pageNumber => Aot.Log("page: " + pageNumber)).Root);
```

Members: `Current`, `Select(int)`, `Size`.

### Accordion

```csharp
public Accordion(string title, DomNode content, bool open = false)
```

```csharp
page.Add(new Accordion("Shipping", Dom.Paragraph("md-text", "Ships in 2 days.")).Root);
```

Members: `OnToggle(Action<bool>)`, `Size(ControlSize)`, `Root`.

### NavigationRail

A vertical strip of destinations.

```csharp
public NavigationRail()
```

```csharp
var rail = new NavigationRail();
rail.AddItem("home", "Home", "overview", true);
rail.AddItem("widgets", "Parts", "parts");
page.Add(rail.Root);
```

Members: `AddItem(string icon, string label, string targetId, bool active)`,
`OnSelect(Action<string>)`, `Size(ControlSize)`, `Header`, `Items`, `Footer`.

### NavigationBar

A bottom bar of destinations.

```csharp
public NavigationBar()
```

```csharp
var bar = new NavigationBar();
bar.AddItem("home", "Home", "overview", true);
bar.AddItem("settings", "Settings", "settings");
page.Add(bar.Root);
```

Members: `AddItem(string icon, string label, string targetId, bool active)`,
`OnSelect(Action<string>)`, `Size(ControlSize)`.

### ResponsiveNav

One list of links, shown as a rail on a wide page and as a bottom bar under
905px. The switch is CSS, so there is no resize handler.

```csharp
public ResponsiveNav()
```

```csharp
var nav = new ResponsiveNav()
    .AddItem("home", "Home", "overview", true)
    .AddItem("widgets", "Parts", "components");
page.Add(nav.Root);
```

Members: `AddItem(icon, label, targetId, active)`, `OnSelect(Action<string>)`,
`Bar`, `Rail`, `Root`.

### NavMenu

A vertical menu of links, with optional groups that open and close.

```csharp
public NavMenu(string? title = null, string? icon = null)
```

```csharp
var menu = new NavMenu("Workspace", "menu");
menu.Add("home", "Overview", "overview", true);
menu.Add("widgets", "Components", "components");
var settings = menu.AddGroup("Settings", "settings");
settings.Add("person", "Profile", "profile");
page.Add(menu.Root);
```

Members: `Add(icon, label, targetId, active)`, `AddGroup(label, icon, open)`,
`OnSelect(Action<string>)`, `SetActive(targetId)`. A group has `Add(...)`,
`Open()`, `Close()`, `Toggle()`, `IsOpen`.

### TableOfContents

A list of page links with a marked item.

```csharp
public TableOfContents(string title = "On this page")
```

```csharp
var contents = new TableOfContents()
    .Add("Buttons", "buttons")
    .Add("Fields", "fields")
    .SetActive("fields");
page.Add(contents.Root);
```

Members: `Add(label, targetId)`, `SetActive(targetId)`, `Size(ControlSize)`, `Root`. A click marks
its own link. The list does not follow the scroll position: call `SetActive`
when the page knows which section is on screen.

### AnchorBar

A sticky row of anchor links. On a narrow page the row scrolls sideways.

```csharp
public AnchorBar(string label = "On this page")
```

```csharp
var anchors = new AnchorBar();
anchors.Add("Overview", "overview").Add("Parts", "components");
page.Add(anchors.Root);
```

Members: `Add(label, targetId)`, `Root`. Put it inside a page that scrolls, so
it can stay at the top.

### Wizard

Steps, one page at a time, and a Back and Next button.

```csharp
public Wizard(string[] titles, Action? onFinish = null)
```

```csharp
var wizard = new Wizard(new[] { "Name", "Details", "Finish" }, () => Aot.Log("done"))
    .Add(Dom.Paragraph("md-text", "Step 1: choose a name."))
    .Add(Dom.Paragraph("md-text", "Step 2: add the details."))
    .Add(Dom.Paragraph("md-text", "Step 3: review."));
page.Add(wizard.Root);
```

Members: `Add(DomNode page)`, `Next()`, `Back()`, `GoTo(int)`, `Cancel()`,
`OnStep(Action<int>)`, `OnBack(Action)`, `OnCancel(Action)`, `Step`, `Count`,
`Body`, `Size(ControlSize)`, `Root`. `Cancel()` tells the page that the user left the wizard. Add one page for each title. On the last page Next calls the
finish action instead of moving on.

### Stepper

A row of numbered steps.

```csharp
public Stepper(string[] steps, int active = 0)
```

```csharp
page.Add(new Stepper(new[] { "Cart", "Address", "Payment" }, 1).Root);
```

Members: `Size(ControlSize)`.

### ScrollToTop

A button in the corner of the page. It shows after the page scrolls down, and
takes the page back to the top.

```csharp
public ScrollToTop(string icon = "arrow_upward", string label = "Back to top")
```

```csharp
page.Add(new ScrollToTop().Root);
```

Members: `Root`. A click goes to the top of the page with a smooth scroll.

## Data display

### Highlighter

Text with each part that matches a term marked, as a search result shows it.

```csharp
public Highlighter(string text, string? term = null)
```

```csharp
page.Add(new Highlighter("The Material 3 design system", "design").Root);
```

Members: `Text(string)`, `Term(string?)`, `CaseSensitive(bool)`, `Remove`.

### Image

A picture with a shape and a frame, so the layout does not move while it loads.

```csharp
public Image(string src, string alt = "")
public enum ImageFit { Cover, Contain }
public enum ImageRadius { None, Small, Normal, Large, Circle }
public enum ImageLoading { Lazy, Eager }
```

```csharp
page.Add(new Image("cover.png", "A cover").Width("160px").Radius(ImageRadius.Large).Root);
```

Members: `Alt`, `Width`, `Height`, `Fit(ImageFit)`, `Radius(ImageRadius)`,
`Loading(ImageLoading)`, `Remove`.

### Element

A box for any content, as a link when it has an address.

```csharp
public Element(string? href = null)
```

```csharp
page.Add(new Element().Class("md-pill").Add(Dom.Span("md-text", "A box")).Root);
page.Add(new Element("#data").Class("md-pill").Text("A box that is a link").Root);
```

Members: `Add(DomNode)`, `Text(string)`, `Target(string)`, `Class(string)`,
`Remove`.

### Link

A text link, with the colour and the underline of Material 3.

```csharp
public Link(string text, string href)
```

```csharp
page.Add(new Link("Read the guide", "#guide").Root);
page.Add(new Link("Open the docs", "https://learn.microsoft.com").External().Root);
page.Add(new Link("Not yet", "#soon").Disabled().Root);
```

Members: `Text(string)`, `Href(string)`, `Target(string)`, `External(bool)`,
`Underline(bool)`, `Disabled(bool)`, `Size(ControlSize)`, `Small()`, `Large()`,
`Remove`, `Root`. `External` opens the link in a new tab and keeps the new page
from the old one. `Underline(false)` draws the line on hover only. A disabled
link has no address, so it goes nowhere.

### AvatarGroup

A row of avatars that overlap, with a count for the people beyond the limit.

```csharp
public AvatarGroup()
```

```csharp
var group = new AvatarGroup().Max(3).Count(12);
group.Add(new Avatar("AL").Root);
group.Add(new Avatar("BK").Root);
page.Add(group.Root);
```

Members: `Add(DomNode)`, `Max(int)`, `Count(int)`, `Size(ControlSize)`, `Remove`.

### Chart

A small chart of numbers: a line, bars, a filled band, scatter points or a donut ring.
It can show one set of values or several named series, with a value tip on hover
and on keyboard focus.

```csharp
public Chart(params double[] values)
public Chart(IEnumerable<double> values)
public enum ChartVariant { Line, Bar, Area, Scatter, Donut }
public sealed class ChartSeries(string name, IEnumerable<double> values, string? color = null)
```

```csharp
page.Add(new Chart(12, 18, 9, 26, 22).Label("Requests").Root);
page.Add(new Chart(new[] { 2d, 5d, 1d, 4d }).Variant(ChartVariant.Bar).ShowGrid(false).Root);
page.Add(new Chart(7).Variant(ChartVariant.Area).Color("#6750a4").Height(120).Root);
page.Add(new Chart(4, 9, 6, 14).Variant(ChartVariant.Scatter).Label("Latency").Root);
page.Add(new Chart(38, 27, 20, 15).Variant(ChartVariant.Donut).Label("Traffic").Root);
page.Add(new Chart().Label("Orders and refunds")
    .AddSeries("Orders", 12, 18, 9, 26)
    .AddSeries("Refunds", 4, 9, 3, 11).Root);
page.Add(new Chart().AddSeries(new ChartSeries("Target", new[] { 10d, 20d, 30d }, "#6750a4")).Root);
```

Members: `SetValues(IEnumerable<double>)`, `AddValue(double)`, `AddValues(params double[])`,
`Push(double, int maxCount = 0)`, `Shift(double)`, `StartLive(Func<double>, int milliseconds = 1000)`,
`StopLive()`, `Remove()`, `Variant(ChartVariant)`, `Height(int)`, `Label(string)`, `Color(string)`,
`ShowGrid(bool)`, `Size(ControlSize)`, `Small()`, `Large()`, `AddSeries(string, params double[])`,
`AddSeries(ChartSeries)`, `SetSeries(IEnumerable<ChartSeries>)`, `Root`, `Plot`, `Count`, `Series`.
The picture is one block of SVG text inside `Plot`, so the page needs no SVG
element of its own. An empty list draws the baseline and the grid alone, and one
value draws a short mark. A donut adds the positive values into one ring and
keeps the track behind them. `Push` with a `maxCount` above zero keeps a moving
window of that many values, and `StartLive` calls its function on a timer until
`StopLive` or `Remove` is called. The `.razor` control has `Push`, `AddValues`,
`Shift`, `StartLive` and `StopLive` methods too, and stops its timer on dispose.

A chart with named series draws those series in place of the unnamed values. Each
series has a theme colour from a four-colour palette, or the colour of its
`ChartSeries`. A donut draws the first series. Every point, bar and slice has a
focusable target: a pointer hover or a keyboard focus shows a value tip, and the
accessible name lists every series and its numbers.

### ReportViewer

A viewer for an RDLC report. It draws the report definition and the data you
give it as pages of paper in the page. It needs no server and no report engine.

```csharp
public ReportViewer(string? definition)
public ReportViewer(string? definition, params string[] columns)
```

```csharp
var viewer = new ReportViewer(definition, "Region", "Amount")
    .Rows(new[] { "North", "1200" }, new[] { "South", "800" })
    .Parameter("Title", "Quarterly sales");
page.Add(viewer.Root);
```

Members: `SetDefinition(string)`, `Columns(params string[])`, `Rows(params string[][])`,
`Parameters(IReadOnlyDictionary<string, string>)`, `Parameter(string, string)`,
`Label(string)`, `EmptyText(string)`, `Draw()`, `Size(ControlSize)`, `Small()`,
`Large()`, `Remove()`, `Root`.

`Rdl.Render(definition, parameters, columns, rows)` draws the same HTML without
a control, on either path. The reader takes the common parts of RDL 2005, 2008
and 2016: page width, height and margins; page headers and footers; text boxes
with runs, styles, borders and number or date formats; lines; rectangles with
nested items; images from a URL, base64 data or an embedded image; and `Tablix`
tables with column widths, detail and group rows, group headers and footers,
sort expressions, repeated header rows and page breaks. Expressions cover
`Fields!Name.Value`,
`Parameters!Name.Value`, `Globals!ReportName`, `Globals!PageNumber` and
`Globals!TotalPages`, the aggregates `Sum`, `Avg`, `Count`, `CountDistinct`,
`Min`, `Max`, `First` and `Last`, `CountRows`, `IIF`, string functions,
`Format`, `FormatNumber`, `FormatPercent` and `FormatDateTime`, arithmetic,
comparison and `And`/`Or`/`Not`.

The page header and footer draw at the top and the bottom of the usable page
area, inside the margins. The body takes the space between them. A header or
footer sees the report-wide rows for aggregates, and `Globals!PageNumber` and
`Globals!TotalPages` give the number of its page and the count of pages.
`PrintOnFirstPage` and `PrintOnLastPage` hide a header or footer on the first or
the last page. When hidden, it still keeps its height on that page. Subreports,
charts, gauges, maps, dynamic columns and nested tables draw nothing.
Expressions that name another report item or a custom code function give an
empty text.

A `.razor` page uses `<ReportViewer Definition="..." Columns="..." Rows="..." Parameters="..." />`.

### TreeView

A nested list. A row with children opens and closes on a click, and the caret
turns. It is CSS and one event per row, with no JavaScript.

```csharp
public TreeView(string className = "")
```

```csharp
var tree = new TreeView();
var site = tree.Add("MaterialWasm", "folder", true);
site.Add("Components");
var inner = site.Add("Site", "folder");
inner.Add("Chrome.cs");
page.Add(tree.Root);
```

Members: `Add(TreeItem)`, and `Add(string label, string? icon = null, bool open = false)`,
which returns the new row so children can go straight onto it. `OnToggle(Action<TreeItem, bool>)`,
`OnSelect(Action<TreeItem>)` and `OnActivate(Action<TreeItem>)` hear every row.

### TreeItem

One row of a `TreeView`.

```csharp
public TreeItem(string label, string? icon = null, bool open = false)
```

```csharp
var item = new TreeItem("Docs", "folder");
item.Add("README.md");
page.Add(item.Root);
```

Members: `Add(TreeItem)`, `Add(string label, string? icon = null, bool open = false)`,
`Children` for other content, `OnToggle(Action<bool>)`, `OnSelect(Action)`,
`OnActivate(Action)`, `Root`. The first child puts a caret on the row. A double
click of the row is the activate call, and Enter opens it.

### Stat

A label, a big number and an optional trend.

```csharp
public Stat(string label, string value, string? trend = null, StatTone tone = StatTone.Neutral)
public enum StatTone { Neutral, Positive, Negative }
```

```csharp
page.Add(new Stat("Downloads", "12,404", "+8% this week", StatTone.Positive).Root);
```

A positive tone colours the trend green, a negative tone red.

Members: `Size(ControlSize)`.

### DescriptionList

Label and value pairs, in two columns. Under 600px the value moves below the
label.

```csharp
public DescriptionList()
```

```csharp
var details = new DescriptionList()
    .Add("Package", "MaterialAOTWasm 0.4.2")
    .Add("Runtime", "NativeAOT-LLVM, wasm32");
page.Add(details.Root);
```

Members: `Add(string label, string value)` and `Add(string label, DomNode value)`.

### Calendar

A month grid. Each day is a button, and a pick calls your handler.

```csharp
public Calendar(DateTime month, Action<DateTime>? onPick = null)
```

```csharp
var calendar = new Calendar(DateTime.Today, day => Aot.Log("picked " + day.Day));
page.Add(calendar.Root);
```

Members: `Month`, `Selected`, `SetMonth(DateTime)`, `OnMonthChange(Action<DateTime>)`.
The arrow buttons move one month back or forward. The week starts on Monday.

### CalendarScheduler

A full-size month scheduler. Each day cell lists its events; the side panel
shows the selected day. Adding or editing an event opens a modal dialog, and
the dialog also holds the delete action for an existing event. The callbacks
report an add, an edit or a delete and receive a copy of the event.

```csharp
public CalendarScheduler(DateTime? month = null)
public ScheduleEvent(string title, DateTime date, TimeSpan start, TimeSpan end, string? details = null, int id = 0)
```

```csharp
var scheduler = new CalendarScheduler(DateTime.Today)
    .SetEvents(new[]
    {
        new ScheduleEvent("Design review", DateTime.Today,
            new TimeSpan(10, 0, 0), new TimeSpan(11, 0, 0)),
    })
    .OnAdd(item => Aot.Log("added " + item.Title))
    .OnEdit(item => Aot.Log("saved " + item.Title))
    .OnDelete(item => Aot.Log("deleted " + item.Title));
page.Add(scheduler.Root);
```

Members: `Month`, `SelectedDate`, `Events`, `SetEvents(IEnumerable<ScheduleEvent>)`,
`AddEvent`, `UpdateEvent`, `RemoveEvent`, `SetMonth`, `SelectDate`, `NewEvent`,
`EditEvent`, `OnAdd`, `OnEdit`, `OnDelete`, `OnSelectDate`, `OnMonthChange`.
The week starts on Monday. An event id of zero gets the next id. The month
title, month arrows, Today button, weekday names, day labels and editor dialog
follow `MaterialLocale`. The `.razor` control takes the same events through `Events`
and the same callbacks as `EventCallback` parameters.

### Card

```csharp
public Card(CardVariant variant = CardVariant.Elevated, string tag = "article")
public enum CardVariant { Elevated, Filled, Outlined }
```

```csharp
var card = new Card(CardVariant.Outlined)
    .Title("Release 0.4.2")
    .Subtitle("Ahead-of-time package")
    .Body("One wasm module, no JavaScript framework.")
    .Actions(new Button("Open", ButtonVariant.Text, () => Aot.Log("open")).Root);
page.Add(card.Root);
```

Members: `Content`, `Media(DomNode)`, `Image(string src, string alt)`,
`Title(string)`, `Subtitle(string)`, `Body(string | DomNode)`,
`Actions(params DomNode[])`, `Id(string)`, `Size(ControlSize)`.

### ListItem

```csharp
public ListItem(string headline, string? supporting = null, string? leadingIcon = null,
                DomNode? trailing = null, Action? onClick = null)
```

```csharp
page.Add(new ListItem("Build passed", "42 s", "check_circle", null,
                      () => Aot.Log("build")).Root);
```

Members: `Root`.

### MaterialList

```csharp
public MaterialList()
```

```csharp
var list = new MaterialList();
list.Add(new ListItem("Theme", "Light scheme", "palette"));
list.Add(new ListItem("Build", "Passed", "check_circle"));
page.Add(list.Root);
```

Members: `Add(ListItem)`, `Add(DomNode)`, `Size(ControlSize)`, `Small()`,
`Large()`.

### Table

```csharp
public Table(params string[] headers)
```

```csharp
var table = new Table("Name", "Owner", "State").Sortable();
table.AddRow("Site", "Pearlve", "Live");
table.AddRow("Docs", "Pearlve", "Draft");
page.Add(table.Root);
```

Members: `Sortable()`, `Selectable(Action<int>?)`, `AddRow(params string[])`,
`AddRow(params DomNode[])`, `RemoveRow(DomNode)`, `Id(string)`, `Body`,
`RowDetails(DomNode, DomNode, bool)`, `DetailOf(DomNode)`, `HasRowDetails`,
`ColumnCount`, `Size(ControlSize)`, `Small()`, `Large()`, `RowHeight(int)`,
`OnSort(Action<int, bool>)`, `OnRowClick(Action<DomNode>)`,
`OnRowDoubleClick(Action<DomNode>)`, `SelectableRows(Action<DomNode?>?)`,
`ClearSelection()`, `SelectedRow`.
`RemoveRow` takes the row off the table and frees the handler of its checkbox.

`Size` gives the table the same small, normal and large scale as the buttons,
fields and tabs. `RowHeight` sets the height of a row in pixels; 0 goes back to
the default, which the content decides.

Rows answer a click, a double click, and a single selection:

```csharp
var table = new Table("Name", "Owner")
    .Small()
    .RowHeight(40)
    .OnRowClick(row => Ui.Notify("Clicked."))
    .OnRowDoubleClick(row => Ui.Notify("Opened."))
    .SelectableRows(row => Ui.Notify(row is null ? "None" : "Chosen."));
```

`SelectableRows` keeps one row selected and marks it with the same style as a
checked row. It is separate from `Selectable`, whose checkboxes hold many rows at
once and report a count. `ClearSelection` drops the selected row and calls the
handler with null.

A row can open a detail row under itself:

```csharp
var table = new Table("Name", "Owner", "State");
var row = table.AddRow("Site", "Pearlve", "Live");
table.RowDetails(row, new DescriptionList()
    .Add("Built", "Today")
    .Add("Size", "2.1 MB")
    .Root);
```

The first call adds a chevron column and an empty cell to every row that has no
details, so the columns stay lined up. The chevron opens and closes the detail
row, and the detail row spans every column. The row details labels follow
`MaterialLocale`. `RowDetails` returns a handle with
`Expand()`, `Collapse()`, `Toggle()`, `IsExpanded`, `Root` (the `tr`), `Row`,
`Content` (the `td`) and `Remove()`. `Remove()` frees the chevron handler before
the row leaves. A sort puts each detail row back under its own row.

### DataGrid

A table with a text filter and pages.

```csharp
public DataGrid(params string[] headers)
public DataGrid(int pageSize, params string[] headers)
```

```csharp
var grid = new DataGrid(5, "Name", "Owner", "State")
    .AddRow("Site", "Pearlve", "Live")
    .AddRow("Docs", "Ada", "Draft");

grid.Search("site");      // keeps the rows that hold the text
grid.Next();
page.Add(grid.Root);
```

Members: `AddRow(params string[] cells)`, `SetRows(IEnumerable<string[]>)`,
`PageSize(int)`, `PageSizes(params int[])`, `OnPageSize(Action<int>)`,
`Search(string)`, `Details(Func<string[], DomNode>)`, `Next()`,
`Previous()`, `RowCount`, `Total`, `RowsPerPage`, `Count`, `Page`, `PageCount`,
`HasRowDetails`, `SaveView(string)`, `ApplyView(string)`, `DeleteView(string)`,
`SavedViews`, `ResizableColumns(bool = true)`, `ColumnWidth(int, int)`,
`PinColumns(int, int = 0, int = 160)`, `Exportable(bool = true)`,
`ExportFileName(string?)`, `ToCsv(bool = true)`, `ExportCsv(string? = null)`,
`GroupBy(int)`, `Summarize(int, SummaryKind)`, `ClearSummaries()`,
`GroupColumn`, `Summaries`, `IsGroupCollapsed(string)`, `CollapseGroup(string)`,
`ExpandGroup(string)`, `ToggleGroup(string)`,
`Size(ControlSize)`, `Small()`, `Large()`, `RowHeight(int)`,
`OnRowClick(Action<string[]>)`, `OnRowDoubleClick(Action<string[]>)`,
`SelectableRows(Action<string[]?>?)`, `OnPage(Action<int>)`,
`OnSearch(Action<string>)`, `ClearSelection()`, `SelectedRow`,
`Element` (the `table`), `Root`.
When a row is clicked, the handler receives the values of that row, so it needs
no index into the page. A new page or filter keeps the selection, and `SetRows`
clears it. A page size of 0 shows every row. Search resets
to page 1. The footer shows the count and two buttons, and a button is disabled
at the first or last page. Row nodes are made once and used again for the next
page or filter, so a fast search adds no node. Table rows carry banded colours;
a grid hides its spare rows with the `hidden` attribute, so the bands skip them
and stay right after a filter or a page change.

The footer names the rows on screen and the total, as in `1–10 of 137 rows`, and
it holds a select for the number of rows per page. `PageSizes` sets the choices,
and 0 means all rows. The footer text and the Export CSV button follow
`MaterialLocale`:

```csharp
var grid = new DataGrid(10, "Package", "Owner")
    .PageSizes(10, 25, 50, 0)
    .OnPageSize(size => Ui.Notify("Showing " + size + " rows."));
```

`Total` is every row, before the filter; `Count` is the rows that pass it.

`Details` gives every row a chevron that opens a detail row under it:

```csharp
var grid = new DataGrid(5, "Package", "Owner", "State")
    .AddRow("Site", "Pearlve", "Live")
    .Details(values => new DescriptionList()
        .Add("Package", values[0])
        .Add("Owner", values[1])
        .Root);
```

The build function runs each time a row opens, so the detail always matches the
values on screen. A new page or filter closes the open detail, and the content is
built again on the next open. The detail row spans every column and the chevron
turns to point down while it is open. The row details labels follow
`MaterialLocale`.

`SaveView` keeps the current filter, row count and page under a name.
`ApplyView` restores them and returns false for a name that was never saved.
`DeleteView` removes one view, and `SavedViews` lists the names in order.

```csharp
var grid = new DataGrid(3, "Name", "Region", "Status")
    .ResizableColumns()
    .ColumnWidth(0, 160)
    .AddRow("api-1", "eu-west-1", "Healthy");
grid.SaveView("Healthy");
grid.Search("worker");
grid.ApplyView("Healthy"); // brings back the filter, row count and page
grid.DeleteView("Healthy");
```

`ResizableColumns` adds a drag handle to each heading and a `colgroup` for the
column widths. `ColumnWidth(column, pixels)` sets one width from code, and 0 goes
back to automatic. The `.razor` grid takes `ResizableColumns="true"`.

`PinColumns(leading, trailing, width)` pins that many columns at the start and
end of the grid, so they stay in view while the table scrolls sideways. A pinned
column uses its `ColumnWidth` when set, or the width given here. Pinned cells
cut long text with an ellipsis, and the chevron column joins the start group
when row details are on. `Exportable()` adds an Export CSV button to the footer.
`ExportFileName("orders.csv")` changes its file name. `ToCsv()` returns the
headers and the rows that pass the filter as CSV text. `ExportCsv(fileName)`
downloads the same text and returns false when the page could not start the
download. Formula cells are guarded with a leading apostrophe by default.

`GroupBy(column)` groups the rows by the text of one column. Each group starts
with a header row that holds a chevron, the group label and the row count, and
the rows follow in the order they came. Groups show in the order of their first
row. A click on the header closes or opens the group, so its rows and summary
row carry the `hidden` attribute while it is closed. `CollapseGroup`,
`ExpandGroup`, `ToggleGroup` and `IsGroupCollapsed` do the same from code, and
the closed state stays across pages and filters. `Summarize(column, kind)` adds
a summary row at the end of each group with `Count`, `Sum`, `Average`, `Min` or
`Max`; number kinds read the cells as numbers and skip other cells. A summary
uses the rows of the whole group that pass the filter. `ClearSummaries` removes
the rows, and `GroupBy(-1)` shows the flat rows again. A page still counts data
rows, so a group that crosses a page edge shows its header and summary on both
pages. `GroupBy(column)` accepts -1 to clear the groups. Group labels, summary
labels and the toggle text follow `MaterialLocale`.

```csharp
var grid = new DataGrid(0, "Region", "Service", "Requests")
    .GroupBy(0)
    .Summarize(2, SummaryKind.Sum)
    .AddRow("eu-west-1", "api-1", "120")
    .AddRow("eu-west-1", "worker-1", "80");
```

### TreeTable

A table whose rows open and close like a tree. The first cell of a row with
children holds a chevron, and each child is indented by its depth.

```csharp
public TreeTable(params string[] headers)
```

```csharp
var tree = new TreeTable("Name", "Kind", "Size");
var src = tree.Add("src", "folder", "—");
var components = src.Add("Components", "folder", "—");
components.Add("Button.cs", "file", "18 KB");
src.Add("Program.cs", "file", "2 KB");
components.Expanded(false);
page.Add(tree.Root);
```

Members: `Add(params string[] cells)`, `Add(TreeRow parent, params string[] cells)`,
`OnSelect(Action<TreeRow>)`, `OnToggle(Action<TreeRow, bool>)`, `RowCount`, `Root`.

A `.razor` page uses `<TreeTable Headers="..." Rows="..." />` with one
`TreeTable.TreeRow` per row. `Add(cells)` adds a child, `Expanded(false)` closes
it, and `OnSelect` and `OnToggle` report the row. Collapsed children keep the
`hidden` attribute, as the C# table keeps them.

### TreeRow

One row of a `TreeTable`, with the cells, its children and its open state.

Members: `Cells`, `Parent`, `Children`, `Depth`, `IsExpanded`, `IsVisible`,
`HasChildren`, `Expanded(bool)`, `Root`.

### VirtualTable

A table of many rows in a scroll box. The row maker runs when a row comes into
view, so a thousand rows cost about the rows on screen.

```csharp
public VirtualTable(string[] headers, int rowCount,
                    Func<int, string[]>? values = null, string height = "320px",
                    double rowHeight = 40, Action<int>? onRowClick = null)
```

```csharp
var table = new VirtualTable(
    new[] { "Name", "Region", "Status" },
    500,
    index => new[] { "api-" + index, "eu-west-1", "Healthy" },
    "220px",
    40,
    row => Aot.Log("row " + row));
page.Add(table.Root);
```

Members: `Root`, `Header`, `Body` (the `VirtualList`), `RowCount`. Each cell is a
span in a grid row with the same number of columns as the headings.

A `.razor` page uses `<VirtualTable Headers="..." RowCount="500" Values="Cells" />`
with `Height`, `RowHeight` and `OnRowClick`. Both controls make the rows near the
viewport and take the far rows off the page, so a table of a thousand rows holds
about the rows on screen.

### VirtualList

A long list in a scroll box. The page makes a row when that row comes into view
and takes it off when it leaves, so the page holds about fifteen rows of a
thousand. Ten thousand rows cost about the rows in view, not ten thousand rows.

```csharp
public VirtualList(int count, string height = "360px",
                   Func<int, DomNode>? renderItem = null, double rowHeight = 44)
```

```csharp
var list = new VirtualList(1000, "320px",
    index => new ListItem("Row " + index, "Detail").Root);
page.Add(list.Root);
```

Members: `Count`, `Items`, `Root`. Without `renderItem` each row shows
"Row 1", "Row 2" and so on.

`rowHeight` is the guess for a row that has not been on the page yet. The C#
control measures each row it makes and keeps the top of every row from those
heights, so a row keeps its own height and a tall row pushes the rows below it
down. The heights settle as the user looks at the list. The `.razor` control uses
`Count`, `Height`, `RowHeight` and `ItemTemplate`: it builds only the rows near
the scroll position, and `RowHeight` is the height of a row that is not in the
page yet. A scroll moves the window and builds the rows that come into view.

### Carousel

```csharp
public Carousel(DomNode[] slides, bool controls = true)
```

```csharp
var carousel = new Carousel(new[]
{
    new Card().Title("One").Root,
    new Card().Title("Two").Root,
});
page.Add(carousel.Root);
carousel.Next();
```

Members: `Index`, `Select(int)`, `Next()`, `Previous()`, `OnChange(Action<int>)`
for a new slide.

### Timeline

```csharp
public Timeline()
```

```csharp
var timeline = new Timeline();
timeline.Add("Order placed", "09:12", null, "check_circle", true);
timeline.Add("Shipped", "11:40", "Left the warehouse.", "local_shipping");
page.Add(timeline.Root);
```

Members: `Add(string title, string? time, string? body, string? icon, bool done)`,
`Size(ControlSize)`.

### ExpansionCard

```csharp
public ExpansionCard(string title, DomNode content, bool open = false)
```

```csharp
page.Add(new ExpansionCard("Details",
                           Dom.Paragraph("md-text", "Built with NativeAOT-LLVM.")).Root);
```

Members: `OnToggle(Action<bool>)`, `Size(ControlSize)`, `Root`.

### Typography

```csharp
page.Add(new Typography("Plan and billing", TextStyle.TitleLarge).Root);
page.Add(new Typography("Body text for the copy under it.").Root);
```

`Typography(string text, TextStyle style = TextStyle.Body, string className = "")`.
Styles: `Body`, `Display`, `Headline`, `TitleLarge`, `Title`, `Lead`,
`Label`, `Small`, `Caption`. A display is an `h1`, a headline an `h2`, a
title an `h3`, a label, small or caption a `span`, and the rest a `p`.
Members: `Text(string)`, `Root`.

## Feedback

### Dialog

A modal window. It needs its actions.

```csharp
public Dialog(string title, DomNode content, params DialogAction[] actions)
public DialogAction(string label, Action? handler = null, bool primary = false)
```

```csharp
var dialog = new Dialog("Delete item?",
                        Dom.Paragraph("md-text", "This cannot be undone."),
                        new DialogAction("Cancel", () => Aot.Log("cancel")),
                        new DialogAction("Delete", () => Aot.Log("delete"), true))
    .FixedHeader()
    .FixedFooter();
page.Add(new Button("Delete", ButtonVariant.Filled, dialog.Open).Root);
```

Members: `Open()`, `Close()`, `OnClose(Action)`, `Remove()`, `Size(ControlSize)`,
`FixedHeader(bool)`, `FixedFooter(bool)`, `Body`. `FixedHeader()` and
`FixedFooter()` keep the title or the action bar in view while a long body
scrolls; call either with false to turn it off. A dialog
puts itself on the page body when you make it, so do not add `Root` yourself.
`OnClose` runs for any close. `Remove` closes the dialog, takes it off the page
and frees its handlers and the handlers of its buttons; call it when the dialog
is done, or use `Confirm.Ask`, which does this for you.

### Snackbar

A short message at the bottom of the page, with one action.

```csharp
public Snackbar(string message, string? actionLabel = null, Action? onAction = null)
```

```csharp
var snack = new Snackbar("Item saved.", "Undo", () => Aot.Log("undo"));
page.Add(snack.Root);
snack.Show();          // default 4,200 ms
snack.SetMessage("Item deleted.").Show(6000);
```

Members: `Show(int milliseconds = 4200)`, `Hide()`, `SetMessage(string)`,
`OnDismiss(Action)`, `Remove()`, `Size(ControlSize)`. The snackbar adds itself to the page body when you make it.
`Remove` hides it, takes it off the page and frees its handler.

### Tooltip

A tip on hover and on keyboard focus. It is one attribute and one class, so it
needs no JavaScript.

```csharp
public Tooltip(DomNode node, string text)
public static DomNode Attach(DomNode node, string text)
```

```csharp
var save = new Button("Save", ButtonVariant.Filled);
new Tooltip(save.Root, "Saves the page.").Placement(OverlayPlacement.Bottom);
page.Add(save.Root);
```

`Tooltip.Attach(node, text)` does the same and returns the node, for code that
used it before the control existed. `Placement` takes `OverlayPlacement.Top`,
`OverlayPlacement.Bottom`, `OverlayPlacement.Start` or `OverlayPlacement.End`.
Members: `Placement(OverlayPlacement)`, `Size(ControlSize)`.

### Popover

A panel under a node you click. Escape or a click outside closes it.

```csharp
public Popover(DomNode anchor, DomNode content)
```

```csharp
var more = new Popover(
    new Button("Details", ButtonVariant.Outlined).Root,
    Dom.Paragraph("md-text", "Built with NativeAOT-LLVM. One wasm module."));
page.Add(more.Root);
```

Members: `Open()`, `Close()`, `OnOpen(Action)`, `OnClose(Action)`, `Remove()`,
`Panel`. The close handler hears the Escape key and the click outside. `Remove` frees the open and
close binding and takes the popover off the page; the trigger inside the anchor
goes with it. A panel 320px wide or more needs its own
content width, because `Panel` has a maximum of 320px.

### ToastQueue

Short messages at the bottom of the page. Each one goes away on its own, then
the next in the queue shows.

```csharp
public ToastQueue(int max = 3, int milliseconds = 4000)
```

```csharp
var toasts = new ToastQueue(2, 3500);
toasts.Show("Saved.");
toasts.Show("Copied.");
```

Members: `Show(string)`, `OnDismiss(Action)`, `Pending`, `Root`. The queue puts its own container on
the page body, so you do not add `Root` yourself. A toast that goes away frees
its two handlers, so a page that shows many toasts does not keep them. A toast goes away when its
CSS animation ends. The page keeps the toast's own time when the user asks for
reduced motion, so a toast still stays long enough to read.

### Confirm

A yes or no dialog from one call.

```csharp
public static Dialog Ask(string title, string message, Action onYes,
                         string yesLabel = "Confirm", string noLabel = "Cancel")
```

```csharp
var button = new Button("Delete", ButtonVariant.Filled, () => Confirm.Ask(
    "Delete item?", "This cannot be undone.", () => Aot.Log("deleted"), "Delete"));
page.Add(button.Root);
```

The call opens the dialog and returns it. The yes action runs, then the dialog
closes. Whatever closes it (a button, Escape or the backdrop), the dialog takes
itself off the page and frees its handlers, so asking again and again leaves no
nodes behind. Make a `Dialog` yourself when it must stay on the page.

### CommandPalette

A search over commands, in a dialog. The page opens it, for example from a
button or its own shortcut handler.

```csharp
public CommandPalette(string placeholder = "Type a command")
```

```csharp
var palette = new CommandPalette()
    .Add("Go to overview", "home", () => Dom.ScrollTo("overview"))
    .Add("Open the theme", "palette", () => Dom.ScrollTo("theming"));

page.Add(new Button("Commands", ButtonVariant.Outlined, () => palette.Open()).Root);
```

Members: `Add(label, icon, run)`, `Open()`, `Close()`, `OnOpen(Action)`,
`OnClose(Action)`, `Remove()`, `Root`. The
palette makes one dialog when you make it and uses that dialog for each open, so
opening it many times adds nothing. The palette adds itself to the page body, so
call `Remove()` when the page is done with it. Enter runs the first command that
matches, a click runs its own command, and Escape closes the dialog. The arrow
keys move between the commands, Home and End jump to the ends, and Enter runs
the focused command.

### Overlay

A layer above the page that holds content, with a dim behind it.

```csharp
public Overlay(DomNode content)
public enum OverlayPlacement { Center, Top, Bottom, Start, End }
```

```csharp
var layer = new Overlay(Dom.Paragraph("md-text", "A layer above the page."))
    .Placement(OverlayPlacement.Center)
    .ZIndex(180)
    .OnClose(() => Aot.Log("closed"));

page.Add(new Button("Show", ButtonVariant.Tonal, layer.Open).Root);
```

Members: `Root`, `Content`, `IsOpen`, `Open()`, `Close()`, `OnOpen`, `OnClose`,
`Placement(OverlayPlacement)`, `Backdrop(bool)`,
`Light(bool)`, `ZIndex(int)`, `Size(ControlSize)`, `Small()`, `Large()`, `Remove`.
A click on the dim closes the layer. The layer is not a dialog of the browser,
so the Escape key does nothing unless the page listens for it.

### Menu

A list that opens from a trigger.

```csharp
public Menu(DomNode trigger)
```

```csharp
var menu = new Menu(new Button("Options", ButtonVariant.Outlined).Root);
menu.AddItem("Rename", "edit", () => Aot.Log("rename"));
menu.AddDivider();
menu.AddItem("Delete", "delete", () => Aot.Log("delete"));
page.Add(menu.Root);
```

Members: `AddItem(string label, string? icon, Action)`, `AddDivider()`,
`Close()`, `OnOpen(Action)`, `OnClose(Action)`, `Remove()`, `Size(ControlSize)`,
`MenuNode`. `Remove` frees the open and close binding and
the handlers of the items, then takes the menu off the page; the trigger inside
the anchor goes with it.

### ContextMenu

A menu that opens on a right click of its target.

```csharp
public ContextMenu(DomNode target)
```

```csharp
var target = new Card().Title("Right click me").Root;
var context = new ContextMenu(target);
context.AddItem("Copy", "content_copy", () => Aot.Log("copy"));
page.Add(target).Add(context.Root);
```

Members: `AddItem(string label, string? icon, Action)`, `AddDivider()`,
`Close()`, `OnOpen(Action)`, `OnClose(Action)`, `Remove()`, `Size(ControlSize)`.
The menu adds itself
to the page body when you make it.
`Remove` takes it off the page and frees the handlers of its items.

### LinearProgress

```csharp
public LinearProgress(int value = 0, bool indeterminate = false)
```

```csharp
var progress = new LinearProgress(30);
page.Add(progress.Root);
progress.Set(70);
page.Add(new LinearProgress(0, true).Root);   // no value: it runs
```

Members: `Set(int)`.

### CircularProgress

```csharp
public CircularProgress(string label = "Loading")
```

```csharp
page.Add(new CircularProgress("Saving").Root);
```

### Alert

A highlighted message that stays in the page.

```csharp
public Alert(string title, string message, AlertSeverity severity = AlertSeverity.Info)
public enum AlertSeverity { Info, Success, Warning, Error }
```

```csharp
page.Add(new Alert("Saved", "The page is published.", AlertSeverity.Success).Root);
page.Add(new Alert("Careful", "This removes the file.", AlertSeverity.Warning).Variant(ButtonVariant.Outlined).Root);
```

`Variant` takes `ButtonVariant.Text`, `ButtonVariant.Filled` or
`ButtonVariant.Outlined`. Members: `Variant(ButtonVariant)`, `Size(ControlSize)`.

### Banner

A message across the page top, with one action.

```csharp
public Banner(string title, string message, AlertSeverity severity = AlertSeverity.Info)
```

```csharp
var banner = new Banner("Trial ends soon", "Add a payment method.", AlertSeverity.Warning)
    .Action("Add card", () => Aot.Log("card"))
    .Dismiss();
page.Add(banner.Root);
```

Members: `Action(string, Action)`, `Dismiss(Action?)`, `Size(ControlSize)`.

### Badge

A small count on another node.

```csharp
public Badge(DomNode child, string text)
```

```csharp
page.Add(new Badge(new IconButton("notifications", "Alerts").Root, "3").Root);
```

Members: `Size(ControlSize)`.

### Avatar

```csharp
public Avatar(string initials, string? icon = null)
```

```csharp
page.Add(new Avatar("MW").Root);
page.Add(new Avatar(string.Empty, "person").Root);
```

Members: `Size(ControlSize)`.

### Skeleton

A placeholder shown while content loads.

```csharp
public Skeleton(SkeletonShape shape = SkeletonShape.Text, string? width = null, string? height = null)
public enum SkeletonShape { Text, Circle, Rect }
```

```csharp
page.Add(new Skeleton(SkeletonShape.Text, "60%").Root);
page.Add(new Skeleton(SkeletonShape.Circle, null, "48px").Root);
page.Add(Skeleton.Paragraph(3));
```

Members: `Skeleton.Paragraph(int lines)`.

### EmptyState

```csharp
public EmptyState(string icon, string title, string body, DomNode? action = null)
```

```csharp
page.Add(new EmptyState("inbox", "Nothing here",
                        "New items show up on this page.",
                        new Button("Refresh", ButtonVariant.Tonal, () => Aot.Log("refresh")).Root).Root);
```

Members: `Size(ControlSize)`.

### BottomSheet

A sheet that slides up from the bottom.

```csharp
public BottomSheet(string title, DomNode content, params DialogAction[] actions)
```

```csharp
var sheet = new BottomSheet("Share",
                            Dom.Paragraph("md-text", "Pick a place."),
                            new DialogAction("Cancel"),
                            new DialogAction("Share", () => Aot.Log("share"), true));
page.Add(sheet.Root);
page.Add(new Button("Share", ButtonVariant.Filled, sheet.Open).Root);
```

Members: `Open()`, `Close()`, `OnClose(Action)`, `Remove()`, `Size(ControlSize)`, `Body`. A sheet
puts itself on the page body when you make it. `Remove` closes the sheet, takes
it off the page and frees the handlers of the sheet and its buttons; call it
from `OnClose` when you make a sheet for each open.

### SideSheet

A sheet from the side edge.

```csharp
public SideSheet(string title, DomNode content, params DialogAction[] actions)
public enum SheetSide { End, Start }
```

```csharp
var side = new SideSheet("Filters", Dom.Paragraph("md-text", "One filter."))
    .Side(SheetSide.Start);
page.Add(side.Root);
page.Add(new Button("Filters", ButtonVariant.Outlined, side.Open).Root);
```

Members: `Side(SheetSide)`, `Open()`, `Close()`, `OnClose(Action)`, `Remove()`,
`Size(ControlSize)`, `Body`. `OnClose` and `Remove` work as they do on `BottomSheet`.

## Layout

### Grid

A twelve-column grid, laid out as MudBlazor lays out its grid. The grid is a
flex row that wraps its cells, with a gap in steps of 4px. A cell takes a
number of columns at each screen width.

```csharp
public Grid(int spacing = 6, Justify justify = Justify.FlexStart)
public enum Justify { FlexStart, Center, FlexEnd, SpaceBetween, SpaceAround, SpaceEvenly }
```

```csharp
var grid = new Grid(3);
grid.Add(new GridItem(new Card().Title("Four columns").Root).Xs(4));
grid.Add(new GridItem(new Card().Title("Eight columns").Root).Xs(8));
page.Add(grid.Root);
```

```csharp
var row = new Grid(3, Justify.Center);
row.Add(new GridItem(new Card().Title("Left").Root).Xs(4));
row.Add(new GridItem(new Card().Title("Right").Root).Xs(4));
page.Add(row.Root);
```

Members: `Add(DomNode)`, `Add(GridItem)`, `Spacing(int)`, `Justify(Justify)`.

`Spacing` is the gap in steps of 4px. The default is 6, or 24px, and the most
is 20, or 80px. `Justify` places the cells across the row: `FlexStart` (the
default), `Center`, `FlexEnd`, `SpaceBetween`, `SpaceAround` or `SpaceEvenly`.

### GridItem

One cell of a `Grid`.

```csharp
public GridItem(DomNode content)
```

```csharp
var cell = new GridItem(new Card().Title("Later").Root).Xs(12).Sm(6).Md(4);
cell.Add(new Skeleton(SkeletonShape.Text, "80%").Root);
page.Add(cell.Root);
```

Members: `Add(DomNode)`, `Xs(int)`, `Sm(int)`, `Md(int)`, `Lg(int)`, `Xl(int)`,
`Xxl(int)`.

Each call sets the number of columns from 1 to 12 at that width and wider. `xs`
starts at 0px, `sm` at 600px, `md` at 960px, `lg` at 1280px, `xl` at 1920px
and `xxl` at 2560px. A width of 0 leaves that width unset. The rules live in
the stylesheet, so a resize needs no C# code.

### Stack

A group with one gap between its children, vertical or horizontal.

```csharp
public Stack(StackDirection direction = StackDirection.Vertical, string gap = "12px")
public enum StackDirection { Vertical, Horizontal }
```

```csharp
var actions = new Stack(StackDirection.Horizontal, "10px").Wrap();
actions.Add(new Button("Save", ButtonVariant.Filled).Root);
actions.Add(new Button("Cancel", ButtonVariant.Text).Root);
page.Add(actions.Root);
```

Members: `Add(DomNode)`, `Add(params DomNode[])`, `Wrap()`.

### Cluster

A row that wraps. Use it for chips, pills and small buttons.

```csharp
public Cluster(string gap = "8px")
```

```csharp
var row = new Cluster();
row.Add(new Chip("Draft", null, true, true).Root);
row.Add(new Chip("Design", "palette", false, true).Root);
page.Add(row.Root);
```

Members: `Add(DomNode)`, `Add(params DomNode[])`.

### Columns

Two or more equal columns that fold to one on a narrow page.

```csharp
public Columns(int count = 2, string gap = "16px")
```

```csharp
var columns = new Columns(3);
columns.Add(new Card().Title("One").Root);
columns.Add(new Card().Title("Two").Root);
columns.Add(new Card().Title("Three").Root);
page.Add(columns.Root);
```

Members: `Add(DomNode)`, `Add(params DomNode[])`.

### Show

Shows a node only on one side of a breakpoint. It is one CSS class, so it
needs no JavaScript and no resize handler.

```csharp
public static DomNode Mode(VisibilityMode mode, Breakpoint breakpoint, DomNode node)
public static DomNode Above(Breakpoint breakpoint, DomNode node)
public static DomNode Below(Breakpoint breakpoint, DomNode node)
public enum VisibilityMode { Above, Below }
```

```csharp
page.Add(Show.Above(Breakpoint.Medium, new Chip("Wide page", null, true, true).Root));
page.Add(Show.Below(Breakpoint.Medium, new Chip("Narrow page", null, true, true).Root));
page.Add(Show.Mode(VisibilityMode.Above, Breakpoint.Medium, new Chip("Wide page", null, true, true).Root));
```

`Mode` picks `Above` or `Below`. Each call wraps the node in a `div`, so use them in a block context.

### Hide

Hides a node on one side of a breakpoint.

```csharp
public static DomNode Mode(VisibilityMode mode, Breakpoint breakpoint, DomNode node)
public static DomNode Above(Breakpoint breakpoint, DomNode node)
public static DomNode Below(Breakpoint breakpoint, DomNode node)
```

```csharp
page.Add(Hide.Below(Breakpoint.Small, new Card().Title("Desktop only").Root));
page.Add(Hide.Mode(VisibilityMode.Below, Breakpoint.Small, new Card().Title("Desktop only").Root));
```

### Breakpoint

Three widths, the same ones the stylesheet uses.

```csharp
public enum Breakpoint { Small = 600, Medium = 905, Large = 1240 }
```

`Show.Above(Breakpoint.Medium, node)` shows the node at 905px and wider.
`Show.Below` shows it under 905px. `Show.Mode(VisibilityMode.Above, ...)` picks
one of the two. `Hide` does the opposite.

### SplitPane

Two panes side by side with a divider. Under 900px the panes stack.

```csharp
public SplitPane(DomNode start, DomNode end, double ratio = 0.5)
```

```csharp
var split = new SplitPane(list, details, 0.4);
page.Add(split.Root);
```

Members: `Start`, `End`, `Root`. The divider is fixed. C# has no pointer
position, so the panes cannot be dragged; use `ratio` to set the share.

### ToolBar

A bar of actions across the top of a page or a panel.

```csharp
public ToolBar(string? label = null)
```

```csharp
var bar = new ToolBar("Project actions");
bar.AddStart(new IconButton("menu", "Menu").Root);
bar.Text("api-1 · eu-west-1");
bar.AddEnd(new Button("Refresh", ButtonVariant.Text).Root);
page.Add(bar.Root);
```

Members: `AddStart(DomNode)`, `Add(DomNode)`, `Text(string)`, `AddEnd(DomNode)`,
`Label(string)`, `Size(ControlSize)`, `Small()`, `Large()`, `Remove`.

### AppShell

A top bar, an optional navigation rail and the main area, in one call. The
rail hides under 1080px and the main area keeps the full width.

```csharp
public AppShell(DomNode topBar, DomNode? content = null)
```

```csharp
var rail = new NavigationRail();
rail.AddItem("home", "Home", "overview", true);
rail.AddItem("widgets", "Parts", "components");

var shell = new AppShell(new TopAppBar("My app").Root)
    .Rail(rail)
    .Add(new Section("overview").Add(Dom.Paragraph("md-text", "Hello.")).Root);
page.Add(shell.Root);
```

Members: `Rail(NavigationRail)`, `Add(DomNode)` into the main area, `Flush()`
for no padding, `Demo()` for a fixed height inside a card. The `Content`
property is the `main` element itself.

### TopAppBar

```csharp
public TopAppBar(string title, Action? onMenu = null)
```

```csharp
var appBar = new TopAppBar("My app", () => Aot.Log("menu"))
    .AddNav("Home", "home")
    .AddNavExternal("Docs", "https://www.nuget.org/packages/MaterialAOTWasm")
    .AddAction(new IconButton("search", "Search").Root);
page.Add(appBar.Root);
```

Members: `Brand(DomNode)`, `AddNav(string label, string targetId)`,
`AddNavExternal(string label, string href)`, `AddAction(DomNode)`,
`Size(ControlSize)`, `Leading`, `Title`, `Nav`, `Actions`.

### BottomAppBar

```csharp
public BottomAppBar()
```

```csharp
var bottom = new BottomAppBar()
    .AddAction("home", "Home", () => Aot.Log("home"), true)
    .AddAction("settings", "Settings", () => Aot.Log("settings"))
    .Fab(new Fab("add", null, () => Aot.Log("add")));
page.Add(bottom.Root);
```

Members: `AddAction(string icon, string label, Action?, bool selected)`,
`Fab(Fab)`.

### NavigationDrawer

A side panel of destinations.

```csharp
public NavigationDrawer()
```

```csharp
var drawer = new NavigationDrawer();
drawer.AddSection("Explore");
drawer.AddItem("home", "Home", "home", true);
drawer.AddItem("widgets", "Parts", "parts");
drawer.AddExternalItem("code", "NuGet", "https://www.nuget.org/packages/MaterialAOTWasm");
page.Add(drawer.Root);
```

Members: `AddSection(string)`, `AddItem(string icon, string label, string targetId, bool active)`,
`AddExternalItem(string icon, string label, string href)`, `Open()`, `Close()`,
`Toggle()`, `RemoveScrim()`, `Size(ControlSize)`, `Header`, `Items`, `Footer`. `OnToggle(Action<bool>)` runs
with the new state when the drawer opens or closes, and `IsOpen` reads that state.
The drawer puts a mobile
scrim on the page body. `RemoveScrim` takes it off and frees its handler, for a
page that builds the drawer again.

### Section

A page section with an id, so `Dom.ScrollTo` can reach it.

```csharp
public Section(string id, string className = "")
```

```csharp
var section = new Section("parts");
section.Add(Dom.Paragraph("md-text", "Every control lives here."));
page.Add(section.Root);
Dom.ScrollTo("parts");
```

Members: `Add(DomNode)`.

### Divider and Container

```csharp
page.Add(Divider.Create());
page.Add(Container.Create().Add(Dom.Paragraph("md-text", "Centred content.")));
```

`Divider.Create(string className)` and `Container.Create(string className)`
return a plain `DomNode`.

### Spacer

```csharp
var row = new Stack(StackDirection.Horizontal);
row.Add(first.Root);
row.Add(Spacer.Create());
row.Add(last.Root);
page.Add(row.Root);
```

`Spacer.Create(string className)` returns a plain `DomNode` with `md-spacer`.
It fills the free space of a flex parent, such as `Stack` or `Cluster`.

### Paper

```csharp
var paper = new Paper(PaperVariant.Outlined)
    .Add(Dom.Paragraph("md-text", "Content"));
page.Add(paper.Root);
```

`Paper(PaperVariant variant = PaperVariant.Elevated, string className = "")`.
Variants: `Elevated`, `Filled`, `Outlined`.
Members: `Add(DomNode)` and `Add(params DomNode[])`.

### Collapse

A panel that opens and closes with a slide, for content that is not always
needed. The page keeps the trigger button itself.

```csharp
public Collapse(DomNode content, bool open = false)
```

```csharp
var panel = new Collapse(Dom.Paragraph("md-text", "More details."));
var toggle = new Button("Show details", ButtonVariant.Outlined, () => panel.Toggle());
page.Add(toggle.Root);
page.Add(panel.Root);
```

Members: `Open()`, `Close()`, `Toggle()`, `IsOpen`, `Add(DomNode)`,
`OnToggle(Action<bool>)`, `Root`.

## Pickers

### DatePicker

```csharp
public DatePicker(DateTime? value = null, Action<DateTime>? onChange = null)
```

```csharp
var date = new DatePicker(DateTime.Today, day => Aot.Log(day.ToString("yyyy-MM-dd")));
page.Add(date.Root);
```

Members: `Value`, `OnChange(Action<DateTime>)`.

It is the Material 3 docked picker: a small "Select date" label, the chosen day
as a headline (`Thu, Dec 10`, or `No date selected`), a divider, the month with
two chevrons, single-letter weekdays from Monday, and 40px day circles. The
chosen day is filled with the primary colour, today is written in it, and the
Today button sits at the end. A click reports a `DateTime` to the handler and
updates the live headline, so a screen reader says the new day. This text
follows `MaterialLocale`, as does the clock text of `TimePicker`.

### TimePicker

```csharp
public TimePicker(int hour = 10, int minute = 30, Action<TimeSpan>? onChange = null)
```

```csharp
var time = new TimePicker(9, 0, value => Aot.Log(value.ToString()));
page.Add(time.Root);
```

Members: `Value`.

### DateRangePicker

Two date fields for one span of time, with the browser's own date input.

```csharp
public DateRangePicker(string fromLabel = "From", string toLabel = "To",
                       Action<Range>? onChange = null)
```

```csharp
var span = new DateRangePicker("From", "To", range => Aot.Log("days: " + range.Days))
    .Supporting("Two dates, in order.");
span.Span(new DateTime(2026, 12, 1), new DateTime(2026, 12, 12));
page.Add(span.Root);
```

Members: `From(DateTime?)`, `To(DateTime?)`, `Span(DateTime?, DateTime?)`,
`FirstDate`, `LastDate`, `Days`, `Min`, `Max`, `Error(string?)`,
`Supporting(string?)`, `Required(bool)`, `Disabled(bool)`, `OnChange`,
`Size(ControlSize)`, `Small()`, `Large()`, `Remove`, `Root`. `OnChange` runs with
`Range.From`, `Range.To` and `Range.Days` only when both ends are set and the
first is not later than the last. The picker of each end stops at the date of
the other. The default `From` and `To` labels follow `MaterialLocale`; a custom
label stays as passed.

## Signals

A signal holds one value and tells its subscribers when it changes. A computed
value derives from signals and runs again only when one of them changes. A
binding writes a value into a node. Binding adds no DOM call, so both builds
have it.

```csharp
var count = new Signal<int>(2);
var doubled = new Computed<int>(() => count.Value * 2);
var label = Dom.Span("md-text-sm");

Binding.Text(doubled, label, number => "doubled: " + number);
count.Update(number => number + 1);         // the label reads doubled: 6
```

`Bind(signal, control)` writes both ways for `TextField`, `Switch`, `Checkbox`,
`Slider`, `SelectField` and `Rating`. The one-way calls are `Text`, `Show`,
`Class`, `Attribute` and `Style`.

Every binding returns `IDisposable` and ties itself to the node it writes to.
`Remove` or `Dispose` on that node stops the binding, so a removed node is never
written to again. Dispose the returned value to stop a binding while its node
stays on the page.

Make a computed value on the node that shows it. The node then owns the value,
and `Remove` or `Dispose` on the node drops the signals it reads, so nothing
needs a manual call:

```csharp
var label = Dom.Span();
var greeting = label.Computed(() => "Hello, " + name.Value);
Binding.Text(greeting, label);
label.Remove();      // the value stops too
```

Make one value per node, on the node that shows it. A value that two parts of the
page share is a signal, not a computed.

A value you make on its own with `new Computed<T>(...)` has `Dispose` for the
same job. A disposed value cannot be read again.

## Lists

`ForEach<T>` keeps one row per item, matched by a key. When the items change it
keeps the rows that stay, moves only the rows that are out of order, and builds
a row only for a key it has not seen. A filter or a sort then costs a few DOM
calls, not a rebuild.

```csharp
public ForEach(DomNode parent, IReadSignal<T[]> items, Func<T, string> key,
               Func<T, DomNode> create, Action<DomNode, T>? update = null)
```

```csharp
var items = new Signal<Item[]>(all);
var list = new ForEach<Item>(page, items,
    item => item.Id,
    item => Dom.Div("md-row"),
    (row, item) => row.SetText(item.Name));

items.Set(Filtered());      // only the rows that changed move
```

The key must stay the same for one item. Two items with the same key get two
rows. `update` runs for every row, new or kept, so a row can show new data
without a rebuild.

The rows belong to the parent, so removing the parent removes them. `Dispose`
on the list does the same while the parent stays on the page.

The rows come after the children the parent already has, so a heading or a note
at the top of the parent keeps its place.

## Motion

One call on a node, after it is in the page.

```csharp
public static DomNode FadeUp(DomNode node, int delayMilliseconds = 0)
public static DomNode FadeIn(DomNode node, int delayMilliseconds = 0)
```

```csharp
var card = new Card().Title("Hello").Root;
page.Add(Motion.FadeUp(card, 120));
```

## Settings and environment

The controls package has no settings loader. The app owns its settings and
`HttpClient`; the runtime library supplies `BrowserHttpHandler.CreateClient()`.
A template adds an `AppSettings.cs` helper that reads `appsettings.json`, then
`appsettings.<Mode>.json`, with `HttpClient` and
`Microsoft.Extensions.Configuration.Json`. It passes values to the page as
parameters.

The app also sets `AuthApi.BaseUrl` and `AuthApi.Send` before the first call.
The settings files are public, so the app cannot hide a secret in them. Keep
secrets out of the files, and call your server when a value must stay private.

## Sign-in and roles

The API says who the person is. The page only shows what the answer allows, so
every rule here keeps the page tidy, and does not guard the API: the API checks
every call itself.

```csharp
AuthApi.BaseUrl = "https://api.example.com";
AuthApi.UseCookie();                  // the API keeps the session in a cookie
AuthApi.Send = SendAsync;             // the app supplies the HTTP transport
AuthApi.Me(user => Aot.Log("signed in as " + user.Name));
```

- `Session` holds the person: `Current`, `IsAuthenticated`, `Roles`, `InRole`,
  `Fits`, `Token`, `Expires`, `EndsSoon`, `SignIn`, `SignInToken`, `SignOut`, and
  the `Changed` event that runs after each of them. `Authorization` is the header
  of a token, `Bearer …`, or null for a cookie.
- `User` is the person: `Name`, `Id`, `Roles`, `Claim(name)`, `InRole(role)`,
  `WithRole`, `WithClaim`. `User.FromToken(token)` reads a token, and
  `User.FromJson(text)` reads an answer with `id`, `name` and `roles`.
- `Policies.Add("admin.only", user => user.InRole("Admin"))` names a rule, and
  `Session.Fits("admin.only")` checks it. A name that no rule holds says no.
- `AuthApi.SignIn(email, password, done)` sends the form, and signs the person in
  from the answer: a token in the body, a person in the body, or the cookie and
  then `Me`. `AuthApi.Me(done)` asks who the person is, and
  `AuthApi.SignOut(done)` ends the session. `AuthApi.Send` is the one seam that
  reaches the API, and the app supplies it. The controls package has no default
  transport.
- `AuthorizeView` shows one part to a person who fits, and another part to the
  rest: `Add(node)`, `NotAuthorized(node)`, `Roles("Admin", "Owner")`,
  `Policy("admin.only")`, `Refresh`, `Allowed`, `Remove`.
- `SignInCard` is the form: `OnSignIn(Action<User>)`, `OnError(Action<string>)`,
  `Email(text)`, `EmailInput`, `PasswordInput`, `Submit`, `Clear`, `Error`,
  `Busy`, `Extras`. It asks for both fields first, and says what the API said.
- `Extras` is a slot for controls of the page: it sits under the two fields and
  above the button. A page adds a second way in, a link for a forgotten
  password, or any control of its own there, and the slot takes no room while it
  is empty.
- `PageGate` holds a whole page back: `Add(node)` is the page, `Note(text)` is a
  hint on the card, `Login(node)` is a sign-in screen of your own, `Card` is the
  card a guest sees, `Open` says whether the page shows, `Check()` asks the API
  who the person is, and `Remove` takes the gate away. A guest sees a
  `SignInCard`, and a 401 or a 403 from the API brings it back.

```csharp
var view = new AuthorizeView().Roles("Admin").Add(adminCard).NotAuthorized(guestCard);
page.Add(new SignInCard().Note("Use your work email.").OnSignIn(user => Aot.Log(user.Name)).Root);
page.Add(view.Root);
```

A gate around the whole page needs no handler at all. The sign-in fills the
session, the gate listens to `Session.Changed`, and the page shows:

```csharp
var gate = new PageGate().Note("Use your work email.");
gate.Add(page);
gate.Check();          // a cookie that is still live opens the gate
Dom.Mount("#app", gate.Root);
```

A page adds its own controls to the card the gate shows, so a second way in needs
no screen of its own:

```csharp
var gate = new PageGate().Note("Use your work email.");
gate.Card.Extras.Add(new Button("Use a passkey", ButtonVariant.Outlined, Passkey).Root);
gate.Add(page);
```

`PageGate.Login(view)` takes a whole screen instead, for a page that wants the
fields, the marks and the links its own way.

`PageGate.Check()` asks `AuthApi.Me`, and a 401 signs the person out, so the
gate shows the card again. A page that makes its own calls passes each answer to
`AuthApi.Refused(answer)`, which does the same for a 401 or a 403.

A token is a text of three parts, and the page reads the middle one. The
signature is not checked in the page, because the page cannot keep a secret: the
API checks it on every call.

## A complete page

```csharp
using MaterialWasm;

public static unsafe class Program
{
    public static void Main() => Aot.SetStart(&Start);

    [UnmanagedCallersOnly]
    private static void Start()
    {
        MaterialTheme.Apply(ThemeMode.Light, Accent.Violet);

        var page = Dom.Div("md-page");
        page.Add(new TopAppBar("Notes", () => Aot.Log("menu")).Root);

        var name = new TextField("Title").Name("title").Required();
        var body = new TextArea("Note", 4);

        var form = new MaterialForm("note")
            .Add(name.Root)
            .Add(body.Root)
            .Add(new Button("Save", ButtonVariant.Filled, null, "check").Submit().Root)
            .OnSubmit(() => Aot.Log("saved"));

        page.Add(new Card(CardVariant.Outlined).Title("New note").Body(form.Root).Root);

        var snack = new Snackbar("Note saved.");
        page.Add(snack.Root);

        Dom.Mount("#app", page);
    }
}
```
