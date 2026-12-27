using Arkki.Pdf.Reading;
using Arkki.Pdf.Redaction;

namespace Arkki.Pdf.Svg;

// Filling and stroking a shape.
internal sealed partial class SvgRenderer
{
    private readonly Dictionary<(double, double), int> _alphas = [];

    /// <summary>Sets the opacity of fills and strokes.</summary>
    private void Alpha(double fill, double stroke)
    {
        (fill, stroke) = (Math.Round(fill, 4), Math.Round(stroke, 4));
        if (fill == 1 && stroke == 1)
        {
            // Nothing to set where nothing was: a drawing without transparency has none in the file either.
            if (_alphas.Count == 0) return;
        }
        else _transparent = true;
        if (!_alphas.TryGetValue((fill, stroke), out int state))
            _alphas.Add((fill, stroke), state = Add($"<< /Type /ExtGState /ca {Text(fill)} /CA {Text(stroke)} >>"));
        _out.Set("alpha", _out.Name("ExtGState", state) + " gs");
    }

    private void Paint(SvgNode node, SvgPath path, SvgStyle style, bool fill, bool stroke)
    {
        fill &= style.Fill.Draws || style.Fill.Id is not null;
        stroke &= (style.Stroke.Draws || style.Stroke.Id is not null) && style.StrokeWidth > 0;
        // A stroke that fades differently from the fill, or has a gradient that fades, is painted by itself.
        Source? filling = fill ? SourceOf(node, style, style.Fill, style.FillOpacity) : null, stroking = stroke ? SourceOf(node, style, style.Stroke, style.StrokeOpacity) : null;
        bool still = node.Property("vector-effect") == "non-scaling-stroke";
        bool together = filling is { Mask: null, Alpha: 1 } && stroking is { Mask: null, Alpha: 1 } && !still;
        if (filling is { } f)
            Painted(f, null, () =>
            {
                if (together && stroking is { } s) Stroke(style, s, 1);
                path.Write(_out.Out);
                _out.Op((together ? "B" : "f") + (style.FillEvenOdd ? "*" : ""));
            });
        if (stroking is not { } line || together) return;
        Painted(null, line, () =>
        {
            if (still && Geom.TryInvert(_out.Ctm, out Affine back))
            {
                // The line's width is in pixels of the whole drawing, whatever the shape is scaled by.
                SvgPath turned = path.Transformed(_out.Ctm);
                _out.Save();
                _out.Concat(back);
                Stroke(style, line, 0.75);
                turned.Write(_out.Out);
                _out.Op("S");
                _out.Restore();
                return;
            }
            Stroke(style, line, 1);
            path.Write(_out.Out);
            _out.Op("S");
        });
    }

    /// <summary>What is painted with: the operator that chooses it, its opacity, and the soft mask of a gradient that fades.</summary>
    private readonly record struct Source(string Color, string Resource, int Target, double Alpha, int? Mask);

    /// <summary>Sets what is painted with and paints; a soft mask is in force for this painting only.</summary>
    private void Painted(Source? fill, Source? stroke, Action paint)
    {
        int? mask = fill?.Mask ?? stroke?.Mask;
        if (mask is { } m)
        {
            _transparent = true;
            _out.Save();
            _out.Op(_out.Name("ExtGState", m) + " gs");
        }
        Alpha(fill?.Alpha ?? 1, stroke?.Alpha ?? 1);
        if (fill is { } f) Choose(f, stroke: false);
        paint();
        if (mask is not null) _out.Restore();
    }

    private void Choose(Source source, bool stroke)
    {
        string what = stroke ? "stroke" : "fill";
        if (source.Resource.Length > 0) _out.Set(what, $"/Pattern {(stroke ? "CS" : "cs")} {_out.Name("Pattern", source.Target)} {(stroke ? "SCN" : "scn")}");
        else _out.Set(what, source.Color + (stroke ? " RG" : " rg"));
    }

    private void Stroke(SvgStyle style, Source source, double scale)
    {
        Choose(source, stroke: true);
        _out.Set("width", Text(style.StrokeWidth * scale) + " w");
        _out.Set("cap", style.Cap + " J");
        _out.Set("join", style.Join + " j");
        _out.Set("miter", Text(style.MiterLimit) + " M");
        Count(style.Dash.Length / 16);
        _out.Set("dash", $"[{string.Join(' ', style.Dash.Select(d => Text(d * scale)))}] {Text(style.Dash.Length == 0 ? 0 : Offset(style) * scale)} d");
    }

    /// <summary>Where the dashes start; PDF takes no start before the first dash.</summary>
    private static double Offset(SvgStyle style)
    {
        double all = style.Dash.Sum();
        return (style.DashOffset % all + all) % all;
    }

    private Source? SourceOf(SvgNode node, SvgStyle style, SvgPaint paint, double opacity)
    {
        if (paint.Id is { } id)
        {
            SvgNode? server = Find(id);
            if (server?.Name is "linearGradient" or "radialGradient")
            {
                if (Gradient(server, node, style, opacity) is { } gradient) return gradient;
                return null;
            }
            if (server?.Name == "pattern") return Pattern(server, node, style, opacity);
            if (!paint.Draws) return null; // nothing to paint with, as in a browser
        }
        return new Source(Rgb(Seen(paint.Color)), "", 0, paint.Alpha * opacity, null);
    }

    /// <summary>
    /// The colour to paint with. In a mask that lets through by lightness it is the grey of that lightness: SVG weighs red,
    /// green and blue otherwise than PDF does, and a grey is as light to both.
    /// </summary>
    private Color Seen(Color c)
    {
        if (!_byLightness) return c;
        double light = 0.2125 * c.R + 0.7154 * c.G + 0.0721 * c.B;
        return new Color(light, light, light);
    }

    private bool _byLightness;

    private static string Rgb(Color c) => $"{Level(c.R)} {Level(c.G)} {Level(c.B)}";

    private static string Level(double v) => Text(Math.Round(Math.Clamp(v, 0, 1), 4));
}
