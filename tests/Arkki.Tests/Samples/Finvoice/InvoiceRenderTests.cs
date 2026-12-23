using System.Text;
using Arkki.Samples.Finvoice;
using Arkki.Pdf;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>The invoice renderer end to end: valid, deterministic, thread-safe output.</summary>
internal static class InvoiceRenderTests
{
    public static void Run(bool validate = false)
    {
        FinvoiceInvoice inv = TestData.LoadInvoice();
        var theme = new InvoiceTheme
        {
            RegularFont = TestData.Regular, BoldFont = TestData.Bold,
            Logo = PdfImage.Load(File.ReadAllBytes(TestData.LogoPath)),
            CreationDate = new DateTimeOffset(2026, 11, 23, 12, 0, 0, TimeSpan.FromHours(2)),
        };
        PdfDocument doc = FinvoiceRenderer.Render(inv, theme);
        byte[] pdf = doc.ToArray();
        Check("pdf header", pdf.AsSpan(0, 8).SequenceEqual("%PDF-1.7"u8));
        Check("pdf trailer", Encoding.Latin1.GetString(pdf, pdf.Length - 6, 6) == "%%EOF\n");
        Check("invoice is multi-page", doc.Pages.Count >= 2, doc.Pages.Count.ToString());
        Check("output is deterministic", pdf.AsSpan().SequenceEqual(FinvoiceRenderer.RenderToArray(inv, theme)));
        Check("subset keeps the file small", pdf.Length < 150_000, pdf.Length + " bytes");

        // Parallel rendering shares the parsed fonts and must give identical bytes on every thread.
        var results = new byte[16][];
        Parallel.For(0, results.Length, i => results[i] = FinvoiceRenderer.RenderToArray(inv, theme));
        Check("parallel renders are identical", results.All(r => r.AsSpan().SequenceEqual(pdf)));
        Accessible(inv, validate);
    }

    /// <summary>The invoice for a screen reader: PDF/UA-1 with PDF/A-2a and 3a, its credit transfer form tagged by hand.</summary>
    private static void Accessible(FinvoiceInvoice inv, bool validate)
    {
        foreach (PdfAProfile profile in (PdfAProfile[])[PdfAProfile.A2a, PdfAProfile.A3a])
        {
            byte[] pdf = FinvoiceRenderer.RenderToArray(inv, new InvoiceTheme
            {
                RegularFont = TestData.Regular, BoldFont = TestData.Bold, Logo = PdfImage.Load(File.ReadAllBytes(TestData.LogoPath)),
                CreationDate = TestData.Date, Accessible = true, PdfA = profile,
            });
            var dump = new StructureDump(pdf);
            Equal("accessible invoice: the structure and the pages agree", "", string.Join("; ", dump.Problems));
            Check("accessible invoice: opens with the sender and the title", dump.Text.StartsWith("Figure''[Alt Esimerkki Konepaja Oy] H1'LASKU' P'Nro ", StringComparison.Ordinal), dump.Text);
            Check("accessible invoice: the details are a table with row headings", dump.Text.Contains("TR(TH(P'Eräpäivä')[Scope Row] TD(P'"), dump.Text);
            string form = dump.Text[dump.Text.IndexOf("Sect(", StringComparison.Ordinal)..];
            Check("accessible invoice: the credit transfer form is read field by field", form.StartsWith("Sect(H2'TILISIIRTO. GIRERING' P'Saajan tilinumero Mottagarens kontonummer IBAN FI", StringComparison.Ordinal)
                && form.Contains("P'Viitenumero Ref. nr ") && form.Contains("P'Euro ") && form.Contains("Figure''[Alt Pankkiviivakoodi. Streckkod.]") && form.Contains("Figure''[Alt Maksun QR-koodi. QR-kod för betalningen.]"), form);
            External.QpdfClean("accessible invoice " + profile, pdf);
            if (!validate) continue;
            PdfA3bTests.Validate("accessible invoice", pdf, "ua1");
            PdfA3bTests.Validate("accessible invoice", pdf, profile == PdfAProfile.A2a ? "2a" : "3a");
        }
    }
}
