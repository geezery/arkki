using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>
/// Small files that ask for work or memory out of all proportion to their size: parts that share or overlap each
/// other, and counts that multiply. Each ends in seconds, within bounded memory, in a result or a documented exception.
/// </summary>
internal static class SmallFileTrapTests
{
    private const string Page = "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] >>";

    public static void Run()
    {
        var traps = Traps().ToList();
        var outcomes = new string?[traps.Count];
        // No more traps at once than cores: on a CI runner of two cores, four at once took three times as long each.
        int cores = Math.Clamp(Environment.ProcessorCount, 1, 4);
        Parallel.For(0, traps.Count, new ParallelOptions { MaxDegreeOfParallelism = cores }, i => outcomes[i] = Exercise(traps[i].Read));
        for (int i = 0; i < traps.Count; i++) Check($"small trap: {traps[i].Name}", outcomes[i] is null, outcomes[i]);
    }

    private static string? Exercise(Action read)
    {
        // The worst trap takes about 4 s on a desktop; before its fix it took minutes. 30 s is room for a slow runner,
        // and still a hang.
        string? outcome = "no result in 30 s";
        var thread = new Thread(() =>
        {
            try { read(); outcome = null; }
            catch (Exception e) when (e is InvalidDataException or NotSupportedException or PdfPasswordException) { outcome = null; }
            catch (Exception e) { outcome = $"{e.GetType().Name}: {e.Message}"; }
            long allocated = GC.GetAllocatedBytesForCurrentThread() >> 20;
            if (outcome is null && allocated > 2500) outcome = $"{allocated} MB allocated";
        }, 16 << 20) { IsBackground = true };
        thread.Start();
        thread.Join(TimeSpan.FromSeconds(30));
        return outcome;
    }

    private static IEnumerable<(string Name, Action Read)> Traps()
    {
        // Every object starts inside the one before it and ends where all of them do.
        yield return ("strings that hold every object after them", () => PdfReader.Open(Overlapping(200_000, "(")).GetActiveContent());
        yield return ("streams that hold every object after them", () => PdfReader.Open(Overlapping(200_000, "<<>>stream\n")).GetActiveContent());
        yield return ("encrypted streams that hold every object after them", () => PdfReader.Open(Overlapping(20_000, "<</Length 9>>stream\n", encrypted: true)).GetActiveContent());
        yield return ("the same without a cross-reference", () => PdfReader.Open(Overlapping(200_000, "<<>>stream\n", broken: true)));
        yield return ("an object stream whose objects are all one", () =>
        {
            string header = string.Concat(Enumerable.Range(10, 50_000).Select(n => $"{n} 0 "));
            PdfReader reader = PdfReader.Open(CompressedObjects(50_000, header, "[" + string.Concat(Enumerable.Repeat("0 ", 200_000)) + "]"));
            reader.GetActiveContent();
        });
        yield return ("a dictionary of 300 000 keys", () => PdfReader.Open(HandMadePdf.Build(HandMadePdf.Catalog, HandMadePdf.Pages(3),
            Page.Replace("/MediaBox", "/X << " + string.Concat(Enumerable.Range(0, 300_000).Select(n => $"/k{n} 0 ")) + ">> /MediaBox"))));
        yield return ("a font looked up a million times among 100 000", () => Text("/Font << " + string.Concat(Enumerable.Range(0, 100_000).Select(n => $"/k{n} 0 ")) + "/F1 5 0 R >>",
            "BT " + string.Concat(Enumerable.Repeat("/z 1 Tf ", 1_000_000)) + "ET", "null"));
        yield return ("a page tree whose nodes share their kids", () => PdfReader.Open(HandMadePdf.Build([HandMadePdf.Catalog, HandMadePdf.Pages([.. Enumerable.Range(4, 60_000)]),
            "[" + string.Concat(Enumerable.Repeat("4 0 R ", 200_000)) + "]", .. Enumerable.Repeat("<</Kids 3 0 R>>", 60_000)])));
        yield return ("a name tree whose nodes share their kids", () => PdfReader.Open(HandMadePdf.Build(["<< /Type /Catalog /Pages 2 0 R /Names << /EmbeddedFiles 5 0 R >> >>", HandMadePdf.Pages(3), Page,
            "[" + string.Concat(Enumerable.Repeat("6 0 R ", 200_000)) + "]", HandMadePdf.Pages([.. Enumerable.Range(6, 60_000)]), .. Enumerable.Repeat("<</Kids 4 0 R>>", 60_000)])).GetAttachments());

        // A page's text.
        yield return ("a number too large for a reference in a page's content", () => Text("", "9999999999 0 R", "null"));
        yield return ("a character map that ends at the last code there is", () => Mapped("1 beginbfrange <7FFFFFF0> <7FFFFFFF> <0041> endbfrange"));
        yield return ("a character map of long texts", () => Mapped("1 beginbfrange <0000> <FFFF> <" + new string('0', 400_000) + "> endbfrange"));
        yield return ("a character map of many ranges", () => Mapped("beginbfrange " + string.Concat(Enumerable.Range(1, 20_000).Select(n => $"<{n:X4}0000> <{n:X4}FFFF> <0041> ")) + "endbfrange"));
        yield return ("one character that stands for a long text", () => Mapped("1 beginbfchar <41> <" + string.Concat(Enumerable.Repeat("0042", 100_000)) + "> endbfchar", new string('A', 100_000)));
        yield return ("one character map shared by 20 000 fonts", () =>
        {
            string map = "beginbfchar " + string.Concat(Enumerable.Range(0, 60_000).Select(n => $"<{n:X4}> <0041> ")) + "endbfchar";
            Text("/Font << " + string.Concat(Enumerable.Range(0, 20_000).Select(n => $"/F{n} << /ToUnicode 5 0 R >> ")) + ">>",
                "BT " + string.Concat(Enumerable.Range(0, 20_000).Select(n => $"/F{n} 1 Tf ")) + "ET", HandMadePdf.Stream("", map));
        });
        yield return ("glyph widths of many ranges", () => Text("/Font << /F1 << /Subtype /Type0 /DescendantFonts [<< /W 5 0 R >>] >> >>", "BT /F1 1 Tf ET",
            "[" + string.Concat(Enumerable.Repeat("0 65535 500 ", 100_000)) + "]"));
        yield return ("a page that shows one content 100 000 times", () => PdfReader.Open(HandMadePdf.Build(HandMadePdf.Catalog, HandMadePdf.Pages(3),
            Page.Replace("/MediaBox", "/Contents [" + string.Concat(Enumerable.Repeat("4 0 R ", 100_000)) + "] /MediaBox"),
            HandMadePdf.Stream("/Filter /FlateDecode", Deflated(new string(' ', 20_000_000))))).ExtractText(0));
        yield return ("a form of nothing painted 100 000 times", () => Text("/XObject << /F 5 0 R >>", string.Concat(Enumerable.Repeat("/F Do ", 100_000)),
            HandMadePdf.Stream("/Subtype /Form /Filter /FlateDecode", "\x78\x01" + string.Concat(Enumerable.Repeat("\0\0\0\xFF\xFF", 2_000_000)))));

        // Lists of the document.
        string Long(int n) => new('n', n);
        yield return ("bookmarks that share a long title", () => PdfReader.Open(HandMadePdf.Build(["<< /Type /Catalog /Pages 2 0 R /Outlines << /First 5 0 R >> >>", HandMadePdf.Pages(3), Page,
            $"({Long(1_000_000)})", .. Enumerable.Range(6, 20_000).Select(n => $"<</Title 4 0 R/Next {n} 0 R>>")])).GetBookmarks());
        yield return ("attachments that share a long description", () => PdfReader.Open(HandMadePdf.Build("<< /Type /Catalog /Pages 2 0 R /Names << /EmbeddedFiles << /Names 5 0 R >> >> >>", HandMadePdf.Pages(3), Page,
            HandMadePdf.Stream("/Subtype /a#20" + Long(200_000), "x"), "[" + string.Concat(Enumerable.Repeat("(a) 6 0 R ", 20_000)) + "]",
            $"<< /Desc ({Long(1_000_000)}) /EF << /F 4 0 R >> >>")).GetAttachments());

        byte[] Form(params string[] more) => HandMadePdf.Build(["<< /Type /Catalog /Pages 2 0 R /AcroForm << /Fields 4 0 R >> >>", HandMadePdf.Pages(3), Page, .. more]);
        string Refs(int from, int count) => "[" + string.Concat(Enumerable.Range(from, count).Select(n => $"{n} 0 R ")) + "]";
        yield return ("fields that share their widgets", () => PdfReader.Open(Form([Refs(6, 20_000), "[" + string.Concat(Enumerable.Repeat("3 0 R ", 100_000)) + "]",
            .. Enumerable.Repeat("<</T(a)/Kids 5 0 R>>", 20_000)])).GetFormFields());
        yield return ("fields under a parent with a long name", () => PdfReader.Open(Form(["[5 0 R]", $"<< /T ({Long(500_000)}) /Kids {Refs(6, 20_000)} >>",
            .. Enumerable.Repeat("<</T(a)>>", 20_000)])).GetFormFields());
        yield return ("fields that share their options", () => PdfReader.Open(Form([Refs(6, 5_000), "[" + string.Concat(Enumerable.Repeat("(x)", 100_000)) + "]",
            .. Enumerable.Repeat("<</T(a)/FT/Ch/Opt 5 0 R>>", 5_000)])).GetFormFields());
        yield return ("fields that inherit a long list of values", () => PdfReader.Open(Form(["[5 0 R]", $"<< /T (p) /FT /Ch /V [{string.Concat(Enumerable.Repeat("(x)", 100_000))}] /Kids {Refs(6, 5_000)} >>",
            .. Enumerable.Repeat("<</T(a)>>", 5_000)])).GetFormFields());
        yield return ("a check box of 200 000 states", () => PdfReader.Open(Form("[5 0 R]",
            "<< /T (a) /FT /Btn /AP << /N << " + string.Concat(Enumerable.Range(0, 200_000).Select(n => $"/s{n} 0 ")) + ">> >> >>")).GetFormFields());
        yield return ("a cross-reference stream of a hundred million entries", () => ManyEntries());
    }

    private static string Deflated(string data)
    {
        using var ms = new MemoryStream();
        using (var z = new ZLibStream(ms, CompressionLevel.SmallestSize, leaveOpen: true)) z.Write(Encoding.Latin1.GetBytes(data));
        return Encoding.Latin1.GetString(ms.ToArray());
    }

    private static void Text(string resources, string content, string fifth) =>
        PdfReader.Open(HandMadePdf.Build(HandMadePdf.Catalog, HandMadePdf.Pages(3), Page.Replace("/MediaBox", $"/Resources << {resources} >> /Contents 4 0 R /MediaBox"),
            HandMadePdf.Stream("", content), fifth)).ExtractText(0);

    private static void Mapped(string map, string shown = "A") =>
        Text("/Font << /F1 << /ToUnicode 5 0 R >> >>", $"BT /F1 1 Tf ({shown}) Tj ET", HandMadePdf.Stream("", map));

    /// <summary>Objects from 4 on that each open something no later one closes, so each reaches to the end of the file.</summary>
    private static byte[] Overlapping(int count, string opening, bool encrypted = false, bool broken = false)
    {
        var b = new StringBuilder("%PDF-1.7\n");
        var offsets = new List<int>();
        void Object(string body) { offsets.Add(b.Length); b.Append($"{offsets.Count} 0 obj{body}\n"); }
        Object(HandMadePdf.Catalog);
        Object(HandMadePdf.Pages(3));
        Object(Page);
        for (int i = 0; i < count; i++) Object(opening);
        b.Append("endstream\n");
        int xref = b.Length;
        b.Append($"xref\n0 {offsets.Count + 1}\n0000000000 65535 f \n");
        foreach (int o in offsets) b.Append($"{o:D10} 00000 n \n");
        string encryption = "";
        if (encrypted)
        {
            // Revision 2 with an empty password and 32 zeros for /O.
            byte[] padding = Convert.FromHexString("28BF4E5E4E758A4164004E56FFFA01082E2E00B6D0683E802F0CA9FE6453697A");
            byte[] key = MD5.HashData([.. padding, .. new byte[32], 0, 0, 0, 0])[..5];
            encryption = $" /Encrypt << /Filter /Standard /V 1 /R 2 /P 0 /O <{new string('0', 64)}> /U <{Convert.ToHexString(Arkki.Pdf.Security.Rc4.Apply(key, padding))}> >>";
        }
        b.Append($"trailer\n<< /Size {offsets.Count + 1} /Root 1 0 R{encryption} >>\nstartxref\n{(broken ? 0 : xref)}\n%%EOF\n");
        return Encoding.Latin1.GetBytes(b.ToString());
    }

    /// <summary>A file with objects from 10 on in the object stream 4, and a cross-reference stream.</summary>
    private static byte[] CompressedObjects(int count, string header, string body)
    {
        var b = new StringBuilder("%PDF-1.7\n");
        var entries = new List<byte>();
        void Entry(int type, int second, int third) => entries.AddRange([(byte)type, (byte)(second >> 24), (byte)(second >> 16), (byte)(second >> 8), (byte)second, (byte)(third >> 16), (byte)(third >> 8), (byte)third]);
        Entry(0, 0, 0);
        int n = 0;
        void Object(string text) { Entry(1, b.Length, 0); b.Append($"{++n} 0 obj\n{text}\nendobj\n"); }
        Object(HandMadePdf.Catalog);
        Object(HandMadePdf.Pages(3));
        Object(Page);
        Object(HandMadePdf.Stream($"/Type /ObjStm /N {count} /First {header.Length} /Filter /FlateDecode", Deflated(header + body)));
        for (int i = 5; i < 10; i++) Entry(0, 0, 0);
        for (int i = 0; i < count; i++) Entry(2, 4, i);
        int xref = b.Length;
        b.Append("5 0 obj\n" + HandMadePdf.Stream($"/Type /XRef /W [1 4 3] /Size {count + 10} /Root 1 0 R", Encoding.Latin1.GetString([.. entries])) + $"\nendobj\nstartxref\n{xref}\n%%EOF\n");
        return Encoding.Latin1.GetBytes(b.ToString());
    }

    private static void ManyEntries()
    {
        string head = "%PDF-1.7\n1 0 obj\n" + HandMadePdf.Catalog + "\nendobj\n2 0 obj\n" + HandMadePdf.Pages(3) + "\nendobj\n3 0 obj\n" + Page + "\nendobj\n";
        string zeros = Deflated(new string('\0', 100_000_000));
        PdfReader.Open(Encoding.Latin1.GetBytes(head + "4 0 obj\n" + HandMadePdf.Stream("/Type /XRef /W [0 1 0] /Size 100000000 /Root 1 0 R /Filter /FlateDecode", zeros)
            + $"\nendobj\nstartxref\n{head.Length}\n%%EOF\n"));
    }
}
