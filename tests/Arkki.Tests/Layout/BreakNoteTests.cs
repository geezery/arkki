using Arkki.Pdf;
using Arkki.Pdf.Layout;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>
/// The chain of steps <see cref="FlowDocument.Diagnose"/> gives for a page break: through every container, for keeps
/// given up, for widows and orphans, over several sections, and the message for what fits on no page.
/// </summary>
internal static class BreakNoteTests
{
    private static readonly TextStyle Style = LayoutPlacesTests.Style();

    // Sixteen lines of 12.5 points fill a page exactly.
    private static FlowDocument Flow(Element content) => new() { Content = content, PageWidth = 300, PageHeight = 240, Margins = new Margins(20, 20, 20, 20) };

    private static TextBlock Lines(int count, int min = 1) =>
        new(string.Join("\n", Enumerable.Range(1, count).Select(i => $"L{i}")), Style) { MinLinesAtBreak = min };

    /// <summary>A page's steps as "Kind element", outermost first.</summary>
    private static string Chain(Element content, int page = 0) =>
        string.Join(" > ", Flow(content).Diagnose().Pages[page].Break.Select(s => $"{s.Kind} {s.Element}"));

    public static void Run()
    {
        Containers();
        KeepsGivenUp();
        WidowsAndOrphans();
        Sections();
        TooTall();
        Edges();
    }

    private static void Containers()
    {
        const string Line = "Split line 17 of 40";
        const string Text = "text \"L1 L2 L3 L4 L5 L6 L7 L8 L9 L10 L11 L12 …\"";
        Equal("a paragraph alone", Line, Chain(Lines(40)));
        Equal("through a column", $"Split {Text} > {Line}", Chain(new Column(Lines(40))));
        Equal("through a box", $"Split box around {Text} > {Line}", Chain(new Column(new Box(Lines(40)))));
        Equal("through a keep with next", $"Split kept with the next: {Text} > {Line}", Chain(new Column(new KeepWithNext(Lines(40)), Lines(1))));
        Equal("through a list and a list in it", $"Split list of 1 items > Split {Text} > {Line}",
            Chain(new ListBlock(Style).Add(new ListBlock(Style).Add(Lines(40)))));
        LayoutReport list = Flow(new ListBlock(Style).Add("one").Add(Lines(40))).Diagnose();
        Equal("a list counts its items", "item 2 of 2 in a list", list.Pages[0].Break[0].Detail);

        // Tall content in a row and in a table cell: the row gives up staying whole, then the cell that split is named.
        Equal("through a row", $"KeepGivenUp row > Split {Text} > {Line}", Chain(new Row().Add(Len.Star(), Lines(2)).Add(Len.Star(), Lines(40))));
        LayoutReport row = Flow(new Row().Add(Len.Star(), Lines(2)).Add(Len.Star(), Lines(40))).Diagnose();
        Equal("a row says which cell", "cell 2 of 2 in a row", row.Pages[0].Break[1].Detail);
        Table Tall() => new Table([new TableColumn(Len.Star()), new TableColumn(Len.Star())]) { CellPaddingY = 0 }.AddRow(Lines(1), Lines(40));
        Equal("through a table cell", $"KeepGivenUp row 1 of 1 > Split {Text} > {Line}", Chain(Tall()));
        Equal("a table says which cell", "cell 2 of 2 in the row", Flow(Tall()).Diagnose().Pages[0].Break[1].Detail);
        Equal("a row that goes on splits again", "KeepGivenUp row 1 of 1 > Split " + Text + " > Split line 33 of 40", Chain(Tall(), 1));

        // A cell spanning rows that breaks inside them.
        var spanning = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Star())]) { CellPaddingY = 0 }.AddRow(Lines(40).SpanRows(2), Lines(10)).AddRow(Lines(10));
        Check("through a cell spanning rows", Chain(spanning).StartsWith("KeepGivenUp row 2 of 2 > Split ") && Chain(spanning).EndsWith("Split line 7 of 10"), Chain(spanning));
    }

    private static void KeepsGivenUp()
    {
        LayoutReport report = Flow(new Column(Lines(3), new KeepTogether(Lines(40)))).Diagnose();
        PageBreakStep step = report.Pages[0].Break[1];
        Check("a block kept together that is taller than a page gives it up", step.Kind == PageBreakKind.KeepGivenUp && step.Element.StartsWith("kept together: text") && step.Detail == "taller than a page", report.ToString());
        Check("it says how tall it is", step.Needed is { } n && Math.Abs(n - 40 * Style.LineAdvance) < 0.001 && Math.Abs(step.RoomLeft - 13 * Style.LineAdvance) < 0.001, step.ToString());
        Check("the text says why", step.ToString().Contains("was to stay whole but split: a page is too short for it: needs 500 pt"), step.ToString());
        Check("the break inside it is still told", report.Pages[0].Break[^1].Element == "line 14 of 40", report.ToString());

        // A heading kept with something that fits only on a page of its own.
        report = Flow(new Column(new KeepWithNext(Lines(1)), new KeepTogether(Lines(16)))).Diagnose();
        Equal("a keep with the next that no page has room for", "KeepGivenUp kept with the next: text \"L1\" > MovedWhole kept together: text \"L1 L2 L3 L4 L5 L6 L7 L8 L9 L10 L11 L12 …\"",
            string.Join(" > ", report.Pages[0].Break.Select(s => $"{s.Kind} {s.Element}")));
        Check("its text says so", report.Pages[0].Break[0].ToString().Contains("could not stay with what follows it"), report.ToString());

        // A group whose header cannot share a page with its first row.
        var table = new Table([new TableColumn(Len.Star())]) { CellPaddingY = 0 };
        table.AddGroup(null, [Lines(1)]).AddRow(new KeepTogether(Lines(16)));
        Equal("a group's header that no page has room for", "KeepGivenUp row 1 of 2 > MovedWhole row 2 of 2", Chain(table));

        Check("a keep that holds is not reported", !Flow(new Column(Lines(10), new KeepTogether(Lines(10)))).Diagnose().Pages.SelectMany(p => p.Break).Any(s => s.Kind == PageBreakKind.KeepGivenUp));
    }

    private static void WidowsAndOrphans()
    {
        PageBreakStep Last(Element content) => Flow(content).Diagnose().Pages[0].Break[^1];

        PageBreakStep widow = Last(Lines(17)), orphan = Last(new Column(Lines(15), Lines(5))), both = Last(new Column(Lines(15), Lines(2))), neither = Last(Lines(20));
        Check("one line on the next page is a widow", widow is { LeavesWidow: true, LeavesOrphan: false, Kind: PageBreakKind.Split }, widow.ToString());
        Check("one line on this page is an orphan", orphan is { LeavesWidow: false, LeavesOrphan: true }, orphan.ToString());
        Check("two lines split are both", both is { LeavesWidow: true, LeavesOrphan: true } && both.ToString().EndsWith("one line alone on each side"), both.ToString());
        Check("a break in the middle is neither", neither is { LeavesWidow: false, LeavesOrphan: false }, neither.ToString());

        PageBreakStep kept = Last(Lines(17, min: 2));
        Check("a line moved to keep the last one company", kept is { Kind: PageBreakKind.KeptLines, Element: "line 16 of 17", LeavesWidow: false } && Math.Abs(kept.RoomLeft - Style.LineAdvance) < 0.001, kept.ToString());
        Equal("a paragraph moved whole for its lines", "MovedWhole text \"L1 L2 L3\" > KeptLines line 1 of 3", Chain(new Column(Lines(14), Lines(3, min: 2))));
        Equal("the same through a box", "MovedWhole box around text \"L1 L2 L3\" > KeptLines line 1 of 3", Chain(new Column(Lines(14), new Box(Lines(3, min: 2)))));
        Equal("a paragraph with no room for a line just moves", "MovedWhole text \"L1 L2 L3\"", Chain(new Column(Lines(16), Lines(3, min: 2))));
    }

    private static void Sections()
    {
        FlowDocument first = Flow(Lines(20)), second = Flow(new Column(Lines(40)));
        LayoutReport report = FlowDocument.DiagnoseAll(first, second);
        Check("one report has the pages of all sections, numbered over the document", report.Pages.Select(p => p.PageNumber).SequenceEqual([1, 2, 3, 4, 5]), report.ToString());
        Check("each section's last page has no break", report.Pages[1].Break.Count == 0 && report.Pages[4].Break.Count == 0 && report.Pages[2].Break.Count == 2, report.ToString());
        var numbered = new FlowDocument { Content = Lines(1), Header = c => new TextBlock($"{c.PageNumber}/{c.PageCount}", Style) };
        report = FlowDocument.DiagnoseAll(first, numbered);
        Equal("headers see the numbers they are rendered with", "text \"3/3\"", report.Pages[2].Elements[0].Element);
        Throws<ArgumentException>("no sections", () => FlowDocument.DiagnoseAll());
        Throws<ArgumentException>("a null section", () => FlowDocument.DiagnoseAll(first, null!));
        Throws<ArgumentNullException>("null for the sections", () => FlowDocument.DiagnoseAll(null!));
    }

    private static string Message(Element content)
    {
        try { Flow(content).RenderTo(new PdfDocument()); }
        catch (InvalidOperationException e)
        {
            string rendered = e.Message;
            try { Flow(content).Diagnose(); }
            catch (InvalidOperationException d) { return d.Message == rendered ? rendered : $"{rendered} / {d.Message}"; }
        }
        return "no exception";
    }

    private static void TooTall()
    {
        void Names(string what, string expected, Element content)
        {
            string message = Message(content);
            Check($"too tall for a page: {what} is named", message.StartsWith("Content does not fit on an empty page; an unbreakable element is taller than the page") && message.Contains(expected), message);
        }
        Element Tall() => new Custom(250, (_, _, _, _) => { });
        Names("an element", ": Custom needs 250 pt and has 200 pt on page 1.", Tall());
        Names("one in a column, after a page", "Custom needs 250 pt and has 200 pt on page 2", new Column(Lines(3), Tall()));
        Names("one deep inside", "Custom needs 250 pt and has 190 pt", new Column(new KeepWithNext(new KeepTogether(new Box(new Row().Add(Len.Star(), Lines(1)).Add(Len.Star(), new ListBlock(Style).Add(Tall()))) { Top = 5, Bottom = 5 }))));
        Names("one in a table cell", "Custom needs 250 pt and has 190 pt", new Table([new TableColumn(Len.Star())]) { CellPaddingY = 5 }.AddRow(Style, "x").AddRow(Tall()));
        var headed = new Table([new TableColumn(Len.Star())]) { CellPaddingY = 0 }.SetHeader(Lines(10));
        Names("a row beside a tall header", "Custom needs 100 pt and has 75 pt", headed.AddRow(new Custom(100, (_, _, _, _) => { })));
        Names("a line of text", "a line of text \"Big\" needs 375 pt and has 200 pt", new TextBlock("Big", Style with { Size = 300 }));
        var footed = new Table([new TableColumn(Len.Star())]) { CellPaddingY = 0, Footer = _ => [Lines(10)] }.AddRow(new Custom(100, (_, _, _, _) => { }));
        Names("a table whose repeated rows leave no room", "table of 1 rows has 200 pt on page 1, too little for its repeated rows and one more", footed);
    }

    private static void Edges()
    {
        // The name reads no more of a text than it shows, and shows the same as before.
        Equal("a long name is cut", "text \"" + new string('a', 39) + "…\"", BreakNote.Describe(new TextBlock(new string('a', 5000), Style)));
        Equal("line endings in a name are one space each", "text \"" + string.Concat(Enumerable.Repeat(" ", 39)) + "…\"", BreakNote.Describe(new TextBlock(string.Concat(Enumerable.Repeat("\r\n", 50)), Style)));
        Equal("a name over several spans", "text \"ab cd\"", BreakNote.Describe(new TextBlock([new TextSpan("ab ", Style), new TextSpan("cd", Style)])));
        Equal("a forced break inside a column", "Split column of 3 elements > ForcedBreak page break", Chain(new Column(new Column(Lines(1), new PageBreak(), Lines(1)), Lines(1))));

        // Waiting for a page with more room is told once, without the page before's reason.
        var tallHeader = new FlowDocument { Content = new KeepTogether(Lines(12)), PageWidth = 300, PageHeight = 240, Margins = new Margins(20, 20, 20, 20), Header = c => c.IsFirst ? Lines(8) : null };
        Check("a page left empty for more room", tallHeader.Diagnose().Pages[0].Break is [{ Kind: PageBreakKind.WaitedForRoom }], tallHeader.Diagnose().ToString());
    }
}
