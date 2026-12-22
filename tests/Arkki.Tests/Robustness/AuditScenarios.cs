using System.Diagnostics;
using Arkki.Pdf;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;
using Arkki.Pdf.Signing;
using Arkki.Samples.Finvoice;

namespace Arkki.Tests;

/// <summary>
/// The six fixed scenarios of the 1.2.2 audit plan, measured before the first change and after the last: the median time
/// of several runs and the bytes one run allocates. <c>dotnet run -c Release --project tests/Arkki.Tests -- --scenarios</c>
/// prints them; the audit compares the two prints (no scenario more than 5 % slower, none allocating more).
/// </summary>
internal static class AuditScenarios
{
    public static void Print(int runs = 15)
    {
        var pki = new TestPki();
        byte[] signedInput = Invoice();
        byte[] largest = File.ReadAllBytes(Path.Combine(TestData.Root, "tests", "Arkki.Tests", "Data", "Pdf", "uncompressed.pdf"));
        byte[] one = Invoice();
        (string Name, Action Run)[] scenarios =
        [
            ("the Finvoice sample invoice, rendered", () => Invoice()),
            ("a table of 1 000 rows with groups and a repeated header", GroupedTable),
            ("a template bound to data and rendered", Template),
            ("the largest sample file opened and its text extracted", () => { PdfReader r = PdfReader.Open(largest); for (int p = 0; p < r.PageCount; p++) r.ExtractText(p); }),
            ("a hundred copies of a file merged", () => PdfDocument.Merge(Enumerable.Repeat(one, 100)).ToArray()),
            ("a file signed and verified", () => PdfSignatureVerifier.Verify(PdfSigner.Sign(signedInput, pki.Signer, new PdfSignatureOptions { SigningTime = TestData.Date }))),
        ];
        Console.WriteLine($"{"scenario",-58} {"median ms",10} {"allocated KB",13}");
        foreach (var (name, run) in scenarios)
        {
            run(); run();
            var times = new List<double>();
            long allocated = 0;
            for (int i = 0; i < runs; i++)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                var watch = Stopwatch.StartNew();
                run();
                times.Add(watch.Elapsed.TotalMilliseconds);
                allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            }
            times.Sort();
            Console.WriteLine($"{name,-58} {times[runs / 2],10:0.00} {allocated / 1024.0,13:0}");
        }
    }

    private static byte[] Invoice()
    {
        var theme = new InvoiceTheme
        {
            RegularFont = TestData.Regular, BoldFont = TestData.Bold, Logo = PdfImage.Load(File.ReadAllBytes(TestData.LogoPath)),
        };
        PdfDocument doc = FinvoiceRenderer.Render(TestData.LoadInvoice(), theme);
        doc.Info.CreationDate = TestData.Date;
        return doc.ToArray();
    }

    private static void GroupedTable()
    {
        var doc = new PdfDocument { Info = { CreationDate = TestData.Date } };
        var body = new TextStyle(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)), 9);
        var t = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Mm(30), HAlign.Right)]);
        t.SetHeader(body with { Bold = true }, "Item", "Amount");
        for (int g = 0; g < 50; g++)
        {
            t.AddGroup(body, $"Group {g}", $"Group {g} (continued)");
            for (int i = 0; i < 20; i++) t.AddRow(body, $"Line {g}.{i}", "12,50");
            t.EndGroup(body, "Subtotal", "250,00");
        }
        new FlowDocument { Content = t }.RenderTo(doc);
        doc.ToArray();
    }

    private static void Template()
    {
        var doc = new PdfDocument { Info = { CreationDate = TestData.Date } };
        TemplateResources resources = TemplateSamples.Resources(new FontFamily(doc.AddFont(TestData.Regular), doc.AddFont(TestData.Bold)));
        DocumentTemplate.Parse(TemplateSamples.Invoice).Bind(resources, TemplateSamples.InvoiceData(lines: 40)).RenderTo(doc);
        doc.ToArray();
    }
}
