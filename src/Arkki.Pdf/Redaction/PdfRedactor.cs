using Arkki.Pdf.Reading;
using Arkki.Pdf.Redaction;

namespace Arkki.Pdf;

/// <summary>
/// Secure redaction: removes what lies in marked areas of an existing file from the file itself, not only from view.
/// Afterwards no glyph, image sample or path segment that lay in an area is in the page's content, the document-level
/// items that could repeat removed words are absent unless kept, and nothing of an earlier revision is in the file.
/// The result is read back and checked before it is returned; what cannot be checked, or placed, fails closed.
/// </summary>
public static class PdfRedactor
{
    /// <summary>
    /// Redacts a file. <paramref name="plan"/> marks areas and texts; the call removes what lies in them, paints each
    /// area with a filled box, writes a new file and checks it.
    /// <list type="bullet">
    /// <item>Text: every glyph whose box reaches into an area is taken out of its string, in the page's content and in
    /// every form it paints, visible or not; the glyphs that stay keep their places. Text whose place cannot be known
    /// exactly (a font without exact widths, a Type 3 font, vertical writing) is removed whole when its line can reach an area.</item>
    /// <item>Images: blanked where an area covers them when they are stored as samples (unfiltered or Flate) or as
    /// sequential Huffman JPEG, with their masks; removed whole otherwise, and always when inline.</item>
    /// <item>Drawings: paths are cut at the area's edge; what lies outside is painted as before.</item>
    /// <item>Annotations whose box touches an area go, and form fields go with their values.</item>
    /// <item>The document loses its XMP metadata, document information, bookmarks, named destinations, attachments and
    /// signatures, unless the plan keeps the information, bookmarks or attachments.</item>
    /// <item>The tags of a tagged file stay, without the elements whose content went, and without the alternative texts,
    /// replacement texts and titles of those that lost some of it.</item>
    /// </list>
    /// It does not hide the length of removed text, find words drawn as pictures or outlines, or remove the same words
    /// elsewhere: the caller marks them.
    /// </summary>
    /// <param name="pdf">The file's bytes; they are not changed.</param>
    /// <param name="plan">Marks what to remove.</param>
    /// <param name="options">The password and limits to open the file with; null opens it with the built-in limits.</param>
    /// <returns>The new file, which is not encrypted, and a report of what was removed.</returns>
    /// <exception cref="ArgumentOutOfRangeException">An area names a page the file does not have.</exception>
    /// <exception cref="InvalidDataException">The file is damaged, or a redacted page's content cannot be read to its end or exactly; or a limit is reached.</exception>
    /// <exception cref="NotSupportedException">A redacted page's content is coded with a filter Arkki does not decode.</exception>
    /// <exception cref="PdfPasswordException">The file is encrypted and the password does not open it.</exception>
    /// <exception cref="InvalidOperationException">The new file still holds something in an area, or a marked text: nothing is returned.</exception>
    public static PdfRedactionResult Redact(byte[] pdf, Action<PdfRedactionPlan> plan, PdfReaderOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(pdf);
        ArgumentNullException.ThrowIfNull(plan);
        var marks = new PdfRedactionPlan();
        plan(marks);
        PdfReader reader = options is null ? PdfReader.Open(pdf) : PdfReader.Open(pdf, options);

        var reports = new List<PdfRedactionAreaReport>();
        var areas = new List<RedactionArea>[reader.PageCount];
        var canvas = new List<PdfBox>[reader.PageCount];
        for (int i = 0; i < areas.Length; i++) { areas[i] = []; canvas[i] = []; }
        void Mark(int page, PdfBox box, Color color, string? text)
        {
            var report = new PdfRedactionAreaReport(page, box, text);
            reports.Add(report);
            areas[page].Add(new RedactionArea(ToDefaultSpace(reader.Pages[page], box), color, report));
            canvas[page].Add(box);
        }
        foreach (var (page, box, color) in marks.Areas)
        {
            if (page >= reader.PageCount) throw new ArgumentOutOfRangeException(nameof(plan), $"An area names page {page}, and the file has {reader.PageCount} pages.");
            Mark(page, box, color, null);
        }
        foreach (var (text, color) in marks.Texts)
            foreach (PdfTextMatch match in reader.SearchText(text, Search))
                foreach (PdfBox box in match.Boxes)
                    if (box.Width > 0 && box.Height > 0) Mark(match.PageIndex, box, color, text);

        var matcher = new TextMatcher(marks.Texts.Select(t => t.Text));
        var writer = new RedactionWriter(reader, marks, areas, matcher);
        byte[] result = writer.Write();
        RedactionCheck.Verify(result, areas, canvas, [.. marks.Texts.Select(t => t.Text)], matcher);
        return new PdfRedactionResult(result, reports, writer.Removed, writer.AnnotationsWithText, writer.FieldsWithText);
    }

    /// <summary>How a marked text is looked for, on pages and in appearances, before and after.</summary>
    internal static readonly PdfTextSearchOptions Search = new() { IgnoreCase = true, IgnoreCharacterForms = true };

    /// <summary>A box on the page's canvas (from the crop box's top-left corner, y down) in the page's default space.</summary>
    private static Rect ToDefaultSpace(ReaderPage page, PdfBox box)
    {
        double left = Math.Min(page.Box[0], page.Box[2]), top = Math.Max(page.Box[1], page.Box[3]);
        return new Rect(left + box.X, top - box.Bottom, left + box.Right, top - box.Y);
    }
}
