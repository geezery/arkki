using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using Arkki.Pdf.Invoicing;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>
/// An invoice on its way from one format to another through the model: what the second message says is what the first one said,
/// and what the second format has no place for is told by a finding, or is one of the few members whose documentation says which
/// formats carry them. Nothing else may be gone.
/// </summary>
internal static partial class InvoiceConversionTests
{
    private static readonly InvoiceFormat[] Formats = Enum.GetValues<InvoiceFormat>();

    /// <summary>The findings that tell of something left out, each with the members it speaks for.</summary>
    private static readonly (string Rule, Func<string, bool> Covers)[] Told =
    [
        ("ARKKI-FINVOICE-ADDRESS", p => p.EndsWith(".ElectronicAddress", StringComparison.Ordinal)), ("ARKKI-FINVOICE-ATTACHMENT", p => p.StartsWith("Attachments", StringComparison.Ordinal)),
        ("ARKKI-FINVOICE-ACCOUNT-BIC", p => p.StartsWith("Accounts", StringComparison.Ordinal)), ("ARKKI-LATE-INTEREST", p => p == "LateInterestPercent"), ("ARKKI-EXEMPTION", p => p.StartsWith("VatExemptions", StringComparison.Ordinal)),
    ];

    [GeneratedRegex(@"\[\d+\]")]
    private static partial Regex Indexes();

    public static void Run()
    {
        Matrix();
        Members();
    }

    private static Invoice Read(Invoice invoice, InvoiceFormat format) => InvoiceXml.Read(InvoiceXml.Write(invoice, format)).Invoice;

    /// <summary>The members that two invoices have different values in, as paths.</summary>
    internal static List<string> Differences(object? a, object? b, string path = "")
    {
        if (a is null || b is null) return a is null && b is null ? [] : [path];
        if (a is string or decimal or DateOnly or bool or Enum) return a.Equals(b) ? [] : [path];
        if (a is byte[] bytes) return bytes.AsSpan().SequenceEqual((byte[])b) ? [] : [path];
        if (a is IList list)
        {
            var other = (IList)b;
            if (list.Count != other.Count) return [path];
            return [.. Enumerable.Range(0, list.Count).SelectMany(i => Differences(list[i], other[i], $"{path}[{i.ToString(CultureInfo.InvariantCulture)}]"))];
        }
        return [.. a.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance).SelectMany(p => Differences(p.GetValue(a), p.GetValue(b), path.Length == 0 ? p.Name : path + "." + p.Name))];
    }

    /// <summary>What went missing between two invoices without a finding that says so, with the indexes taken out of the paths.</summary>
    private static IEnumerable<string> Silent(Invoice before, Invoice after, IReadOnlyList<InvoiceIssue> issues) =>
        Differences(before, after).Where(path => !Told.Any(t => t.Covers(path) && issues.Any(i => i.Rule == t.Rule))).Select(path => Indexes().Replace(path, "[]")).Distinct();

    /// <summary>Every kind of invoice the tests have, from each format to each other one.</summary>
    private static void Matrix()
    {
        var kinds = new List<(string Name, Func<Invoice> Make)>
        {
            ("an invoice", () => Invoices.Full()), ("a credit note", () => Invoices.Full(InvoiceType.CreditNote)), ("a German invoice", () => Invoices.German()), ("three rates with discounts and charges", InvoiceSumsTests.Mixed),
            ("a Finvoice of another sender", () => InvoiceXml.Read(File.ReadAllBytes(Path.Combine(TestData.Root, "samples", "data", "finvoice-sample.xml"))).Invoice),
        };
        foreach (VatCategory category in Enum.GetValues<VatCategory>()) kinds.Add(($"an invoice of the kind {category}", () => InvoicePdfTests.OfKind(category)));
        var gone = new SortedSet<string>(StringComparer.Ordinal);
        int converted = 0;
        foreach ((string name, Func<Invoice> make) in kinds)
            foreach (InvoiceFormat from in Formats)
            {
                Invoice first = Read(make(), from);
                foreach (InvoiceFormat to in Formats)
                {
                    IReadOnlyList<InvoiceIssue> issues = InvoiceRulesTests.Issues(first, to);
                    if (issues.Any(i => i.IsError))
                    {
                        // Finvoice has the electronic addresses only with operators, and said so when it left them out; Peppol and XRechnung do not go without.
                        Equal($"{name}, {from} to {to}: refused only for what {from} could not carry", (InvoiceFormat.Finvoice, "PEPPOL-EN16931-R010 PEPPOL-EN16931-R020"), (from, string.Join(' ', issues.Where(i => i.IsError).Select(i => i.Rule))));
                        continue;
                    }
                    Invoice second = Read(first, to);
                    converted++;
                    Equal($"{name}, {from} to {to}: the sums", InvoiceXmlTests.Dump(first.Totals), InvoiceXmlTests.Dump(second.Totals));
                    Equal($"{name}, {from} to {to}: the rows", string.Join(' ', first.Lines.Select(l => InvoiceXmlTests.Dump(l, "UnitText"))), string.Join(' ', second.Lines.Select(l => InvoiceXmlTests.Dump(l, "UnitText"))));
                    gone.UnionWith(Silent(first, second, issues));
                    Equal($"{name}, {from} to {to}: the result is right", "", string.Join("; ", InvoiceRulesTests.Issues(second, to).Where(i => i.IsError)));
                    Equal($"{name}, {from} to {to}: and back in {from} it is the first message's invoice", "",
                        from == to || InvoiceXml.Check(second, from).Any(i => i.IsError) ? "" : string.Join(' ', Silent(first, Read(second, from), [.. issues, .. InvoiceXml.Check(second, from)]).Where(p => !p.EndsWith("Operator", StringComparison.Ordinal) && !p.EndsWith("UnitText", StringComparison.Ordinal))));
                }
            }
        Check("the conversions were made", converted > 300, converted.ToString(CultureInfo.InvariantCulture));
        // The operators belong to the network of Finvoice, and the unit in words is written there and made from the code when read.
        Equal("what goes without a word between the formats", "Buyer.Operator Lines[].UnitText Seller.Operator", string.Join(' ', gone));
    }

    /// <summary>
    /// The members that not every format has a place for, one at a time on an invoice that all formats carry whole. Each is either told
    /// by a finding, refused, or in the short list of those whose documentation says where they are sent.
    /// </summary>
    private static void Members()
    {
        (string Name, Action<Invoice> Change)[] changes =
        [
            ("the buyer's tax registration", v => v.Buyer.TaxRegistration = "12/345/67890"), ("the buyer's legal information", v => v.Buyer.LegalInformation = "Sitz Hamburg"),
            ("three lines and a region in the addresses", v => (v.DeliveryAddress!.Street2, v.DeliveryAddress.Street3, v.DeliveryAddress.Region, v.Buyer.Address.Street2, v.Buyer.Address.Street3, v.Buyer.Address.Region) = ("B-rappu", "PL 9", "Keski-Suomi", "2. krs", "PL 7", "Keski-Suomi")),
            ("a way to pay of one's own", v => v.PaymentMeans = "42"), ("an account without a BIC after the first", v => v.Accounts[1] = new("FI79 4405 2020 0360 82")), ("a first account without a BIC", v => v.Accounts[0] = new("FI21 1234 5600 0007 85")),
            ("a second account with a holder", v => v.Accounts[1] = v.Accounts[1] with { Name = "Rahoitus Oy" }), ("an account that is no IBAN", v => v.Accounts[0] = new("123-4567", "SE:BANKGIRO")),
            ("an attached file with a link", v => v.Attachments.Add(new("A2", "Tuntilista") { FileName = "a.pdf", MediaType = "application/pdf", Content = [1, 2], Link = "https://konepaja.example/a" })),
            ("an attachment that is only named", v => v.Attachments.Add(new("A4", "Toimitetaan erikseen"))), ("a period with one end", v => (v.Period, v.Lines[0].Period) = (new(new(2026, 11, 1), null), new(null, new(2026, 11, 19)))),
            ("a third earlier invoice", v => v.PrecedingInvoices.Add(new("2026-1003", new(2026, 10, 3)))), ("texts of two lines", v => (v.Notes[0], v.PaymentTerms, v.Lines[0].Note, v.Lines[0].Description) = ("Rivi 1\nRivi 2", "14 pv\nnetto", "A\nB", "C\nD")),
            ("a company number without a list", v => (v.Seller.CompanyId, v.Buyer.CompanyId) = (new("1234567-1"), null)), ("a discount's tax on a line", v => (v.Lines[0].Allowances[0].VatCategory, v.Lines[0].Allowances[0].VatRate) = (VatCategory.Exempt, 3)),
            ("discounts with a code or a reason only", v => (v.Allowances[0].ReasonCode, v.Allowances[1].Reason, v.Lines[0].Allowances[0].Reason) = (null, null, null)),
            ("a charge of a line as a percentage", v => (v.Lines[0].Allowances[1].Percent, v.Lines[0].Allowances[1].BaseAmount) = (1, 500)), ("no dates but the invoice's", v => (v.DeliveryDate, v.TaxPointDate, v.DueDate) = (null, null, null)),
            ("a national reference number", v => v.PaymentReference = "1004 2026 11878"), ("a reason for a rate", v => v.VatExemptions.Add(new(VatCategory.Standard, "Outo", "VATEX-EU-79-C"))),
            ("reverse charge in words of one's own", v => { (v.Lines[2].VatCategory, v.Lines[2].VatRate) = (VatCategory.ReverseCharge, 0); v.VatExemptions.Add(new(VatCategory.ReverseCharge, "Käännetty verovelvollisuus, AVL 8 c §")); }),
            ("two reasons for one exemption", v => { (v.Lines[2].VatCategory, v.Lines[2].VatRate) = (VatCategory.Exempt, 0); v.VatExemptions.AddRange([new(VatCategory.Exempt, null, "VATEX-EU-132"), new(VatCategory.Exempt, "AVL 37 §")]); }),
            ("a unit with a code and no words, and one without a code of ours", v => (v.Lines[1].Unit, v.Lines[1].UnitText, v.Lines[2].Unit, v.Lines[2].UnitText) = ("KGM", null, "XYZ", null)), ("another currency", v => v.Currency = "SEK"),
            ("a prepayment invoice", v => v.Type = InvoiceType.Prepayment), ("a delivery with a name only, and the seller's order only", v => (v.DeliveryAddress, v.OrderReference) = (null, null)),
            ("nothing of a row", v => (v.Lines[1].Quantity, v.Lines[2].UnitPrice) = (0, 0)), ("interest on late payment", v => v.LateInterestPercent = 7.5m), ("a unit in words", v => v.Lines[0].UnitText = "tuntia"),
        ];
        var gone = new SortedSet<string>(StringComparer.Ordinal);
        foreach (InvoiceFormat format in Formats)
            foreach ((string name, Action<Invoice> change) in changes)
            {
                Invoice sent = Invoices.Full();
                change(sent);
                IReadOnlyList<InvoiceIssue> issues = InvoiceRulesTests.Issues(sent, format);
                Equal($"{format}, {name}: nothing wrong", "", string.Join("; ", issues.Where(i => i.IsError)));
                InvoiceMessage read = InvoiceXml.Read(InvoiceXml.Write(sent, format));
                Equal($"{format}, {name}: all of the message is read", "", string.Join(", ", read.NotRead));
                // The reader finds the sums the writer counted, and the numbers of accounts and references without their spaces.
                foreach (InvoiceLine line in sent.Lines) line.NetAmount = line.CalculateNet();
                sent.Totals = sent.CalculateTotals();
                foreach (InvoiceAccount account in sent.Accounts.ToArray()) sent.Accounts[sent.Accounts.IndexOf(account)] = account with { Number = account.Number.Replace(" ", "") };
                sent.PaymentReference = sent.PaymentReference?.Replace(" ", "");
                // Finvoice writes a unit in words for every code, which is no loss.
                if (format == InvoiceFormat.Finvoice) foreach ((InvoiceLine was, InvoiceLine now) in sent.Lines.Zip(read.Invoice.Lines)) was.UnitText ??= now.UnitText;
                gone.UnionWith(Silent(sent, read.Invoice, issues).Select(path => $"{(format == InvoiceFormat.Finvoice ? "Finvoice" : "others")}: {path}"));
                Equal($"{format}, {name}: what was read is right", "", string.Join("; ", InvoiceRulesTests.Issues(read.Invoice, format).Where(i => i.IsError)));
            }
        Equal("what a message leaves out without a word is what the documentation of each member says",
            "Finvoice: Buyer.LegalInformation, Finvoice: Buyer.TaxRegistration, Finvoice: Lines[].Allowances[].VatCategory, Finvoice: Lines[].Allowances[].VatRate, "
            + "others: Buyer.LegalInformation, others: Buyer.Operator, others: Buyer.TaxRegistration, others: Lines[].Allowances[].VatCategory, others: Lines[].Allowances[].VatRate, others: Lines[].UnitText, others: Seller.Operator",
            string.Join(", ", gone));
    }
}
