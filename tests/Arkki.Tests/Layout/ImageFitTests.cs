using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Layout;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary><see cref="ImageBox"/>'s fits (contain, cover) and crops, in code and in templates.</summary>
internal static class ImageFitTests
{
    // 32 × 16 pixels: red, green, blue and yellow quarters (top left, top right, bottom left, bottom right).
    private static readonly PdfImage Quarters =
        PdfImage.Load(File.ReadAllBytes(Path.Combine(TestData.Root, "tests", "Arkki.Tests", "Data", "Images", "orientation-1.jpg")));

    public static void Run()
    {
        Sizes();
        Drawing();
        Arguments();
        Templates();
        Rendered();
    }

    private static Fragment Lay(ImageBox box, double width = 500, double height = 500) => box.Layout(width, height).Fragment!;

    private static string Content(ImageBox box)
    {
        var doc = new PdfDocument();
        PdfCanvas c = doc.AddPage(500, 500).Canvas;
        Lay(box).Draw(c, 10, 20);
        return Encoding.ASCII.GetString(c.Content);
    }

    private static void Sizes()
    {
        Fragment contain = Lay(new ImageBox(Quarters, 100, 100));
        Equal("contain keeps the shape: height", 50.0, contain.Height);
        Fragment cover = Lay(new ImageBox(Quarters, 100, 100) { Fit = ImageFit.Cover });
        Equal("cover fills the box: height", 100.0, cover.Height);
        Equal("cover takes the offered width as a block", 500.0, cover.Width);
        Fragment narrow = Lay(new ImageBox(Quarters, 100, 100) { Fit = ImageFit.Cover }, width: 60);
        Equal("cover in a narrower column fills what there is: height", 100.0, narrow.Height);
        Fragment cropped = Lay(new ImageBox(Quarters, 100, 100) { Crop = new ImageCrop(0.5, 0, 0, 0) });
        Equal("a crop to the right half is square: height", 100.0, cropped.Height);
        Check("a cover that does not fit the page height goes to the next page",
            new ImageBox(Quarters, 100, 100) { Fit = ImageFit.Cover }.Layout(500, 99).Fragment is null);
    }

    private static void Drawing()
    {
        string plain = Content(new ImageBox(Quarters, 100, 100));
        Equal("contain with no crop draws as before", plain, Content(new ImageBox(Quarters, 100, 100) { Fit = ImageFit.Contain, Crop = ImageCrop.None }));
        Check("contain with no crop does not clip", !plain.Contains(" re W n"), plain);

        // Cover: 32 × 16 into 100 × 100 is scaled to 200 × 100, centred: 50 points cut off each side.
        string cover = Content(new ImageBox(Quarters, 100, 100) { Fit = ImageFit.Cover });
        Check("cover clips to the box", cover.Contains("10 20 100 100 re W n"), cover);
        Check("cover draws the picture centred and overflowing", cover.Contains("q 200 0 0 -100 -40 120 cm /AkI1 Do Q"), cover);

        // A crop of the left half: the right half (16 × 16) fills a 100-point square, the picture is 200 wide.
        string crop = Content(new ImageBox(Quarters, 100, 100) { Crop = new ImageCrop(0.5, 0, 0, 0) });
        Check("a crop clips to the shown part", crop.Contains("10 20 100 100 re W n"), crop);
        Check("a crop moves the cut part out of the box", crop.Contains("q 200 0 0 -100 -90 120 cm /AkI1 Do Q"), crop);

        // Right alignment moves the clip with the picture.
        string right = Content(new ImageBox(Quarters, 100, 100, HAlign.Right) { Crop = new ImageCrop(0.5, 0, 0, 0) });
        Check("an aligned crop clips where the picture is", right.Contains("410 20 100 100 re W n"), right);
    }

    private static void Arguments()
    {
        Throws<ArgumentOutOfRangeException>("a negative crop", () => _ = new ImageBox(Quarters, 10, 10) { Crop = new ImageCrop(-0.1, 0, 0, 0) });
        Throws<ArgumentOutOfRangeException>("a crop of all the width", () => _ = new ImageBox(Quarters, 10, 10) { Crop = new ImageCrop(0.5, 0, 0.5, 0) });
        Throws<ArgumentOutOfRangeException>("a crop that is not a number", () => _ = new ImageBox(Quarters, 10, 10) { Crop = new ImageCrop(0, double.NaN, 0, 0) });
        Throws<ArgumentOutOfRangeException>("an unknown fit", () => _ = new ImageBox(Quarters, 10, 10) { Fit = (ImageFit)7 });
        Check("an empty crop is none", new ImageCrop().IsNone && ImageCrop.None.IsNone && !new ImageCrop(0, 0, 0, 0.1).IsNone);
    }

    private static void Templates()
    {
        var resources = new TemplateResources().AddImage("photo", Quarters);
        string json = """
            { "version": 1, "page": { "size": "A4" }, "content": { "type": "column", "children": [
              { "type": "image", "image": "photo", "maxWidth": 100, "maxHeight": 100, "fit": "cover", "crop": [0.1, 0, 0.1, 0.25] },
              { "type": "image", "image": "photo", "maxWidth": 100, "maxHeight": 100 } ] } }
            """;
        DocumentTemplate template = DocumentTemplate.Parse(json);
        FlowDocument flow = template.Bind(resources, new TemplateData());
        var column = (Column)flow.Content;
        var first = (ImageBox)column.Children[0];
        Equal("a template sets the fit", ImageFit.Cover, first.Fit);
        Equal("a template sets the crop", new ImageCrop(0.1, 0, 0.1, 0.25), first.Crop);
        string written = string.Concat(DocumentTemplate.From(flow, resources).ToJson().Where(ch => !char.IsWhiteSpace(ch)));
        Check("the fit and crop are written back", written.Contains("\"fit\":\"cover\"") && written.Contains("\"crop\":[0.1,0,0.1,0.25]"), written);
        Check("defaults are not written", !written[(written.LastIndexOf("\"image\"", StringComparison.Ordinal))..].Contains("fit"), written);

        foreach (var (crop, why) in new[] { ("[0.5, 0, 0.5, 0]", "leaves nothing"), ("[0, 0, 0]", "three sides"), ("[1, 0, 0, 0]", "a whole side"), ("\"half\"", "not a list") })
            Throws<InvalidDataException>($"a template crop that {why} is refused", () => DocumentTemplate.Parse(json.Replace("[0.1, 0, 0.1, 0.25]", crop)).Bind(resources, new TemplateData()));
        Throws<InvalidDataException>("an unknown fit is refused", () => DocumentTemplate.Parse(json.Replace("\"cover\"", "\"stretch\"")).Bind(resources, new TemplateData()));
    }

    private static void Rendered()
    {
        var doc = new PdfDocument();
        doc.Info.CreationDate = TestData.Date;
        PdfCanvas c = doc.AddPage(100, 100).Canvas;
        Lay(new ImageBox(Quarters, 40, 40) { Crop = new ImageCrop(0.5, 0, 0, 0) }).Draw(c, 0, 0);
        Lay(new ImageBox(Quarters, 40, 40) { Fit = ImageFit.Cover }).Draw(c, 0, 50);
        byte[] pdf = doc.ToArray();
        External.QpdfClean("image fits", pdf);
        if (External.Render(pdf) is not { } px) return;
        (byte R, byte G, byte B) At(int x, int y) { int i = (y * px.Width + x) * 3; return (px.Rgb[i], px.Rgb[i + 1], px.Rgb[i + 2]); }
        Check("the crop shows the right half: green on top", At(20, 8) is { R: < 80, G: > 150, B: < 80 }, At(20, 8).ToString());
        Check("the crop shows the right half: yellow below", At(20, 32) is { R: > 180, G: > 170, B: < 80 }, At(20, 32).ToString());
        Check("nothing is drawn past the crop", At(60, 20) is { R: > 240, G: > 240, B: > 240 }, At(60, 20).ToString());
        Check("cover shows the middle: red left of centre", At(15, 60) is { R: > 180, G: < 80, B: < 80 }, At(15, 60).ToString());
        Check("cover shows the middle: green right of centre", At(25, 60) is { R: < 80, G: > 150, B: < 80 }, At(25, 60).ToString());
        Check("nothing is drawn past the cover box", At(45, 60) is { R: > 240, G: > 240, B: > 240 }, At(45, 60).ToString());
    }
}
