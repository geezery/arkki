using Arkki.Pdf;
using Arkki.Pdf.Layout;

namespace Arkki.Samples.Showcase;

/// <summary>
/// An investment portfolio report: tables of holdings in groups with subtotals, amounts lined up on the decimal point, small charts inside
/// cells, striped transactions over several pages with the balance carried forward from page to page. PDF/A-2u.
/// </summary>
internal static class PortfolioReport
{
    private static readonly Color Ink = Color.FromHex("#20242C"), Green = Color.FromHex("#14594A"), Mint = Color.FromHex("#7FB8A4"), Gold = Color.FromHex("#C8963E"), Slate = Color.FromHex("#4A5B70"),
        Muted = Color.FromHex("#6C7480"), Rule = Color.FromHex("#DFE3E6"), Tint = Color.FromHex("#F3F7F5"), Red = Color.FromHex("#B3372B");

    private sealed record Holding(string Name, string Isin, decimal Units, decimal Price, decimal Cost, double[] Year);

    private static readonly (string Class, Color Color, Holding[] Items)[] Classes =
    [
        ("Equities", Green, [
            new("Northern Europe Index Fund", "FI4000512345", 1_250.4m, 184.22m, 171_300, [9, 9.4, 9.1, 9.9, 10.6, 10.2, 11, 11.8]), new("Global Quality Leaders", "LU0987654321", 640, 231.085m, 118_420, [8, 8.8, 9.6, 9.2, 10.4, 11.2, 11.9, 12.4]),
            new("Kemijoki Paper Oyj", "FI0009811223", 4_100, 12.36m, 58_900, [12, 11.4, 10.8, 11.1, 10.2, 9.7, 9.9, 9.5]), new("Asia Small Companies", "IE00B4X9L533", 815.75m, 77.4m, 55_210, [7, 7.3, 6.9, 7.8, 8.2, 8, 8.8, 9.1])]),
        ("Bonds", Slate, [
            new("Finnish Government 2.75 % 2034", "FI4000557525", 1_200, 98.415m, 119_640, [10, 9.9, 9.7, 9.8, 9.9, 10, 10.1, 10.1]), new("Euro Corporate Short Term", "LU1122334455", 980.2m, 104.7m, 99_875, [10, 10, 10.1, 10.2, 10.2, 10.3, 10.4, 10.5])]),
        ("Real assets", Gold, [
            new("Nordic Timberland", "SE0015661236", 302, 211.9m, 57_100, [9, 9.2, 9.5, 9.4, 9.8, 10.1, 10.3, 10.6]), new("Infrastructure Income", "IE00BF5GB717", 560, 88.04m, 50_330, [10, 9.8, 9.9, 9.6, 9.5, 9.7, 9.6, 9.7])]),
    ];

    public static byte[] Build()
    {
        PdfDocument doc = Typeset.Document("Portfolio report, second half of 2026", "Lehtonen & Partners");
        doc.PdfA = PdfAProfile.A2a;
        var type = new Typeset(doc);
        var cell = new TextStyle(type.Sans, 8.5, Ink: Ink);
        var head = new TextStyle(type.Sans, 7, Bold: true, Ink: Muted);
        var small = new TextStyle(type.Sans, 7.5, Ink: Muted);
        var title = new TextStyle(type.Display, 21, Ink: Green);
        decimal Value(Holding h) => decimal.Round(h.Units * h.Price, 2);
        decimal total = Classes.Sum(c => c.Items.Sum(Value)), cost = Classes.Sum(c => c.Items.Sum(h => h.Cost)), gain = total - cost;

        Element Figure(string label, string value, Color ink) => new Column(new TextBlock(label, small), new TextBlock(value, new TextStyle(type.Display, 23, Ink: ink)) { SpaceBefore = 1 });
        var parts = Classes.Select(c => (c.Class, (double)(c.Items.Sum(Value) / total), c.Color)).ToArray();

        var holdings = new Table([new TableColumn(Len.Auto(min: 120)) { RowHeader = true }, new TableColumn(Len.Star()), new TableColumn(Len.Auto(), HAlign.Right) { DecimalSeparator = '.' }, new TableColumn(Len.Auto(), HAlign.Right) { DecimalSeparator = '.' }, new TableColumn(Len.Auto(), HAlign.Right), new TableColumn(Len.Auto(), HAlign.Right)])
            { HeaderRule = Green, CellPaddingX = 5, CellPaddingY = 4.2, RowRule = Rule, VerticalAlign = VAlign.Middle };
        holdings.SetHeader(head, "HOLDING", "SIX MONTHS", "UNITS", "PRICE, \u20AC", "VALUE, \u20AC", "GAIN");
        foreach (var (name, color, items) in Classes)
        {
            TextStyle bold = cell with { Bold = true, Ink = color };
            holdings.AddGroup(new RowStyle(PaddingTop: 10, KeepWithNext: 1), [new TextBlock(name, bold with { Size = 10.5 }).SpanColumns(6)], [new TextBlock(name + ", continued", bold with { Size = 10.5 }).SpanColumns(6)]);
            foreach (Holding h in items)
            {
                decimal rise = (Value(h) - h.Cost) / h.Cost * 100;
                holdings.AddRow(
                    new TextBlock([new TextSpan(h.Name + "\n", cell), new TextSpan(h.Isin, small with { Size = 6.5 })]), Charts.Spark(20, color, h.Year, $"{h.Name}, six months: {(h.Year[^1] >= h.Year[0] ? "up" : "down")} {Typeset.Number((decimal)Math.Abs(h.Year[^1] / h.Year[0] - 1) * 100, 0)} %"),
                    new TextBlock(h.Units.ToString("#,##0.##", System.Globalization.CultureInfo.InvariantCulture), cell, HAlign.Right), new TextBlock(h.Price.ToString("#,##0.00#", System.Globalization.CultureInfo.InvariantCulture), cell, HAlign.Right),
                    new TextBlock(Typeset.Number(Value(h)), cell, HAlign.Right), new TextBlock((rise < 0 ? "\u2212" : "+") + Typeset.Number(Math.Abs(rise), 1) + " %", cell with { Ink = rise < 0 ? Red : Green }, HAlign.Right));
            }
            holdings.EndGroup(new RowStyle(Background: Tint, RuleAbove: color), new TextBlock($"{name} together, {Typeset.Number(items.Sum(Value) / total * 100, 1)} % of the portfolio", bold).SpanColumns(4), new TextBlock(Typeset.Number(items.Sum(Value)), bold, HAlign.Right), new TextBlock("", bold));
        }

        FlowDocument Section(Element content) => new()
        {
            Margins = Margins.Mm(18, 14, 18, 12), HeaderGap = 18, FooterGap = 10,
            Header = _ => new Column(
                new Row().Add(Len.Star(), new TextBlock("Lehtonen & Partners", new TextStyle(type.Display, 12, Ink: Green))).Add(Len.Star(), new TextBlock("Portfolio 88-2041  \u00B7  Sofia Bergström", small, HAlign.Right)),
                new Spacer(5), new Rule(Green, 1.2)),
            Footer = p => new Row().Add(Len.Star(3), new TextBlock("Past returns do not promise future ones. Values at closing prices on 31 December 2026.", small)).Add(Len.Star(), new TextBlock($"{p.PageNumber} / {p.PageCount}", small, HAlign.Right)),
            Content = content,
        };
        var first = new Column(
            new TextBlock("Your portfolio on 31 December 2026", title) { HeadingLevel = 1 },
            new Row { Spacing = 14 }
                .Add(Len.Star(1.35), Figure("Value", "\u20AC" + Typeset.Number(total), Ink))
                .Add(Len.Star(), Figure("Gain since purchase", "\u20AC" + Typeset.Number(gain, 0), Green))
                .Add(Len.Star(0.8), Figure("Return in 2026", "+7.4 %", Green))
                .Space(12, 14),
            new Row { Spacing = 24 }
                .Add(Len.Star(1.2), Charts.Lines(type.Sans, 128, $"The portfolio grew from 742 to {total / 1000:0} thousand euros in six months, more than its benchmark", ["Jul", "Aug", "Sep", "Oct", "Nov", "Dec"], [("Portfolio, thousands of euros", Green, [742, 751, 748, 772, 796, (double)total / 1000]), ("Benchmark", Gold, [742, 746, 752, 765, 780, 789])], 850, 3, min: 700))
                .Add(Len.Star(), Charts.Ring(type.Sans, 104, "Shares of the portfolio: " + string.Join(", ", parts.Select(p => $"{p.Class} {Typeset.Number((decimal)p.Item2 * 100, 0)} %")), $"{(double)total / 1000:0}", "thousand \u20AC", parts)),
            new TextBlock("Holdings", title with { Size = 16 }) { HeadingLevel = 2, SpaceBefore = 16, SpaceAfter = 4 }.KeepWithNext(),
            holdings);
        FlowDocument.RenderAll(doc, Section(first), Section(new Column(new TextBlock("Transactions", title) { HeadingLevel = 1, SpaceAfter = 8 }, Transactions(cell, head))));
        doc.Outline.Add("Holdings", doc.Pages[0]);
        doc.Outline.Add("Transactions", doc.Pages[2]);
        return doc.ToArray();
    }

    private static Table Transactions(TextStyle cell, TextStyle head)
    {
        string[] texts = ["Dividend, Kemijoki Paper Oyj", "Monthly saving", "Purchase, Northern Europe Index Fund", "Custody fee", "Interest, Finnish Government 2034", "Purchase, Global Quality Leaders", "Sale, Euro Corporate Short Term"];
        decimal[] amounts = [615.00m, 1_500.00m, -1_842.20m, -24.80m, 412.50m, -1_155.43m, 2_094.00m];
        var balance = new List<decimal> { 18_240.55m };
        var table = new Table([new TableColumn(Len.Auto()), new TableColumn(Len.Star()), new TableColumn(Len.Auto(min: 70), HAlign.Right), new TableColumn(Len.Auto(min: 80), HAlign.Right)])
            { HeaderBackground = Green, CellPaddingX = 7, CellPaddingY = 4, Stripes = new RowStripes(null, Tint) };
        table.SetHeader(head with { Ink = Color.White }, "DATE", "TRANSACTION", "AMOUNT, \u20AC", "BALANCE, \u20AC");
        var date = new DateOnly(2026, 7, 1);
        for (int i = 0; i < 82; i++)
        {
            decimal amount = amounts[i * 3 % 7] + (i % 7 == 1 ? 0 : i * 1.37m % 90);
            balance.Add(balance[^1] + amount);
            table.AddRow(new TextBlock(date.ToString("d.M.yyyy", System.Globalization.CultureInfo.InvariantCulture), cell), new TextBlock(texts[i * 3 % 7], cell),
                new TextBlock((amount < 0 ? "\u2212" : "") + Typeset.Number(Math.Abs(amount)), cell with { Ink = amount < 0 ? Red : Ink }, HAlign.Right), new TextBlock(Typeset.Number(balance[^1]), cell, HAlign.Right));
            date = date.AddDays(i % 4 == 0 ? 3 : 2);
        }
        Element[] Carried(string text, int row) => [new TextBlock("", cell), new TextBlock(text, cell with { Bold = true, Ink = Green }), new TextBlock("", cell), new TextBlock(Typeset.Number(balance[row]), cell with { Bold = true, Ink = Green }, HAlign.Right)];
        table.Opening = part => Carried(part.IsFirst ? "Opening balance" : "Brought forward", part.RowsBefore);
        table.Footer = part => Carried(part.IsLast ? "Closing balance" : "Carried forward", part.RowsThrough);
        table.OpeningStyle = new RowStyle(RuleBelow: Green);
        table.FooterStyle = new RowStyle(RuleAbove: Green, RuleWidth: 1);
        return table;
    }
}
