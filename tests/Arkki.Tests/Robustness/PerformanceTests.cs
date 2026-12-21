using System.Diagnostics;
using System.Globalization;
using Arkki.Pdf;
using Arkki.Pdf.Layout;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>
/// The performance suite: six large layouts, each held to its count of pages, a budget of allocated bytes and a
/// generous time ceiling. Times differ between machines, so they are printed and only the ceiling, which catches a hang
/// or a cost that grows with the square of the content, is asserted; what a layout allocates is the same everywhere.
/// The default run binds the template fewer times; <c>dotnet run -c Release --project tests/Arkki.Tests -- --perf</c>
/// runs this suite alone at its full size, whose times the wiki's Performance page quotes.
/// </summary>
internal static class PerformanceTests
{
    /// <summary>
    /// One case: <paramref name="Units"/> of something to lay out, the count <paramref name="Work"/> must return for
    /// them, and the kilobytes one may allocate, about a quarter above what it did when the budget was set.
    /// </summary>
    private sealed record Case(string Name, int Units, string Counts, int Count, double KilobytesPerUnit, double Seconds, Func<int, int> Work);

    public static void Run(bool full = false)
    {
        int binds = full ? 1_000 : 100;
        Case[] cases =
        [
            new("table rows, fixed and share columns", 50_000, "pages", 1021, 9.5, 30, PlainRows),
            new("table rows, three automatic columns, one decimal", 50_000, "pages", 1021, 12.5, 30, AutomaticRows),
            new("striped groups of ten rows", 5_000, "pages", 1250, 48, 30, StripedGroups),
            new("binds of a template with 200 uses of a 20-element part", binds, "parts", 200 * binds, 5_400, 120, PartBinds),
            new("characters in one paragraph", 1_000_000, "pages", 98, 0.145, 30, LongParagraph),
            new("table rows diagnosed", 50_000, "pages", 1021, 12, 30, DiagnosedRows),
        ];
        foreach (Case c in cases)
        {
            var (count, seconds, kilobytes) = Measured(() => c.Work(c.Units));
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"      perf: {c.Units} {c.Name}: {count} {c.Counts} in {seconds:0.00} s, {kilobytes / 1024:0} MB allocated"));
            Equal($"perf: {c.Name}: {c.Counts}", c.Count, count);
            Check($"perf: {c.Name}: memory", kilobytes <= c.KilobytesPerUnit * c.Units, string.Create(CultureInfo.InvariantCulture, $"{kilobytes / c.Units:0.000} KB each, the budget is {c.KilobytesPerUnit}"));
            Check($"perf: {c.Name}: time", seconds < c.Seconds, string.Create(CultureInfo.InvariantCulture, $"{seconds:0.0} s, the ceiling is {c.Seconds} s"));
        }
        BreaksAreCheap();
    }

    private static (int Count, double Seconds, double Kilobytes) Measured(Func<int> work)
    {
        long before = GC.GetAllocatedBytesForCurrentThread();
        var watch = Stopwatch.StartNew();
        int count = work();
        double seconds = watch.Elapsed.TotalSeconds;
        return (count, seconds, (GC.GetAllocatedBytesForCurrentThread() - before) / 1024.0);
    }

    /// <summary>
    /// Every page break writes the notes <see cref="FlowDocument.Diagnose"/> reads, whether anyone asks or not. The same
    /// content on one endless page breaks nowhere and writes none: what the pages cost more is the breaks, with their
    /// repeated headers and notes, and it must stay a trifle that does not grow with the content.
    /// </summary>
    private static void BreaksAreCheap()
    {
        void Compare(string name, Func<Element> build, double kilobytesPerBreak)
        {
            Element paged = build(), endless = build();
            var many = Measured(() => new FlowDocument { Content = paged }.Measure().PageCount);
            var one = Measured(() => new FlowDocument { Content = endless, PageHeight = 1e9 }.Measure().PageCount);
            double each = (many.Kilobytes - one.Kilobytes) / (many.Count - 1);
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"      perf: {name}: {many.Seconds:0.00} s on {many.Count} pages and {one.Seconds:0.00} s on one endless page, {each:0.0} KB for each break"));
            Equal($"perf: {name}: one endless page", 1, one.Count);
            Check($"perf: {name}: a page break costs little", each < kilobytesPerBreak, string.Create(CultureInfo.InvariantCulture, $"{each:0.0} KB, the budget is {kilobytesPerBreak}"));
        }
        Compare("50000 table rows", () => Rows(50_000), 5);
        Compare("a paragraph of 1000000 characters", () => Paragraph(1_000_000), 2);
    }

    private static TextStyle Style()
    {
        var doc = new PdfDocument();
        return new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 8);
    }

    private static string Amount(int i) => (i % 997 * 3.25).ToString("0.00", CultureInfo.InvariantCulture);

    private static Table Rows(int rows)
    {
        TextStyle style = Style();
        var table = new Table([new TableColumn(Len.Pt(60)), new TableColumn(Len.Star()), new TableColumn(Len.Pt(70), HAlign.Right)]);
        table.SetHeader(style with { Bold = true }, "No", "Description", "Amount");
        for (int i = 0; i < rows; i++) table.AddRow(style, i.ToString(CultureInfo.InvariantCulture), $"Product {i}, a longish description on one line", Amount(i));
        return table;
    }

    private static int PlainRows(int rows) => new FlowDocument { Content = Rows(rows) }.Measure().PageCount;

    private static int DiagnosedRows(int rows)
    {
        LayoutReport report = new FlowDocument { Content = Rows(rows) }.Diagnose();
        return report.PageCount;
    }

    private static int AutomaticRows(int rows)
    {
        TextStyle style = Style();
        var table = new Table([new TableColumn(Len.Auto()), new TableColumn(Len.Star()), new TableColumn(Len.Auto(max: 90)),
            new TableColumn(Len.Auto(), HAlign.Right) { DecimalSeparator = '.' }]);
        table.SetHeader(style with { Bold = true }, "No", "Description", "Code", "Amount");
        for (int i = 0; i < rows; i++)
            table.AddRow(style, i.ToString(CultureInfo.InvariantCulture), $"Product {i}, a longish description", $"WX-{i % 5000}", Amount(i));
        return new FlowDocument { Content = table }.Measure().PageCount;
    }

    private static int StripedGroups(int groups)
    {
        TextStyle style = Style(), bold = style with { Bold = true };
        var table = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Pt(70), HAlign.Right)]) { Stripes = new RowStripes(null, Color.Gray(0.95)) };
        table.SetHeader(bold, "Item", "Amount");
        for (int g = 0; g < groups; g++)
        {
            table.AddGroup(bold, $"Customer {g}", $"Customer {g} (continued)");
            for (int i = 0; i < 10; i++) table.AddRow(style, $"Product {i}", Amount(g + i));
            table.EndGroup(bold, "Subtotal", Amount(g));
        }
        return new FlowDocument { Content = table }.Measure().PageCount;
    }

    private static int PartBinds(int binds)
    {
        string children = string.Join(", ", Enumerable.Range(0, 19).Select(i => "{ \"type\": \"text\", \"text\": \"{{" + (i % 2 == 0 ? "name" : "street") + "}}\", \"style\": \"body\" }"));
        string uses = string.Join(", ", Enumerable.Range(0, 200).Select(i => "{ \"type\": \"part\", \"name\": \"card\", \"with\": { \"name\": \"Customer " + i + "\", \"street\": \"{{street}}\" } }"));
        DocumentTemplate template = DocumentTemplate.Parse($$"""
            { "version": 1, "styles": { "body": { "font": "sans", "size": 8 } },
              "parts": { "card": { "type": "column", "children": [ {{children}} ] } },
              "content": { "type": "column", "children": [ {{uses}} ] } }
            """);
        var resources = new TemplateResources().AddFont("sans", Style().Family);
        TemplateData data = new TemplateData().Set("street", "Satamakatu 1");
        int elements = 0;
        for (int i = 0; i < binds; i++) elements += ((Column)template.Bind(resources, data).Content).Children.Count;
        return elements;
    }

    private static int LongParagraph(int characters) => new FlowDocument { Content = Paragraph(characters) }.Measure().PageCount;

    private static TextBlock Paragraph(int characters)
    {
        const string Words = "Lorem ipsum dolor sit amet, consectetur adipiscing elit, sed do eiusmod tempor. ";
        string text = string.Concat(Enumerable.Repeat(Words, characters / Words.Length + 1))[..characters];
        // In a hundred spans, as a paragraph with bold words in it: its whole text exists nowhere until something joins it.
        TextStyle style = Style();
        TextSpan[] spans = [.. text.Chunk(Math.Max(1, characters / 100)).Select(part => new TextSpan(new string(part), style))];
        return new TextBlock(spans);
    }
}
