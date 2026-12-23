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
    // {"type": "image", "graphic": "vector-logo", "maxWidth": "50mm", "maxHeight": "20mm"}
    // {"type": "image", "image": "photo", "maxWidth": "30mm", "maxHeight": "40mm", "fit": "cover", "crop": [0.1, 0, 0.1, 0]}
    // {"type": "image", "image": "photo", "maxWidth": "60mm", "maxHeight": "80mm", "fit": "cover", "aspectRatio": 0.75, "anchor": ["center", "top"]}
    private static ImageBox ReadImage(TemplateNode n, TemplateScope s)
    {
        double maxWidth = n.RequiredLength("maxWidth"), maxHeight = n.RequiredLength("maxHeight");
        HAlign align = n.Choice("align", HAlign.Left, Aligns);
        ImageFit fit = n.Choice("fit", ImageFit.Contain, Fits);
        ImageCrop crop = ReadCrop(n);
        double? ratio = n.Number("aspectRatio", ImageBox.MinAspectRatio, ImageBox.MaxAspectRatio);
        ImageAnchor anchor = ReadAnchor(n);
        var (alt, decorative) = ReadAlt(n, s);
        if (n.Child("graphic") is { } graphicName)
        {
            if (n.Has("image")) throw n.Error("give either \"image\" or \"graphic\", not both.");
            return s.Resources.Graphics.TryGet(graphicName.Text, out PdfGraphic? graphic) ? new ImageBox(graphic, maxWidth, maxHeight, align) { Fit = fit, Crop = crop, AspectRatio = ratio, Anchor = anchor, Alt = alt, Decorative = decorative }
                : throw graphicName.Error($"no graphic is named '{Shorten(graphicName.Text)}'; {s.Resources.Graphics.Describe()}.");
        }
        TemplateNode name = n.Required("image");
        return s.Resources.Images.TryGet(name.Text, out PdfImage? image) ? new ImageBox(image, maxWidth, maxHeight, align) { Fit = fit, Crop = crop, AspectRatio = ratio, Anchor = anchor, Alt = alt, Decorative = decorative }
            : throw name.Error($"no image is named '{Shorten(name.Text)}'; {s.Resources.Images.Describe()}.");
    }

    // "alt": "Photo of {{product}}", or "decorative": true
    private static (string? Alt, bool Decorative) ReadAlt(TemplateNode n, TemplateScope s)
    {
        bool decorative = n.Bool("decorative", false);
        if (n.Child("alt") is not { } alt) return (null, decorative);
        if (decorative) throw alt.Error("a decoration has no description: give either \"alt\" or \"decorative\".");
        string text = s.Expand(alt);
        // A placeholder whose value is empty leaves the picture without a description.
        return (string.IsNullOrWhiteSpace(text) ? null : text, false);
    }

    private static void WriteAlt(string? alt, bool decorative, TemplateOutput w)
    {
        if (alt is not null) w.Text("alt", alt);
        w.Bool("decorative", decorative, false);
    }

    private static readonly (string, ImageFit)[] Fits = [("contain", ImageFit.Contain), ("cover", ImageFit.Cover)];

    private static readonly (string, HAlign)[] AnchorsAcross = [("left", HAlign.Left), ("center", HAlign.Center), ("right", HAlign.Right)];

    // "anchor": [horizontal, vertical], as in ["center", "top"].
    private static ImageAnchor ReadAnchor(TemplateNode n)
    {
        if (!n.Has("anchor")) return ImageAnchor.Center;
        TemplateNode[] sides = [.. n.Items("anchor")];
        if (sides.Length != 2) throw n.Error("anchor", "give two words: [horizontal, vertical], such as [\"center\", \"top\"].");
        return new ImageAnchor(sides[0].AsChoice(AnchorsAcross), sides[1].AsChoice(VAligns));
    }

    // "crop": [left, top, right, bottom], each a fraction of the picture.
    private static ImageCrop ReadCrop(TemplateNode n)
    {
        if (!n.Has("crop")) return ImageCrop.None;
        double[] sides = [.. n.Items("crop").Select(side => side.AsNumber(0, 1))];
        if (sides.Length != 4) throw n.Error("crop", "give four fractions: [left, top, right, bottom].");
        if (sides.Any(side => side >= 1)) throw n.Error("crop", "each side is a fraction below 1.");
        var crop = new ImageCrop(sides[0], sides[1], sides[2], sides[3]);
        if (sides[0] + sides[2] >= 1 || sides[1] + sides[3] >= 1) throw n.Error("crop", "the sides together must leave part of the picture.");
        return crop;
    }

    private static void WriteImage(ImageBox e, TemplateOutput w)
    {
        w.Begin("image");
        if (e.Image is { } image) w.Image("image", image);
        else w.Graphic("graphic", e.Graphic!);
        w.Number("maxWidth", e.MaxWidth);
        w.Number("maxHeight", e.MaxHeight);
        w.Choice("align", e.Align, HAlign.Left, Aligns);
        w.Choice("fit", e.Fit, ImageFit.Contain, Fits);
        if (!e.Crop.IsNone) w.Numbers("crop", [e.Crop.Left, e.Crop.Top, e.Crop.Right, e.Crop.Bottom]);
        if (e.AspectRatio is { } ratio) w.Number("aspectRatio", ratio);
        if (e.Anchor != ImageAnchor.Center)
        {
            w.Json.WriteStartArray("anchor");
            w.Json.WriteStringValue(AnchorsAcross.First(a => a.Item2 == e.Anchor.Horizontal).Item1);
            w.Json.WriteStringValue(VAligns.First(a => a.Item2 == e.Anchor.Vertical).Item1);
            w.Json.WriteEndArray();
        }
        WriteAlt(e.Alt, e.Decorative, w);
        w.End();
    }

    // More than the largest symbol of any of them holds; a longer text is refused before any symbology sizes a matrix for it.
    private const int MaxBarcodeText = 8000;

    private const string Symbologies = "code128, ean13, itf14, qr, dataMatrix, pdf417";

    // {"type": "barcode", "symbology": "code128", "text": "{{barcode}}", "width": "105mm", "height": "12mm"}
    private static BarcodeBox ReadBarcode(TemplateNode n, TemplateScope s)
    {
        TemplateNode name = n.Required("symbology");
        IBarcodeSymbology symbology = name.Text switch
        {
            "code128" => new Code128(),
            "ean13" => new Ean13(),
            "itf14" => new Itf14(),
            "qr" => new QrCode(n.Choice("errorCorrection", QrErrorCorrection.M, QrLevels)),
            "dataMatrix" => new DataMatrix { Gs1 = n.Bool("gs1", false) },
            "pdf417" => new Pdf417 { ErrorCorrectionLevel = n.Int("errorCorrectionLevel", 0, 8), Columns = n.Int("columns", 1, 30) },
            _ => throw name.Error($"must be one of: {Symbologies}."),
        };
        TemplateNode text = n.Required("text");
        double width = n.RequiredLength("width"), height = n.RequiredLength("height");
        HAlign align = n.Choice("align", HAlign.Left, Aligns);
        var (alt, decorative) = ReadAlt(n, s);
        string value = s.Expand(text);
        // In a check there is no data to encode; a text without placeholders is encoded, so a bad one is found.
        if (s.Check && value != text.Text) return new BarcodeBox(new BarcodeMatrix(1, 1, 0), width, height, align) { Alt = alt, Decorative = decorative };
        if (value.Length > MaxBarcodeText) throw text.Error($"a barcode holds at most {MaxBarcodeText} characters.");
        try
        {
            return new BarcodeBox(symbology, value, width, height, align) { Alt = alt, Decorative = decorative };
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
            case Itf14: w.Json.WriteString("symbology", "itf14"); break;
            case QrCode qr:
                w.Json.WriteString("symbology", "qr");
                w.Choice("errorCorrection", qr.Level, QrErrorCorrection.M, QrLevels);
                break;
            case DataMatrix matrix:
                w.Json.WriteString("symbology", "dataMatrix");
                w.Bool("gs1", matrix.Gs1, false);
                break;
            case Pdf417 pdf417:
                w.Json.WriteString("symbology", "pdf417");
                w.Int("errorCorrectionLevel", pdf417.ErrorCorrectionLevel);
                w.Int("columns", pdf417.Columns);
                break;
            default:
                throw new NotSupportedException($"{e.Symbology.GetType().Name} is not a barcode symbology a template can name.");
        }
        w.Text("text", e.Text);
        w.Number("width", e.BoxWidth);
        w.Number("height", e.BoxHeight);
        w.Choice("align", e.Align, HAlign.Left, Aligns);
        WriteAlt(e.Alt, e.Decorative, w);
        w.End();
    }
}
