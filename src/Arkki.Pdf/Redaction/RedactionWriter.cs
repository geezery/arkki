using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Arkki.Pdf.Internal;
using Arkki.Pdf.Merging;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Redaction;

/// <summary>
/// Writes the redacted file from scratch: a new catalog, the pages with what is allowed to come along, and only the
/// objects they reference, so earlier revisions and unreferenced objects never reach it. The document-level items
/// that could repeat removed words are left out unless the plan keeps them.
/// </summary>
internal sealed class RedactionWriter(PdfReader reader, PdfRedactionPlan plan, IReadOnlyList<RedactionArea>[] areas, TextMatcher texts)
{
    // Page entries that come along. Everything else (page metadata, piece info, thumbnails, actions,
    // beads, transitions) is left out: a page carries nothing it does not need to show itself.
    // (The structure parents are written anew.)
    private static readonly string[] PageKeys = ["BleedBox", "TrimBox", "ArtBox", "UserUnit", "Group", "Tabs"];

    public List<string> Removed { get; } = [];
    public int AnnotationsWithText { get; private set; }
    public int FieldsWithText { get; private set; }

    public byte[] Write()
    {
        using var ms = new MemoryStream();
        // A file whose objects were packed stays packed: without that its tags alone would make it half as large again.
        var writer = new PdfWriter(ms) { Compression = CompressionLevel.Optimal, PackObjects = reader.PacksObjects };
        var importer = new PageImporter(writer, CompressionLevel.Optimal);
        var output = new RedactionOutput(writer, importer, reader, new CopyFilter(reader, plan, areas, texts));

        var filter = new AnnotationFilter(reader, areas, texts, plan.KeepAttachments);
        filter.Decide();
        AnnotationsWithText = filter.AnnotationsWithText;
        FieldsWithText = filter.FieldsWithText;
        PdfValue? acroForm = AcroForm(filter, importer);
        // Every annotation that goes becomes null before anything is copied: a field that stays still lists the
        // widgets of other pages, and a popup its parent.
        for (int i = 0; i < reader.PageCount; i++)
        {
            if (reader.Resolve(reader.Pages[i].Dict.Get("Annots")) is not PdfArray annots) continue;
            foreach (PdfValue item in annots.Items.Take(ReaderLimits.AnnotationsPerPage))
            {
                if (item is not PdfRef r) continue;
                PdfDict? d = null;
                try { d = reader.Resolve(item) as PdfDict; }
                catch (InvalidDataException e) when (!ReaderLimit.IsLimit(e)) { }
                if (d is null || filter.Dropped.Contains(d)) importer.Overrides[(reader, r.Number)] = PdfNull.Instance;
            }
        }

        int treeId = writer.Reserve();
        var pageIds = new int[reader.PageCount];
        for (int i = 0; i < pageIds.Length; i++)
        {
            pageIds[i] = writer.Reserve();
            importer.RegisterPage(reader, reader.Pages[i], pageIds[i]);
        }
        StructureWriter? tags = null;
        if (reader.Structure is { } structure)
        {
            output.Tags = new RedactedTags(reader, importer, texts);
            var names = new StructureNames();
            tags = new StructureWriter(writer, pageIds, structure.Marks, null, names) { Copy = new StructureCopy(writer, importer, names, output.Tags) };
            for (int i = 0; i < pageIds.Length; i++) tags.Copy.AddPage(reader, i, i, tags.NextKey);
        }
        for (int i = 0; i < pageIds.Length; i++) WritePage(output, filter, i, pageIds[i], treeId);
        writer.WriteObject(treeId, Encoding.ASCII.GetBytes($"<< /Type /Pages /Kids [{string.Join(" ", pageIds.Select(id => $"{id} 0 R"))}] /Count {pageIds.Length} >>"));

        int rootId = writer.Reserve();
        writer.WriteObject(rootId, Encoding.Latin1.GetBytes(Catalog(output, treeId, pageIds, acroForm, filter, tags?.Write(reader.Language) ?? 0)), pack: false);
        int infoId = writer.Reserve();
        writer.WriteObject(infoId, Encoding.Latin1.GetBytes(Info(output)));
        // The file's identifier is made of what is left, so the same redaction writes the same bytes. Made of the source,
        // it would let someone who can guess the removed words try each guess against it.
        writer.Finish(rootId, infoId, SHA256.HashData(ms.GetBuffer().AsSpan(0, (int)ms.Length)).AsSpan(0, 16));
        return ms.ToArray();
    }

    private void WritePage(RedactionOutput output, AnnotationFilter filter, int index, int id, int treeId)
    {
        ReaderPage page = reader.Pages[index];
        var entries = new List<KeyValuePair<string, PdfValue>>
        {
            new("Type", new PdfName("Page")),
            new("Parent", new PdfOutputRef(treeId)),
        };
        if ((page.MediaBox ?? page.CropBox) is { } media) entries.Add(new("MediaBox", media));
        if (page.CropBox is { } crop) entries.Add(new("CropBox", crop));
        if (page.Rotate is { } rotate) entries.Add(new("Rotate", rotate));
        foreach (string key in PageKeys) if (page.Dict.Get(key) is { } v) entries.Add(new(key, v));

        if (reader.Structure is not null) entries.Add(new("StructParents", new PdfNumber(index.ToString(System.Globalization.CultureInfo.InvariantCulture))));

        // A page without an area is rewritten too when its content has a marked text in properties of marked content.
        if (areas[index].Count > 0 || texts.Any && MarkedContentTexts.InPage(reader, page, texts))
        {
            var context = new RedactionContext(reader, areas[index], output) { PageIndex = index, Texts = texts };
            var rewriter = new ContentRewriter(context, reader.Resolve(page.Resources) as PdfDict, Affine.Identity);
            rewriter.Run(PageContent(context, page));
            byte[] body = rewriter.ToArray();
            var all = new MemoryStream();
            all.Write("q\n"u8);
            all.Write(body);
            // What the page saved and never restored is restored before the boxes, so its matrix cannot move them.
            for (int i = 0; i <= rewriter.OpenStates; i++) all.Write("Q\n"u8);
            string boxes = Boxes(areas[index]);
            if (boxes.Length > 0) all.Write(Encoding.ASCII.GetBytes(reader.Structure is null ? boxes : "/Artifact BMC\n" + boxes + "EMC\n"));
            output.Tags?.Rewritten(index, rewriter.Sequences);
            entries.Add(new("Resources", rewriter.Resources.Build(output.Filter.Names)));
            entries.Add(new("Contents", new PdfOutputRef(output.WriteStream(new PdfDict([]), all.ToArray(), "FlateDecode"))));
        }
        else
        {
            entries.Add(new("Resources", output.Filter.PageResources(page)));
            if (page.Dict.Get("Contents") is { } contents) entries.Add(new("Contents", contents));
        }

        var kept = new List<PdfValue>();
        if (reader.Resolve(page.Dict.Get("Annots")) is PdfArray annots)
        {
            int n = 0;
            foreach (PdfValue item in annots.Items)
            {
                if (++n > ReaderLimits.AnnotationsPerPage) break;
                PdfDict? d = null;
                try { d = reader.Resolve(item) as PdfDict; }
                catch (InvalidDataException e) when (!ReaderLimit.IsLimit(e)) { }
                if (d is null || filter.Dropped.Contains(d))
                {
                    if (item is PdfRef r) output.Importer.Overrides[(reader, r.Number)] = PdfNull.Instance;
                    continue;
                }
                kept.Add(item);
            }
        }
        if (kept.Count > 0) entries.Add(new("Annots", new PdfArray(kept)));
        output.Writer.WriteObject(id, Encoding.Latin1.GetBytes(output.Map(new PdfDict(entries))));
    }

    /// <summary>The page's content streams as one, each ended by a line break so a token never runs into the next stream.</summary>
    private byte[] PageContent(RedactionContext context, ReaderPage page)
    {
        PdfValue? contents = reader.Resolve(page.Dict.Get("Contents"));
        IEnumerable<PdfValue> parts = contents is PdfArray a ? a.Items : contents is null ? [] : [contents];
        var all = new MemoryStream();
        foreach (PdfValue part in parts)
        {
            if (reader.Resolve(part) is not PdfStream s)
            {
                if (reader.Resolve(part) is null or PdfNull) continue;
                throw new InvalidDataException("A page's content is not a stream.");
            }
            all.Write(context.Decode(s, "A page's content"));
            all.WriteByte((byte)'\n');
        }
        return all.ToArray();
    }

    private static string Boxes(IReadOnlyList<RedactionArea> pageAreas)
    {
        var b = new StringBuilder("q\n");
        foreach (RedactionArea a in pageAreas)
        {
            Rect r = a.Rect;
            b.Append($"{Geom.Format(a.Color.R)} {Geom.Format(a.Color.G)} {Geom.Format(a.Color.B)} rg ");
            b.Append($"{Geom.Format(r.X0)} {Geom.Format(r.Y0)} {Geom.Format(r.X1 - r.X0)} {Geom.Format(r.Y1 - r.Y0)} re f\n");
        }
        return b.Append("Q\n").ToString();
    }

    /// <summary>
    /// The form without the fields that go: their numbers become null in the copy, and the lists of fields and kids
    /// that named them are written without them. An XFA form goes whole, since it keeps a second copy of every value.
    /// </summary>
    private PdfValue? AcroForm(AnnotationFilter filter, PageImporter importer)
    {
        PdfDict? form = reader.AcroForm;
        if (form is null) return null;
        if (filter.HadSignatures) Removed.Add("Signatures");
        if (form.Get("XFA") is not (null or PdfNull)) Removed.Add("XFA form");
        var seen = new HashSet<PdfDict>(ReferenceEqualityComparer.Instance);
        PdfArray? Filtered(PdfValue? list, int depth)
        {
            if (reader.Resolve(list) is not PdfArray items || depth > 32) return null;
            var keep = new List<PdfValue>();
            foreach (PdfValue item in items.Items)
            {
                if (reader.Resolve(item) is not PdfDict d) continue;
                bool dropped = filter.DroppedFields.Contains(d) || filter.Dropped.Contains(d);
                if (dropped)
                {
                    if (item is PdfRef r) importer.Overrides[(reader, r.Number)] = PdfNull.Instance;
                    continue;
                }
                if (item is PdfRef kidRef && seen.Add(d) && d.Get("Kids") is { } kids && Filtered(kids, depth + 1) is { } kept)
                    importer.Overrides[(reader, kidRef.Number)] = new PdfDict([.. d.Entries.Where(e => e.Key != "Kids"), new("Kids", kept)]);
                keep.Add(item);
            }
            return new PdfArray(keep);
        }
        PdfArray fields = Filtered(form.Get("Fields"), 0) ?? new PdfArray([]);
        if (fields.Items.Count == 0) return null;
        // Of the form's own resources fields need the fonts to type in; the rest may be shared with a redacted page.
        var resources = new PdfDict([.. ((reader.Resolve(form.Get("DR")) as PdfDict)?.Entries ?? []).Where(e => e.Key is "Font" or "Encoding")]);
        return new PdfDict([.. form.Entries.Where(e => e.Key is not ("Fields" or "XFA" or "SigFlags" or "DR")), new("DR", resources), new("Fields", fields)]);
    }

    private string Catalog(RedactionOutput output, int treeId, int[] pageIds, PdfValue? acroForm, AnnotationFilter filter, int structureId)
    {
        PdfDict catalog = reader.Catalog ?? new PdfDict([]);
        var entries = new List<KeyValuePair<string, PdfValue>> { new("Type", new PdfName("Catalog")), new("Pages", new PdfOutputRef(treeId)) };
        // Settings that change how the pages show come along; hidden layers must stay hidden.
        foreach (string key in new[] { "Lang", "ViewerPreferences", "PageLayout", "OCProperties" })
            if (catalog.Get(key) is { } v) entries.Add(new(key, v));
        if (acroForm is not null) entries.Add(new("AcroForm", acroForm));
        if (structureId > 0)
        {
            entries.Add(new("MarkInfo", new PdfDict([new("Marked", reader.Structure!.IsMarked ? PdfBool.True : PdfBool.False)])));
            entries.Add(new("StructTreeRoot", new PdfOutputRef(structureId)));
        }

        PdfDict? names = reader.Resolve(catalog.Get("Names")) as PdfDict;
        if (catalog.Get("Metadata") is not null) Removed.Add("XMP metadata");
        if (structureId == 0 && catalog.Get("StructTreeRoot") is not null) Removed.Add("Structure tree");
        if (catalog.Get("OpenAction") is not null || catalog.Get("AA") is not null || names?.Get("JavaScript") is not null) Removed.Add("Document actions");
        if (catalog.Get("PageLabels") is not null) Removed.Add("Page labels");
        if (catalog.Get("Dests") is not null || names?.Get("Dests") is not null) Removed.Add("Named destinations");
        if (catalog.Get("Perms") is not null || catalog.Get("DSS") is not null)
            if (!Removed.Contains("Signatures")) Removed.Add("Signatures");

        bool hasOutline = catalog.Get("Outlines") is not null;
        if (hasOutline && plan.KeepBookmarks)
        {
            if (new OutlineCopy(reader, output, texts).Write(pageIds) is { } outlines) entries.Add(new("Outlines", new PdfOutputRef(outlines)));
        }
        else if (hasOutline) Removed.Add("Bookmarks");

        bool hasFiles = names?.Get("EmbeddedFiles") is not null || catalog.Get("AF") is not null || filter.HadAttachments;
        if (hasFiles && plan.KeepAttachments)
        {
            if (names?.Get("EmbeddedFiles") is { } files) entries.Add(new("Names", new PdfDict([new("EmbeddedFiles", files)])));
            if (catalog.Get("AF") is { } af) entries.Add(new("AF", af));
        }
        else if (hasFiles) Removed.Add("Attachments");
        if (catalog.Get("PageMode") is PdfName mode && (mode.Encoded is not ("UseOutlines" or "UseAttachments")
            || mode.Encoded == "UseOutlines" && entries.Any(e => e.Key == "Outlines") || mode.Encoded == "UseAttachments" && entries.Any(e => e.Key == "Names")))
            entries.Add(new("PageMode", mode));
        return output.Map(new PdfDict(entries));
    }

    private string Info(RedactionOutput output)
    {
        if (reader.Resolve(reader.Trailer.Get("Info")) is not PdfDict info || info.Entries.Count == 0) return "<< >>";
        if (!plan.KeepDocumentInfo)
        {
            Removed.Add("Document information");
            return "<< >>";
        }
        var kept = info.Entries.Where(e => reader.Resolve(e.Value) is not PdfString s || !texts.Holds(PdfSerializer.DecodeText(s.Bytes)))
            .Select(e => new KeyValuePair<string, PdfValue>(e.Key, reader.Resolve(e.Value) is PdfString or PdfName or PdfNumber or PdfBool ? reader.Resolve(e.Value)! : PdfNull.Instance))
            .Where(e => e.Value is not PdfNull);
        return output.Map(new PdfDict([.. kept]));
    }
}
