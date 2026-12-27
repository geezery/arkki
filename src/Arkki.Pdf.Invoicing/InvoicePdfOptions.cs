using Arkki.Pdf.Fonts;

namespace Arkki.Pdf.Invoicing;

/// <summary>How <see cref="InvoicePdf.Render"/> prints an invoice.</summary>
public sealed class InvoicePdfOptions
{
    private readonly InvoiceLanguage _language = InvoiceLanguage.English;

    /// <summary>The font of the text. Parse it once and share it between invoices.</summary>
    public required TrueTypeFont Font { get; init; }
    /// <summary>The font of headings and of the sum to pay.</summary>
    public required TrueTypeFont BoldFont { get; init; }
    /// <summary>The language of the words Arkki prints; English by default. What the invoice says itself is not translated.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not one of the languages.</exception>
    public InvoiceLanguage Language
    {
        get => _language;
        init => _language = Enum.IsDefined(value) ? value : throw new ArgumentOutOfRangeException(nameof(value), value, "Not a language of the invoice.");
    }
    /// <summary>The logo of the seller, in the place of its name.</summary>
    public PdfImage? Logo { get; init; }
    /// <summary>The logo as vector graphics, such as from <see cref="PdfGraphic.FromSvg(string, SvgOptions?)"/>. It goes before <see cref="Logo"/>.</summary>
    public PdfGraphic? LogoGraphic { get; init; }
    /// <summary>The colour of headings and of the sum to pay.</summary>
    public Color Accent { get; init; } = Color.FromHex("#1D3557");
    /// <summary>
    /// Prints the European QR code for payment when the invoice is in euros and has an IBAN, and the Finnish bank barcode when the
    /// account and the reference are Finnish. True by default.
    /// </summary>
    public bool PaymentCodes { get; init; } = true;
    /// <summary>Makes the document accessible, by PDF/UA-1. True by default.</summary>
    public bool Accessible { get; init; } = true;
    /// <summary>The archival profile; none by default. <see cref="InvoicePdf.Embed"/> sets one by itself.</summary>
    public PdfAProfile PdfA { get; init; }
}
