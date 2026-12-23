# Plan: Razor files that compile with the IL compiler to one `.wasm`

This note records what Blaizio does, what of it we can use, and how our controls can
be written in `.razor` files and still publish as one module with no `_framework`
folder.

## 1. What Blaizio does

Blaizio is a Blazor component library. Its source is at
<https://github.com/blaizio/blaizio> (MIT), and its docs are at
<https://blaiz.io/docs>.

| Piece | What it is |
|---|---|
| `Blaizio.Base` | A NuGet package of headless primitives. Behavior, ARIA, keyboard, focus, a `data-state` contract. No CSS. |
| `Blaizio.Ui` | The styled layer: one folder per component, each with a `.razor` file and `.cs` helpers. **Not a package.** It is the source the registry is built from. |
| `Blaizio.Cli` | The `blaizio` dotnet tool. It copies component source into the app, rewrites the namespace, resolves dependencies, wires the CSS, and records hashes. |
| Registry | Static JSON: `index.json` plus one `<name>.json` per item, with the file text inlined. `blaizio build` makes it from `Blaizio.Ui`. |

How a component is written, from `src/Blaizio.Ui/Components/Button/BzButton.razor`:

```razor
@namespace Blaizio.Ui

<BasePrimitive Element="button"
               Attributes="BuildAttributes()"
               ChildContent="@Content"
               RenderAs="@RenderAs" />

@code {
    [Parameter] public ButtonVariant Variant { get; set; } = ButtonVariant.Default;
    [Parameter] public bool Disabled { get; set; }
    [Parameter] public EventCallback<MouseEventArgs> OnClick { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? Attributes { get; set; }
}
```

So a Blaizio component is plain Blazor: `ComponentBase`, `[Parameter]`,
`RenderFragment`, `EventCallback`. The behavior lives in the package. The markup
and the class lists live in the file the user owns.

`blaizio.json` is the record: `namespace`, `output`, `style`, `preset`,
`registry`, and `installed`, where each entry lists `path` and a
`sha256` hash of the file as written. The hash is what lets `update` keep a file
the user changed.

## 2. What we can use as it is

- **Source ownership.** `material add <name>` already copies a control file into
  the project under `Components/Material`, with `material.json` holding a hash per
  file, and `material update` keeps edited files. This is the same model, and it
  works today.
- **Behavior in a package.** `MaterialAOTWasm.Base` holds the DOM layer, the
  theme, the icons, the sizes and the signals. A copied control calls it.
- **The registry shape.** A folder of JSON with inlined text is a good target for
  a later `material build`, near the end of this plan.

## 3. What we cannot use

Blaizio's components are Blazor components. Their base types come from
`Microsoft.AspNetCore.Components`, and a Blazor app carries the .NET runtime to
the browser: 38 `.wasm` files in `_framework`, 17 MB in the folder. Our product is
the IL compiler: one module, no folder, 806,879 bytes for the button, the field
and the card.

The IL compiler has no Blazor renderer. So the work is to give the Razor compiler
a small runtime we own, or to give up `.razor`.

## 4. The three possible designs

### A. A small runtime that satisfies Razor output (recommended)

Razor does not need Mono. It needs types with these names, which the generated
code calls:

| Type | Members the generated code uses |
|---|---|
| `ComponentBase` | `BuildRenderTree`, `StateHasChanged`, `ShouldRender`, `OnInitialized(Async)`, `OnParametersSet(Async)`, `OnAfterRender(Async)`, `Dispose`, `IAsyncDisposable` |
| `RenderTreeBuilder` | `OpenElement`, `AddAttribute`, `AddContent`, `AddMarkupContent`, `AddComponentParameter`, `SetKey`, `CloseElement`, `OpenComponent`, `CloseComponent` |
| `RenderFragment`, `RenderFragment<T>` | `Render` |
| `EventCallback`, `EventCallback<T>` | `InvokeAsync`, `HasDelegate`, and `Factory.Create` |
| `[Parameter]`, `[CascadingParameter]`, `[Inject]` | attributes |
| `ElementReference` | `@ref` targets |

Plan: a project named `Microsoft.AspNetCore.Components` that holds our own
definitions of these types, plus a `Renderer` of ours that turns the builder
calls into `Dom` calls. Then:

1. The Razor SDK (`Microsoft.NET.Sdk.Razor`) compiles the user's `.razor` files to
   `BuildRenderTree` overrides. The output binds to our assembly by name, so the
   same source compiles against it.
2. Our app calls `Renderer.Mount<App>(...)`, which runs the lifecycle, builds the
   tree, and creates the DOM through the existing `Dom` layer in `Base`.
3. A DOM event in `dom.js` calls the `EventCallback` that the builder stored for
   that node, and `StateHasChanged` re-runs `BuildRenderTree` and patches the
   nodes.
4. `dotnet publish` with the IL compiler makes one module. No `_framework`.

Work needed, in order:

| Step | What it gives | Test |
|---|---|---|
| 1 | A spike: a `.razor` file that compiles in a browser-wasm IL-compiled app against a stub `Microsoft.AspNetCore.Components` | The module builds and `Main` runs |
| 2 | The render tree to DOM: elements, attributes, text, `@if`, `@foreach`, `@code` | A page of static markup matches the expected HTML |
| 3 | Events: `@onclick`, `EventCallback`, `StateHasChanged`, a click changes the page | A counter button |
| 4 | Parameters and composition: a component inside a component, `ChildContent`, `@bind` | A card with a bound field |
| 5 | `material add --razor` copies `.razor` files, and `_Imports.razor` is topped up | A copy of `Button.razor` compiles and shows |

Risk: this is a re-implementation of a part of the Blazor component model. It is
small if we keep to one renderer, no routing, no JS interop beyond `dom.js`, and
no cascading values in the first version. The trimmer must see every type, so
components are activated through a generated factory table, not reflection.

Open question for step 1: whether the real Razor generator accepts a
same-named assembly with a different version. If it does not, the fallback is a
small source generator that writes the same `BuildRenderTree` calls for the
subset of Razor syntax we support.

### B. A Razor-to-Dom source generator of our own

Write our own reader for a Razor subset and emit direct `Dom` calls. No
`Microsoft.AspNetCore.Components` at all. This is smaller than it sounds only if
the subset stays small, but it is a second compiler to keep correct, and it drifts
from real Razor syntax. Use only if A's step 1 fails.

### C. No `.razor`; keep the C# builder API

Today's API: `new Button("Save").Root`, `new Card(...).Title(...)`. It already
publishes as one module. The cost is that the markup is C#, not `.razor`, so a
Blaizio user does not recognize it.

## 5. Suggested order

1. **Spike A step 1: done, and it passed.** A `.razor` file compiles against our
   own component types and publishes as one module of **789,216 bytes**, with no
   `_framework`. The spike is in [spike/razor-il](spike/razor-il), with the
   blockers written down:
   - `@onclick` stays literal text unless the file imports
     `Microsoft.AspNetCore.Components.Web` **and** the `[EventHandler]`
     declarations sit in a referenced assembly named
     `Microsoft.AspNetCore.Components.Web`. The app assembly is not enough, and
     the `Microsoft.AspNetCore.App` framework reference cannot be used with
     `browser-wasm`.
   - Static markup arrives through `AddMarkupContent`, so the renderer must
     write it as markup.
   - A handler with no parameters did not compile; it takes `MouseEventArgs`.

   Design A therefore stands.
2. **Spike A step 2: done.** The render tree goes into the page through `Dom`,
   and the module is **802,314 bytes** with no `_framework`. The page holds
   `<h1>Spike</h1>`, `Value: 3`, the `@if` paragraph, the two `li` and the
   `md-button`. Two rules came out of it: a callback must never be written as an
   attribute, and static markup needs a place in the DOM (today a `span` with
   `SetHtml`, which is wrong for a block element). Next is step 3: events, then a
   re-render.
3. **Step 3: done.** A click runs its `EventCallback` and the page paints again:
   `Value: 3` becomes `Value: 4`. A static markup block is parsed into elements,
   so `<p>Positive</p>` no longer sits inside a `span`. The module is **816,418
   bytes**, with no `_framework`. Two rules came out of it: the listener name
   drops the `on` prefix (`onclick` listens to `click`), and a callback must call
   its handler (`EventCallback<T>` first returned at once). Next is a field with
   `@bind`.
4. **Step 4: done, with a plan change.** A field with `@bind` works: typing sets
   the value and the page paints again, from one module of **820,680 bytes** with
   no `_framework`. But Razor does **not** recognise `@bind` against our own
   types, even with `BindConverter` and `CreateBinder`. So the build has two
   steps: the Razor compiler runs with the real ASP.NET Core types and writes C#,
   and the IL compiler compiles that C# against our runtime. None of the ASP.NET
   Core code ships to the browser. This is the shape the product follows:
   a `dotnet` build step with the real packages, then a wasm publish with one
   module.
5. **The product build: done.** `MaterialAOTWasm/buildTransitive/MaterialAOTWasm.Razor.targets`
   runs the Razor pass without a script, and only when a `.razor` file or the pass
   project changed; a stamp file in `obj/material-razor` decides it.
   `MaterialAOTWasm.targets` passes the Emscripten values to the linker, and takes
   the paths from the packs the wasm SDK found, so no version number is written
   in the build files. So one command builds the whole app:

   ```bash
   dotnet publish -c Release -o out
   ```

   The pass is a small project that is copied to `obj/material-razor/pass`, takes
   the app's `.razor` files, and writes C# to `obj/material-razor/gen`. The spike
   publishes **837,598 bytes** in one module with no `_framework` folder, with no
   script and no environment variables. The paint also diffs now, so a field keeps
   its focus and caret while the user types. The spike's `PageRenderer` takes any
   `ComponentBase`, and it mounts a `Button.razor` that `material add --razor`
   copied: the button shows, and its click runs the handler the app gave it.

   The control is written as Blaizio writes one: `class="@Css"`,
   `disabled="@Disabled"`, `@attributes="Attributes"` for
   `[Parameter(CaptureUnmatchedValues = true)]`, `@onclick` and child content. It
   needed two additions to the runtime: `AddMultipleAttributes` and
   `RuntimeHelpers.TypeCheck`.

   The renderer and the markup reader are not extra code around the controls. A
   Blaizio app gets them from Blazor (`Renderer`, `WebRenderer` and its markup
   frames). This app has no Blazor, so `PageRenderer` does that job, and
   `MarkupParser` reads the static markup that Razor folds into one string. With
   plain text in place of the parser the page showed `&lt;p&gt;Positive&lt;/p&gt;` instead of
   a paragraph.

   Both are now product code: `MaterialAOTWasm/Razor/` holds `Components.cs`
   (the component model), `PageRenderer.cs` and `MarkupParser.cs`, and
   `MaterialAOTWasm.Base` compiles them. The spike app has no such code left. A
   second assembly, `MaterialAOTWasm.Web`, is named
   `Microsoft.AspNetCore.Components.Web` and declares `onclick`, `oninput` and
   `onchange`, because the Razor compiler finds those names only in an assembly
   with that name.

   The packages carry all of it. `MaterialAOTWasm.Web` packs
   `buildTransitive/MaterialAOTWasm.Razor.targets`, the `razor-pass/` folder,
   `MaterialAOTWasm.Base.props/.targets`, `dom.js`, `material.css` and the
   runtime of `MaterialAOTWasm.Base`. `MaterialAOTWasm.Base` and
   `MaterialAOTWasm.Controls` depend on it, and the C# package, `MaterialAOTWasm`,
   stays apart: it holds no `.razor` file. `dom.js` and `material.css` travel
   inside the package, so the props name them where they are, and the link step
   looks again when it runs, because a file found at evaluation time is not
   always there. A
   project with only package references published one `pkgrazor.wasm` of
   822,946 bytes with no `_framework` folder. The DLL spike in `spike/razor-dll/`
   builds the whole page the same way: one module, `RazorDllApp.wasm`, of
   3,122,587 bytes.
5. **The tool: done.** `material add button --razor` copies `Button.razor` from
   `MaterialAOTWasm.Web/Razor/`, records its hash in `material.json` like a C# file, and
   tops up `_Imports.razor` beside it with `@using Microsoft.AspNetCore.Components`
   and `@using Microsoft.AspNetCore.Components.Web`. A line is only written when
   it is missing, so a second add changes nothing. `material update` keeps the
   user's edits, for a `.razor` file as for a C# file. A C# file and a `.razor`
   file may carry the same name: without `--razor` the C# file is copied, so
   `material add button` behaves as it did before this step.
6. **All the controls as `.razor`: done.** `MaterialAOTWasm.Web/Razor/` holds 120
   files: 111 controls that draw markup, on the same `md-*` classes the
   stylesheet has, and the four files they share (`_Imports`,
   `MaterialControl`, `MatForm` and `ValidationMessage`). The set compiles in
   one project against `MaterialAOTWasm.Base`, and `material add <name> --razor`
   copies any of them. The field caret is safe: a paint diffs the slot tree and
   keeps the node, so the focus and the caret stay.

   The rules the whole set follows, because one file must compile alone against
   the stub and the Razor pass must read it with the real ASP.NET types:

   - A `.razor` control names a `MaterialWasm` type only for a call the page may
     make to the runtime: `Dom` for a timer or the clipboard, `Session`,
     `Policies` and `AuthApi` for the sign-in, `Env` for a setting and
     `MaterialTheme` for the theme. The Razor pass stubs all of them. A variant
     is a string (`"filled"`, `"outlined"`), not an enum.
   - An icon is markup the page passes in: `Icon="@((MarkupString)Icons.Svg("add"))"`.
     So `MarkupString` is part of the component model and the renderer reads it.
   - The event names are `onclick`, `ondblclick`, `oncontextmenu`, `onmousemove`,
     `onmouseenter`, `onmouseleave`, `oninput`, `onchange`, `onkeydown`,
     `onkeyup`, `onkeypress`, `onfocus`, `onblur`, `onsubmit`, `onclose`,
     `ontoggle`, `onscroll` and `onwheel`. A change handler gets the field text,
     a key handler gets the key, and the rest get the event only.
   - A click handler takes `MouseEventArgs`. A parameterless method group does not
     bind to the element's callback.
   - A slot the C# control adds by method (`AddAction`, `AddItem`) is a
     `RenderFragment` or a list of a small record the file declares.
   - A name the control does not know goes to its `Attributes` property, which
     `[Parameter(CaptureUnmatchedValues = true)]` marks, and the markup writes it
     on the root element. Two such names both land there. A control without that
     property stops the build with the component and the name, so a wrong name
     cannot vanish.

   The helpers that draw nothing stay in the base package: `ControlSizeCss`,
   `Motion`, `ErrorProvider`, `ValidationProvider`, `FormModel<T>`, `ToastQueue`,
   `PickedFile`, and the enums. `Confirm` is a control, so it has a
   `Confirm.razor`: a dialog with a title, a message and two answers, and Escape
   answers no.

   `MaterialAotRazorSite/` shows the set on one page. It takes all 120 files
   from the `MaterialAOTWasm.Web` library, which sets `MaterialRazorLibrary` and
   adds them to the Razor pass under `Components/Material`, so the site holds no
   copy. The page draws 109 of the 111 controls, in eleven section files and in
   `Site.razor`; `PageGate` and `FormRules` have no spot on the page. It
   publishes as one module of 3,126,035 bytes (about 3.1 MB) with no
   `_framework` folder, and the page shows the controls with their icons. Two
   faults came out of it. A `MarkupString?` parameter arrived boxed, so
   `AddContent(int, object?)` escaped it and an icon showed as text. And the
   DOM layer made an `svg` with `createElement`, which gives an HTML unknown
   element that draws nothing. Both are fixed, and a renderer test holds the
   first one.
7. **A registry.** `material build` writes per-item JSON from the source tree, so
   `material add` can read names and versions from a URL.

## 5b. The real component model, behind the current path

The spike in [spike/real-dll](spike/real-dll) shows that the real
`Microsoft.AspNetCore.Components` runs in this build: one wasm module, no Mono,
no `_framework`, a real `Renderer`, and a click that renders the page again.
The migration now runs beside the model above, on branch `real-renderer`, so the
site keeps working until the new path passes.

| Piece | Where it is |
|---|---|
| The DOM layer, the icons, the signals, the AOT back end | `MaterialWasm.Runtime`, one project that both paths reference |
| The model this repository owns | `MaterialAOTWasm/Razor`, on top of `MaterialAOTWasm.Base` |
| The real model and its renderer | `MaterialAOTWasm.RealRenderer`, `FrameRenderer` |
| The tests of the new renderer | `MaterialRealTests`, on the in-memory page |

`FrameRenderer` applies the edits of each `RenderBatch`: insert, remove, text,
markup, attribute and permutation. A place that no edit names keeps its node, so
one paint touches only the part of the page that changed.

A control keeps no node of its own. Its frames go where the control sits, so the
page holds no wrapper element around a control. The edits of one diff are a part
of the buffer of the batch, so read them through the segment and not from the
start of the array: a diff after the first one names the wrong frames otherwise.

A region keeps no node either. The markup a page passes into a control as
`ChildContent` arrives in a region of that control, and the frames of a region
take the places of their parent, one after another.

An event handler is kept under the id that the component model gives it, and a
click goes back through the model's own dispatch. That works for every shape of
handler, including the `EventCallback<T>` that a `.razor` page writes, and the
component that wrote the handler is the one that paints again.

The arguments of an event are built from the fields that the page sends with it,
as lines of `name=value`: where a click happened, the key of a key event, or the
amount of a wheel. A click, a key event, a wheel, a focus and a box that changes
give their own arguments. The value of a box arrives as text, so a page that
reads a check as a bool must wait. A binder from `@bind` hides its arguments, so
the name of the event says what it takes: `onchange` and `oninput` give
`ChangeEventArgs`. The attributes that a control spreads with
`@attributes` come as ordinary attributes, so the renderer needs nothing new for
them; a later attribute of the same name still wins, as in Blazor.

A control keeps no node of its own, so its content goes before the places that
follow the control in its parent, not at the end of the parent. Without that
rule a control in the middle of a page put its markup after its later siblings.

A submit that the page handles stops the browser's own submit, in `dom.js`.
Without that, the browser sent the form to the server and the page lost its
state.

`Binding` is the one type that cannot sit in `MaterialWasm.Runtime`: a partial
type cannot span two assemblies, and the half that binds a control needs the
controls. So each path compiles both files of `Binding` in its own assembly.

Order of the rest:

1. **`@bind-Value` between components: done, and the renderer needed nothing.**
   A page that writes `@bind-Value` gives a control three parameters: `Value`,
   the `ValueChanged` callback and a `ValueExpression`. The real component model
   assigns them, and `FrameRenderer` never reads them, because a parameter is
   not an attribute and no edit names it. So a `string` bind, a `double` bind and
   a box that binds with plain `@bind` all work; the last one gets
   `ChangeEventArgs`. `ABoundFieldOfTheSiteReadsWhatIsTyped` in
   `MaterialRealTests` holds the whole chain: the control takes the three
   parameters, typing reaches the page, and a button on the page puts the value
   back in the control. The site's model form binds the same way: on port 8139,
   a typed address and `12` seats plus a click on "Create account" show
   "Sent for ada@pearlve.dev with 12 seats.".
2. **`MaterialAotRazorSite` stays on `PageRenderer`.**
   The site ran on `FrameRenderer` for a while, but the real component model
   and its reflection data raised the module from about 3.6 MB to 6.0 MB. The
   site now mounts the component model this repository owns with
   `PageRenderer`. The router and the layout base live in `MaterialWasm` too,
   and the build reads `@page` and `@layout` into the route and layout tables.
   `SiteLayout` holds the docs chrome and wraps the `Site` page at `/`. It
   shows only the controls: no routed accounts demo, sign-in gate or report
   demo. `build.sh` publishes this build to `out`, and the deploy workflow
   serves it at the root.
3. Remove the model this repository owns, and the Razor pass stub, when the site
   no longer needs them.

The size is settled enough: the real path publishes **5,174,633 bytes** (about
5.2 MB) and the razor path **3,205,016 bytes** (about 3.2 MB). The 3.2 MB that
trimming saved came from one line: a `TrimmerRootAssembly` for
`Microsoft.AspNetCore.Components` kept code that no page calls. The six feature
switches that remain are the defaults of the target and change no byte.

## 6. What stays true

- One `.wasm`, no `_framework`, and the IL compiler for the output.
- The user owns the copied source, and a hash in the manifest tells their edit
  from a new upstream file.
- Behavior in `MaterialAOTWasm.Base`, markup in the file the user owns.
- Every DOM call exists once, in `dom.js`, and the C# side calls it through
  `DllImport`.

## 7. Facts to check before step 3

- Cost of the runtime surface: the stub, the renderer and the markup reader add
  27,202 bytes to the 789,216-byte step 1 module (816,418 bytes). That is still
  close to the 806,879-byte control page.
- `dom.js` events: it has `On` and `OnValue`; the renderer needs a table from node
  to event name to the `EventCallback` it skipped.
- Trimming: ILCompiler reports what it cannot see. Any reflection in the renderer
  will show up there, and it must go.
