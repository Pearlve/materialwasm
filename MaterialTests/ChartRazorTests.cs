using System.Collections.Generic;
using System.Linq;
using MaterialWasm;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace MaterialTests;

/// <summary>
/// The .razor chart: named series, and value tips that open on a hover or on a
/// keyboard focus and close again.
/// </summary>
[Collection("session")]
public sealed class ChartRazorTests
{
    [Fact]
    public void SeriesDrawTargetsAndShowTipsOnHoverAndFocus()
    {
        var page = new Host
        {
            Label = "Revenue",
            Height = 120,
            Series = new[]
            {
                new ChartSeries("Orders", new double[] { 12, 18 }),
                new ChartSeries("Refunds", new double[] { 4, 9 }, "#6750a4"),
            },
        };

        DomBackend.Created.Clear();
        new PageRenderer(page).Mount("#app");

        var plot = DomBackend.Created.Find(item => item.HasClass("md-chart__plot"));
        Assert.NotNull(plot);
        Assert.Equal("Revenue. Orders: 12, 18; Refunds: 4, 9", plot!.Attributes["aria-label"]);

        var all = new List<FakeElement>();
        Collect(plot, all);
        Assert.Equal(2, all.Count(item => item.HasClass("md-chart__line")));
        Assert.Contains(all, item => item.HasClass("md-chart__series--2"));

        var hits = all.Where(item => item.HasClass("md-chart__hit")).ToList();
        Assert.Equal(4, hits.Count);
        Assert.Equal("Orders: 12", hits[0].Attributes["aria-label"]);
        Assert.Equal("Refunds: 9", hits[3].Attributes["aria-label"]);

        var tip = all.First(item => item.HasClass("md-chart__tip"));
        Assert.True(tip.Attributes.ContainsKey("hidden"));
        Assert.Equal(4, hits[0].Clicks.Count);

        hits[0].Clicks[0]();
        Assert.False(tip.Attributes.ContainsKey("hidden"));
        Assert.Equal("Orders: 12", tip.Text);
        hits[0].Clicks[1]();
        Assert.True(tip.Attributes.ContainsKey("hidden"));

        hits[3].Clicks[2]();
        Assert.False(tip.Attributes.ContainsKey("hidden"));
        Assert.Equal("Refunds: 9", tip.Text);
        hits[3].Clicks[3]();
        Assert.True(tip.Attributes.ContainsKey("hidden"));
    }

    [Fact]
    public void SingleSeriesAndBarsShowValueTargets()
    {
        var page = new Host
        {
            Variant = ChartVariant.Bar,
            Values = new double[] { 2, 4, 1 },
        };

        DomBackend.Created.Clear();
        new PageRenderer(page).Mount("#app");

        var plot = DomBackend.Created.Find(item => item.HasClass("md-chart__plot"))!;
        var all = new List<FakeElement>();
        Collect(plot, all);

        var hits = all.Where(item => item.HasClass("md-chart__hit--bar")).ToList();
        Assert.Equal(3, hits.Count);
        Assert.Equal("2", hits[0].Attributes["aria-label"]);

        hits[1].Clicks[2]();
        var tip = all.First(item => item.HasClass("md-chart__tip"));
        Assert.False(tip.Attributes.ContainsKey("hidden"));
        Assert.Equal("4", tip.Text);
    }

    private static void Collect(FakeElement root, List<FakeElement> into)
    {
        foreach (var child in root.Children)
        {
            into.Add(child);
            Collect(child, into);
        }
    }

    /// <summary>A page that shows one chart, so the chart takes its parameters as a child.</summary>
    private sealed class Host : ComponentBase
    {
        public string Label { get; set; } = "Revenue";

        public int Height { get; set; } = 120;

        public ChartVariant Variant { get; set; } = ChartVariant.Line;

        public IReadOnlyList<double>? Values { get; set; }

        public IReadOnlyList<ChartSeries>? Series { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<MaterialTests.Razor.Chart>(0);
            builder.AddComponentParameter(1, "Label", Label);
            builder.AddComponentParameter(2, "Height", Height);
            builder.AddComponentParameter(3, "Variant", Variant);
            if (Values is not null) builder.AddComponentParameter(4, "Values", Values);
            if (Series is not null) builder.AddComponentParameter(5, "Series", Series);
            builder.CloseComponent();
        }
    }
}
