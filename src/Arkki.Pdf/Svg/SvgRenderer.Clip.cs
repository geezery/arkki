using Arkki.Pdf.Reading;
using Arkki.Pdf.Redaction;

namespace Arkki.Pdf.Svg;

// The transformation, clipping, mask and opacity around an element.
internal sealed partial class SvgRenderer
{
    private void Scope(SvgNode node, SvgStyle style, Affine place, double opacity, Action draw)
    {
        SvgNode? clip = Find(SvgStyle.Reference(node, node.Property("clip-path"))), mask = Find(SvgStyle.Reference(node, node.Property("mask")));
        if (clip is not null && clip.Name != "clipPath") clip = null;
        if (mask is not null && mask.Name != "mask") mask = null;
        if (place == Affine.Identity && clip is null && mask is null && opacity == 1)
        {
            draw();
            return;
        }
        _out.Save();
        _out.Concat(place);
        if (clip is not null && Simple(clip, node, style) is { } outline)
        {
            Clip(outline.Path, outline.EvenOdd);
            clip = null;
        }
        if (clip is null && mask is null && opacity == 1) draw();
        else
        {
            // Everything inside fades as one picture, so that what lies under something else in it stays hidden.
            int form = Group(draw);
            Action paint = () => _out.Op(_out.Name("XObject", form) + " Do");
            if (mask is not null) Masked(mask, node, style, ref paint);
            if (clip is not null) Clipped(clip, node, style, ref paint);
            Alpha(opacity, opacity);
            paint();
        }
        _out.Restore();
    }

    /// <summary>Draws into a form of its own, whose space is the one drawn in now.</summary>
    private int Group(Action draw, string color = "")
    {
        _transparent = true;
        var (outer, region) = (_out, _region);
        Rect seen = Seen();
        (_out, _region) = (new SvgStream(), seen);
        draw();
        int form = Add(Form(_out, seen, color));
        (_out, _region) = (outer, region);
        return form;
    }

    private void Clip(SvgPath path, bool evenOdd)
    {
        if (path.Steps.Count == 0) path = SvgPath.Rectangle(0, 0, 0, 0); // a clip of nothing hides everything
        path.Write(_out.Out);
        _out.Op(evenOdd ? "W* n" : "W n");
    }

    /// <summary>The outline of a clip path that is one shape, which a PDF clips with as it is; null for any other.</summary>
    private (SvgPath Path, bool EvenOdd)? Simple(SvgNode clip, SvgNode node, SvgStyle around)
    {
        if (clip.Property("clip-path") is not (null or "none")) return null;
        SvgNode[] shapes = [.. clip.Children.Where(c => !Silent.Contains(c.Name) && c.Property("display") != "none")];
        if (shapes.Length == 0) return (new SvgPath(), false);
        if (shapes.Length > 1) return null;
        SvgStyle style = around.Of(clip, _viewport).Of(shapes[0], _viewport);
        SvgNode shape = shapes[0];
        Affine place = SvgValues.Transform(shape, shape.Property("transform"));
        if (shape.Property("clip-path") is not (null or "none")) return null;
        if (shape.Name == "use")
        {
            if (Find(shape.Href) is not { } target || target.Property("clip-path") is not (null or "none")) return null;
            place = SvgValues.Transform(target, target.Property("transform")).Then(Moved(shape)).Then(place);
            style = style.Of(target, _viewport);
            shape = target;
        }
        if (shape.Name is not ("path" or "rect" or "circle" or "ellipse" or "polygon" or "polyline") || !style.Visible) return null;
        SvgPath path = Shape(shape, style) ?? new SvgPath();
        return (path.Transformed(place.Then(ContentUnits(clip, "clipPathUnits", node, around))), ClipsEvenOdd(shape, shapes[0]));
    }

    private Affine Moved(SvgNode use) => new(1, 0, 0, 1, SvgValues.Length(use, "x", _viewport, SvgValues.Side.X, 0), SvgValues.Length(use, "y", _viewport, SvgValues.Side.Y, 0));

    /// <summary>From the units a clip path, a mask or a pattern draws in to the space of the element it is for.</summary>
    private Affine ContentUnits(SvgNode server, string attribute, SvgNode node, SvgStyle style)
    {
        Affine own = server.Name == "clipPath" ? SvgValues.Transform(server, server.Property("transform")) : Affine.Identity;
        if (server.Attribute(attribute) != "objectBoundingBox") return own;
        return Bounds(node, style) is { } box ? own.Then(new Affine(box.X1 - box.X0, 0, 0, box.Y1 - box.Y0, box.X0, box.Y0)) : new Affine(0, 0, 0, 0, 0, 0);
    }

    /// <summary>Clips with several shapes, or with text: what they cover together is where the element shows.</summary>
    private void Clipped(SvgNode clip, SvgNode node, SvgStyle style, ref Action paint)
    {
        if (!_active.Add(clip)) throw clip.Damaged("it clips itself");
        // A clip path can be clipped by another, and that by a third: a chain of them is as deep as elements inside elements.
        Count(1);
        if (++_depth > MaxDepth || !System.Runtime.CompilerServices.RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw new InvalidDataException("The SVG file nests what it draws deeper than any drawing does.");
        Action inner = paint;
        Affine units = ContentUnits(clip, "clipPathUnits", node, style);
        int form = Group(() =>
        {
            _out.Concat(units);
            SvgStyle covers = new() { FontSize = style.FontSize };
            Action all = () =>
            {
                foreach (SvgNode child in clip.Children)
                    if (!Silent.Contains(child.Name)) Element(Covering(child, ClipsEvenOdd(child, child)), covers.Of(clip, _viewport));
            };
            if (Find(SvgStyle.Reference(clip, clip.Property("clip-path"))) is { Name: "clipPath" } more)
            {
                int own = Group(all);
                Action both = () => _out.Op(_out.Name("XObject", own) + " Do");
                Clipped(more, clip, style, ref both);
                both();
            }
            else all();
        });
        int state = SoftMask("/Alpha", form);
        _depth--;
        _active.Remove(clip);
        paint = () =>
        {
            // Inside the clip's own group, so that a mask set before it stays in force too.
            int inside = Group(inner);
            _out.Op(_out.Name("ExtGState", state) + " gs");
            _out.Op(_out.Name("XObject", inside) + " Do");
        };
    }

    /// <summary>A shape of a clip path as it covers: filled, by its clip rule, and without strokes, colours or opacity.</summary>
    /// <summary>
    /// The rule by which a shape of a clip path covers: its own clip-rule, or that of the clip path and what is around the
    /// clip path. Neither how the shape would be filled nor the rule around what is clipped has a say.
    /// </summary>
    /// <param name="shape">The shape, which for a use element is what it draws.</param>
    /// <param name="inClip">The element in the clip path: the shape itself, or the use element.</param>
    private static bool ClipsEvenOdd(SvgNode shape, SvgNode inClip)
    {
        if (shape.Property("clip-rule") is { } own and not "inherit") return own == "evenodd";
        for (SvgNode? n = inClip; n is not null; n = n.Parent)
            if (n.Property("clip-rule") is { } rule and not "inherit") return rule == "evenodd";
        return false;
    }

    private static SvgNode Covering(SvgNode child, bool evenOdd)
    {
        var copy = new SvgNode(child.Name, child.Parent, child.Line);
        foreach (var (k, v) in child.Attributes) copy.Attributes[k] = v;
        foreach (var (k, v) in child.Style) copy.Style[k] = v;
        copy.Children.AddRange(child.Name == "text" ? child.Children : []);
        foreach (string gone in (string[])["opacity", "mask"]) { copy.Attributes.Remove(gone); copy.Style.Remove(gone); }
        copy.Style["fill"] = "black";
        copy.Style["stroke"] = "none";
        copy.Style["fill-opacity"] = "1";
        copy.Style["fill-rule"] = evenOdd ? "evenodd" : "nonzero";
        return copy;
    }

    private void Masked(SvgNode mask, SvgNode node, SvgStyle style, ref Action paint)
    {
        if (!_active.Add(mask)) throw mask.Damaged("it masks itself");
        Action inner = paint;
        Affine units = ContentUnits(mask, "maskContentUnits", node, style);
        Rect area = Area(mask, "maskUnits", node, style, "-10%", "120%");
        bool alpha = mask.Property("mask-type") == "alpha", around = _byLightness;
        _byLightness = !alpha;
        int form = Group(() =>
        {
            Clip(SvgPath.Rectangle(area.X0, area.Y0, area.X1 - area.X0, area.Y1 - area.Y0), false);
            _out.Concat(units);
            Children(mask, new SvgStyle { Current = _options.CurrentColor }.Of(mask, _viewport));
        }, " /CS /DeviceRGB");
        _byLightness = around;
        int state = SoftMask(alpha ? "/Alpha" : "/Luminosity", form);
        _active.Remove(mask);
        paint = () =>
        {
            int inside = Group(inner);
            _out.Op(_out.Name("ExtGState", state) + " gs");
            _out.Op(_out.Name("XObject", inside) + " Do");
        };
    }

    private int SoftMask(string kind, int form) =>
        Add(new GraphicPiece.Builder().Ascii($"<< /Type /ExtGState /SMask << /Type /Mask /S {kind} /G ").Ref(form).Ascii(" >> >>").Build());

    /// <summary>The rectangle x, y, width, height of a mask or pattern: by default in parts of the element's box.</summary>
    private Rect Area(SvgNode server, string attribute, SvgNode node, SvgStyle style, string start, string size)
    {
        bool own = server.Attribute(attribute) == "userSpaceOnUse";
        Rect box = own ? new Rect(0, 0, _viewport.Width, _viewport.Height) : Bounds(node, style) ?? new Rect(0, 0, 0, 0);
        SvgValues.Units units = own ? _viewport : new(16, 1, 1); // 50% and 0.5 are the same part of a box
        double V(string name, string missing, SvgValues.Side side) => SvgValues.Length(server, server.Attribute(name) ?? missing, units, side);
        double x = V("x", start, SvgValues.Side.X), y = V("y", start, SvgValues.Side.Y), w = V("width", size, SvgValues.Side.X), h = V("height", size, SvgValues.Side.Y);
        if (own) return new Rect(x, y, x + w, y + h);
        double bw = box.X1 - box.X0, bh = box.Y1 - box.Y0;
        return new Rect(box.X0 + x * bw, box.Y0 + y * bh, box.X0 + (x + w) * bw, box.Y0 + (y + h) * bh);
    }
}
