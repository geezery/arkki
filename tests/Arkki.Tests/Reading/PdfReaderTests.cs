using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>Reading files written by Arkki and by other producers, including damaged ones.</summary>
internal static class PdfReaderTests
{
    public static void Run()
    {
        foreach (string name in (string[])["arkki-2pages", "objstm", "uncompressed", "ghostscript", "incremental", "broken-xref", "broken-objstm", "link"])
        {
            PdfReader reader = PdfReader.Open(TestData.Pdf(name));
            Equal($"read {name}: page count", 2, reader.PageCount);
            var (w, h) = reader.GetPageSize(1);
            Check($"read {name}: A4 page size", Math.Abs(w - 595.28) < 0.1 && Math.Abs(h - 841.89) < 0.1, $"{w} x {h}");
        }

        PdfReader lo = PdfReader.Open(TestData.Pdf("libreoffice"));
        Equal("read libreoffice: page count", 1, lo.PageCount);

        Throws<PdfPasswordException>("encrypted file needs its password", () => PdfReader.Open(TestData.Pdf("encrypted")));
        Throws<InvalidDataException>("non-PDF data is rejected", () => PdfReader.Open("hello, world"u8.ToArray()));
        Throws<InvalidDataException>("truncated PDF without catalog is rejected", () => PdfReader.Open("%PDF-1.7\n1 0 obj\n<< >>\nendobj\n"u8.ToArray()));

        // A length far past the end of the file is a wrong length like any other.
        Equal("a stream that claims two gigabytes", "Hi", PdfReader.Open(HandMadePdf.Build(HandMadePdf.Catalog, HandMadePdf.Pages(3),
            "<< /Type /Page /Parent 2 0 R /Contents 4 0 R >>", "<< /Length 2147483647 >>\nstream\nBT (Hi) Tj ET\nendstream")).ExtractText(0));
        HybridFile();
        NewestVersionAfterRebuild();
        RebuiltEncryptedObjectStream();
    }

    /// <summary>
    /// A damaged encrypted file whose catalog and pages are in an object stream: the scan can read the stream only after
    /// it has set up decryption from the trailer.
    /// </summary>
    private static void RebuiltEncryptedObjectStream()
    {
        byte[] id = [.. Enumerable.Range(1, 16).Select(i => (byte)i)];
        var encryptor = new PdfEncryption("user", "owner").CreateEncryptor(id, 3);
        string[] inside = ["<< /Type /Catalog /Pages 5 0 R >>", "<< /Type /Pages /Kids [6 0 R] /Count 1 >>", "<< /Type /Page /Parent 5 0 R /MediaBox [0 0 200 100] >>"];
        var header = new StringBuilder();
        int offset = 0;
        for (int i = 0; i < inside.Length; i++) { header.Append($"{4 + i} {offset} "); offset += inside[i].Length + 1; }
        string plain = header + string.Join(" ", inside) + " ";
        byte[] data = encryptor.EncryptData(Encoding.Latin1.GetBytes(plain));

        var file = new MemoryStream();
        void Text(string s) => file.Write(Encoding.Latin1.GetBytes(s));
        Text($"%PDF-1.7\n1 0 obj\n<< /Type /ObjStm /N 3 /First {header.Length} /Length {data.Length} >>\nstream\n");
        file.Write(data);
        Text("\nendstream\nendobj\n3 0 obj\n");
        file.Write(encryptor.Dictionary);
        string hex = Convert.ToHexString(id);
        Text($"\nendobj\ntrailer\n<< /Size 7 /Root 4 0 R /Encrypt 3 0 R /ID [<{hex}> <{hex}>] >>\nstartxref\n999999\n%%EOF\n");

        PdfReader reader = PdfReader.Open(file.ToArray(), "user");
        Check("rebuilt encrypted file: the pages in its object stream are found", reader.WasRebuilt && reader.PageCount == 1 && reader.GetPageSize(0) == (200, 100));
        Throws<PdfPasswordException>("rebuilt encrypted file: a wrong password still fails", () => PdfReader.Open(file.ToArray(), "wrong"));
    }

    /// <summary>
    /// A hybrid file (ISO 32000-1, 7.5.8.4; Word writes them): the table says its compressed objects are free, for old
    /// programs, and the cross-reference stream beside it says where they are.
    /// </summary>
    private static void HybridFile()
    {
        var b = new StringBuilder("%PDF-1.7\n");
        var at = new List<int>();
        void Object(string body) { at.Add(b.Length); b.Append($"{at.Count} 0 obj\n{body}\nendobj\n"); }
        Object("<< /Type /Catalog /Pages 2 0 R /Lang 6 0 R >>");
        Object(HandMadePdf.Pages(3));
        Object("<< /Type /Page /Parent 2 0 R >>");
        Object(HandMadePdf.Stream("/Type /ObjStm /N 1 /First 4", "6 0 (fi-FI)"));
        Object(HandMadePdf.Stream("/Type /XRef /W [1 1 1] /Index [6 1] /Size 7", "\x02\x04\x00"));
        int xref = b.Length;
        b.Append("xref\n0 7\n0000000006 65535 f \n");
        foreach (int o in at) b.Append($"{o:D10} 00000 n \n");
        b.Append($"0000000000 65535 f \ntrailer\n<< /Size 7 /Root 1 0 R /XRefStm {at[4]} >>\nstartxref\n{xref}\n%%EOF\n");
        PdfReader reader = PdfReader.Open(Encoding.Latin1.GetBytes(b.ToString()));
        Equal("a hybrid file's compressed objects are found", "fi-FI", reader.Language);
    }

    /// <summary>Without a usable cross-reference the newest version of an object counts, wherever it is written.</summary>
    private static void NewestVersionAfterRebuild()
    {
        static string Stream(int number, string language) => $"{number} 0 obj\n{HandMadePdf.Stream("/Type /ObjStm /N 1 /First 4", $"6 0 ({language})")}\nendobj\n";
        static string? Language(params string[] versions) => PdfReader.Open(Encoding.Latin1.GetBytes("%PDF-1.7\n1 0 obj\n<< /Type /Catalog /Pages 2 0 R /Lang 6 0 R >>\nendobj\n2 0 obj\n"
            + HandMadePdf.Pages(3) + "\nendobj\n3 0 obj\n<< /Type /Page /Parent 2 0 R >>\nendobj\n" + string.Concat(versions) + "trailer\n<< /Root 1 0 R >>\n")).Language;
        const string plain = "6 0 obj\n(plain)\nendobj\n";
        Equal("rebuilt: an object stream after another", "new", Language(Stream(4, "old"), Stream(5, "new")));
        Equal("rebuilt: whichever has the higher number", "new", Language(Stream(5, "old"), Stream(4, "new")));
        Equal("rebuilt: an object stream after a plain object", "new", Language(plain, Stream(4, "new")));
        Equal("rebuilt: a plain object after an object stream", "plain", Language(Stream(4, "old"), plain));
    }
}
