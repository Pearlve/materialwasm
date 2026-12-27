// The timer calls a page may make. The pass compiles a page against these, and
// the app compiles the same calls against the real Dom in MaterialAOTWasm.Base.
// Nothing here ships to the browser.

using System;
using Microsoft.AspNetCore.Components;

namespace MaterialWasm;

/// <summary>A stub of a subscription, so a page that names the type compiles in the pass.</summary>
public sealed class Subscription : IDisposable
{
    public Subscription(Action stop)
    {
    }

    public void Dispose()
    {
    }
}
