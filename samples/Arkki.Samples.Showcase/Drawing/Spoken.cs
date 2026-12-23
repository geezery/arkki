using Arkki.Pdf;
using Arkki.Pdf.Barcodes;

namespace Arkki.Samples.Showcase;

/// <summary>
/// Drawing by hand that a screen reader can read: each call draws and says what it drew. What a page draws without a tag is
/// decoration, so a page made of canvas calls is silent until its texts and pictures are tagged.
/// </summary>
internal static class Spoken
{
    /// <summary>What <paramref name="draw"/> draws is one thing to a reader: a paragraph, a heading, or a label with its value.</summary>
    public static void Read(this PdfCanvas c, PdfTag tag, Action draw)
    {
        c.BeginTag(tag);
        draw();
        c.EndTag();
    }

    /// <summary>What <paramref name="draw"/> draws is a picture, told in words.</summary>
    public static void Show(this PdfCanvas c, string description, Action draw)
    {
        c.BeginTag(PdfTag.Figure, description);
        draw();
        c.EndTag();
    }

    public static void Say(this PdfCanvas c, PdfFont font, double size, double x, double y, string text, PdfTag tag = PdfTag.P) => c.Read(tag, () => c.Text(font, size, x, y, text));

    public static void SayRight(this PdfCanvas c, PdfFont font, double size, double x, double y, string text, PdfTag tag = PdfTag.P) => c.Read(tag, () => c.TextRight(font, size, x, y, text));

    public static void SayCentered(this PdfCanvas c, PdfFont font, double size, double x, double y, string text, PdfTag tag = PdfTag.P) => c.Read(tag, () => c.TextCentered(font, size, x, y, text));

    /// <summary>A label with its value: the space at the end of the label keeps the two words apart when they are read.</summary>
    public static void SayBoth(this PdfCanvas c, Action label, Action value) => c.Read(PdfTag.P, () => { label(); value(); });

    public static void ShowCode(this PdfCanvas c, BarcodeMatrix code, double x, double y, double width, double height, string description) =>
        c.Show(description, () => c.Barcode(code, x, y, width, height));
}
