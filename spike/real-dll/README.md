# Spike: the real Microsoft.AspNetCore.Components, without Mono

Result: **it works**. A page written with the real component model runs in the
ahead-of-time WebAssembly build of this repo, with no Mono and no `_framework`
folder.

```bash
bash spike/real-dll/build.sh       # one module: out/realdll.wasm
```

Serve `App/out` over HTTP and open `index.html`.

## What is real, and what is ours

| Piece | Where it comes from |
|---|---|
| `ComponentBase`, `RenderTreeBuilder`, `EventCallback`, `[Parameter]` | `Microsoft.AspNetCore.Components` 10.0.0 from NuGet |
| Lifecycle, render queue, parameter setting, `ShouldRender` | the real `Microsoft.AspNetCore.Components.Renderer` |
| Frames to the page, events back | `DomRenderer` in `App/Program.cs`, over the repo's `dom.js` layer |

The component is written in C# with the real builder. The renderer subclasses the
real `Renderer`, takes its `RenderBatch`, and writes the frames of the page into
the DOM.

## What the browser shows

- Start: `Real renderer`, `Count: 0`, a button `Add`.
- Each click of the button: `Count: 1`, `2`, `3`. The handler is a real
  `EventCallback`; the real `ComponentBase.HandleEventAsync` renders the
  component again, and the new frames reach the page.

## Sizes and build facts

- `realdll.wasm`: about 6.7 MB. One module, no `_framework`.
- Native compilation trims always; `PublishTrimmed` cannot be turned off. The
  component assembly and the app are rooted whole (`TrimmerRootAssembly`), or
  the real renderer cannot find the component and its properties.
- The linker reports `IL2104` (trim) and `IL3053` (AOT analysis) warnings from
  `Microsoft.AspNetCore.Components`. The page still runs, but a product must go
  through them one by one.
- `Renderer` needs a `Dispatcher`. A queued dispatcher never runs here, because
  nothing pumps its queue, so the spike uses one that runs inline. The page has
  one thread, so this is safe.

## Things the spike found

- `RenderTreeBuilder.AddAttribute` keeps an event handler as a plain delegate
  (`System.Action`), not as `EventCallback`. The real diff builder ties the
  delegate to the component that rendered it; our renderer does the same with
  `EventCallback.Factory.Create(page, action)`.
- `Dom.Remove` on an element that still holds a listener throws
  `forget is not a function` in `dom.js` (`dom_release` → `dom_stopSubsOf` →
  `domStopSub`). The product never hits this, because its renderer drops the
  listeners of a slot before it removes the element. A new renderer must do the
  same, or `dom.js` must guard the call.

## What a product would still need

1. A diff over the frames, not a rebuild, so a field keeps its focus and caret.
2. Events by handler id, which is what the real diff builder makes; the spike
   binds the listener itself.
3. Child components: the frames of a component inside a component come as their
   own component id in the batch.
4. `ElementReference`, `@bind`, `MarkupString`, and the event names from
   `Microsoft.AspNetCore.Components.Web`.
5. The Razor compile step: the app here writes `BuildRenderTree` in C#, so it
   does not test `.razor` with the real package. The repo's Razor pass compiles
   `.razor` with the real packages already.
6. A decision on size: 6.7 MB against 3.2 MB for the model this repo owns.
