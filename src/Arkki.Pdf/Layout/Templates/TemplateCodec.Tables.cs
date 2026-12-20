namespace Arkki.Pdf.Layout;

/// <content>Tables, their rows and the two cell wrappers.</content>
internal static partial class TemplateCodec
{
    // {"type": "table", "textStyle": "body",
    //  "columns": [{"width": "*"}, {"width": "30mm", "align": "right"}],
    //  "header": {"textStyle": "bold", "cells": ["Item", "Amount"]},
    //  "rows": [{"repeat": "lines", "item": {"cells": ["{{name}}", "{{amount}}"]}},
    //           {"when": "discount", "style": {"ruleAbove": "#000000"}, "cells": ["Discount", "{{discount}}"]}]}
    private static Table ReadTable(TemplateNode n, TemplateScope s)
    {
        var columns = new List<TableColumn>();
        foreach (TemplateNode column in n.Items("columns", required: true))
        {
            columns.Add(new TableColumn(column.RequiredWidth("width"), column.Choice("align", HAlign.Left, Aligns)));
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
        };
        if (n.Child("header") is { } header)
        {
            var (cells, style) = ReadTableRow(header, columns, textStyle, s);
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
        s.Each(n, "rows", row =>
        {
            s.Count(row);
            var (cells, style) = ReadTableRow(row, columns, textStyle, s);
            try
            {
                table.AddRow(style, cells);
            }
            catch (ArgumentException e)
            {
                throw row.Error(e.Message, e);
            }
        });
        return table;
    }

    private static void WriteTable(Table e, TemplateOutput w)
    {
        w.Begin("table");
        w.Json.WriteStartArray("columns");
        foreach (TableColumn column in e.Columns)
        {
            w.Json.WriteStartObject();
            w.Width("width", column.Width);
            w.Choice("align", column.Align, HAlign.Left, Aligns);
            w.End();
        }
        w.Json.WriteEndArray();
        w.Number("cellPaddingX", e.CellPaddingX, 3);
        w.Number("cellPaddingY", e.CellPaddingY, 2.5);
        w.Color("headerBackground", e.HeaderBackground);
        w.Color("headerRule", e.HeaderRule);
        w.Color("rowRule", e.RowRule);
        w.Number("ruleWidth", e.RuleWidth, 0.4);
        if (e.Header is not null)
        {
            w.Json.WritePropertyName("header");
            WriteTableRow(e.Header, e.HeaderStyle, w);
        }
        w.Json.WriteStartArray("rows");
        foreach (var (cells, style) in e.Rows) WriteTableRow(cells, style, w);
        w.Json.WriteEndArray();
        w.End();
    }

    // A row: {"cells": [ … ], "style": { … }, "textStyle": "body"}. A cell is an element, or a text that
    // becomes a paragraph in the text style, aligned as its column says.
    private static (Element[] Cells, RowStyle? Style) ReadTableRow(TemplateNode row, List<TableColumn> columns, TextStyle? textStyle, TemplateScope s)
    {
        textStyle = Style(row, "textStyle", s) ?? textStyle;
        RowStyle? style = row.Child("style") is { } v ? ReadRowStyle(v) : null;
        var cells = new List<Element>(columns.Count);
        int column = 0;
        foreach (TemplateNode cell in row.Items("cells", required: true))
        {
            if (column >= columns.Count) throw cell.Error($"the row has more cells than the table's {columns.Count} columns.");
            Element element = cell.IsString
                ? new TextBlock(s.Expand(cell), textStyle ?? throw cell.Error("a cell written as a text needs a \"textStyle\" on its row or its table."), columns[column].Align)
                : ReadOne(cell, s);
            cells.Add(element);
            column += Covers(element);
        }
        row.Done();
        return ([.. cells], style);
    }

    private static int Covers(Element cell) => cell switch
    {
        ColumnSpan span => span.Columns,
        CellFill fill => Covers(fill.Content),
        _ => 1,
    };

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
