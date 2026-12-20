using Arkki.Pdf.Barcodes;

namespace Arkki.Pdf.Layout;

/// <content>Rules, images and barcodes.</content>
internal static partial class TemplateCodec
{
    // {"type": "rule", "color": "#000000", "thickness": 0.5}
    private static Rule ReadRule(TemplateNode n) => new(n.Color("color") ?? Color.Black, n.Length("thickness", 0.5));

    private static void WriteRule(Rule e, TemplateOutput w)
    {
        w.Begin("rule");
        w.Color("color", e.Color);
        w.Number("thickness", e.Thickness, 0.5);
        w.End();
    }

    // {"type": "image", "image": "logo", "maxWidth": "50mm", "maxHeight": "20mm", "align": "right"}
    private static ImageBox ReadImage(TemplateNode n, TemplateScope s)
    {
        TemplateNode name = n.Required("image");
        if (!s.Resources.Images.TryGet(name.Text, out PdfImage? image))
            throw name.Error($"no image is named '{Shorten(name.Text)}'; {s.Resources.Images.Describe()}.");
        return new ImageBox(image, n.RequiredLength("maxWidth"), n.RequiredLength("maxHeight"), n.Choice("align", HAlign.Left, Aligns));
    }

    private static void WriteImage(ImageBox e, TemplateOutput w)
    {
        w.Begin("image");
        w.Image("image", e.Image);
        w.Number("maxWidth", e.MaxWidth);
        w.Number("maxHeight", e.MaxHeight);
        w.Choice("align", e.Align, HAlign.Left, Aligns);
        w.End();
    }

    // More than the largest QR code holds; a longer text is refused before any symbology sizes a matrix for it.
    private const int MaxBarcodeText = 8000;

    // {"type": "barcode", "symbology": "code128", "text": "{{barcode}}", "width": "105mm", "height": "12mm"}
    private static BarcodeBox ReadBarcode(TemplateNode n, TemplateScope s)
    {
        TemplateNode name = n.Required("symbology");
        IBarcodeSymbology symbology = name.Text switch
        {
            "code128" => new Code128(),
            "ean13" => new Ean13(),
            "qr" => new QrCode(n.Choice("errorCorrection", QrErrorCorrection.M, QrLevels)),
            _ => throw name.Error("must be one of: code128, ean13, qr."),
        };
        TemplateNode text = n.Required("text");
        double width = n.RequiredLength("width"), height = n.RequiredLength("height");
        HAlign align = n.Choice("align", HAlign.Left, Aligns);
        string value = s.Expand(text);
        // In a check there is no data to encode; a text without placeholders is encoded, so a bad one is found.
        if (s.Check && value != text.Text) return new BarcodeBox(new BarcodeMatrix(1, 1, 0), width, height, align);
        if (value.Length > MaxBarcodeText) throw text.Error($"a barcode holds at most {MaxBarcodeText} characters.");
        try
        {
            return new BarcodeBox(symbology, value, width, height, align);
        }
        catch (Exception e) when (e is ArgumentException or FormatException)
        {
            throw text.Error($"the {name.Text} barcode cannot hold this text: {e.Message}", e);
        }
    }

    private static void WriteBarcode(BarcodeBox e, TemplateOutput w)
    {
        if (e.Symbology is null || e.Text is null)
            throw new NotSupportedException("A BarcodeBox made from a finished matrix cannot be stored in a template: make it from a symbology and a text.");
        w.Begin("barcode");
        switch (e.Symbology)
        {
            case Code128: w.Json.WriteString("symbology", "code128"); break;
            case Ean13: w.Json.WriteString("symbology", "ean13"); break;
            case QrCode qr:
                w.Json.WriteString("symbology", "qr");
                w.Choice("errorCorrection", qr.Level, QrErrorCorrection.M, QrLevels);
                break;
            default:
                throw new NotSupportedException($"{e.Symbology.GetType().Name} is not a barcode symbology a template can name.");
        }
        w.Text("text", e.Text);
        w.Number("width", e.BoxWidth);
        w.Number("height", e.BoxHeight);
        w.Choice("align", e.Align, HAlign.Left, Aligns);
        w.End();
    }
}
