using System.Text;
using Arkki.Pdf.Internal;
using Arkki.Pdf.Reading;
using Arkki.Pdf.Redaction;

namespace Arkki.Pdf.Svg;

// Gradients and patterns.
internal sealed partial class SvgRenderer
{
    private readonly record struct Stop(double At, Color Color, double Alpha);

    /// <summary>An attribute of a gradient or pattern, or of the one it says it continues.</summary>
    private string? Inherited(SvgNode server, string name)
    {
        SvgNode? n = server;
        for (int i = 0; i < 32 && n is not null; i++, n = Find(n.Href))
            if (n.Attribute(name) is { } v && (n.Name == server.Name || name is "gradientUnits" or "gradientTransform" or "spreadMethod")) return v;
        return null;
    }

    private Source? Gradient(SvgNode g, SvgNode node, SvgStyle style, double opacity)
    {
        List<Stop> stops = Stops(g);
        if (stops.Count == 0) return null;
        if (stops.Count == 1) return Flat(stops[0], opacity);
        bool own = Inherited(g, "gradientUnits") == "userSpaceOnUse";
        Affine place = SvgValues.Transform(g, Inherited(g, "gradientTransform"));
        if (!own)
        {
            // A line has no box to spread a gradient over, and is then not painted.
            if (Bounds(node, style) is not { } box || box.X1 <= box.X0 || box.Y1 <= box.Y0) return null;
            place = place.Then(new Affine(box.X1 - box.X0, 0, 0, box.Y1 - box.Y0, box.X0, box.Y0));
        }
        if (!Geom.TryInvert(place, out Affine back)) return Flat(stops[^1], opacity);
        SvgValues.Units units = own ? _viewport : new(16, 1, 1);
        double V(string name, string missing, SvgValues.Side side) => SvgValues.Length(g, Inherited(g, name) ?? missing, units, side);

        double[] line;
        if (g.Name == "linearGradient")
        {
            line = [V("x1", "0%", SvgValues.Side.X), V("y1", "0%", SvgValues.Side.Y), V("x2", "100%", SvgValues.Side.X), V("y2", "0%", SvgValues.Side.Y)];
            if (line[0] == line[2] && line[1] == line[3]) return Flat(stops[^1], opacity);
        }
        else
        {
            double cx = V("cx", "50%", SvgValues.Side.X), cy = V("cy", "50%", SvgValues.Side.Y), r = V("r", "50%", SvgValues.Side.Other), fr = V("fr", "0", SvgValues.Side.Other);
            if (r <= 0) return Flat(stops[^1], opacity);
            double fx = Inherited(g, "fx") is null ? cx : V("fx", "", SvgValues.Side.X), fy = Inherited(g, "fy") is null ? cy : V("fy", "", SvgValues.Side.Y);
            // A focus outside the circle is moved to its edge; right on it a viewer would divide by nothing.
            double far = Math.Sqrt((fx - cx) * (fx - cx) + (fy - cy) * (fy - cy)), most = Math.Max(0, r - fr) * 0.999;
            if (far > most) (fx, fy) = (cx + (fx - cx) * most / far, cy + (fy - cy) * most / far);
            line = [fx, fy, Math.Clamp(fr, 0, r), cx, cy, r];
        }
        string spread = Inherited(g, "spreadMethod") ?? "pad";
        if (spread is "repeat" or "reflect") Repeat(ref line, stops, Mapped(Reach(node, style), back), spread == "reflect");

        string head = $"<< /ShadingType {(line.Length == 4 ? 2 : 3)} /Coords [{string.Join(' ', line.Select(Text))}] /Extend [true true]";
        bool fades = stops.Any(s => s.Alpha != stops[0].Alpha);
        int pattern = Add(PatternBody(place.Then(_out.Ctm), $"{head} /ColorSpace /DeviceRGB /Function {Function(stops, s => Rgb(s.Color))} >>"));
        int? mask = null;
        if (fades)
        {
            int shading = Add($"{head} /ColorSpace /DeviceGray /Function {Function(stops, s => Level(s.Alpha))} >>");
            mask = SoftMask("/Luminosity", Group(() =>
            {
                _out.Concat(place);
                _out.Op(_out.Name("Shading", shading) + " sh");
            }, " /CS /DeviceGray"));
        }
        return new Source("", "Pattern", pattern, fades ? opacity : opacity * stops[0].Alpha, mask);
    }

    /// <summary>As far as an element can be painted: its box with its lines, or all that is seen.</summary>
    private Rect Reach(SvgNode node, SvgStyle style)
    {
        Rect seen = Seen();
        if (Bounds(node, style) is not { } box) return seen;
        double more = style.Stroke.Draws || style.Stroke.Id is not null ? style.StrokeWidth * Math.Max(style.MiterLimit, 1.5) / 2 : 0;
        Rect r = seen.Intersect(new Rect(box.X0 - more, box.Y0 - more, box.X1 + more, box.Y1 + more));
        return r.X0 < r.X1 && r.Y0 < r.Y1 ? r : seen;
    }

    private static Source Flat(Stop stop, double opacity) => new(Rgb(stop.Color), "", 0, stop.Alpha * opacity, null);

    private static string PatternBody(Affine m, string shading) =>
        $"<< /Type /Pattern /PatternType 2 /Matrix [{string.Join(' ', ((double[])[m.A, m.B, m.C, m.D, m.E, m.F]).Select(Text))}] /Shading {shading} >>";

    private List<Stop> Stops(SvgNode g)
    {
        SvgNode? n = g;
        for (int i = 0; i < 32 && n is not null && !n.Children.Any(c => c.Name == "stop"); i++) n = Find(n.Href);
        var stops = new List<Stop>();
        if (n is null) return stops;
        double last = 0;
        foreach (SvgNode s in n.Children.Where(c => c.Name == "stop"))
        {
            last = Math.Max(last, s.Attribute("offset") is { } o ? SvgValues.Share(s, o) : 0);
            // currentColor is the stop's colour, which it has from the gradient and what is around that.
            Color current = _options.CurrentColor;
            for (SvgNode? up = s; up is not null; up = up.Parent)
                if (up.Property("color") is { } c && c is not "inherit" && !c.Equals("currentColor", StringComparison.OrdinalIgnoreCase)) { current = SvgColors.Parse(up, c, current).Color; break; }
            var (color, alpha) = SvgColors.Parse(s, s.Property("stop-color") ?? "black", current);
            stops.Add(new(last, Seen(color), alpha * (s.Property("stop-opacity") is { } a ? SvgValues.Share(s, a) : 1)));
        }
        Count(stops.Count / 16);
        return stops;
    }

    /// <summary>A PDF gradient goes on in its last colour, so one that repeats is written out as far as it can be seen.</summary>
    private void Repeat(ref double[] line, List<Stop> stops, Rect seen, bool reflect)
    {
        int from = 0, to = 1;
        Pt[] corners = [new(seen.X0, seen.Y0), new(seen.X1, seen.Y0), new(seen.X1, seen.Y1), new(seen.X0, seen.Y1)];
        if (line.Length == 4)
        {
            double dx = line[2] - line[0], dy = line[3] - line[1], length = dx * dx + dy * dy;
            foreach (Pt p in corners)
            {
                double t = ((p.X - line[0]) * dx + (p.Y - line[1]) * dy) / length;
                (from, to) = (Math.Min(from, (int)Math.Floor(Math.Clamp(t, -200, 200))), Math.Max(to, (int)Math.Ceiling(Math.Clamp(t, -200, 200))));
            }
            line = [line[0] + from * dx, line[1] + from * dy, line[0] + to * dx, line[1] + to * dy];
        }
        else
        {
            double dx = line[3] - line[0], dy = line[4] - line[1], grows = line[5] - line[2];
            double speed = grows - Math.Sqrt(dx * dx + dy * dy);
            foreach (Pt p in corners)
            {
                double x = p.X - line[0], y = p.Y - line[1];
                to = Math.Max(to, (int)Math.Ceiling(Math.Clamp((Math.Sqrt(x * x + y * y) - line[2]) / Math.Max(speed, 1e-9), 1, 200)));
            }
            line = [line[0], line[1], line[2], line[0] + to * dx, line[1] + to * dy, line[2] + to * grows];
        }
        Count(stops.Count / 16 * (to - from));
        // A round runs from 0 to 1: before its first stop it has that stop's colour, and after its last that one's, so
        // that the colours of two rounds meet at an edge and do not run into each other.
        Stop[] one = [.. stops[0].At > 0 ? [stops[0] with { At = 0 }] : (Stop[])[], .. stops, .. stops[^1].At < 1 ? [stops[^1] with { At = 1 }] : (Stop[])[]];
        stops.Clear();
        double count = to - from;
        for (int i = from; i < to; i++)
        {
            bool turned = reflect && (i & 1) != 0;
            foreach (Stop s in turned ? one.Reverse() : one) stops.Add(s with { At = (i - from + (turned ? 1 - s.At : s.At)) / count });
            // Up to where the next copy starts the last colour goes on.
        }
    }

    /// <summary>The function from a place along a gradient, 0 to 1, to its colour.</summary>
    private static string Function(List<Stop> stops, Func<Stop, string> value)
    {
        // Several stops at the very end: the last is the colour after the gradient, and the others end just before it.
        // The same at the start, where the first is the colour before it.
        const double Step = 1e-6;
        stops = [.. stops];
        for (int i = stops.Count - 2; i >= 0 && stops[i].At >= 1 && stops[^1].At >= 1; i--) stops[i] = stops[i] with { At = 1 - Step };
        for (int i = 1; i < stops.Count && stops[i].At <= 0 && stops[0].At <= 0; i++) stops[i] = stops[i] with { At = Step };
        var parts = new List<(double To, string From, string Until)>();
        if (stops[0].At > 0) parts.Add((stops[0].At, value(stops[0]), value(stops[0])));
        for (int i = 1; i < stops.Count; i++)
            if (stops[i].At > stops[i - 1].At) parts.Add((stops[i].At, value(stops[i - 1]), value(stops[i])));
        if (parts.Count == 0 || parts[^1].To < 1) parts.Add((1, value(stops[^1]), value(stops[^1])));
        static string One(string from, string until) => $"<< /FunctionType 2 /Domain [0 1] /C0 [{from}] /C1 [{until}] /N 1 >>";
        if (parts.Count == 1) return One(parts[0].From, parts[0].Until);
        var b = new StringBuilder("<< /FunctionType 3 /Domain [0 1] /Functions [");
        foreach (var (_, from, until) in parts) b.Append(One(from, until)).Append(' ');
        b.Append("] /Bounds [").AppendJoin(' ', parts.SkipLast(1).Select(p => Text(p.To))).Append("] /Encode [").AppendJoin(' ', parts.Select(_ => "0 1")).Append("] >>");
        return b.ToString();
    }

    private Source? Pattern(SvgNode p, SvgNode node, SvgStyle style, double opacity)
    {
        SvgNode? holder = p;
        for (int i = 0; i < 32 && holder is not null && holder.Children.All(c => c.Name[0] == '#'); i++) holder = Find(holder.Href);
        if (holder is null) return null;
        // The attributes of the patterns it continues are put on a copy, which is then read like any other.
        var all = new SvgNode("pattern", p.Parent, p.Line);
        foreach (string name in (string[])["x", "y", "width", "height", "viewBox", "preserveAspectRatio", "patternUnits", "patternContentUnits", "patternTransform"])
            if (Inherited(p, name) is { } v) all.Attributes[name] = v;
        Rect tile = Area(all, "patternUnits", node, style, "0", "0");
        double width = tile.X1 - tile.X0, height = tile.Y1 - tile.Y0;
        if (!(width > 0 && height > 0)) return null;
        if (!_active.Add(holder)) throw p.Damaged("the pattern is painted with itself");

        Affine place = new Affine(1, 0, 0, 1, tile.X0, tile.Y0).Then(SvgValues.Transform(p, all.Attribute("patternTransform"))).Then(_out.Ctm);
        // What the pattern holds is placed from the corner of the tile (SVG 1.1, 13.3), wherever on the page the tile
        // starts: in the units of the drawing, or in parts of the box of what is painted, which gives only the size.
        Rect? box = SvgValues.ViewBox(all);
        Affine content = Affine.Identity;
        if (box is not null) content = SvgValues.Fit(all, box, width, height);
        else if (all.Attribute("patternContentUnits") == "objectBoundingBox")
        {
            Affine units = ContentUnits(all, "patternContentUnits", node, style);
            content = new Affine(units.A, units.B, units.C, units.D, 0, 0);
        }
        var (outer, region) = (_out, _region);
        (_out, _region) = (new SvgStream(), new Rect(0, 0, width, height));
        _out.Concat(content);
        Children(holder, new SvgStyle { Current = _options.CurrentColor }.Of(holder, _viewport));
        var b = new GraphicPiece.Builder().Ascii($"<< /Type /Pattern /PatternType 1 /PaintType 1 /TilingType 1 /BBox [{Box(_region)}] /XStep {Text(width)} /YStep {Text(height)}")
            .Ascii($" /Matrix [{string.Join(' ', ((double[])[place.A, place.B, place.C, place.D, place.E, place.F]).Select(Text))}]");
        _out.WriteResources(b);
        int pattern = Add(b.Build(Pack(_out.Out.Span, b)));
        (_out, _region) = (outer, region);
        _active.Remove(holder);
        return new Source("", "Pattern", pattern, opacity, null);
    }
}
