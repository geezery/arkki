using System.Runtime.InteropServices;
using Arkki.Pdf;
using Arkki.Pdf.Reading;
using Arkki.Pdf.Signing;
using Arkki.Samples.Showcase;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>
/// The showcase: every document builds, is a sound file, says what its entry in the catalog says, and is the one committed to
/// <c>docs/showcase</c>. <c>--update-showcase</c> writes the files, their pictures and the two galleries again.
/// </summary>
internal static class ShowcaseTests
{
    private static readonly string Folder = Path.Combine(TestData.Root, "docs", "showcase");
    private static readonly string PagePath = Path.Combine(TestData.Root, "site", "gallery.html");
    private const string Update = "Run the tests with --update-showcase, and look at what changed.";

    public static void Run(bool validate = false)
    {
        foreach (ShowcaseItem item in ShowcaseCatalog.Items)
        {
            byte[] pdf = item.Build();
            if (validate) Validate(item, pdf);
            else Examine(item, pdf);
        }
        if (validate) return;
        Redacted();
        Lists();
        foreach (var (name, run) in ExampleCatalog.Items) Check($"example \"{name}\" runs", run().Length > 0);
        Check("a locked file is told apart from a damaged one", ReadingExample.Examine(LabReportFile()).StartsWith("The file is locked", StringComparison.Ordinal) && ReadingExample.Examine([1, 2, 3]).StartsWith("The file cannot be read", StringComparison.Ordinal));
    }

    private static void Validate(ShowcaseItem item, byte[] pdf)
    {
        string name = $"showcase {item.Name}";
        // veraPDF is not given the password, so the encrypted report is checked as the plain one it is a copy of.
        if (item.Accessible && item.Password is null) PdfA3bTests.Validate(name, pdf, "ua1");
        if (item.Archive != PdfAProfile.None) PdfA3bTests.Validate(name, pdf, item.Archive.ToString()[1..].ToLowerInvariant());
        if (item.HybridInvoice) Mustang.Validate(name, pdf);
        if (!item.Tags.Contains("E-invoice") || item.HybridInvoice) return;
        // Mustang knows the European standard, not Finvoice.
        foreach (PdfAttachment a in PdfReader.Open(pdf).GetAttachments().Where(a => a.Name.StartsWith("peppol", StringComparison.Ordinal))) Mustang.Validate($"{name}, the message inside", a.Data, ".xml");
    }

    private static void Examine(ShowcaseItem item, byte[] pdf)
    {
        string name = $"showcase {item.Name}";
        PdfReader reader = PdfReader.Open(pdf, item.Password ?? "");
        // The title goes with the rest of what a redaction removes.
        Equal($"{name}: has a title", !item.Tags.Contains("Redaction"), reader.Info.Title is { Length: > 0 });
        External.QpdfClean(name, pdf, item.Password);
        for (int i = 0; i < reader.PageCount; i++)
        {
            (double width, double height) = reader.GetPageSize(i);
            PdfTextRun? outside = reader.ExtractTextRuns(i).FirstOrDefault(r => r.X < -1 || r.Y < -1 || r.X + r.Width > width + 1 || r.Y + r.Height > height + 1);
            if (outside is not null) Check($"{name}: page {i + 1} holds all of its text", false, outside.ToString());
        }
        Equal($"{name}: the tags are what the file has", Told(item.Tags), Told(Found(item, reader, pdf)));
        // A file made of other files claims no standard, and has the tags its pages came with.
        if (item.Tags.Contains("Tags kept"))
            Check($"{name}: has the tags its pages came with", reader.Resolve(reader.Catalog?.Get("StructTreeRoot")) is PdfDict tree && reader.Resolve(tree.Get("K")) is not null);
        if (item.Tags.Contains("Signatures"))
        {
            IReadOnlyList<PdfSignatureInfo> signatures = PdfSignatureVerifier.Verify(pdf);
            Check($"{name}: every signature is intact", signatures.Count > 0 && signatures.All(s => s.IsIntact && s.IsVisible), string.Join("; ", signatures.Select(s => s.Problem)));
            Check($"{name}: nothing was changed that a signature forbids", signatures.All(s => s.LaterChanges is PdfLaterChanges.None or PdfLaterChanges.Permitted));
        }
        // The bar codes of the first page can be read from its picture.
        if (item.Tags.Contains("Barcodes") && item.Password is null && item.Name is not ("catalogue" or "invoice-finland") && External.DecodeBarcodes(pdf) is { } codes)
            Check($"{name}: a reader finds the bar codes", codes.Count > 0);
        Committed(item, name, reader, pdf);
    }

    /// <summary>The features that can be read from a file, so that a tag in the gallery is never only a claim.</summary>
    private static readonly string[] Provable = ["Forms", "Signatures", "Encryption", "Attachments", "Bookmarks", "Links", "Accessible", "PDF/A"];

    private static string Told(IEnumerable<string> tags) => string.Join(", ", tags.Where(Provable.Contains).Order(StringComparer.Ordinal));

    private static IEnumerable<string> Found(ShowcaseItem item, PdfReader reader, byte[] pdf)
    {
        if (reader.GetFormFields().Count > 0) yield return "Forms";
        if (reader.IsEncrypted) yield return "Encryption";
        else if (PdfSignatureVerifier.Verify(pdf).Count > 0) yield return "Signatures";
        if (reader.GetAttachments().Count > 0) yield return "Attachments";
        if (reader.GetBookmarks().Count > 0) yield return "Bookmarks";
        if (Enumerable.Range(0, reader.PageCount).Any(i => reader.GetAnnotations(i).Any(a => a.Kind == PdfAnnotationKind.Link))) yield return "Links";
        // The metadata of the encrypted report is encrypted with it.
        string xmp = item.Password is null ? XmpTests.Packet(pdf)?.ToString() ?? "" : item.Accessible ? "pdfuaid:part" : "";
        if (xmp.Contains("pdfuaid", StringComparison.Ordinal)) yield return "Accessible";
        if (xmp.Contains("pdfaid", StringComparison.Ordinal)) yield return "PDF/A";
    }

    private static void Committed(ShowcaseItem item, string name, PdfReader built, byte[] pdf)
    {
        string path = Path.Combine(Folder, item.Name + ".pdf");
        if (!File.Exists(path)) { Check($"{name}: is in docs/showcase", false, Update); return; }
        byte[] committed = File.ReadAllBytes(path);
        Check($"{name}: the file in docs/showcase says the same", Says(PdfReader.Open(committed, item.Password ?? "")) == Says(built), Update);
        string preview = Path.Combine(Folder, "preview", item.Name + ".jpg");
        Check($"{name}: has a picture", File.Exists(preview), Update);
        // Drawn from the committed file, because a signed one is another file each time it is made.
        if (File.Exists(preview)) Check($"{name}: its picture is the one Arkki draws", File.ReadAllBytes(preview).AsSpan().SequenceEqual(Picture(committed, item)), Update);
        // The same code gives the same bytes on one kind of machine. Deflate itself packs a little differently on another processor.
        if (item.Reproducible && OperatingSystem.IsLinux() && RuntimeInformation.ProcessArchitecture == Architecture.X64)
            Check($"{name}: the file in docs/showcase is the one the code makes", committed.AsSpan().SequenceEqual(pdf), Update);
    }

    // The first page as the gallery shows it. Everything on it is drawn: a document of Arkki's own has nothing to report.
    private static byte[] Picture(byte[] pdf, ShowcaseItem item)
    {
        PdfPageImage page = PdfReader.Open(pdf, item.Password ?? "").RenderPage(0, new PdfRenderOptions { Width = 720 });
        Check($"showcase {item.Name}: all of its first page is drawn", page.IsComplete, string.Join("; ", page.Issues));
        return page.ToJpeg(82);
    }

    // What the pages say and where: the texts, and the boxes of fields and links, to a tenth of a point.
    private static string Says(PdfReader reader) => string.Join("\f", Enumerable.Range(0, reader.PageCount).Select(i => $"{reader.GetPageSize(i)}\n{reader.ExtractText(i)}\n"
        + string.Join("\n", reader.ExtractTextRuns(i).Select(r => FormattableString.Invariant($"{r.X:0.0} {r.Y:0.0}")))
        + string.Join("\n", reader.GetAnnotations(i).Select(a => FormattableString.Invariant($"{a.Bounds.X:0.0} {a.Bounds.Y:0.0} {a.Bounds.Width:0.0} {a.Bounds.Height:0.0}")))));

    private static byte[] LabReportFile() => ShowcaseCatalog.Items.Single(i => i.Password is not null).Build();

    private static void Redacted()
    {
        byte[] plain = ShowcaseCatalog.Items.Single(i => i.Name == "lab-report").Build(), redacted = ShowcaseCatalog.Items.Single(i => i.Name == "lab-report-redacted").Build();
        foreach (string secret in new[] { "Nieminen", "131052", "Koivukuja" })
        {
            Check($"the laboratory report has \"{secret}\"", PdfReader.Open(plain).ExtractText(0).Contains(secret, StringComparison.Ordinal));
            Check($"the redacted one has no \"{secret}\"", !PdfReader.Open(redacted).ExtractText(0).Contains(secret, StringComparison.Ordinal));
            if (External.PopplerText(redacted) is { } text) Check($"poppler finds no \"{secret}\" either", !text.Contains(secret, StringComparison.Ordinal));
        }
        if (External.DecodeBarcodes(plain, 300) is { } before) Check("the bar code of the sample can be read", before.Count == 1);
        if (External.DecodeBarcodes(redacted, 300) is { } after) Equal("the bar code of the sample is gone", 0, after.Count);
    }

    private static void Lists()
    {
        Check("every file of the showcase is in the catalog", !Directory.Exists(Folder) || Directory.EnumerateFiles(Folder, "*.pdf").All(f => ShowcaseCatalog.Items.Any(i => i.Name == Path.GetFileNameWithoutExtension(f))), Update);
        foreach (ShowcaseItem i in ShowcaseCatalog.Items) Check($"showcase {i.Name}: its code is where the gallery says", File.Exists(Path.Combine(TestData.Root, "samples", "Arkki.Samples.Showcase", i.Source)));
        string page = Text(PagePath);
        Check("site/gallery.html lists the catalog", Gallery.Html(page) == page, Update);
        Check("docs/showcase/README.md lists the catalog", Gallery.Markdown() == Text(Path.Combine(Folder, "README.md")), Update);
    }

    private static string Text(string path) => File.Exists(path) ? File.ReadAllText(path).ReplaceLineEndings("\n") : "";

    /// <summary>Writes what has changed. A signed file is new each time, so it is only written when it says something else.</summary>
    public static void Write()
    {
        Directory.CreateDirectory(Path.Combine(Folder, "preview"));
        foreach (ShowcaseItem item in ShowcaseCatalog.Items)
        {
            string path = Path.Combine(Folder, item.Name + ".pdf"), picture = Path.Combine(Folder, "preview", item.Name + ".jpg");
            byte[] pdf = item.Build();
            string password = item.Password ?? "";
            bool same = File.Exists(path) && (File.ReadAllBytes(path) is var old && old.AsSpan().SequenceEqual(pdf) || !item.Reproducible && Says(PdfReader.Open(old, password)) == Says(PdfReader.Open(pdf, password)));
            if (!same) File.WriteAllBytes(path, pdf);
            byte[] drawn = Picture(File.ReadAllBytes(path), item);
            if (same && File.Exists(picture) && File.ReadAllBytes(picture).AsSpan().SequenceEqual(drawn)) continue;
            File.WriteAllBytes(picture, drawn);
            Console.WriteLine($"{item.Name}: {pdf.Length / 1024} kB, its picture {drawn.Length / 1024} kB");
        }
        File.WriteAllText(PagePath, Gallery.Html(Text(PagePath)));
        File.WriteAllText(Path.Combine(Folder, "README.md"), Gallery.Markdown());
    }
}
