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
        Parallel.For(0, traps.Count, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i => outcomes[i] = Exercise(traps[i].Read));
        for (int i = 0; i < traps.Count; i++) Check($"small trap: {traps[i].Name}", outcomes[i] is null, outcomes[i]);
    }

    private static string? Exercise(Action read)
    {
        string? outcome = "no result in 10 s";
        var thread = new Thread(() =>
        {
            try { read(); outcome = null; }
            catch (Exception e) when (e is InvalidDataException or NotSupportedException or PdfPasswordException) { outcome = null; }
            catch (Exception e) { outcome = $"{e.GetType().Name}: {e.Message}"; }
            long allocated = GC.GetAllocatedBytesForCurrentThread() >> 20;
            if (outcome is null && allocated > 2500) outcome = $"{allocated} MB allocated";
        }, 16 << 20) { IsBackground = true };
        thread.Start();
        thread.Join(TimeSpan.FromSeconds(10));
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
        // Lists of the document.
    }

    private static string Deflated(string data)
    {
        using var ms = new MemoryStream();
        using (var z = new ZLibStream(ms, CompressionLevel.SmallestSize, leaveOpen: true)) z.Write(Encoding.Latin1.GetBytes(data));
        return Encoding.Latin1.GetString(ms.ToArray());
    }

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
}
