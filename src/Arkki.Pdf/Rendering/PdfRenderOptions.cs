namespace Arkki.Pdf.Reading;

/// <summary>How <see cref="PdfReader.RenderPage"/> draws a page. Options that set nothing give the whole page on white at 96 pixels to the inch, the size it has on a screen.</summary>
public sealed class PdfRenderOptions
{
    internal const int MostPixels = 400_000_000;

    /// <summary>How many pixels an inch of the page takes, from 1 to 4800: 96 for a screen, 150 to 300 for printing or for reading text from the picture. Not used when <see cref="Width"/> is set.</summary>
    public double Dpi
    {
        get;
        init => field = value is >= 1 and <= 4800 ? value : throw new ArgumentOutOfRangeException(nameof(value), "The resolution must be from 1 to 4800 pixels to the inch.");
    } = 96;

    /// <summary>The picture's width in pixels, for a thumbnail or a place on a web page; the height follows from the page. Null to use <see cref="Dpi"/>.</summary>
    public int? Width
    {
        get;
        init => field = value is null or >= 1 and <= 65_535 ? value : throw new ArgumentOutOfRangeException(nameof(value), "The width must be from 1 to 65 535 pixels.");
    }

    /// <summary>The colour of the paper; white unless set, and null for a picture that is transparent where nothing is drawn.</summary>
    public Color? Background { get; init; } = Color.White;

    /// <summary>Whether annotations are drawn: the fields of a form, stamps, highlights and signatures. True unless set. Those the file hides on a screen are not drawn.</summary>
    public bool Annotations { get; init; } = true;

    /// <summary>The part of the page to draw, in the coordinates the page's canvas draws in; null for all of it.</summary>
    public PdfBox? Area { get; init; }

    /// <summary>
    /// Gives a font the file only names: it is called with the name, such as "Calibri-Bold", and returns the bytes of a TrueType, OpenType or Type 1 font,
    /// or null to have Arkki use its own letters. Arkki never looks for fonts on the machine by itself, so that a page looks the same everywhere.
    /// </summary>
    public Func<string, byte[]?>? FindFont { get; init; }

    /// <summary>The most pixels the picture may have; a page that would take more is refused. 50 million unless set, and at most 400 million. A pixel takes four bytes of memory.</summary>
    public int MaxPixels
    {
        get;
        init => field = value is >= 1 and <= MostPixels ? value : throw new ArgumentOutOfRangeException(nameof(value), "The limit must be from 1 to 400 million pixels.");
    } = 50_000_000;
}
