namespace Arkki.Pdf.Layout;

/// <summary>
/// Escape hatch: a fixed-height area drawn by a callback with direct canvas access. In a tagged document
/// (<see cref="PdfDocument.Tagged"/>) what it draws is decoration unless the callback tags it with
/// <see cref="PdfCanvas.BeginTag"/>.
/// </summary>
public sealed class Custom(double fixedHeight, Action<PdfCanvas, double, double, double> draw) : Element
{
    /// <inheritdoc />
    public override LayoutResult Layout(double width, double height) =>
        fixedHeight > height + 0.001 ? LayoutResult.None(this) : LayoutResult.Full(new CustomFragment(draw, width, fixedHeight));

    private sealed class CustomFragment : Fragment
    {
        private readonly Action<PdfCanvas, double, double, double> _draw;

        public CustomFragment(Action<PdfCanvas, double, double, double> draw, double width, double height)
        {
            _draw = draw; Width = width; Height = height;
        }

        public override void Draw(PdfCanvas canvas, double x, double y)
        {
            int outer = canvas.BeginCallback();
            _draw(canvas, x, y, Width);
            canvas.EndCallback(outer);
        }
    }
}
