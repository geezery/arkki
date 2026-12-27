using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Rendering;

/// <summary>What is painted with: a colour of a colour space, or a pattern.</summary>
/// <param name="Space">The colour space.</param>
/// <param name="Color">The colour's numbers; for a pattern without colours of its own, those it is painted in.</param>
/// <param name="Pattern">The pattern; null for a plain colour.</param>
internal sealed record Brush(ColorSpace Space, double[] Color, PdfDict? Pattern = null)
{
    public static readonly Brush Black = new(ColorSpace.Gray, [0]);

    private SolidPaint? _solid;

    /// <summary>The colour as paint.</summary>
    public SolidPaint Solid => _solid ??= Make();

    private SolidPaint Make()
    {
        var (r, g, b) = Space.ToRgb(Color);
        return new(r, g, b);
    }
}

/// <summary>The graphics state (ISO 32000-1, 8.4): everything q keeps and Q brings back.</summary>
internal sealed class GraphicsState
{
    public Affine Ctm = Affine.Identity;
    public required Clip Clip;
    public Brush Fill = Brush.Black, Stroke = Brush.Black;
    public byte FillAlpha = 255, StrokeAlpha = 255;
    public BlendMode Blend = BlendMode.Normal;
    public SoftMask? Mask;
    public double LineWidth = 1, MiterLimit = 10, DashStart;
    public int Cap, Join;
    public double[] Dash = [];

    public RenderFont? Font;
    public double FontSize, CharSpace, WordSpace, Scale = 1, Leading, Rise;
    public int TextMode;

    public GraphicsState Copy() => (GraphicsState)MemberwiseClone();

    /// <summary>The state a group starts with: it is put together as if on its own, and laid on the page as one.</summary>
    public void StartGroup(PixelBox box)
    {
        Clip = new Clip(box);
        (FillAlpha, StrokeAlpha, Blend, Mask) = (255, 255, BlendMode.Normal, null);
    }
}
