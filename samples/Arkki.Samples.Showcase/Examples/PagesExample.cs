using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Reading;
using static Arkki.Samples.Showcase.ReadingExample;

namespace Arkki.Samples.Showcase;

/// <summary>Taking finished files apart and putting them together in another order, and how small a file is.</summary>
public static class PagesExample
{
    /// <summary>One file for each page, named for the page: a batch of invoices back into invoices.</summary>
    public static IReadOnlyDictionary<string, byte[]> Separate(byte[] pdf)
    {
        var files = new Dictionary<string, byte[]>();
        foreach (PdfDocument one in PdfDocument.Split(pdf))
        {
            using var output = new MemoryStream();
            one.CompressObjects = true;
            one.Save(output); // or straight into a file or a response
            files.Add($"page-{files.Count + 1}.pdf", output.ToArray());
        }
        return files;
    }

    /// <summary>The last page first, a cover sheet taken from another file, and one page left out.</summary>
    public static byte[] Rearrange(byte[] pdf, byte[] other)
    {
        var doc = new PdfDocument { Info = { CreationDate = Typeset.Today } };
        doc.ImportPages(PdfReader.Open(pdf));
        doc.MovePage(doc.Pages.Count - 1, 0);
        doc.RemovePageAt(doc.Pages.Count - 1);
        PdfPage cover = doc.ImportPage(PdfReader.Open(other), 0);
        doc.MovePage(doc.Pages.Count - 1, 0);
        doc.Outline.Add(cover.IsImported ? "Cover, from the other file" : "Cover", cover);
        return doc.ToArray();
    }

    /// <summary>What a document holds before it is saved: which characters of which fonts, attachments, bookmarks, metadata.</summary>
    public static string Contents(PdfDocument doc)
    {
        var o = new StringBuilder();
        doc.ToArray();
        foreach (PdfFontUsage f in doc.FontUsage)
            Line(o, $"font {f.Font.Face.PostScriptName}: {f.GlyphCount} glyphs{(f.IsSubset ? " as a subset" : ", whole")}, {f.Characters.Length} characters, missing {f.MissingCharacters.Count}");
        foreach (PdfAttachment a in doc.Attachments) Line(o, $"attachment {a.Name}, {a.Relationship?.ToString() ?? "no relationship chosen"}");
        foreach (PdfBookmark b in doc.Outline.Items) Line(o, $"bookmark {b.Title}: page of {b.Page?.Height:0} pt, {b.Top:0} from the top, {b.Children.Count} under it");
        foreach (PdfXmpSchema x in doc.XmpSchemas)
            foreach (PdfXmpProperty p in x.Properties) Line(o, $"{x.Prefix}:{p.Name} = {p.Value} ({p.Description}; {x.NamespaceUri}, {x.Description})");
        return o.ToString();
    }

    /// <summary>What was removed, for the file of the person who has to answer for it.</summary>
    public static string RedactionReport(byte[] pdf, params string[] secrets)
    {
        PdfRedactionResult result = PdfRedactor.Redact(pdf, plan =>
        {
            // Bookmarks and attachments could repeat what the page no longer says.
            plan.KeepBookmarks = plan.KeepAttachments = false;
            foreach (string secret in secrets) plan.Text(secret);
        });
        var o = new StringBuilder();
        foreach (PdfRedactionAreaReport a in result.Areas)
            Line(o, $"page {a.PageIndex + 1} at {a.Box.X:0}, {a.Box.Y:0} ({(a.RemovedAnything ? "removed" : "nothing there")}, for \"{a.Text}\"): {a.Glyphs} characters, {a.TextsRemovedWhole} whole texts, {a.Paths} drawings, {a.ImagesBlanked} pictures in part, {a.ImagesRemoved} whole, {a.Fields} fields, {a.Annotations} comments, {a.OtherRemoved} other");
        Line(o, $"comments and fields that still hold the text: {result.AnnotationsWithText} and {result.FieldsWithText}");
        foreach (string removed in result.RemovedFromDocument) Line(o, $"from the document: {removed}");
        return o.ToString();
    }
}
