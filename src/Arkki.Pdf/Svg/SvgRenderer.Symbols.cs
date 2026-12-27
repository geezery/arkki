using Arkki.Pdf.Reading;
using Arkki.Pdf.Redaction;

namespace Arkki.Pdf.Svg;

// Copies of other elements, markers on lines, and pictures inside the file.
internal sealed partial class SvgRenderer
{
    private void Use(SvgNode node, SvgStyle style)
    {
        if (Find(node.Href) is not { } target) return;
        if (!_active.Add(target)) throw node.Damaged("it draws itself");
        _out.Save();
        _out.Concat(Moved(node));
        if (target.Name is "symbol" or "svg")
        {
            double w = SvgValues.Length(node, "width", _viewport, SvgValues.Side.X, SvgValues.Length(target, "width", _viewport, SvgValues.Side.X, _viewport.Width));
            double h = SvgValues.Length(node, "height", _viewport, SvgValues.Side.Y, SvgValues.Length(target, "height", _viewport, SvgValues.Side.Y, _viewport.Height));
            Element(target, style, () => Inside(target, style.Of(target, _viewport), w, h, clip: true));
        }
        else Element(target, style);
        _out.Restore();
        _active.Remove(target);
    }

    private void Markers(SvgNode node, SvgPath path, SvgStyle style)
    {
        if (style.MarkerStart is null && style.MarkerMid is null && style.MarkerEnd is null) return;
        int last = path.Joints.Count - 1;
        for (int i = 0; i <= last; i++)
        {
            string? id = i == 0 ? style.MarkerStart : i == last ? style.MarkerEnd : style.MarkerMid;
            if (Find(id) is not { Name: "marker" } marker) continue;
            int step = path.Joints[i];
            Marker(marker, style, path.Steps[step].P, Direction(path, step, i == 0, i == last), start: i == 0);
        }
    }

    /// <summary>The direction of a path at the end of a step: halfway between how it arrives and how it leaves.</summary>
    private static double Direction(SvgPath path, int step, bool first, bool last)
    {
        Pt? In(int i)
        {
            if (i <= 0 || path.Steps[i].Op == 'M') return null;
            SvgPath.Step s = path.Steps[i];
            Pt from = path.Steps[i - 1].P;
            foreach (Pt p in s.Op == 'C' ? (Pt[])[s.C2, s.C1, from] : [from]) if (!p.Near(s.P)) return s.P - p;
            return null;
        }
        Pt? Out(int i)
        {
            if (i + 1 >= path.Steps.Count || path.Steps[i + 1].Op == 'M') return null;
            SvgPath.Step s = path.Steps[i + 1];
            Pt from = path.Steps[i].P;
            foreach (Pt p in s.Op == 'C' ? (Pt[])[s.C1, s.C2, s.P] : [s.P]) if (!p.Near(from)) return p - from;
            return null;
        }
        // At a closed end the path goes on along its first line.
        Pt? arrives = first ? null : In(step), leaves = last && path.Steps[step].Op != 'Z' ? null : path.Steps[step].Op == 'Z' ? Out(path.Steps.FindLastIndex(step, s => s.Op == 'M')) : Out(step);
        if (arrives is not { } a) return leaves is { } l ? Math.Atan2(l.Y, l.X) : 0;
        if (leaves is not { } b) return Math.Atan2(a.Y, a.X);
        double la = Math.Sqrt(a.X * a.X + a.Y * a.Y), lb = Math.Sqrt(b.X * b.X + b.Y * b.Y);
        double x = a.X / la + b.X / lb, y = a.Y / la + b.Y / lb;
        return Math.Abs(x) + Math.Abs(y) < 1e-9 ? Math.Atan2(a.X, -a.Y) : Math.Atan2(y, x);
    }

    private void Marker(SvgNode marker, SvgStyle style, Pt at, double direction, bool start)
    {
        double V(string name, double missing, SvgValues.Side side) => SvgValues.Length(marker, name, _viewport, side, missing);
        double width = V("markerWidth", 3, SvgValues.Side.X), height = V("markerHeight", 3, SvgValues.Side.Y);
        if (!(width > 0 && height > 0)) return;
        string orient = marker.Attribute("orient") ?? "0";
        double degrees = orient is "auto" or "auto-start-reverse" ? direction * 180 / Math.PI + (start && orient != "auto" ? 180 : 0) : SvgValues.Transform(marker, $"rotate({orient})") is var r ? Math.Atan2(r.B, r.A) * 180 / Math.PI : 0;
        double scale = marker.Attribute("markerUnits") == "userSpaceOnUse" ? 1 : style.StrokeWidth;
        Rect? box = SvgValues.ViewBox(marker);
        Affine fit = SvgValues.Fit(marker, box, width, height);
        // The point refX, refY of the marker's drawing goes on the line; the viewport is only what is seen of it.
        Pt point = fit.Apply(V("refX", 0, SvgValues.Side.X), V("refY", 0, SvgValues.Side.Y));
        if (!_active.Add(marker)) throw marker.Damaged("it marks itself");
        _out.Save();
        _out.Concat(new Affine(1, 0, 0, 1, -point.X, -point.Y).Then(new Affine(scale, 0, 0, scale, 0, 0)).Then(SvgValues.Rotation(degrees)).Then(new Affine(1, 0, 0, 1, at.X, at.Y)));
        // A marker is styled by where it is written, not by the line it is on.
        SvgStyle own = new SvgStyle { Current = _options.CurrentColor };
        foreach (SvgNode a in Above(marker)) own = own.Of(a, _viewport);
        own = own with { MarkerStart = null, MarkerMid = null, MarkerEnd = null };
        Element(marker, own, () => Inside(marker, own.Of(marker, _viewport), width, height, clip: true));
        _out.Restore();
        _active.Remove(marker);
    }

    private static IEnumerable<SvgNode> Above(SvgNode node)
    {
        var up = new List<SvgNode>();
        for (SvgNode? n = node.Parent; n is not null; n = n.Parent) up.Add(n);
        up.Reverse();
        return up;
    }

    private const long MaxPicture = 64_000_000;

    private readonly Dictionary<SvgNode, (int Target, PdfImage Image)> _images = [];

    private void Image(SvgNode node)
    {
        if (node.Attribute("href") is not { } link) return;
        if (!link.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) throw node.Unsupported($"a link to another file ('{SvgNode.Short(link)}')");
        if (!_images.TryGetValue(node, out var known))
        {
            int comma = link.IndexOf(',');
            if (comma < 0 || !link[..comma].EndsWith(";base64", StringComparison.OrdinalIgnoreCase) || !(link.StartsWith("data:image/png", StringComparison.OrdinalIgnoreCase) || link.StartsWith("data:image/jp", StringComparison.OrdinalIgnoreCase)))
                throw node.Unsupported($"a picture that is not PNG or JPEG in base64 ('{SvgNode.Short(link)}')");
            byte[] data;
            try { data = Convert.FromBase64String(Uri.UnescapeDataString(link[(comma + 1)..])); }
            catch (FormatException) { throw node.Damaged("the picture is not base64"); }
            // A PNG says its size at its start, and a few bytes can say billions of pixels, which would all be made room for.
            if (data.Length >= 24 && data.AsSpan(1, 3).SequenceEqual("PNG"u8)
                && (long)System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(16)) * System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(20)) > MaxPicture)
                throw new InvalidDataException($"The SVG file has a picture of more pixels than any drawing holds ({node.Where}).");
            PdfImage loaded = PdfImage.Load(data);
            _externals.Add(loaded.Write);
            _images.Add(node, known = (-_externals.Count, loaded));
        }
        PdfImage image = known.Image;
        _transparent |= image.HasSoftMask;
        _cmyk |= image.IsCmyk;
        double X(string name, double missing) => SvgValues.Length(node, name, _viewport, SvgValues.Side.X, missing);
        double Y(string name, double missing) => SvgValues.Length(node, name, _viewport, SvgValues.Side.Y, missing);
        double width = X("width", double.NaN), height = Y("height", double.NaN);
        if (double.IsNaN(width)) width = double.IsNaN(height) ? image.Width : height * image.Width / image.Height;
        if (double.IsNaN(height)) height = width * image.Height / image.Width;
        if (!(width > 0 && height > 0)) return;
        _out.Save();
        Alpha(1, 1); // a picture is painted with the opacity of fills, and that of the shape before it is still set
        _out.Concat(new Affine(1, 0, 0, 1, X("x", 0), Y("y", 0)));
        Clip(SvgPath.Rectangle(0, 0, width, height), false);
        _out.Concat(SvgValues.Fit(node, new Rect(0, 0, image.Width, image.Height), width, height));
        var (a, b, c, d, e, f) = PdfCanvas.Upright(image.Orientation);
        double w = image.Width, h = image.Height;
        _out.Concat(new Affine(a * w, b * h, c * w, d * h, e * w, f * h));
        _out.Op(_out.Name("XObject", known.Target) + " Do");
        _out.Restore();
    }
}
