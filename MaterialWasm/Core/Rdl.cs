using System;
using System.Collections.Generic;
using System.Text;

namespace MaterialWasm;

/// <summary>
/// Draws an RDLC report definition as HTML, in the page and with no server.
/// It reads the common parts of the RDL 2005, 2008 and 2016 schemas: the page
/// and its margins, text boxes, lines, rectangles, images and tablix tables,
/// with fields, parameters, aggregates and simple expressions. The page gives
/// the data as rows of text and the values of the report parameters.
/// </summary>
public static class Rdl
{
    /// <summary>
    /// Draws the report definition to HTML.
    /// </summary>
    /// <param name="definition">The text of an .rdlc file.</param>
    /// <param name="parameters">Values for the report parameters, by name. A null value uses the default of the report.</param>
    /// <param name="columns">The field names of the rows. Null uses the fields of the report in their order.</param>
    /// <param name="rows">The data rows, each with one text for each field.</param>
    public static string Render(
        string? definition,
        IReadOnlyDictionary<string, string>? parameters = null,
        IReadOnlyList<string>? columns = null,
        IReadOnlyList<string[]>? rows = null)
    {
        if (string.IsNullOrWhiteSpace(definition)) return string.Empty;
        var root = RdlXml.Parse(definition!);
        if (root is null) return string.Empty;
        try
        {
            return new RdlBuilder(root, parameters, columns, rows).Build();
        }
        catch
        {
            return string.Empty;
        }
    }
}

internal sealed class RdlBuilder
{
    private readonly RdlNode _root;
    private readonly RdlData _data = new();
    private double _pageWidth = 816;
    private double _pageHeight = 1056;
    private double _marginLeft = 96;
    private double _marginTop = 96;
    private double _marginRight = 96;
    private double _marginBottom = 96;
    private double _bodyWidth = 624;
    private double _contentWidth = 624;
    private double _contentHeight = 864;
    private double _contentTop = 96;
    private RdlNode? _header;
    private RdlNode? _footer;
    private double _headerHeight;
    private double _footerHeight;
    private bool _headerFirst;
    private bool _headerLast;
    private bool _footerFirst;
    private bool _footerLast;

    public RdlBuilder(
        RdlNode root,
        IReadOnlyDictionary<string, string>? parameters,
        IReadOnlyList<string>? columns,
        IReadOnlyList<string[]>? rows)
    {
        _root = root;
        ReadSetup(parameters, columns, rows);
    }

    public string Build()
    {
        var body = Find(_root, "Body");
        var itemsNode = body?.Child("ReportItems");
        var bands = new List<Band>();
        var repeatHeaders = new Dictionary<RdlNode, List<Band>>();

        if (itemsNode is not null)
        {
            var items = new List<RdlNode>(itemsNode.Children);
            SortItems(items);
            var previousBottom = 0d;

            foreach (var item in items)
            {
                var top = RdlUnits.Node(item, "Top", 0);
                var left = RdlUnits.Node(item, "Left", 0);
                var width = RdlUnits.Node(item, "Width", 0);
                var height = RdlUnits.Node(item, "Height", 0);
                var gap = top > previousBottom ? top - previousBottom : 0;
                var context = new RdlContext(_data);

                if (item.Is("Tablix"))
                {
                    var tableBands = BuildTablixBands(item, left, top, gap, repeatHeaders);
                    bands.AddRange(tableBands);
                    var total = 0d;
                    for (var i = 0; i < tableBands.Count; i++) total += tableBands[i].Height;
                    var tableBottom = top + total;
                    if (tableBottom > previousBottom) previousBottom = tableBottom;
                    continue;
                }

                if (width <= 0) width = Math.Max(16, _bodyWidth - left);
                if (height <= 0) height = Math.Max(20, MeasureItemHeight(item, width, context));
                if ((item.Is("Textbox") || item.Is("TextBox")) && item.Flag("CanGrow"))
                {
                    var need = TextNeedHeight(item, width, context);
                    if (need > height) height = need;
                }

                bands.Add(new Band
                {
                    Item = item,
                    Left = left,
                    Gap = gap,
                    Height = height,
                    Width = width,
                    Context = context,
                });

                var bottom = top + height;
                if (bottom > previousBottom) previousBottom = bottom;
            }
        }

        if (bands.Count == 0) return string.Empty;
        return Layout(bands, repeatHeaders);
    }

    private void ReadSetup(
        IReadOnlyDictionary<string, string>? parameters,
        IReadOnlyList<string>? columns,
        IReadOnlyList<string[]>? rows)
    {
        var section = Find(_root, "ReportSection");
        var page = section?.Child("Page") ?? _root.Child("Page");
        _pageWidth = Length("PageWidth", 816, page, section, _root);
        _pageHeight = Length("PageHeight", 1056, page, section, _root);
        _marginLeft = Length("LeftMargin", 96, page, section, _root);
        _marginRight = Length("RightMargin", 96, page, section, _root);
        _marginTop = Length("TopMargin", 96, page, section, _root);
        _marginBottom = Length("BottomMargin", 96, page, section, _root);
        if (_pageWidth < 96) _pageWidth = 816;
        if (_pageHeight < 96) _pageHeight = 1056;
        if (_marginLeft < 0) _marginLeft = 0;
        if (_marginTop < 0) _marginTop = 0;
        if (_marginRight < 0) _marginRight = 0;
        if (_marginBottom < 0) _marginBottom = 0;

        _header = _root.Child("PageHeader") ?? page?.Child("PageHeader");
        _footer = _root.Child("PageFooter") ?? page?.Child("PageFooter");
        _headerHeight = SectionHeight(_header);
        _footerHeight = SectionHeight(_footer);
        _headerFirst = _header is not null && _header.Flag("PrintOnFirstPage");
        _headerLast = _header is not null && _header.Flag("PrintOnLastPage");
        _footerFirst = _footer is not null && _footer.Flag("PrintOnFirstPage");
        _footerLast = _footer is not null && _footer.Flag("PrintOnLastPage");

        var usableWidth = _pageWidth - _marginLeft - _marginRight;
        if (usableWidth < 16) usableWidth = _pageWidth;
        _contentWidth = usableWidth;
        var usableHeight = _pageHeight - _marginTop - _marginBottom;
        if (usableHeight < 16) usableHeight = _pageHeight;
        // The header and footer sit at the top and the bottom of the usable
        // page area, and the body takes the space between them.
        _contentHeight = usableHeight - _headerHeight - _footerHeight;
        if (_contentHeight < 16) _contentHeight = usableHeight;
        _contentTop = _marginTop + _headerHeight;

        var body = Find(_root, "Body");
        _bodyWidth = RdlUnits.Node(body, "Width", 0);
        if (_bodyWidth <= 0 || _bodyWidth > usableWidth) _bodyWidth = usableWidth;

        _data.ReportName = _root.Attr("Name") ?? string.Empty;
        ReadParameters(parameters);
        ReadDataSet(columns, rows);
    }

    private static RdlNode? Find(RdlNode? node, string name)
    {
        if (node is null) return null;
        if (node.Is(name)) return node;
        for (var i = 0; i < node.Children.Count; i++)
        {
            var found = Find(node.Children[i], name);
            if (found is not null) return found;
        }
        return null;
    }

    private static double SectionHeight(RdlNode? node)
    {
        if (node is null) return 0;
        var height = RdlUnits.Node(node, "Height", 0);
        return height > 0 ? height : 0;
    }

    private double Length(string name, double fallback, params RdlNode?[] nodes)
    {
        for (var i = 0; i < nodes.Length; i++)
        {
            var node = nodes[i];
            if (node is null) continue;
            var text = node.Value(name);
            if (text.Length > 0) return RdlUnits.Pixels(text, fallback);
        }
        return fallback;
    }

    private void ReadParameters(IReadOnlyDictionary<string, string>? overrides)
    {
        var reportParameters = Find(_root, "ReportParameters");
        if (reportParameters is not null)
        {
            foreach (var item in reportParameters.All("ReportParameter"))
            {
                var name = item.Attr("Name");
                if (string.IsNullOrEmpty(name)) continue;
                var type = item.Value("DataType");
                if (type.Length > 0) _data.ParameterTypes[name!] = type;
                var value = item.Path("DefaultValue", "Values", "Value");
                if (value is not null) _data.Parameters[name!] = value.TextValue();
            }
        }

        if (overrides is null) return;
        foreach (var pair in overrides)
        {
            if (!string.IsNullOrEmpty(pair.Key)) _data.Parameters[pair.Key] = pair.Value ?? string.Empty;
        }
    }

    private void ReadDataSet(IReadOnlyList<string>? columns, IReadOnlyList<string[]>? rows)
    {
        var dataSet = Find(_root, "DataSet");
        var fieldNodes = dataSet?.Child("Fields")?.All("Field") ?? new List<RdlNode>();
        var names = new List<string>();
        var dataFields = new List<string>();
        foreach (var field in fieldNodes)
        {
            var name = field.Attr("Name") ?? string.Empty;
            var dataField = field.Value("DataField");
            if (dataField.Length == 0) dataField = name;
            names.Add(name);
            dataFields.Add(dataField);
        }

        var columnNames = new List<string>();
        if (columns is not null && columns.Count > 0)
        {
            foreach (var column in columns) columnNames.Add(column ?? string.Empty);
        }
        else
        {
            foreach (var dataField in dataFields) columnNames.Add(dataField);
        }
        _data.Columns = columnNames;

        for (var i = 0; i < names.Count; i++)
        {
            var index = ColumnIndex(columnNames, names[i]);
            if (index < 0) index = ColumnIndex(columnNames, dataFields[i]);
            if (index < 0 && i < columnNames.Count && (columns is null || columns.Count == names.Count)) index = i;
            if (names[i].Length > 0) _data.FieldLookup[names[i]] = index;
            if (dataFields[i].Length > 0 && !_data.FieldLookup.ContainsKey(dataFields[i])) _data.FieldLookup[dataFields[i]] = index;
        }

        if (rows is null) return;
        foreach (var row in rows) _data.Rows.Add(new RdlRow(row ?? Array.Empty<string>()));
    }

    private static int ColumnIndex(List<string> columns, string name)
    {
        if (string.IsNullOrEmpty(name)) return -1;
        for (var i = 0; i < columns.Count; i++)
        {
            if (columns[i].Equals(name, StringComparison.OrdinalIgnoreCase)) return i;
        }
        return -1;
    }

    private static void SortItems(List<RdlNode> items)
    {
        for (var i = 1; i < items.Count; i++)
        {
            var current = items[i];
            var currentTop = RdlUnits.Node(current, "Top", 0);
            var currentLeft = RdlUnits.Node(current, "Left", 0);
            var j = i - 1;
            while (j >= 0)
            {
                var otherTop = RdlUnits.Node(items[j], "Top", 0);
                var otherLeft = RdlUnits.Node(items[j], "Left", 0);
                if (otherTop < currentTop || (otherTop == currentTop && otherLeft <= currentLeft)) break;
                items[j + 1] = items[j];
                j--;
            }
            items[j + 1] = current;
        }
    }

    private sealed class Band
    {
        public RdlNode? Item;
        public RdlNode? Table;
        public double Left;
        public double Gap;
        public double Height;
        public double Width;
        public bool TableRow;
        public bool RepeatHeader;
        public double[]? ColumnLefts;
        public double[]? ColumnWidths;
        public List<RdlNode>?[]? Cells;
        public RdlContext? Context;
    }

    private sealed class Placed
    {
        public Placed(Band band, double top)
        {
            Band = band;
            Top = top;
        }

        public Band Band { get; }

        public double Top { get; }
    }

    private sealed class ExpandedRow
    {
        public ExpandedRow(RdlNode row, RdlContext context, bool repeat)
        {
            Row = row;
            Context = context;
            Repeat = repeat;
        }

        public RdlNode Row { get; }

        public RdlContext Context { get; }

        public bool Repeat { get; }
    }

    private sealed class Bucket
    {
        public List<RdlRow> Rows = new();
    }

    private List<Band> BuildTablixBands(
        RdlNode tablix,
        double left,
        double top,
        double gap,
        Dictionary<RdlNode, List<Band>> repeatHeaders)
    {
        var result = new List<Band>();
        var body = tablix.Child("TablixBody");
        var columnsNode = body?.Child("TablixColumns");
        var widths = new List<double>();
        if (columnsNode is not null)
        {
            foreach (var column in columnsNode.All("TablixColumn"))
            {
                var width = RdlUnits.Node(column, "Width", 0);
                widths.Add(width > 0 ? width : 96);
            }
        }
        if (widths.Count == 0) widths.Add(Math.Max(96, _bodyWidth - left));

        var rowNodes = body?.Child("TablixRows")?.All("TablixRow") ?? new List<RdlNode>();
        if (rowNodes.Count == 0) return result;

        var columnLefts = new double[widths.Count];
        var x = 0d;
        for (var i = 0; i < widths.Count; i++)
        {
            columnLefts[i] = x;
            x += widths[i];
        }
        var tableWidth = x;
        var columnWidths = widths.ToArray();
        var expanded = ExpandTablix(tablix, rowNodes);

        var headers = new List<Band>();
        var first = true;
        foreach (var row in expanded)
        {
            var rowNode = row.Row;
            var cells = RowCells(rowNode, columnWidths.Length);
            var rowHeight = RdlUnits.Node(rowNode, "Height", 24);
            if (rowHeight <= 0) rowHeight = 24;
            var need = MeasureRowHeight(cells, columnWidths, row.Context);
            if (need > rowHeight) rowHeight = need;

            var band = new Band
            {
                TableRow = true,
                Table = tablix,
                Left = left,
                Gap = first ? gap : 0,
                Height = rowHeight,
                Width = tableWidth,
                ColumnLefts = columnLefts,
                ColumnWidths = columnWidths,
                Cells = cells,
                Context = row.Context,
                RepeatHeader = row.Repeat,
            };

            if (row.Repeat) headers.Add(band);
            result.Add(band);
            first = false;
        }

        if (headers.Count > 0) repeatHeaders[tablix] = headers;
        return result;
    }

    private List<ExpandedRow> ExpandTablix(RdlNode tablix, List<RdlNode> rowNodes)
    {
        var output = new List<ExpandedRow>();
        var hierarchy = tablix.Child("TablixRowHierarchy");
        var members = hierarchy?.Child("TablixMembers")?.All("TablixMember") ?? new List<RdlNode>();

        if (members.Count == 0) return FlatRows(rowNodes);

        var leaves = new List<RdlNode>();
        CollectLeaves(members, leaves);
        if (leaves.Count != rowNodes.Count) return FlatRows(rowNodes);

        var map = new Dictionary<RdlNode, int>();
        for (var i = 0; i < leaves.Count; i++) map[leaves[i]] = i;

        ExpandMembers(
            members,
            _data.Rows,
            _data.Rows.Count > 0 ? _data.Rows[0] : null,
            false,
            map,
            rowNodes,
            output);
        return output;
    }

    private List<ExpandedRow> FlatRows(List<RdlNode> rowNodes)
    {
        var output = new List<ExpandedRow>();
        var fallback = new RdlContext(_data)
        {
            Row = _data.Rows.Count > 0 ? _data.Rows[0] : null,
            Scope = _data.Rows,
        };
        foreach (var row in rowNodes) output.Add(new ExpandedRow(row, fallback, false));
        return output;
    }

    private static void CollectLeaves(List<RdlNode> members, List<RdlNode> leaves)
    {
        foreach (var member in members)
        {
            var children = member.Child("TablixMembers")?.All("TablixMember");
            if (children is null || children.Count == 0) leaves.Add(member);
            else CollectLeaves(children, leaves);
        }
    }

    private void ExpandMembers(
        List<RdlNode> members,
        List<RdlRow> scope,
        RdlRow? contextRow,
        bool repeatInherited,
        Dictionary<RdlNode, int> map,
        List<RdlNode> rowNodes,
        List<ExpandedRow> output)
    {
        foreach (var member in members)
        {
            var repeat = repeatInherited || member.Flag("RepeatOnNewPage");
            var children = member.Child("TablixMembers")?.All("TablixMember");

            if (children is null || children.Count == 0)
            {
                if (!map.TryGetValue(member, out var index) || index < 0 || index >= rowNodes.Count) continue;
                var context = new RdlContext(_data) { Row = contextRow, Scope = scope };
                output.Add(new ExpandedRow(rowNodes[index], context, repeat));
                continue;
            }

            var group = member.Child("Group");
            if (group is null)
            {
                ExpandMembers(children, scope, contextRow, repeat, map, rowNodes, output);
                continue;
            }

            var expressions = GroupExpressions(group);
            var sorts = SortExpressions(member);
            if (expressions.Count == 0)
            {
                var rows = ApplySorts(scope, sorts);
                foreach (var row in rows)
                {
                    // The row sees its own data, and an aggregate sees the rows of
                    // the group around it: Sum in the row is not Sum of one row.
                    ExpandMembers(children, rows, row, repeat, map, rowNodes, output);
                }
                continue;
            }

            var buckets = GroupRows(ApplySorts(scope, sorts), expressions);
            if (sorts.Count > 0) SortBuckets(buckets, sorts);
            foreach (var bucket in buckets)
            {
                ExpandMembers(
                    children,
                    bucket.Rows,
                    bucket.Rows.Count > 0 ? bucket.Rows[0] : null,
                    repeat,
                    map,
                    rowNodes,
                    output);
            }
        }
    }

    private List<RdlExprNode> GroupExpressions(RdlNode group)
    {
        var list = new List<RdlExprNode>();
        var node = group.Child("GroupExpressions");
        if (node is null) return list;
        foreach (var item in node.All("GroupExpression"))
        {
            var parsed = RdlExpression.ParseText(item.TextValue());
            if (parsed is not null) list.Add(parsed);
        }
        return list;
    }

    private List<RdlExprNode> SortExpressions(RdlNode member)
    {
        var list = new List<RdlExprNode>();
        var node = member.Child("SortExpressions");
        if (node is null) return list;
        foreach (var item in node.All("SortExpression"))
        {
            var value = item.Child("Value");
            var text = value is not null ? value.TextValue() : item.TextValue();
            var parsed = RdlExpression.ParseText(text);
            if (parsed is not null) list.Add(parsed);
        }
        return list;
    }

    private List<Bucket> GroupRows(List<RdlRow> rows, List<RdlExprNode> expressions)
    {
        var buckets = new List<Bucket>();
        var map = new Dictionary<string, Bucket>(StringComparer.Ordinal);
        var eval = new RdlContext(_data) { Scope = rows };
        foreach (var row in rows)
        {
            eval.Row = row;
            var key = new StringBuilder();
            for (var i = 0; i < expressions.Count; i++)
            {
                if (i > 0) key.Append('\u001F');
                key.Append(expressions[i].Eval(eval).AsText());
            }
            var text = key.ToString();
            if (!map.TryGetValue(text, out var bucket))
            {
                bucket = new Bucket();
                map[text] = bucket;
                buckets.Add(bucket);
            }
            bucket.Rows.Add(row);
        }
        return buckets;
    }

    private List<RdlRow> ApplySorts(List<RdlRow> rows, List<RdlExprNode> sorts)
    {
        if (sorts.Count == 0 || rows.Count < 2) return rows;
        var result = new List<RdlRow>(rows);
        var eval = new RdlContext(_data) { Scope = result };
        for (var i = 1; i < result.Count; i++)
        {
            var current = result[i];
            var j = i - 1;
            while (j >= 0 && CompareRows(current, result[j], sorts, eval) < 0)
            {
                result[j + 1] = result[j];
                j--;
            }
            result[j + 1] = current;
        }
        return result;
    }

    private void SortBuckets(List<Bucket> buckets, List<RdlExprNode> sorts)
    {
        var eval = new RdlContext(_data) { Scope = _data.Rows };
        for (var i = 1; i < buckets.Count; i++)
        {
            var current = buckets[i];
            var j = i - 1;
            while (j >= 0 && CompareBuckets(current, buckets[j], sorts, eval) < 0)
            {
                buckets[j + 1] = buckets[j];
                j--;
            }
            buckets[j + 1] = current;
        }
    }

    private static int CompareRows(RdlRow a, RdlRow b, List<RdlExprNode> sorts, RdlContext eval)
    {
        for (var i = 0; i < sorts.Count; i++)
        {
            eval.Row = a;
            var va = sorts[i].Eval(eval);
            eval.Row = b;
            var vb = sorts[i].Eval(eval);
            var cmp = CompareValues(va, vb);
            if (cmp != 0) return cmp;
        }
        return 0;
    }

    private static int CompareBuckets(Bucket a, Bucket b, List<RdlExprNode> sorts, RdlContext eval)
    {
        var rowA = a.Rows.Count > 0 ? a.Rows[0] : null;
        var rowB = b.Rows.Count > 0 ? b.Rows[0] : null;
        for (var i = 0; i < sorts.Count; i++)
        {
            eval.Row = rowA;
            var va = sorts[i].Eval(eval);
            eval.Row = rowB;
            var vb = sorts[i].Eval(eval);
            var cmp = CompareValues(va, vb);
            if (cmp != 0) return cmp;
        }
        return 0;
    }

    private static int CompareValues(RdlValue a, RdlValue b)
    {
        if (a.TryNumber(out var x) && b.TryNumber(out var y)) return x < y ? -1 : x > y ? 1 : 0;
        return string.Compare(a.AsText(), b.AsText(), StringComparison.OrdinalIgnoreCase);
    }

    private static List<RdlNode>?[] RowCells(RdlNode row, int columns)
    {
        var cells = new List<RdlNode>?[columns];
        var cellNodes = row.Child("TablixCells")?.All("TablixCell");
        if (cellNodes is null) return cells;
        for (var i = 0; i < cellNodes.Count && i < columns; i++)
        {
            var contents = cellNodes[i].Child("CellContents");
            if (contents is null) continue;
            var items = contents.Child("ReportItems");
            if (items is not null)
            {
                if (items.Children.Count > 0) cells[i] = new List<RdlNode>(items.Children);
            }
            else if (contents.Children.Count > 0)
            {
                cells[i] = new List<RdlNode>(contents.Children);
            }
        }
        return cells;
    }

    private double MeasureRowHeight(List<RdlNode>?[] cells, double[] widths, RdlContext context)
    {
        var height = 0d;
        for (var c = 0; c < cells.Length && c < widths.Length; c++)
        {
            var items = cells[c];
            if (items is null) continue;
            foreach (var item in items)
            {
                if (!(item.Is("Textbox") || item.Is("TextBox"))) continue;
                if (!item.Flag("CanGrow")) continue;
                var width = RdlUnits.Node(item, "Width", 0);
                if (width <= 0) width = widths[c];
                var need = TextNeedHeight(item, width, context);
                if (need > height) height = need;
            }
        }
        return height;
    }

    private static double MeasureItemHeight(RdlNode item, double width, RdlContext context)
    {
        if (item.Is("Textbox") || item.Is("TextBox")) return Math.Max(20, TextNeedHeight(item, width, context));
        if (item.Is("Line")) return 1;
        return 20;
    }

    private static double TextNeedHeight(RdlNode item, double width, RdlContext context)
    {
        var style = RdlStyle.Read(item);
        TextHtml(item, context, out var plain);
        if (plain.Length == 0) return 0;

        var usable = width - style.PadLeft - style.PadRight;
        if (usable < 8) usable = 8;
        var charWidth = style.FontSizePx * 0.52d;
        if (charWidth < 1) charWidth = 1;
        var perLine = (int)(usable / charWidth);
        if (perLine < 1) perLine = 1;

        var lines = 0;
        var start = 0;
        for (var i = 0; i <= plain.Length; i++)
        {
            if (i == plain.Length || plain[i] == '\n')
            {
                var length = i - start;
                lines += length <= 0 ? 1 : (length + perLine - 1) / perLine;
                start = i + 1;
            }
        }
        if (lines < 1) lines = 1;
        return lines * style.FontSizePx * 1.35d + style.PadTop + style.PadBottom;
    }

    private string Layout(List<Band> bands, Dictionary<RdlNode, List<Band>> repeatHeaders)
    {
        var pages = new List<List<Placed>>();
        var page = new List<Placed>();
        var y = 0d;
        var anyOnPage = false;

        foreach (var band in bands)
        {
            var gap = band.Gap;
            var fits = y + gap + band.Height <= _contentHeight + 0.5;
            if (anyOnPage && !fits)
            {
                pages.Add(page);
                page = new List<Placed>();
                y = 0;
                anyOnPage = false;
                gap = 0;

                if (band.TableRow && !band.RepeatHeader && band.Table is not null &&
                    repeatHeaders.TryGetValue(band.Table, out var headers))
                {
                    foreach (var header in headers)
                    {
                        if (ReferenceEquals(header, band)) continue;
                        page.Add(new Placed(header, y));
                        y += header.Height;
                        anyOnPage = true;
                    }
                }
            }

            page.Add(new Placed(band, y + gap));
            y += gap + band.Height;
            anyOnPage = true;
        }

        if (page.Count > 0) pages.Add(page);
        if (pages.Count == 0) return string.Empty;

        var html = new StringBuilder();
        var contentWidth = _contentWidth;

        for (var p = 0; p < pages.Count; p++)
        {
            var pageNumber = p + 1;
            var pageCount = pages.Count;
            html.Append("<div class=\"md-report__page\" style=\"width:");
            html.Append(RdlHtml.CssNumber(_pageWidth));
            html.Append("px;height:");
            html.Append(RdlHtml.CssNumber(_pageHeight));
            html.Append("px;\">");

            if (ShowSection(_header, p, pageCount, _headerFirst, _headerLast))
            {
                RenderSection(html, _header!, _marginLeft, _marginTop, contentWidth, _headerHeight, pageNumber, pageCount);
            }

            html.Append("<div class=\"md-report__content\" style=\"left:");
            html.Append(RdlHtml.CssNumber(_marginLeft));
            html.Append("px;top:");
            html.Append(RdlHtml.CssNumber(_contentTop));
            html.Append("px;width:");
            html.Append(RdlHtml.CssNumber(contentWidth));
            html.Append("px;height:");
            html.Append(RdlHtml.CssNumber(_contentHeight));
            html.Append("px;\">");

            var placedList = pages[p];
            for (var i = 0; i < placedList.Count; i++)
            {
                var placed = placedList[i];
                var context = placed.Band.Context!;
                context.Page = pageNumber;
                context.Pages = pageCount;
                if (placed.Band.TableRow) RenderTablixRow(html, placed.Band, placed.Top);
                else RenderTopItem(html, placed.Band, placed.Top);
            }

            html.Append("</div>");

            if (ShowSection(_footer, p, pageCount, _footerFirst, _footerLast))
            {
                RenderSection(
                    html,
                    _footer!,
                    _marginLeft,
                    _pageHeight - _marginBottom - _footerHeight,
                    contentWidth,
                    _footerHeight,
                    pageNumber,
                    pageCount);
            }

            html.Append("</div>");
        }
        return html.ToString();
    }

    private static bool ShowSection(RdlNode? section, int index, int pageCount, bool onFirst, bool onLast)
    {
        if (section is null) return false;
        if (index == 0 && !onFirst) return false;
        if (index == pageCount - 1 && !onLast) return false;
        return true;
    }

    private void RenderSection(
        StringBuilder html,
        RdlNode section,
        double left,
        double top,
        double width,
        double height,
        int pageNumber,
        int pageCount)
    {
        // A header or footer sees the report-wide rows for aggregates and the
        // page numbers of the page it draws on.
        var context = new RdlContext(_data)
        {
            Scope = _data.Rows,
            Page = pageNumber,
            Pages = pageCount,
        };

        html.Append("<div class=\"md-report__content\" style=\"left:");
        html.Append(RdlHtml.CssNumber(left));
        html.Append("px;top:");
        html.Append(RdlHtml.CssNumber(top));
        html.Append("px;width:");
        html.Append(RdlHtml.CssNumber(width));
        html.Append("px;height:");
        html.Append(RdlHtml.CssNumber(height));
        html.Append("px;\">");

        var items = section.Child("ReportItems");
        if (items is not null)
        {
            foreach (var item in items.Children)
            {
                var itemLeft = RdlUnits.Node(item, "Left", 0);
                var itemTop = RdlUnits.Node(item, "Top", 0);
                var itemWidth = RdlUnits.Node(item, "Width", 0);
                if (itemWidth <= 0) itemWidth = Math.Max(16, width - itemLeft);
                var itemHeight = RdlUnits.Node(item, "Height", 0);
                if (itemHeight <= 0) itemHeight = Math.Max(20, height - itemTop);
                RenderItem(html, item, itemLeft, itemTop, itemWidth, itemHeight, context);
            }
        }

        html.Append("</div>");
    }

    private void RenderTablixRow(StringBuilder html, Band band, double top)
    {
        var widths = band.ColumnWidths!;
        var lefts = band.ColumnLefts!;
        html.Append("<div class=\"md-report__row\" style=\"left:");
        html.Append(RdlHtml.CssNumber(band.Left));
        html.Append("px;top:");
        html.Append(RdlHtml.CssNumber(top));
        html.Append("px;width:");
        html.Append(RdlHtml.CssNumber(band.Width));
        html.Append("px;height:");
        html.Append(RdlHtml.CssNumber(band.Height));
        html.Append("px;\">");

        for (var c = 0; c < widths.Length; c++)
        {
            var items = band.Cells is not null && c < band.Cells.Length ? band.Cells[c] : null;
            if (items is null) continue;
            var cellLeft = band.Left + lefts[c];
            foreach (var item in items)
            {
                var itemLeft = cellLeft + RdlUnits.Node(item, "Left", 0);
                var itemTop = top + RdlUnits.Node(item, "Top", 0);
                var itemWidth = RdlUnits.Node(item, "Width", 0);
                if (itemWidth <= 0) itemWidth = widths[c];
                var itemHeight = RdlUnits.Node(item, "Height", 0);
                if (itemHeight <= 0) itemHeight = band.Height;
                RenderItem(html, item, itemLeft, itemTop, itemWidth, itemHeight, band.Context!);
            }
        }
        html.Append("</div>");
    }

    private void RenderTopItem(StringBuilder html, Band band, double top)
    {
        RenderItem(html, band.Item!, band.Left, top, band.Width, band.Height, band.Context!);
    }

    private void RenderItem(StringBuilder html, RdlNode item, double left, double top, double width, double height, RdlContext context)
    {
        if (item.Is("Textbox") || item.Is("TextBox"))
        {
            var style = RdlStyle.Read(item);
            var inner = TextHtml(item, context, out _);
            html.Append("<div class=\"md-report__item md-report__text\" style=\"");
            AppendBox(html, left, top, width, height, style);
            html.Append("display:flex;flex-direction:column;justify-content:");
            html.Append(style.Justify);
            html.Append(";white-space:pre-wrap;overflow-wrap:break-word;\"><div class=\"md-report__runs\">");
            html.Append(inner);
            html.Append("</div></div>");
            return;
        }

        if (item.Is("Rectangle"))
        {
            var style = RdlStyle.Read(item);
            html.Append("<div class=\"md-report__item md-report__box\" style=\"");
            AppendBox(html, left, top, width, height, style);
            html.Append("\">");
            var children = item.Child("ReportItems");
            if (children is not null)
            {
                foreach (var child in children.Children)
                {
                    var childLeft = left + RdlUnits.Node(child, "Left", 0);
                    var childTop = top + RdlUnits.Node(child, "Top", 0);
                    var childWidth = RdlUnits.Node(child, "Width", 0);
                    if (childWidth <= 0) childWidth = width;
                    var childHeight = RdlUnits.Node(child, "Height", 0);
                    if (childHeight <= 0) childHeight = height;
                    RenderItem(html, child, childLeft, childTop, childWidth, childHeight, context);
                }
            }
            html.Append("</div>");
            return;
        }

        if (item.Is("Line"))
        {
            var color = LineColor(item);
            if (width >= height)
            {
                html.Append("<div class=\"md-report__item md-report__line\" style=\"left:");
                html.Append(RdlHtml.CssNumber(left));
                html.Append("px;top:");
                html.Append(RdlHtml.CssNumber(top + height / 2d));
                html.Append("px;width:");
                html.Append(RdlHtml.CssNumber(width));
                html.Append("px;border-top:1px solid ");
                html.Append(color);
                html.Append(";\"></div>");
            }
            else
            {
                html.Append("<div class=\"md-report__item md-report__line\" style=\"left:");
                html.Append(RdlHtml.CssNumber(left + width / 2d));
                html.Append("px;top:");
                html.Append(RdlHtml.CssNumber(top));
                html.Append("px;height:");
                html.Append(RdlHtml.CssNumber(height));
                html.Append("px;border-left:1px solid ");
                html.Append(color);
                html.Append(";\"></div>");
            }
            return;
        }

        if (item.Is("Image"))
        {
            RenderImage(html, item, left, top, width, height, context);
        }
    }

    private static void AppendBox(StringBuilder html, double left, double top, double width, double height, RdlStyle style)
    {
        html.Append("left:").Append(RdlHtml.CssNumber(left)).Append("px;top:").Append(RdlHtml.CssNumber(top)).Append("px;");
        if (width > 0) html.Append("width:").Append(RdlHtml.CssNumber(width)).Append("px;");
        if (height > 0) html.Append("height:").Append(RdlHtml.CssNumber(height)).Append("px;");
        html.Append("box-sizing:border-box;");
        html.Append("font-size:").Append(RdlHtml.CssNumber(style.FontSizePx)).Append("px;");
        if (style.FontFamily.Length > 0) html.Append("font-family:").Append(style.FontFamily).Append(';');
        html.Append("font-weight:").Append(style.FontWeight);
        html.Append(";font-style:").Append(style.FontStyle);
        html.Append(";text-decoration:").Append(style.Decoration);
        html.Append(";color:").Append(style.Color).Append(';');
        if (style.Background.Length > 0) html.Append("background:").Append(style.Background).Append(';');
        html.Append("text-align:").Append(style.Align).Append(';');
        if (style.PadLeft > 0) html.Append("padding-left:").Append(RdlHtml.CssNumber(style.PadLeft)).Append("px;");
        if (style.PadTop > 0) html.Append("padding-top:").Append(RdlHtml.CssNumber(style.PadTop)).Append("px;");
        if (style.PadRight > 0) html.Append("padding-right:").Append(RdlHtml.CssNumber(style.PadRight)).Append("px;");
        if (style.PadBottom > 0) html.Append("padding-bottom:").Append(RdlHtml.CssNumber(style.PadBottom)).Append("px;");
        if (style.BorderTop.Length > 0) html.Append("border-top:").Append(style.BorderTop).Append(';');
        if (style.BorderRight.Length > 0) html.Append("border-right:").Append(style.BorderRight).Append(';');
        if (style.BorderBottom.Length > 0) html.Append("border-bottom:").Append(style.BorderBottom).Append(';');
        if (style.BorderLeft.Length > 0) html.Append("border-left:").Append(style.BorderLeft).Append(';');
    }

    private void RenderImage(StringBuilder html, RdlNode item, double left, double top, double width, double height, RdlContext context)
    {
        var source = item.Value("Source");
        var value = RdlExpression.Eval(item.Child("Value")?.TextValue() ?? string.Empty, context);
        var url = string.Empty;

        if (source.Equals("Embedded", StringComparison.OrdinalIgnoreCase))
        {
            var images = Find(_root, "EmbeddedImages");
            if (images is not null)
            {
                foreach (var embedded in images.All("EmbeddedImage"))
                {
                    if (!string.Equals(embedded.Attr("Name"), value, StringComparison.OrdinalIgnoreCase)) continue;
                    var mime = SafeMime(embedded.Value("MIMEType"));
                    var data = embedded.Value("ImageData");
                    if (SafeUrl(data)) url = "data:" + mime + ";base64," + data;
                    break;
                }
            }
        }
        else if (SafeUrl(value))
        {
            url = value;
        }

        if (url.Length == 0) return;

        var sizing = item.Value("Sizing");
        var fit = "fill";
        if (sizing.Equals("Fit", StringComparison.OrdinalIgnoreCase)) fit = "contain";
        else if (sizing.Equals("Clip", StringComparison.OrdinalIgnoreCase)) fit = "cover";

        var style = RdlStyle.Read(item);
        html.Append("<div class=\"md-report__item md-report__image\" style=\"");
        AppendBox(html, left, top, width, height, style);
        html.Append("\"><img src=\"").Append(RdlHtml.Escape(url)).Append("\" alt=\"\" style=\"width:100%;height:100%;object-fit:").Append(fit).Append(";\" /></div>");
    }

    private static string TextHtml(RdlNode item, RdlContext context, out string plain)
    {
        var html = new StringBuilder();
        var text = new StringBuilder();
        var paragraphs = item.Child("Paragraphs");

        if (paragraphs is not null)
        {
            var items = paragraphs.All("Paragraph");
            for (var p = 0; p < items.Count; p++)
            {
                if (p > 0)
                {
                    html.Append('\n');
                    text.Append('\n');
                }
                var runs = items[p].Child("TextRuns");
                if (runs is null) continue;
                foreach (var run in runs.All("TextRun"))
                {
                    var valueText = run.Child("Value")?.TextValue() ?? string.Empty;
                    var value = RdlExpression.Eval(valueText, context);
                    text.Append(value);
                    var css = RunCss(run.Child("Style"));
                    if (css.Length > 0)
                    {
                        html.Append("<span style=\"").Append(css).Append("\">").Append(RdlHtml.Escape(value)).Append("</span>");
                    }
                    else
                    {
                        html.Append(RdlHtml.Escape(value));
                    }
                }
            }
        }
        else
        {
            var valueText = item.Child("Value")?.TextValue() ?? item.TextValue();
            var value = RdlExpression.Eval(valueText, context);
            text.Append(value);
            html.Append(RdlHtml.Escape(value));
        }

        var format = item.Child("Style")?.Value("Format") ?? string.Empty;
        if (format.Length > 0)
        {
            var formatted = RdlFormat.Apply(text.ToString(), format);
            if (!formatted.Equals(text.ToString(), StringComparison.Ordinal))
            {
                plain = formatted;
                return RdlHtml.Escape(formatted);
            }
        }

        plain = text.ToString();
        return html.ToString();
    }

    private static string RunCss(RdlNode? styleNode)
    {
        if (styleNode is null) return string.Empty;
        var style = RdlStyle.ReadNode(styleNode);
        var css = new StringBuilder();
        if (style.FontWeight != "400") css.Append("font-weight:").Append(style.FontWeight).Append(';');
        if (style.FontStyle != "normal") css.Append("font-style:").Append(style.FontStyle).Append(';');
        if (style.Decoration != "none") css.Append("text-decoration:").Append(style.Decoration).Append(';');
        if (style.Color != RdlStyle.DefaultColor) css.Append("color:").Append(style.Color).Append(';');
        if (style.FontSizePx != RdlStyle.DefaultFontPx) css.Append("font-size:").Append(RdlHtml.CssNumber(style.FontSizePx)).Append("px;");
        return css.ToString();
    }

    private static string LineColor(RdlNode item)
    {
        var style = item.Child("Style");
        if (style is null) return RdlStyle.DefaultColor;

        var border = style.Child("Border") ?? style.Child("TopBorder") ?? style.Child("BorderStyle");
        if (border is not null)
        {
            var color = RdlStyle.CleanColor(border.Value("Color"));
            if (color.Length > 0) return color;
        }
        var direct = RdlStyle.CleanColor(style.Value("Color"));
        if (direct.Length > 0) return direct;
        var legacy = RdlStyle.CleanColor(style.Value("BorderColor"));
        if (legacy.Length > 0) return legacy;
        return RdlStyle.DefaultColor;
    }

    private static bool SafeUrl(string? value)
    {
        if (string.IsNullOrEmpty(value)) return false;
        var text = value!;
        if (text.Length > 8000000) return false;
        var colon = text.IndexOf(':');
        if (colon >= 0)
        {
            var slash = text.IndexOf('/');
            if (slash < 0 || colon < slash)
            {
                var scheme = text.Substring(0, colon).ToLowerInvariant();
                if (scheme == "data")
                {
                    if (!text.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase)) return false;
                }
                else if (scheme != "http" && scheme != "https")
                {
                    return false;
                }
            }
        }
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c <= ' ' || c == '"' || c == '\'' || c == '<' || c == '>' || c == '\\' || c == '`') return false;
        }
        return true;
    }

    private static string SafeMime(string value)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (char.IsLetterOrDigit(c) || c == '/' || c == '.' || c == '+' || c == '-') sb.Append(c);
        }
        var text = sb.ToString();
        return text.Length == 0 ? "image/png" : text;
    }
}

/// <summary>The look of one report item, read from its Style element.</summary>
internal sealed class RdlStyle
{
    public const double DefaultFontPx = 13.3333333;
    public const string DefaultColor = "#000000";

    public double FontSizePx = DefaultFontPx;
    public string FontFamily = string.Empty;
    public string FontWeight = "400";
    public string FontStyle = "normal";
    public string Decoration = "none";
    public string Color = DefaultColor;
    public string Background = string.Empty;
    public string Align = "left";
    public string Justify = "flex-start";
    public double PadLeft;
    public double PadTop;
    public double PadRight;
    public double PadBottom;
    public string BorderTop = string.Empty;
    public string BorderRight = string.Empty;
    public string BorderBottom = string.Empty;
    public string BorderLeft = string.Empty;

    public static RdlStyle Read(RdlNode? item) => ReadNode(item?.Child("Style"));

    public static RdlStyle ReadNode(RdlNode? node)
    {
        var style = new RdlStyle();
        if (node is null) return style;

        var family = node.Value("FontFamily");
        if (family.Length > 0) style.FontFamily = SafeFont(family);

        var size = node.Value("FontSize");
        if (size.Length > 0)
        {
            var px = RdlUnits.Pixels(size, style.FontSizePx);
            if (px < 4) px = 4;
            if (px > 400) px = 400;
            style.FontSizePx = px;
        }

        var weight = node.Value("FontWeight");
        if (weight.Length > 0)
        {
            var lower = weight.ToLowerInvariant();
            if (lower == "bold") style.FontWeight = "700";
            else if (lower == "normal") style.FontWeight = "400";
            else if (lower == "light") style.FontWeight = "300";
            else if (lower == "medium") style.FontWeight = "500";
            else if (lower == "semibold") style.FontWeight = "600";
            else if (lower == "heavy" || lower == "extrabold") style.FontWeight = "800";
            else if (AllDigits(weight)) style.FontWeight = weight;
        }

        if (node.Value("FontStyle").Equals("Italic", StringComparison.OrdinalIgnoreCase)) style.FontStyle = "italic";

        var decoration = node.Value("TextDecoration").ToLowerInvariant();
        var underline = decoration.IndexOf("underline", StringComparison.Ordinal) >= 0;
        var lineThrough = decoration.IndexOf("linethrough", StringComparison.Ordinal) >= 0;
        if (underline && lineThrough) style.Decoration = "underline line-through";
        else if (underline) style.Decoration = "underline";
        else if (lineThrough) style.Decoration = "line-through";

        var color = CleanColor(node.Value("Color"));
        if (color.Length > 0) style.Color = color;

        var background = CleanColor(node.Value("BackgroundColor"));
        if (background.Length > 0 && !background.Equals("transparent", StringComparison.OrdinalIgnoreCase)) style.Background = background;

        var align = node.Value("TextAlign").ToLowerInvariant();
        if (align == "center" || align == "right" || align == "justify") style.Align = align;

        var vertical = node.Value("VerticalAlign").ToLowerInvariant();
        if (vertical == "middle") style.Justify = "center";
        else if (vertical == "bottom") style.Justify = "flex-end";

        var padding = node.Value("Padding");
        style.PadLeft = Pad(node, "PaddingLeft", padding);
        style.PadTop = Pad(node, "PaddingTop", padding);
        style.PadRight = Pad(node, "PaddingRight", padding);
        style.PadBottom = Pad(node, "PaddingBottom", padding);

        var any = node.Child("Border");
        var top = node.Child("TopBorder");
        var right = node.Child("RightBorder");
        var bottom = node.Child("BottomBorder");
        var left = node.Child("LeftBorder");

        if (any is not null)
        {
            var all = ReadBorder(any);
            style.BorderTop = all;
            style.BorderRight = all;
            style.BorderBottom = all;
            style.BorderLeft = all;
        }
        if (top is not null) style.BorderTop = ReadBorder(top);
        if (right is not null) style.BorderRight = ReadBorder(right);
        if (bottom is not null) style.BorderBottom = ReadBorder(bottom);
        if (left is not null) style.BorderLeft = ReadBorder(left);

        if (any is null && top is null && right is null && bottom is null && left is null)
        {
            var legacy = node.Child("BorderStyle");
            if (legacy is not null)
            {
                var legacyColor = CleanColor(node.Value("BorderColor"));
                if (legacyColor.Length == 0) legacyColor = DefaultColor;
                var fallback = legacy.Child("Default")?.TextValue() ?? legacy.TextValue();
                style.BorderTop = LegacyBorder(legacy.Child("Top")?.TextValue() ?? fallback, legacyColor);
                style.BorderRight = LegacyBorder(legacy.Child("Right")?.TextValue() ?? fallback, legacyColor);
                style.BorderBottom = LegacyBorder(legacy.Child("Bottom")?.TextValue() ?? fallback, legacyColor);
                style.BorderLeft = LegacyBorder(legacy.Child("Left")?.TextValue() ?? fallback, legacyColor);
            }
        }

        return style;
    }

    private static double Pad(RdlNode node, string name, string fallback)
    {
        var text = node.Value(name);
        if (text.Length == 0) text = fallback;
        return RdlUnits.Pixels(text, 0);
    }

    private static string ReadBorder(RdlNode border)
    {
        var name = border.Value("Style");
        var line = BorderLine(name);
        if (line.Length == 0) return string.Empty;
        var color = CleanColor(border.Value("Color"));
        if (color.Length == 0) color = DefaultColor;
        var width = RdlUnits.Pixels(border.Value("Width"), 1);
        if (width <= 0) width = 1;
        if (width > 12) width = 12;
        return RdlHtml.CssNumber(width) + "px " + line + " " + color;
    }

    private static string LegacyBorder(string name, string color)
    {
        var line = BorderLine(name);
        return line.Length == 0 ? string.Empty : "1px " + line + " " + color;
    }

    private static string BorderLine(string? name)
    {
        if (string.IsNullOrEmpty(name)) return string.Empty;
        switch (name!.Trim().ToLowerInvariant())
        {
            case "solid": return "solid";
            case "dashed": return "dashed";
            case "dotted": return "dotted";
            case "double": return "double";
            default: return string.Empty;
        }
    }

    public static string CleanColor(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        var text = value!.Trim();
        if (text.Length == 0 || text.Length > 40) return string.Empty;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (char.IsLetterOrDigit(c) || c == '#' || c == '(' || c == ')' || c == ',' || c == '.' || c == '%' || c == ' ') continue;
            return string.Empty;
        }
        return text;
    }

    private static string SafeFont(string value)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (char.IsLetterOrDigit(c) || c == ' ' || c == ',' || c == '-' || c == '_') sb.Append(c);
        }
        return sb.ToString().Trim();
    }

    private static bool AllDigits(string text)
    {
        if (text.Length == 0) return false;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] < '0' || text[i] > '9') return false;
        }
        return true;
    }
}
