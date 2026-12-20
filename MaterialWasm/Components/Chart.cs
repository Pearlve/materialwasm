using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace MaterialWasm;

/// <summary>
/// A small chart of numbers: one picture with a line, bars or a filled band.
/// The page has no SVG element of its own, so the picture is one block of SVG
/// text that this control writes and the page reads as markup. The view box is
/// 100 by 100 and the picture fills its box, so one height fits any width.
/// </summary>
public sealed class Chart
{
    private readonly List<double> _values = new();
    private DomNode? _label;
    private string _name = string.Empty;
    private readonly DomNode _plot;
    private ChartVariant _variant = ChartVariant.Line;
    private string _color = string.Empty;
    private bool _showGrid = true;
    private int _height = 160;
    private bool _liveOn;
    private IDisposable? _live;

    /// <summary>The box that holds the label and the picture.</summary>
    public DomNode Root { get; }

    /// <summary>The box of the picture itself.</summary>
    public DomNode Plot => _plot;

    /// <summary>The number of values the chart holds.</summary>
    public int Count => _values.Count;

    public Chart(params double[] values)
    {
        Root = Dom.Div("md-chart");
        ControlSizeCss.ApplyDefault(Root);
        _plot = Dom.Div("md-chart__plot");
        _plot.Role("img");

        Root.Add(_plot);

        if (values is not null)
        {
            foreach (var value in values) _values.Add(value);
        }

        Draw();
        UpdateAriaLabel();
    }

    public Chart(IEnumerable<double> values) : this()
    {
        SetValues(values);
    }

    /// <summary>Replaces the numbers, and draws the picture again.</summary>
    public Chart SetValues(IEnumerable<double> values)
    {
        var next = new List<double>();
        if (values is not null)
        {
            foreach (var value in values) next.Add(value);
        }

        // The same numbers draw the same picture, so a page that sets them again
        // does no work.
        if (SameValues(next)) return this;

        _values.Clear();
        foreach (var value in next) _values.Add(value);
        Draw();
        UpdateAriaLabel();
        return this;
    }

    /// <summary>True when the numbers hold the same values as the chart now.</summary>
    private bool SameValues(List<double> next)
    {
        if (next.Count != _values.Count) return false;

        for (var i = 0; i < next.Count; i++)
        {
            if (next[i] != _values[i]) return false;
        }

        return true;
    }

    /// <summary>Adds one number at the right end, and draws the picture again.</summary>
    public Chart AddValue(double value)
    {
        _values.Add(value);
        Draw();
        UpdateAriaLabel();
        return this;
    }

    /// <summary>Adds several numbers at the right end, and draws the picture once.</summary>
    public Chart AddValues(params double[] values)
    {
        if (values is null || values.Length == 0) return this;

        foreach (var value in values) _values.Add(value);
        Draw();
        UpdateAriaLabel();
        return this;
    }

    /// <summary>
    /// Adds one number at the right end. A <paramref name="maxCount"/> above zero
    /// drops the oldest numbers first, so the chart keeps a moving window.
    /// </summary>
    public Chart Push(double value, int maxCount = 0)
    {
        if (maxCount > 0)
        {
            while (_values.Count >= maxCount) _values.RemoveAt(0);
        }

        _values.Add(value);
        Draw();
        UpdateAriaLabel();
        return this;
    }

    /// <summary>Drops the oldest number and adds a new one at the right end.</summary>
    public Chart Shift(double value)
    {
        if (_values.Count > 0) _values.RemoveAt(0);
        _values.Add(value);
        Draw();
        UpdateAriaLabel();
        return this;
    }

    /// <summary>
    /// Draws a new value every <paramref name="milliseconds"/> milliseconds, from
    /// <paramref name="next"/>. The page calls <see cref="StopLive"/> to stop it.
    /// </summary>
    public Chart StartLive(Func<double> next, int milliseconds = 1000)
    {
        if (next is null) return this;

        StopLive();
        _liveOn = true;
        var wait = milliseconds < 1 ? 1 : milliseconds;

        void Tick()
        {
            if (!_liveOn) return;
            Push(next());
            if (_liveOn) _live = Dom.After(wait, Tick);
        }

        _live = Dom.After(wait, Tick);
        return this;
    }

    /// <summary>Stops a stream that <see cref="StartLive"/> started.</summary>
    public Chart StopLive()
    {
        _liveOn = false;
        _live?.Dispose();
        _live = null;
        return this;
    }

    /// <summary>Stops a live stream and takes the chart off the page.</summary>
    public Chart Remove()
    {
        StopLive();
        Root.Remove();
        return this;
    }

    /// <summary>The look of the chart: line, bar or area.</summary>
    public Chart Variant(ChartVariant variant)
    {
        if (variant == _variant) return this;

        _variant = variant;
        Root.RemoveClass("md-chart--bar").RemoveClass("md-chart--area")
            .RemoveClass("md-chart--scatter").RemoveClass("md-chart--donut");
        if (_variant != ChartVariant.Line) Root.Class("md-chart--" + VariantName(_variant));
        Draw();
        return this;
    }

    private static string VariantName(ChartVariant variant) => variant switch
    {
        ChartVariant.Bar => "bar",
        ChartVariant.Area => "area",
        ChartVariant.Scatter => "scatter",
        ChartVariant.Donut => "donut",
        _ => "line",
    };

    /// <summary>The height of the picture in pixels.</summary>
    public Chart Height(int pixels)
    {
        var next = pixels > 0 ? pixels : 160;
        if (next == _height) return this;

        _height = next;
        Draw();
        return this;
    }

    /// <summary>A name above the picture, which a reader hears too.</summary>
    public Chart Label(string text)
    {
        // The .razor control writes no span for no name, so this control makes
        // the span when a name comes and takes it away when the name goes.
        var value = text ?? string.Empty;

        if (value.Length == 0)
        {
            _label?.Remove();
            _label = null;
            _name = string.Empty;
            UpdateAriaLabel();
            return this;
        }

        if (_label is null)
        {
            _label = Dom.Span("md-chart__label");
            Root.Prepend(_label);
        }

        _label.SetText(value);
        _name = value;
        UpdateAriaLabel();
        return this;
    }

    /// <summary>A CSS colour for the line, the bars or the band. Empty keeps the theme colour.</summary>
    public Chart Color(string css)
    {
        var next = Safe(css);
        if (next == _color) return this;

        _color = next;
        Draw();
        return this;
    }

    /// <summary>True draws three faint lines across the picture.</summary>
    public Chart ShowGrid(bool show)
    {
        if (show == _showGrid) return this;

        _showGrid = show;
        Draw();
        return this;
    }

    /// <summary>Scales the chart, with small, normal and large.</summary>
    public Chart Size(ControlSize size)
    {
        ControlSizeCss.Apply(Root, size);
        return this;
    }

    public Chart Small() => Size(ControlSize.Small);

    public Chart Large() => Size(ControlSize.Large);

    /// <summary>The accessible name of the picture: the label, and the numbers.</summary>
    private void UpdateAriaLabel()
    {
        var name = _name.Length > 0 ? _name : "Chart";
        var values = ValuesText();
        _plot.Aria("label", values.Length == 0 ? name : name + ". Values: " + values);
    }

    /// <summary>The numbers as compact text, for the accessible name.</summary>
    private string ValuesText()
    {
        if (_values.Count == 0) return string.Empty;

        var text = new StringBuilder();
        for (var i = 0; i < _values.Count; i++)
        {
            if (i > 0) text.Append(", ");
            text.Append(Clean(_values[i]).ToString("0.#", CultureInfo.InvariantCulture));
        }
        return text.ToString();
    }

    /// <summary>Writes the picture from the numbers, the variant and the colour.</summary>
    private void Draw()
    {
        _plot.Style("height", Numbers.Digits(_height) + "px");

        var count = _values.Count;
        var bars = _variant == ChartVariant.Bar;
        var area = _variant == ChartVariant.Area;
        var scatter = _variant == ChartVariant.Scatter;
        var donut = _variant == ChartVariant.Donut;
        var color = _color;

        var text = new StringBuilder();
        if (donut)
        {
            DrawDonut(text, color);
            _plot.SetHtml(text.ToString());
            return;
        }

        text.Append("<svg class=\"md-chart__svg\" viewBox=\"0 0 100 100\" preserveAspectRatio=\"none\" focusable=\"false\">");

        if (_showGrid)
        {
            text.Append("<line class=\"md-chart__grid\" x1=\"0\" y1=\"25\" x2=\"100\" y2=\"25\" />");
            text.Append("<line class=\"md-chart__grid\" x1=\"0\" y1=\"50\" x2=\"100\" y2=\"50\" />");
            text.Append("<line class=\"md-chart__grid\" x1=\"0\" y1=\"75\" x2=\"100\" y2=\"75\" />");
        }

        // The low and the high hold 0, so the picture shows how far each number
        // is from nothing, as a chart of a count does.
        var low = 0d;
        var high = 0d;

        for (var i = 0; i < count; i++)
        {
            var value = Clean(_values[i]);
            if (value < low) low = value;
            if (value > high) high = value;
        }

        if (high == low) high = low + 1;

        var zero = 100d - (0d - low) / (high - low) * 100d;
        if (zero < 0) zero = 0;
        if (zero > 100) zero = 100;

        text.Append("<line class=\"md-chart__baseline\" x1=\"0\" y1=\"");
        text.Append(Num(zero));
        text.Append("\" x2=\"100\" y2=\"");
        text.Append(Num(zero));
        text.Append("\" />");

        if (count > 0)
        {
            var stroke = color.Length > 0 ? " style=\"stroke:" + color + "\"" : string.Empty;
            var fill = color.Length > 0 ? " style=\"fill:" + color + "\"" : string.Empty;

            if (bars)
            {
                var band = 100d / count;
                var width = band * 0.6;
                var inset = band * 0.2;

                for (var i = 0; i < count; i++)
                {
                    var top = Top(Clean(_values[i]), low, high);
                    var y = top < zero ? top : zero;
                    var h = top < zero ? zero - top : top - zero;

                    text.Append("<rect class=\"md-chart__bar\" x=\"");
                    text.Append(Num(i * band + inset));
                    text.Append("\" y=\"");
                    text.Append(Num(y));
                    text.Append("\" width=\"");
                    text.Append(Num(width));
                    text.Append("\" height=\"");
                    text.Append(Num(h));
                    text.Append("\" />");
                }
            }
            else if (scatter)
            {
                for (var i = 0; i < count; i++)
                {
                    var x = count == 1 ? 50d : (double)i / (count - 1) * 100d;
                    var y = Top(Clean(_values[i]), low, high);

                    text.Append("<circle class=\"md-chart__point\" cx=\"");
                    text.Append(Num(x));
                    text.Append("\" cy=\"");
                    text.Append(Num(y));
                    text.Append("\" r=\"2.4\"");
                    if (color.Length > 0) text.Append(" style=\"fill:" + color + "\"");
                    text.AppendLine(" />");
                }
            }
            else if (count == 1)
            {
                // One number is a short mark, because a line of one point shows
                // nothing, and a dot would stretch with the picture.
                var mark = Num(Top(Clean(_values[0]), low, high));
                text.Append("<line class=\"md-chart__dot\" x1=\"48\" y1=\"");
                text.Append(mark);
                text.Append("\" x2=\"52\" y2=\"");
                text.Append(mark);
                text.Append("\" />");
            }
            else
            {
                var points = new StringBuilder();

                for (var i = 0; i < count; i++)
                {
                    var x = (double)i / (count - 1) * 100d;
                    var y = Top(Clean(_values[i]), low, high);
                    if (i > 0) points.Append(' ');
                    points.Append(Num(x));
                    points.Append(',');
                    points.Append(Num(y));
                }

                if (area)
                {
                    text.Append("<polygon class=\"md-chart__area\"");
                    text.Append(fill);
                    text.Append(" points=\"0,");
                    text.Append(Num(zero));
                    text.Append(' ');
                    text.Append(points);
                    text.Append(" 100,");
                    text.Append(Num(zero));
                    text.Append("\" />");
                }

                text.Append("<polyline class=\"md-chart__line\"");
                text.Append(stroke);
                text.Append(" points=\"");
                text.Append(points);
                text.Append("\" />");
            }
        }

        text.Append("</svg>");
        _plot.SetHtml(text.ToString());
    }

    /// <summary>Draws the values as a ring of slices, with a faint track behind them.</summary>
    private void DrawDonut(StringBuilder text, string color)
    {
        const double circumference = 213.6283;
        var total = 0d;
        var positive = 0;

        for (var i = 0; i < _values.Count; i++)
        {
            var value = Clean(_values[i]);
            if (value <= 0) continue;
            total += value;
            positive++;
        }

        text.Append("<svg class=\"md-chart__svg\" viewBox=\"0 0 100 100\" preserveAspectRatio=\"xMidYMid meet\" focusable=\"false\">");
        text.AppendLine("<circle class=\"md-chart__ring\" cx=\"50\" cy=\"50\" r=\"34\" />");

        if (total > 0)
        {
            var offset = 0d;
            var slice = 0;

            for (var i = 0; i < _values.Count; i++)
            {
                var value = Clean(_values[i]);
                if (value <= 0) continue;

                var length = value / total * circumference;
                var angle = (270d + offset / circumference * 360d) % 360d;
                var opacity = positive <= 1 ? 0.95 : 0.95 - 0.5 * slice / (positive - 1);

                text.Append("<circle class=\"md-chart__slice\" cx=\"50\" cy=\"50\" r=\"34\" stroke-dasharray=\"");
                text.Append(Num(length));
                text.Append(' ');
                text.Append(Num(circumference));
                text.Append("\" transform=\"rotate(");
                text.Append(Num(angle));
                text.Append(" 50 50)\"");
                if (color.Length > 0) text.Append(" style=\"stroke:" + color + "\"");
                text.Append(" opacity=\"");
                text.Append(Num(opacity));
                text.AppendLine("\" />");

                offset += length;
                slice++;
            }
        }

        text.Append("</svg>");
    }

    /// <summary>The place of a number across the height, from the top.</summary>
    private static double Top(double value, double low, double high) =>
        100d - (value - low) / (high - low) * 100d;

    /// <summary>A number the browser can read: no NaN, and no infinity.</summary>
    private static double Clean(double value) =>
        double.IsNaN(value) || double.IsInfinity(value) ? 0d : value;

    /// <summary>
    /// The text of a number between 0 and 100, with two decimals at most. The
    /// whole part counts from nothing, so the digits come from <see cref="Numbers"/>.
    /// </summary>
    private static string Num(double value)
    {
        var scaled = (long)(Clean(value) * 100d + 0.5d);
        if (scaled < 0) scaled = 0;

        var whole = scaled / 100;
        var part = scaled % 100;
        if (part == 0) return Numbers.Digits(whole);

        var tail = Numbers.Digits(part);
        return Numbers.Digits(whole) + "." + (part < 10 ? "0" + tail : tail);
    }

    /// <summary>
    /// A colour the page gave, or nothing. A colour goes into the picture text,
    /// so a letter that could close the attribute keeps it out.
    /// </summary>
    private static string Safe(string? color)
    {
        if (string.IsNullOrEmpty(color)) return string.Empty;

        foreach (var c in color)
        {
            var ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') ||
                     c == '#' || c == '(' || c == ')' || c == ',' || c == '.' || c == '%' || c == ' ';
            if (!ok) return string.Empty;
        }

        return color;
    }
}
