# Spike: `.razor` files in an IL-compiled browser-wasm app

Steps 1 to 4 of [RAZOR-PLAN.md](../../RAZOR-PLAN.md), and the one-command build.

- **Step 1.** A `.razor` file compiles against our own component types.
- **Step 2.** The render tree goes into the page through the `Dom` layer.
- **Step 3.** `@onclick` runs its `EventCallback`, and the page paints again.
- **Step 4.** A text field with `@bind`: typing changes the component value and the
  page paints again.
- **The paint diffs.** A paint syncs the page with the new tree. It keeps the same
  field node, so the field keeps its focus and its caret while the user types.
- **One command.** `dotnet publish` runs the Razor pass, then the IL compiler. No
  script, no environment variables.

Result: **one module of 837,422 bytes, and no `_framework` folder.**

## Build it

```bash
cd spike/razor-il/App
dotnet publish -c Release -o out
```

Two steps happen inside that command, and this is the finding of step 4:

1. **The Razor compiler runs with the real ASP.NET Core types.** The app's
   `MaterialAOTWasm.Razor.targets` copies
   `MaterialAOTWasm/buildTransitive/razor-pass/` into `obj/material-razor/pass`,
   builds it with the app's `.razor` files, and adds the C# it writes to
   `obj/material-razor/gen`. That project uses `Microsoft.AspNetCore.App` and
   ships nothing. Razor does not recognise `@bind` against our own types, even with
   `BindConverter` and `EventCallback.Factory.CreateBinder`, so the real ones are
   needed here.
2. **The IL compiler runs against our own runtime.** `App/` compiles its own C#
   and the generated C#, with `Microsoft.DotNet.ILCompiler.LLVM` and the stub
   types, then publishes one module.

The pass runs only when a `.razor` file or the pass project changed. A stamp file
in `obj/material-razor` records the last run, so a second publish skips it: the
log says `Skipping target "MaterialRazorCompile"`.

The pass copies the app's `.razor` files with their folders, and gives the pass
the app's root namespace. So a control in `Components/Material/Button.razor`
becomes `SpikeRazor.Components.Material.Button`, and `_Imports.razor` in that
folder tops it up.

`MaterialAOTWasm.targets` also passes `DOTNET_EMSCRIPTEN_LLVM_ROOT`,
`DOTNET_EMSCRIPTEN_BINARYEN_ROOT`, `DOTNET_EMSCRIPTEN_NODE_JS` and `EM_CACHE` to
the link step, so `dotnet publish` needs no setup. The paths come from the packs
the wasm SDK found, never from a version number in the build files.

## What is here

| Folder | What it is |
|---|---|
| `App/` | `Counter.razor`, `PageRenderer.cs`, `MarkupParser.cs`, `Program.cs`, `index.html`. References `MaterialAOTWasm.Base` for `Dom`, the theme and the start hook. |
| `Stub/` | Our assembly, named `Microsoft.AspNetCore.Components`: `ComponentBase`, `RenderTreeBuilder`, `RenderFragment`, `EventCallback`, `BindConverter`, `[Parameter]`, `EventHandlerAttribute`, `MouseEventArgs`, `ChangeEventArgs`, plus a tree of `ElementNode`, `TextNode`, `MarkupNode` and `AttributeEntry`. |
| `Web/` | An assembly named `Microsoft.AspNetCore.Components.Web` with `[EventHandler("onclick", ...)]`, `oninput` and `onchange`. |

## What the page does

At load:

```html
<div class="counter"><h1>Spike</h1><span>Value: 3</span><p>Positive</p>
<ul><li>alpha</li><li>beta</li></ul>
<input class="md-input" type="text" value="world">
<p class="greeting">Hello, world</p><button class="md-button">Add</button></div>
```

Type into the field, and the page paints again:

```html
<input class="md-input" type="text" value="typed">
<p class="greeting">Hello, typed</p>
```

The field node stays: `?type` logs `same field: true, focused: true`, so the caret
survives the paint.

![After typing](../../artifacts/razor-il-bind.png)

Open the page with `?type` to type for a headless check, or with `?click` to
press the button. `Click` adds one to `Value`.

## The copied control

The page also holds a control that the tool copied into this app:

```bash
material add button --razor
```

It writes `Components/Material/Button.razor`, `Components/Material/_Imports.razor`
and `material.json`. The `.razor` file is written the way a Blaizio control is:
a `class` it builds, a `disabled` flag, `@attributes` for the attributes the app
passes, an `OnClick` callback and child content:

```razor
<button class="@Css" disabled="@Disabled" @attributes="Attributes" @onclick="OnClick">@ChildContent</button>
```

`PageRenderer` takes any `ComponentBase`, so the page shows the copied control
under the counter. One page holds one renderer: a second renderer on the same
page puts the first page away, so the copied button rides in the page's tree
and no `#copied` div is needed:

```html
<div class="counter">…<button class="md-button" aria-label="Save the form">Save</button></div>
```

Open the page with `?copy` to click it. The log shows
`[page] clicked the copied button: Save` and `[spike] the copied button fired`.

![The copied control](../../artifacts/razor-il-copied-button.png)

The app depends on those three files, so copy them again when you make a fresh
clone of the spike.

## How the renderer works

`PageRenderer` keeps a slot tree. A paint walks the new tree and the old one
together:

| Change | What the paint does |
|---|---|
| tag differs, or there is no old slot | creates the element and its children |
| tag is the same | keeps the node, then syncs its attributes, its text and its children |
| an attribute differs | `SetAttr`; a value that went away is removed |
| the text differs | `SetText` on the one text child, or `SetContent` for markup |
| more old children than new | drops the extra ones |

Event listeners are set once, when the element is made: `Dom.OnEvent` for a
callback (`onclick` listens to `click`), `Dom.OnValue` for a `@bind` binder.
Because the node is kept, the listener and the caret stay too.

| Tree item | Page result |
|---|---|
| `ElementNode` | `Dom.Create(tag)`, `SetAttr` for each value attribute |
| attribute with an `EventCallback` | `Dom.OnEvent(handle, name, ...)`; the `on` prefix is dropped |
| attribute with a `@bind` binder | `Dom.OnValue(handle, name, ...)`, so the binder receives the field text |
| text children only | one `SetText` |
| `TextNode` beside other content | a `span` with the text |
| `MarkupNode` | read by `MarkupParser` into elements, then appended; no wrapper |
| blank text or markup | dropped |

## What blocked it, and what cleared it

1. **`@onclick` became literal text.** The file must import
   `Microsoft.AspNetCore.Components.Web`, and the `[EventHandler]` declarations
   must sit in a referenced assembly named `Microsoft.AspNetCore.Components.Web`.
2. **`@bind` was not recognised at all,** even with `BindConverter`,
   `EventCallback.Factory.CreateBinder`, the full `IComponent` and the optional
   `CultureInfo` overloads. The compiler also wanted
   `RenderTreeBuilder.SetUpdatesAttributeName`, and the C# for the `@code` block
   sits in a second generated file, `*.decl.g.cs`. The workaround is the two-step
   build above: Razor with the real types, then the IL compiler with ours.
3. **The listener name was wrong.** Razor says `onclick`; `addEventListener`
   wants `click`. The renderer drops the `on` prefix.
4. **`EventCallback<T>` first returned at once** without calling the handler; it
   now runs `Action<T>` and `Func<T, Task>`.
5. **Text and markup needed work.** The renderer joins a text run, drops blank
   markup, and parses markup into elements.
6. **The link step failed with `LLVM_ROOT is set to empty value`.** The wasm SDK
   sets none of the four emcc values. `MaterialAOTWasm.props` now adds them to
   `EmscriptenEnvVars`, which is the environment the linker passes to emcc.
7. **The Razor pass wrote its files into the package folder** when it ran from
   `obj`. It is copied to `obj/material-razor/pass` first, so the package folder
   stays read only.
8. **`@ChildContent` printed its type name.** `AddContent` had no
   `RenderFragment` overload, so the fragment went through the `object` one and
   became the text `Microsoft.AspNetCore.Components.RenderFragment`. The builder
   now calls the fragment, as Blazor does, so its items land in the tree.
9. **`PageRenderer` took a `Counter`.** `BuildRenderTree` is protected, so the
   stub now has `ComponentBase.Render`, and the renderer takes any
   `ComponentBase`.
10. **`@attributes` did not compile.** The stub had no
   `RenderTreeBuilder.AddMultipleAttributes`, and the generated code also calls
   `Microsoft.AspNetCore.Components.CompilerServices.RuntimeHelpers.TypeCheck`.
   Both are in now, so a control written as Blaizio writes them compiles.

## What `PageRenderer` and `MarkupParser` are for, and where they live

They are not extra code around the controls. They are the part that Blazor gives
a Blaizio app, written because this app has no Blazor:

| File | The job | What Blazor calls it |
|---|---|---|
| `PageRenderer` | Builds the tree, writes the DOM, diffs it, and runs the handlers | `Renderer` and `WebRenderer` |
| `MarkupParser` | Reads the static markup that Razor folds into one string | the markup frame of the renderer |

A test showed why the parser is needed: with plain text in its place, the page
showed `&lt;p&gt;Positive&lt;/p&gt;` instead of a paragraph.

Both now live in `MaterialAOTWasm.Base`, in `MaterialAOTWasm/Razor/`, with the
component model they need. This app has no code for any of that: it references
`MaterialAOTWasm.Base` and `MaterialAOTWasm.Web`, and calls
`new PageRenderer(component).Mount("#app")`. The second assembly is named
`Microsoft.AspNetCore.Components.Web`, because the Razor compiler finds the
`onclick` names only there; it carries no code that ships to the browser.

## What this does not prove

No component inside a component, no `@bind-Value` between components, and no
cascading values. The event data is empty: handlers get a default
`MouseEventArgs`. The markup reader handles tags, attributes and text; it does not
decode entities. Keys are not used, so a reordered list moves its content, and
`@key` is ignored. And the build needs the ASP.NET Core types at build time,
though none of them ship to the browser.
