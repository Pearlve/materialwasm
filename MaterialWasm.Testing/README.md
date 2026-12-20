# MaterialWasm.Testing

A small in-memory test harness for MaterialWasm controls. It builds the controls
and supplies a fake DOM in place of the browser back end, so a test project can
make controls, fire events and read the result without a browser or a WebAssembly
module.

This folder is a source project in the repository. It is not a NuGet package.
It links the library sources and `TestDom.cs` together, in the same way the
repository tests run the controls without a page.

## Use it in a test project

1. Add a test project that references `MaterialWasm.Testing/MaterialWasm.Testing.csproj`.
   Do not also reference `MaterialAOTWasm` or `MaterialAOTWasm.Web` in that
   project: the harness compiles the control sources itself, and the second copy
   would declare the same types twice.
2. Add xUnit (or another test framework).
3. Build controls, call `TestDom.Reset()` before each test, and use
   `TestDom.Element(...)` to inspect the fake DOM.

```xml
<ItemGroup>
  <ProjectReference Include="..\..\MaterialWasm.Testing\MaterialWasm.Testing.csproj" />
  <PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.14.1" />
  <PackageReference Include="xunit" Version="2.9.3" />
  <PackageReference Include="xunit.runner.visualstudio" Version="3.1.5" />
</ItemGroup>
```

```csharp
using MaterialWasm;

public sealed class ButtonTests
{
    public ButtonTests() => TestDom.Reset();

    [Fact]
    public void AButtonRunsItsClickHandler()
    {
        var clicks = 0;
        var button = new Button("Save", ButtonVariant.Filled, () => clicks++);

        TestDom.Element(button.Root).Click();

        Assert.Equal(1, clicks);
        Assert.True(TestDom.Element(button.Root).HasClass("md-button--filled"));
    }
}
```

The example project in `Example/` is complete:

```bash
dotnet test MaterialWasm.Testing/Example/Example.csproj
```

## What the harness gives you

- `TestDom.Reset()` clears elements, requests, messages, storage and environment.
- `TestDom.Element(node)` returns the `TestElement` behind a `DomNode`.
- `TestElement` exposes `Tag`, `Children`, `Attributes`, `Styles`, `Classes`,
  `Text`, `Html`, `Value`, `Checked`, `Disabled`, `Parent`, `Writes` and
  `FocusCount`. It has `Find(tag)`, `FindByClass(name)` and `Descendants()`.
- `testElement.Click()`, `Input(value)`, `Change(value)`, `Check(value)` and
  `Toggle(open)` fire the handlers a real browser event would fire.
- `TestDom.Fetches` lists requests made through `Dom.Fetch`, and
  `TestDom.Answer` supplies the status and body for each request.
- `TestDom.Messages` holds lines written through `Dom.Error`.
- `TestDom.Storage(key)` and `TestDom.SetStorage(key, value)` read and write the
  in-memory local storage.
- `TestDom.SetEnv(mode, value)` sets what `Env.Mode` and `Env.Get` return.
- `TestDom.Theme`, `TestDom.Accent` and `TestDom.ThemeOptions` show what
  `MaterialTheme` wrote to the page. `TestDom.LastControlSize` shows the last
  global size.

## Limits

- The harness tests the C# control path. The `.razor` component model and the
  real browser layout, CSS paint and service worker are not part of it.
- `Dom.After` timers do not fire in the harness. A test calls the handler itself
  when it wants to advance time.
- The harness mirrors the DOM calls in `DomNode.cs`. When a new call is added to
  the browser back end, add the same call to `TestDom.cs`.
