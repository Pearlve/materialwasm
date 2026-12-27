using System.Collections.Generic;
using MaterialWasm;
using Microsoft.AspNetCore.Components;

namespace MaterialTests;

/// <summary>
/// The .razor carousel. A slide change from code must paint the page as a click
/// does, so a call outside an event still shows the new slide.
/// </summary>
[Collection("session")]
public sealed class CarouselRazorTests
{
    [Fact]
    public void AProgrammaticSlideChangeRepaintsTheCarousel()
    {
        var changes = new List<int>();
        var carousel = new MaterialTests.Razor.Carousel
        {
            Slides = new RenderFragment[]
            {
                builder => builder.AddContent(0, "One"),
                builder => builder.AddContent(0, "Two"),
                builder => builder.AddContent(0, "Three"),
            },
            ActiveIndex = 0,
        };
        carousel.OnChange = EventCallback.Factory.Create<int>(carousel, index => changes.Add(index));

        DomBackend.Created.Clear();
        new PageRenderer(carousel).Mount("#app");

        Assert.Equal("One", ActiveSlide());

        // No event runs here, so only the carousel methods can ask for the paint.
        carousel.Next();
        Assert.Equal("Two", ActiveSlide());

        carousel.Previous();
        Assert.Equal("One", ActiveSlide());

        carousel.Select(2);
        Assert.Equal("Three", ActiveSlide());

        carousel.Next();
        Assert.Equal("One", ActiveSlide());
        Assert.Equal(new[] { 1, 0, 2, 0 }, changes);
    }

    private static string ActiveSlide()
    {
        var slides = DomBackend.Created.FindAll(item =>
            item.Tag == "div" && item.HasClass("md-carousel__slide--active"));
        return Assert.Single(slides).Text;
    }
}
