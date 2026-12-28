using Arkki.Pdf.Reading;
using Arkki.Pdf.Redaction;

namespace Arkki.Pdf.Svg;

// The box of an element: around its shapes, without the width of their lines.
internal sealed partial class SvgRenderer
{
    private Rect? Bounds(SvgNode node, SvgStyle style)
    {
        // The work is counted with the drawing: groups inside groups could each ask for the box of all below.
        Count(1);
        if (!System.Runtime.CompilerServices.RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw new InvalidDataException("The SVG file draws more than any drawing does.");
        switch (node.Name)
        {
            case "g" or "a" or "svg" or "switch":
                return Around(node.Children.Where(c => !Silent.Contains(c.Name)).Select(c => Placed(c, style)));
            case "use":
                if (Find(node.Href) is not { } target || !_active.Add(target)) return null;
                Rect? of = target.Name is "symbol" ? Around(target.Children.Where(c => !Silent.Contains(c.Name)).Select(c => Placed(c, style.Of(target, _viewport)))) : Placed(target, style);
                _active.Remove(target);
                return of is { } r ? Mapped(r, Moved(node)) : null;
            case "text":
                return TextBounds(node, style);
            case "image":
                double x = SvgValues.Length(node, "x", _viewport, SvgValues.Side.X, 0), y = SvgValues.Length(node, "y", _viewport, SvgValues.Side.Y, 0);
                return new Rect(x, y, x + SvgValues.Length(node, "width", _viewport, SvgValues.Side.X, 0), y + SvgValues.Length(node, "height", _viewport, SvgValues.Side.Y, 0));
            default:
                return Shape(node, style)?.Bounds();
        }
    }

    private Rect? Placed(SvgNode node, SvgStyle around)
    {
        if (node.Property("display") == "none") return null;
        return Bounds(node, around.Of(node, _viewport)) is { } r ? Mapped(r, SvgValues.Transform(node, node.Property("transform"))) : null;
    }

    private static Rect? Around(IEnumerable<Rect?> boxes)
    {
        Rect? all = null;
        foreach (Rect? b in boxes)
            if (b is { } r) all = all is { } a ? new Rect(Math.Min(a.X0, r.X0), Math.Min(a.Y0, r.Y0), Math.Max(a.X1, r.X1), Math.Max(a.Y1, r.Y1)) : r;
        return all;
    }
}
