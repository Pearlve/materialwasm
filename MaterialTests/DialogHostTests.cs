using System;
using System.Threading.Tasks;
using MaterialWasm;

namespace MaterialTests;

/// <summary>The C# dialog service: one dialog at a time, awaited action results.</summary>
[Collection("session")]
public sealed class DialogHostTests
{
    public DialogHostTests()
    {
        DialogHost.Hide();
        DialogHost.Size = null;
        DialogHost.FixedHeader = false;
        DialogHost.FixedFooter = false;
        DialogHost.CloseOnEscape = true;
        DialogHost.CloseOnOutsideClick = true;
        DomBackend.Created.Clear();
    }

    private static FakeElement Element(DomNode node) => (FakeElement)node.Handle;

    private static bool Contains(FakeElement root, FakeElement target)
    {
        if (ReferenceEquals(root, target)) return true;
        foreach (var child in root.Children)
        {
            if (Contains(child, target)) return true;
        }

        return false;
    }

    private static FakeElement? Dialog()
    {
        for (var i = DomBackend.Created.Count - 1; i >= 0; i--)
        {
            var item = DomBackend.Created[i];
            if (item.Tag == "dialog" && !item.Removed) return item;
        }

        return null;
    }

    private static FakeElement? Button(FakeElement element, string label)
    {
        if (element.Tag == "button")
        {
            foreach (var child in element.Children)
            {
                if (child.Text == label) return element;
            }
        }

        foreach (var child in element.Children)
        {
            var found = Button(child, label);
            if (found is not null) return found;
        }

        return null;
    }

    [Fact]
    public async Task ShowReturnsThePickedActionAndRemovesTheDialog()
    {
        var ran = false;
        var result = DialogHost.Show("Publish?", "Ready to publish.", new[]
        {
            new DialogHost.Action("Cancel"),
            new DialogHost.Action("Publish", () => ran = true, primary: true),
        });

        var dialog = Dialog();
        Assert.NotNull(dialog);
        Assert.Equal("Publish?", dialog!.Attributes["aria-label"]);

        var publish = Button(dialog, "Publish");
        Assert.NotNull(publish);
        publish!.Click();

        Assert.True(ran);
        Assert.True(result.IsCompletedSuccessfully);
        Assert.Equal("Publish", await result);
        Assert.True(dialog.Removed);
    }

    [Fact]
    public async Task ShowWaitsForAnAsyncActionHandlerBeforeItCloses()
    {
        var gate = new TaskCompletionSource<bool>();
        var started = false;
        var finished = false;
        var result = DialogHost.Show("Async", "Wait for the handler.", new[]
        {
            new DialogHost.Action("Run", async () =>
            {
                started = true;
                await gate.Task;
                finished = true;
            }, primary: true),
        });

        var dialog = Dialog();
        Assert.NotNull(dialog);
        Button(dialog!, "Run")!.Click();

        Assert.True(started);
        Assert.False(finished);
        Assert.False(result.IsCompleted);
        Assert.False(dialog!.Removed);

        gate.SetResult(true);
        Assert.True(result.IsCompletedSuccessfully);
        Assert.Equal("Run", await result);
        Assert.True(finished);
        Assert.True(dialog.Removed);
    }

    [Fact]
    public async Task ANewShowReplacesTheOpenDialogAndHideReturnsNull()
    {
        var first = DialogHost.Show("First", "One.", "Close");
        var oldDialog = Dialog();
        var second = DialogHost.Show("Second", "Two.", "Close");

        Assert.True(first.IsCompletedSuccessfully);
        Assert.Null(await first);
        Assert.True(oldDialog!.Removed);

        var newDialog = Dialog();
        Assert.NotNull(newDialog);
        Assert.NotSame(oldDialog, newDialog);

        DialogHost.Hide();
        Assert.True(second.IsCompletedSuccessfully);
        Assert.Null(await second);
        Assert.True(newDialog!.Removed);
    }

    [Fact]
    public async Task AnActionHandlerErrorFailsTheShowTask()
    {
        var result = DialogHost.Show("Fail", "This handler throws.", new[]
        {
            new DialogHost.Action("Fail", () => { throw new InvalidOperationException("bad"); }),
        });

        var dialog = Dialog();
        Assert.NotNull(dialog);
        Button(dialog!, "Fail")!.Click();

        Assert.True(result.IsFaulted);
        await Assert.ThrowsAsync<InvalidOperationException>(() => result);
        Assert.True(dialog!.Removed);
    }

    [Fact]
    public async Task HostSettingsSetDefaultsAndCallOptionsOverrideThem()
    {
        DialogHost.FixedHeader = true;
        DialogHost.FixedFooter = true;
        DialogHost.Size = ControlSize.Large;
        DialogHost.CloseOnEscape = false;
        DialogHost.CloseOnOutsideClick = false;

        var first = DialogHost.Show("Defaults", "Body.", "Close");
        var firstDialog = Dialog();
        Assert.NotNull(firstDialog);
        Assert.True(firstDialog!.HasClass("md-dialog--fixed-header"));
        Assert.True(firstDialog.HasClass("md-dialog--fixed-footer"));
        Assert.True(firstDialog.HasClass("md-size--large"));
        Assert.Equal("false", firstDialog.Attributes["data-close-on-escape"]);
        Assert.Equal("false", firstDialog.Attributes["data-close-on-outside-click"]);
        DialogHost.Hide();
        Assert.Null(await first);

        var second = DialogHost.Show("Override", "Body.", "Close",
            fixedHeader: false, fixedFooter: false, size: ControlSize.Small, closeOnEscape: true, closeOnOutsideClick: true);
        var secondDialog = Dialog();
        Assert.NotNull(secondDialog);
        Assert.NotSame(firstDialog, secondDialog);
        Assert.False(secondDialog!.HasClass("md-dialog--fixed-header"));
        Assert.False(secondDialog.HasClass("md-dialog--fixed-footer"));
        Assert.True(secondDialog.HasClass("md-size--small"));
        Assert.Equal("true", secondDialog.Attributes["data-close-on-escape"]);
        Assert.Equal("true", secondDialog.Attributes["data-close-on-outside-click"]);
        DialogHost.Hide();
        Assert.Null(await second);
    }

    [Fact]
    public async Task ShowCanTakeCustomContent()
    {
        var content = Dom.Paragraph("md-text", "Custom content.");
        var result = DialogHost.Show("Custom", content, "Done");

        var dialog = Dialog();
        Assert.NotNull(dialog);
        Assert.True(Contains(dialog!, Element(content)));
        Button(dialog, "Done")!.Click();
        Assert.Equal("Done", await result);
    }
}
