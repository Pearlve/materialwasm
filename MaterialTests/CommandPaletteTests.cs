using MaterialWasm;

namespace MaterialTests;

/// <summary>
/// A palette puts a dialog on the body, so removing it must take that node away.
/// </summary>
public sealed class CommandPaletteTests
{
    [Fact]
    public void RemoveTakesTheDialogOffThePage()
    {
        var palette = new CommandPalette()
            .Add("Go to overview", "home", () => { })
            .Add("Open the theme", "palette", () => { });

        var store = (FakeElement)palette.Root.Handle;
        Assert.False(store.Removed);

        palette.Remove();

        Assert.True(store.Removed);

        // A second call is safe, so a page that removes twice does not throw.
        palette.Remove();
    }
}
