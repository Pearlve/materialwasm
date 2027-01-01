using MaterialWasm;

namespace MaterialTests;

/// <summary>
/// The .razor file field. A clear from code must paint the page as a click does,
/// and the clear button must hand focus back to the picker.
/// </summary>
[Collection("session")]
public sealed class FileFieldRazorTests
{
    [Fact]
    public void AClearFromCodeRepaintsTheField()
    {
        var field = MountField(out var input, out var audio, out var name, out var actions, out var audioControls);

        input.Files.Add(new PickedFile("voice.mp3", 2048, "audio/mpeg"));
        input.Value = "C:\\fakepath\\voice.mp3";
        input.Input(input.Value);

        Assert.Equal("voice.mp3", name.Text);
        Assert.False(actions.Attributes.ContainsKey("hidden"));
        Assert.False(audioControls.Attributes.ContainsKey("hidden"));
        Assert.Equal("voice.mp3", audio.Source);

        // No event runs here, so only Clear can ask for the paint.
        field.Clear();

        Assert.Equal("No file selected", name.Text);
        Assert.True(actions.Attributes.ContainsKey("hidden"));
        Assert.True(audioControls.Attributes.ContainsKey("hidden"));
        Assert.Equal(string.Empty, audio.Source);
        Assert.Equal(string.Empty, input.Value);
    }

    [Fact]
    public void TheClearButtonClearsTheFieldAndReturnsFocusToThePicker()
    {
        MountField(out var input, out var audio, out var name, out var actions, out _);
        var clear = DomBackend.Created.Find(item =>
            item.Tag == "button" && item.Attributes.TryGetValue("aria-label", out var label) && label == "Clear file")!;

        input.Files.Add(new PickedFile("voice.mp3", 2048, "audio/mpeg"));
        input.Value = "C:\\fakepath\\voice.mp3";
        input.Input(input.Value);
        clear.Click();

        Assert.Equal(1, input.FocusCount);
        Assert.Equal("No file selected", name.Text);
        Assert.True(actions.Attributes.ContainsKey("hidden"));
        Assert.Equal(string.Empty, audio.Source);
        Assert.Equal(string.Empty, input.Value);
    }

    private static MaterialTests.Razor.FileField MountField(
        out FakeElement input,
        out FakeElement audio,
        out FakeElement name,
        out FakeElement actions,
        out FakeElement audioControls)
    {
        var field = new MaterialTests.Razor.FileField { Label = "Voice note", Accept = "audio/*" };
        DomBackend.Created.Clear();
        new PageRenderer(field).Mount("#app");

        input = DomBackend.Created.Find(item => item.Tag == "input" && item.Attributes.TryGetValue("type", out var type) && type == "file")!;
        audio = DomBackend.Created.Find(item => item.Tag == "audio")!;
        name = DomBackend.Created.Find(item => item.HasClass("md-upload__name"))!;
        actions = DomBackend.Created.Find(item => item.HasClass("md-upload__actions"))!;
        audioControls = DomBackend.Created.Find(item => item.HasClass("md-upload__audio-controls"))!;
        return field;
    }
}
