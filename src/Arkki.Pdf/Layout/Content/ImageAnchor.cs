namespace Arkki.Pdf.Layout;

/// <summary>
/// Where an <see cref="ImageBox"/>'s picture sits in its box when the two differ in shape (<see cref="ImageBox.Anchor"/>):
/// <c>new ImageAnchor(HAlign.Center, VAlign.Top)</c> keeps the top of a portrait that is cut to its frame.
/// </summary>
/// <param name="Horizontal">The side of the picture that meets the box's: left, centre or right.</param>
/// <param name="Vertical">The edge of the picture that meets the box's: top, middle or bottom.</param>
public readonly record struct ImageAnchor(HAlign Horizontal, VAlign Vertical)
{
    /// <summary>The middle of the picture in the middle of the box, the default.</summary>
    public static ImageAnchor Center => new(HAlign.Center, VAlign.Middle);

    /// <summary>Fails for a value that is no place: a picture cannot be justified.</summary>
    internal void Validate(string paramName)
    {
        if (Horizontal is not (HAlign.Left or HAlign.Center or HAlign.Right) || !Enum.IsDefined(Vertical))
            throw new ArgumentOutOfRangeException(paramName, this, "An anchor is HAlign.Left, Center or Right, and VAlign.Top, Middle or Bottom.");
    }
}
