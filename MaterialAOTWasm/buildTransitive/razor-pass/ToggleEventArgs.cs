// The Razor compiler runs with the real ASP.NET Core types, and it finds the
// arguments of a handler in its own world. The app's version of the same type,
// with the same name, is what the wasm module uses at run time.
namespace Microsoft.AspNetCore.Components
{
    public class ToggleEventArgs : System.EventArgs
    {
        public bool Open { get; set; }
    }
}
