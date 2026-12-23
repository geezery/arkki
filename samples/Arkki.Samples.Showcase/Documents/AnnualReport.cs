using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Layout;

namespace Arkki.Samples.Showcase;

/// <summary>
/// An annual report: a drawn cover, contents with page numbers, chapters of text, key figures and charts, landscape
/// financial statements, bookmarks, and the figures attached as XML. PDF/UA-1 and PDF/A-3a at once, with compressed objects.
/// </summary>
internal static class AnnualReport
{
    private static readonly Color Navy = Color.FromHex("#0B2A3C"), Teal = Color.FromHex("#1F7A8C"), Coral = Color.FromHex("#D9623F"),
        Sand = Color.FromHex("#F3EDE2"), Mist = Color.FromHex("#C9D6DC"), Ink = Color.FromHex("#22303A"), Muted = Color.FromHex("#5B6670");
    private static readonly Margins Page = Margins.Mm(24, 16, 24, 14);

    private sealed record Line(string Text, string Note, decimal Now, decimal Before, bool Sum = false);

    private static readonly Line[] Income =
    [
        new("Electricity and heat sold", "2", 412_380, 371_904), new("Network services", "2", 118_265, 114_020), new("Other operating income", "3", 9_412, 7_885),
        new("Net sales", "", 540_057, 493_809, true),
        new("Fuels and purchased power", "4", -201_744, -209_317), new("Employee benefits", "5", -74_906, -70_112), new("Maintenance and services", "", -58_231, -55_490),
        new("Depreciation and impairment", "7", -69_818, -61_275), new("Operating profit", "", 135_358, 97_615, true),
        new("Financial income", "8", 3_906, 2_114), new("Financial expenses", "8", -21_480, -18_902), new("Profit before taxes", "", 117_784, 80_827, true),
        new("Income taxes", "9", -23_557, -16_165), new("Profit for the year", "", 94_227, 64_662, true),
    ];

    private static readonly Line[] Balance =
    [
        new("Wind and hydro power plants", "7", 1_204_610, 1_061_377), new("Networks", "7", 642_118, 630_094), new("Goodwill and other intangibles", "10", 84_902, 86_540),
        new("Shares and other investments", "11", 41_006, 38_812), new("Non-current assets", "", 1_972_636, 1_816_823, true),
        new("Inventories", "", 27_419, 33_705), new("Trade and other receivables", "12", 96_880, 91_204), new("Cash and cash equivalents", "13", 118_334, 74_092),
        new("Current assets", "", 242_633, 199_001, true), new("Total assets", "", 2_215_269, 2_015_824, true),
        new("Equity", "14", 921_740, 859_113), new("Interest-bearing debt", "15", 988_315, 871_200), new("Deferred tax", "9", 142_908, 131_077),
        new("Trade and other payables", "16", 162_306, 154_434), new("Total equity and liabilities", "", 2_215_269, 2_015_824, true),
    ];

    public static byte[] Build() => Document().ToArray();

    public static PdfDocument Document()
    {
        PdfDocument doc = Typeset.Document("Annual Report 2026", "Nordvik Energy");
        doc.PdfUA1 = true;
        doc.PdfA = PdfAProfile.A3a;
        doc.CompressObjects = true;
        doc.Info.Subject = "Financial year 1 January to 31 December 2026";
        doc.Info.Keywords = "annual report, wind power, hydro power";
        var type = new Typeset(doc);
        var s = new Styles(type);

        (string Title, string Lead, FlowDocument Flow)[] chapters =
        [
            ("Letter from the chief executive", "A year of building", Chapter(s, Letter(s))),
            ("The year in figures", "Growth paid for by our own cash flow", Chapter(s, Figures(s))),
            ("Our strategy to 2032", "Three choices and what they cost", Chapter(s, Strategy(s))),
            ("Financial statements", "Income statement and balance sheet, thousands of euros", Statements(s)),
        ];
        // Each chapter starts a page, so the contents can be written before the chapters are drawn.
        int page = 3;
        var starts = new List<int>();
        foreach (var chapter in chapters)
        {
            starts.Add(page);
            page += chapter.Flow.Measure().PageCount;
        }
        FlowDocument.RenderAll(doc, [Cover(s), Contents(s, [.. chapters.Select((c, i) => (c.Title, c.Lead, starts[i]))]), .. chapters.Select(c => c.Flow), Back(s)]);

        doc.Outline.Add("Contents", doc.Pages[1]);
        for (int i = 0; i < chapters.Length; i++)
        {
            PdfBookmark mark = doc.Outline.Add(chapters[i].Title, doc.Pages[starts[i] - 1]);
            if (i != 3) continue;
            mark.Open = true;
            mark.Add("Income statement", doc.Pages[starts[i] - 1]);
            mark.Add("Balance sheet", doc.Pages[starts[i]]);
        }
        PdfAttachment data = doc.Attach("statements-2026.xml", Xml(), "text/xml", "The income statement and the balance sheet as data");
        data.Relationship = PdfAttachmentRelationship.Data;
        return doc;
    }

    private sealed class Styles(Typeset type)
    {
        public Typeset Type { get; } = type;
        public TextStyle Body { get; } = new(type.Serif, 10.5, Ink: Ink, LineHeight: 1.45) { Kerning = true, Ligatures = true };
        public TextStyle Title { get; } = new(type.Display, 30, Ink: Navy, LineHeight: 1.1) { Kerning = true };
        public TextStyle Lead { get; } = new(type.Serif, 14, Ink: Teal, LineHeight: 1.35, Italic: true) { Kerning = true };
        public TextStyle Heading { get; } = new(type.Sans, 11.5, Bold: true, Ink: Navy);
        public TextStyle Small { get; } = new(type.Sans, 7.5, Ink: Muted);
        public TextStyle Figure { get; } = new(type.Sans, 9, Ink: Ink);
    }

    private static FlowDocument Cover(Styles s) => new()
    {
        Margins = Margins.Mm(24, 34, 24, 20),
        PageBackground = (c, _) =>
        {
            Shapes.Landscape(c, 0, 0, c.Page.Width, c.Page.Height, Navy, Color.FromHex("#E9B384"), Color.FromHex("#071B27"));
            // Wind turbines on the ridge.
            foreach (var (x, y, h, turn) in new[] { (330.0, 566.0, 158.0, 0.03), (412.0, 575.0, 112.0, 0.11), (466.0, 580.0, 78.0, 0.21) })
            {
                c.SetFillColor(Color.White);
                c.FillPolygon((x - h * 0.012, y - h), (x + h * 0.012, y - h), (x + h * 0.022, y), (x - h * 0.022, y));
                for (int blade = 0; blade < 3; blade++)
                {
                    double a = (turn + blade / 3.0) * 2 * Math.PI, dx = Math.Sin(a), dy = -Math.Cos(a), r = h * 0.52;
                    c.FillPolygon((x, y - h), (x + dx * r * 0.25 - dy * h * 0.02, y - h + dy * r * 0.25 + dx * h * 0.02), (x + dx * r, y - h + dy * r));
                }
                c.FillEllipse(x - h * 0.02, y - h * 1.02, h * 0.04, h * 0.04);
            }
        },
        Content = new Column(
            new TextBlock("NORDVIK ENERGY", new TextStyle(s.Type.Sans, 10, Bold: true, Ink: Color.White)),
            new TextBlock("Annual\nReport", new TextStyle(s.Type.Display, 72, Ink: Color.White, LineHeight: 0.98) { Kerning = true }) { HeadingLevel = 1, SpaceBefore = 40 },
            new TextBlock("2026", new TextStyle(s.Type.Display, 40, Ink: Color.FromHex("#E9B384"))) { SpaceBefore = 8 }),
    };

    private static FlowDocument Contents(Styles s, (string Title, string Lead, int Page)[] chapters)
    {
        var list = new Column();
        // The number stands at a tab stop at the right edge, with a leader of dots.
        TabStop[] stops = [new TabStop(PageSize.A4.Width - Page.Left - Page.Right, TabAlign.Right, " .")];
        foreach (var chapter in chapters)
        {
            list.Add(new TextBlock($"{chapter.Title}\t{chapter.Page}", new TextStyle(s.Type.Sans, 13, Bold: true, Ink: Navy)) { TabStops = stops, SpaceBefore = 22 });
            list.Add(new TextBlock(chapter.Lead, s.Body with { Italic = true, Ink = Muted }));
        }
        return Chapter(s, new Column(
            new TextBlock("Contents", s.Title) { HeadingLevel = 1 }, list,
            new Column(
                new TextBlock("About this report", s.Heading) { HeadingLevel = 2 },
                new TextBlock("The report covers the group\u2019s operations in Finland, Sweden and Norway. The financial statements are prepared under IFRS. Figures are in thousands of euros and rounded one by one, so a sum may differ from its parts by one. The statements are attached to this file as XML.", s.Body with { Size = 9.5 }) { SpaceBefore = 4 })
                .Padding(16).Background(Sand, 6).Space(46)));
    }

    private static Element Opening(Styles s, string title, string lead) => new Column(
        new TextBlock(title, s.Title) { HeadingLevel = 1 },
        new TextBlock(lead, s.Lead) { SpaceBefore = 10, SpaceAfter = 18 }).KeepWithNext();

    private static Column Letter(Styles s)
    {
        TextBlock Text(string text) => new(text, s.Body, HAlign.Justify) { SpaceAfter = 9, MinLinesAtBreak = 2 };
        return new Column(
            Opening(s, "Letter from the chief executive", "We built more in 2026 than in the three years before it, and we did it while prices fell."),
            Text("Dear shareholder, when the ice left the Gulf of Bothnia in April, the first of forty-two turbines at Halsön was already standing. By November all of them were turning. It is the largest thing this company has made since the dams of the nineteen-fifties, and it came in four per cent under its budget."),
            Text("Our customers noticed something else. The price of electricity in our area was on average eighteen per cent lower than a year earlier, and still our net sales grew, because we sold a good deal more of it. That is the bargain we want to make: volume that is ours, clean and predictable, in place of margins that depend on a cold February."),
            new Row { Spacing = 18 }
                .Add(Len.Pt(3), new Custom(74, (c, x, y, w) => { c.SetFillColor(Coral); c.FillRect(x, y, w, 74); }))
                .Add(Len.Star(), new TextBlock("\u201CA kilowatt-hour we do not have to buy is the only one whose price we know ten years ahead.\u201D", new TextStyle(s.Type.Display, 19, Ink: Navy, LineHeight: 1.25)))
                .Space(12, 20).KeepTogether(),
            Text("Not everything went well. The overhaul of the Laukka hydro plant took eleven weeks longer than planned, and we bought replacement power in the most expensive month of the year. We have since changed how we contract such work: one supplier answers for the whole, and is paid when the water runs again."),
            Text("People make this company. Four hundred and twelve of us worked a combined 690,000 hours in 2026 with two lost-time injuries. Two is a low number and still two too many. Every one of our sites now stops for an hour on the first Monday of the month to talk about what nearly went wrong."),
            Text("The Board proposes a dividend of \u20AC0.62 per share. It is covered twice by the profit for the year and leaves us with the means to finish Halsön\u2019s second phase without new shares."),
            Text("Thank you for your trust. We intend to keep earning it."),
            new Custom(42, (c, x, y, _) =>
            {
                c.Save();
                c.SetStrokeColor(Navy);
                c.SetLineWidth(1.4);
                c.SetLineCap(LineCap.Round);
                Shapes.Smooth(c, [(x, y + 30), (x + 10, y + 6), (x + 16, y + 32), (x + 28, y + 12), (x + 34, y + 28), (x + 46, y + 20), (x + 56, y + 27), (x + 70, y + 8), (x + 74, y + 30), (x + 92, y + 18), (x + 130, y + 24)]);
                c.Stroke();
                c.Restore();
            }),
            new TextBlock([new TextSpan("Ingrid Aalto-Berg\n", s.Heading), new TextSpan("Chief Executive Officer", s.Small)]));
    }

    private static Element Tile(Styles s, string value, string unit, string text, Color back, Color ink) => new Column(
        new TextBlock([new TextSpan(value, new TextStyle(s.Type.Display, 27, Ink: ink)), new TextSpan(" " + unit, new TextStyle(s.Type.Sans, 9, Bold: true, Ink: ink))]),
        new TextBlock(text, new TextStyle(s.Type.Sans, 8, Ink: ink, LineHeight: 1.3)) { SpaceBefore = 3 })
        .Padding(12, 10, 10, 12).Background(back, 5).MinHeight(82);

    private static Column Figures(Styles s) => new(
        Opening(s, "The year in figures", "Investments of \u20AC213 million, two thirds of them paid from the year\u2019s own cash flow."),
        new Row { Spacing = 10 }
            .Add(Len.Star(), Tile(s, "540.1", "M\u20AC", "Net sales, up 9.4 % from 2025", Navy, Color.White))
            .Add(Len.Star(), Tile(s, "25.1", "%", "Operating margin, 19.8 % a year earlier", Teal, Color.White))
            .Add(Len.Star(), Tile(s, "6.8", "TWh", "Electricity generated, a new record", Sand, Navy))
            .Add(Len.Star(), Tile(s, "11", "g/kWh", "Carbon dioxide for each kilowatt-hour", Mist, Navy)),
        new TextBlock("Net sales and operating profit", s.Heading) { HeadingLevel = 2, SpaceBefore = 16, SpaceAfter = 6 }.KeepWithNext(),
        Charts.Columns(s.Type.Sans, 138, "Column chart, millions of euros. Net sales grew from 402 in 2022 to 540 in 2026, operating profit from 61 to 135.",
            ["2022", "2023", "2024", "2025", "2026"],
            [("Net sales, M\u20AC", Navy, [402, 455, 471, 494, 540]), ("Operating profit, M\u20AC", Coral, [61, 88, 92, 98, 135])], 600),
        new Row { Spacing = 26 }
            .Add(Len.Star(1.15), new Column(
                new TextBlock("Where the power came from", s.Heading) { HeadingLevel = 2, SpaceAfter = 10 },
                Charts.Ring(s.Type.Sans, 112, "Ring chart of generation: wind 47 %, hydro 38 %, biomass 11 %, bought peak power 4 %.", "6.8 TWh", "generated",
                    [("Wind", 0.47, Teal), ("Hydro", 0.38, Navy), ("Biomass", 0.11, Coral), ("Peak power", 0.04, Mist)])))
            .Add(Len.Star(), new Column(
                new TextBlock("What moved the result", s.Heading) { HeadingLevel = 2, SpaceAfter = 6 },
                new ListBlock(s.Figure, ListMarker.Dash, 12) { Spacing = 5 }
                    .Add("Halsön added 0.9 TWh from June onwards.")
                    .Add("Fuel costs fell by \u20AC7.6 million as biomass gave way to wind.")
                    .Add(new TextBlock([new TextSpan("The Laukka overhaul cost \u20AC5.1 million in bought power", s.Figure), new TextSpan("1", s.Figure with { Position = TextPosition.Superscript }), new TextSpan(".", s.Figure)]))
                    .Add("Depreciation grew with the new turbines.")))
            .Space(14).KeepTogether(),
        new TextBlock("Emissions against our target", s.Heading) { HeadingLevel = 2, SpaceBefore = 14, SpaceAfter = 6 }.KeepWithNext(),
        Charts.Lines(s.Type.Sans, 122, "Line chart, grams of carbon dioxide for each kilowatt-hour. The result fell from 64 in 2018 to 11 in 2026 and has been below the target since 2023.",
            ["2018", "2020", "2022", "2024", "2026"],
            [("Emissions, g/kWh", Teal, [64, 58, 51, 43, 34, 27, 21, 15, 11]), ("Target", Coral, [64, 57, 50, 43, 37, 31, 25, 19, 14])], 80),
        new TextBlock([new TextSpan("1", s.Small with { Position = TextPosition.Superscript }), new TextSpan(" Compared with the plant\u2019s average output in the same weeks of 2021 to 2025.", s.Small)]) { SpaceBefore = 8 });

    private static Column Strategy(Styles s)
    {
        Element Choice(string number, string title, string text, string cost) => new Row { Spacing = 14 }
            .Add(Len.Pt(46), new TextBlock(number, new TextStyle(s.Type.Display, 46, Ink: Coral, LineHeight: 0.95)))
            .Add(Len.Star(), new Column(
                new TextBlock(title, s.Heading) { HeadingLevel = 2 },
                new TextBlock(text, s.Body, HAlign.Left) { SpaceBefore = 3 },
                new TextBlock(cost, s.Small with { Bold = true, Ink = Teal }) { SpaceBefore = 5 }))
            .Space(0, 18).KeepTogether();
        var plan = new Table([new TableColumn(Len.Star(1.6)) { RowHeader = true }, new TableColumn(Len.Star(), HAlign.Right), new TableColumn(Len.Star(), HAlign.Right), new TableColumn(Len.Star(), HAlign.Right)])
            { HeaderBackground = Navy, RowRule = Mist, CellPaddingX = 8, CellPaddingY = 5 };
        plan.SetHeader(s.Figure with { Bold = true, Ink = Color.White }, "Goal", "2026", "2029", "2032");
        foreach (string[] row in new string[][] { ["Own renewable generation, TWh", "5.8", "8.5", "11.0"], ["Return on capital employed, %", "7.1", "8.5", "10.0"], ["Net debt / EBITDA", "4.2", "3.8", "3.0"], ["Emissions, g/kWh", "11", "6", "0"] })
            plan.AddRow(s.Figure, row);
        return new Column(
            Opening(s, "Our strategy to 2032", "We will be the energy company of the Gulf of Bothnia, and of nowhere else."),
            Choice("1", "Build where we already have lines", "Every new plant within forty kilometres of our own grid saves a quarter of the cost of connecting it. Halsön\u2019s second phase and two inland sites meet that rule; eleven others we have looked at do not.", "\u20AC480 million, 2027 to 2030"),
            Choice("2", "Store the wind", "Water is the cheapest battery there is. Pumps at Laukka and Storfors let us keep a windy night\u2019s power for the next afternoon, and earn on the difference.", "\u20AC95 million, 2028"),
            Choice("3", "Sell heat from what others waste", "A data centre in Vaasa and a paper mill in Umeå give off enough heat for nineteen thousand homes. We have the pipes in the ground already.", "\u20AC60 million, 2027 to 2029"),
            new TextBlock("How we will measure it", s.Heading) { HeadingLevel = 2, SpaceBefore = 8, SpaceAfter = 8 }.KeepWithNext(),
            plan.KeepTogether());
    }

    private static FlowDocument Statements(Styles s) => new()
    {
        PageWidth = PageSize.A4.Height, PageHeight = PageSize.A4.Width, Margins = Page, HeaderGap = 14,
        Header = Running(s), Footer = Folio(s),
        Content = new Column(
            new TextBlock("Financial statements", s.Title with { Size = 24 }) { HeadingLevel = 1, SpaceAfter = 6 },
            new TextBlock("Income statement", s.Heading) { HeadingLevel = 2, SpaceAfter = 6 }, Statement(s, Income),
            new PageBreak(),
            new TextBlock("Balance sheet", s.Heading) { HeadingLevel = 2, SpaceAfter = 6 }, Statement(s, Balance)),
    };

    private static Table Statement(Styles s, Line[] lines)
    {
        var table = new Table([new TableColumn(Len.Star()) { RowHeader = true }, new TableColumn(Len.Pt(44), HAlign.Center), new TableColumn(Len.Pt(92), HAlign.Right), new TableColumn(Len.Pt(92), HAlign.Right), new TableColumn(Len.Pt(76), HAlign.Right)])
            { HeaderRule = Navy, CellPaddingX = 6, CellPaddingY = 4.4, RowRule = Color.FromHex("#E4E9EC") };
        table.SetHeader(s.Small with { Bold = true, Ink = Navy, Size = 8.5 }, "Thousands of euros", "Note", "2026", "2025", "Change, %");
        foreach (Line line in lines)
        {
            TextStyle style = s.Figure with { Bold = line.Sum, Ink = line.Sum ? Navy : Ink };
            decimal change = Math.Round((line.Now - line.Before) / Math.Abs(line.Before) * 100, 1);
            table.AddRow(line.Sum ? new RowStyle(Background: Sand, RuleAbove: Navy) : null,
                new TextBlock(line.Text, style), new TextBlock(line.Note, s.Small, HAlign.Center),
                new TextBlock(Typeset.Accounting(line.Now), style, HAlign.Right), new TextBlock(Typeset.Accounting(line.Before), style with { Bold = false }, HAlign.Right),
                new TextBlock((change > 0 ? "+" : "") + Typeset.Number(change, 1), style with { Bold = false, Ink = change < 0 ? Coral : Teal }, HAlign.Right));
        }
        return table;
    }

    private static Func<PageContext, Element?> Running(Styles s) => _ => new TextBlock("Nordvik Energy  \u00B7  Annual Report 2026", s.Small);
    private static Func<PageContext, Element?> Folio(Styles s) => p => new TextBlock($"{p.PageNumber}", s.Small with { Bold = true, Ink = Navy, Size = 9 }, HAlign.Right);

    private static FlowDocument Chapter(Styles s, Element content) => new() { Margins = Page, HeaderGap = 30, FooterGap = 12, Header = Running(s), Footer = Folio(s), Content = content };

    private static FlowDocument Back(Styles s) => new()
    {
        Margins = Margins.Mm(24, 200, 24, 20),
        PageBackground = (c, _) => { c.SetFillColor(Navy); c.FillRect(0, 0, c.Page.Width, c.Page.Height); c.SetFillColor(Teal); Shapes.Ring(c, 420, 230, 190, 150, 0.1, 0.62, Teal); Shapes.Ring(c, 420, 230, 135, 118, 0.4, 1.05, Coral); },
        Content = new Column(
            new TextBlock("Nordvik Energy", new TextStyle(s.Type.Display, 24, Ink: Color.White)),
            new TextBlock([
                new TextSpan("Satamakatu 14, 65100 Vaasa, Finland\n", s.Figure with { Ink = Mist }),
                new TextSpan("nordvik.example/investors", s.Figure with { Ink = Color.White, Underline = true }) { Link = new Uri("https://nordvik.example/investors"), LinkDescription = "Investor pages of Nordvik Energy" },
            ]) { SpaceBefore = 8 }),
    };

    private static byte[] Xml()
    {
        var xml = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<statements year=\"2026\" unit=\"EUR 1000\">\n");
        foreach (var (name, lines) in new[] { ("income", Income), ("balance", Balance) })
            foreach (Line line in lines)
                xml.Append(System.Globalization.CultureInfo.InvariantCulture, $"  <line statement=\"{name}\" name=\"{line.Text}\" current=\"{line.Now}\" previous=\"{line.Before}\"/>\n");
        return Encoding.UTF8.GetBytes(xml.Append("</statements>\n").ToString());
    }
}
