using Arkki.Pdf.Internal;
using Arkki.Pdf.Merging;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf;

// Writing the outline: bookmarks made here, and bookmarks an opened file brought along.
public sealed partial class PdfDocument
{
    internal int WriteOutline(PdfWriter w, SaveContext ctx, Func<PageImporter> importer)
    {
        var items = Outline.Items.Where(i => i.Page is null || ctx.PageId(i.Page) is not null).ToList();
        if (items.Count == 0) return 0;
        int rootId = w.Reserve();
        var (first, last, count) = WriteBookmarks(w, ctx, importer, items, rootId);
        var b = new ByteBuf(64);
        b.Ascii("<< /Type /Outlines /First ").Int(first).Ascii(" 0 R /Last ").Int(last).Ascii(" 0 R /Count ").Int(count).Ascii(" >>");
        w.WriteObject(rootId, b);
        return rootId;
    }

    /// <summary>Writes sibling bookmarks and returns the first and last numbers and how many show when open.</summary>
    private static (int First, int Last, int Visible) WriteBookmarks(PdfWriter w, SaveContext ctx, Func<PageImporter> importer, List<PdfBookmark> items, int parentId)
    {
        var ids = items.Select(_ => w.Reserve()).ToArray();
        int visible = items.Count;
        for (int i = 0; i < items.Count; i++)
        {
            PdfBookmark item = items[i];
            var kids = item.Children.Where(k => k.Page is null || ctx.PageId(k.Page) is not null).ToList();
            var b = new ByteBuf(128);
            b.Ascii("<< /Title ");
            PdfSerializer.WriteString(b, PdfSerializer.TextBytes(item.Title), hex: true);
            b.Ascii(" /Parent ").Int(parentId).Ascii(" 0 R");
            if (i > 0) b.Ascii(" /Prev ").Int(ids[i - 1]).Ascii(" 0 R");
            if (i + 1 < items.Count) b.Ascii(" /Next ").Int(ids[i + 1]).Ascii(" 0 R");
            if (item.Source is not null)
                WriteCopiedTarget(b, ctx, importer(), item);
            else if (item.Page is not null && ctx.PageId(item.Page) is int pid)
                b.Ascii(" /Dest [").Int(pid).Ascii(" 0 R /XYZ null ").Num(item.Page.OriginY + item.Page.Height - item.Top).Ascii(" null]");
            if (kids.Count > 0)
            {
                var (f, l, c) = WriteBookmarks(w, ctx, importer, kids, ids[i]);
                b.Ascii(" /First ").Int(f).Ascii(" 0 R /Last ").Int(l).Ascii(" 0 R /Count ").Int(item.Open ? c : -c);
                if (item.Open) visible += c;
            }
            b.Ascii(" >>");
            w.WriteObject(ids[i], b);
        }
        return (ids[0], ids[^1], visible);
    }

    /// <summary>
    /// What a bookmark of an opened file does, as the file has it: its destination with the way it fits the page
    /// (pointing at the page's copy), or its action when it opens something else, and its colour and style.
    /// </summary>
    private static void WriteCopiedTarget(ByteBuf b, SaveContext ctx, PageImporter importer, PdfBookmark item)
    {
        PdfBookmarkInfo source = item.Source!;
        PdfReader reader = item.SourceReader!;
        if (item.Page is not null && ctx.PageId(item.Page) is int pid && source.Destination is { } destination)
        {
            b.Ascii(" /Dest [").Int(pid).Ascii(" 0 R");
            foreach (PdfValue part in destination.Items.Skip(1)) b.Sp().Ascii(importer.MapValue(reader, part));
            b.Ascii("]");
        }
        else if (source.Item?.Get("A") is { } action && reader.Resolve(action) is PdfDict a && reader.Resolve(a.Get("S")) is not PdfName { Encoded: "GoTo" })
        {
            b.Ascii(" /A ").Ascii(importer.MapValue(reader, action));
        }
        foreach (string key in (string[])["C", "F"])
            if (source.Item?.Get(key) is { } value) b.Ascii(" /").Ascii(key).Sp().Ascii(importer.MapValue(reader, value));
    }
}
