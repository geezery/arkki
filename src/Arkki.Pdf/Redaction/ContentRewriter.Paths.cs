using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Redaction;

// Paths: built in the page's default space as the operators come, and written back unchanged unless a stretch of them
// lies inside an area; then the fill (or clip) is clipped to the outside of the area and the stroke cut at its edge.
internal sealed partial class ContentRewriter
{
    private readonly List<Subpath> _path = [];
    private readonly List<ContentOp> _pathOps = [];
    private string? _pendingClip;
    private bool _afterClose; // the next segment starts a new subpath at the start of the one closed

    private void EndPathCheck(string what)
    {
        if (_pathOps.Count > 0) throw new InvalidDataException($"A path is interrupted by {what} before it is painted, which viewers read in different ways.");
    }

    private void PathConstruction(ContentOp op)
    {
        List<PdfValue> o = op.Operands;
        Pt P(int i) => _g.Ctm.Apply(((PdfNumber)o[i]).Value, ((PdfNumber)o[i + 1]).Value);
        if (_pathOps.Count + _path.Count > 1_000_000) throw new InvalidDataException("A path has more parts than any page draws.");
        _pathOps.Add(op);
        switch (op.Name)
        {
            case "m":
                _path.Add(new Subpath(P(0)));
                _afterClose = false;
                break;
            case "re":
            {
                double x = ((PdfNumber)o[0]).Value, y = ((PdfNumber)o[1]).Value, w = ((PdfNumber)o[2]).Value, h = ((PdfNumber)o[3]).Value;
                var sp = new Subpath(_g.Ctm.Apply(x, y));
                sp.Segments.Add(Segment.Line(_g.Ctm.Apply(x + w, y)));
                sp.Segments.Add(Segment.Line(_g.Ctm.Apply(x + w, y + h)));
                sp.Segments.Add(Segment.Line(_g.Ctm.Apply(x, y + h)));
                sp.Closed = true;
                _path.Add(sp);
                _afterClose = true;
                break;
            }
            case "h":
                if (_path.Count > 0) _path[^1].Closed = true;
                _afterClose = true;
                break;
            default:
            {
                Subpath sp = Current(op.Name == "l" ? P(0) : op.Name == "c" ? P(4) : P(2));
                Pt from = sp.End;
                sp.Segments.Add(op.Name switch
                {
                    "l" => Segment.Line(P(0)),
                    "c" => new Segment(true, P(0), P(2), P(4)),
                    "v" => new Segment(true, from, P(0), P(2)),
                    _ => new Segment(true, P(0), P(2), P(2)), // y: the second control point is the end
                });
                break;
            }
        }
    }

    /// <summary>The subpath a segment extends: after a close, a new one from the closed subpath's start.</summary>
    private Subpath Current(Pt fallback)
    {
        if (_path.Count == 0) _path.Add(new Subpath(fallback));
        else if (_afterClose)
        {
            _path.Add(new Subpath(_path[^1].Start));
            _afterClose = false;
        }
        return _path[^1];
    }

    private void Paint(ContentOp op)
    {
        string name = op.Name;
        if (name is "s" or "b" or "b*" && _path.Count > 0) _path[^1].Closed = true;
        bool fill = name is "f" or "F" or "f*" or "B" or "B*" or "b" or "b*";
        bool stroke = name is "S" or "s" or "B" or "B*" or "b" or "b*";
        bool evenOdd = name is "f*" or "B*" or "b*";
        string? clip = _pendingClip;
        _pendingClip = null;

        // A check allows the cut's own ends on the edge, a rounding away from it.
        var hits = _ctx.Areas.Where(a => PathGeometry.AnyInside(_path, _ctx.Checking ? a.Rect.Shrunk(Geom.Margin) : a.Rect)).ToList();
        // A tiling pattern's cells may hold words, also where the path goes all round the area and has no edge in it.
        if (_path.Count > 0 && Tiled(fill, stroke))
        {
            Rect bounds = PathGeometry.Bounds(_path);
            if (_g.Clip is { } inForce) bounds = bounds.Intersect(inForce);
            hits = [.. _ctx.Areas.Where(a => hits.Contains(a) || bounds.Meets(a.Rect.Shrunk(Geom.Margin)))];
        }
        if (hits.Count == 0)
        {
            foreach (ContentOp part in _pathOps) Emit(part);
            if (clip is not null) Emit(clip);
            Emit(op);
            Painted(fill, stroke);
            if ((fill || stroke) && _path.Count > 0)
            {
                // An area inside a filled shape cuts nothing of it, but what the tags say of the shape could tell what the box covers.
                if (!_ctx.Checking && _ctx.Reader.Structure is not null && (_marked.Count > 0 || _withinMarked) && _ctx.Areas.Any(a => PathGeometry.Bounds(_path).Meets(a.Rect.Shrunk(Geom.Margin)))) Remove();
                Keeps();
            }
        }
        else if (_ctx.Checking) Violation("A path");
        else
        {
            hits[0].Report.Paths++;
            Remove();
            bool pattern = fill && _g.FillPattern || stroke && _g.StrokePattern;
            bool invertible = Geom.TryInvert(_g.Ctm, out Affine toUser);
            List<Subpath>? region = fill || clip is not null ? Outside(_path, hits) : null;
            // A pattern's cells could hold what the area showed; a paint that reaches the area with one is not cut but
            // left out. With no inverse the path cannot be written back in its own space; it painted nothing visible.
            if (!pattern && invertible)
            {
                if (fill && region!.Count > 0)
                {
                    WritePath(region, toUser, evenOdd ? "f*" : "f");
                    Keeps();
                }
                if (stroke)
                {
                    List<Subpath> cut = _path;
                    foreach (RedactionArea a in hits)
                    {
                        cut = PathGeometry.CutStroke(cut, a.Rect);
                        Bounded(cut);
                    }
                    if (cut.Count > 0)
                    {
                        WritePath(cut, toUser, "S");
                        Keeps();
                    }
                }
            }
            if (clip is not null)
            {
                // The clip is set after the painting, as the original operator set it; an empty clip hides everything.
                if (invertible && region!.Count > 0) WritePath(region, toUser, clip, "n");
                else
                {
                    Emit("re", Zero, Zero, Zero, Zero);
                    Emit(clip);
                    Emit("n");
                }
            }
        }
        if (clip is not null)
        {
            Rect bounds = PathGeometry.Bounds(_path);
            _g = _g with { Clip = _g.Clip is { } c ? c.Intersect(bounds) : bounds };
        }
        _path.Clear();
        _pathOps.Clear();
        _afterClose = false;
    }

    /// <summary>True when the current fill or stroke colour is a tiling pattern, or one that cannot be told to be a shading.</summary>
    private bool Tiled(bool fill, bool stroke)
    {
        bool Tiling(string? name) => name is not null && !(_res.Lookup("Pattern", name) is PdfDict p && _ctx.Reader.Resolve(p.Get("PatternType")) is PdfNumber { Value: 2 });
        return fill && _g.FillPattern && Tiling(_g.FillPatternName) || stroke && _g.StrokePattern && Tiling(_g.StrokePatternName);
    }

    private static readonly PdfNumber Zero = new("0");

    private static List<Subpath> Outside(List<Subpath> path, List<RedactionArea> hits)
    {
        List<Subpath> region = path;
        foreach (RedactionArea a in hits)
        {
            if (PathGeometry.AnyInside(region, a.Rect)) region = PathGeometry.ClipOutside(region, a.Rect);
            Bounded(region);
        }
        return region;
    }

    /// <summary>Each area a fill is clipped by can make four pieces of each: a path that grows past any page's is refused.</summary>
    private static void Bounded(List<Subpath> path)
    {
        if (path.Sum(sp => (long)sp.Segments.Count + 1) > 4_000_000)
            throw new InvalidDataException("A path cut by the areas grows larger than any page draws.");
    }

    /// <summary>Writes subpaths back in user space, followed by the given painting operators.</summary>
    private void WritePath(List<Subpath> path, Affine toUser, params string[] ops)
    {
        if (_out is null) return;
        string P(Pt p)
        {
            Pt u = toUser.Apply(p);
            return Geom.Format(u.X) + " " + Geom.Format(u.Y);
        }
        foreach (Subpath sp in path)
        {
            _out.Raw(P(sp.Start) + " m\n");
            foreach (Segment s in sp.Segments)
                _out.Raw(s.Cubic ? $"{P(s.C1)} {P(s.C2)} {P(s.End)} c\n" : $"{P(s.End)} l\n");
            if (sp.Closed) _out.Raw("h\n");
        }
        foreach (string op in ops) _out.Raw(op + "\n");
    }
}
