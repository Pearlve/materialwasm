using System;
using Microsoft.AspNetCore.Components;

namespace MaterialTests;

/// <summary>Registers the typed parameter setter of a hand-written test control.</summary>
internal static class Typed
{
    public static void Setter<T>(Action<T, string, object?> set) where T : ComponentBase
    {
        ComponentSetter<T>.Set = (instance, name, value) => set((T)instance, name, value);
    }
}
