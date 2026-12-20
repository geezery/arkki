using Arkki.Pdf;
using Arkki.Pdf.Layout;
using static Arkki.Tests.Assert;
using static Arkki.Tests.LastResortTests;

namespace Arkki.Tests;

/// <summary>Table rows that split across pages, footer and opening rows, cells spanning rows and vertical alignment.</summary>
internal static class TableFlowTests
{
    public static void Run()
    {
        SplitRows();
        Footers();
        RowSpans();
        VerticalAlignment();
        RandomTables();
    }

    /// <summary>Tables of random shape on small pages: every line of every cell comes out once, in order, and the layout ends.</summary>
    private static void RandomTables()
    {
        // ARKKI_FUZZ_ITERATIONS and ARKKI_FUZZ_SEED widen this run as they do the reader's.
        int rounds = int.TryParse(Environment.GetEnvironmentVariable("ARKKI_FUZZ_ITERATIONS"), out int n) ? 2 * n : 300;
        var random = new Random(int.TryParse(Environment.GetEnvironmentVariable("ARKKI_FUZZ_SEED"), out int sd) ? sd : 20261220);
        int bad = 0;
        string firstBad = "";
        for (int round = 0; round < rounds; round++)
        {
            var expected = new List<string>();
            int seed = random.Next();
            string[][] pages;
            try
            {
                pages = Pages(s => Build(new Random(seed), s, expected));
            }
            catch (Exception e)
            {
                if (bad++ == 0) firstBad = $"seed {seed}: {e.GetType().Name} {e.Message}";
                continue;
            }
            var seen = pages.SelectMany((words, page) => words.Select(w => (Word: w, Page: page))).Where(w => w.Word[0] == 'C').ToList();
            bool once = seen.Count == expected.Count && seen.Select(w => w.Word).Order(StringComparer.Ordinal).SequenceEqual(expected.Order(StringComparer.Ordinal));
            // Within a cell, a later line is never on an earlier page.
            bool ordered = seen.GroupBy(w => w.Word[..^2]).All(cell =>
            {
                var lines = cell.OrderBy(w => w.Word, StringComparer.Ordinal).ToList();
                return lines.Zip(lines.Skip(1)).All(pair => pair.First.Page <= pair.Second.Page);
            });
            if ((!once || !ordered || pages.Length > 40) && bad++ == 0)
                firstBad = $"seed {seed}: {seen.Count} of {expected.Count} lines on {pages.Length} pages, ordered {ordered}";
        }
        Equal("random tables keep every line, in order", 0, bad);
        if (bad > 0) Console.WriteLine("      first: " + firstBad);

        static Element Build(Random random, TextStyle s, List<string> expected)
        {
            const int Columns = 3;
            var table = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Pt(70)), new TableColumn(Len.Star())])
            {
                CellPaddingY = random.Next(3),
                VerticalAlign = (VAlign)random.Next(3),
            };
            if (random.Next(2) == 0) table.SetHeader(s, "Item", "Qty", "Note");
            if (random.Next(3) == 0) table.Footer = part => part.IsLast && random.Next(2) == 0 ? null : [new TextBlock($"Through{part.RowsThrough}", s)];
            if (random.Next(3) == 0) table.Opening = part => part.IsFirst ? null : [new TextBlock($"Before{part.RowsBefore}", s)];
            var covered = new int[Columns];
            int rows = random.Next(1, 9), cell = 0;
            for (int r = 0; r < rows; r++)
            {
                var cells = new List<Element>();
                for (int c = 0; c < Columns;)
                {
                    if (covered[c] > 0) { c++; continue; }
                    int wide = 1;
                    while (c + wide < Columns && covered[c + wide] == 0 && random.Next(4) == 0) wide++;
                    int tall = random.Next(4) == 0 ? random.Next(2, 4) : 1;
                    int lines = random.Next(8) == 0 ? random.Next(17, 45) : random.Next(1, 7);
                    string prefix = "C" + (char)('a' + cell / 26) + (char)('a' + cell % 26);
                    cell++;
                    for (int i = 1; i <= lines; i++) expected.Add($"{prefix}{i:00}");
                    Element content = Lines(s, lines, prefix);
                    if (random.Next(5) == 0) content = content.KeepTogether();
                    if (random.Next(5) == 0) content = content.CellFill(Color.Gray(0.9));
                    if (wide > 1) content = content.SpanColumns(wide);
                    if (tall > 1) content = content.SpanRows(tall);
                    cells.Add(content);
                    for (int k = c; k < c + wide; k++) covered[k] = tall;
                    c += wide;
                }
                for (int c = 0; c < Columns; c++) if (covered[c] > 0) covered[c]--;
                RowStyle? style = random.Next(4) == 0 ? new RowStyle(RuleBelow: Color.Black, KeepWithNext: random.Next(3), MinHeight: random.Next(30)) : null;
                table.AddRow(style, [.. cells]);
            }
            return random.Next(4) == 0 ? new Column(Lines(s, random.Next(1, 14), "Above"), table) : table;
        }
    }

    private static string Shape(string[][] pages) => string.Join(" | ", pages.Select(p => string.Join(" ", Runs(p))));

    /// <summary>Folds "L01 L02 L03" into "L01..L03", so a page reads as its runs of numbered lines.</summary>
    private static IEnumerable<string> Runs(string[] words)
    {
        for (int i = 0; i < words.Length;)
        {
            int j = i;
            while (j + 1 < words.Length && Next(words[j]) == words[j + 1]) j++;
            yield return j == i ? words[i] : $"{words[i]}..{words[j]}";
            i = j + 1;
        }
        static string Next(string word) =>
            word.Length > 2 && int.TryParse(word[^2..], out int n) ? $"{word[..^2]}{n + 1:00}" : "";
    }

    private static Table OneColumn(TextStyle s) =>
        new Table([new TableColumn(Len.Star())]) { CellPaddingX = 0, CellPaddingY = 0 }.SetHeader(s, "Item");

    private static void SplitRows()
    {
        // The header takes one of a page's sixteen lines. A row taller than what is left splits between its
        // lines and continues under the repeated header; rows that fit a page never split.
        string[][] pages = Pages(s => OneColumn(s).AddRow(Lines(s, 2, "A")).AddRow(Lines(s, 30, "B")).AddRow(Lines(s, 2, "C")));
        Equal("a row taller than a page splits where it is", "Item A01..A02 B01..B13 | Item B14..B28 | Item B29..B30 C01..C02", Shape(pages));

        pages = Pages(s => OneColumn(s).AddRow(Lines(s, 10, "A")).AddRow(Lines(s, 10, "B")).AddRow(Lines(s, 10, "C")));
        Equal("a row that fits a page moves whole", "Item A01..A10 | Item B01..B10 | Item C01..C10", Shape(pages));

        // Each cell continues where it stopped; a cell that is done stays empty.
        pages = Pages(s => new Table([new TableColumn(Len.Star()), new TableColumn(Len.Star())]) { CellPaddingY = 0 }
            .AddRow(Lines(s, 20, "A"), Lines(s, 3, "B"))
            .AddRow(Lines(s, 1, "C"), Lines(s, 1, "D")));
        Equal("the cells of a split row continue side by side", 2, pages.Length);
        Check("the first part has the start of both cells", pages[0].Contains("A16") && pages[0].Contains("B03") && !pages[0].Contains("A17"));
        Check("the second part has only what was left", pages[1].Contains("A17") && pages[1].Contains("A20") && !pages[1].Any(w => w.StartsWith('B')) && pages[1].Contains("D01"));

        // A row kept together inside its cell still splits when it must, and a table kept together too.
        pages = Pages(s => OneColumn(s).AddRow(Lines(s, 30, "B").KeepTogether()).KeepTogether());
        Equal("keeps inside and around a table give way to a row taller than a page", "Item B01..B15 | Item B16..B30", Shape(pages));

        // A minimum height taller than a page is cut to the page.
        pages = Pages(s => OneColumn(s).AddRow(new RowStyle(MinHeight: 500), Lines(s, 1, "A")).AddRow(Lines(s, 1, "B")));
        Equal("a minimum height taller than a page takes one page", "Item A01 | Item B01", Shape(pages));

        // Rows kept with a row that splits stay with its start.
        pages = Pages(s => OneColumn(s).AddRow(Lines(s, 10, "A")).AddRow(new RowStyle(KeepWithNext: 1, PaddingTop: 0, PaddingBottom: 0), Lines(s, 1, "H")).AddRow(Lines(s, 30, "B")));
        Equal("a row kept with a split row stays above its start", "Item A01..A10 H01 B01..B04 | Item B05..B19 | Item B20..B30", Shape(pages));
    }

    private static void Footers()
    {
        // A statement: every row is worth one, the total is carried forward at the bottom of each part but
        // the last and brought forward at the top of each part but the first.
        static Table Statement(TextStyle s, int rows)
        {
            Table table = OneColumn(s);
            for (int i = 1; i <= rows; i++) table.AddRow(Lines(s, 1, "R", i));
            table.Footer = part => part.IsLast ? null : [new TextBlock($"Carried{part.RowsThrough:00}", s)];
            table.Opening = part => part.IsFirst ? null : [new TextBlock($"Brought{part.RowsBefore:00}", s)];
            return table;
        }
        string[][] pages = Pages(s => Statement(s, 30));
        Equal("a total is carried forward and brought forward",
            "Item R01..R14 Carried14 | Item Brought14 R15..R27 Carried27 | Item Brought27 R28..R30", Shape(pages));

        // The last part has no footer, so it has room for one row more than the others.
        pages = Pages(s => Statement(s, 15));
        Equal("the last part uses the room its missing footer leaves", "Item R01..R15", Shape(pages));
        pages = Pages(s => Statement(s, 16));
        Equal("a part that is not the last keeps room for its footer", "Item R01..R14 Carried14 | Item Brought14 R15..R16", Shape(pages));

        // A footer on every part, taller on the last: the last rows move on when the tall footer does not fit.
        static Table Totals(TextStyle s, int rows)
        {
            Table table = OneColumn(s);
            for (int i = 1; i <= rows; i++) table.AddRow(Lines(s, 1, "R", i));
            table.Footer = part => [part.IsLast ? Lines(s, 3, "Total") : new TextBlock($"Carried{part.RowsThrough:00}", s)];
            table.FooterStyle = new RowStyle(RuleAbove: Color.Black, PaddingTop: 0, PaddingBottom: 0);
            return table;
        }
        pages = Pages(s => Totals(s, 12));
        Equal("the last part's footer ends the table", "Item R01..R12 Total01..Total03", Shape(pages));
        pages = Pages(s => Totals(s, 14));
        Equal("rows move on when the last footer does not fit under them", "Item R01..R13 Carried13 | Item R14 Total01..Total03", Shape(pages));

        // A split row counts from the part it starts on.
        pages = Pages(s =>
        {
            Table table = OneColumn(s).AddRow(Lines(s, 2, "A")).AddRow(Lines(s, 20, "B")).AddRow(Lines(s, 1, "C"));
            table.Footer = part => [new TextBlock($"Through{part.RowsThrough:00}", s)];
            table.Opening = part => [new TextBlock($"Before{part.RowsBefore:00}", s)];
            return table;
        });
        Equal("a split row counts from where it starts",
            "Item Before00 A01..A02 B01..B11 Through02 | Item Before02 B12..B20 C01 Through03", Shape(pages));

        // Laid out directly, a table that fits is one part: the first and the last.
        var doc = new PdfDocument();
        var style = new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 10);
        var parts = new List<TablePart>();
        Table one = OneColumn(style).AddRow(Lines(style, 1)).AddRow(Lines(style, 1));
        one.Footer = part => { parts.Add(part); return [new TextBlock("Total", style)]; };
        Equal("the footer adds its height", 4 * style.LineAdvance, one.Layout(200, 1000).Fragment!.Height);
        Equal("the footer is told the real part last", new TablePart(0, 2, true), parts[^1]);
        Check("a table part knows it is the first", parts[^1].IsFirst && !new TablePart(2, 4, false).IsFirst);
        one.Footer = _ => [new TextBlock("a", style), new TextBlock("b", style)];
        Throws<ArgumentException>("a footer wider than the table fails", () => one.Layout(200, 1000));
        one.Footer = _ => [null!];
        Throws<ArgumentException>("a null footer cell fails", () => one.Layout(200, 1000));
        var empty = new Table([new TableColumn(Len.Star())]) { Footer = _ => [new TextBlock("Total", style)] };
        Equal("an empty table still shows its footer", style.LineAdvance + 5, empty.Layout(200, 1000).Fragment!.Height);
    }

    private static void RowSpans()
    {
        var doc = new PdfDocument { Compression = System.IO.Compression.CompressionLevel.NoCompression };
        var style = new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 10);
        double line = style.LineAdvance;
        TableColumn[] columns = [new(Len.Pt(60)), new(Len.Pt(70), HAlign.Right), new(Len.Pt(70))];
        Table Grid() => new(columns) { CellPaddingX = 0, CellPaddingY = 0 };
        TextBlock T(string text) => new(text, style);
        double Height(Table t) => t.Layout(200, 1000).Fragment!.Height;

        Equal("a cell spanning rows adds no height of its own", 2 * line, Height(Grid().AddRow(T("a").SpanRows(2), T("b"), T("c")).AddRow(T("d"), T("e"))));
        Equal("a tall cell spanning rows stretches its last row", 5 * line,
            Height(Grid().AddRow(T("1\n2\n3\n4\n5").SpanRows(2), T("b"), T("c")).AddRow(T("d"), T("e"))));
        Equal("a span past the last row ends with the table", line, Height(Grid().AddRow(T("a").SpanRows(5), T("b"), T("c"))));
        Equal("spans over rows and columns combine in either order", 3 * line,
            Height(Grid().AddRow(T("a").SpanRows(2).SpanColumns(2), T("c")).AddRow(T("e")).AddRow(T("x").SpanColumns(2).SpanRows(1), T("z"))));
        Equal("a middle column can be covered", 2 * line, Height(Grid().AddRow(T("a"), T("b").SpanRows(2), T("c")).AddRow(T("d"), T("e"))));

        Throws<ArgumentException>("a row under a spanning cell leaves its column out", () => Grid().AddRow(T("a").SpanRows(2), T("b"), T("c")).AddRow(T("d"), T("e"), T("f")));
        Throws<ArgumentException>("a row under a spanning cell still covers the rest", () => Grid().AddRow(T("a").SpanRows(2), T("b"), T("c")).AddRow(T("d")));
        Throws<ArgumentException>("a column span cannot reach across a covered column",
            () => Grid().AddRow(T("a"), T("b").SpanRows(2), T("c")).AddRow(T("d").SpanColumns(2)));
        Throws<ArgumentOutOfRangeException>("a span covers at least one row", () => T("a").SpanRows(0));
        Throws<ArgumentNullException>("a span needs content", () => new RowSpan(null!, 2));
        Throws<ArgumentException>("a null cell fails when it is added", () => Grid().AddRow(T("a"), null!, T("c")));
        Throws<ArgumentException>("too many text cells fail as an argument", () => Grid().AddRow(style, "a", "b", "c", "d"));
        Throws<ArgumentException>("too many header texts fail as an argument", () => Grid().SetHeader(style, "a", "b", "c", "d"));
        Equal("outside a table a row span lays out as its content", line, T("a").SpanRows(3).Layout(100, 100).Fragment!.Height);

        // Text rows under a spanning cell take the alignment of the columns they land in.
        Check("text cells under a spanning cell follow their own columns", Same(
            s => new Table(columns) { CellPaddingX = 0, CellPaddingY = 0 }
                .AddRow(new TextBlock("a", s).SpanRows(2), new TextBlock("b", s), new TextBlock("c", s)).AddRow(s, "right", "left"),
            s => new Table(columns) { CellPaddingX = 0, CellPaddingY = 0 }
                .AddRow(new TextBlock("a", s), new TextBlock("b", s), new TextBlock("c", s))
                .AddRow(new Spacer(0), new TextBlock("right", s, HAlign.Right), new TextBlock("left", s))));

        // Fills and rules: the spanning cell's box covers both rows, and the rule between them stops at it.
        var drawn = new PdfDocument { Compression = System.IO.Compression.CompressionLevel.NoCompression };
        var ds = new TextStyle(new FontFamily(drawn.AddFont(TestData.Regular), drawn.AddFont(TestData.Bold)), 10);
        var ruled = new Table(columns) { CellPaddingX = 0, CellPaddingY = 0, RowRule = new Color(1, 0, 0), RuleWidth = 1 };
        ruled.AddRow(new TextBlock("a", ds).CellFill(new Color(0, 0, 1)).SpanRows(2), new TextBlock("b", ds), new TextBlock("c", ds));
        ruled.AddRow(new TextBlock("d", ds), new TextBlock("e", ds));
        ruled.Layout(200, 1000).Fragment!.Draw(drawn.AddPage(400, 400).Canvas, 0, 0);
        string pdf = System.Text.Encoding.Latin1.GetString(drawn.ToArray());
        Check("a cell spanning rows is filled over them all", pdf.Contains($"0 0 60 {Fmt(2 * line)} re f"), Operators(pdf));
        Check("the rule between joined rows stops at the spanning cell", pdf.Contains($"60 {Fmt(line)} m 200 {Fmt(line)} l S") && !pdf.Contains($"\n0 {Fmt(line)} m"), Operators(pdf));
        Check("the rule under the last joined row runs across", pdf.Contains($"0 {Fmt(2 * line)} m 200 {Fmt(2 * line)} l S"), Operators(pdf));

        // Rows joined by a span stay on one page; a band taller than a page breaks, and the cell continues.
        string[][] pages = Pages(s =>
        {
            var table = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Star())]) { CellPaddingY = 0 };
            table.AddRow(Lines(s, 12, "A").SpanColumns(2));
            table.AddRow(Lines(s, 1, "S").SpanRows(3), Lines(s, 2, "B"));
            table.AddRow(Lines(s, 2, "C"));
            table.AddRow(Lines(s, 2, "D"));
            return table;
        });
        Equal("rows joined by a span move together", "A01..A12 | S01 B01..B02 C01..C02 D01..D02", Shape(pages));

        pages = Pages(s =>
        {
            var table = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Star())]) { CellPaddingY = 0 };
            table.AddRow(Lines(s, 20, "S").SpanRows(3), Lines(s, 6, "B"));
            table.AddRow(Lines(s, 6, "C"));
            table.AddRow(Lines(s, 6, "D"));
            return table;
        });
        Equal("joined rows taller than a page take two", 2, pages.Length);
        Check("the first part has the rows that fit and the start of the spanning cell",
            pages[0].Contains("S16") && !pages[0].Contains("S17") && pages[0].Contains("B06") && pages[0].Contains("C06") && pages[0].Contains("D04") && !pages[0].Contains("D05"), string.Join(" ", pages[0]));
        Check("the second part has the rest of both", pages[1].Contains("S17") && pages[1].Contains("S20") && pages[1].Contains("D05") && pages[1].Contains("D06") && !pages[1].Contains("B01"), string.Join(" ", pages[1]));
    }

    private static void VerticalAlignment()
    {
        // A short cell aligned to the middle or the bottom is drawn as the same text with empty lines above it.
        static Table Two(TextStyle s, string shortCell, RowStyle? row = null, VAlign align = VAlign.Top) =>
            new Table([new TableColumn(Len.Star()), new TableColumn(Len.Star())]) { VerticalAlign = align }
                .AddRow(row, new TextBlock("1\n2\n3", s), new TextBlock(shortCell, s));

        Check("a table aligns cells to the middle", Same(s => Two(s, "x", align: VAlign.Middle), s => Two(s, "\nx")));
        Check("a table aligns cells to the bottom", Same(s => Two(s, "x", align: VAlign.Bottom), s => Two(s, "\n\nx")));
        Check("the top is the default", Same(s => Two(s, "x", align: VAlign.Top), s => Two(s, "x")) && !Same(s => Two(s, "x"), s => Two(s, "\nx")));
        Check("a row style overrides the table's alignment", Same(s => Two(s, "x", new RowStyle { VerticalAlign = VAlign.Bottom }), s => Two(s, "\n\nx", new RowStyle())));
        Check("a row style can go back to the top", Same(s => Two(s, "x", new RowStyle { VerticalAlign = VAlign.Top }, VAlign.Bottom), s => Two(s, "x", new RowStyle())));
        Check("a cell spanning rows is aligned in the rows it covers", Same(
            s => new Table([new TableColumn(Len.Star()), new TableColumn(Len.Star())]) { VerticalAlign = VAlign.Middle, CellPaddingY = 0 }
                .AddRow(new TextBlock("x", s).SpanRows(3), new TextBlock("1", s)).AddRow(new TextBlock("2", s)).AddRow(new TextBlock("3", s)),
            s => new Table([new TableColumn(Len.Star()), new TableColumn(Len.Star())]) { CellPaddingY = 0 }
                .AddRow(new TextBlock("\nx", s).SpanRows(3), new TextBlock("1", s)).AddRow(new TextBlock("2", s)).AddRow(new TextBlock("3", s))));

        static Row Side(TextStyle s, string shortCell, VAlign align = VAlign.Top) =>
            new Row { VerticalAlign = align }.Add(Len.Star(), new TextBlock("1\n2\n3", s)).Add(Len.Star(), new TextBlock(shortCell, s));
        Check("a row aligns cells to the middle", Same(s => Side(s, "x", VAlign.Middle), s => Side(s, "\nx")));
        Check("a row aligns cells to the bottom", Same(s => Side(s, "x", VAlign.Bottom), s => Side(s, "\n\nx")));

        Throws<ArgumentOutOfRangeException>("an unknown alignment fails on a table", () => _ = new Table([new TableColumn(Len.Star())]) { VerticalAlign = (VAlign)9 });
        Throws<ArgumentOutOfRangeException>("an unknown alignment fails on a row style", () => _ = new RowStyle { VerticalAlign = (VAlign)9 });
        Throws<ArgumentOutOfRangeException>("an unknown alignment fails on a row", () => _ = new Row { VerticalAlign = (VAlign)9 });
    }

    private static byte[] Drawn(Func<TextStyle, Element> build)
    {
        var d = new PdfDocument { Info = { CreationDate = TestData.Date } };
        var s = new TextStyle(new FontFamily(d.AddFont(TestData.Regular), d.AddFont(TestData.Bold)), 10);
        build(s).Layout(200, 500).Fragment!.Draw(d.AddPage().Canvas, 20, 20);
        return d.ToArray();
    }

    private static bool Same(Func<TextStyle, Element> a, Func<TextStyle, Element> b) => Drawn(a).AsSpan().SequenceEqual(Drawn(b));

    private static string Fmt(double v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

    private static string Operators(string pdf) =>
        string.Join("; ", pdf.Split('\n').Where(l => l.EndsWith(" re f", StringComparison.Ordinal) || l.EndsWith(" l S", StringComparison.Ordinal)));
}
