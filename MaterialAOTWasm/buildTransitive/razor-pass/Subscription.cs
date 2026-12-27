using System;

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
