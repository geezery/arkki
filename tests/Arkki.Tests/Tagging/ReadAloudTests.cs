using Arkki.Pdf;
using Arkki.Pdf.Internal;
using Arkki.Pdf.Invoicing;
using Arkki.Pdf.Layout;
using Arkki.Pdf.Reading;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>
/// What a screen reader is given beyond what a validator checks: the state of a box that is no longer a field, and an
/// invoice whose buyer is one block and whose rows are headed by what was sold.
/// </summary>
internal static class ReadAloudTests
{
    public static void Run()
    {
        FlattenedBoxes();
        Invoice();
    }

    private static IEnumerable<PdfDict> Of(StructureDump d, string type) => d.Elements.Where(e => e.Get("S") is PdfName { Encoded: var s } && s == type);

    private static string? Text(StructureDump d, PdfDict element, string key) => d.Reader.Resolve(element.Get(key)) is PdfString s ? PdfSerializer.DecodeText(s.Bytes) : null;

    private static void FlattenedBoxes()
    {
        PdfDocument doc = TaggedPdfTests.New(out TextStyle body);
        new FlowDocument
        {
            Content = new Column(
                new CheckBoxField("yes", true) { Label = new TextBlock("Accepted", body), Description = "Accepted" },
                new CheckBoxField("no") { Label = new TextBlock("Wants a copy", body), Description = "Wants a copy" },
                new TextField("name", "Ada") { Label = new TextBlock("Name", body), Description = "Name" }),
        }.RenderTo(doc);
        PdfDocument flat = PdfDocument.Open(doc.ToArray());
        flat.Form.Flatten();
        var d = new StructureDump(flat.ToArray());
        // A box that is no longer a field is a tick or nothing: the element says which, in a character every reader knows.
        Equal("flattened: a ticked box, an empty one, and a text that reads itself", "\u2611|\u2610|", string.Join('|', Of(d, "Form").Select(f => Text(d, f, "ActualText"))));
    }

    private static void Invoice()
    {
        var options = new InvoicePdfOptions { Font = TestData.Regular, BoldFont = TestData.Bold, Accessible = true };
        var d = new StructureDump(InvoicePdf.Render(Invoices.Full(), options).ToArray());
        string text = d.Reader.ExtractText(0);
        Check("invoice: the test knows the buyer", text.Contains("Mallitilaaja Oy Ab") && text.Contains("Satamakatu 4 B 17"), text);
        // The buyer's name and address are one paragraph, as they are one thing; before, each line was its own.
        Check("invoice: the buyer is one block", d.Text.Contains("Mallitilaaja Oy Ab Satamakatu 4 B 17", StringComparison.Ordinal), d.Text);
        // Each row of the invoice is named by what was sold.
        Check("invoice: a row is headed by its product", d.Text.Contains($"TH(P'{Invoices.Full().Lines[0].Name}'", StringComparison.Ordinal), d.Text);
    }
}
