namespace Arkki.Pdf.Layout;

/// <content>Elements that hold other elements.</content>
internal static partial class TemplateCodec
{
    // {"type": "column", "spacing": 8, "children": [ … ]}
    private static Column ReadColumn(TemplateNode n, TemplateScope s)
    {
        var column = new Column { Spacing = n.Length("spacing", 0) };
        s.Each(n, "children", child =>
        {
            if (Read(child, s) is { } element) column.Add(element);
        }, required: true);
        return column;
    }

    private static void WriteColumn(Column e, TemplateOutput w)
    {
        w.Begin("column");
        w.Number("spacing", e.Spacing, 0);
        w.Json.WriteStartArray("children");
        foreach (Element child in e.Children) w.Element(child);
        w.Json.WriteEndArray();
        w.End();
    }

    // {"type": "row", "spacing": 12, "cells": [{"width": "*", "content": … }, {"width": "60mm", "content": … }]}
    private static Row ReadRow(TemplateNode n, TemplateScope s)
    {
        var row = new Row { Spacing = n.Length("spacing", 0), VerticalAlign = n.Choice("verticalAlign", VAlign.Top, VAligns) };
        foreach (TemplateNode cell in n.Items("cells", required: true))
        {
            row.Add(ReadWidth(cell), ReadChild(cell, "content", s));
            cell.Done();
        }
        return row;
    }

    private static void WriteRow(Row e, TemplateOutput w)
    {
        w.Begin("row");
        w.Number("spacing", e.Spacing, 0);
        w.Choice("verticalAlign", e.VerticalAlign, VAlign.Top, VAligns);
        w.Json.WriteStartArray("cells");
        foreach (var (width, child) in e.Cells)
        {
            w.Json.WriteStartObject();
            WriteWidth(width, w);
            w.Element("content", child);
            w.End();
        }
        w.Json.WriteEndArray();
        w.End();
    }

    // {"type": "box", "padding": 6, "background": "#f2f2f2", "borderColor": "#000000", "child": … }
    private static Box ReadBox(TemplateNode n, TemplateScope s)
    {
        // "padding" sets all four sides; a side named on its own wins over it.
        double padding = n.Length("padding", 0);
        return new Box(ReadChild(n, "child", s))
        {
            Left = n.Length("left", padding),
            Top = n.Length("top", padding),
            Right = n.Length("right", padding),
            Bottom = n.Length("bottom", padding),
            Background = n.Color("background"),
            BorderColor = n.Color("borderColor"),
            BorderWidth = n.Length("borderWidth", 0.5),
            CornerRadius = n.Length("cornerRadius", 0),
            MinHeight = n.Length("minHeight", 0),
            VerticalAlign = n.Choice("verticalAlign", VAlign.Top, VAligns),
        };
    }

    private static void WriteBox(Box e, TemplateOutput w)
    {
        w.Begin("box");
        if (e.Left == e.Top && e.Left == e.Right && e.Left == e.Bottom) w.Number("padding", e.Left, 0);
        else
        {
            w.Number("left", e.Left, 0);
            w.Number("top", e.Top, 0);
            w.Number("right", e.Right, 0);
            w.Number("bottom", e.Bottom, 0);
        }
        w.Color("background", e.Background);
        w.Color("borderColor", e.BorderColor);
        w.Number("borderWidth", e.BorderWidth, 0.5);
        w.Number("cornerRadius", e.CornerRadius, 0);
        w.Number("minHeight", e.MinHeight, 0);
        w.Choice("verticalAlign", e.VerticalAlign, VAlign.Top, VAligns);
        w.Element("child", e.Child);
        w.End();
    }
}
