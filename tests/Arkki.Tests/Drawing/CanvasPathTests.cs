using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Layout;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>Paths, shapes and stroke styles on the canvas, and rounded corners on a box.</summary>
internal static class CanvasPathTests
{
    public static void Run()
    {
        Paths();
        Shapes();
        StrokeStyle();
        BadArguments();
        RoundedBox();
        Rendered();
    }

    private static (PdfDocument Doc, PdfCanvas Canvas) New()
    {
        var doc = new PdfDocument();
        return (doc, doc.AddPage(200, 200).Canvas);
    }

    /// <summary>What the canvas has written after the matrix that flips the page.</summary>
    private static string Content(PdfCanvas c)
    {
        string all = Encoding.ASCII.GetString(c.Content);
        return all[(all.IndexOf(" cm\n", StringComparison.Ordinal) + 4)..];
    }

    private static void Paths()
    {
        var (doc, c) = New();
        c.MoveTo(10, 10);
        c.LineTo(50, 10);
        c.CurveTo(60, 10, 70, 20, 70, 30);
        c.ClosePath();
        Check("a path writes nothing until it is painted", c.IsEmpty);
        c.Fill();
        Equal("filled path", "10 10 m 50 10 l 60 10 70 20 70 30 c h f\n", Content(c));

        (doc, c) = New();
        c.MoveTo(0, 0); c.LineTo(5, 5);
        c.Stroke();
        c.MoveTo(1, 1); c.LineTo(2, 2); c.LineTo(3, 1);
        c.FillAndStroke();
        Equal("stroke, then fill and stroke", "0 0 m 5 5 l S\n1 1 m 2 2 l 3 1 l B\n", Content(c));

        // A colour set while the path is open must not land inside the path: PDF allows only path operators there.
        (doc, c) = New();
        c.MoveTo(0, 0);
        c.SetFillColor(new Color(1, 0, 0));
        c.Text(doc.AddFont(TestData.Regular), 10, 5, 5, "x");
        c.LineTo(9, 9); c.LineTo(0, 9);
        c.Fill();
        string s = Content(c);
        Check("state set during a path comes before the path", s.StartsWith("1 0 0 rg\nBT ", StringComparison.Ordinal) && s.EndsWith("ET\n0 0 m 9 9 l 0 9 l f\n", StringComparison.Ordinal), s);
        External.QpdfClean("canvas paths", doc.ToArray());

        (_, c) = New();
        Throws<InvalidOperationException>("LineTo needs MoveTo", () => c.LineTo(1, 1));
        Throws<InvalidOperationException>("CurveTo needs MoveTo", () => c.CurveTo(1, 1, 2, 2, 3, 3));
        Throws<InvalidOperationException>("ClosePath needs MoveTo", () => c.ClosePath());
        Throws<InvalidOperationException>("Fill needs a path", () => c.Fill());
        Throws<InvalidOperationException>("Stroke needs a path", () => c.Stroke());
        Throws<InvalidOperationException>("FillAndStroke needs a path", () => c.FillAndStroke());
        c.MoveTo(0, 0); c.LineTo(1, 1); c.Stroke();
        Throws<InvalidOperationException>("a painted path is used up", () => c.Stroke());
        Throws<ArgumentOutOfRangeException>("MoveTo refuses NaN", () => c.MoveTo(double.NaN, 0));
        Throws<ArgumentOutOfRangeException>("LineTo refuses infinity", () => { c.MoveTo(0, 0); c.LineTo(0, double.PositiveInfinity); });
        Throws<ArgumentOutOfRangeException>("CurveTo refuses NaN", () => c.CurveTo(0, 0, 0, double.NaN, 0, 0));
    }

    private static void Shapes()
    {
        var (_, c) = New();
        c.FillEllipse(0, 0, 20, 10);
        Equal("ellipse: four curves around the centre",
            "20 5 m 20 7.7614 15.5228 10 10 10 c 4.4772 10 0 7.7614 0 5 c 0 2.2386 4.4772 0 10 0 c 15.5228 0 20 2.2386 20 5 c h f\n", Content(c));

        (_, c) = New();
        c.StrokeRoundedRect(10, 20, 100, 50, 10);
        Equal("rounded rectangle",
            "20 20 m 100 20 l 105.5228 20 110 24.4772 110 30 c 110 60 l 110 65.5228 105.5228 70 100 70 c 20 70 l 14.4772 70 10 65.5228 10 60 c 10 30 l 10 24.4772 14.4772 20 20 20 c h S\n",
            Content(c));

        (_, c) = New();
        c.FillRoundedRect(0, 0, 40, 10, 99);
        Check("a radius larger than half the shorter side is cut to it", Content(c).StartsWith("5 0 m 35 0 l ", StringComparison.Ordinal), Content(c));

        (_, c) = New();
        c.FillRoundedRect(1, 2, 3, 4, 0);
        Equal("radius 0 is a plain rectangle", "1 2 3 4 re f\n", Content(c));

        (_, c) = New();
        c.FillPolygon((0, 0), (10, 0), (5, 8));
        c.StrokePolygon([(1, 1), (2, 1), (2, 2), (1, 2)]);
        Equal("polygons", "0 0 m 10 0 l 5 8 l h f\n1 1 m 2 1 l 2 2 l 1 2 l h S\n", Content(c));
    }

    private static void StrokeStyle()
    {
        var (_, c) = New();
        c.SetDash(3, 2);
        c.SetLineCap(LineCap.Round);
        c.SetLineJoin(LineJoin.Bevel);
        c.Line(0, 0, 10, 0);
        c.SetDash();
        c.SetLineCap(LineCap.Butt);
        c.SetLineJoin(LineJoin.Miter);
        Equal("dash, cap and join", "[3 2] 0 d\n1 J\n2 j\n0 0 m 10 0 l S\n[] 0 d\n0 J\n0 j\n", Content(c));

        (_, c) = New();
        c.SetDash(1.5);
        c.SetLineCap(LineCap.Square);
        c.SetLineJoin(LineJoin.Round);
        Equal("one dash length, square cap, round join", "[1.5] 0 d\n2 J\n1 j\n", Content(c));
    }

    private static void BadArguments()
    {
        var (_, c) = New();
        Throws<ArgumentOutOfRangeException>("negative dash", () => c.SetDash(3, -1));
        Throws<ArgumentOutOfRangeException>("NaN dash", () => c.SetDash(double.NaN));
        Throws<ArgumentException>("all-zero dash", () => c.SetDash(0, 0));
        Throws<ArgumentOutOfRangeException>("unknown cap", () => c.SetLineCap((LineCap)3));
        Throws<ArgumentOutOfRangeException>("unknown join", () => c.SetLineJoin((LineJoin)(-1)));
        Throws<ArgumentOutOfRangeException>("negative radius", () => c.FillRoundedRect(0, 0, 10, 10, -1));
        Throws<ArgumentOutOfRangeException>("NaN radius", () => c.StrokeRoundedRect(0, 0, 10, 10, double.NaN));
        Throws<ArgumentOutOfRangeException>("ellipse with NaN", () => c.FillEllipse(0, double.NaN, 1, 1));
        Throws<ArgumentException>("polygon of two points", () => c.FillPolygon((0, 0), (1, 1)));
        Throws<ArgumentOutOfRangeException>("polygon with infinity", () => c.StrokePolygon((0, 0), (1, 1), (double.PositiveInfinity, 0)));
        Check("refused calls wrote nothing", c.IsEmpty);
    }

    private static void RoundedBox()
    {
        var doc = new PdfDocument();
        var style = new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 10);
        var grey = new Color(0.9, 0.9, 0.9);

        string Draw(Element e)
        {
            PdfCanvas canvas = doc.AddPage(200, 200).Canvas;
            e.Layout(100, 200).Fragment!.Draw(canvas, 10, 10);
            return Content(canvas);
        }

        string square = Draw(new Box(new TextBlock("Total", style)) { Background = grey, BorderColor = Color.Black });
        Check("a box without a radius still draws rectangles", square.Contains(" re f\n") && square.Contains(" re S\n") && !square.Contains(" c "), square);

        string round = Draw(new Box(new TextBlock("Total", style)) { Background = grey, BorderColor = Color.Black, CornerRadius = 4 });
        Check("a box with a radius fills and strokes a rounded path", round.Contains("14 10 m 106 10 l") && round.Contains(" c h f\n") && round.Contains(" c h S\n") && !round.Contains(" re "), round);

        string chained = Draw(new TextBlock("Total", style).Padding(4).Background(grey, 3).Border(Color.Black, 1, 3));
        Check("the modifiers take a radius", chained.Contains(" c h f\n") && chained.Contains(" c h S\n"), chained);

        // A box split over two pages keeps its radius on the second part.
        var tall = new Box(new Column(Enumerable.Range(0, 30).Select(i => (Element)new TextBlock("Line " + i, style)).ToArray())) { Background = grey, CornerRadius = 5 };
        LayoutResult first = tall.Layout(100, 100);
        Equal("the tall box splits", LayoutStatus.Partial, first.Status);
        Equal("the remainder keeps the radius", 5.0, ((Box)first.Remainder!).CornerRadius);

        Throws<ArgumentOutOfRangeException>("negative corner radius", () => new Box(new Spacer(1)) { CornerRadius = -1 });
        Throws<ArgumentOutOfRangeException>("NaN corner radius", () => new Box(new Spacer(1)) { CornerRadius = double.NaN });
    }

    /// <summary>A viewer's opinion: the shapes land where the canvas coordinates say.</summary>
    private static void Rendered()
    {
        var doc = new PdfDocument();
        PdfCanvas c = doc.AddPage(100, 100).Canvas;
        c.SetFillColor(new Color(1, 0, 0));
        c.FillEllipse(10, 10, 30, 30);
        c.SetFillColor(new Color(0, 0, 1));
        c.FillRoundedRect(50, 10, 40, 30, 10);
        c.SetFillColor(new Color(0, 0.6, 0));
        c.MoveTo(10, 90); c.LineTo(50, 60); c.LineTo(90, 90);
        c.Fill();
        c.SetLineWidth(2);
        c.SetDash(10, 10);
        c.Line(0, 50, 100, 50);
        byte[] pdf = doc.ToArray();
        External.QpdfClean("canvas shapes", pdf);
        if (External.Render(pdf) is not { } px) return;
        (byte R, byte G, byte B) At(int x, int y) { int i = (y * px.Width + x) * 3; return (px.Rgb[i], px.Rgb[i + 1], px.Rgb[i + 2]); }
        Check("the ellipse is filled at its centre", At(25, 25) is { R: > 200, G: < 60, B: < 60 }, At(25, 25).ToString());
        Check("the ellipse leaves its bounding box's corner empty", At(11, 11) is { R: > 200, G: > 200, B: > 200 }, At(11, 11).ToString());
        Check("the rounded rectangle is filled inside", At(70, 25) is { R: < 60, B: > 200 }, At(70, 25).ToString());
        Check("the rounded rectangle's corner is cut", At(51, 11) is { R: > 200, G: > 200, B: > 200 }, At(51, 11).ToString());
        Check("the triangle path is filled", At(50, 80) is { R: < 60, G: > 100, B: < 60 }, At(50, 80).ToString());
        Check("a dash is drawn", At(5, 50) is { R: < 80, G: < 80, B: < 80 }, At(5, 50).ToString());
        Check("a gap is left", At(15, 50) is { R: > 200, G: > 200, B: > 200 }, At(15, 50).ToString());
    }
}
