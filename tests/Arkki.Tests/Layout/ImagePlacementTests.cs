using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Arkki.Pdf;
using Arkki.Pdf.Layout;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary><see cref="ImageBox.AspectRatio"/> and <see cref="ImageBox.Anchor"/>, with every fit and crop, in code and in templates.</summary>
internal static class ImagePlacementTests
{
    // 32 × 16 pixels: twice as wide as it is tall.
    private static readonly PdfImage Picture =
        PdfImage.Load(File.ReadAllBytes(Path.Combine(TestData.Root, "tests", "Arkki.Tests", "Data", "Images", "orientation-1.jpg")));

    private readonly record struct Rect(double X, double Y, double Width, double Height)
    {
        public bool Is(Rect o) => Near(X, o.X) && Near(Y, o.Y) && Near(Width, o.Width) && Near(Height, o.Height);
    }

    private static bool Near(double a, double b) => Math.Abs(a - b) < 0.02;

    public static void Run()
    {
        Combinations();
        Frames();
        Arguments();
        Templates();
    }

    /// <summary>Draws a box at (10, 20) and reads the whole picture's place and the clip, if any, from the page's operators.</summary>
    private static (Rect Picture, Rect? Clip, string Content) Draw(ImageBox box, double width)
    {
        PdfCanvas canvas = new PdfDocument().AddPage(500, 500).Canvas;
        box.Layout(width, 500).Fragment!.Draw(canvas, 10, 20);
        string content = Encoding.ASCII.GetString(canvas.Content);
        static double[] Numbers(Match m) => [.. m.Groups.Values.Skip(1).Select(g => double.Parse(g.Value, CultureInfo.InvariantCulture))];
        double[] at = Numbers(Regex.Match(content, @"q (\S+) 0 0 -(\S+) (\S+) (\S+) cm /AkI1 Do Q"));
        Match clip = Regex.Match(content, @"(\S+) (\S+) (\S+) (\S+) re W n");
        double[] c = clip.Success ? Numbers(clip) : [];
        return (new Rect(at[2], at[3] - at[1], at[0], at[1]), clip.Success ? new Rect(c[0], c[1], c[2], c[3]) : null, content);
    }

    private static void Combinations()
    {
        int cases = 0;
        ImageCrop[] crops = [ImageCrop.None, new(0.5, 0, 0.25, 0), new(0.1, 0.2, 0, 0.3)];
        foreach (ImageFit fit in Enum.GetValues<ImageFit>())
        foreach (double? ratio in new double?[] { null, 0.75, 1, 3 })
        foreach (ImageCrop crop in crops)
        foreach (HAlign h in new[] { HAlign.Left, HAlign.Center, HAlign.Right })
        foreach (VAlign v in Enum.GetValues<VAlign>())
        {
            cases++;
            string name = $"{fit}, ratio {ratio?.ToString(CultureInfo.InvariantCulture) ?? "none"}, crop {crop.Left}/{crop.Top}/{crop.Right}/{crop.Bottom}, anchor {h} {v}";
            var box = new ImageBox(Picture, 120, 80, HAlign.Right) { Fit = fit, AspectRatio = ratio, Crop = crop, Anchor = new ImageAnchor(h, v) };
            var (picture, clip, content) = Draw(box, 200);
            // The part left by the crop, where it was drawn.
            var shown = new Rect(picture.X + crop.Left * picture.Width, picture.Y + crop.Top * picture.Height,
                picture.Width * (1 - crop.Left - crop.Right), picture.Height * (1 - crop.Top - crop.Bottom));
            Check($"{name}: the picture keeps its shape", Math.Abs(picture.Width - 2 * picture.Height) < 0.05, content);

            // The frame: the largest of its shape within 120 × 80, at the right of the 200 points offered.
            double shape = ratio ?? (fit == ImageFit.Cover ? 1.5 : shown.Width / shown.Height);
            double width = Math.Min(120, 80 * shape), height = width / shape;
            var frame = new Rect(10 + 200 - width, 20, width, height);
            Check($"{name}: the box takes the frame's height", Near(box.Layout(200, 500).Fragment!.Height, height), content);

            if (fit == ImageFit.Cover)
            {
                Check($"{name}: the clip is the frame", clip is { } c && c.Is(frame), content);
                Check($"{name}: the picture fills the frame", shown.X < frame.X + 0.02 && shown.Y < frame.Y + 0.02
                    && shown.X + shown.Width > frame.X + width - 0.02 && shown.Y + shown.Height > frame.Y + height - 0.02, content);
            }
            else
            {
                Check($"{name}: a clip only for a crop, around what it leaves", crop.IsNone ? clip is null : clip is { } c && c.Is(shown), content);
                Check($"{name}: all of the picture is in the frame", shown.X > frame.X - 0.02 && shown.Y > frame.Y - 0.02
                    && shown.X + shown.Width < frame.X + width + 0.02 && shown.Y + shown.Height < frame.Y + height + 0.02, content);
            }
            Check($"{name}: it is as large as fits", Near(shown.Width, width) || Near(shown.Height, height), content);

            double across = shown.X - frame.X, down = shown.Y - frame.Y;
            Check($"{name}: anchored across", Near(across, h switch { HAlign.Left => 0, HAlign.Right => width - shown.Width, _ => (width - shown.Width) / 2 }), content);
            Check($"{name}: anchored down", Near(down, v switch { VAlign.Top => 0, VAlign.Bottom => height - shown.Height, _ => (height - shown.Height) / 2 }), content);
        }
        Equal("every combination was drawn", 216, cases);

        // The default anchor draws as an image without one always did.
        foreach (ImageFit fit in Enum.GetValues<ImageFit>())
            foreach (ImageCrop crop in crops)
                Equal($"{fit}, crop {crop.Left}: the centre is the default", Draw(new ImageBox(Picture, 100, 100) { Fit = fit, Crop = crop }, 200).Content,
                    Draw(new ImageBox(Picture, 100, 100) { Fit = fit, Crop = crop, Anchor = ImageAnchor.Center }, 200).Content);
    }

    private static void Frames()
    {
        var portrait = new ImageBox(Picture, 300, 1000) { Fit = ImageFit.Cover, AspectRatio = 0.75 };
        foreach (double width in new[] { 60.0, 150, 300, 400 })
            Check($"the height follows a width of {width}", Near(portrait.Layout(width, 2000).Fragment!.Height, Math.Min(width, 300) / 0.75));
        Check("the largest height holds, and the shape with it", Draw(new ImageBox(Picture, 300, 40) { Fit = ImageFit.Cover, AspectRatio = 0.75 }, 300).Clip is { } c && c.Is(new Rect(10, 20, 30, 40)));
        Check("a frame taller than the room waits for the next page", portrait.Layout(150, 199).Status == LayoutStatus.None);
        PdfCanvas canvas = new PdfDocument().AddPage().Canvas;
        portrait.Layout(-5, 100).Fragment!.Draw(canvas, 0, 0);
        Check("no width, no picture", !Encoding.ASCII.GetString(canvas.Content).Contains("Do"));

        // In an automatic column the frame is as wide as its limits let it be, and keeps its shape when squeezed.
        FlowDocument Flow(double page) => new()
        {
            Content = new Table([new TableColumn(Len.Auto()), new TableColumn(Len.Star() with { Min = 50 })]) { CellPaddingX = 0, CellPaddingY = 0 }
                .AddRow(new ImageBox(Picture, 200, 120) { Fit = ImageFit.Cover, AspectRatio = 1.5 }, new Spacer(0)),
            PageWidth = page, Margins = new Margins(0, 0, 0, 0),
        };
        ElementBox wide = Flow(400).Diagnose().Pages[0].Elements.Single(e => e.Element == "image"), narrow = Flow(140).Diagnose().Pages[0].Elements.Single(e => e.Element == "image");
        Check("an automatic column gives the frame its largest size", Near(wide.Width, 180) && Near(wide.Height, 120), wide.ToString());
        Check("a squeezed one keeps its shape", Near(narrow.Width, 90) && Near(narrow.Height, 60), narrow.ToString());
    }

    private static void Arguments()
    {
        foreach (double bad in new[] { 0, -1, double.NaN, double.PositiveInfinity, 0.0001, 1001 })
            Throws<ArgumentOutOfRangeException>($"an aspect ratio of {bad}", () => _ = new ImageBox(Picture, 10, 10) { AspectRatio = bad });
        Throws<ArgumentOutOfRangeException>("a justified anchor", () => _ = new ImageBox(Picture, 10, 10) { Anchor = new ImageAnchor(HAlign.Justify, VAlign.Top) });
        Throws<ArgumentOutOfRangeException>("an unknown vertical anchor", () => _ = new ImageBox(Picture, 10, 10) { Anchor = new ImageAnchor(HAlign.Left, (VAlign)9) });
        Equal("the default anchor", ImageAnchor.Center, new ImageBox(Picture, 10, 10).Anchor);
    }

    private static void Templates()
    {
        var resources = new TemplateResources().AddImage("photo", Picture);
        const string Json = """
            { "version": 1, "content": { "type": "column", "children": [
              { "type": "image", "image": "photo", "maxWidth": 100, "maxHeight": 100, "fit": "cover", "aspectRatio": 0.75, "anchor": ["center", "top"] },
              { "type": "image", "image": "photo", "maxWidth": 100, "maxHeight": 100 } ] } }
            """;
        FlowDocument flow = DocumentTemplate.Parse(Json).Bind(resources, new TemplateData());
        var image = (ImageBox)((Column)flow.Content).Children[0];
        Check("a template sets the ratio and the anchor", image.AspectRatio == 0.75 && image.Anchor == new ImageAnchor(HAlign.Center, VAlign.Top));
        string written = string.Concat(DocumentTemplate.From(flow, resources).ToJson().Where(ch => !char.IsWhiteSpace(ch)));
        Check("both are written back", written.Contains("\"aspectRatio\":0.75,\"anchor\":[\"center\",\"top\"]"), written);
        Check("defaults are not written", written.Split("aspectRatio").Length == 2 && written.Split("anchor").Length == 2, written);
        Equal("what is written reads back the same", written, string.Concat(DocumentTemplate.From(DocumentTemplate.Parse(written).Bind(resources, new TemplateData()), resources).ToJson().Where(ch => !char.IsWhiteSpace(ch))));

        void Refused(string what, string from, string to, string path)
        {
            try { DocumentTemplate.Parse(Json.Replace(from, to)).Bind(resources, new TemplateData()); Check($"{what} is refused", false, "no exception"); }
            catch (InvalidDataException e) { Check($"{what} is refused, and where", e.Message.Contains(path), e.Message); }
        }
        const string Anchor = "[\"center\", \"top\"]";
        Refused("one word for an anchor", Anchor, "[\"top\"]", "children[0].anchor");
        Refused("a word that is no anchor", Anchor, "\"top\"", "children[0].anchor");
        Refused("the words the wrong way round", Anchor, "[\"top\", \"center\"]", "children[0].anchor[0]");
        Refused("a justified anchor", Anchor, "[\"justify\", \"top\"]", "children[0].anchor[0]");
        Refused("a number for an anchor", Anchor, "[\"left\", 1]", "children[0].anchor[1]");
        Refused("a ratio of zero", "0.75", "0", "children[0].aspectRatio");
        Refused("a ratio that is a text", "0.75", "\"3:4\"", "children[0].aspectRatio");
    }
}
