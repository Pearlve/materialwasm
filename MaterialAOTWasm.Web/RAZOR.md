# The `.razor` controls: size, binding and rules

A guide to the .razor controls: the rules they share, forms and validation,
services, and the helpers beyond the per-control reference. The control files
are in `Razor/`, and an app compiles them with the Razor pass. For every
parameter of one control, open its page on the demo site, or read the XML
comments in its `.razor` file.

## Size

Every control takes one size:

```razor
<Button Label="Save" Size="ControlSize.Small" />
<Card Size="ControlSize.Large">...</Card>
```

`Size` is a `ControlSize?`: `ControlSize.Small`, `ControlSize.Normal` or
`ControlSize.Large`. The control puts `md-size--small` or `md-size--large` on its
root, and `material.css` gives those classes a height, a padding and a text size.
`ControlSize.Normal` keeps the base size. `DataGrid` keeps `PageSize` for its
rows, so `Size` is free for its look.

When `Size` is null, which is the default, the control uses the global size from
`MaterialSize`:

```csharp
MaterialSize.SetGlobal(ControlSize.Small); // or MaterialSize.SetGlobal("small")
MaterialSize.Reset();                      // back to normal
```

Set the global size in `Program.cs` before the app starts, or in a page. A page
that changes the global size later must render again, and the controls then use
the new size. `Size="ControlSize.Normal"` or any other size on one control
overrides the global size for that control.

A control with a size rule of its own, such as the field, the table or the list,
keeps it. Those rules name the control and the size class together, so they win
over the general rule and no text is scaled twice.

## Layout

`PageLayout` is the frame of a whole page. It takes four slots: `Header` across the
top, `Start` on the start side, `ChildContent` for the main area, and `Footer`
across the bottom.

```razor
<PageLayout StartWidth="240px">
    <Header>
        <TopAppBar Title="Accounts" />
    </Header>
    <Start>
        <p class="md-text">Side area</p>
    </Start>
    <ChildContent>
        <p class="md-text">The main area of the page.</p>
    </ChildContent>
    <Footer>
        <p class="md-text-sm">Footer</p>
    </Footer>
</PageLayout>
```

A layout is plain composition. The layout fills the height of the page, and `Flush` removes the padding of the
main area. Below 900px, the start side sits above the main area. `Demo` fixes
the height for a layout inside a card.

Put `PageGate` inside the main area, so the sign-in card and the page share the
same frame. The header and the footer stay in view, and the sign-in card takes
the main area until the person signs in:

```razor
<PageLayout>
    <Header>
        <TopAppBar Title="Accounts" />
    </Header>
    <ChildContent>
        <PageGate Note="Use your work email.">
            <YourPage />
        </PageGate>
    </ChildContent>
</PageLayout>
```

### Routing

A page names its route with `@page` and its layout with `@layout`. The build
reads both attributes from the compiled page, and writes `MaterialRouteTable`
and `MaterialLayoutTable` into the root namespace. `Router` (in `MaterialWasm`)
matches the hash path, wraps the page in its layout, and shows the page. A page
takes each route value as a `[Parameter]` property of the same name:

```razor
@page "/orders/{id:int}"
@layout MainLayout

<p class="md-text">Order @Id</p>

@code {
    [Parameter] public int Id { get; set; }
}
```

A route value is a string unless the segment has a constraint. A constraint such
as `{id:int}` matches one value of that type and gives the page a value of that
type. The constraints are `int`, `long`, `bool`, `double`, `decimal` and `guid`.
An optional segment such as `/orders/{id?}` or `/orders/{id:int?}` may be left
out, and then the page keeps the default of its property. A catch-all segment
such as `/files/{*path}` must be last. It matches the rest of the path, with `/`
between the parts, and it matches an empty path too. The `[Parameter]` property
of a catch-all is a string.

The route table keys each page by its route template and its route values. So
a change to a route value makes a new page, and the old page state does not
stay. The key is set after `OpenComponent`, while the page component is open.
For `/orders/{id?}`, a missing `id` gives an empty part after the last `|`, so
`/orders/42` and `/orders` get different pages.

A hand-written `RouteEntry` sets the same key, so a missing optional value
resets the page:

```csharp
new RouteEntry("/orders/{id?}", null, values => builder =>
{
    builder.OpenComponent<OrderPage>(0);
    builder.SetKey("/orders/{id?}|" + (values.TryGetValue("id", out var key) ? key : string.Empty));
    if (values.TryGetValue("id", out var id)) builder.AddComponentParameter(1, "Id", id);
    builder.CloseComponent();
})
```

A layout is a component with `@inherits LayoutComponentBase`. Put `PageGate`
around `@Body` in `MainLayout`, so every page with that layout shares one gate
and the header stays in view:

```razor
@inherits LayoutComponentBase

<PageLayout>
    <Header>
        <TopAppBar Title="Accounts" />
    </Header>
    <ChildContent>
        <PageGate Note="Use your work email.">
            @Body
        </PageGate>
    </ChildContent>
</PageLayout>
```

An app mounts a host component with the two tables:

```razor
<Router Routes="MaterialRouteTable.All" Layouts="MaterialLayoutTable.Wrap" />
```

A router can stop a page before it renders, or send an old path to a new path.
`Redirects` maps an old path to a new path. `Guards` holds delegates that run
before the page renders, after the redirect table. A guard gets the path and the
route and query values, and returns `NavigationResult.Allow`,
`NavigationResult.Stop`, or `NavigationResult.Redirect("/sign-in")`. A guard or a
redirect changes the hash to the new path. A stopped page does not render; the
router shows `Stopped`, or `NotFound`, or the short message when both are null:

```csharp
IReadOnlyDictionary<string, string> redirects = new Dictionary<string, string>
{
    ["/old-orders"] = "/orders",
};

NavigationGuard[] guards = new NavigationGuard[]
{
    (path, values) => path == "/orders" && !signedIn
        ? NavigationResult.Redirect("/sign-in")
        : NavigationResult.Allow,
};
```

```razor
<Router Routes="MaterialRouteTable.All" Layouts="MaterialLayoutTable.Wrap"
        Guards="guards" Redirects="redirects" Stopped="@Stopped" />
```

The build checks that each route value has a `[Parameter]` property with that
name on the page itself, of type string or of the type of its constraint. A
missing property, a property without `[Parameter]`, or a property of another type
stops the build with an error. A `@layout` type that is not compiled in the app's
own Razor files also stops the build with an error.

On a hash change that picks another route, the router moves focus to the first
heading on the new page and scrolls to the top. A query change keeps the page, so
it does not move focus or scroll. Call `Router.Navigate("/orders/42")` or
`Dom.SetHash("#/orders/42")` to move to another page. A path that matches no
route shows `NotFound`, or a short message when the app gives none. Only the
hash path is used (`#/orders/42`); a plain anchor such as `#details` keeps the
current page. `Router` and `LayoutComponentBase` live in `MaterialWasm` with the
component model this repository owns, so the tables work with `PageRenderer`.
The same router source also compiles on the real model with `FrameRenderer`.

`RouteLink` makes a link to a route. It sets the `href` to `#/orders/42`, and
when the current route matches the link path, it adds `md-route-link--active`
and `aria-current="page"`. The active state moves when the hash changes. Pass
the text as `Text` or as child content, and set `ActiveClass` or `ClassName` to
change the classes:

```razor
<RouteLink Href="/orders/42" Text="Order 42" />
<RouteLink Href="/orders">Orders</RouteLink>
<RouteLink Href="/accounts" Text="Accounts" Match="RouteLinkMatch.Prefix" />
```

`Match` sets which paths make the link active:

- `RouteLinkMatch.Exact` (the default) marks the link active on its own path
  only.
- `RouteLinkMatch.Prefix` also marks the link active on pages below its path,
  so `/accounts` stays active on `/accounts/42`. A part of a segment does not
  count: `/ord` does not match `/orders/42`. The path `/` matches every page.
- A query does not change the match: `/accounts?sort=name` has the path `/accounts`.
- Route parts are compared without regard to case.

Set `KeepQuery` to keep the query values of the current address on the link. On
`#/accounts?sort=name`, a link to `/accounts/42` with `KeepQuery` gets the href
`#/accounts/42?sort=name`. A query written in `Href` wins over the current one:

```razor
<RouteLink Href="/accounts/42" Text="Open account 42" KeepQuery />
```

`Router.SetQuery` moves to the current path with one query value set, or removed
when the value is null. The other query values stay in their order, and the key
matches without regard to case. `Router.QueryPath` gives that path as a string,
so a link can carry it as its `href`:

```razor
<a class="md-route-link" href="@("#" + Router.QueryPath("sort", "name"))"
   @onclick='() => Router.SetQuery("sort", "name")'>Sort by name</a>
<a class="md-route-link" href="@("#" + Router.QueryPath("sort", null))"
   @onclick='() => Router.SetQuery("sort", null)'>No sort</a>
```

- An empty value gives `key=`, and null removes the key.
- Keys and values are URL-encoded, so a space becomes `%20` and `+` becomes `%2B`.

A page also reads query values from the hash path, such as `#/query?sort=name`,
into its other `[Parameter]` string properties. The query name matches the
property name without regard to case:

```razor
@page "/query"

<p class="md-text">Sort @Sort</p>

@code {
    [Parameter] public string Sort { get; set; } = string.Empty;
}
```

- A route value wins over a query value with the same name.
- A missing key, a key with no `=`, and an empty value all give an empty string.
  The router sets every such string property, so its default is not kept.
- A repeated key keeps its first value.
- Keys and values are URL-decoded, and `+` becomes a space.
- A query key with no matching `[Parameter]` string property on the page is ignored.

## Enums

The controls take the same enums as the C# controls: `ControlSize`,
`ButtonVariant`, `ButtonType`, `IconButtonVariant`, `CardVariant`, `PaperVariant`,
`FieldVariant`, `TextFieldType`, `AlertSeverity`, `ChartVariant`, `ChartSeries`, `TabPosition`,
`StatTone`, `SkeletonShape`, `SheetSide`, `StackDirection`, `Breakpoint`,
`VisibilityMode`, `ImageFit`, `ImageRadius`, `ImageLoading`, `OverlayPlacement`,
`Justify`, `TextStyle`, `ThemeMode` and `Accent`.

## IntelliSense

When `MaterialRazorLibrary` is true, the package adds the control files as
`AdditionalFiles` for the Razor language server. A `.razor` page gets completion
for the control names and their parameters. The controls land in
`<RootNamespace>.Components.Material`, so the page needs
`@using <RootNamespace>.Components.Material` in `_Imports.razor`.

An app that uses the `MaterialAOTWasm.Controls` package gets the same completion
from the control DLL.

## Debugging

`Debug` builds target `net11.0` and use the standard .NET 11 browser-wasm (Mono)
runtime. `dotnet run` starts WasmAppHost and serves the page files at the printed
address with the browser debug proxy, so normal C# debugging works in VS / VS
Code. Razor components are compiled to C# with `#line` directives that point at
the original `.razor` files (not `obj/material-razor/gen`), so breakpoints map
to `.razor` source.

`Release` builds target `net11.0` and publish the NativeAOT-LLVM single-`.wasm`
output, with no `_framework` folder.

```bash
dotnet run                        # Debug: Mono, C# debugging
dotnet publish -c Release -o out  # Release: one .wasm, no _framework
```

For Release AOT browser DWARF debugging, opt in explicitly:

```bash
dotnet publish -c Release -p:MaterialAOTWasmDebug=true -o debug-out
```

In Chrome or Edge, install the **C/C++ DevTools Support (DWARF)** extension and
allow file URL access; in VS Code, install **WebAssembly DWARF Debugging**
(`ms-vscode.wasm-dwarf-debugging`). Then serve the `debug-out` folder with a
static web server and set breakpoints in the `.razor` files.

In an AOT build, `-p:MaterialAOTWasmDebug=false` turns the debug info and
stack-trace names off. `<MaterialAOTWasmDebugInfo>true</MaterialAOTWasmDebugInfo>`
keeps the line table without the stack-trace names. A Debug Mono build uses the
SDK's debug settings and portable PDBs.

When `MaterialRazorLibrary` is true, the controls compile from the
`MaterialAOTWasm.Web` package in the NuGet cache, so the debugger opens those
files from the cache. Use `material add <name> --razor` to copy a control into
the app and edit it. There is no hot reload: use
`dotnet watch --no-hot-reload run` to rebuild and restart after each change.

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
<MatForm Rules="Rules" OnSubmit="Send">
    <TextField Label="Email" @bind-Value="_account.Email" Error="@Rules.Message("Email")" />
    <Button Label="Send" Type="ButtonType.Submit" />
</MatForm>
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

For one value, `FormRules` has ready-made checks that return the error text or
`null`: `Required(value, label)`, `Email(value, label)`,
`MinLength(value, length, label)` and `Between(value, low, high, label)`.
`FormRules.First(...)` returns the first message, so a submit handler can stop at
the first broken rule:

```csharp
_error = FormRules.First(
    FormRules.Required(_email, "Work email"),
    FormRules.Email(_email, "Work email"));
```

`Rules.Clear("Email")` removes the message of one field, and `Rules.Clear()`
removes every message. Call `Clear` from the input handler of the field, so a
message goes away as the user types.

`Rules.IsValid` is true while the rules hold no message, and it starts true.
`Rules.HasErrors` is the opposite. `Rules.Errors` gives the message of each
broken field, one for each field, and `Rules.All()` gives the same messages as a
new list. `Rules.Validate()` runs every rule again and returns true when all of
them pass. `Rules.Reset()` removes every message, so the form is valid again.

`MatForm` gives the same state: `IsValid`, `HasErrors` and `Errors` read the
rules. `MatForm.Reset()` resets the fields of the form, clears the messages and
runs `OnReset`, so the page can put its fields back to their first values. A
file field then clears its file, stops its audio and lets go of its object URL.
`Form` has the same `Reset()` method, for a form without rules. A native reset,
from a button with `type="reset"` or a direct `form.reset()` call, also clears
each `FileField`, stops its audio and releases its object URL. A page holds the
form with `@ref`, as in Blazor:

```razor
<MatForm @ref="_form" Rules="Rules" OnSubmit="Send" OnReset="Restore">
    <TextField Label="Email" @bind-Value="_account.Email" Error="@Rules.Message("Email")" />
    <Button Label="Send" Type="ButtonType.Submit" />
    <Button Label="Reset" Variant="ButtonVariant.Outlined" OnClick="ResetForm" />
</MatForm>
```

```csharp
private MatForm? _form;

private void ResetForm(MouseEventArgs args) => _form?.Reset();

private void Restore()
{
    _account.Email = "dev@example.com";
    _account.Seats = 3;
}
```

## Element references

`@ref` on an element gives the page an `ElementReference`. Call `Node()` on it
to get the `DomNode` and read or change the element:

```razor
<p @ref="_note" class="md-note">Hello</p>
<Button Label="Read" OnClick="Read" />
```

```csharp
private ElementReference _note;

private void Read(MouseEventArgs args)
{
    var node = _note.Node();
    node.SetAttr("data-read", "true");
}
```

`DomNode` has the DOM calls: `SetText`, `SetAttr`, `Class`, `HasClass`,
`Value`, `Checked`, `Focus` and the rest. The reference is there after the first
paint, so read it from a handler or from `OnAfterRender`.

### Two things to know

1. **An ahead-of-time build has no type metadata.** Reflection over a model type
   returns no properties in the browser. So a page gives the rules to the form,
   and the attributes cannot sit on the model and be read at run time.
2. **The data annotations cost wasm bytes.** `Annotations` brings in
   `ValidationAttribute`, `ValidationContext` and `ValidationResult`. In the site
   that was about 438 KB for one annotated field. Rules as lambdas cost almost
   nothing. Use `Annotations` when its rules pay for themselves.

## Settings

The controls package has no appsettings loader. The app owns its settings and
`HttpClient`; the runtime library supplies `BrowserHttpHandler.CreateClient()`.
A template adds an `AppSettings.cs` helper that reads `appsettings.json`, then
`appsettings.<Mode>.json`, with `HttpClient` and
`Microsoft.Extensions.Configuration.Json`, and passes values to the page:

```razor
<p class="md-body">Mode: @Mode</p>
<p class="md-body">API: @ApiUrl</p>
```

```razor
@code {
    [Parameter] public string Mode { get; set; } = string.Empty;
    [Parameter] public string ApiUrl { get; set; } = string.Empty;
}
```

The app sets those parameters when it creates the page. A local host counts as
development; any other host counts as production. The app's `Program.cs` loads
the files before it mounts the page.

## Events

A control reports what the user did with an `EventCallback` parameter, and the
members follow the C# controls of the package:

- Fields: `OnKeyDown`, `OnKeyUp`, `OnClearButtonClick` with `ShowClearButton`,
  and `DebounceInterval`, the wait before `ValueChanged` runs. 0 raises at
  once, and the newest keystroke is the one that runs. `TextField` also takes
  `OnInput`, which runs with the same wait.
- Select and autocomplete: `Open` and `OpenChanged`. Both add `SelectedValues`
  and `SelectedValuesChanged` for multi mode: `SelectField` turns it on with
  `Multiple`, and `Autocomplete` turns it on with `Multi` and can cap the picks
  with `Max`.
- Fields: `Error`, `Supporting` and `ErrorChanged`, so a form shows a broken
  value the same way on every input. `OtpField` keeps the old bool `Error`
  flag; `ErrorText` gives the message.
- Date and time pickers: `PickerOpened` and `PickerClosed`, beside `Error`,
  `Supporting` and `ErrorChanged`.
- Menu, context menu, popover, dialog, side sheet and bottom sheet: `OnOpen`
  and `OnClose`, beside `Open` and `OpenChanged`. A click on a `DialogAction`
  of a dialog closes it.
- Data grid: `OnCellClick` with the row, the column and the value, `OnCellEdit`
  with `Editable`, and `OnFilter` with `Filterable`, beside `OnPageSize`,
  `OnRowDoubleClick`, `OnSort`, `OnPage`, `OnSearch`, `OnSelect`, `OnRowClick`
  and `OnDetailsToggle`. A double click on a cell opens an input, and Enter or
  a move away reports the new text. The filter row keeps the rows that hold the
  text, and `OnFilter` reports that text and the count.
- File picker: `OnDragEnter`, `OnDragLeave` and `OnDrop`. The box shows a file
  that is over it, and the script says yes to the drag, so the drop lands there.
- Table: `OnRowDoubleClick`, beside `OnSort`, `OnSelectionChanged`,
  `OnRowClick` and `OnDetailsToggle`. A tree item adds `OnActivate`.
- Wizard: `OnBack`, `OnCancel` and `StepChanged`. The stepper has
  `StepChanged`.
- Snackbar: `OnDismiss`; alert: `OnClick` and `CloseIconClicked`.

## Display controls

These controls show content or values that the page hands in:

```razor
<Highlighter Text="The Material 3 design system" Term="design" />
<Image Src="cover.png" Alt="A cover" Width="160px" Radius="ImageRadius.Large" />
<Element Class="md-pill" Href="#data">A box that is a link</Element>
<Link Href="#data" Text="A text link" />
<AvatarGroup Count="12" Max="3">
    <Avatar Initials="AL" />
    <Avatar Initials="BK" />
</AvatarGroup>
<ToolBar Label="Actions">
    <EndContent><Button Label="Refresh" /></EndContent>
</ToolBar>
```

- `Highlighter` marks each part of `Text` that matches `Term`, and
  `CaseSensitive` matches the letters of the same case.
- `Image` takes a `Src`, an `Alt`, a `Width` and a `Height` in any CSS length,
  a `Fit` of `ImageFit.Cover` or `ImageFit.Contain`, a `Radius` of
  `ImageRadius.None`, `ImageRadius.Small`, `ImageRadius.Normal`,
  `ImageRadius.Large` or `ImageRadius.Circle`, and a `Loading` of
  `ImageLoading.Lazy` or `ImageLoading.Eager`.
- `Element` is a box for `ChildContent`, and a link when it has an `Href`.
- `Link` is a text link. `External` opens it in a new tab and keeps the new page
  from the old one, `Underline` of `false` draws the line on hover only, and
  `Disabled` takes the address away.
- `AvatarGroup` overlaps the avatars you put inside. `Max` is the number to
  show, and `Count` is the whole number, so the last avatar says `+N`.
- `ToolBar` puts `StartContent`, `ChildContent` and `EndContent` on one bar.
- `Chart` draws `Values` as one small picture: `Variant` is `ChartVariant.Line`,
  `ChartVariant.Bar`, `ChartVariant.Area`, `ChartVariant.Scatter` or `ChartVariant.Donut`,
  `Height` is the height in pixels, `Label` is the name a reader hears, `Color` sets the line
  or the bars, and `ShowGrid` draws three faint lines. `Series` takes named
  `ChartSeries` items and draws them in place of `Values`; each item has a name,
  numbers and an optional colour. Every point, bar and slice has a focusable
  target: hover or focus shows a value tip. An empty list draws the baseline
  alone, and one number draws a dot.
- `ColorPicker` shows a row of swatches and, with `ShowInput`, a hex field. A
  click on a swatch reports it, and the field reports `#rgb` or `#rrggbb` on
  Enter and on a move away. `Colors` sets the swatches, and an empty list offers
  the six theme colours.
- `Overlay` puts `ChildContent` above the page. `Placement` is
  `OverlayPlacement.Center`, `OverlayPlacement.Top`, `OverlayPlacement.Bottom`,
  `OverlayPlacement.Start` or `OverlayPlacement.End`, `Backdrop` puts a dim behind it
  and a click on the dim closes the layer, `Light` softens the dim, and
  `ZIndex` sets the level. The page keeps the open state, through `Open`,
  `OpenChanged` and `OnClose`.

`DateRangePicker` takes two dates for one span, and the picker of each end
stops at the date of the other:

```razor
<DateRangePicker From="@_from" To="@_to" FromChanged="FromPicked" ToChanged="ToPicked"
                 OnChange="RangePicked" Supporting="Two dates, in order."
                 Error="@(_from > _to ? "The last date comes before the first." : null)" />
```

`OnChange` runs when both ends are set and the first is not later than the last,
with `Range.From`, `Range.To` and `Range.Days`. `Min`, `Max`, `Required`,
`Disabled`, `FromLabel`, `ToLabel`, `Error` and `Supporting` work as they do on
the other fields. The page keeps the two dates through `FromChanged` and
`ToChanged`, as it keeps a `DatePicker` value. Default labels and placeholder
text of `DatePicker`, `TimePicker` and `DateRangePicker`, the filter hint, paging
text, export button, cell editing input text, row details and group text of
`DataGrid`, the row details labels of `Table`, and the month and editor text of
`CalendarScheduler` follow `MaterialLocale` and repaint when the locale changes.

## Sign-in and roles

The API says who the person is. The page only shows what the answer allows, so
every rule here keeps the page tidy, and does not guard the API.

```razor
<SignInCard Title="Sign in" Note="Use your work email."
            OnSignIn="SignedIn" OnError="Failed" />

<AuthorizeView Roles="Admin,Owner" Policy="admin.only">
    <ChildContent>
        <div class="md-card md-card--filled">Only an Admin or an Owner sees this.</div>
    </ChildContent>
    <NotAuthorized>
        <div class="md-card md-card--outlined">A guest sees this card.</div>
    </NotAuthorized>
</AuthorizeView>
```

- The app sets the address of the API in `AuthApi.BaseUrl`, and sets
  `AuthApi.Send` to its own HTTP transport. The controls package has no default
  transport. `AuthApi.UseCookie()` keeps the session in the cookie of the API,
  and `AuthApi.UseToken()` keeps a token in the page and sends it in the
  `Authorization` header.
- `Session` holds the person: `Current`, `IsAuthenticated`, `Roles`, `InRole`,
  `Fits`, `SignOut`, and the `Changed` event. `AuthorizeView` listens to it, so a
  sign-in or a sign-out shows at once and no page handler has to run.
- `Policies.Add("admin.only", user => user.InRole("Admin"))` names a rule, and
  the page names it with `Policy`.
- A token is a text of three parts, and the page reads the middle one. The
  signature is not checked in the page, because the page cannot keep a secret:
  the API checks it on every call.
- `PageGate` holds a whole page back, so a signed-out person sees the sign-in
  card and nothing else. Its `ChildContent` is the page, `Note` is a hint on the
  card, and `Login` is a sign-in screen of your own. The gate asks `AuthApi.Me`
  when it appears, so a cookie that is still live opens it after a reload, and a
  401 or a 403 brings the card back. Put the gate inside the `ChildContent` of a
  `PageLayout` to keep the page frame while the card shows, or put the gate in
  `MainLayout` around `@Body` so every page with that layout shares one gate.
- The sign-in card takes controls of the page: `<SignInCard Extra="…">` puts
  them under the two fields and above the button. A gate shows that card as it
  is, so a page puts its extra controls on the card. A second way in, such as a
  passkey or a company single sign-on, needs no screen of its own.

```razor
<PageGate Note="Use your work email.">
    <YourPage />
</PageGate>
```

A page passes each answer of its own calls to `AuthApi.Refused(answer)`, so a
session that ended in the API returns the shell to the card at once.

`AuthorizeView` and `PageGate` both listen to `Session.Changed`, and both stop
listening when they leave the page, so a page that shows one for a while leaves
no dead listener behind.

## Helpers and services

- `MaterialLocale` is the same locale service the C# path uses. `Use` switches
the locale, `Text` returns a built-in phrase, and `Digits` writes digits in the
locale. A change raises `Changed`, so the built-in control text on the page
repaints.
- `MaterialTheme` is the same theme service the C# path uses. `SetDensity`,
  `SetShape` and `SetDirection` set the control density, the corner scale and
  the page direction. `ApplySeed` uses a `#rgb` or `#rrggbb` seed colour for the
  accent and returns false for a text that is not a colour. `ClearSeed` goes
  back to the accent palette, and `SeedColor` and `HasSeed` tell whether a seed
  is in use. `CssTokens()` gives the tokens of the current theme as a text block
  a page can copy into its own stylesheet.
- `ThemeProvider` wraps a part of the page in its own colour scheme and accent.
  `Mode` is a `ThemeMode`, `Accent` is an `Accent`, and the content goes inside
  the tag. The tokens apply to that box only, so a dark panel can sit inside a
  light page.
- `Dialog`: `CloseOnEscape` and `CloseOnOutsideClick` are true by default. Set
  one to false so that Escape or a click behind the dialog keeps it open; a
  `DialogAction` or `Close()` then closes it. `CloseOnAction` is true by
  default; set it to false so a footer click needs code to close the dialog.
  `FixedHeader` and `FixedFooter` are false by default. Set them to true to
  keep the title or the footer actions in view while the dialog body scrolls.
  `Header` and `Footer` take custom markup in place of the `Title` heading and
  the `Actions` row; `Title` still names the dialog, and a click in the footer
  closes it when `CloseOnAction` is true.
- `DialogHost` is one host for dialog messages. Place one on the page and call
  `DialogHost.Show(title, body, action, fixedHeader, fixedFooter)` from any
  handler. `Show` returns a task with the text of the action the user picked,
  or null when Escape, an outside click or `Hide()` closes the dialog.
  `DialogHost.Hide()` closes it. The page keeps no open flag of its own. `Size`,
  `FixedHeader`, `FixedFooter`, `CloseOnEscape` and `CloseOnOutsideClick` on the
  host set defaults for the dialogs the service shows. The optional `size`,
  `fixedHeader`, `fixedFooter`, `closeOnEscape` and `closeOnOutsideClick`
  arguments of `Show` override them for one call; null, the default, uses the
  host setting.
- Pass an `IReadOnlyList<DialogHost.Action>` to `DialogHost.Show` for several
  actions with their own handlers. `Label` is the button text and the returned
  value, `Primary` makes the filled button, and `Handler` runs before the dialog
  closes. A handler can be an `Action` or a `Func<Task>`; await the task from
  `Show` to run work after the dialog closes:

  ```csharp
  var picked = await DialogHost.Show("Publish the site?", "The build is ready.", new[]
  {
      new DialogHost.Action("Cancel"),
      new DialogHost.Action("Publish", SaveAsync, primary: true),
  });
  if (picked == "Publish") await RefreshAsync();
  ```
- Pass a `RenderFragment` as the body of `DialogHost.Show` for custom markup,
  such as fields in a form. It takes one action label or a list of actions in
  the same way as the text body:

  ```csharp
  var picked = await DialogHost.Show("Project name", FormBody, new[]
  {
      new DialogHost.Action("Cancel"),
      new DialogHost.Action("Confirm", SaveAsync, primary: true),
  });
  ```
- `SnackbarHost` is one host for short messages. Place one on the page and call
  `SnackbarHost.Show(message, action, onAction, duration)` from any handler.
  `action` is the button label, and `onAction` is an optional `Action` or
  `Func<Task>` that runs when the button is clicked. An async handler is awaited
  before the message finishes closing. `duration` is the time in milliseconds
  before the message closes by itself: 4200 by default, and 0 keeps it on the
  page.
  `SnackbarHost.Hide()` closes the current message. Both hosts clean up when
  they leave the page.

## More of each control

- `ReportViewer`: `Definition` is the text of an `.rdlc` file, `Columns` and
  `Rows` are the field names and the data rows, and `Parameters` holds the report
  parameter values. It draws the report as pages in the page, with no server.
  `Label` names the viewer and `EmptyText` shows when there is no report to draw.
  A page header and footer in the report draw on each page they are set for,
  with `Globals!PageNumber` and `Globals!TotalPages`.
- `TreeTable`: `Headers` and `Rows` of `TreeTable.TreeRow`. A row holds its
  `Cells`, its `Children` and its `IsExpanded` state; `Add(...)` adds a child
  row, `Expanded(false)` closes one, and `OnSelect` and `OnToggle` report the
  row the user clicked. `TreeTable.TreeToggleEventArgs` carries `Row` and
  `Open`. Collapsed children keep the `hidden` attribute, as the C# table keeps
  them, and `RowCount` counts every row, children included.
- `VirtualTable`: `Headers`, `RowCount` and `Values`, a function that gives the
  cells of one row from its number. `Height` sets the scroll box, `RowHeight` is
  the starting height guess for rows that have not been shown yet, and
  `OnRowClick` reports the row number. Only the rows near the scroll position
  are in the page. A row taller than `RowHeight` keeps its real height, so
  wrapped text stays visible and the last row is still reachable. With no
  `Values`, each row shows `Row N`.
- `VirtualList`: `Count`, `Height`, `RowHeight` and `ItemTemplate`. Only the rows
  near the scroll position are in the page; a scroll builds the rows that come
  into view. A row taller than `RowHeight`, such as one with wrapped text or a
  tall template, keeps its real height, so the padding and the last row stay
  correct.
- `DataGrid`: `SavedViews`, `SaveView`, `ApplyView` and `DeleteView` save and
  restore the filter, the row count and the page, and `ResizableColumns` adds a
  drag handle to each heading. `PinnedLeading`, `PinnedTrailing` and
  `PinnedWidth` pin columns at the start and end so they stay in view while the
  table scrolls sideways. `Exportable` adds an Export CSV button to the footer,
  `ExportFileName` sets its file name, `ToCsv()` returns the shown rows as CSV
  text and `ExportCsv(fileName)` downloads them. `Filterable` shows a filter
  field whose default hint follows `MaterialLocale`; `FilterPlaceholder` sets a
  hint of your own. `GroupBy` sets the column that
  groups the rows, and `Summaries` takes a list of `GridSummary` entries
  (`new GridSummary(column, SummaryKind.Sum)`) that add a summary row at the end
  of each group. Group labels, summary labels and the row details labels follow
  `MaterialLocale`. A click on a group header closes or opens the group; the
  `IsGroupCollapsed`, `CollapseGroup`, `ExpandGroup` and `ToggleGroup` members do
  the same from code.
- `Button`: `Type` is `ButtonType.Button` or `ButtonType.Submit`.
- `TextField`: `Type` is a `TextFieldType`, such as `TextFieldType.Email` or
  `TextFieldType.Date`.
- `SelectField`: `Multiple` turns the select into a combobox trigger with a
  multiselectable listbox and removable chips below it. `SelectedValues` and
  `SelectedValuesChanged` hold the picks in pick order; unknown or repeated
  values are ignored. Arrow keys, Home, End, Enter, Space and Escape work on the
  trigger, and removing a chip returns focus to it. `Disabled`, `Required`,
  `Error`, `Supporting` and `Size` work in both modes. The trigger and options
  carry ARIA state, and a polite status reads the count of picks.
- `Autocomplete`: `Multi` turns picks into chips, `Max` sets the limit (0 means
  no limit), and `SelectedValues` and `SelectedValuesChanged` hold the picks.
  The control keeps the first picks when `SelectedValues` holds more than
  `Max`. The input is a combobox linked to the listbox, the chips have a group label,
  and a polite status reads the count. Arrow keys and Enter choose an option,
  Escape closes the list, and Backspace or Delete in an empty field removes the
  last chip. Chips remove with a labelled button that returns focus to the
  input, and `Disabled` blocks changes.

```razor
<SelectField Label="Environments" Options="Environments" Multiple="true"
             SelectedValues="@_environments" SelectedValuesChanged="EnvironmentsChanged" />
<Autocomplete Label="Reviewers" Options="Teams" Multi="true" Max="2"
              SelectedValues="@_reviewers" SelectedValuesChanged="ReviewersChanged" />
```
- `Fieldset`: `Legend` is the text of the native legend, `ChildContent` is the
  group of fields, and `Size` and `ClassName` set the size and extra classes.
  Any other attribute lands on the `fieldset` element.
- `Hide` and `Show`: `Mode` is `VisibilityMode.Above` or `VisibilityMode.Below`,
  and `Breakpoint` is a `Breakpoint`.
- `Stepper`: `Linear` keeps the user from a step past the next one,
  `AlternativeLabel` puts each label under its marker, `ErrorStep` marks the
  step that broke, and `Disabled` keeps the user from every step.
- `TreeView` and `TreeItem`: `Dense` makes the rows shorter, `Selected` marks the
  row the user picked, `Disabled` keeps a row from opening, and `EndText` puts a
  short note at the end of the row.
- `Alert`: `Variant` is `ButtonVariant.Text`, `ButtonVariant.Filled` or
  `ButtonVariant.Outlined`, `Dense` and
  `Square` change the shape, and `ShowCloseIcon` shows the close icon even when
  the page takes no handler.
- `Tooltip`: `Placement` is `OverlayPlacement.Top`, `OverlayPlacement.Bottom`,
  `OverlayPlacement.Start` or `OverlayPlacement.End`, `Arrow`
  puts a small arrow against the content, `Delay` is the wait in milliseconds
  before the tip shows, and `Disabled` keeps the tip away.
- `NavigationDrawer`: `Open` shows the drawer and its scrim over the page, and
  `OnToggle` runs with the new state when `Open` changes, so one page can keep
  the drawer, the app bar and the rest of the shell in step.

