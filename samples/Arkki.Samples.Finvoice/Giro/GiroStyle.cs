using Arkki.Pdf;
using Arkki.Pdf.Layout;

namespace Arkki.Samples.Finvoice;

public sealed class GiroStyle
{
    public required FontFamily Fonts { get; init; }

    /// <summary>Pre-printed texts. Defaults to the model form's Finnish and Swedish wording.</summary>
    public GiroTexts Texts { get; init; } = GiroTexts.Standard;

    /// <summary>Colour of the pre-printed parts (lines and guide texts). The guide allows blue or black.</summary>
    public Color FormColor { get; init; } = Color.Black;

    /// <summary>Barcode length in mm. The guide allows 70–105 mm and prefers the long end.</summary>
    public double BarcodeWidthMm { get; init; } = 104;

    /// <summary>Barcode height in mm. The guide allows 10.0–12.7 mm.</summary>
    public double BarcodeHeightMm { get; init; } = 12;

    /// <summary>
    /// The side of one module of the payment QR code in mm. Finance Finland's guideline advises against less than
    /// 0.5 mm, and with it the largest code allowed is 34.5 mm wide.
    /// </summary>
    public double QrModuleMm { get; init; } = 0.5;
}
