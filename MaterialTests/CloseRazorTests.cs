using System.Threading.Tasks;
using MaterialWasm;
using Microsoft.AspNetCore.Components;

namespace MaterialTests;

/// <summary>
/// The .razor dialog, sheets, and form. A close or reset from code must paint
/// the page as a click does, so a call outside an event still shows the change.
/// </summary>
[Collection("session")]
public sealed class CloseRazorTests
{
    [Fact]
    public async Task AProgrammaticDialogCloseRepaintsTheDialog()
    {
        var dialog = new MaterialTests.Razor.Dialog { Title = "Test", Open = true };
        dialog.OpenChanged = EventCallback.Factory.Create<bool>(dialog, open => dialog.Open = open);

        var element = Mount(dialog);

        Assert.Equal("true", element.Attributes["data-open"]);

        await dialog.Close();

        Assert.Equal("false", element.Attributes["data-open"]);
    }

    [Fact]
    public async Task AProgrammaticBottomSheetCloseRepaintsTheSheet()
    {
        var sheet = new MaterialTests.Razor.BottomSheet { Title = "Test", Open = true };
        sheet.OpenChanged = EventCallback.Factory.Create<bool>(sheet, open => sheet.Open = open);

        var element = Mount(sheet);

        Assert.True(element.Attributes.ContainsKey("open"));

        await sheet.Close();

        Assert.False(element.Attributes.ContainsKey("open"));
    }

    [Fact]
    public async Task AProgrammaticSideSheetCloseRepaintsTheSheet()
    {
        var sheet = new MaterialTests.Razor.SideSheet { Title = "Test", Open = true };
        sheet.OpenChanged = EventCallback.Factory.Create<bool>(sheet, open => sheet.Open = open);

        var element = Mount(sheet);

        Assert.True(element.Attributes.ContainsKey("open"));

        await sheet.Close();

        Assert.False(element.Attributes.ContainsKey("open"));
    }

    [Fact]
    public void AProgrammaticFormResetRepaintsTheMessages()
    {
        var rules = new MaterialTests.Razor.MaterialControl.RuleSet()
            .Field("Email", () => string.Empty, value => "An email is required.");
        var form = new MaterialTests.Razor.MatForm
        {
            Rules = rules,
            ChildContent = builder =>
            {
                builder.OpenElement(0, "span");
                builder.AddContent(1, rules.Message("Email") ?? "ok");
                builder.CloseElement();
            },
        };

        DomBackend.Created.Clear();
        new PageRenderer(form).Mount("#app");
        var message = DomBackend.Created.Find(item => item.Tag == "span");
        Assert.NotNull(message);

        rules.Validate();
        PageRenderer.PaintIfMounted();
        Assert.Equal("An email is required.", message!.Text);

        // No event runs here, so only Reset can ask for the paint.
        form.Reset();

        Assert.Equal("ok", message.Text);
    }

    private static FakeElement Mount(ComponentBase component)
    {
        DomBackend.Created.Clear();
        new PageRenderer(component).Mount("#app");
        return DomBackend.Created.Find(item => item.Tag == "dialog")!;
    }
}
