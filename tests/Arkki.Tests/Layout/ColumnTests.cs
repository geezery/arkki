using System.Diagnostics;
using Arkki.Pdf;
using Arkki.Pdf.Layout;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>A column continued over pages: what the continuation holds, and what a long column costs.</summary>
internal static class ColumnTests
{
    public static void Run()
    {
        var doc = new PdfDocument();
        var style = new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 10);
        double line = style.LineAdvance;
        TextBlock Lines(int n) => new(string.Join("\n", Enumerable.Range(1, n).Select(i => "line " + i)), style);

        // A break between children: the continuation holds the children that did not fit.
        TextBlock second = Lines(1), third = Lines(1);
        var between = (Column)new Column(Lines(1), second, third) { Spacing = 3 }.Layout(200, 1.5 * line).Remainder!;
        Check("the continuation holds the children that did not fit", between.Children.SequenceEqual([second, third]));
        Equal("the continuation keeps the spacing", 3.0, between.Spacing);

        // A break inside a child: its rest comes first.
        var inside = (Column)new Column(Lines(3), third).Layout(200, line).Remainder!;
        Equal("the rest of a split child comes first", 2, inside.Children.Count);
        Check("the rest of a split child is not the child itself", inside.Children[0] is TextBlock rest && !ReferenceEquals(rest, third));
        Check("the children after it follow", ReferenceEquals(inside.Children[1], third));

        // A continuation continues: every line comes out once, in order, however often the column breaks.
        Element? pending = new Column(Lines(3), Lines(2), Lines(4));
        double total = 0;
        int parts = 0;
        while (pending is not null && parts < 20)
        {
            LayoutResult r = pending.Layout(200, 2 * line);
            total += r.Fragment!.Height;
            pending = r.Remainder;
            parts++;
        }
        Equal("a column broken again and again places every line", 9 * line, total);
        Equal("two lines a page from 3, 2 and 4 lines take five pages", 5, parts);

        // A continuation is a column like any other: it can be added to, and that does not reach the column it came from.
        var source = new Column(Lines(1), Lines(1), Lines(1));
        var continued = (Column)source.Layout(200, 1.5 * line).Remainder!;
        continued.Add(Lines(1));
        Equal("a child added to a continuation is its own", 3, continued.Children.Count);
        Equal("and leaves the column it came from alone", 3, source.Children.Count);

        // Cost: a continuation reads the children of the column it continues instead of copying them for every
        // page, so a hundred thousand pages take a moment, not minutes.
        const int pages = 100_000;
        var children = new List<Element>(2 * pages);
        TextBlock one = Lines(1);
        for (int i = 0; i < pages; i++) { children.Add(one); children.Add(new PageBreak()); }
        children.Add(one);
        var watch = Stopwatch.StartNew();
        FlowMeasure measure = new FlowDocument { Content = new Column(children) }.Measure();
        double seconds = watch.Elapsed.TotalSeconds;
        Console.WriteLine($"      column: {pages} page breaks measured in {seconds:0.00} s");
        Equal("a page break after every paragraph gives a page each", pages + 1, measure.PageCount);
        Check("a long column's cost does not grow with its length times its pages (under 20 s)", seconds < 20, $"{seconds:0.0} s");
    }
}
