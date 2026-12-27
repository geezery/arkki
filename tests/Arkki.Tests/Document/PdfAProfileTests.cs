using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Fonts;
using Arkki.Pdf.Internal;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>The archival profiles besides PDF/A-3b, which <see cref="PdfA3bTests"/> tests: their metadata, their links and what each refuses.</summary>
internal static class PdfAProfileTests
{
    private static readonly PdfAProfile[] All = [PdfAProfile.A2b, PdfAProfile.A2u, PdfAProfile.A3b, PdfAProfile.A3u];

    public static void Run(bool validate = false)
    {
        foreach (PdfAProfile profile in All) Sample(profile, validate);
        Switches();
        Refusals();
    }

    private static PdfDocument Document(PdfAProfile profile) =>
        new() { PdfA = profile, Language = "en", Info = { Title = "Archived", CreationDate = TestData.Date } };

    /// <summary>A page with a TrueType font, both kinds of CFF font, and a web link, an e-mail link and a link to a page.</summary>
    private static void Sample(PdfAProfile profile, bool validate)
    {
        string name = PdfAWriter.Name(profile);
        PdfDocument doc = Document(profile);
        PdfFont sans = doc.AddFont(TestData.Regular), cff = doc.AddFont(TrueTypeFont.Load(CffSubsetTests.NameKeyedFile)), cid = doc.AddFont(TrueTypeFont.Load(CffSubsetTests.CidKeyedFile));
        PdfPage page = doc.AddPage(), next = doc.AddPage();
        page.Canvas.Text(sans, 12, 40, 60, "TrueType, www.example.com");
        page.Canvas.Text(cff, 12, 40, 80, "CFF Ääkköset, name@example.com");
        page.Canvas.Text(cid, 12, 40, 100, "CID 請求書 日本語");
        next.Canvas.Text(cff, 12, 40, 60, "The second page");
        page.AddLink(40, 50, 150, 14, new Uri("https://www.example.com/"));
        page.AddLink(40, 70, 150, 14, new Uri("mailto:name@example.com"));
        page.AddLink(40, 90, 150, 14, next);
        doc.Outline.Add("The second page", next);
        bool attaches = PdfAWriter.Part(profile) == 3;
        if (attaches) doc.Attach("data.xml", "<data/>"u8.ToArray(), "application/xml");
        byte[] pdf = doc.ToArray();

        string xmp = Encoding.UTF8.GetString(XmpTests.RawPacket(pdf));
        Check($"{name}: the metadata names the part and the level", xmp.Contains($"<pdfaid:part>{name[6]}</pdfaid:part>") && xmp.Contains($"<pdfaid:conformance>{char.ToUpperInvariant(name[7])}</pdfaid:conformance>"), xmp);
        PdfReader reader = PdfReader.Open(pdf);
        var annotations = (reader.Resolve(reader.Pages[0].Dict.Get("Annots")) as PdfArray)?.Items.Select(a => (PdfDict)reader.Resolve(a)!).ToList() ?? [];
        Check($"{name}: every link says that it prints", annotations.Count == 3 && annotations.All(a => reader.Resolve(a.Get("F")) is PdfNumber { Text: "4" }));
        Check($"{name}: the text is read back", reader.ExtractText(0).Contains("CFF Ääkköset, name@example.com") && reader.ExtractText(0).Contains("請求書 日本語"));
        Equal($"{name}: attachments", attaches ? 1 : 0, reader.GetAttachments().Count);
        Check($"{name}: the CFF fonts are subset", pdf.Length < 60_000, pdf.Length + " bytes");
        Check($"{name}: is deterministic", pdf.AsSpan().SequenceEqual(doc.ToArray()));
        External.QpdfClean($"{name} sample", pdf);
        if (validate) PdfA3bTests.Validate($"{name}: fonts, links and bookmarks", pdf, name[6..]);
    }

    private static void Switches()
    {
        var doc = new PdfDocument();
        Check("a document is no archival file by default", doc is { PdfA: PdfAProfile.None, PdfA3b: false, SubsetCffFonts: false });
        doc.PdfA3b = true;
        Equal("PdfA3b is the profile A3b", PdfAProfile.A3b, doc.PdfA);
        doc.PdfA3b = false;
        Equal("and ends it", PdfAProfile.None, doc.PdfA);
        doc.PdfA = PdfAProfile.A2u;
        Check("another profile is not A3b", !doc.PdfA3b);
        doc.PdfA3b = false;
        Equal("and is not ended by saying so", PdfAProfile.A2u, doc.PdfA);
        Throws<ArgumentOutOfRangeException>("an unknown profile is refused at once", () => doc.PdfA = (PdfAProfile)99);

        // A link in an ordinary document has the bytes it had.
        var plain = new PdfDocument { Info = { CreationDate = TestData.Date } };
        plain.AddPage().AddLink(1, 1, 10, 10, new Uri("https://example.com/"));
        Check("a link outside PDF/A has no flags", !Encoding.Latin1.GetString(plain.ToArray()).Contains("/F 4"));
    }

    private static void Refusals()
    {
        void Refuses(string what, string reason, PdfAProfile profile, Action<PdfDocument> make)
        {
            PdfDocument doc = Document(profile);
            make(doc);
            using var output = new MemoryStream();
            string message = "";
            try { doc.Save(output); }
            catch (InvalidOperationException e) { message = e.Message; }
            Check($"{PdfAWriter.Name(profile)} refuses {what}, before writing", message.StartsWith(PdfAWriter.Name(profile), StringComparison.Ordinal) && message.Contains(reason) && output.Length == 0, message);
        }

        foreach (PdfAProfile profile in All)
        {
            Refuses("a form field in Helvetica", "FieldFont", profile, d => d.AddPage().AddTextField("name", 10, 10, 100, 20));
            Refuses("encryption", "encryption", profile, d => { d.AddPage(); d.Encryption = new PdfEncryption("x"); });
            Refuses("a missing glyph", "every drawn glyph", profile, d => d.AddPage().Canvas.Text(d.AddFont(TestData.Regular), 12, 20, 30, "請"));
            Refuses("a CFF font that cannot be subset", "cannot be subset", profile, d => d.AddPage().Canvas.Text(d.AddFont(TrueTypeFont.Load(Unreadable())), 12, 20, 30, "A"));
        }
        foreach (PdfAProfile profile in (PdfAProfile[])[PdfAProfile.A2b, PdfAProfile.A2u])
            Refuses("every attachment", "part 3", profile, d => { d.AddPage(); d.Attach("a.xml", "<a/>"u8.ToArray(), "application/xml"); });
        foreach (PdfAProfile profile in (PdfAProfile[])[PdfAProfile.A3b, PdfAProfile.A3u])
            Refuses("an attachment that is not XML", "XML attachments", profile, d => { d.AddPage(); d.Attach("a.txt", [1], "text/plain"); });

        // Level U wants a character for every glyph. A font that has a glyph for U+FEFF draws it at level b only.
        TrueTypeFont face = TrueTypeFont.Load(WithGlyphFor0xFEFF());
        void Draw(PdfDocument d) => d.AddPage().Canvas.Text(d.AddFont(face), 12, 20, 30, "A\uFEFFB");
        Refuses("a glyph that stands for no character", "U+FEFF", PdfAProfile.A2u, Draw);
        Refuses("a glyph that stands for no character", "U+FEFF", PdfAProfile.A3u, Draw);
        PdfDocument b = Document(PdfAProfile.A2b);
        Draw(b);
        Check("level b does not ask for one", b.ToArray().Length > 0);
    }

    /// <summary>The name-keyed test font with a CFF table that is no CFF.</summary>
    private static byte[] Unreadable()
    {
        byte[] font = (byte[])CffSubsetTests.NameKeyedFile.Clone();
        font[font.AsSpan().IndexOf(TrueTypeFontTests.Table(font, "CFF ").AsSpan(0, 64))] = 9;
        return font;
    }

    /// <summary>Liberation Sans with its character map's last segment before the closing one moved to U+FEFF.</summary>
    private static byte[] WithGlyphFor0xFEFF()
    {
        byte[] font = File.ReadAllBytes(Path.Combine(TestData.Root, "samples", "fonts", "LiberationSans-Regular.ttf"));
        byte[] map = TrueTypeFontTests.Table(font, "cmap");
        int at = font.AsSpan().IndexOf(map);
        int Number(int i) => font[i] << 8 | font[i + 1];
        for (int i = 0; i < Number(at + 2); i++)
        {
            int sub = at + (Number(at + 8 + i * 8) << 16 | Number(at + 10 + i * 8));
            if (Number(sub) != 4) continue;
            int segments = Number(sub + 6) / 2, end = sub + 14 + (segments - 2) * 2, start = end + segments * 2 + 2;
            (font[end], font[end + 1], font[start], font[start + 1]) = (0xFE, 0xFF, 0xFE, 0xFF);
        }
        return font;
    }
}
