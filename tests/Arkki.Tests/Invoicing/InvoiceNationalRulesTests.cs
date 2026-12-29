using Arkki.Pdf.Invoicing;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>
/// The rules Peppol has for the sellers of one country, and the German ones under both of their names. Each row changes a right
/// invoice in one way and says what is then found. Every row was also written out and given to the published checks of Peppol BIS
/// Billing 3.1.0, EN 16931 1.3.17 and XRechnung 3.0.2, which found the same; where a row finds nothing, neither did they.
/// </summary>
internal static class InvoiceNationalRulesTests
{
    public static void Run()
    {
        foreach (string country in new[] { "SE", "NO", "DK", "NL", "IT", "GR", "IS", "SK" })
        {
            Equal($"a right invoice within {country} has no issues", "", string.Join("; ", InvoiceXml.Check(Invoices.Domestic(country), InvoiceFormat.PeppolBis)));
            Invoice credit = Invoices.Domestic(country);
            (credit.Type, credit.Number) = (InvoiceType.CreditNote, credit.Number.Replace("|1.1|", "|5.1|"));
            credit.PrecedingInvoices.Add(new("1001", new(2026, 10, 1)));
            // A credit note has its due date with the payment, where the Icelandic rule on the last day to pay does not look.
            if (country == "IS") credit.Attachments.Clear();
            Equal($"nor has a credit note within {country}", "", string.Join("; ", InvoiceXml.Check(credit, InvoiceFormat.PeppolBis)));
            Equal($"an invoice within {country} is read as it was written", Invoices.Domestic(country).Number, InvoiceXml.Read(InvoiceXml.Write(Invoices.Domestic(country), InvoiceFormat.PeppolBis)).Invoice.Number);
        }
        Germany();
        Sweden();
        Norway();
        Denmark();
        Italy();
        Greece();
        Iceland();
        Netherlands();
        Slovakia();
        Shared();
        CheckDigits();
    }

    private static string Found(Invoice invoice, InvoiceFormat format) => string.Join(' ', InvoiceXml.Check(invoice, format).Select(i => (i.IsError ? "" : "warning ") + i.Rule).Distinct());

    /// <summary>Changes a right invoice within a country, and expects exactly these rules of Peppol.</summary>
    private static void Nat(string rules, string country, Action<Invoice> change, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(change))] string what = "")
    {
        Invoice invoice = Invoices.Domestic(country);
        change(invoice);
        Equal($"{country}: {what}", rules, Found(invoice, InvoiceFormat.PeppolBis));
    }

    /// <summary>Changes a right German invoice, and expects these rules as Peppol names them and as XRechnung does.</summary>
    private static void De(string peppol, string xrechnung, Action<Invoice> change, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(change))] string what = "")
    {
        foreach ((InvoiceFormat format, string rules) in new[] { (InvoiceFormat.PeppolBis, peppol), (InvoiceFormat.XRechnungUbl, xrechnung), (InvoiceFormat.XRechnungCii, xrechnung) })
        {
            Invoice invoice = Invoices.German();
            change(invoice);
            Equal($"DE as {format}: {what}", rules, Found(invoice, format));
        }
    }

    /// <summary>The German rules, by their names in Peppol and in XRechnung.</summary>
    private static void Germany()
    {
        De("", "", v => v.PaymentTerms = "Bei Zahlung in 14 Tagen 2 % Skonto\n#SKONTO#TAGE=14#PROZENT=2.00#\n");
        De("", "", v => v.PaymentTerms = "#SKONTO#TAGE=7#PROZENT=2.00#\n#SKONTO#TAGE=14#PROZENT=1.00#BASISBETRAG=50.00#");
        De("DE-R-018", "BR-DE-18", v => v.PaymentTerms = "#SKONTO#TAGE=14#PROZENT=2,00#");
        De("", "", v => v.PaymentTerms = "#SKONTO#TAGE=14#PROZENT=2.00#\nSonst 30 Tage netto");
        De("DE-R-002", "BR-DE-2", v => v.Seller.Contact = new());
        De("DE-R-006 warning DE-R-027", "BR-DE-6 warning BR-DE-27", v => v.Seller.Contact.Phone = null);
        De("warning DE-R-027", "warning BR-DE-27", v => v.Seller.Contact.Phone = "auf Anfrage");
        De("warning DE-R-028", "warning BR-DE-28", v => v.Seller.Contact.Email = "erika@muster");
        De("", "", v => v.Seller.Contact.Email = "e@m.de");
        De("warning DE-R-028", "warning BR-DE-28", v => v.Seller.Contact.Email = "e@@m.de");
        De("PEPPOL-EN16931-R061 warning DE-R-020 DE-R-025-1 DE-R-025-2", "PEPPOL-EN16931-R061 warning BR-DE-20 BR-DE-25-a BR-DE-25-b", v => v.PaymentMeans = "59");
        De("DE-R-024-1 DE-R-024-2", "BR-DE-24-a BR-DE-24-b", v => v.PaymentMeans = "48");
        De("PEPPOL-EN16931-R061", "PEPPOL-EN16931-R061", v => v.PaymentMeans = "49");
        De("warning DE-R-019", "warning BR-DE-19", v => { v.PaymentMeans = "58"; v.Accounts[0] = new("12345678"); });
        De("DE-R-001", "BR-DE-1", v => v.Accounts.Clear());
        De("BR-61 DE-R-023-1", "BR-61 BR-DE-23-a", v => { v.Accounts.Clear(); v.PaymentMeans = "30"; });
        De("DE-R-014", "BR-DE-14", v => { (v.Seller.VatNumber, v.Buyer.VatNumber, v.Seller.CompanyId, v.Seller.TaxRegistration) = (null, null, new("HRB 1"), "12/345/67890"); (v.Lines[0].VatCategory, v.Lines[0].VatRate) = (VatCategory.OutsideScope, 0); });
        De("BR-S-02 DE-R-016", "BR-S-02 BR-DE-16", v => { v.Seller.VatNumber = null; v.Seller.CompanyId = new("HRB 1"); });
        De("DE-R-015", "BR-DE-15", v => { v.BuyerReference = null; v.OrderReference = "1"; });
        De("warning DE-R-017", "warning BR-DE-17", v => v.Type = InvoiceType.Prepayment);
        De("warning DE-R-026", "warning BR-DE-26", v => v.Type = InvoiceType.Corrected);
        De("", "", v => v.Type = InvoiceType.Partial);
        De("DE-R-T02", "BR-TMP-2", v => v.Attachments.Add(new("a") { Link = "docs/a.pdf" }));
        De("", "", v => v.Attachments.Add(new("a") { Link = "https://muster.example/a.pdf" }));
        De("DE-R-022", "BR-DE-22", v => v.Attachments.AddRange([new("a") { FileName = "a.pdf", MediaType = "application/pdf", Content = [1] }, new("b") { FileName = "A.PDF", MediaType = "application/pdf", Content = [1] }]));
        De("DE-R-010", "BR-DE-10", v => v.DeliveryAddress = new() { Country = "DE", PostCode = "1" });
        De("", "", v => v.Notes.AddRange(["a", "b"]));
    }

    /// <summary>SE-R-001 to SE-R-013, and the Swedish numbers Peppol checks.</summary>
    private static void Sweden()
    {
        Nat("SE-R-001", "SE", v => v.Seller.VatNumber = "SE5566778899");
        Nat("SE-R-002", "SE", v => v.Seller.VatNumber = "SE55667788990A");
        Nat("PEPPOL-COMMON-R049 SE-R-003 SE-R-013", "SE", v => v.Seller.CompanyId = new("55667788AB", "0007"));
        Nat("PEPPOL-COMMON-R049 SE-R-004 SE-R-013", "SE", v => v.Seller.CompanyId = new("556677889", "0007"));
        Nat("PEPPOL-COMMON-R049 SE-R-013", "SE", v => v.Seller.CompanyId = new("5566778890", "0007"));
        Nat("SE-R-005", "SE", v => v.Seller.TaxRegistration = "F-skatt");
        Nat("", "SE", v => v.Seller.TaxRegistration = "godkänd för f-skatt");
        Nat("SE-R-006", "SE", v => v.Lines[0].VatRate = 20);
        Nat("", "SE", v => v.Lines[0].VatRate = 12);
        Nat("warning SE-R-008", "SE", v => v.Accounts[0] = new("123-4567", "SE:BANKGIRO"));
        Nat("warning SE-R-009", "SE", v => v.Accounts[0] = new("123456789", "SE:BANKGIRO"));
        Nat("", "SE", v => v.Accounts[0] = new("1234567", "SE:PLUSGIRO"));
        Nat("warning SE-R-010", "SE", v => v.Accounts[0] = new("1", "SE:PLUSGIRO"));
        Nat("warning SE-R-007", "SE", v => v.Accounts[0] = new("12345-6", "SE:PLUSGIRO"));
        Nat("warning SE-R-011", "SE", v => v.PaymentMeans = "50");
        Nat("warning SE-R-011", "SE", v => v.PaymentMeans = "56");
        Nat("warning SE-R-012", "SE", v => v.PaymentMeans = "31");
        Nat("", "SE", v => { v.Buyer.Address.Country = "FI"; v.Lines[0].VatRate = 20; });
        Nat("PEPPOL-COMMON-R049", "SE", v => v.Buyer.ElectronicAddress = new("2120000143", "0007"));
        Nat("", "SE", v => { v.Seller.CompanyId = null; v.Seller.TaxRegistration = "F-skatt"; });
        Nat("", "SE", v => v.Buyer.ElectronicAddress = new("7300010000001", "0088"));
        Nat("PEPPOL-COMMON-R040", "SE", v => v.Buyer.ElectronicAddress = new("7300010000002", "0088"));
    }

    /// <summary>NO-R-001 and NO-R-002.</summary>
    private static void Norway()
    {
        Nat("warning NO-R-002", "NO", v => v.Seller.TaxRegistration = null);
        Nat("warning NO-R-002", "NO", v => v.Seller.TaxRegistration = "Foretaksregistret");
        Nat("NO-R-001", "NO", v => v.Seller.VatNumber = "NO923609016");
        Nat("NO-R-001", "NO", v => v.Seller.VatNumber = "NO923609017MVA");
        Nat("PEPPOL-COMMON-R041", "NO", v => v.Seller.CompanyId = new("923609017", "0192"));
        Nat("PEPPOL-COMMON-R041", "NO", v => v.Seller.ElectronicAddress = new("92360901", "0192"));
        Nat("", "NO", v => v.Seller.VatNumber = null);
    }

    /// <summary>DK-R-002 to DK-R-017. The ways to pay are checked within Denmark only.</summary>
    private static void Denmark()
    {
        Nat("DK-R-002", "DK", v => v.Seller.CompanyId = null);
        Nat("PEPPOL-COMMON-R040 DK-R-014", "DK", v => v.Seller.CompanyId = new("12345678", "0088"));
        Nat("DK-R-014", "DK", v => v.Seller.CompanyId = new("12345678"));
        Nat("PEPPOL-COMMON-R042", "DK", v => v.Seller.CompanyId = new("1234567", "0184"));
        Nat("", "DK", v => v.Seller.CompanyId = new("DK12345678", "0184"));
        Nat("PEPPOL-COMMON-R049 DK-R-017", "DK", v => v.Buyer.CompanyId = new("87654321", "0007"));
        Nat("DK-R-005", "DK", v => v.PaymentMeans = "30");
        Nat("DK-R-005", "DK", v => v.PaymentMeans = null);
        Nat("DK-R-006", "DK", v => v.Accounts[0] = new("1234567890"));
        Nat("DK-R-006", "DK", v => { v.PaymentMeans = "31"; v.Accounts.Clear(); });
        Nat("PEPPOL-EN16931-R061 DK-R-007", "DK", v => v.PaymentMeans = "49");
        Nat("", "DK", v => { v.PaymentMeans = "50"; v.PaymentReference = "01#"; v.Accounts[0] = new("1234567"); });
        Nat("", "DK", v => { v.PaymentMeans = "50"; v.PaymentReference = "04#1234567890123456"; v.Accounts[0] = new("12345678"); });
        Nat("DK-R-009", "DK", v => { v.PaymentMeans = "50"; v.PaymentReference = "04#123456"; v.Accounts[0] = new("12345678"); });
        Nat("DK-R-008", "DK", v => { v.PaymentMeans = "50"; v.PaymentReference = "99#1"; v.Accounts[0] = new("1234567"); });
        Nat("DK-R-008", "DK", v => { v.PaymentMeans = "50"; v.PaymentReference = "01#"; v.Accounts[0] = new("123456"); });
        Nat("DK-R-008", "DK", v => { v.PaymentMeans = "50"; v.Accounts[0] = new("1234567"); });
        Nat("", "DK", v => { v.PaymentMeans = "93"; v.PaymentReference = "71#123456789012345"; v.Accounts[0] = new("12345678"); });
        Nat("", "DK", v => { v.PaymentMeans = "93"; v.PaymentReference = "73#"; v.Accounts[0] = new("12345678"); });
        Nat("DK-R-011", "DK", v => { v.PaymentMeans = "93"; v.PaymentReference = "71#12345"; v.Accounts[0] = new("12345678"); });
        Nat("DK-R-010", "DK", v => { v.PaymentMeans = "93"; v.PaymentReference = "71#123456789012345"; v.Accounts[0] = new("1234567"); });
        Nat("", "DK", v => v.Allowances.Add(new() { IsCharge = true, Amount = 10, Reason = "0021", ReasonCode = "ZZZ", VatRate = 25 }));
        Nat("", "DK", v => v.Allowances.Add(new() { IsCharge = true, Amount = 10, Reason = "Afgift#21", ReasonCode = "ZZZ", VatRate = 25 }));
        Nat("DK-R-004", "DK", v => v.Allowances.Add(new() { IsCharge = true, Amount = 10, Reason = "Afgift", ReasonCode = "ZZZ", VatRate = 25 }));
        Nat("DK-R-004", "DK", v => v.Lines[0].Allowances.Add(new() { IsCharge = true, Amount = 10, Reason = "#x", ReasonCode = "ZZZ" }));
        Nat("warning ARKKI-CREDIT-SIGN DK-R-016", "DK", v => { v.Type = InvoiceType.CreditNote; v.Lines[0].Quantity = -1; });
        Nat("", "DK", v => { v.Buyer.Address.Country = "SE"; v.PaymentMeans = "30"; });
    }

    /// <summary>IT-R-001 to IT-R-004, and the Italian numbers Peppol checks.</summary>
    private static void Italy()
    {
        Nat("IT-R-001", "IT", v => v.Seller.TaxRegistration = "abc");
        Nat("IT-R-002", "IT", v => v.Seller.Address.Street = null);
        Nat("IT-R-003", "IT", v => v.Seller.Address.Town = null);
        Nat("IT-R-004", "IT", v => v.Seller.Address.PostCode = null);
        Nat("warning PEPPOL-COMMON-R047", "IT", v => v.Seller.ElectronicAddress = new("IT01234567890", "0211"));
        Nat("warning PEPPOL-COMMON-R044", "IT", v => v.Buyer.ElectronicAddress = new("ABC12", "0201"));
        Nat("", "IT", v => v.Buyer.ElectronicAddress = new("RSSMRA80A01H501U", "0210"));
        Nat("warning PEPPOL-COMMON-R045", "IT", v => v.Buyer.ElectronicAddress = new("RSSMRA80A01H501", "0210"));
    }

    /// <summary>The GR rules: the number in six parts, the M.AR.K number and the tax numbers.</summary>
    private static void Greece()
    {
        Nat("GR-R-001-1 GR-R-001-2 GR-R-001-3 GR-R-001-4 GR-R-001-6 GR-R-001-7", "GR", v => v.Number = "1042");
        Nat("GR-R-001-2", "GR", v => v.Number = "123456783|23/11/2026|0|1.1|A|1042");
        Nat("GR-R-001-3", "GR", v => v.Number = "090253583|24/11/2026|0|1.1|A|1042");
        Nat("GR-R-001-3", "GR", v => v.Number = "090253583|2026-11-23|0|1.1|A|1042");
        Nat("GR-R-001-4", "GR", v => v.Number = "090253583|23/11/2026|x|1.1|A|1042");
        Nat("GR-R-001-6", "GR", v => v.Number = "090253583|23/11/2026|0|1.1||1042");
        Nat("GR-R-001-7", "GR", v => v.Number = "090253583|23/11/2026|0|1.1|A|");
        Nat("GR-R-002", "GR", v => v.Seller.TradingName = null);
        Nat("GR-R-005", "GR", v => v.Buyer.TradingName = null);
        Nat("GR-R-003 warning GR-S-011", "GR", v => v.Seller.VatNumber = "GR090253583");
        Nat("GR-R-001-2 GR-R-003 warning GR-S-011", "GR", v => v.Seller.VatNumber = "EL090253584");
        Nat("GR-R-004-1", "GR", v => v.Attachments.RemoveAt(0));
        Nat("GR-R-004-1", "GR", v => v.Attachments.Add(new("400001234567891", "##M.AR.K##")));
        Nat("GR-R-004-2", "GR", v => v.Attachments[0] = new("0123", "##M.AR.K##"));
        Nat("warning GR-S-008-1", "GR", v => v.Attachments.RemoveAt(1));
        Nat("GR-R-008-2 warning GR-S-008-1", "GR", v => v.Attachments.Add(new("Invoice 2", "##INVOICE|URL##") { Link = "https://synergeio.example/2" }));
        Nat("GR-R-008-3", "GR", v => v.Attachments[1] = new("Invoice", "##INVOICE|URL##"));
        Nat("PEPPOL-COMMON-R040 GR-R-009", "GR", v => v.Seller.ElectronicAddress = new("090253583", "0088"));
        Nat("GR-R-009", "GR", v => v.Seller.ElectronicAddress = new("090253584", "9933"));
        Nat("GR-R-006", "GR", v => v.Buyer.VatNumber = null);
        Nat("GR-R-006", "GR", v => v.Buyer.VatNumber = "EL123456784");
        Nat("GR-R-010", "GR", v => v.Buyer.ElectronicAddress = new("123456784", "9933"));
        Nat("", "GR", v => { v.Buyer.VatNumber = "FI12345671"; v.Buyer.Address.Country = "FI"; v.Buyer.ElectronicAddress = new("003712345671", "0216"); });
    }

    /// <summary>IS-R-001 to IS-R-010.</summary>
    private static void Iceland()
    {
        Nat("warning IS-R-001", "IS", v => v.Type = InvoiceType.Prepayment);
        Nat("IS-R-002", "IS", v => v.Seller.CompanyId = null);
        Nat("PEPPOL-COMMON-R040 IS-R-002", "IS", v => v.Seller.CompanyId = new("5501692829", "0088"));
        Nat("IS-R-003", "IS", v => v.Seller.Address.Street = null);
        Nat("IS-R-003", "IS", v => v.Seller.Address.PostCode = null);
        Nat("IS-R-007", "IS", v => v.Accounts[0] = new("0111260012"));
        Nat("", "IS", v => v.PaymentMeans = "9");
        Nat("IS-R-006", "IS", v => { v.PaymentMeans = "9"; v.Accounts[0] = new("0111260012"); });
        Nat("IS-R-006", "IS", v => { v.PaymentMeans = "9"; v.Accounts.Clear(); });
        Nat("IS-R-008", "IS", v => v.Attachments[0] = new("30.12.2026", "EINDAGI"));
        Nat("warning BR-CO-25 IS-R-009 IS-R-010", "IS", v => v.DueDate = null);
        Nat("IS-R-010", "IS", v => v.Attachments[0] = new("2026-12-01", "EINDAGI"));
        Nat("IS-R-004", "IS", v => v.Buyer.CompanyId = null);
        Nat("IS-R-005", "IS", v => v.Buyer.Address.Street = null);
        Nat("", "IS", v => { v.Buyer.Address.Country = "DK"; v.Buyer.CompanyId = null; v.Buyer.Address.Street = null; });
    }

    /// <summary>NL-R-001 to NL-R-009, and the numbers of the neighbours.</summary>
    private static void Netherlands()
    {
        Nat("NL-R-001", "NL", v => v.Type = InvoiceType.CreditNote);
        Nat("NL-R-002", "NL", v => v.Seller.Address.Street = null);
        Nat("NL-R-002", "NL", v => v.Seller.Address.PostCode = null);
        Nat("PEPPOL-COMMON-R040 NL-R-003", "NL", v => v.Seller.CompanyId = new("12345678", "0088"));
        Nat("PEPPOL-COMMON-R054", "NL", v => v.Seller.CompanyId = new("1234567", "0106"));
        Nat("", "NL", v => v.Seller.CompanyId = new("12345678901234567890", "0190"));
        Nat("PEPPOL-COMMON-R055", "NL", v => v.Seller.CompanyId = new("123456789012345678", "0190"));
        Nat("PEPPOL-COMMON-R056-2", "NL", v => v.Seller.VatNumber = "NL123456789");
        Nat("", "NL", v => v.Buyer.ElectronicAddress = new("NL987654321B02", "9944"));
        Nat("PEPPOL-COMMON-R056-1", "NL", v => v.Buyer.ElectronicAddress = new("NL987654321", "9944"));
        Nat("NL-R-004", "NL", v => v.Buyer.Address.Town = null);
        Nat("PEPPOL-COMMON-R049 NL-R-005", "NL", v => v.Buyer.CompanyId = new("87654321", "0007"));
        Nat("NL-R-007", "NL", v => v.Accounts.Clear());
        Nat("NL-R-008", "NL", v => v.PaymentMeans = "42");
        Nat("PEPPOL-EN16931-R061", "NL", v => v.PaymentMeans = "59");
        Nat("NL-R-009", "NL", v => v.Lines[0].OrderLine = "3");
        Nat("", "NL", v => { v.Lines[0].OrderLine = "3"; v.OrderReference = "PO-1"; });
        Nat("", "NL", v => { v.Lines[0].OrderLine = "3"; v.SalesOrderReference = "SO-1"; });
        Nat("", "NL", v => { v.Buyer.Address.Country = "BE"; v.Buyer.Address.Town = null; v.Buyer.VatNumber = "BE0123456749"; });
        Nat("warning PEPPOL-COMMON-R062", "NL", v => { v.Buyer.Address.Country = "BE"; v.Buyer.VatNumber = "BE0123456700"; });
        Nat("PEPPOL-COMMON-R043", "NL", v => { v.Buyer.Address.Country = "BE"; v.Buyer.VatNumber = "BE0123456749"; v.Buyer.ElectronicAddress = new("0123456749", "0208"); v.Buyer.CompanyId = new("0123456700", "0208"); });
        Nat("", "NL", v => { v.Buyer.Address.Country = "LU"; v.Buyer.VatNumber = "LU12345613"; v.Buyer.CompanyId = null; });
        Nat("warning PEPPOL-COMMON-R058", "NL", v => { v.Buyer.Address.Country = "LU"; v.Buyer.VatNumber = "LU12345678"; v.Buyer.CompanyId = null; });
    }

    /// <summary>SK-R-001 to SK-R-007, which are all warnings.</summary>
    private static void Slovakia()
    {
        Nat("warning SK-R-001", "SK", v => v.Type = InvoiceType.Corrected);
        Nat("", "SK", v => { v.Type = InvoiceType.Corrected; v.PrecedingInvoices.Add(new("1001")); });
        Nat("warning SK-R-002 warning SK-R-006 warning SK-R-007", "SK", v => { v.Seller.Address.Street = null; v.Buyer.Address.PostCode = null; v.Buyer.Address.Town = null; });
    }

    /// <summary>Peppol's narrower code lists, the lists of the standard and the check digits, with a Dutch invoice.</summary>
    private static void Shared()
    {
        Nat("", "NL", v => v.Currency = "CNH");
        Nat("BR-CL-04", "NL", v => v.Currency = "XYZ");
        Nat("PEPPOL-EN16931-CL008", "NL", v => v.Buyer.ElectronicAddress = new("x", "0037"));
        Nat("BR-CL-25", "NL", v => v.Buyer.ElectronicAddress = new("x", "1234"));
        Nat("BR-CL-20", "NL", v => v.Allowances.Add(new() { IsCharge = true, Amount = 5, ReasonCode = "ZZZZ", VatRate = 21 }));
        Nat("BR-CL-19", "NL", v => v.Allowances.Add(new() { Amount = 5, ReasonCode = "99", VatRate = 21 }));
        Nat("", "NL", v => v.Allowances.Add(new() { Amount = 5, ReasonCode = "95", VatRate = 21 }));
        Nat("BR-CL-23", "NL", v => v.Lines[0].Unit = "ABC");
        Nat("", "NL", v => v.Lines[0].Unit = "XPK");
        Nat("BR-CL-16 NL-R-008", "NL", v => v.PaymentMeans = "99");
        Nat("BR-CL-21", "NL", v => v.Lines[0].StandardItemId = new("123", "9999"));
        Nat("BR-CL-11 NL-R-005", "NL", v => v.Buyer.CompanyId = new("87654321", "9999"));
        Nat("PEPPOL-EN16931-P0108", "NL", v => { v.Lines[0].VatCategory = VatCategory.ReverseCharge; v.Lines[0].VatRate = 0; v.VatExemptions.Add(new(VatCategory.ReverseCharge, "Margin", "VATEX-EU-D")); });
        Nat("", "NL", v => { v.Lines[0].VatCategory = VatCategory.Exempt; v.Lines[0].VatRate = 0; v.VatExemptions.Add(new(VatCategory.Exempt, "Margin", "vatex-eu-d")); });
        Nat("BR-CL-22", "NL", v => { v.Lines[0].VatCategory = VatCategory.Exempt; v.Lines[0].VatRate = 0; v.VatExemptions.Add(new(VatCategory.Exempt, "x", "VATEX-EU-999")); });
        Nat("", "NL", v => v.Buyer.ElectronicAddress = new("51824753556", "0151"));
        Nat("PEPPOL-COMMON-R050", "NL", v => v.Buyer.ElectronicAddress = new("51824753557", "0151"));
        Nat("", "NL", v => v.Buyer.ElectronicAddress = new("19992408123", "0240"));
    }

    /// <summary>The numbers one by one: a right one of each kind, and the same with one digit changed.</summary>
    private static void CheckDigits()
    {
        // Two of the kinds are not among the electronic addresses, which is told before the number is looked at.
        void Number(string scheme, string right, string wrong, string rule, bool error = true, string also = "")
        {
            Nat(also, "NL", v => v.Buyer.ElectronicAddress = new(right, scheme), $"{scheme} {right}");
            Nat($"{also} {(error ? "" : "warning ")}{rule}".Trim(), "NL", v => v.Buyer.ElectronicAddress = new(wrong, scheme), $"{scheme} {wrong}");
        }
        Number("0088", "6430001234564", "6430001234565", "PEPPOL-COMMON-R040");
        Number("0192", "923609016", "923609017", "PEPPOL-COMMON-R041");
        Number("0184", "DK12345678", "DK1234567", "PEPPOL-COMMON-R042");
        Number("0096", "1234567890", "123456789", "PEPPOL-COMMON-R052");
        Number("0198", "DK12345678", "12345678", "PEPPOL-COMMON-R053");
        Number("0208", "0123456749", "0123456750", "PEPPOL-COMMON-R043");
        Number("0201", "ABC123", "ABC-12", "PEPPOL-COMMON-R044", false);
        Number("0210", "RSSMRA80A01H501U", "RSSMRA80A01H50XU", "PEPPOL-COMMON-R045", false);
        Number("9907", "01234567897", "0123456789", "PEPPOL-COMMON-R046", false, "BR-CL-25");
        Number("0211", "IT01234567897", "IT01234567890", "PEPPOL-COMMON-R047", false);
        Number("0007", "5566778899", "5566778890", "PEPPOL-COMMON-R049");
        Number("0151", "51824753556", "51824753557", "PEPPOL-COMMON-R050");
        Number("0106", "12345678", "1234567", "PEPPOL-COMMON-R054");
        Number("0190", "12345678901234567890", "1234567890123456789", "PEPPOL-COMMON-R055");
        Number("9944", "NL123456789B01", "NL123456789", "PEPPOL-COMMON-R056-1");
        Number("0217", "123456789012", "12345678901", "PEPPOL-COMMON-R057", also: "PEPPOL-EN16931-CL008");
        Number("0240", "19992408123", "19992408124", "PEPPOL-COMMON-R059", false);
    }
}
