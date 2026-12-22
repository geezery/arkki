using Arkki.Pdf;
using Arkki.Pdf.Reading;
using Arkki.Pdf.Redaction;
using static Arkki.Tests.Assert;
using static Arkki.Tests.RedactionTextTests;

namespace Arkki.Tests;

/// <summary>Paths are cut at an area's edge: what lay inside leaves the path's data, what lay outside is painted as before.</summary>
internal static class RedactionPathTests
{
    public static void Run()
    {
        StrokeCrossing();
        CurveCrossing();
        Fills();
        TurnedAndDashed();
        ClipsPatternsShadings();
    }

    /// <summary>One painting of a path: its operator and its subpaths sampled densely along every segment, in default space.</summary>
    internal sealed record Painted(string Op, List<List<(double X, double Y)>> Subpaths, bool Closed);

    /// <summary>The paths a page paints, followed through q, Q and cm, as a viewer would draw them.</summary>
    internal static List<Painted> Paths(byte[] pdf, int boxes = 0, int pageIndex = 0)
    {
        PdfReader reader = PdfReader.Open(pdf);
        ReaderPage page = reader.Pages[pageIndex];
        var content = new MemoryStream();
        PdfValue? contents = reader.Resolve(page.Dict.Get("Contents"));
        foreach (PdfValue part in contents is PdfArray a ? a.Items : [contents!])
            if (reader.Resolve(part) is PdfStream s) { content.Write(reader.Decode(s)); content.WriteByte(10); }
        var tokens = new ContentTokenizer(content.ToArray(), 64, _ => null);
        var painted = new List<Painted>();
        var stack = new Stack<Affine>();
        Affine ctm = Affine.Identity;
        var subpaths = new List<List<(double, double)>>();
        bool closed = false;
        (double X, double Y) current = (0, 0);
        (double, double) T(double x, double y) => (ctm.A * x + ctm.C * y + ctm.E, ctm.B * x + ctm.D * y + ctm.F);
        while (tokens.Next(out ContentOp op))
        {
            double N(int i) => ((PdfNumber)op.Operands[i]).Value;
            switch (op.Name)
            {
                case "q": stack.Push(ctm); break;
                case "Q": if (stack.Count > 0) ctm = stack.Pop(); break;
                case "cm": ctm = new Affine(N(0), N(1), N(2), N(3), N(4), N(5)).Then(ctm); break;
                case "m": subpaths.Add([T(N(0), N(1))]); current = (N(0), N(1)); break;
                case "l": subpaths[^1].Add(T(N(0), N(1))); current = (N(0), N(1)); break;
                case "re":
                    subpaths.Add([T(N(0), N(1)), T(N(0) + N(2), N(1)), T(N(0) + N(2), N(1) + N(3)), T(N(0), N(1) + N(3)), T(N(0), N(1))]);
                    break;
                case "c":
                    for (int k = 1; k <= 64; k++)
                    {
                        double t = k / 64.0, u = 1 - t;
                        double x = u * u * u * current.X + 3 * u * u * t * N(0) + 3 * u * t * t * N(2) + t * t * t * N(4);
                        double y = u * u * u * current.Y + 3 * u * u * t * N(1) + 3 * u * t * t * N(3) + t * t * t * N(5);
                        subpaths[^1].Add(T(x, y));
                    }
                    current = (N(4), N(5));
                    break;
                case "h": closed = true; if (subpaths.Count > 0) subpaths[^1].Add(subpaths[^1][0]); break;
                case "S" or "s" or "f" or "F" or "f*" or "B" or "B*" or "b" or "b*" or "n":
                    painted.Add(new Painted(op.Name, subpaths, closed));
                    subpaths = [];
                    closed = false;
                    break;
            }
        }
        // The boxes the redaction paints over its areas come last: they are not the page's own paths.
        return painted.Take(painted.Count - boxes).ToList();
    }

    /// <summary>True when a segment's stretch lies inside the rectangle (default space) by more than a hundredth of a point.</summary>
    internal static bool AnyInside(IEnumerable<Painted> paths, double x0, double y0, double x1, double y1, string? op = null)
    {
        foreach (Painted p in paths.Where(p => op is null || p.Op == op))
            foreach (var sp in p.Subpaths)
                for (int i = 0; i + 1 < sp.Count; i++)
                    for (int k = 0; k <= 16; k++)
                    {
                        double x = sp[i].X + (sp[i + 1].X - sp[i].X) * k / 16, y = sp[i].Y + (sp[i + 1].Y - sp[i].Y) * k / 16;
                        if (x > x0 + 0.01 && x < x1 - 0.01 && y > y0 + 0.01 && y < y1 - 0.01) return true;
                    }
        return false;
    }

    /// <summary>Whether the paths painted with a fill operator cover a point, by the nonzero or the even-odd rule.</summary>
    internal static bool Covers(IEnumerable<Painted> paths, double px, double py)
    {
        foreach (Painted p in paths.Where(p => p.Op is "f" or "F" or "f*" or "B" or "B*" or "b" or "b*"))
        {
            int winding = 0, crossings = 0;
            foreach (var sp in p.Subpaths)
                for (int i = 0; i < sp.Count; i++)
                {
                    var (ax, ay) = sp[i];
                    var (bx, by) = sp[(i + 1) % sp.Count];
                    if ((ay <= py) == (by <= py)) continue;
                    double x = ax + (py - ay) / (by - ay) * (bx - ax);
                    if (x <= px) continue;
                    crossings++;
                    winding += by > ay ? 1 : -1;
                }
            if (p.Op.EndsWith('*') ? crossings % 2 == 1 : winding != 0) return true;
        }
        return false;
    }

    private static void StrokeCrossing()
    {
        // A rule across the area keeps both its ends, and nothing between the area's edges.
        byte[] source = Page("2 w 50 700 m 300 700 l S");
        PdfRedactionResult result = PdfRedactor.Redact(source, plan => plan.Area(0, 100, 95, 100, 10));
        var paths = Paths(result.Pdf, 1).Where(p => p.Op == "S").ToList();
        Check("stroke: nothing of it inside the area", !AnyInside(paths, 100, 695, 200, 705));
        var points = paths.SelectMany(p => p.Subpaths).SelectMany(s => s).ToList();
        Check("stroke: both ends stay", points.Any(p => Math.Abs(p.X - 50) < 1e-6) && points.Any(p => Math.Abs(p.X - 300) < 1e-6));
        Check("stroke: cut at the area's edges", points.Any(p => Math.Abs(p.X - 100) < 1e-6) && points.Any(p => Math.Abs(p.X - 200) < 1e-6),
            string.Join(" ", points.Select(p => p.X)));
        Equal("stroke: counted", 1, result.Areas[0].Paths);
        string streams = DecodedStreams(result.Pdf);
        Check("stroke: no coordinate of the removed part in the bytes", !streams.Contains("150 700"));

        // A path that does not reach into the area is written as it was.
        PdfRedactionResult untouched = PdfRedactor.Redact(Page("50 600 m 300 600 l S"), plan => plan.Area(0, 100, 95, 100, 10));
        Equal("stroke: a path outside is not cut", 0, untouched.Areas[0].Paths);
    }

    private static void CurveCrossing()
    {
        byte[] source = Page("50 650 m 150 750 150 550 300 650 c S");
        PdfRedactionResult result = PdfRedactor.Redact(source, plan => plan.Area(0, 120, 120, 80, 60));
        var paths = Paths(result.Pdf, 1);
        Check("curve: no point of it inside the area", !AnyInside(paths, 120, 620, 200, 680));
        Check("curve: split, not flattened", DecodedStreams(result.Pdf).Contains(" c\n"));
        var before = Paths(source).SelectMany(p => p.Subpaths).SelectMany(s => s).Where(p => p.X < 119 || p.X > 201).ToList();
        var after = paths.SelectMany(p => p.Subpaths).SelectMany(s => s).ToList();
        // Every point of the curve left of the area is on a kept piece: the nearest kept point is within a hair.
        double worst = before.Where(p => p.X < 100).Max(p => after.Min(q => Math.Abs(q.X - p.X) + Math.Abs(q.Y - p.Y)));
        Check("curve: what lies outside is painted as before", worst < 1.0, $"{worst}");
    }

    private static void Fills()
    {
        // A square whose right edge crosses the area, and a square with a hole under the even-odd rule.
        byte[] square = Page("100 100 m 400 100 l 400 400 l 100 400 l h f");
        PdfRedactionResult result = PdfRedactor.Redact(square, plan => plan.Area(0, 350, 500, 100, 100));
        var paths = Paths(result.Pdf, 1);
        Check("fill: no edge inside the area", !AnyInside(paths, 350, 200, 450, 300));
        Check("fill: still covers what it covered outside the area", Covers(paths, 200, 200) && Covers(paths, 380, 150) && Covers(paths, 380, 350));
        Check("fill: covers nothing new", !Covers(paths, 420, 250) && !Covers(paths, 50, 50));

        byte[] holed = Page("100 100 m 400 100 l 400 400 l 100 400 l h 150 150 m 250 150 l 250 250 l 150 250 l h f*");
        PdfRedactionResult evenOdd = PdfRedactor.Redact(holed, plan => plan.Area(0, 200, 550, 100, 100));
        var eo = Paths(evenOdd.Pdf, 1);
        Check("even-odd: no edge inside the area", !AnyInside(eo, 200, 150, 300, 250));
        Check("even-odd: the hole stays a hole, the ring stays filled", !Covers(eo, 175, 175) && Covers(eo, 120, 120) && Covers(eo, 320, 120) && Covers(eo, 175, 300));

        // A star that crosses itself, filled by the nonzero rule: the same coverage everywhere outside the area.
        byte[] star = Page("300 500 m 350 300 l 150 420 l 450 420 l 250 300 l h f");
        var original = Paths(star);
        PdfRedactionResult starResult = PdfRedactor.Redact(star, plan => plan.Area(0, 280, 360, 60, 60));
        var cut = Paths(starResult.Pdf, 1);
        bool same = true;
        for (int x = 140; x <= 460; x += 7)
            for (int y = 290; y <= 510; y += 7)
            {
                if (x > 276 && x < 344 && y > 376 && y < 444) continue;
                same &= Covers(original, x + 0.5, y + 0.5) == Covers(cut, x + 0.5, y + 0.5);
            }
        Check("self-crossing fill: the same coverage outside the area", same);
        Check("self-crossing fill: nothing inside", !AnyInside(cut, 280, 380, 340, 440));
    }

    private static void TurnedAndDashed()
    {
        // A line drawn in a turned user space, and a dashed one: cut in their own space, at the area's edge on the page.
        byte[] source = Page("q 0.7071 0.7071 -0.7071 0.7071 300 300 cm 1 w 0 0 m 200 0 l S Q\n[5 3] 0 d 50 700 m 300 700 l S");
        PdfRedactionResult result = PdfRedactor.Redact(source, plan => { plan.Area(0, 330, 440, 40, 40); plan.Area(0, 100, 95, 100, 10); });
        var paths = Paths(result.Pdf, 2);
        Check("turned: nothing inside the area", !AnyInside(paths, 330, 320, 370, 360));
        Check("turned: both ends stay", paths.SelectMany(p => p.Subpaths).SelectMany(s => s).Any(p => Math.Abs(p.X - 300) < 1e-3 && Math.Abs(p.Y - 300) < 1e-3));
        Check("dashed: nothing inside the area", !AnyInside(paths, 100, 695, 200, 705));
        Check("dashed: the dash pattern stays", DecodedStreams(result.Pdf).Contains("[5 3] 0 d"));
    }

    private static void ClipsPatternsShadings()
    {
        byte[] clip = Page("q 50 50 m 300 50 l 300 300 l 50 300 l h W n 0 0 600 800 re f Q");
        PdfRedactionResult clipped = PdfRedactor.Redact(clip, plan => plan.Area(0, 250, 600, 100, 100));
        Check("clip: the clipping path loses its part in the area", !AnyInside(Paths(clipped.Pdf, 1).Where(p => p.Op == "n"), 250, 100, 350, 200));

        string pattern = HandMadePdf.Stream("/PatternType 1 /PaintType 1 /TilingType 1 /BBox [0 0 10 10] /XStep 10 /YStep 10 /Resources << >>", "0 0 5 5 re f");
        byte[] patterned = Page("/Pattern cs /P1 scn 100 100 m 400 100 l 400 400 l 100 400 l h f", "/Pattern << /P1 7 0 R >>", "", pattern);
        PdfRedactionResult patternResult = PdfRedactor.Redact(patterned, plan => plan.Area(0, 350, 500, 100, 100));
        Check("pattern: a pattern fill that reaches the area is not painted", Paths(patternResult.Pdf, 1).All(p => p.Op != "f"));
        Check("pattern: the unused pattern leaves the resources", !DecodedStreams(patternResult.Pdf).Contains("0 0 5 5 re f"));

        string shading = "<< /ShadingType 2 /ColorSpace /DeviceRGB /Coords [0 0 600 0] /Function << /FunctionType 2 /Domain [0 1] /C0 [1 0 0] /C1 [0 0 1] /N 1 >> >>";
        byte[] shaded = Page("q 100 100 200 200 re W n /Sh1 sh Q q 400 600 100 100 re W n /Sh1 sh Q", "/Shading << /Sh1 7 0 R >>", "", shading);
        PdfRedactionResult shadingResult = PdfRedactor.Redact(shaded, plan => plan.Area(0, 150, 550, 50, 50));
        Equal("shading: the one whose clip reaches the area goes", 1, shadingResult.Areas[0].OtherRemoved);
        Check("shading: the other stays", DecodedStreams(shadingResult.Pdf).Contains("/Sh1 sh"));
    }
}
