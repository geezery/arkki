namespace Arkki.Pdf.Svg;

/// <summary>What a shape is filled or stroked with: nothing, a colour, or the gradient or pattern of an id, with a colour for when that is not there.</summary>
internal readonly record struct SvgPaint(bool Draws, Color Color, double Alpha, string? Id)
{
    public static readonly SvgPaint None = new(false, default, 0, null);

    /// <summary>True for <c>currentColor</c>: the colour is that of the element that is painted, wherever the word was written.</summary>
    public bool IsCurrent { get; init; }

    public static SvgPaint Parse(SvgNode node, string text, Color current)
    {
        text = text.Trim();
        if (text == "none") return None;
        if (text is "context-fill" or "context-stroke") throw node.Unsupported($"the paint '{text}'");
        if (!text.StartsWith("url(", StringComparison.OrdinalIgnoreCase))
        {
            var (color, alpha) = SvgColors.Parse(node, text, current);
            return new(true, color, alpha, null) { IsCurrent = text.Equals("currentColor", StringComparison.OrdinalIgnoreCase) };
        }
        string id = SvgStyle.Reference(node, text)!;
        // After the reference comes at most what to paint with when it is not there: nothing, or a colour.
        string rest = text[(text.IndexOf(')') + 1)..].Trim();
        if (rest.StartsWith("url(", StringComparison.OrdinalIgnoreCase)) throw node.Unsupported("a paint with two references");
        return (rest.Length == 0 ? None : Parse(node, rest, current)) with { Id = id };
    }
}

/// <summary>The properties an element takes from the one around it, as they are on one element.</summary>
internal sealed record SvgStyle
{
    public Color Current { get; init; }
    public SvgPaint Fill { get; init; } = new(true, Color.Black, 1, null);
    public SvgPaint Stroke { get; init; } = SvgPaint.None;
    public double FillOpacity { get; init; } = 1;
    public double StrokeOpacity { get; init; } = 1;
    public bool FillEvenOdd { get; init; }
    public bool ClipEvenOdd { get; init; }
    public double StrokeWidth { get; init; } = 1;
    public int Cap { get; init; }
    public int Join { get; init; }
    public double MiterLimit { get; init; } = 4;
    public double[] Dash { get; init; } = [];
    public double DashOffset { get; init; }
    public bool Visible { get; init; } = true;
    public bool StrokeFirst { get; init; }
    public string? MarkerStart { get; init; }
    public string? MarkerMid { get; init; }
    public string? MarkerEnd { get; init; }
    public string[] Families { get; init; } = [];
    public double FontSize { get; init; } = 16;
    public int Weight { get; init; } = 400;
    public bool Italic { get; init; }
    public double Anchor { get; init; }
    public double LetterSpacing { get; init; }
    public double WordSpacing { get; init; }
    public bool PreservesSpace { get; init; }

    /// <summary>How far below the point the baseline is, in font sizes, by the name of the line that is put on the point.</summary>
    public string Baseline { get; init; } = "auto";

    /// <summary>True for text written in capitals, false in small letters, null as it is.</summary>
    public bool? Capitals { get; init; }

    /// <summary>The lines under or through the text, each drawn in the paint of the element that asks for it.</summary>
    public (bool Through, SvgStyle Of)[] Lines { get; init; } = [];

    /// <summary>The id in <c>url(#id)</c>; null for none.</summary>
    public static string? Reference(SvgNode node, string? text)
    {
        if (text is null or "none" or "inherit") return null;
        int close = text.IndexOf(')');
        string inside = text.StartsWith("url(", StringComparison.OrdinalIgnoreCase) && close > 0 ? text[4..close].Trim().Trim('"', '\'')
            : throw node.Unsupported($"'{SvgNode.Short(text)}'");
        return inside.StartsWith('#') ? inside[1..] : throw node.Unsupported($"a link to another file ('{SvgNode.Short(inside)}')");
    }

    /// <summary>The style of an element inside one that has this style.</summary>
    public SvgStyle Of(SvgNode node, SvgValues.Units viewport)
    {
        string? P(string name) => node.Property(name) is { } v && v is not ("inherit" or "unset" or "initial" or "revert") ? v : null;
        SvgStyle s = this;
        if (P("color") is { } color && !color.Equals("currentColor", StringComparison.OrdinalIgnoreCase))
        {
            s = s with { Current = SvgColors.Parse(node, color, Current).Color };
            // A paint of currentColor from around is this element's colour now.
            if (s.Fill.IsCurrent) s = s with { Fill = s.Fill with { Color = s.Current } };
            if (s.Stroke.IsCurrent) s = s with { Stroke = s.Stroke with { Color = s.Current } };
        }
        if (P("font-size") is { } size) s = s with { FontSize = FontSizeOf(node, size) };
        SvgValues.Units units = viewport with { FontSize = s.FontSize };
        if (P("fill") is { } fill) s = s with { Fill = SvgPaint.Parse(node, fill, s.Current) };
        if (P("stroke") is { } stroke) s = s with { Stroke = SvgPaint.Parse(node, stroke, s.Current) };
        if (P("fill-opacity") is { } fo) s = s with { FillOpacity = SvgValues.Share(node, fo) };
        if (P("stroke-opacity") is { } so) s = s with { StrokeOpacity = SvgValues.Share(node, so) };
        if (P("fill-rule") is { } fr) s = s with { FillEvenOdd = fr == "evenodd" };
        if (P("clip-rule") is { } cr) s = s with { ClipEvenOdd = cr == "evenodd" };
        if (P("stroke-width") is { } sw) s = s with { StrokeWidth = Math.Max(0, SvgValues.Length(node, sw, units)) };
        if (P("stroke-linecap") is { } cap) s = s with { Cap = cap switch { "butt" => 0, "round" => 1, "square" => 2, _ => throw node.Unsupported($"the line cap '{cap}'") } };
        if (P("stroke-linejoin") is { } join) s = s with { Join = join switch { "miter" or "miter-clip" or "arcs" => 0, "round" => 1, "bevel" => 2, _ => throw node.Unsupported($"the line join '{join}'") } };
        if (P("stroke-miterlimit") is { } ml) s = s with { MiterLimit = Math.Max(1, SvgValues.Length(node, ml, units)) };
        if (P("stroke-dasharray") is { } dash) s = s with { Dash = DashOf(node, dash, units) };
        if (P("stroke-dashoffset") is { } off) s = s with { DashOffset = SvgValues.Length(node, off, units) };
        if (P("visibility") is { } seen) s = s with { Visible = seen == "visible" };
        if (P("paint-order") is { } order) s = s with { StrokeFirst = order.IndexOf("stroke", StringComparison.Ordinal) is >= 0 and var a && (order.IndexOf("fill", StringComparison.Ordinal) is var b && (b < 0 || a < b)) };
        if (P("marker-start") is { } m1) s = s with { MarkerStart = Reference(node, m1) };
        if (P("marker-mid") is { } m2) s = s with { MarkerMid = Reference(node, m2) };
        if (P("marker-end") is { } m3) s = s with { MarkerEnd = Reference(node, m3) };
        return s.WithText(node, P, units);
    }

    private SvgStyle WithText(SvgNode node, Func<string, string?> P, SvgValues.Units units)
    {
        SvgStyle s = this;
        if (P("font-family") is { } family) s = s with { Families = [.. family.Split(',').Select(f => f.Trim().Trim('"', '\''))] };
        if (P("font-weight") is { } weight)
            s = s with { Weight = weight switch { "normal" => 400, "bold" or "bolder" => 700, "lighter" => 300, _ => int.TryParse(weight, out int w) ? w : throw node.Unsupported($"the font weight '{weight}'") } };
        if (P("font-style") is { } slant) s = s with { Italic = slant.StartsWith("italic", StringComparison.Ordinal) || slant.StartsWith("oblique", StringComparison.Ordinal) };
        if (P("text-anchor") is { } anchor) s = s with { Anchor = anchor switch { "start" => 0, "middle" => 0.5, "end" => 1, _ => throw node.Unsupported($"the text anchor '{anchor}'") } };
        if (P("letter-spacing") is { } ls) s = s with { LetterSpacing = ls == "normal" ? 0 : SvgValues.Length(node, ls, units) };
        if (P("word-spacing") is { } ws) s = s with { WordSpacing = ws == "normal" ? 0 : SvgValues.Length(node, ws, units) };
        if (P("dominant-baseline") is { } baseline) s = s with { Baseline = baseline };
        if (node.Name == "tspan" && P("alignment-baseline") is { } own) s = s with { Baseline = own };
        if (P("writing-mode") is { } mode && mode is not ("lr" or "lr-tb" or "horizontal-tb")) throw node.Unsupported($"the writing mode '{mode}'");
        if (P("white-space") is { } white) s = s with { PreservesSpace = white.StartsWith("pre", StringComparison.Ordinal) && white != "pre-line" };
        else if (node.PreservesSpace) s = s with { PreservesSpace = true };
        // What would change the letters or their order, and is not done, is refused and not left out.
        if ((P("font-variant") ?? P("font-variant-caps")) is { } variant && variant != "normal") throw node.Unsupported($"the font variant '{variant}'");
        if (P("direction") is { } direction && direction != "ltr") throw node.Unsupported($"text in the direction '{direction}'");
        if (P("text-transform") is { } letters)
            s = s with { Capitals = letters switch { "none" => null, "uppercase" => true, "lowercase" => false, _ => throw node.Unsupported($"the text transform '{letters}'") } };
        if ((P("text-decoration") ?? P("text-decoration-line")) is { } lines && lines != "none")
        {
            if (lines.Contains("overline", StringComparison.Ordinal)) throw node.Unsupported("a line over text");
            SvgStyle of = s;
            if (lines.Contains("underline", StringComparison.Ordinal)) s = s with { Lines = [.. s.Lines, (false, of)] };
            if (lines.Contains("line-through", StringComparison.Ordinal)) s = s with { Lines = [.. s.Lines, (true, of)] };
        }
        return s;
    }

    private double FontSizeOf(SvgNode node, string text) => text.Trim() switch
    {
        "xx-small" => 9, "x-small" => 10, "small" => 13, "medium" => 16, "large" => 18, "x-large" => 24, "xx-large" => 32,
        "smaller" => FontSize / 1.2, "larger" => FontSize * 1.2,
        // A percentage is of the size around it.
        var t => Math.Max(0, SvgValues.Length(node, t, new(FontSize, FontSize, FontSize))),
    };

    private static double[] DashOf(SvgNode node, string text, SvgValues.Units units)
    {
        if (text == "none") return [];
        double[] dash = [.. text.Split([' ', ',', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Select(t => SvgValues.Length(node, t, units))];
        if (dash.Any(d => d < 0) || dash.Sum() <= 0) return [];
        return dash.Length % 2 == 0 ? dash : [.. dash, .. dash]; // an odd list is gone through twice
    }
}
