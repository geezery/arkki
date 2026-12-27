using Arkki.Pdf;
using Arkki.Pdf.Layout;

namespace Arkki.Samples.Showcase;

/// <summary>
/// An engineering sheet: a flange in two views drawn to scale with hatching, centre lines and dimensions, a pressure chart, a parts
/// list, and a title block in the corner. A3, condensed OpenType type embedded as a subset.
/// </summary>
internal static class Datasheet
{
    private static readonly Color Ink = Color.FromHex("#101820"), Thin = Color.FromHex("#46545F"), Blue = Color.FromHex("#0067A5"), Red = Color.FromHex("#C2362B"), Fill = Color.FromHex("#E8EEF2");

    public static byte[] Build()
    {
        PdfDocument doc = Typeset.Document("Flange DN 80, PN 40", "Rautio Engineering");
        doc.SubsetCffFonts = true; // the default, said aloud: only the glyphs that are drawn go into the file
        var type = new Typeset(doc);
        (double width, double height) = PageSize.Landscape(PageSize.A3);
        PdfCanvas c = doc.AddPage(width, height).Canvas;
        // The frame and its zone marks are for the eye that looks for a detail: said aloud, they would be sixteen numbers and twelve letters.
        c.Artifact(() => Frame(c, type, width, height));
        c.Tag(PdfTag.Figure, "The flange from the front: outer diameter 200 mm, bore 82.5 mm, eight holes of 18 mm on a circle of 160 mm.", () => Front(c, type, 296, 326));
        c.Tag(PdfTag.Figure, "Section A-A: 58 mm long with a plate of 21 mm and a neck that narrows from 112 mm to the pipe.", () => Section(c, type, 588, 326));

        Notes(doc, type);
        return doc.ToArray();
    }

    private static void Frame(PdfCanvas c, Typeset type, double w, double h)
    {
        c.SetStrokeColor(Ink);
        c.SetLineWidth(1.4);
        c.StrokeRect(28, 28, w - 56, h - 56);
        c.SetLineWidth(0.4);
        c.StrokeRect(14, 14, w - 28, h - 28);
        // Zones along the edges, for finding a detail by letter and number.
        c.SetFillColor(Thin);
        for (int i = 0; i < 8; i++)
        {
            double x = 28 + (w - 56) * (i + 0.5) / 8, edge = 28 + (w - 56) * i / 8;
            foreach (double y in new[] { 24.0, h - 18 }) c.TextCentered(type.Condensed.Regular, 7.5, x, y, $"{i + 1}");
            if (i > 0) { c.Line(edge, 14, edge, 28); c.Line(edge, h - 28, edge, h - 14); }
        }
        for (int i = 0; i < 6; i++)
        {
            double y = 28 + (h - 56) * (i + 0.5) / 6, edge = 28 + (h - 56) * i / 6;
            foreach (double x in new[] { 21.0, w - 21 }) c.TextCentered(type.Condensed.Regular, 7.5, x, y, $"{(char)('A' + i)}");
            if (i > 0) { c.Line(14, edge, 28, edge); c.Line(w - 28, edge, w - 14, edge); }
        }
    }

    /// <summary>The flange from the front; S is points to the millimetre of the part.</summary>
    private static void Front(PdfCanvas c, Typeset type, double cx, double cy)
    {
        const double S = 2.2677;
        c.SetFillColor(Fill);
        c.FillEllipse(cx - 100 * S, cy - 100 * S, 200 * S, 200 * S);
        c.SetFillColor(Color.White);
        c.FillEllipse(cx - 41 * S, cy - 41 * S, 82 * S, 82 * S);
        c.SetStrokeColor(Ink);
        c.SetLineWidth(1.4);
        foreach (double r in new[] { 100.0, 41 }) c.StrokeEllipse(cx - r * S, cy - r * S, 2 * r * S, 2 * r * S);
        c.SetLineWidth(0.7);
        c.StrokeEllipse(cx - 69 * S, cy - 69 * S, 138 * S, 138 * S);
        for (int i = 0; i < 8; i++)
        {
            double a = (i + 0.5) * Math.PI / 4, x = cx + 80 * S * Math.Sin(a), y = cy - 80 * S * Math.Cos(a);
            c.SetFillColor(Color.White);
            c.FillEllipse(x - 9 * S, y - 9 * S, 18 * S, 18 * S);
            c.SetLineWidth(1.4);
            c.SetStrokeColor(Ink);
            c.StrokeEllipse(x - 9 * S, y - 9 * S, 18 * S, 18 * S);
            Centre(c, x - 13 * S, y, x + 13 * S, y);
            Centre(c, x, y - 13 * S, x, y + 13 * S);
        }
        Centre(c, cx - 110 * S, cy, cx + 110 * S, cy);
        Centre(c, cx, cy - 110 * S, cx, cy + 110 * S);
        c.Save();
        c.SetStrokeColor(Thin);
        c.SetLineWidth(0.5);
        c.SetDash(10, 3, 2, 3);
        c.StrokeEllipse(cx - 80 * S, cy - 80 * S, 160 * S, 160 * S);
        c.Restore();
        // Section marks.
        c.SetFillColor(Red);
        c.Text(type.Condensed.Bold, 14, cx + 6, cy - 110 * S - 4, "A");
        c.Text(type.Condensed.Bold, 14, cx + 6, cy + 110 * S + 10, "A");
        Leader(c, type, cx + 80 * S * Math.Sin(Math.PI / 8) + 5, cy - 80 * S * Math.Cos(Math.PI / 8) - 16, cx + 140, cy - 246, "8 \u00D7 \u00D818 H12");
        Leader(c, type, cx - 80 * S * Math.Cos(Math.PI / 4), cy + 80 * S * Math.Sin(Math.PI / 4), cx - 206, cy + 238, "\u00D8160 \u00B1 0.2");
    }

    /// <summary>The cut through the middle: cut metal is hatched.</summary>
    private static void Section(PdfCanvas c, Typeset type, double x, double cy)
    {
        const double S = 2.2677;
        foreach (int side in new[] { -1, 1 })
        {
            // Half of the section as an outline: plate, raised face and neck.
            (double X, double Y)[] half = [(0, 41), (0, 69), (3, 69), (3, 100), (24, 100), (24, 56), (40, 47), (58, 44.5), (58, 41)];
            var p = half.Select(q => (x + q.X * S, cy + side * q.Y * S)).ToArray();
            c.SetFillColor(Fill);
            c.FillPolygon(p);
            c.SetStrokeColor(Thin);
            c.SetLineWidth(0.4);
            Hatch(c, p);
            c.SetStrokeColor(Ink);
            c.SetLineWidth(1.4);
            c.SetLineJoin(LineJoin.Round);
            c.StrokePolygon(p);
            c.SetFillColor(Color.White);
            c.FillRect(x + 2, cy + side * 80 * S - 9 * S, 24 * S + 1, 18 * S);
            c.SetLineWidth(1.4);
            c.Line(x + 3 * S, cy + side * 80 * S - 9 * S, x + 24 * S, cy + side * 80 * S - 9 * S);
            c.Line(x + 3 * S, cy + side * 80 * S + 9 * S, x + 24 * S, cy + side * 80 * S + 9 * S);
            c.Line(x + 3 * S, cy + side * 80 * S - 9 * S, x + 3 * S, cy + side * 80 * S + 9 * S);
            c.Line(x + 24 * S, cy + side * 80 * S - 9 * S, x + 24 * S, cy + side * 80 * S + 9 * S);
            Centre(c, x - 8, cy + side * 80 * S, x + 24 * S + 10, cy + side * 80 * S);
        }
        c.SetLineWidth(1);
        c.Line(x, cy - 41 * S, x, cy + 41 * S);
        c.Line(x + 58 * S, cy - 41 * S, x + 58 * S, cy + 41 * S);
        Centre(c, x - 20, cy, x + 58 * S + 24, cy);
        c.SetFillColor(Red);
        c.TextCentered(type.Condensed.Bold, 13, x + 29 * S, cy - 100 * S - 40, "A \u2013 A");
        Dimension(c, type, x, x + 58 * S, cy + 100 * S + 26, "58");
        Dimension(c, type, x + 3 * S, x + 24 * S, cy - 100 * S - 14, "21");
        Upright(c, type, x + 58 * S + 34, cy - 41 * S, cy + 41 * S, "\u00D882.5");
        Upright(c, type, x + 58 * S + 62, cy - 56 * S, cy + 56 * S, "\u00D8112");
        Upright(c, type, x + 58 * S + 90, cy - 100 * S, cy + 100 * S, "\u00D8200");
    }

    /// <summary>Slanting lines, each drawn between the places where it crosses the outline.</summary>
    private static void Hatch(PdfCanvas c, (double X, double Y)[] outline)
    {
        // Along one line x + y stays the same.
        for (double at = outline.Min(p => p.X + p.Y); at < outline.Max(p => p.X + p.Y); at += 7)
        {
            var crossings = new List<double>();
            for (int i = 0; i < outline.Length; i++)
            {
                var (a, b) = (outline[i], outline[(i + 1) % outline.Length]);
                double from = a.X + a.Y - at, to = b.X + b.Y - at;
                if (from < 0 != to < 0) crossings.Add(a.X + (b.X - a.X) * from / (from - to));
            }
            crossings.Sort();
            for (int i = 0; i + 1 < crossings.Count; i += 2) c.Line(crossings[i], at - crossings[i], crossings[i + 1], at - crossings[i + 1]);
        }
    }

    private static void Centre(PdfCanvas c, double x1, double y1, double x2, double y2)
    {
        c.Save();
        c.SetStrokeColor(Thin);
        c.SetLineWidth(0.45);
        c.SetDash(12, 3, 2, 3);
        c.Line(x1, y1, x2, y2);
        c.Restore();
    }

    private static void Dimension(PdfCanvas c, Typeset type, double x1, double x2, double y, string text)
    {
        Style(c);
        c.Line(x1, y - 18, x1, y + 4);
        c.Line(x2, y - 18, x2, y + 4);
        c.Line(x1, y, x2, y);
        c.FillPolygon((x1, y), (x1 + 7, y - 2), (x1 + 7, y + 2));
        c.FillPolygon((x2, y), (x2 - 7, y - 2), (x2 - 7, y + 2));
        c.TextCentered(type.Condensed.Regular, 10, (x1 + x2) / 2, y - 4, text);
    }

    private static void Upright(PdfCanvas c, Typeset type, double x, double y1, double y2, string text)
    {
        Style(c);
        c.Line(x - 24, y1, x + 4, y1);
        c.Line(x - 24, y2, x + 4, y2);
        c.Line(x, y1, x, y2);
        c.FillPolygon((x, y1), (x - 2, y1 + 7), (x + 2, y1 + 7));
        c.FillPolygon((x, y2), (x - 2, y2 - 7), (x + 2, y2 - 7));
        c.TextRotated(type.Condensed.Regular, 10, x - 4, (y1 + y2) / 2 + type.Condensed.Regular.Width(text, 10) / 2 + 22, 90, text);
    }

    private static void Leader(PdfCanvas c, Typeset type, double x, double y, double tx, double ty, string text)
    {
        Style(c);
        double wide = type.Condensed.Regular.Width(text, 10), end = tx > x ? tx + wide + 6 : tx - wide - 6;
        c.Line(x, y, tx, ty);
        c.Line(tx, ty, end, ty);
        c.FillEllipse(x - 1.6, y - 1.6, 3.2, 3.2);
        c.Text(type.Condensed.Regular, 10, Math.Min(tx, end) + 3, ty - 4, text);
    }

    private static void Style(PdfCanvas c)
    {
        c.SetStrokeColor(Blue);
        c.SetFillColor(Blue);
        c.SetLineWidth(0.5);
        c.SetDash();
    }

    private static void Notes(PdfDocument doc, Typeset type)
    {
        var cell = new TextStyle(type.Condensed, 9.5, Ink: Ink);
        var bold = cell with { Bold = true };
        var small = new TextStyle(type.Condensed, 7.5, Ink: Thin);
        Table Grid(params TableColumn[] columns) => new(columns) { CellPaddingX = 6, CellPaddingY = 3.6, RowRule = Fill, HeaderRule = Ink };

        var parts = Grid(new(Len.Pt(24)), new(Len.Star()) { RowHeader = true }, new(Len.Auto()), new(Len.Pt(30), HAlign.Right), new(Len.Pt(48), HAlign.Right));
        parts.SetHeader(bold, "No", "Part", "Material", "Pcs", "kg");
        (parts.Caption, parts.CaptionGap) = (new TextBlock("Parts of the joint", bold), 3);
        parts.Summary = "The parts of the flanged joint, a row for each: its number in the drawing, its name, its material, how many, and its weight in kilograms.";
        parts.AddRow(cell, "1", "Weld neck flange DN 80", "P250GH", "1", "7.4").AddRow(cell, "2", "Gasket 142 x 89 x 2", "Graphite", "1", "0.04").AddRow(cell, "3", "Hexagon bolt M16 x 70", "5.6", "8", "1.2").AddRow(cell, "4", "Hexagon nut M16", "5", "8", "0.3");

        var title = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Star()), new TableColumn(Len.Star()), new TableColumn(Len.Star())]) { CellPaddingX = 7, CellPaddingY = 5 };
        Element Box(string name, string value, int columns = 1, double size = 10.5)
        {
            Element e = new Column(new TextBlock(name, small), new TextBlock(value, bold with { Size = size })).CellFill(null, Ink, 0.7);
            return columns > 1 ? e.SpanColumns(columns) : e;
        }
        title.AddRow(Box("Title", "Weld neck flange DN 80, PN 40", 3, 17), Box("Sheet", "1 / 1"));
        title.AddRow(Box("Drawn", "J. Rautio"), Box("Checked", "S. Kallio"), Box("Date", "2027-03-01"), Box("Scale", "1 : 1.25"));
        title.AddRow(Box("Material", "P250GH, EN 10222-2", 2), Box("Standard", "EN 1092-1"), Box("Revision", "C"));
        title.AddRow(Box("Drawing number", "RE-2201-080-40", 3, 15), Box("Mass", "7.4 kg"));

        // Elements of the layout, each drawn at its own place on the sheet.
        PdfCanvas c = doc.Pages[0].Canvas;
        double right = c.Page.Width - 28, corner = c.Page.Height - 28;
        new Column(
            new TextBlock("Weld neck flange DN 80, PN 40: notes", bold with { Size = 13, Ink = Blue }) { HeadingLevel = 1 },
            new ListBlock(cell, ListMarker.Number, 16) { Spacing = 3 }
                .Add("Dimensions in millimetres, general tolerances ISO 2768-mK.").Add("Sealing face Ra 3.2 to 12.5, turned.").Add("Edges broken 0.5 \u00D7 45\u00B0.")
                .Add(new Column(new TextBlock("Before delivery:", cell), new ListBlock(cell, ListMarker.LowerLetter, 18) { Spacing = 2 }.Add("Hydrostatic test at 60 bar, 10 min.").Add("Certificate EN 10204 3.1 with each lot."))),
            new TextBlock("Allowed pressure by temperature", bold with { Size = 13, Ink = Blue }) { HeadingLevel = 2, SpaceBefore = 18, SpaceAfter = 6 },
            Charts.Lines(type.Condensed, 178, "Allowed pressure in bar. PN 40: 40 at 20 degrees, 37.1 at 100, 33.3 at 200, 27.6 at 300 and 23.8 at 400. PN 25 for comparison: 25 falling to 14.8.", ["20", "100", "200", "300", "400 \u00B0C"], [("PN 40, bar", Blue, [40, 37.1, 33.3, 27.6, 23.8]), ("PN 25 for comparison", Red, [25, 23.2, 20.8, 17.2, 14.8])], 48))
            .DrawOn(c, right - 330, 48, 310);
        const double Wide = 420, Title = 152, Parts = 92;
        title.DrawOn(c, right - Wide, corner - Title, Wide);
        parts.DrawOn(c, right - Wide, corner - Title - Parts - 12, Wide);
    }
}
