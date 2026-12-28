using System.Globalization;
using Arkki.Pdf;
using Arkki.Pdf.Reading;

namespace Arkki.Samples.Showcase;

/// <summary>Pages as pictures: a thumbnail for a list, a page to print, a part of a page, and what a picture lacks.</summary>
public static class PictureExample
{
    /// <summary>
    /// A small picture of the first page, for a list of documents. The file may come from anyone, so the page gets two
    /// seconds: null when it took longer, or asked for more than a page does.
    /// </summary>
    public static byte[]? Thumbnail(byte[] pdf, int width)
    {
        using var time = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        try { return PdfReader.Open(pdf).RenderPage(0, new PdfRenderOptions { Width = width, MaxPixels = 1_000_000 }, time.Token).ToJpeg(80); }
        catch (Exception e) when (e is OperationCanceledException or InvalidDataException) { return null; }
    }

    /// <summary>The top of a page without a paper of its own, to lay over something else: comments and fields are left out.</summary>
    public static byte[] Letterhead(byte[] pdf, double height)
    {
        PdfReader reader = PdfReader.Open(pdf);
        var options = new PdfRenderOptions
        {
            Dpi = 150, Background = null, Annotations = false, Area = new PdfBox(0, 0, reader.GetPageSize(0).Width, height),
        };
        return reader.RenderPage(0, options).ToPng();
    }

    /// <summary>
    /// Draws every page of a file from outside and tells how it went: how much of the paper has something on it, and what
    /// is not in the picture as the file has it. <paramref name="fonts"/> has the fonts of the company that sent it.
    /// </summary>
    public static string Look(byte[] pdf, IReadOnlyDictionary<string, byte[]> fonts)
    {
        PdfReader reader = PdfReader.Open(pdf);
        var options = new PdfRenderOptions { Dpi = 72, MaxPixels = 4_000_000, FindFont = name => fonts.GetValueOrDefault(name) };
        var o = new StringWriter(CultureInfo.InvariantCulture) { NewLine = "\n" };
        for (int i = 0; i < reader.PageCount; i++)
        {
            PdfPageImage picture = reader.RenderPage(i, options);
            o.WriteLine($"page {i + 1}: {picture.Width} by {picture.Height} pixels at {picture.Dpi} to the inch, {Ink(picture):0} % drawn on, {(picture.IsComplete ? "complete" : "something is missing")}");
            foreach (PdfRenderIssue issue in picture.Issues) o.WriteLine($"  {Advice(issue)} ({issue})");
        }
        return o.ToString();
    }

    /// <summary>
    /// Says what looks different between two versions of a document, page by page: where on the page, and the words that
    /// stand there in each. A test that holds the looks of an invoice does the same and fails when the answer is not empty;
    /// <paramref name="pictures"/> gets a picture of each page that differs, with the differences in red, to look at.
    /// </summary>
    public static string Changes(byte[] before, byte[] after, IDictionary<int, byte[]>? pictures = null)
    {
        PdfReader old = PdfReader.Open(before), now = PdfReader.Open(after);
        var o = new StringWriter(CultureInfo.InvariantCulture) { NewLine = "\n" };
        if (old.PageCount != now.PageCount) o.WriteLine($"{old.PageCount} pages became {now.PageCount}");
        for (int i = 0; i < Math.Min(old.PageCount, now.PageCount); i++)
        {
            PdfImageDifference difference = old.RenderPage(i).Compare(now.RenderPage(i));
            if (difference.IsSame) continue;
            o.WriteLine($"page {i + 1}: {100.0 * difference.DifferentPixels / ((long)difference.Width * difference.Height):0.00} % of the picture differs, in {difference.Areas.Count} places");
            foreach (PdfBox area in difference.Areas)
            {
                // The whole lines the difference touches, since one changed digit says little by itself.
                var lines = new PdfBox(0, area.Y - 2, old.GetPageSize(i).Width, area.Height + 4);
                o.WriteLine($"  {area.X:0}, {area.Y:0}: \"{Words(old.ExtractText(i, lines))}\" is now \"{Words(now.ExtractText(i, lines))}\"");
            }
            pictures?.Add(i, difference.ToPng());
        }
        return o.ToString();
    }

    private static string Words(string text)
    {
        string words = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return words.Length > 60 ? words[..60] + "…" : words;
    }

    private static double Ink(PdfPageImage picture)
    {
        int drawn = 0;
        ReadOnlySpan<byte> pixels = picture.Pixels.Span;
        for (int i = 0; i < pixels.Length; i += 4) if (pixels[i] < 250 || pixels[i + 1] < 250 || pixels[i + 2] < 250) drawn++;
        return 100.0 * drawn / (picture.Width * picture.Height);
    }

    private static string Advice(PdfRenderIssue issue) => issue.Kind switch
    {
        PdfRenderIssueKind.FontReplaced => $"{issue.Count} letters look a little different: get the font {issue.FontName}",
        PdfRenderIssueKind.CharacterNotDrawn => $"{issue.Count} characters are missing: get the font {issue.FontName}",
        PdfRenderIssueKind.ImageNotDrawn or PdfRenderIssueKind.ContentNotDrawn => $"look at the page in a viewer: {issue.Detail}",
        PdfRenderIssueKind.Simplified => $"the page is nearly right: {issue.Detail}",
        _ => "something else",
    };
}
