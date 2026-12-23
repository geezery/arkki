using Arkki.Pdf;
using Arkki.Pdf.Layout;

namespace Arkki.Samples.Showcase;

/// <summary>
/// An expense claim whose table cells are fields. PDF viewers run no calculations here: the totals are read-only fields that
/// the program fills with the rest, and the finished claim is flattened, so that it can no longer be edited and needs no form support to print.
/// </summary>
internal static class ExpenseClaim
{
    private static readonly Color Ink = Color.FromHex("#2A2140"), Violet = Color.FromHex("#5B3FA8"), Pale = Color.FromHex("#F3F0FA"), Line = Color.FromHex("#D9D2EA"), Muted = Color.FromHex("#6D6780");
    private const int Rows = 8;

    private static readonly (string Date, string What, string Kind, decimal Net, decimal Vat)[] Costs =
    [
        ("16 Feb", "Train to Helsinki and back", "Travel", 41.05m, 5.55m), ("16 Feb", "Hotel, two nights", "Lodging", 262.11m, 35.39m), ("16 Feb", "Tram, day tickets", "Travel", 15.86m, 2.14m),
        ("17 Feb", "Dinner with two customers", "Meals", 118.94m, 16.06m), ("18 Feb", "Adapter for the projector", "Equipment", 23.82m, 6.08m),
    ];

    /// <summary>The empty form.</summary>
    public static byte[] Build()
    {
        PdfDocument doc = Typeset.Document("Expense claim", "Vire Consulting");
        doc.Form.FieldFont = Faces.Sans;
        var type = new Typeset(doc);
        var kit = new FormKit(type.Sans, Ink);
        var head = new TextStyle(type.Sans, 8.5, Bold: true, Ink: Color.White);
        var small = new TextStyle(type.Sans, 8, Ink: Muted, LineHeight: 1.4);

        var table = new Table([new TableColumn(Len.Pt(52)), new TableColumn(Len.Star()), new TableColumn(Len.Pt(72)), new TableColumn(Len.Pt(66)), new TableColumn(Len.Pt(58)), new TableColumn(Len.Pt(66)), new TableColumn(Len.Pt(44), HAlign.Center)])
            { CellPaddingX = 3, CellPaddingY = 2.5, VerticalAlign = VAlign.Middle, HeaderBackground = Violet, Stripes = new RowStripes(null, Pale) };
        table.SetHeader(head, "Date", "What it was", "Kind", "Net \u20AC", "VAT \u20AC", "Total \u20AC", "Receipt");
        for (int i = 1; i <= Rows; i++)
        {
            // The header names the column, so a field in a cell has a description and no label.
            Element Cell(string name, string description, bool counted = false) => new TextField($"{name}.{i}") { FontSize = 9, Height = 19, Description = description, ReadOnly = counted };
            table.AddRow(
                Cell("date", $"Date of cost {i}"),
                Cell("what", $"What cost {i} was"),
                new ComboBoxField($"kind.{i}", ["Travel", "Lodging", "Meals", "Equipment", "Other"]) { FontSize = 9, Height = 19, Editable = true, Description = $"Kind of cost {i}" },
                Cell("net", $"Cost {i} without VAT, euros"),
                Cell("vat", $"VAT of cost {i}, euros"),
                Cell("total", $"Cost {i} with VAT, counted for you", counted: true),
                new CheckBoxField($"receipt.{i}") { Align = HAlign.Center, Description = $"Cost {i} has a receipt" });
        }

        new FlowDocument
        {
            Margins = Margins.Mm(16, 16, 16, 12),
            PageBackground = (c, _) => { c.SetFillColor(Violet); c.FillRect(0, 0, 8, c.Page.Height); },
            Footer = p => new TextBlock("Vire Consulting Oy  \u00B7  keep the receipts for six years", small, HAlign.Center),
            Content = new Column(
                new Row { VerticalAlign = VAlign.Bottom }
                    .Add(Len.Star(), new TextBlock("Expense claim", new TextStyle(type.Display, 34, Ink: Violet)) { HeadingLevel = 1 })
                    .Add(Len.Pt(130), kit.Text("Claim number", "number", readOnly: true)),
                new Spacer(14),
                FormKit.Beside(kit.Text("Name", "name"), kit.Text("Cost centre", "centre", maxLength: 6), kit.Text("Account to pay to (IBAN)", "iban")),
                new Spacer(6),
                FormKit.Beside(kit.Text("Purpose of the trip", "purpose"), kit.Text("Period", "period")),
                new Spacer(16), table, new Spacer(10),
                new Row { Spacing = 14, VerticalAlign = VAlign.Top }
                    .Add(Len.Star(), kit.Text("More about the costs", "notes", lines: 5))
                    .Add(Len.Pt(200), new Column(FormKit.Beside(kit.Text("Net \u20AC", "sum.net", readOnly: true), kit.Text("VAT \u20AC", "sum.vat", readOnly: true)), kit.Text("To be paid \u20AC", "sum.total", readOnly: true)) { Spacing = 5 }.Padding(10).Background(Pale, 5)),
                new Spacer(14),
                new Column(kit.Check("I have sent in every receipt", "receipts"), kit.Check("Part of this was paid with the company card", "card")) { Spacing = 5 },
                new Spacer(10),
                FormKit.Beside(kit.Signature("Signature of the claimant", "claimant"), kit.Signature("Accepted by", "manager")),
                new TextBlock("Send the claim within two months of the trip. Meals with customers need the names of the guests.", small) { SpaceBefore = 12 }),
        }.RenderTo(doc);
        return doc.ToArray();
    }

    /// <summary>The claim filled by a program and closed: the values become part of the page.</summary>
    public static byte[] BuildFlat()
    {
        PdfDocument doc = PdfDocument.Open(Build());
        PdfForm form = doc.Form;
        form.FieldFont = Faces.Sans;
        foreach (var (name, value) in new[] { ("number", "2027-0083"), ("name", "Milla Aaltonen"), ("centre", "410"), ("iban", "FI21 1234 5600 0007 85"), ("purpose", "Workshop with Saimaan Telakka"), ("period", "16 to 18 February 2027") })
            form.SetValue(name, value);
        for (int i = 0; i < Costs.Length; i++)
        {
            var (date, what, kind, net, vat) = Costs[i];
            form.SetValue($"date.{i + 1}", date);
            form.SetChecked($"receipt.{i + 1}", true);
            form.SetValue($"what.{i + 1}", what);
            form.SetValue($"kind.{i + 1}", kind);
            form.SetValue($"net.{i + 1}", Typeset.Number(net));
            form.SetValue($"vat.{i + 1}", Typeset.Number(vat));
            form.SetValue($"total.{i + 1}", Typeset.Number(net + vat));
        }
        form.SetValue("sum.net", Typeset.Number(Costs.Sum(c => c.Net)));
        form.SetValue("sum.vat", Typeset.Number(Costs.Sum(c => c.Vat)));
        form.SetValue("sum.total", Typeset.Number(Costs.Sum(c => c.Net + c.Vat)));
        form.SetValue("notes", "Dinner on 17 February: Leena Karvinen and Matti Halonen, about the delivery schedule. The adapter stays with the projector in the Tampere office.");
        if (form.Find("card") is { IsChecked: false } && form["receipts"].Kind == PdfFieldKind.CheckBox) form.SetChecked("receipts", true);
        // The signature fields stay as they are; everything else is now ink.
        form.Flatten([.. form.Fields.Where(f => f.Kind != PdfFieldKind.Signature).Select(f => f.Name).Distinct()]);
        return doc.ToArray();
    }
}
