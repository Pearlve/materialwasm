using System;
using System.Collections.Generic;
using System.Linq;
using MaterialWasm;

namespace MaterialTests;

/// <summary>
/// The C# chart: named series in place of the unnamed values, and a value tip on
/// hover and on keyboard focus for every point, bar and slice.
/// </summary>
public sealed class ChartTests
{
    private static FakeElement Element(DomNode node) => (FakeElement)node.Handle;

    private static int Parts(string text, string part)
    {
        var count = 0;
        var at = 0;

        while (true)
        {
            var found = text.IndexOf(part, at, StringComparison.Ordinal);
            if (found < 0) return count;

            count++;
            at = found + part.Length;
        }
    }

    private static List<FakeElement> Hits(FakeElement plot) =>
        plot.Children.Where(child => child.HasClass("md-chart__hit")).ToList();

    private static FakeElement Tip(FakeElement plot) =>
        plot.Children.First(child => child.HasClass("md-chart__tip"));

    [Fact]
    public void NamedSeriesDrawAllSeriesWithTips()
    {
        var chart = new Chart().Label("Revenue").Height(120)
            .AddSeries("Orders", 12, 18)
            .AddSeries(new ChartSeries("Refunds", new double[] { 4, 9 }, "#6750a4"));
        var plot = Element(chart.Plot);

        Assert.Equal(2, chart.Series.Count);
        Assert.Equal(4, chart.Count);
        Assert.Equal("Revenue. Orders: 12, 18; Refunds: 4, 9", plot.Attributes["aria-label"]);
        Assert.Equal(2, Parts(plot.Html, "md-chart__line md-chart__series"));
        Assert.Contains("md-chart__series--1", plot.Html, StringComparison.Ordinal);
        Assert.Contains("md-chart__series--2", plot.Html, StringComparison.Ordinal);
        Assert.Contains("style=\"stroke:#6750a4\"", plot.Html, StringComparison.Ordinal);

        var hits = Hits(plot);
        Assert.Equal(4, hits.Count);
        Assert.Equal("Orders: 12", hits[0].Attributes["aria-label"]);
        Assert.Equal("Refunds: 9", hits[3].Attributes["aria-label"]);
        Assert.True(hits[0].HasClass("md-chart__hit--point"));

        var tip = Tip(plot);
        Assert.True(tip.Attributes.ContainsKey("hidden"));
        Assert.Equal(4, hits[0].Clicks.Count);

        // The first handler opens the tip on a hover, the second closes it.
        hits[0].Clicks[0]();
        Assert.False(tip.Attributes.ContainsKey("hidden"));
        Assert.Equal("Orders: 12", tip.Text);
        hits[0].Clicks[1]();
        Assert.True(tip.Attributes.ContainsKey("hidden"));

        // The third handler opens the tip on keyboard focus, the fourth closes it.
        hits[3].Clicks[2]();
        Assert.False(tip.Attributes.ContainsKey("hidden"));
        Assert.Equal("Refunds: 9", tip.Text);
        hits[3].Clicks[3]();
        Assert.True(tip.Attributes.ContainsKey("hidden"));
    }

    [Fact]
    public void MultiSeriesBarsAndFirstSeriesDonutDrawTargets()
    {
        var bars = new Chart().Variant(ChartVariant.Bar).AddSeries("A", 2, 4).AddSeries("B", 3, 1);
        var plot = Element(bars.Plot);

        Assert.Equal(4, Parts(plot.Html, "md-chart__bar md-chart__series"));
        var hits = Hits(plot);
        Assert.Equal(4, hits.Count);
        Assert.True(hits[0].HasClass("md-chart__hit--bar"));
        Assert.Contains("width:", hits[0].Attributes["style"], StringComparison.Ordinal);
        hits[0].Clicks[0]();
        Assert.Equal("A: 2", Tip(plot).Text);

        var donut = new Chart().Variant(ChartVariant.Donut)
            .AddSeries("Traffic", 38, 27)
            .AddSeries("Other", 10, 5);
        var donutPlot = Element(donut.Plot);

        Assert.Equal(1, Parts(donutPlot.Html, "md-chart__ring"));
        Assert.Equal(2, Parts(donutPlot.Html, "md-chart__slice"));
        var donutHits = Hits(donutPlot);
        Assert.Equal(2, donutHits.Count);
        Assert.Equal("Traffic: 38", donutHits[0].Attributes["aria-label"]);
    }

    [Fact]
    public void SingleSeriesStillShowsValueTips()
    {
        var chart = new Chart(12, 18);
        var plot = Element(chart.Plot);
        var hits = Hits(plot);

        Assert.Equal(2, hits.Count);
        Assert.Equal("12", hits[0].Attributes["aria-label"]);
        hits[0].Clicks[2]();
        Assert.Equal("12", Tip(plot).Text);
        Assert.False(Tip(plot).Attributes.ContainsKey("hidden"));
    }

    [Fact]
    public void SetSeriesReplacesAndMatches()
    {
        var chart = new Chart(1, 2);
        var plot = Element(chart.Plot);

        chart.SetSeries(new[] { new ChartSeries("A", new double[] { 1, 2 }) });

        Assert.Single(chart.Series);
        Assert.Equal("Chart. A: 1, 2", plot.Attributes["aria-label"]);

        var writes = plot.Writes;
        chart.SetSeries(new[] { new ChartSeries("A", new double[] { 1, 2 }) });
        Assert.Equal(writes, plot.Writes);

        chart.SetSeries(Array.Empty<ChartSeries>());

        Assert.Empty(chart.Series);
        Assert.Equal(2, chart.Count);
        Assert.Equal("Chart. Values: 1, 2", plot.Attributes["aria-label"]);
    }
}
