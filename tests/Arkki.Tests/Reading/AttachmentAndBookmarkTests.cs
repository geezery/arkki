using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;
using static Arkki.Tests.HandMadePdf;

namespace Arkki.Tests;

/// <summary>Attachments and bookmarks read back from a file, and carried through open and save.</summary>
internal static class AttachmentAndBookmarkTests
{
    private static readonly byte[] Xml = Encoding.UTF8.GetBytes("<Finvoice><Total>42,00</Total></Finvoice>");

    public static void Run()
    {
        ReadsWhatArkkiWrites();
        OpenKeepsThem();
        AnotherProducersFile();
        Encrypted();
        DamagedLists();
    }

    internal static PdfDocument Manual()
    {
        var doc = new PdfDocument { Info = { CreationDate = new DateTimeOffset(2026, 12, 20, 9, 0, 0, TimeSpan.Zero) } };
        PdfFont font = doc.AddFont(TestData.Regular);
        foreach (string t in (string[])["Contents", "Chapter one", "Chapter two"]) doc.AddPage().Canvas.Text(font, 12, 72, 72, t);
        PdfBookmark one = doc.Outline.Add("Luku 1 äö", doc.Pages[1]);
        one.Add("1.1 Alku", doc.Pages[1], 200);
        one.Open = true;
        doc.Outline.Add("Luku 2", doc.Pages[2], 36);
        doc.Attach("lasku.xml", Xml, "application/xml", "Verkkolasku").Relationship = PdfAttachmentRelationship.Alternative;
        doc.Attach("liite ä.txt", "hei"u8.ToArray());
        return doc;
    }

    private static void ReadsWhatArkkiWrites()
    {
        byte[] pdf = Manual().ToArray();
        PdfReader reader = PdfReader.Open(pdf);

        IReadOnlyList<PdfAttachment> files = reader.GetAttachments();
        Equal("attachments: both are listed", "lasku.xml|liite ä.txt", string.Join("|", files.Select(f => f.Name)));
        Equal("attachments: MIME type", "application/xml", files[0].MimeType);
        Equal("attachments: description", "Verkkolasku", files[0].Description);
        Equal("attachments: the relationship that was set", PdfAttachmentRelationship.Alternative, files[0].Relationship);
        Equal("attachments: unset relationship is written as unspecified", PdfAttachmentRelationship.Unspecified, files[1].Relationship);
        Equal("attachments: no MIME type, no description", (null, null), (files[1].MimeType, files[1].Description));
        Check("attachments: bytes come back", files[0].Data.AsSpan().SequenceEqual(Xml) && files[1].Data.AsSpan().SequenceEqual("hei"u8));
        Check("attachments: bytes are read once", ReferenceEquals(files[0].Data, files[0].Data));
        string raw = Encoding.Latin1.GetString(pdf);
        Check("attachments: a set relationship associates the file with the document", raw.Contains("/AFRelationship /Alternative") && raw.Contains("/AF ["));
        Check("attachments: without one the catalog lists no associated files",
            !Encoding.Latin1.GetString(PdfDocument.Merge([TestData.Pdf("arkki-2pages")]).ToArray()).Contains("/AF ["));
        Equal("attachments: a file without any", 0, PdfReader.Open(TestData.Pdf("arkki-2pages")).GetAttachments().Count);
        Throws<ArgumentOutOfRangeException>("attachments: an unknown relationship is refused when saving", () =>
        {
            PdfDocument bad = Manual();
            bad.Attachments[0].Relationship = (PdfAttachmentRelationship)99;
            bad.ToArray();
        });

        IReadOnlyList<PdfBookmarkInfo> marks = reader.GetBookmarks();
        Equal("bookmarks: top level", "Luku 1 äö|Luku 2", string.Join("|", marks.Select(m => m.Title)));
        Equal("bookmarks: pages", (1, 2), (marks[0].PageIndex, marks[1].PageIndex));
        Equal("bookmarks: nested", ("1.1 Alku", 1, 200.0), (marks[0].Children[0].Title, marks[0].Children[0].PageIndex, marks[0].Children[0].Top));
        Equal("bookmarks: open and closed", (true, false), (marks[0].IsOpen, marks[1].IsOpen));
        Equal("bookmarks: position from the top", 36.0, marks[1].Top);
        Equal("bookmarks: a file without any", 0, PdfReader.Open(TestData.Pdf("arkki-2pages")).GetBookmarks().Count);
    }

    private static void OpenKeepsThem()
    {
        byte[] original = Manual().ToArray();
        PdfDocument doc = PdfDocument.Open(original);
        Equal("open: attachments are listed on the document", 2, doc.Attachments.Count);
        Equal("open: bookmarks are listed on the document", ("Luku 1 äö", 1), (doc.Outline.Items[0].Title, doc.Outline.Items[0].Children.Count));
        Check("open: bookmarks point at the opened pages", doc.Outline.Items[1].Page == doc.Pages[2]);

        byte[] saved = doc.ToArray();
        PdfReader back = PdfReader.Open(saved);
        IReadOnlyList<PdfAttachment> files = back.GetAttachments();
        Equal("open and save: attachments survive", "lasku.xml|liite ä.txt", string.Join("|", files.Select(f => f.Name)));
        Check("open and save: attachment bytes survive", files[0].Data.AsSpan().SequenceEqual(Xml));
        Equal("open and save: description, type and relationship survive",
            ("Verkkolasku", "application/xml", PdfAttachmentRelationship.Alternative), (files[0].Description, files[0].MimeType, files[0].Relationship));
        Check("open and save: the association survives", Encoding.Latin1.GetString(saved).Contains("/AF ["));
        IReadOnlyList<PdfBookmarkInfo> marks = back.GetBookmarks();
        Equal("open and save: bookmarks survive", "Luku 1 äö>1.1 Alku@1+200|Luku 2@2+36",
            $"{marks[0].Title}>{marks[0].Children[0].Title}@{marks[0].Children[0].PageIndex}+{marks[0].Children[0].Top}|{marks[1].Title}@{marks[1].PageIndex}+{marks[1].Top}");
        Check("open and save: an open bookmark stays open", marks[0].IsOpen && !marks[1].IsOpen);
        External.QpdfClean("opened and saved with attachments and bookmarks", saved);
        var list = External.Run("qpdf", saved, "--list-attachments", "{file}");
        if (list is not null) Check("qpdf lists the carried attachments", list.Value.Output.Contains("lasku.xml") && list.Value.Output.Contains("liite"), list.Value.Output);
        var shown = External.Run("qpdf", saved, "--show-attachment=lasku.xml", "{file}");
        if (shown is not null) Check("qpdf reads a carried attachment", shown.Value.Output.Contains("<Total>42,00</Total>"), shown.Value.Output);
        string? py = External.PyPdf(saved, "r = pypdf.PdfReader(sys.argv[1])\n" +
            "print([o.title if not isinstance(o, list) else [x.title for x in o] for o in r.outline])\n" +
            "print([r.get_destination_page_number(o) for o in r.outline if not isinstance(o, list)])");
        if (py is not null)
        {
            Check("pypdf reads the carried bookmarks", py.Contains("['Luku 1 äö', ['1.1 Alku'], 'Luku 2']"), py);
            Check("carried bookmarks open their pages", py.Contains("[1, 2]"), py);
        }

        // An edit: a page goes, a page moves, and new things are added next to the old ones.
        PdfDocument edit = PdfDocument.Open(original);
        edit.RemovePageAt(1);
        edit.MovePage(1, 0);
        edit.Outline.Add("Uusi", edit.Pages[1]);
        edit.Attach("uusi.txt", "x"u8.ToArray());
        edit.Attachments[0].Relationship = PdfAttachmentRelationship.Source;
        byte[] edited = edit.ToArray();
        PdfReader after = PdfReader.Open(edited);
        Equal("edit: a bookmark to a removed page is dropped, the others follow their pages", "Luku 2@0|Uusi@1",
            string.Join("|", after.GetBookmarks().Select(m => $"{m.Title}@{m.PageIndex}")));
        // A name with a letter outside ASCII is written as UTF-16, and then so are the other keys of the name tree:
        // sorted by their bytes they are also in the order of their text, which is how qpdf checks them.
        Equal("edit: old and new attachments", "lasku.xml|liite ä.txt|uusi.txt", string.Join("|", after.GetAttachments().Select(f => f.Name)));
        var tree = after.Resolve((after.Resolve(after.Catalog!.Get("Names")) as PdfDict)?.Get("EmbeddedFiles")) as PdfDict;
        var treeKeys = (after.Resolve(tree?.Get("Names")) as PdfArray)?.Items.Where((_, i) => i % 2 == 0).ToList() ?? [];
        Check("edit: every key of the name tree is UTF-16 when one must be",
            treeKeys.Count == 3 && treeKeys.All(k => k is PdfString { Bytes: [0xFE, 0xFF, ..] }), treeKeys.Count.ToString());
        Equal("edit: a carried attachment's relationship can be changed", PdfAttachmentRelationship.Source, after.GetAttachments()[0].Relationship);
        External.QpdfClean("edited with attachments and bookmarks", edited);

        // Opened twice over: nothing is doubled or lost on the second round.
        PdfReader twice = PdfReader.Open(PdfDocument.Open(saved).ToArray());
        Equal("open and save twice", (2, 2, 1), (twice.GetAttachments().Count, twice.GetBookmarks().Count, twice.GetBookmarks()[0].Children.Count));

        var archive = PdfDocument.Open(original);
        archive.PdfA3b = true;
        Throws<InvalidOperationException>("PDF/A refuses an opened file's attachments", () => archive.ToArray());
    }

    /// <summary>What other programs write: name trees with kids, named destinations, actions, colours.</summary>
    internal static byte[] Foreign() => Build(
        "<< /Type /Catalog /Pages 2 0 R /Outlines 5 0 R /Names << /EmbeddedFiles 12 0 R /Dests 16 0 R >> /Dests << /second [4 0 R /Fit] >> >>",
        Pages(3, 4),
        "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] >>",
        "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] >>",
        "<< /Type /Outlines /First 6 0 R /Last 11 0 R /Count 5 >>",
        "<< /Title (Fit) /Parent 5 0 R /Next 7 0 R /Dest [4 0 R /FitH 700] /C [1 0 0] /F 2 >>",
        "<< /Title (Named string) /Parent 5 0 R /Prev 6 0 R /Next 8 0 R /Dest (chapter.2) >>",
        "<< /Title (Named name) /Parent 5 0 R /Prev 7 0 R /Next 9 0 R /Dest /second >>",
        "<< /Title (Action) /Parent 5 0 R /Prev 8 0 R /Next 10 0 R /A << /S /GoTo /D [3 0 R /XYZ 0 500 0] >> >>",
        "<< /Title (Web) /Parent 5 0 R /Prev 9 0 R /Next 11 0 R /A << /S /URI /URI (https://example.com/) >> >>",
        "<< /Title <FEFF00C400E4006E00690074> /Parent 5 0 R /Prev 10 0 R >>",
        "<< /Kids [13 0 R] >>",
        "<< /Limits [(a.txt) (b.txt)] /Names [(a.txt) 14 0 R (b.txt) << /Type /Filespec /F (b.txt) /EF << /F 15 0 R >> >> (c.txt) << /Type /Filespec /F (http://example.com/c.txt) >>] >>",
        "<< /Type /Filespec /F (a.txt) /UF <FEFF00E4002E007400780074> /Desc (First) /EF << /F 15 0 R >> /AFRelationship /Supplement >>",
        Stream("/Type /EmbeddedFile /Subtype /text#2Fplain", "plain bytes"),
        "<< /Names [(chapter.2) << /D [4 0 R /XYZ 10 650 null] >>] >>");

    private static void AnotherProducersFile()
    {
        PdfReader reader = PdfReader.Open(Foreign());
        IReadOnlyList<PdfAttachment> files = reader.GetAttachments();
        Equal("name tree with kids: embedded files only", "ä.txt|b.txt", string.Join("|", files.Select(f => f.Name)));
        Equal("name tree: escaped MIME type", "text/plain", files[0].MimeType);
        Equal("name tree: relationship and description", (PdfAttachmentRelationship.Supplement, "First"), (files[0].Relationship, files[0].Description));
        Equal("name tree: a file that states no relationship", null, files[1].Relationship);
        Equal("name tree: unfiltered bytes", "plain bytes", Encoding.Latin1.GetString(files[1].Data));

        IReadOnlyList<PdfBookmarkInfo> marks = reader.GetBookmarks();
        Equal("outline: titles", "Fit|Named string|Named name|Action|Web|Äänit", string.Join("|", marks.Select(m => m.Title)));
        Equal("outline: pages", "1|1|1|0||", string.Join("|", marks.Select(m => m.PageIndex)));
        Equal("outline: tops", "100|150|0|300|0|0", string.Join("|", marks.Select(m => m.Top)));

        PdfDocument doc = PdfDocument.Open(Foreign());
        byte[] saved = doc.ToArray();
        string raw = Encoding.Latin1.GetString(saved);
        Check("carried outline keeps how a destination fits the page", raw.Contains("/FitH 700]") && raw.Contains("/Fit]"), raw);
        Check("carried outline keeps colour and style", raw.Contains("/C [1 0 0] /F 2"));
        Check("carried outline keeps an action that is not a destination", raw.Contains("/URI (https://example.com/)"));
        Check("an outline that did not open with the file does not start to", !raw.Contains("/PageMode"));
        PdfReader back = PdfReader.Open(saved);
        Equal("carried outline reads the same", "1|1|1|0||", string.Join("|", back.GetBookmarks().Select(m => m.PageIndex)));
        Equal("carried attachments read the same", "b.txt|ä.txt", string.Join("|", back.GetAttachments().Select(f => f.Name)));
        Equal("carried attachment keeps its relationship", PdfAttachmentRelationship.Supplement, back.GetAttachments()[1].Relationship);
        External.QpdfClean("another producer's outline and attachments, opened and saved", saved);

        // Other ways to combine files stay as they were: pages only.
        PdfReader merged = PdfReader.Open(PdfDocument.Merge([Foreign()]).ToArray());
        Equal("merge carries pages only", (0, 0), (merged.GetAttachments().Count, merged.GetBookmarks().Count));
    }

    private static void Encrypted()
    {
        PdfDocument doc = Manual();
        doc.Encryption = new PdfEncryption("avain");
        byte[] locked = doc.ToArray();
        PdfReader reader = PdfReader.Open(locked, "avain");
        Check("encrypted: attachment decrypts", reader.GetAttachments()[0].Data.AsSpan().SequenceEqual(Xml));
        Equal("encrypted: bookmark titles decrypt", "Luku 1 äö", reader.GetBookmarks()[0].Title);
        PdfDocument reopened = PdfDocument.Open(locked, "avain");
        reopened.Encryption = new PdfEncryption("toinen");
        PdfReader again = PdfReader.Open(reopened.ToArray(), "toinen");
        Check("encrypted again: attachment survives", again.GetAttachments()[0].Data.AsSpan().SequenceEqual(Xml));
        Equal("encrypted again: bookmarks survive", "Luku 1 äö|Luku 2", string.Join("|", again.GetBookmarks().Select(m => m.Title)));
    }

    private static void DamagedLists()
    {
        // An attachment stored with a filter Arkki does not decode is listed, and says so when its bytes are asked for.
        byte[] unknown = Build("<< /Type /Catalog /Pages 2 0 R /Names << /EmbeddedFiles << /Names [(x) 4 0 R] >> >> >>", Pages(3),
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] >>", "<< /Type /Filespec /F (x) /EF << /F 5 0 R >> >>",
            Stream("/Filter /NoSuchDecode", "abc"));
        PdfAttachment unreadable = PdfReader.Open(unknown).GetAttachments().Single();
        Throws<NotSupportedException>("an attachment with an unsupported filter fails when read", () => _ = unreadable.Data);
        Equal("and is still carried through open and save, undecoded", 1, PdfReader.Open(PdfDocument.Open(unknown).ToArray()).GetAttachments().Count);

        // A file whose outline is one object pointing at itself still opens, and the loop ends.
        byte[] loop = Build("<< /Type /Catalog /Pages 2 0 R /Outlines 4 0 R >>", Pages(3), "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] >>",
            "<< /First 5 0 R >>", "<< /Title (A) /Next 6 0 R /First 5 0 R >>", "<< /Title (B) /Next 5 0 R >>");
        Equal("an outline that loops is read once round", "A|B", string.Join("|", PdfReader.Open(loop).GetBookmarks().Select(m => m.Title)));
        Equal("and opens for editing", 2, PdfDocument.Open(loop).Outline.Items.Count);
    }
}
