namespace Arkki.Pdf.Layout;

/// <summary>
/// The parts of a picture an <see cref="ImageBox"/> cuts away before fitting it, as fractions of its width and height
/// from each side: <c>new ImageCrop(0.1, 0, 0.1, 0)</c> drops a tenth on the left and a tenth on the right. The fractions
/// apply to the picture as it is shown, after a JPEG's EXIF orientation has turned it upright.
/// </summary>
/// <param name="Left">The fraction of the width cut from the left side.</param>
/// <param name="Top">The fraction of the height cut from the top.</param>
/// <param name="Right">The fraction of the width cut from the right side.</param>
/// <param name="Bottom">The fraction of the height cut from the bottom.</param>
public readonly record struct ImageCrop(double Left, double Top, double Right, double Bottom)
{
    /// <summary>Nothing is cut away.</summary>
    public static ImageCrop None => default;

    /// <summary>True when nothing is cut away.</summary>
    public bool IsNone => Left == 0 && Top == 0 && Right == 0 && Bottom == 0;

    /// <summary>Fails for a fraction that is not a number from 0 to 1, or for sides that together leave nothing.</summary>
    internal void Validate(string paramName)
    {
        foreach (double v in (ReadOnlySpan<double>)[Left, Top, Right, Bottom])
            if (!double.IsFinite(v) || v < 0 || v >= 1)
                throw new ArgumentOutOfRangeException(paramName, this, "Each side of a crop is a fraction from 0 up to, but not including, 1.");
        if (Left + Right >= 1 || Top + Bottom >= 1)
            throw new ArgumentOutOfRangeException(paramName, this, "A crop must leave part of the picture: left plus right, and top plus bottom, must stay below 1.");
    }
}
