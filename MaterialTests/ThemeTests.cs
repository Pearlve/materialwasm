using System;
using MaterialWasm;

namespace MaterialTests;

[Collection("session")]
public sealed class ThemeTests
{
    public ThemeTests()
    {
        MaterialTheme.Apply(ThemeMode.Light, Accent.Violet);
        MaterialTheme.ClearSeed();
        MaterialTheme.SetDensity(ThemeDensity.Standard);
        MaterialTheme.SetShape(ThemeShape.Default);
        MaterialTheme.SetDirection(TextDirection.Ltr);
        MaterialLocale.Use("en-US");
        DomBackend.ThemeOptions.Clear();
    }

    [Fact]
    public void ThemeProviderScopesTheSchemeAndAccentToItsBox()
    {
        var fallback = (FakeElement)new ThemeProvider().Root.Handle;
        Assert.Equal("light", fallback.Attributes["data-theme"]);
        Assert.Equal("violet", fallback.Attributes["data-accent"]);

        var provider = new ThemeProvider(ThemeMode.Dark, Accent.Blue);
        var element = (FakeElement)provider.Root.Handle;

        Assert.True(element.HasClass("md-theme"));
        Assert.Equal("dark", element.Attributes["data-theme"]);
        Assert.Equal("blue", element.Attributes["data-accent"]);

        var button = new Button("Inside");
        provider.Add(button.Root);
        Assert.Single(element.Children);
        Assert.Same(button.Root.Handle, element.Children[0]);

        provider.Size(ControlSize.Small);
        Assert.True(element.HasClass("md-size--small"));
    }

    [Fact]
    public void ThemeOptionsReachThePageBackEnd()
    {
        MaterialTheme.SetDensity(ThemeDensity.Compact);
        MaterialTheme.SetShape(ThemeShape.Large);
        MaterialTheme.SetDirection(TextDirection.Rtl);

        Assert.Equal(ThemeDensity.Compact, MaterialTheme.Density);
        Assert.Equal(ThemeShape.Large, MaterialTheme.Shape);
        Assert.Equal(TextDirection.Rtl, MaterialTheme.Direction);
        Assert.Equal("compact", DomBackend.ThemeOptions["density"]);
        Assert.Equal("large", DomBackend.ThemeOptions["shape"]);
        Assert.Equal("rtl", DomBackend.ThemeOptions["direction"]);
    }

    [Theory]
    [InlineData("#ABC", "#aabbcc")]
    [InlineData("6750A4", "#6750a4")]
    [InlineData(" #0061a4 ", "#0061a4")]
    public void ApplySeedNormalizesAndKeepsTheColor(string text, string expected)
    {
        Assert.True(MaterialTheme.ApplySeed(text));
        Assert.Equal(expected, MaterialTheme.SeedColor);
        Assert.True(MaterialTheme.HasSeed);
        Assert.Equal(expected, DomBackend.ThemeOptions["seed"]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("#12")]
    [InlineData("#gggggg")]
    [InlineData("red")]
    [InlineData("#1234567")]
    public void ApplySeedRefusesTextThatIsNotAHexColor(string text)
    {
        Assert.False(MaterialTheme.ApplySeed(text));
        Assert.False(MaterialTheme.HasSeed);
        Assert.False(DomBackend.ThemeOptions.ContainsKey("seed"));
    }

    [Fact]
    public void ClearSeedDropsTheCustomColorAndKeepsTheAccent()
    {
        MaterialTheme.SetAccent(Accent.Blue);
        Assert.True(MaterialTheme.ApplySeed("#123456"));

        MaterialTheme.ClearSeed();

        Assert.False(MaterialTheme.HasSeed);
        Assert.False(DomBackend.ThemeOptions.ContainsKey("seed"));
        Assert.Equal(Accent.Blue, MaterialTheme.CurrentAccent);
        Assert.Contains("--md-accent: #0061a4", MaterialTheme.CssTokens());
    }

    [Fact]
    public void SetAccentClearsACustomSeed()
    {
        Assert.True(MaterialTheme.ApplySeed("#123456"));
        MaterialTheme.SetAccent(Accent.Rose);

        Assert.False(MaterialTheme.HasSeed);
        Assert.False(DomBackend.ThemeOptions.ContainsKey("seed"));
        Assert.Equal(Accent.Rose, MaterialTheme.CurrentAccent);
    }

    [Fact]
    public void CssTokensFollowTheSchemeAccentSeedShapeAndDensity()
    {
        MaterialTheme.SetDensity(ThemeDensity.Comfortable);
        MaterialTheme.SetShape(ThemeShape.Small);
        MaterialTheme.SetDirection(TextDirection.Rtl);
        Assert.True(MaterialTheme.ApplySeed("#006c4c"));
        MaterialTheme.SetMode(ThemeMode.Dark);

        var css = MaterialTheme.CssTokens();

        Assert.Contains("density: comfortable", css);
        Assert.Contains("shape: small", css);
        Assert.Contains("direction: rtl", css);
        Assert.Contains("color-scheme: dark", css);
        Assert.Contains("--md-accent: #006c4c", css);
        Assert.Contains("--md-primary: color-mix(in srgb, var(--md-accent) 55%, #ffffff)", css);
        Assert.Contains("--md-shape-md: 6px", css);
    }

    [Fact]
    public void LocaleFormatsNumbersAndDatesWithoutTheRuntimeCultureData()
    {
        Assert.True(MaterialLocale.Use("en-US"));
        Assert.Equal("1,234.50", MaterialLocale.Number(1234.5));
        Assert.Equal("12/20/2026", MaterialLocale.Date(new DateTime(2026, 12, 20)));
        Assert.Equal(TextDirection.Ltr, MaterialLocale.Direction);

        Assert.True(MaterialLocale.Use("de-DE"));
        Assert.Equal("1.234,50", MaterialLocale.Number(1234.5));
        Assert.Equal("20.12.2026", MaterialLocale.Date(new DateTime(2026, 12, 20)));
        Assert.Equal("de-DE", DomBackend.ThemeOptions["lang"]);

        Assert.True(MaterialLocale.Use("fr-FR"));
        Assert.Equal("1\u202f234,50", MaterialLocale.Number(1234.5));
        Assert.Equal("20/12/2026", MaterialLocale.Date(new DateTime(2026, 12, 20)));

        Assert.True(MaterialLocale.Use("ja-JP"));
        Assert.Equal("2026/12/20", MaterialLocale.Date(new DateTime(2026, 12, 20)));
    }

    [Fact]
    public void ArabicLocaleUsesRightToLeftAndArabicDigits()
    {
        Assert.True(MaterialLocale.Use("ar-EG"));

        Assert.Equal("ar-EG", MaterialLocale.Current);
        Assert.Equal(TextDirection.Rtl, MaterialLocale.Direction);
        Assert.Equal(TextDirection.Rtl, MaterialTheme.Direction);
        Assert.Equal("rtl", DomBackend.ThemeOptions["direction"]);
        Assert.Equal("ar-EG", DomBackend.ThemeOptions["lang"]);
        Assert.Equal("١٬٢٣٤٫٥٠", MaterialLocale.Number(1234.5));
        Assert.Equal("٢٠/١٢/٢٠٢٦", MaterialLocale.Date(new DateTime(2026, 12, 20)));
    }

    [Fact]
    public void LocaleUseTakesALanguageAndRefusesAnUnknownName()
    {
        Assert.True(MaterialLocale.Use("de"));
        Assert.Equal("de-DE", MaterialLocale.Current);

        Assert.False(MaterialLocale.Use("xx-YY"));
        Assert.Equal("de-DE", MaterialLocale.Current);
    }
}
