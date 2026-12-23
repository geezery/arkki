using System.Globalization;
using Arkki.Pdf;
using Arkki.Pdf.Layout;

namespace Arkki.Samples.Showcase;

/// <summary>The font families of one document, and a few things every document needs.</summary>
internal sealed class Typeset
{
    /// <summary>The date every document is made on, so that the same code gives the same bytes.</summary>
    public static readonly DateTimeOffset Today = new(2027, 3, 1, 9, 0, 0, TimeSpan.Zero);

    public FontFamily Sans { get; }
    public FontFamily Serif { get; }
    public FontFamily Display { get; }
    public FontFamily Condensed { get; }
    public FontFamily Mono { get; }

    // A font that draws nothing is not written, so a document adds them all and uses what it needs.
    public Typeset(PdfDocument doc)
    {
        Sans = new FontFamily(doc.AddFont(Faces.Sans), doc.AddFont(Faces.SansBold), doc.AddFont(Faces.SansItalic), doc.AddFont(Faces.SansBoldItalic));
        Serif = new FontFamily(doc.AddFont(Faces.Serif), doc.AddFont(Faces.SerifBold), doc.AddFont(Faces.SerifItalic), doc.AddFont(Faces.SerifBoldItalic));
        // The display face has one weight and no Cyrillic: other letters come from the text face.
        PdfFont display = doc.AddFont(Faces.Display), mono = doc.AddFont(Faces.Mono);
        Display = new FontFamily(display, display) { Fallbacks = [Serif, Sans] };
        Condensed = new FontFamily(doc.AddFont(Faces.Condensed), doc.AddFont(Faces.CondensedBold));
        Mono = new FontFamily(mono, mono);
    }

    /// <summary>
    /// A new document with its information set. Every document of the showcase is accessible, PDF/UA-1, unless it asks not to
    /// be: the ones with pages or graphics from other files cannot promise it. Packed objects make up for the size of the tags.
    /// </summary>
    public static PdfDocument Document(string title, string author, string language = "en", bool accessible = true) =>
        new() { PdfUA1 = accessible, CompressObjects = accessible, Language = language, ThrowOnMissingGlyph = true, Info = { Title = title, Author = author, Creator = "Arkki.Samples.Showcase", CreationDate = Today } };

    /// <summary>A number as English text: 1,234.50.</summary>
    public static string Number(decimal value, int decimals = 2) => value.ToString("N" + decimals, CultureInfo.InvariantCulture);

    /// <summary>A number as an accountant writes it: a negative one in brackets.</summary>
    public static string Accounting(decimal value, int decimals = 0) => value < 0 ? $"({Number(-value, decimals)})" : Number(value, decimals);
}
