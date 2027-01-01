using System;
using MaterialTests.Data;
using MaterialWasm;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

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

    [Fact]
    public void AFileFieldInAFormFollowsAFormReset()
    {
        var host = new FormHost();
        var field = MountHost(host);

        AssertAFormResetClearsTheField(field, () => host.Form!.Reset());
    }

    [Fact]
    public void AFileFieldInARulesFormFollowsAFormReset()
    {
        var host = new MatFormHost();
        var field = MountHost(host);

        AssertAFormResetClearsTheField(field, () => host.Form!.Reset());
    }

    private static (FakeElement Input, FakeElement Audio, FakeElement Name, FakeElement Actions, FakeElement AudioControls)
        MountHost(ComponentBase host)
    {
        DomBackend.Created.Clear();
        new PageRenderer(host).Mount("#app");

        var input = DomBackend.Created.Find(item => item.Tag == "input" && item.Attributes.TryGetValue("type", out var type) && type == "file")!;
        var audio = DomBackend.Created.Find(item => item.Tag == "audio")!;
        var name = DomBackend.Created.Find(item => item.HasClass("md-upload__name"))!;
        var actions = DomBackend.Created.Find(item => item.HasClass("md-upload__actions"))!;
        var audioControls = DomBackend.Created.Find(item => item.HasClass("md-upload__audio-controls"))!;
        return (input, audio, name, actions, audioControls);
    }

    private static void AssertAFormResetClearsTheField(
        (FakeElement Input, FakeElement Audio, FakeElement Name, FakeElement Actions, FakeElement AudioControls) field,
        Action reset)
    {
        var (input, audio, name, actions, audioControls) = field;

        input.Files.Add(new PickedFile("voice.mp3", 2048, "audio/mpeg"));
        input.Value = "C:\\fakepath\\voice.mp3";
        input.Input(input.Value);
        audio.Playing = true;
        audio.CurrentTime = 1.5;

        Assert.Equal("voice.mp3", name.Text);
        Assert.False(actions.Attributes.ContainsKey("hidden"));
        Assert.False(audioControls.Attributes.ContainsKey("hidden"));
        Assert.Equal("voice.mp3", audio.Source);

        reset();

        Assert.Equal("No file selected", name.Text);
        Assert.True(actions.Attributes.ContainsKey("hidden"));
        Assert.True(audioControls.Attributes.ContainsKey("hidden"));
        Assert.Equal(string.Empty, audio.Source);
        Assert.Equal(string.Empty, input.Value);
        Assert.False(audio.Playing);
        Assert.Equal(0, audio.CurrentTime);
    }

    private sealed class FormHost : ComponentBase
    {
        public MaterialTests.Razor.Form? Form { get; private set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<MaterialTests.Razor.Form>(0);
            builder.AddComponentReferenceCapture(1, value => Form = (MaterialTests.Razor.Form)value);
            builder.AddAttribute(2, "ChildContent", (RenderFragment)(child =>
            {
                child.OpenComponent<MaterialTests.Razor.FileField>(0);
                child.AddAttribute(1, "Label", "Voice note");
                child.AddAttribute(2, "Accept", "audio/*");
                child.CloseComponent();
            }));
            builder.CloseComponent();
        }
    }

    private sealed class MatFormHost : ComponentBase
    {
        public MaterialTests.Razor.MatForm? Form { get; private set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<MaterialTests.Razor.MatForm>(0);
            builder.AddComponentReferenceCapture(1, value => Form = (MaterialTests.Razor.MatForm)value);
            builder.AddAttribute(2, "ChildContent", (RenderFragment)(child =>
            {
                child.OpenComponent<MaterialTests.Razor.FileField>(0);
                child.AddAttribute(1, "Label", "Voice note");
                child.AddAttribute(2, "Accept", "audio/*");
                child.CloseComponent();
            }));
            builder.CloseComponent();
        }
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
