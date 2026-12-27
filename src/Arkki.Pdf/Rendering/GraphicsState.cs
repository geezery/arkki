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

    // What the state this one was copied from keeps: it is still there, saved by q or waiting behind a form.
    private Clip? _clipBelow;
    private SoftMask? _maskBelow;
    private long _keptBelow;

    /// <summary>The bytes of the clips and masks that this state keeps in memory, and the states under it that it was copied from.</summary>
    public long Kept => _keptBelow + (ReferenceEquals(Clip, _clipBelow) ? 0 : Clip.Bytes) + (Mask is null || ReferenceEquals(Mask, _maskBelow) ? 0 : Mask.Values.Length);

    /// <summary>A state on top of this one: this one stays as it is, to come back to.</summary>
    public GraphicsState Copy()
    {
        var copy = (GraphicsState)MemberwiseClone();
        (copy._clipBelow, copy._maskBelow, copy._keptBelow) = (Clip, Mask, Kept);
        return copy;
    }

    /// <summary>The state a group starts with: it is put together as if on its own, and laid on the page as one.</summary>
    public void StartGroup(PixelBox box)
    {
        Clip = new Clip(box);
        (FillAlpha, StrokeAlpha, Blend, Mask) = (255, 255, BlendMode.Normal, null);
    }
}
