namespace Arkki.Pdf.Layout;

/// <content>Tables, their rows and the cell wrappers.</content>
internal static partial class TemplateCodec
{
    // {"type": "table", "textStyle": "body",
    //  "columns": [{"width": "*"}, {"width": "30mm", "align": "right"}],
    //  "header": {"textStyle": "bold", "cells": ["Item", "Amount"]},
    //  "rows": [{"repeat": "lines", "item": {"cells": ["{{name}}", "{{amount}}"]}},
    //           {"when": "discount", "style": {"ruleAbove": "#000000"}, "cells": ["Discount", "{{discount}}"]}],
    //  "carriedForward": {"cells": ["Carried forward", "{{runningTotal}}"]},
    //  "broughtForward": {"cells": ["Brought forward", "{{runningTotal}}"]}}
    private static Table ReadTable(TemplateNode n, TemplateScope s)
    {
        var columns = new List<TableColumn>();
        foreach (TemplateNode column in n.Items("columns", required: true))
        {
            Len width = ReadWidth(column);
            char? separator = null;
            // "auto" is the separator of the template's numbers. One from the data, "{{separator}}", also serves "," and "." languages.
            if (column.Child("decimal") is { } given && s.Expand(given) is var d && !(s.Check && d.Length == 0))
                separator = d == "auto" ? (s.Numbers ?? throw column.Error("decimal", "\"auto\" takes the separator of the template's \"numbers\", and nothing says how numbers are written.")).DecimalSeparator
                    : d.Length == 1 && !char.IsControl(d[0]) && !char.IsWhiteSpace(d[0]) && !char.IsSurrogate(d[0]) ? d[0]
                    : throw column.Error("decimal", "the decimal separator is one visible character, such as \",\" or \".\", or \"auto\".");
            columns.Add(new TableColumn(width, column.Choice("align", HAlign.Left, Aligns)) { DecimalSeparator = separator, RowHeader = column.Bool("rowHeader", false) });
            column.Done();
        }
        if (columns.Count == 0) throw n.Error("columns", "a table needs at least one column.");

        // Cells written as plain texts take this style, unless their row names another.
        TextStyle? textStyle = Style(n, "textStyle", s);
        var table = new Table(columns)
        {
            CellPaddingX = n.Length("cellPaddingX", 3),
            CellPaddingY = n.Length("cellPaddingY", 2.5),
            HeaderBackground = n.Color("headerBackground"),
            HeaderRule = n.Color("headerRule"),
            RowRule = n.Color("rowRule"),
            RuleWidth = n.Length("ruleWidth", 0.4),
            VerticalAlign = n.Choice("verticalAlign", VAlign.Top, VAligns),
            Stripes = ReadStripes(n),
            // "caption": {"type": "text", ...}, "captionGap": 4, "summary": "Sales by region, a row for each quarter"
            Caption = n.Child("caption") is { } caption ? Read(caption, s) as TextBlock ?? throw caption.Error("a caption is an element of the type \"text\".") : null,
            CaptionGap = n.Length("captionGap", 4),
            Summary = n.Child("summary") is { } summary && s.Expand(summary) is { Length: > 0 } about ? about : null,
        };
        if (n.Child("header") is { } header)
        {
            var (cells, style) = ReadTableRow(header, columns, textStyle, s.Repeated("a table's header"), null);
            try
            {
                if (style is null) table.SetHeader(cells);
                else table.SetHeader(style, cells);
            }
            catch (ArgumentException e)
            {
                throw header.Error(e.Message, e);
            }
        }

        TemplateNode? carried = n.Child("carriedForward"), brought = n.Child("broughtForward");
        // For each body row, the data of the last repeated row so far: the rows between pages are read with it.
        // A row that is not repeated, such as a total after the items, has no data of its own and passes on
        // what the row above it had; before the first repeated row that is the data around the table.
        List<TemplateData[]>? rowData = carried is null && brought is null ? null : [];
        TemplateData[] around = s.Frames();
        // For each column, how many of the rows to come a cell spanning rows covers, as Table counts it.
        int[] covered = new int[columns.Count];
        void Remember()
        {
            if (rowData is null) return;
            TemplateData[] own = s.Frames();
            rowData.Add(own.Length > around.Length ? own : rowData.Count > 0 ? rowData[^1] : around);
        }
        void Visit(TemplateNode row)
        {
            if (row.Child("group") is { } g)
            {
                ReadGroup(row, g);
                return;
            }
            s.Count(row);
            var (cells, style) = ReadTableRow(row, columns, textStyle, s, covered);
            try
            {
                table.AddRow(style, cells);
            }
            catch (ArgumentException e)
            {
                throw row.Error(e.Message, e);
            }
            Remember();
            // The cells sit in the columns free for this row; what they cover below is known only after that.
            var below = new int[covered.Length];
            int at = 0;
            foreach (Element cell in cells)
            {
                while (at < covered.Length && covered[at] > 0) at++;
                var (wide, tall) = Covers(cell);
                for (int c = at; c < at + wide && c < covered.Length; c++) below[c] = tall - 1;
                at += wide;
            }
            for (int c = 0; c < covered.Length; c++) covered[c] = Math.Max(covered[c] - 1, below[c]);
        }

        // {"group": {"header": {"cells": […]}, "continued": {"cells": […]}, "rows": […], "footer": {"cells": […]}}}
        void ReadGroup(TemplateNode row, TemplateNode g)
        {
            row.Done();
            s.Count(g);
            if (covered.Any(c => c > 0)) throw g.Error("a group cannot start while a cell spanning rows still covers rows to come.");
            TemplateNode headerNode = g.Required("header");
            TemplateNode? continuedNode = g.Child("continued");
            // Without a row of its own for them, the header is what the group's later pages repeat.
            var (header, headerStyle) = ReadTableRow(headerNode, columns, textStyle, continuedNode is null ? s.Repeated("a group's header with no \"continued\" row") : s, null);
            Element[]? continued = continuedNode is null ? null : ReadTableRow(continuedNode, columns, textStyle, s.Repeated("a \"continued\" row"), null).Cells;
            try { table.AddGroup(headerStyle, header, continued); }
            catch (ArgumentException e) { throw headerNode.Error(e.Message, e); }
            Remember();
            s.Each(g, "rows", inner =>
            {
                if (inner.Has("group")) throw inner.Error("a group cannot hold another group.");
                Visit(inner);
            });
            if (covered.Any(x => x > 0)) throw g.Error("rows", "a cell spanning rows reaches past the end of its group.");
            if (g.Child("footer") is { } footerNode)
            {
                s.Count(footerNode);
                var (footer, footerStyle) = ReadTableRow(footerNode, columns, textStyle, s, null);
                try { table.EndGroup(footerStyle, footer); }
                catch (ArgumentException e) { throw footerNode.Error(e.Message, e); }
                Remember();
            }
            else table.EndGroup();
            g.Done();
        }

        s.Each(n, "rows", Visit);

        if (carried is not null)
        {
            Func<int, Element[]> row = PartRow(carried, columns, textStyle, s, rowData!, around, out RowStyle? style);
            (table.Footer, table.FooterStyle) = (part => part.IsLast ? null : row(part.RowsThrough - 1), style);
        }
        if (brought is not null)
        {
            Func<int, Element[]> row = PartRow(brought, columns, textStyle, s, rowData!, around, out RowStyle? style);
            (table.Opening, table.OpeningStyle) = (part => part.IsFirst ? null : row(part.RowsBefore - 1), style);
        }
        return table;
    }

    /// <summary>
    /// A row that stands between two pages' parts of a table: "carried forward" at the bottom of a part and
    /// "brought forward" at the top of the next. Its placeholders take their values from the last repeated
    /// row before the break, so a running total is a value the application sets on each item of the repeated
    /// list. The template does no arithmetic. Before the first repeated row the values are those around the
    /// table, where the application sets what the total starts from. The row is read here too, with the
    /// values around the table and with the last row's, so that a mistake in it stops the binding and not
    /// the rendering.
    /// </summary>
    private static Func<int, Element[]> PartRow(TemplateNode node, List<TableColumn> columns, TextStyle? textStyle, TemplateScope s,
        List<TemplateData[]> rowData, TemplateData[] around, out RowStyle? style)
    {
        s = s.Repeated("a row between pages");
        (Element[] Cells, RowStyle? Style) Build(TemplateScope scope, int row) =>
            ReadTableRow(node.Again(), columns, textStyle, scope.Fork(row >= 0 && row < rowData.Count ? rowData[row] : around), null);
        // Read now under the binding's limits, so a mistake or a part that uses itself stops the binding.
        Build(s, -1);
        style = Build(s, rowData.Count - 1).Style;
        // Read again for each page while rendering: one row's worth each time, under limits of its own, so a long
        // document does not run out of the binding's budget halfway through its pages.
        TemplateScope later = s.Detached();
        return row => Build(later.Detached(), row).Cells;
    }

    // "stripes": {"first": null, "second": "#f2f2f2"}: either colour may be left out for no fill.
    private static RowStripes? ReadStripes(TemplateNode n)
    {
        if (n.Child("stripes") is not { } stripes) return null;
        var read = new RowStripes(stripes.Color("first"), stripes.Color("second"));
        stripes.Done();
        return read;
    }

    // "width": "*", "auto" or a length, with "minWidth" and "maxWidth" for a share or "auto": a table column or a row cell.
    private static Len ReadWidth(TemplateNode n)
    {
        Len width = n.RequiredWidth("width");
        try
        {
            if (n.Length("minWidth") is { } min) width = width with { Min = min };
            if (n.Length("maxWidth") is { } max) width = width with { Max = max };
        }
        catch (ArgumentException e)
        {
            throw n.Error(e.Message, e);
        }
        if ((width.Min > 0 || !double.IsPositiveInfinity(width.Max)) && !width.IsStar && !width.IsAuto)
            throw n.Error("minWidth", "a smallest or largest width applies to a share (\"*\") or an \"auto\" width.");
        return width;
    }

    private static void WriteWidth(Len width, TemplateOutput w)
    {
        w.Width("width", width);
        if (!width.IsStar && !width.IsAuto) return;
        w.Number("minWidth", width.Min, 0);
        if (!double.IsPositiveInfinity(width.Max)) w.Number("maxWidth", width.Max);
    }

    private static void WriteTable(Table e, TemplateOutput w)
    {
        if (e.Footer is not null || e.Opening is not null)
            throw new NotSupportedException(
                "Table.Footer and Table.Opening are code, which a template cannot store. Leave them unset and add \"carriedForward\" and \"broughtForward\" rows to the JSON.");
        w.Begin("table");
        w.Json.WriteStartArray("columns");
        foreach (TableColumn column in e.Columns)
        {
            w.Json.WriteStartObject();
            WriteWidth(column.Width, w);
            w.Choice("align", column.Align, HAlign.Left, Aligns);
            if (column.DecimalSeparator is { } separator) w.Json.WriteString("decimal", separator.ToString());
            w.Bool("rowHeader", column.RowHeader, false);
            w.End();
        }
        w.Json.WriteEndArray();
        w.Number("cellPaddingX", e.CellPaddingX, 3);
        w.Number("cellPaddingY", e.CellPaddingY, 2.5);
        w.Color("headerBackground", e.HeaderBackground);
        w.Color("headerRule", e.HeaderRule);
        w.Color("rowRule", e.RowRule);
        w.Number("ruleWidth", e.RuleWidth, 0.4);
        w.Choice("verticalAlign", e.VerticalAlign, VAlign.Top, VAligns);
        if (e.Caption is { } heading) w.Element("caption", heading);
        w.Number("captionGap", e.CaptionGap, 4);
        if (e.Summary is { } told) w.Text("summary", told);
        if (e.Stripes is { } stripes)
        {
            w.Json.WriteStartObject("stripes");
            w.Color("first", stripes.First);
            w.Color("second", stripes.Second);
            w.Json.WriteEndObject();
        }
        if (e.Header is not null)
        {
            w.Json.WritePropertyName("header");
            WriteTableRow(e.Header, e.HeaderStyle, w);
        }
        w.Json.WriteStartArray("rows");
        bool inGroup = false;
        foreach (var (cells, style, isHeader, isFooter, endsGroup, continued) in e.RowsWithGroups())
        {
            if (isHeader)
            {
                if (inGroup) CloseGroup(null);
                // A group's header row: the group opens, and its rows follow in "rows".
                w.Json.WriteStartObject();
                w.Json.WriteStartObject("group");
                w.Json.WritePropertyName("header");
                WriteTableRow(cells, style, w);
                if (continued is not null)
                {
                    w.Json.WritePropertyName("continued");
                    WriteTableRow(continued, style, w);
                }
                w.Json.WriteStartArray("rows");
                inGroup = true;
                if (endsGroup) CloseGroup(null);
                continue;
            }
            if (isFooter)
            {
                CloseGroup((cells, style));
                continue;
            }
            WriteTableRow(cells, style, w);
            if (inGroup && endsGroup) CloseGroup(null);
        }
        if (inGroup) CloseGroup(null);
        w.Json.WriteEndArray();

        void CloseGroup((Element[] Cells, RowStyle? Style)? footer)
        {
            w.Json.WriteEndArray();
            if (footer is { } f)
            {
                w.Json.WritePropertyName("footer");
                WriteTableRow(f.Cells, f.Style, w);
            }
            w.Json.WriteEndObject();
            w.Json.WriteEndObject();
            inGroup = false;
        }
        w.End();
    }

    // A row: {"cells": [ … ], "style": { … }, "textStyle": "body"}. A cell is an element, or a text that
    // becomes a paragraph in the text style, aligned as its column says. A column that a cell spanning rows
    // covers from above (covered) is passed over.
    private static (Element[] Cells, RowStyle? Style) ReadTableRow(TemplateNode row, List<TableColumn> columns, TextStyle? textStyle, TemplateScope s, int[]? covered)
    {
        textStyle = Style(row, "textStyle", s) ?? textStyle;
        RowStyle? style = row.Child("style") is { } v ? ReadRowStyle(v) : null;
        var cells = new List<Element>(columns.Count);
        int column = 0;
        foreach (TemplateNode cell in row.Items("cells", required: true))
        {
            while (covered is not null && column < columns.Count && covered[column] > 0) column++;
            if (column >= columns.Count) throw cell.Error($"the row has more cells than the table's {columns.Count} columns have room for.");
            Element element = cell.IsString
                ? new TextBlock(s.Expand(cell), textStyle ?? throw cell.Error("a cell written as a text needs a \"textStyle\" on its row or its table."), columns[column].Align)
                : ReadOne(cell, s);
            cells.Add(element);
            column += Covers(element).Columns;
        }
        row.Done();
        return ([.. cells], style);
    }

    /// <summary>The columns and rows a cell covers, read off its span wrappers as Table reads them: the outermost of a kind counts.</summary>
    private static (int Columns, int Rows) Covers(Element cell)
    {
        int columns = 0, rows = 0;
        while (true)
        {
            if (cell is ColumnSpan c) { if (columns == 0) columns = c.Columns; cell = c.Content; }
            else if (cell is RowSpan r) { if (rows == 0) rows = r.Rows; cell = r.Content; }
            else if (cell is CellFill f) cell = f.Content;
            else if (cell is Spaced s) cell = s.Child;
            else return (Math.Max(columns, 1), Math.Max(rows, 1));
        }
    }

    private static void WriteTableRow(Element[] cells, RowStyle? style, TemplateOutput w)
    {
        w.Json.WriteStartObject();
        if (style is not null) WriteRowStyle(style, w);
        w.Json.WriteStartArray("cells");
        foreach (Element cell in cells) w.Element(cell);
        w.Json.WriteEndArray();
        w.End();
    }

    // "style": {"background": "#f2f2f2", "ruleAbove": "#000000", "paddingTop": 6, "keepWithNext": 1}
    private static RowStyle ReadRowStyle(TemplateNode v)
    {
        var plain = new RowStyle();
        try
        {
            RowStyle style = plain with
            {
                Background = v.Color("background"),
                RuleAbove = v.Color("ruleAbove"),
                RuleBelow = v.Color("ruleBelow"),
                RuleWidth = v.Length("ruleWidth", plain.RuleWidth),
                PaddingTop = v.Length("paddingTop"),
                PaddingBottom = v.Length("paddingBottom"),
                MinHeight = v.Length("minHeight", plain.MinHeight),
                KeepWithNext = v.Int("keepWithNext", plain.KeepWithNext, 0, 1000),
                VerticalAlign = v.Has("verticalAlign") ? v.Choice("verticalAlign", VAlign.Top, VAligns) : null,
            };
            v.Done();
            return style;
        }
        catch (ArgumentException e)
        {
            throw v.Error(e.Message, e);
        }
    }

    private static void WriteRowStyle(RowStyle style, TemplateOutput w)
    {
        var plain = new RowStyle();
        w.Json.WriteStartObject("style");
        w.Color("background", style.Background);
        w.Color("ruleAbove", style.RuleAbove);
        w.Color("ruleBelow", style.RuleBelow);
        w.Number("ruleWidth", style.RuleWidth, plain.RuleWidth);
        w.Number("paddingTop", style.PaddingTop);
        w.Number("paddingBottom", style.PaddingBottom);
        w.Number("minHeight", style.MinHeight, plain.MinHeight);
        w.Int("keepWithNext", style.KeepWithNext, plain.KeepWithNext);
        // Top is written too, since on a row it overrides the table's choice: the fallback given is no alignment at all.
        if (style.VerticalAlign is { } align) w.Choice("verticalAlign", align, (VAlign)(-1), VAligns);
        w.End();
    }

    // {"type": "columnSpan", "columns": 2, "content": … }
    private static ColumnSpan ReadColumnSpan(TemplateNode n, TemplateScope s) =>
        new(ReadChild(n, "content", s), n.Int("columns", 1, 1, 1000));

    private static void WriteColumnSpan(ColumnSpan e, TemplateOutput w)
    {
        w.Begin("columnSpan");
        w.Int("columns", e.Columns, 1);
        w.Element("content", e.Content);
        w.End();
    }

    // {"type": "cellFill", "background": "#f2f2f2", "border": "#000000", "content": … }
    private static CellFill ReadCellFill(TemplateNode n, TemplateScope s) =>
        new(ReadChild(n, "content", s), n.Color("background"), n.Color("border"), n.Length("borderWidth", 0.5));

    private static void WriteCellFill(CellFill e, TemplateOutput w)
    {
        w.Begin("cellFill");
        w.Color("background", e.Background);
        w.Color("border", e.Border);
        w.Number("borderWidth", e.BorderWidth, 0.5);
        w.Element("content", e.Content);
        w.End();
    }
}
