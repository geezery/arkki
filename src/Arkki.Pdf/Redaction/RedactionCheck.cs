using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Redaction;

/// <summary>
/// Reads the very bytes a redaction returns, before they are returned. Each redacted page is
/// interpreted again as the redactor interprets it, and nothing may lie in an area; its text is extracted again as
/// text search sees it, and no character may lie in an area; every marked text is searched for again on every page,
/// and in what annotations, form fields, bookmarks and document information the file still has.
/// </summary>
internal static class RedactionCheck
{
    public static void Verify(byte[] pdf, IReadOnlyList<RedactionArea>[] areas, IReadOnlyList<PdfBox>[] canvasAreas, IReadOnlyList<string> texts, TextMatcher matcher)
    {
        PdfReader reader;
        try { reader = PdfReader.Open(pdf); }
        catch (Exception e) when (e is InvalidDataException or NotSupportedException) { throw Failed("the new file does not open", e); }
        if (reader.PageCount != areas.Length) throw Failed("the new file does not have the source's pages");

        for (int i = 0; i < areas.Length; i++)
        {
            if (areas[i].Count == 0) continue;
            ReaderPage page = reader.Pages[i];
            var context = new RedactionContext(reader, areas[i], null);
            var rewriter = new ContentRewriter(context, reader.Resolve(page.Resources) as PdfDict, Affine.Identity);
            try { rewriter.Run(Content(reader, context, page)); }
            catch (RedactionCheckException e) { throw Failed($"on page {i + 1}, {e.Message}", e); }

            foreach (PdfTextRun run in reader.ExtractTextRuns(i))
                for (int k = 0; k < run.Text.Length; k++)
                {
                    if (char.IsWhiteSpace(run.Text[k])) continue; // a gap the extractor fills with a space
                    Pt[] corners = [.. run.CornersOf(k).Select(c => new Pt(c.X, c.Y))];
                    foreach (PdfBox area in canvasAreas[i])
                        if (Geom.Overlaps(corners, new Rect(area.X, area.Y, area.Right, area.Bottom))) throw Failed($"on page {i + 1}, text extraction still finds '{run.Text[k]}' in a redacted area");
                }
        }

        foreach (string text in texts)
            if (reader.SearchText(text, PdfRedactor.Search).Count > 0) throw Failed($"a marked text is still found on a page");

        if (!matcher.Any) return;
        for (int i = 0; i < reader.PageCount; i++)
            if (MarkedContentTexts.InPage(reader, reader.Pages[i], matcher)) throw Failed($"on page {i + 1}, the properties of marked content still hold a marked text");
        var left = new AnnotationFilter(reader, [.. areas.Select(_ => (IReadOnlyList<RedactionArea>)[])], matcher, keepAttachments: true);
        left.Decide();
        if (left.AnnotationsWithText + left.FieldsWithText > 0) throw Failed("an annotation or form field still holds a marked text");
        foreach (PdfAnnotationInfo annotation in Enumerable.Range(0, reader.PageCount).SelectMany(reader.GetAnnotations))
            foreach (string? t in new[] { annotation.Contents, annotation.Author, annotation.Subject, annotation.Uri })
                if (t is not null && matcher.Holds(t)) throw Failed("an annotation still holds a marked text");
        foreach (PdfFormField field in reader.GetFormFields())
            if (matcher.Holds(field.Name) || field.Value is { } v && matcher.Holds(v)) throw Failed("a form field still holds a marked text");
        foreach (PdfBookmarkInfo b in Flatten(reader.GetBookmarks()))
            if (matcher.Holds(b.Title)) throw Failed("a bookmark still holds a marked text");
        if (reader.Structure is { } tags && tags.Tops.Any(e => TagHolds(reader, e, matcher))) throw Failed("the tags still hold a marked text");
        PdfInfo info = reader.Info;
        foreach (string? s in new[] { info.Title, info.Author, info.Subject, info.Keywords, info.Creator })
            if (s is not null && matcher.Holds(s)) throw Failed("the document information still holds a marked text");
    }

    /// <summary>True when an element, or one inside it, says a marked text in an entry of its own.</summary>
    private static bool TagHolds(PdfReader reader, SourceStructure.Element element, TextMatcher matcher)
    {
        bool Holds(PdfValue? value, int depth) => depth < 8 && reader.Resolve(value) switch
        {
            PdfString s => matcher.Holds(Internal.PdfSerializer.DecodeText(s.Bytes)),
            PdfArray a => a.Items.Any(i => Holds(i, depth + 1)),
            // The headers of a cell are ids, which a redaction numbers anew: they are no words of the file.
            PdfDict d => d.Entries.Any(e => e.Key != "Headers" && Holds(e.Value, depth + 1)),
            _ => false,
        };
        // Nor is the language: "en-US" holds no "US" that anyone wrote.
        return element.Dict.Entries.Any(e => e.Key is not ("P" or "K" or "Pg" or "ID" or "Ref" or "NS" or "Lang") && Holds(e.Value, 0))
            || element.Kids.Any(k => k.Element is { } child && TagHolds(reader, child, matcher));
    }

    private static IEnumerable<PdfBookmarkInfo> Flatten(IReadOnlyList<PdfBookmarkInfo> list) =>
        list.SelectMany(b => new[] { b }.Concat(Flatten(b.Children)));

    private static byte[] Content(PdfReader reader, RedactionContext context, ReaderPage page)
    {
        PdfValue? contents = reader.Resolve(page.Dict.Get("Contents"));
        IEnumerable<PdfValue> parts = contents is PdfArray a ? a.Items : contents is null ? [] : [contents];
        var all = new MemoryStream();
        foreach (PdfValue part in parts)
        {
            if (reader.Resolve(part) is not PdfStream s) continue;
            all.Write(context.Decode(s, "A page's content"));
            all.WriteByte((byte)'\n');
        }
        return all.ToArray();
    }

    private static InvalidOperationException Failed(string why, Exception? inner = null) =>
        new($"The redaction could not be verified: {why}. No file is returned.", inner);
}
