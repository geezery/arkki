using System.Text;
using System.Xml.Linq;
using Arkki.Pdf.Invoicing;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>
/// The five profiles of Factur-X and ZUGFeRD: what each says it follows, what of an invoice it carries and what it leaves out, and
/// that what was written is read as the same profile. The schemas and the published checks of every profile are asked by Mustang in
/// the job that has it (<see cref="InvoicePdfTests"/>).
/// </summary>
internal static class FacturXProfileTests
{
    private static readonly (InvoiceFormat Format, string Follows, string Name)[] Profiles =
    [
        (InvoiceFormat.FacturXMinimum, "urn:factur-x.eu:1p0:minimum", "MINIMUM"), (InvoiceFormat.FacturXBasicWl, "urn:factur-x.eu:1p0:basicwl", "BASIC WL"),
        (InvoiceFormat.FacturXBasic, "urn:cen.eu:en16931:2017#compliant#urn:factur-x.eu:1p0:basic", "BASIC"), (InvoiceFormat.FacturX, "urn:cen.eu:en16931:2017", "EN 16931"),
        (InvoiceFormat.FacturXExtended, "urn:cen.eu:en16931:2017#conformant#urn:factur-x.eu:1p0:extended", "EXTENDED"),
    ];

    public static void Run()
    {
        Written();
        LeftOut();
        Extended();
        Rules();
    }

    private static XElement Xml(Invoice invoice, InvoiceFormat format) => XElement.Parse(Encoding.UTF8.GetString(InvoiceXml.Write(invoice, format)));
    private static int Times(XElement xml, string name) => xml.Descendants().Count(e => e.Name.LocalName == name);
    private static string Children(XElement xml, string name) => string.Join(' ', xml.Descendants().First(e => e.Name.LocalName == name).Elements().Select(e => e.Name.LocalName));
    private static string Found(Invoice invoice, InvoiceFormat format) => string.Join(' ', InvoiceXml.Check(invoice, format).Select(i => (i.IsError ? "" : "w:") + i.Rule));

    private static void Written()
    {
        foreach ((InvoiceFormat format, string follows, string name) in Profiles)
        {
            byte[] bytes = InvoiceXml.Write(Invoices.For(format), format);
            XElement xml = XElement.Parse(Encoding.UTF8.GetString(bytes));
            Equal($"{name}: what it follows", follows, xml.Descendants().First(e => e.Name.LocalName == "GuidelineSpecifiedDocumentContextParameter").Value);
            InvoiceMessage read = InvoiceXml.Read(bytes);
            Equal($"{name}: is read as the same profile", (format, follows), (read.Format!.Value, read.Specification));
            Equal($"{name}: nothing is left unread", "", string.Join(", ", read.NotRead));
            Equal($"{name}: the read invoice has nothing wrong", "", string.Join("; ", InvoiceXml.Check(read.Invoice, format)));
            Check($"{name}: the same bytes when written again", InvoiceXml.Write(read.Invoice, format).AsSpan().SequenceEqual(bytes));
            bool lines = format is not (InvoiceFormat.FacturXMinimum or InvoiceFormat.FacturXBasicWl), whole = format is InvoiceFormat.FacturX or InvoiceFormat.FacturXExtended, least = format == InvoiceFormat.FacturXMinimum;
            Equal($"{name}: the lines", lines ? 3 : 0, read.Invoice.Lines.Count);
            Equal($"{name}: the sums are the invoice's own", (332.93m, 82.50m, 415.43m, format is InvoiceFormat.FacturXBasic or InvoiceFormat.FacturXBasicWl ? 315.43m : 315.45m),
                (read.Invoice.Totals!.Net, read.Invoice.Totals.Vat, read.Invoice.Totals.Gross, read.Invoice.Totals.Payable));
            // What the smallest profile has of an invoice: who, how much, and the references a buyer books it by.
            Equal($"{name}: the buyer and the references", ("Mallitilaaja Oy Ab", "Kust. 4711", "PO-88", "FI12345671"), (read.Invoice.Buyer.Name, read.Invoice.BuyerReference, read.Invoice.OrderReference, read.Invoice.Seller.VatNumber));
            Equal($"{name}: the town, the due date, the account and what is paid", least ? (null, null, 0, 0m) : ("Tampere", new DateOnly(2026, 12, 23), 2, 100m),
                (read.Invoice.Seller.Address.Town, read.Invoice.DueDate, read.Invoice.Accounts.Count, read.Invoice.Prepaid));
            Equal($"{name}: the contact, the attachment and the name of an item's description", whole ? ("Maija Mallikas", 1, "CNC-sorvaus") : (null, 0, null),
                (read.Invoice.Seller.Contact.Name, read.Invoice.Attachments.Count, read.Invoice.Lines.FirstOrDefault()?.Description));
        }
        foreach ((InvoiceFormat format, _, string name) in Profiles)
        {
            InvoiceMessage credit = InvoiceXml.Read(InvoiceXml.Write(Invoices.For(format, InvoiceType.CreditNote), format));
            Equal($"{name}: a credit note keeps its type and its sums, positive", (InvoiceType.CreditNote, format, 332.93m, 415.43m), (credit.Invoice.Type, credit.Format!.Value, credit.Invoice.Totals!.Net, credit.Invoice.Totals.Gross));
        }
        XElement minimum = Xml(Invoices.Full(), InvoiceFormat.FacturXMinimum);
        Equal("MINIMUM: the seller", "Name SpecifiedLegalOrganization PostalTradeAddress SpecifiedTaxRegistration SpecifiedTaxRegistration", Children(minimum, "SellerTradeParty"));
        Equal("MINIMUM: of an address only the country", "CountryID", Children(minimum, "PostalTradeAddress"));
        Equal("MINIMUM: the settlement", "InvoiceCurrencyCode SpecifiedTradeSettlementHeaderMonetarySummation", Children(minimum, "ApplicableHeaderTradeSettlement"));
        Equal("MINIMUM: the sums", "TaxBasisTotalAmount TaxTotalAmount GrandTotalAmount DuePayableAmount", Children(minimum, "SpecifiedTradeSettlementHeaderMonetarySummation"));
        XElement wl = Xml(Invoices.For(InvoiceFormat.FacturXBasicWl), InvoiceFormat.FacturXBasicWl), basic = Xml(Invoices.For(InvoiceFormat.FacturXBasic), InvoiceFormat.FacturXBasic);
        Equal("BASIC WL is BASIC without its lines", (0, 3, true), (Times(wl, "IncludedSupplyChainTradeLineItem"), Times(basic, "IncludedSupplyChainTradeLineItem"),
            Children(wl, "ApplicableHeaderTradeSettlement") == Children(basic, "ApplicableHeaderTradeSettlement")));
        Equal("BASIC: a line has its number, name, price, quantity, tax, discounts and sum", "AssociatedDocumentLineDocument SpecifiedTradeProduct SpecifiedLineTradeAgreement SpecifiedLineTradeDelivery SpecifiedLineTradeSettlement",
            Children(basic, "IncludedSupplyChainTradeLineItem"));
        Equal("BASIC: of an item the number of the trade and the name", "GlobalID Name", Children(basic, "SpecifiedTradeProduct"));
    }

    private static void LeftOut()
    {
        string Told(InvoiceFormat format) => InvoiceXml.Check(Invoices.For(format), format).Single().ToString();
        Equal("BASIC says what it leaves out", "warning ARKKI-PROFILE: The profile BASIC of Factur-X has no place for the item numbers and descriptions of the lines, the lines of the order, the seller's legal information, the contacts, "
            + "the number of the seller's order, the attachments, the project, the holder of the account, the BIC of the bank, the date the tax falls due, so the message is without them.", Told(InvoiceFormat.FacturXBasic));
        Check("BASIC WL leaves out the lines too", Told(InvoiceFormat.FacturXBasicWl).Contains(", the lines, ") && !Told(InvoiceFormat.FacturXBasicWl).Contains("the addresses"), Told(InvoiceFormat.FacturXBasicWl));
        Check("MINIMUM leaves out most of an invoice", new[] { "the notes", "the lines", "the addresses", "the way to pay", "the breakdown of the tax", "the terms of payment and the due date", "what is paid already" }
            .All(Told(InvoiceFormat.FacturXMinimum).Contains), Told(InvoiceFormat.FacturXMinimum));
        // An invoice that has nothing the profile is without is not warned about.
        Invoice small = Invoices.German();
        small.Seller.Contact = new();
        Equal("a small invoice fits BASIC whole", "", Found(small, InvoiceFormat.FacturXBasic));
        Invoice one = Invoices.German();
        (one.Seller.Contact, one.ProjectReference) = (new(), "P-1");
        Equal("one thing left out is told as one", "warning ARKKI-PROFILE: The profile BASIC of Factur-X has no place for the project, so the message is without it.", string.Join("; ", InvoiceXml.Check(one, InvoiceFormat.FacturXBasic)));
    }

    private static void Extended()
    {
        Invoice late = Invoices.Full();
        late.LateInterestPercent = 8;
        XElement extended = Xml(late, InvoiceFormat.FacturXExtended);
        Equal("EXTENDED: the interest on late payment", ("8", 8m), (extended.Descendants().Single(e => e.Name.LocalName == "ApplicableTradePaymentPenaltyTerms").Value,
            InvoiceXml.Read(InvoiceXml.Write(late, InvoiceFormat.FacturXExtended)).Invoice.LateInterestPercent!.Value));
        Equal("the other profiles have no place for it", 0, Profiles.Where(p => p.Format != InvoiceFormat.FacturXExtended).Sum(p => Times(Xml(Change(Invoices.For(p.Format), v => v.LateInterestPercent = 8), p.Format), "ApplicableTradePaymentPenaltyTerms")));
        late.PaymentTerms = null;
        Equal("so they say that it is not told", ("", "w:ARKKI-LATE-INTEREST"), (Found(late, InvoiceFormat.FacturXExtended), Found(late, InvoiceFormat.FacturX)));
        // EXTENDED wants the reason for no tax on every line and discount it concerns, and the others want it only where the tax is broken down.
        Invoice reverse = Invoices.German(VatCategory.ReverseCharge, 0);
        reverse.Allowances.Add(new() { Amount = 10, Reason = "Rabatt", VatCategory = VatCategory.ReverseCharge, VatRate = 0 });
        Equal("EXTENDED: the reason for no tax on the line, the discount and the breakdown", (3, 3, 1, 1), (Times(Xml(reverse, InvoiceFormat.FacturXExtended), "ExemptionReasonCode"), Times(Xml(reverse, InvoiceFormat.FacturXExtended), "ExemptionReason"),
            Times(Xml(reverse, InvoiceFormat.FacturX), "ExemptionReasonCode"), Times(Xml(reverse, InvoiceFormat.FacturXBasic), "ExemptionReasonCode")));
        Invoice exempt = InvoicePdfTests.OfKind(VatCategory.Exempt);
        InvoiceMessage back = InvoiceXml.Read(InvoiceXml.Write(exempt, InvoiceFormat.FacturXExtended));
        Equal("and a reason of the sender's own is read as one reason, though it is said twice", ("", 1, "VATEX-EU-132", "Steuerfrei nach § 4 UStG"),
            (string.Join(", ", back.NotRead), back.Invoice.VatExemptions.Count, back.Invoice.VatExemptions[0].Code, back.Invoice.VatExemptions[0].Reason));
    }

    private static Invoice Change(Invoice invoice, Action<Invoice> change)
    {
        change(invoice);
        return invoice;
    }

    private static void Rules()
    {
        // BASIC and BASIC WL check the amount to pay against the total and what is paid, and have no place for a rounding between them.
        Equal("a rounding does not fit BASIC or BASIC WL", ("ARKKI-PROFILE w:ARKKI-PROFILE", "ARKKI-PROFILE w:ARKKI-PROFILE", "w:ARKKI-PROFILE", "", ""), (Found(Invoices.Full(), InvoiceFormat.FacturXBasic), Found(Invoices.Full(), InvoiceFormat.FacturXBasicWl),
            Found(Invoices.Full(), InvoiceFormat.FacturXMinimum), Found(Invoices.Full(), InvoiceFormat.FacturX), Found(Invoices.Full(), InvoiceFormat.FacturXExtended)));
        Check("and the invoice is not written so", InvoiceXml.Check(Invoices.Full(), InvoiceFormat.FacturXBasic).First(i => i.IsError).Message.EndsWith("Use the profile EN 16931.", StringComparison.Ordinal));
        Throws<InvalidOperationException>("a rounding in BASIC is refused", () => InvoiceXml.Write(Invoices.Full(), InvoiceFormat.FacturXBasic));
        // The published checks of Factur-X take one described attachment and one file inside the message; those of XRechnung and Peppol take more.
        Invoice files = Invoices.Full();
        files.Attachments.Add(new("A", "Liite A") { FileName = "a.csv", MediaType = "text/csv", Content = "a\n"u8.ToArray() });
        files.Attachments.Add(new("B") { FileName = "b.csv", MediaType = "text/csv", Content = "b\n"u8.ToArray() });
        Equal("more attachments than Factur-X should have", ("w:CII-SR-475 w:CII-SR-476", "w:CII-SR-475 w:CII-SR-476", "", ""),
            (Found(files, InvoiceFormat.FacturX), Found(files, InvoiceFormat.FacturXExtended), Found(files, InvoiceFormat.XRechnungCii), Found(files, InvoiceFormat.PeppolBis)));
        // An invoice read from a profile without lines has none, and is right so in that profile only.
        Invoice lineless = InvoiceXml.Read(InvoiceXml.Write(Invoices.For(InvoiceFormat.FacturXBasicWl), InvoiceFormat.FacturXBasicWl)).Invoice;
        Equal("an invoice without lines", ("", "BR-16"), (Found(lineless, InvoiceFormat.FacturXBasicWl), string.Join(' ', InvoiceXml.Check(lineless, InvoiceFormat.FacturX).Where(i => i.IsError).Select(i => i.Rule).Distinct().Take(1))));
        lineless.Totals = lineless.Totals! with { Payable = 1 };
        Equal("its sums are still held against each other", "BR-CO-16", Found(lineless, InvoiceFormat.FacturXBasicWl));
        Invoice least = InvoiceXml.Read(InvoiceXml.Write(Invoices.Full(), InvoiceFormat.FacturXMinimum)).Invoice;
        least.Totals = least.Totals! with { Gross = 1 };
        Equal("MINIMUM: the total is the net and the tax", "BR-CO-15", Found(least, InvoiceFormat.FacturXMinimum));
    }
}
