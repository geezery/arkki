using Arkki.Pdf;
using Arkki.Pdf.Layout;

namespace Arkki.Samples.Showcase;

/// <summary>
/// A conference programme on one A3 sheet: a timetable of four rooms whose sessions are cells over several rows and
/// columns, each in the colour of its theme.
/// </summary>
internal static class Programme
{
    private static readonly Color Ink = Color.FromHex("#14110F"), Paper = Color.FromHex("#FFFCF5"), Muted = Color.FromHex("#6B645C");
    private static readonly Dictionary<string, Color> Themes = new()
    {
        ["Design"] = Color.FromHex("#FF7A59"), ["Data"] = Color.FromHex("#3EC6A8"), ["Climate"] = Color.FromHex("#FFC83D"), ["Security"] = Color.FromHex("#8FB4FF"), ["Everyone"] = Color.FromHex("#E9E2D6"),
    };

    public static byte[] Build()
    {
        PdfDocument doc = Typeset.Document("Kide 2027, programme", "Kide Conference");
        var type = new Typeset(doc);
        var time = new TextStyle(type.Sans, 11, Bold: true, Ink: Ink);
        var name = new TextStyle(type.Sans, 11.5, Bold: true, Ink: Ink, LineHeight: 1.2) { Kerning = true };
        var who = new TextStyle(type.Sans, 9, Ink: Ink, LineHeight: 1.35);

        Element Talk(string theme, string title, string speaker, int rows = 1, int columns = 1)
        {
            // The colour alone would leave the theme unsaid to whoever does not see it.
            Element cell = new Column(new TextBlock(title, name), new TextBlock(theme == "Everyone" ? speaker : $"{speaker}  \u00B7  {theme}", who) { SpaceBefore = 3 }).Padding(5, 3, 5, 5).CellFill(Themes[theme], Paper, 3);
            if (rows > 1) cell = cell.SpanRows(rows);
            return columns > 1 ? cell.SpanColumns(columns) : cell;
        }
        Element Time(string at) => new TextBlock(at, time);

        var table = new Table([new TableColumn(Len.Pt(58)) { RowHeader = true }, new TableColumn(Len.Star()), new TableColumn(Len.Star()), new TableColumn(Len.Star()), new TableColumn(Len.Star())]) { CellPaddingX = 7, CellPaddingY = 6 };
        table.SetHeader(new RowStyle(Background: Ink, MinHeight: 30) { VerticalAlign = VAlign.Middle }, [new TextBlock("", time), .. new[] { "Great Hall", "Studio A", "Studio B", "Attic" }.Select(r => new TextBlock(r, time with { Ink = Paper }))]);
        RowStyle row = new(MinHeight: 76);
        table.AddRow(row, Time("9:00"), Talk("Everyone", "Opening: what ice remembers", "Prof. Maija Ruotsalainen, Polar Institute", columns: 4));
        table.AddRow(row, Time("10:00"), Talk("Design", "Type for tired eyes", "Jonas Ek, Letterform Lab"), Talk("Data", "Ten billion rows on a laptop", "Priya Raman, Tuuli DB", rows: 2), Talk("Climate", "Heating a town with a data centre", "Olli Harju, Town of Kuura"), Talk("Security", "Reading a phishing kit", "Sara Lind, Fence"));
        table.AddRow(row, Time("11:00"), Talk("Design", "Forms people finish", "Amal Hassan, Lomake Lab"), Talk("Climate", "What a kilo of steel costs the air", "Henrik Dahl, Nordstål"), Talk("Security", "Workshop: break into our coffee machine", "Bring a laptop. Room for 24, sign up at the desk.", rows: 3));
        table.AddRow(row, Time("12:00"), Talk("Everyone", "Lunch in the foyer: soup, rye bread and a long table", "Vegan and gluten-free at the window end", columns: 3));
        table.AddRow(row, Time("13:00"), Talk("Climate", "Panel: who pays for the quiet winter?", "Ruotsalainen, Harju, Dahl. Chair: Leena Mets", columns: 2), Talk("Data", "Maps that admit doubt", "Tomás Vidal, Cartoteca"));
        table.AddRow(row, Time("14:00"), Talk("Design", "Drawing for engravers", "Aino Salmela", rows: 2), Talk("Data", "Small models, honest answers", "Yuki Tanabe, Hoshi Labs"), Talk("Climate", "Peatlands from orbit", "Kaisa Moilanen, Polar Institute"), Talk("Security", "Passwords your grandmother keeps", "Per Nyström"));
        table.AddRow(row, Time("15:00"), Talk("Data", "Clinic: bring your slow query", "Tuuli DB team, no booking", columns: 2), Talk("Security", "Lightning talks", "Five minutes each, list at the door"));
        table.AddRow(row, Time("16:00"), Talk("Everyone", "Closing: the city after dark, with live piano", "The Ruska Trio and the lighting crew of the harbour stage", columns: 4));

        (double width, double height) = PageSize.Landscape(PageSize.A3);
        new FlowDocument
        {
            PageWidth = width, PageHeight = height, Margins = new Margins(48, 40, 48, 30),
            PageBackground = (c, _) =>
            {
                c.SetFillColor(Paper);
                c.FillRect(0, 0, width, height);
                // Ice crystals in the corner.
                foreach (var (x, y, r, color) in new[] { (1010.0, 70.0, 50.0, "Data"), (1092.0, 46.0, 34.0, "Climate"), (1122.0, 112.0, 22.0, "Design") })
                {
                    c.SetStrokeColor(Themes[color]);
                    c.SetLineWidth(r / 11);
                    c.SetLineCap(LineCap.Round);
                    for (int arm = 0; arm < 6; arm++)
                    {
                        double a = arm * Math.PI / 3, s = Math.Sin(a), k = -Math.Cos(a);
                        c.Line(x, y, x + r * s, y + r * k);
                        foreach (double side in new[] { -1.0, 1.0 })
                        {
                            double b = a + side * Math.PI / 4;
                            c.Line(x + r * 0.55 * s, y + r * 0.55 * k, x + r * (0.55 * s + 0.28 * Math.Sin(b)), y + r * (0.55 * k - 0.28 * Math.Cos(b)));
                        }
                    }
                }
            },
            Content = new Column(
                new TextBlock("Kide 2027", new TextStyle(type.Display, 60, Ink: Ink, LineHeight: 1) { Kerning = true }) { HeadingLevel = 1 },
                new Row { Spacing = 20, VerticalAlign = VAlign.Middle }
                    .Add(Len.Auto(), new TextBlock("Thursday 4 March, Cable Factory, Helsinki", new TextStyle(type.Sans, 14, Ink: Muted)))
                    .Add(Len.Star(), new Custom(16, (c, x, y, _) =>
                    {
                        foreach (var (theme, color) in Themes)
                        {
                            c.SetFillColor(color);
                            c.FillEllipse(x, y + 2, 12, 12);
                            c.SetFillColor(Ink);
                            c.Text(type.Sans.Regular, 10, x + 17, y + 11.5, theme, PdfTag.P);
                            x += 17 + type.Sans.Regular.Width(theme, 10) + 20;
                        }
                    }))
                    .Space(8, 18),
                table),
        }.RenderTo(doc);
        return doc.ToArray();
    }
}
