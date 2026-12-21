using System.Diagnostics;
using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>
/// The reader against broken and hostile input: mutated real files and hand-made traps. Every case must end, in
/// time, with a result or one of the documented exceptions; never a crash, a hang or another exception type.
/// </summary>
internal static class FuzzTests
{
    private static readonly Type[] Allowed = [typeof(InvalidDataException), typeof(PdfPasswordException), typeof(NotSupportedException)];

    public static void Run()
    {
        if (Environment.GetEnvironmentVariable("ARKKI_FUZZ_REPRO") is { } repro)
        {
            byte[] data = File.ReadAllBytes(repro);
            var sw = Stopwatch.StartNew();
            var r = PdfReader.Open(data); Console.WriteLine($"open {sw.ElapsedMilliseconds} ms, {r.PageCount} pages");
            for (int p = 0; p < Math.Min(r.PageCount, 5); p++) { r.ExtractText(p); Console.WriteLine($"text {p} {sw.ElapsedMilliseconds} ms"); }
            r.GetFormFields(); Console.WriteLine($"fields {sw.ElapsedMilliseconds} ms");
            PdfDocument.Open(data).ToArray(); Console.WriteLine($"import {sw.ElapsedMilliseconds} ms");
            return;
        }
        int iterations = int.TryParse(Environment.GetEnvironmentVariable("ARKKI_FUZZ_ITERATIONS"), out int n) ? n : 150;
        var seeds = Directory.GetFiles(Path.Combine(TestData.Root, "tests", "Arkki.Tests", "Data", "Pdf"), "*.pdf")
            .Where(p => !Path.GetFileName(p).StartsWith("encrypted-rc4", StringComparison.Ordinal))
            .Select(File.ReadAllBytes).ToList();
        // Attachments, bookmarks, named destinations and form XObjects: what the sample files do not have.
        seeds.Add(AttachmentAndBookmarkTests.Manual().ToArray());
        seeds.Add(AttachmentAndBookmarkTests.Foreign());
        seeds.Add(TextPositionTests.OnePage("/MediaBox [0 0 600 800] /CropBox [10 10 500 700] /Rotate 90",
            "q 2 0 0 2 5 5 cm BT /F1 10 Tf 2 Tc 50 Tz 10 20 Td [(Sig) -20 (nature)] TJ ET /Fm Do Q",
            HandMadePdf.Stream("/Type /XObject /Subtype /Form /BBox [0 0 9 9] /Matrix [1 0 0 1 30 40] /Resources << /Font << /F1 5 0 R >> >>", "BT /F1 10 Tf (In) Tj ET")));
        int fuzzSeed = int.TryParse(Environment.GetEnvironmentVariable("ARKKI_FUZZ_SEED"), out int sd) ? sd : 20261124;
        var rng = new Random(fuzzSeed);
        var watch = Stopwatch.StartNew();
        var (cases, failures) = ExerciseMutations(seeds, iterations, rng, ReadEverything);
        Check($"fuzz: {cases} mutated files end in a result or a documented exception", failures.Count == 0, string.Join("\n", failures));
        Console.WriteLine($"      fuzz: {cases} cases in {watch.Elapsed.TotalSeconds:0.0} s");

        // Three at a time: a decompression bomb takes a quarter of a gigabyte before it is refused.
        var traps = Traps().ToList();
        var outcomes = new string?[traps.Count];
        Parallel.For(0, traps.Count, new ParallelOptions { MaxDegreeOfParallelism = 3 }, i => outcomes[i] = Exercise(traps[i].Item2));
        for (int i = 0; i < traps.Count; i++) Check($"trap: {traps[i].Item1}", outcomes[i] is null, outcomes[i]);
    }

    /// <summary>
    /// Mutates each seed and runs <paramref name="exercise"/> on every mutation, for features with seeds of their own:
    /// each run must end, in time, with a result or one of the documented exceptions.
    /// </summary>
    internal static void RunOn(string name, IReadOnlyList<byte[]> seeds, Action<byte[]> exercise)
    {
        int iterations = int.TryParse(Environment.GetEnvironmentVariable("ARKKI_FUZZ_ITERATIONS"), out int n) ? n : 150;
        var rng = new Random(int.TryParse(Environment.GetEnvironmentVariable("ARKKI_FUZZ_SEED"), out int sd) ? sd : 20261124);
        var (cases, failures) = ExerciseMutations(seeds, iterations, rng, exercise);
        Check($"{name}: {cases} mutated files end in a result or a documented exception", failures.Count == 0, string.Join("\n", failures));
    }

    /// <summary>
    /// Mutates each seed in turn, so a fuzz seed gives the same files every time, and exercises a seed's mutations four
    /// at a time. Returns how many there were and the first ten problems, in order.
    /// </summary>
    private static (int Cases, List<string> Failures) ExerciseMutations(IReadOnlyList<byte[]> seeds, int iterations, Random rng, Action<byte[]> exercise)
    {
        var failures = new List<string>();
        foreach (byte[] seed in seeds)
        {
            var mutations = new byte[iterations][];
            for (int i = 0; i < iterations; i++) mutations[i] = Mutate(seed, rng);
            var problems = new string?[iterations];
            Parallel.For(0, iterations, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i => problems[i] = Exercise(mutations[i], exercise));
            failures.AddRange(problems.OfType<string>().Take(10 - failures.Count));
        }
        return (seeds.Count * iterations, failures);
    }

    /// <summary>Runs every reading path on the file; null when it ended acceptably.</summary>
    private static string? Exercise(byte[] data) => Exercise(data, ReadEverything);

    private static void ReadEverything(byte[] data)
    {
        {
            var reader = PdfReader.Open(data);
            for (int p = 0; p < Math.Min(reader.PageCount, 5); p++)
            {
                reader.GetPageSize(p);
                reader.GetPageRotation(p);
                reader.ExtractText(p);
                reader.ExtractTextRuns(p);
                reader.FindText(p, "a", ignoreCase: true);
                reader.SearchText(p, "a b", new PdfTextSearchOptions { IgnoreCase = true, IgnoreCharacterForms = true, WholeWords = true });
                reader.GetTextLines(p);
                reader.GetAnnotations(p);
                reader.ExtractText(p, new PdfBox(0, 0, 300, 400));
            }
            foreach (PdfAttachment a in reader.GetAttachments().Take(8))
            {
                try { _ = a.Data.Length; }
                catch (NotSupportedException) { }
            }
            reader.GetBookmarks();
            _ = reader.Info.Title;
            _ = reader.Language;
            reader.GetFormFields();
            if (reader.PageCount > 0)
            {
                // The file's first page as a graphic, drawn and saved. A documented refusal here must not keep
                // the import below from being tried.
                try
                {
                    PdfGraphic graphic = PdfGraphic.Load(data);
                    var drawn = new PdfDocument();
                    drawn.AddPage().Canvas.Graphic(graphic, 0, 0, graphic.Width, graphic.Height);
                    drawn.ToArray();
                }
                catch (Exception e) when (Allowed.Any(t => t.IsInstanceOfType(e))) { }

                var doc = PdfDocument.Open(data);
                doc.ToArray();
            }
        }
    }

    /// <summary>Runs <paramref name="exercise"/> on the file; null when it ended acceptably.</summary>
    private static string? Exercise(byte[] data, Action<byte[]> exercise)
    {
        var task = Task.Run(() => exercise(data));
        try
        {
            if (!task.Wait(TimeSpan.FromSeconds(10))) return $"hang: no result in 10 s ({Describe(data)})";
            return null;
        }
        catch (AggregateException e)
        {
            Exception inner = e.InnerException!;
            if (Allowed.Any(t => t.IsInstanceOfType(inner))) return null;
            return $"{inner.GetType().Name}: {inner.Message} ({Describe(data)})\n{inner.StackTrace?.Split('\n').Where(l => l.Contains("Arkki.Pdf")).Take(3).Aggregate("", (a, l) => a + l.Trim() + "\n")}";
        }
    }

    /// <summary>Traps for what the reader follows to list attachments and bookmarks and to place text.</summary>
    private static IEnumerable<(string, byte[])> NewReaderTraps()
    {
        const string page = "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Resources << /XObject << /A 5 0 R /B 6 0 R >> >> /Contents 4 0 R >>";
        static string Pages() => HandMadePdf.Pages(3);
        static byte[] WithCatalog(string entries, params string[] more) =>
            HandMadePdf.Build([$"<< /Type /Catalog /Pages 2 0 R {entries} >>", Pages(), "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] >>", .. more]);

        yield return ("outline item that is its own child and sibling", WithCatalog("/Outlines 4 0 R",
            "<< /First 5 0 R /Last 5 0 R /Count 1 >>", "<< /Title (x) /First 5 0 R /Next 5 0 R /Parent 5 0 R /Dest [3 0 R /Fit] >>"));
        yield return ("outline that is its own root", WithCatalog("/Outlines 4 0 R", "<< /Title (x) /First 4 0 R /Next 4 0 R >>"));
        // 5000 bookmarks, each the only child of the one before: deeper than the reader follows.
        yield return ("outline nested thousands deep", WithCatalog("/Outlines 4 0 R",
            [.. Enumerable.Range(4, 5000).Select(n => $"<< /Title (level) /First {n + 1} 0 R /Count 1 >>")]));
        yield return ("outline with a hundred thousand siblings in one object's worth of links", WithCatalog("/Outlines 4 0 R",
            [.. Enumerable.Range(4, 20_000).Select(n => $"<< /Title (item) /First {n + 1} 0 R /Next {n + 1} 0 R >>")]));
        yield return ("named destination that names itself", WithCatalog("/Outlines 4 0 R /Names << /Dests << /Names [(a) (a)] >> >> /Dests << /b /b /c << /D /c >> >>",
            "<< /First 5 0 R >>", "<< /Title (a) /Dest (a) /Next 6 0 R >>", "<< /Title (b) /Dest /b /Next 7 0 R >>", "<< /Title (c) /A << /S /GoTo /D /c >> >>"));
        yield return ("name tree that contains itself", WithCatalog("/Names << /EmbeddedFiles 4 0 R /Dests 4 0 R >>",
            "<< /Kids [4 0 R 5 0 R 4 0 R] >>", "<< /Kids [4 0 R 5 0 R] /Names [(a) 5 0 R (b)] >>"));
        yield return ("name tree nested thousands deep", WithCatalog("/Names << /EmbeddedFiles 4 0 R >>",
            [.. Enumerable.Range(4, 5000).Select(n => $"<< /Kids [{n + 1} 0 R] /Names [(k) << /EF << /F {n} 0 R >> >>] >>")]));
        yield return ("name tree of direct kids nested deep", WithCatalog("/Names << /EmbeddedFiles " + string.Concat(Enumerable.Repeat("<< /Kids [", 200)) + string.Concat(Enumerable.Repeat("] >>", 200)) + " >>"));
        yield return ("attachment whose file specification is its own stream", WithCatalog("/Names << /EmbeddedFiles << /Names [(a) 4 0 R (b) 5 0 R] >> >> /AF [4 0 R 4 0 R]",
            "<< /EF << /F 4 0 R /UF 4 0 R >> /F 4 0 R /Desc 4 0 R /AFRelationship 4 0 R >>", HandMadePdf.Stream("/EF << /F 5 0 R >> /Subtype /a#zz#2", "x")));
        yield return ("attachment that is a decompression bomb", WithCatalog("/Names << /EmbeddedFiles << /Names [(a) << /EF << /F 4 0 R >> >>] >> >>",
            "<< /Length 1 /Filter /FlateDecode >>\nstream\n" + Encoding.Latin1.GetString(SmallBomb()) + "\nendstream"));
        yield return ("form that draws itself and its sibling", HandMadePdf.Build(HandMadePdf.Catalog, Pages(), page, HandMadePdf.Stream("", "/A Do /B Do"),
            HandMadePdf.Stream("/Subtype /Form /Resources << /XObject << /A 5 0 R /B 6 0 R >> >>", "/A Do /B Do BT (a) Tj ET"),
            HandMadePdf.Stream("/Subtype /Form /Resources << /XObject << /A 5 0 R /B 6 0 R >> >>", "/B Do /A Do BT (b) Tj ET")));
        // Forms that fan out: each of twelve levels paints the next one fifty times.
        yield return ("forms nested to paint each other without end", HandMadePdf.Build([HandMadePdf.Catalog, Pages(),
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Resources << /XObject << /F 5 0 R >> >> /Contents 4 0 R >>", HandMadePdf.Stream("", "/F Do"),
            .. Enumerable.Range(5, 14).Select(n => HandMadePdf.Stream($"/Subtype /Form /Resources << /XObject << /F {n + 1} 0 R >> >>", string.Concat(Enumerable.Repeat("/F Do BT (x) Tj ET ", 50))))]));
        yield return ("graphics states saved without end", HandMadePdf.Build(HandMadePdf.Catalog, Pages(), page,
            HandMadePdf.Stream("", string.Concat(Enumerable.Repeat("q 2 0 0 2 0 0 cm ", 100_000)) + "BT (x) Tj ET " + string.Concat(Enumerable.Repeat("Q ", 200_000)) + "BT (y) Tj ET")));
        yield return ("text with numbers no page has", HandMadePdf.Build(HandMadePdf.Catalog, Pages(), page,
            HandMadePdf.Stream("", "1e308 0 0 1e308 1e308 1e308 cm BT /F 1e308 Tf 1e308 Tc 1e308 Tz 1e308 0 0 -1e308 9e307 9e307 Tm (abc) Tj [(a) 1e308 (b)] TJ ET")));

        static byte[] SmallBomb()
        {
            using var ms = new MemoryStream();
            using (var z = new System.IO.Compression.ZLibStream(ms, System.IO.Compression.CompressionLevel.SmallestSize, leaveOpen: true))
            {
                var zeros = new byte[1 << 20];
                for (int i = 0; i < 300; i++) z.Write(zeros);
            }
            return ms.ToArray();
        }
    }

    private static string Describe(byte[] data)
    {
        string path = Path.Combine(Path.GetTempPath(), $"arkki-fuzz-{Guid.NewGuid():N}.pdf");
        File.WriteAllBytes(path, data);
        return path;
    }

    private static byte[] Mutate(byte[] seed, Random rng)
    {
        var d = new List<byte>(seed);
        int edits = rng.Next(1, 6);
        for (int e = 0; e < edits && d.Count > 0; e++)
        {
            int at = rng.Next(d.Count);
            switch (rng.Next(7))
            {
                case 0: d[at] = (byte)rng.Next(256); break;                                   // flip a byte
                case 1: d.RemoveRange(at, Math.Min(rng.Next(1, 64), d.Count - at)); break;    // cut a run
                case 2: d.RemoveRange(at, d.Count - at); break;                               // truncate
                case 3: { int from = rng.Next(d.Count); d.InsertRange(at, d.GetRange(from, Math.Min(32, d.Count - from))); break; } // duplicate
                case 4: d[at] = (byte)"0123456789"[rng.Next(10)]; break;                      // a digit: offsets, lengths, numbers
                case 5: d.InsertRange(at, Encoding.ASCII.GetBytes(rng.Next(3) switch { 0 => "<<", 1 => "[", _ => " 1 0 R" })); break;
                case 6: d[at] = (byte)" /()<>[]{}%\n"[rng.Next(12)]; break;                  // a delimiter
            }
        }
        return [.. d];
    }

    private static IEnumerable<(string, byte[])> Traps()
    {
        static byte[] Pdf(string body) => Encoding.Latin1.GetBytes("%PDF-1.7\n" + body);
        static byte[] WithXref(params string[] objects)
        {
            var b = new StringBuilder("%PDF-1.7\n");
            var offsets = new List<int>();
            for (int i = 0; i < objects.Length; i++) { offsets.Add(b.Length); /* Latin-1: one byte a character */ b.Append($"{i + 1} 0 obj\n{objects[i]}\nendobj\n"); }
            int xref = b.Length;
            b.Append($"xref\n0 {objects.Length + 1}\n0000000000 65535 f \n");
            foreach (int o in offsets) b.Append($"{o:D10} 00000 n \n");
            b.Append($"trailer\n<< /Size {objects.Length + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
            return Encoding.Latin1.GetBytes(b.ToString());
        }
        const string catalog = "<< /Type /Catalog /Pages 2 0 R >>";

        yield return ("empty file", []);
        yield return ("only a header", Pdf(""));
        yield return ("not a PDF", Encoding.ASCII.GetBytes("hello world, this is not a PDF at all"));
        yield return ("deeply nested arrays", WithXref(catalog, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox " + new string('[', 100_000) + new string(']', 100_000) + " >>"));
        yield return ("deeply nested dictionaries", WithXref(catalog, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /X " + string.Concat(Enumerable.Repeat("<< /A ", 50_000)) + string.Concat(Enumerable.Repeat(">> ", 50_000)) + " >>"));
        yield return ("page tree that contains itself", WithXref(catalog, "<< /Type /Pages /Kids [2 0 R 3 0 R] /Count 2 >>", "<< /Type /Page /Parent 2 0 R >>"));
        yield return ("page tree cycle through two nodes", WithXref(catalog, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>", "<< /Type /Pages /Kids [2 0 R] /Count 1 >>"));
        yield return ("reference to itself", WithXref("1 0 R"));
        yield return ("huge /Count", WithXref(catalog, "<< /Type /Pages /Kids [3 0 R] /Count 2147483647 >>", "<< /Type /Page /Parent 2 0 R >>"));
        yield return ("huge /Size in the trailer", Pdf("1 0 obj\n" + catalog + "\nendobj\nxref\n0 1\n0000000000 65535 f \ntrailer\n<< /Size 2000000000 /Root 1 0 R >>\nstartxref\n77\n%%EOF\n"));
        yield return ("xref subsection claims a billion entries", Pdf("1 0 obj\n" + catalog + "\nendobj\nxref\n0 1000000000\n0000000000 65535 f \ntrailer\n<< /Size 2 /Root 1 0 R >>\nstartxref\n52\n%%EOF\n"));
        yield return ("startxref past the end", Pdf("1 0 obj\n" + catalog + "\nendobj\nstartxref\n999999999\n%%EOF\n"));
        yield return ("negative startxref", Pdf("startxref\n-5\n%%EOF\n"));
        yield return ("stream /Length larger than the file", WithXref(catalog, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /Contents 4 0 R >>", "<< /Length 999999999 >>\nstream\nBT ET\nendstream"));
        yield return ("negative stream /Length", WithXref(catalog, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /Contents 4 0 R >>", "<< /Length -20 >>\nstream\nBT ET\nendstream"));
        yield return ("decompression bomb", WithFlate(Bomb()));
        yield return ("garbage in a Flate stream", WithFlate(Enumerable.Range(0, 500).Select(i => (byte)(i * 37)).ToArray()));
        yield return ("unknown filter", WithXref(catalog, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /Contents 4 0 R >>", "<< /Length 5 /Filter /NoSuchDecode >>\nstream\nBT ET\nendstream"));
        yield return ("object stream that contains itself", WithXref(catalog, "<< /Type /Pages /Kids [] /Count 0 >>",
            "<< /Type /ObjStm /N 1 /First 4 /Length 12 /Extends 3 0 R >>\nstream\n3 0 3 0 R\nendstream"));
        yield return ("text operators with missing operands", WithXref(catalog, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /Contents 4 0 R >>", "<< /Length 40 >>\nstream\nBT Tf Tj TJ ' \" Td TD Tm T* ET ET ET Q Q\nendstream"));
        yield return ("a chain of 60 000 objects, each referencing the next", WithXref([catalog, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /Resources << /Properties << /C 4 0 R >> >> >>",
            .. Enumerable.Range(4, 60_000).Select(i => $"<< /Next {i + 1} 0 R >>"), "<< /End true >>"]));
        yield return ("a chain of 60 000 streams, each with its length in the next", WithXref([catalog, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /Contents 4 0 R >>",
            .. Enumerable.Range(4, 60_000).Select(i => $"<< /Length {i + 1} 0 R >>\nstream\nx\nendstream"), "1"]));
        yield return ("unterminated string", WithXref(catalog + " (never closed"));
        yield return ("unterminated dictionary at the end", Pdf("1 0 obj\n<< /Type /Catalog /Pages << /Kids [ "));
        yield return ("binary noise after the header", Pdf(Encoding.Latin1.GetString(Enumerable.Range(0, 4000).Select(i => (byte)((i * 7919) % 251)).ToArray())));

        foreach (var trap in NewReaderTraps()) yield return trap;

        static byte[] Bomb()
        {
            // 1 GB of zeros compresses to about a megabyte.
            using var ms = new MemoryStream();
            using (var z = new System.IO.Compression.ZLibStream(ms, System.IO.Compression.CompressionLevel.SmallestSize, leaveOpen: true))
            {
                var zeros = new byte[1 << 20];
                for (int i = 0; i < 1024; i++) z.Write(zeros);
            }
            return ms.ToArray();
        }
        static byte[] WithFlate(byte[] data)
        {
            string streamObj = $"<< /Length {data.Length} /Filter /FlateDecode >>\nstream\n" + Encoding.Latin1.GetString(data) + "\nendstream";
            return WithXref(catalog, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>", "<< /Type /Page /Parent 2 0 R /Contents 4 0 R >>", streamObj);
        }
    }
}
