using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Rendering;

/// <summary>Sets up the picture of a page: its size, how the page lies on it, and the finished pixels.</summary>

internal static class PagePicture
{
    public static PdfPageImage Draw(PdfReader reader, int pageIndex, PdfRenderOptions options, CancellationToken cancellation)
    {
        ReaderPage page = reader.Pages[pageIndex];
        double left = Math.Min(page.Box[0], page.Box[2]), top = Math.Max(page.Box[1], page.Box[3]);
        var (width, height) = reader.GetPageSize(pageIndex);
        if (!(width > 0 && height > 0 && double.IsFinite(width) && double.IsFinite(height))) throw new InvalidDataException("The page has no size, so it cannot be drawn.");
        PdfBox area = new(0, 0, width, height);
        if (options.Area is { } wanted)
        {
            double x0 = Math.Max(0, wanted.X), y0 = Math.Max(0, wanted.Y), x1 = Math.Min(width, wanted.Right), y1 = Math.Min(height, wanted.Bottom);
            if (!(x1 > x0 && y1 > y0)) throw new ArgumentException("The area to draw has no size or lies outside the page.", nameof(options));
            area = new(x0, y0, x1 - x0, y1 - y0);
        }
        int turn = reader.GetPageRotation(pageIndex);
        bool sideways = turn is 90 or 270;
        double across = sideways ? area.Height : area.Width, down = sideways ? area.Width : area.Height;
        double scale = options.Width is { } w ? w / across : options.Dpi / 72;
        double wide = Math.Max(1, Math.Round(across * scale, MidpointRounding.AwayFromZero)), high = Math.Max(1, Math.Round(down * scale, MidpointRounding.AwayFromZero));
        if (wide * high > options.MaxPixels)
            throw new InvalidDataException($"The picture of the page would have {wide:0} by {high:0} pixels, more than {nameof(PdfRenderOptions)}.{nameof(PdfRenderOptions.MaxPixels)} allows.");

        // From the page's own coordinates to those of the area, y down; then turned; then to pixels, so that the area fills them.
        var m = new Affine(1, 0, 0, -1, -left - area.X, top - area.Y).Then(turn switch
        {
            90 => new Affine(0, 1, -1, 0, area.Height, 0),
            180 => new Affine(-1, 0, 0, -1, area.Width, area.Height),
            270 => new Affine(0, -1, 1, 0, 0, area.Width),
            _ => Affine.Identity,
        }).Then(new Affine(wide / across, 0, 0, high / down, 0, 0));

        var surface = new Surface(new PixelBox(0, 0, (int)wide, (int)high));
        if (options.Background is { } paper) Fill(surface.Data, paper);
        var report = new RenderReport();
        new PageRenderer(reader, surface, report, options.FindFont, cancellation).DrawPage(page, m, options.Annotations);
        Straighten(surface.Data);
        return new PdfPageImage(surface.Data, (int)wide, (int)high, scale * 72, report.Finish(), area, turn);
    }

    private static void Fill(byte[] pixels, Color c)
    {
        (byte r, byte g, byte b) = (Pixels.FromUnit(c.R), Pixels.FromUnit(c.G), Pixels.FromUnit(c.B));
        for (int i = 0; i < pixels.Length; i += 4) (pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]) = (r, g, b, 255);
    }

    /// <summary>Takes the opacity out of the colours again.</summary>
    private static void Straighten(byte[] pixels)
    {
        for (int i = 0; i < pixels.Length; i += 4)
        {
            int a = pixels[i + 3];
            if (a is 0 or 255) continue;
            for (int k = 0; k < 3; k++) pixels[i + k] = (byte)Math.Min(255, (pixels[i + k] * 255 + a / 2) / a);
        }
    }
}
