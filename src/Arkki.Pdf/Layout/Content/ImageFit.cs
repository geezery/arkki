namespace Arkki.Pdf.Layout;

/// <summary>How an <see cref="ImageBox"/> fits its picture into its box.</summary>
public enum ImageFit
{
    /// <summary>
    /// The whole picture, as large as fits inside the box, keeping its shape (the default). The box shrinks to the
    /// picture, so one side may be smaller than the box asks for.
    /// </summary>
    Contain,

    /// <summary>
    /// The box filled exactly, keeping the picture's shape: the picture is scaled until it covers the box, placed as
    /// <see cref="ImageBox.Anchor"/> says (centred by default), and what reaches past the box is cut off. For a photo that must fill a frame, such as an ID card's portrait or a
    /// product tile.
    /// </summary>
    Cover,
}
