using Arkki.Pdf.Invoicing;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>The checks of an invoice: each rule with an invoice that breaks it and nothing else.</summary>
internal static class InvoiceRulesTests
{
    public static void Run()
    {
        Totals();
        // A smaller profile of Factur-X says once what it leaves out, and that is no error.
        foreach (InvoiceFormat format in Enum.GetValues<InvoiceFormat>())
            Equal($"a right invoice has no issues as {format}", Invoices.IsSmaller(format) ? "warning ARKKI-PROFILE" : "",
                string.Join("; ", InvoiceXml.Check(Invoices.For(format), format).Select(i => Invoices.IsSmaller(format) ? (i.IsError ? "" : "warning ") + i.Rule : i.ToString())));
        Equal("a right German invoice has none either", "", string.Join("; ", InvoiceXml.Check(Invoices.German(), InvoiceFormat.XRechnungUbl).Concat(InvoiceXml.Check(Invoices.German(), InvoiceFormat.PeppolBis))));
        Standard();
        Categories();
        Stated();
        Formats();
        Throws<InvalidOperationException>("an invoice with errors is not written", () => InvoiceXml.Write(new Invoice(), InvoiceFormat.PeppolBis));
        Throws<ArgumentNullException>("an invoice has a seller", () => _ = new Invoice { Seller = null! });
        string empty = string.Join(' ', InvoiceXml.Check(new Invoice(), InvoiceFormat.FacturX).Select(i => i.Rule).Distinct());
        Equal("an empty invoice", "BR-02 BR-03 BR-16 BR-06 BR-09 BR-07 BR-11 BR-CO-26", empty);
        Equal("an issue as text", "warning X-1: text", new InvoiceIssue("X-1", "text", false).ToString());
    }

    private static void Totals()
    {
        InvoiceTotals t = Invoices.Full().CalculateTotals();
        Equal("the sums", (327.43m, 10m, 15.50m, 332.93m, 82.50m, 415.43m, 315.45m), (t.Lines, t.Allowances, t.Charges, t.Net, t.Vat, t.Gross, t.Payable));
        Equal("the tax by rate, the highest first", "25.5:312.93:79.80 13.5:20.00:2.70", string.Join(' ', t.VatBreakdown.Select(v => FormattableString.Invariant($"{v.Rate}:{v.Base:0.00}:{v.Tax:0.00}"))));
        Equal("halves go away from zero", (0.13m, -0.13m), (new InvoiceLine { Quantity = 1, UnitPrice = 0.125m }.CalculateNet(), new InvoiceLine { Quantity = -1, UnitPrice = 0.125m }.CalculateNet()));
        Throws<InvalidOperationException>("a price for no units", () => new InvoiceLine { PriceQuantity = 0 }.CalculateNet());
        Throws<InvalidOperationException>("numbers beyond counting", () => new InvoiceLine { Quantity = decimal.MaxValue, UnitPrice = 2 }.CalculateNet());
    }

    /// <summary>Breaks a right invoice in one way, and expects that rule and no other.</summary>
    private static void Breaks(string rule, Action<Invoice> change, InvoiceFormat format = InvoiceFormat.FacturX, bool error = true)
    {
        Invoice invoice = Invoices.German();
        change(invoice);
        Equal($"{rule} is found", (error ? "" : "warning ") + rule, string.Join(' ', InvoiceXml.Check(invoice, format).Select(i => (i.IsError ? "" : "warning ") + i.Rule).Distinct()));
    }

    private static void Standard()
    {
        Breaks("BR-02", v => v.Number = " ");
        Breaks("BR-03", v => v.IssueDate = null);
        Breaks("BR-CL-04", v => { v.Currency = "eur"; v.PaymentMeans = "58"; });
        Breaks("BR-CL-04", v => { v.Currency = "XYZ"; v.PaymentMeans = "58"; });
        Breaks("BR-06", v => v.Seller.Name = "");
        Breaks("BR-07", v => v.Buyer.Name = "");
        Breaks("BR-09", v => v.Seller.Address.Country = null);
        Breaks("BR-CL-14", v => v.Buyer.Address.Country = "Germany");
        Breaks("BR-23", v => v.Lines[0].Unit = null);
        Breaks("BR-CL-23", v => v.Lines[0].Unit = "Stück");
        Breaks("BR-CL-23", v => v.Lines[0].Unit = "ABC");
        Breaks("", v => v.Lines[0].Unit = "XPK");
        Breaks("BR-25", v => v.Lines[0].Name = "");
        Breaks("BR-27", v => v.Lines[0].UnitPrice = -1);
        Breaks("BR-29", v => v.Period = new(new(2026, 2, 1), new(2026, 1, 1)));
        Breaks("BR-30", v => v.Lines[0].Period = new(new(2026, 2, 1), new(2026, 1, 1)));
        Breaks("BR-CO-19", v => v.Period = new(null, null));
        Breaks("BR-CO-20", v => v.Lines[0].Period = new(null, null));
        Breaks("BR-33", v => v.Allowances.Add(new() { Amount = 1, VatRate = 19 }));
        Breaks("BR-38", v => v.Allowances.Add(new() { Amount = 1, IsCharge = true, VatRate = 19 }));
        Breaks("BR-42", v => v.Lines[0].Allowances.Add(new() { Amount = 1 }));
        Breaks("BR-44", v => v.Lines[0].Allowances.Add(new() { Amount = 1, IsCharge = true }));
        Breaks("BR-52", v => v.Attachments.Add(new("") { Link = "https://a.example" }));
        Breaks("BR-CL-24", v => v.Attachments.Add(new("a") { FileName = "a.exe", MediaType = "application/x-msdownload", Content = [1] }));
        Breaks("ARKKI-ATTACHMENT", v => v.Attachments.Add(new("a") { Content = [1] }));
        Breaks("BR-55", v => v.PrecedingInvoices.Add(new("")));
        Breaks("BR-57", v => v.DeliveryAddress = new() { Town = "Bonn" });
        Breaks("BR-61", v => { v.Accounts.Clear(); v.PaymentMeans = "58"; });
        Breaks("BR-62", v => v.Seller.ElectronicAddress = new("x"));
        Breaks("BR-63", v => v.Buyer.ElectronicAddress = new("x"));
        Breaks("BR-CL-25", v => v.Buyer.ElectronicAddress = new("x", "OVT"));
        Breaks("BR-CL-25", v => v.Buyer.ElectronicAddress = new("x", "1234"));
        Breaks("BR-CL-11", v => v.Buyer.CompanyId = new("x", "Y-tunnus"));
        Breaks("BR-CL-11", v => v.Buyer.CompanyId = new("x", "9999"));
        Breaks("BR-CL-16", v => v.PaymentMeans = "SEPA");
        Breaks("BR-CL-16", v => v.PaymentMeans = "99");
        Breaks("BR-CL-19", v => v.Allowances.Add(new() { Amount = 1, ReasonCode = "99", VatRate = 19 }));
        Breaks("BR-CL-19", v => v.Lines[0].Allowances.Add(new() { Amount = 1, ReasonCode = "FC" }));
        Breaks("BR-CL-20", v => v.Allowances.Add(new() { Amount = 1, IsCharge = true, ReasonCode = "95", VatRate = 19 }));
        Breaks("BR-64", v => v.Lines[0].StandardItemId = new("4006381333931"));
        Breaks("BR-CL-21", v => v.Lines[0].StandardItemId = new("4006381333931", "GTIN"));
        Breaks("BR-CO-09", v => v.Buyer.VatNumber = "123456789");
        Breaks("BR-CO-25", v => v.DueDate = null, error: false);
        Breaks("BR-DEC-01", v => v.Allowances.Add(new() { Amount = 1.005m, Reason = "x", VatRate = 19 }));
        Breaks("BR-DEC-16", v => v.Prepaid = 0.001m);
        Breaks("ARKKI-IBAN", v => v.Accounts[0] = new("DE89 3704 0044 0532 0130 01"));
        Breaks("ARKKI-REFERENCE", v => v.PaymentReference = "RF19 5390 0754 7034", error: false);
        Breaks("ARKKI-LATE-INTEREST", v => v.LateInterestPercent = 8, error: false);
        Breaks("ARKKI-CREDIT-SIGN", v => { v.Type = InvoiceType.CreditNote; v.Lines[0].Quantity = -1; }, error: false);
        Breaks("ARKKI-CHARACTERS", v => v.Notes.Add("a\u0001b"));
        Breaks("ARKKI-NUMBERS", v => v.Lines[0].Quantity = decimal.MaxValue);
        Breaks("PEPPOL-EN16931-R121", v => { v.Lines[0].PriceQuantity = 0; v.Lines[0].NetAmount = 100; });
    }

    private static void Categories()
    {
        void Kind(string rule, VatCategory category, Action<Invoice>? change = null, decimal rate = 0) => Breaks(rule, v => { (v.Lines[0].VatCategory, v.Lines[0].VatRate) = (category, rate); change?.Invoke(v); });
        Kind("BR-S-05", VatCategory.Standard);
        Kind("BR-Z-05", VatCategory.ZeroRated, rate: 7);
        Kind("BR-S-02", VatCategory.Standard, v => { v.Seller.VatNumber = null; v.Seller.CompanyId = new("1"); }, 19);
        Kind("BR-E-10", VatCategory.Exempt);
        Kind("BR-AE-05", VatCategory.ReverseCharge, rate: 19);
        Kind("BR-AE-02", VatCategory.ReverseCharge, v => v.Buyer.VatNumber = null);
        Kind("BR-G-02", VatCategory.Export, v => { v.Seller.VatNumber = null; v.Seller.CompanyId = new("1"); });
        Kind("BR-O-02", VatCategory.OutsideScope);
        Kind("BR-IC-11", VatCategory.IntraCommunity, v => { v.DeliveryAddress = new() { Country = "FI" }; v.DeliveryDate = null; });
        Kind("BR-IC-12", VatCategory.IntraCommunity, v => v.DeliveryDate = new(2026, 11, 1));
        Kind("BR-CL-22", VatCategory.Exempt, v => v.VatExemptions.Add(new(VatCategory.Exempt, null, "VATEX-EU-G")));
        Kind("BR-CL-22", VatCategory.Exempt, v => v.VatExemptions.Add(new(VatCategory.Exempt, null, "VATEX-EU-999")));
        Kind("", VatCategory.Exempt, v => v.VatExemptions.Add(new(VatCategory.Exempt, null, "vatex-eu-132-1a")));
        Breaks("BR-O-11", v => { (v.Seller.VatNumber, v.Buyer.VatNumber, v.Seller.CompanyId, v.Seller.TaxRegistration) = (null, null, new("1"), "12/345"); v.Lines.Add(new() { Name = "x", VatCategory = VatCategory.OutsideScope }); });
        foreach (VatCategory category in new[] { VatCategory.CanaryIslands, VatCategory.CeutaMelilla })
            Equal($"{category} is counted like any rate", "", string.Join("; ", InvoiceXml.Check(Invoices.German(category, 7), InvoiceFormat.FacturX)));
    }

    /// <summary>The sums a message says are compared with its rows and with each other.</summary>
    private static void Stated()
    {
        void Sums(string rules, Func<InvoiceTotals, InvoiceTotals> change)
        {
            Invoice v = Invoices.German();
            v.Totals = change(v.CalculateTotals());
            Equal($"stated sums: {(rules.Length == 0 ? "right" : rules)}", rules, string.Join(' ', InvoiceXml.Check(v, InvoiceFormat.FacturX).Select(i => i.Rule).Distinct()));
        }
        Sums("", t => t);
        Sums("BR-CO-10 BR-CO-13", t => t with { Lines = 90 });
        Sums("BR-CO-14 BR-CO-15", t => t with { Vat = 20 });
        Sums("BR-CO-15 BR-CO-16", t => t with { Gross = 120 });
        Sums("BR-CO-16", t => t with { Payable = 1 });
        Sums("BR-CO-14 BR-CO-18 BR-S-01", t => t with { VatBreakdown = [] });
        Sums("BR-S-08 BR-CO-17", t => t with { VatBreakdown = [t.VatBreakdown[0] with { Base = 50 }] });
        // Many programs count the tax by the row and add the rounded ones: the published checks allow it, and so does Arkki.
        Sums("", t => t with { Vat = 19.02m, Gross = 119.02m, Payable = 119.02m, VatBreakdown = [t.VatBreakdown[0] with { Tax = 19.02m }] });
        void Untaxed(string rules, decimal @base, decimal tax) => Breaks(rules, v =>
        {
            (v.Lines[0].VatCategory, v.Lines[0].VatRate) = (VatCategory.ReverseCharge, 0);
            v.Totals = v.CalculateTotals() with { Vat = tax, Gross = 100 + tax, Payable = 100 + tax, VatBreakdown = [new(VatCategory.ReverseCharge, 0, @base, tax)] };
        });
        Untaxed("BR-AE-08", 100.01m, 0);
        Untaxed("BR-AE-09", 100, 0.01m);
        Breaks("ARKKI-LINE-NET", v => v.Lines[0].NetAmount = 101, error: false);
        Breaks("PEPPOL-EN16931-R120", v => v.Lines[0].NetAmount = 101, InvoiceFormat.XRechnungCii);
        Breaks("BR-DEC-23", v => v.Lines[0].NetAmount = 100.001m);
    }

    private static void Formats()
    {
        const InvoiceFormat P = InvoiceFormat.PeppolBis, X = InvoiceFormat.XRechnungCii;
        void Nordic(Invoice v) => (v.Seller.Address.Country, v.Buyer.Address.Country) = ("FI", "EE");
        Breaks("PEPPOL-EN16931-R002", v => { Nordic(v); v.Notes.AddRange(["a", "b"]); }, P);
        Breaks("PEPPOL-EN16931-R003", v => { Nordic(v); v.BuyerReference = null; }, P);
        Breaks("PEPPOL-EN16931-R010", v => v.Buyer.ElectronicAddress = null, P);
        Breaks("PEPPOL-EN16931-R020", v => v.Seller.ElectronicAddress = null, X);
        Breaks("PEPPOL-EN16931-P0112", v => { Nordic(v); v.Type = InvoiceType.SelfBilled; }, P);
        Breaks("PEPPOL-EN16931-R110", v => { v.Period = new(new(2026, 11, 1), null); v.Lines[0].Period = new(new(2026, 10, 1), null); }, P);
        Breaks("PEPPOL-EN16931-R111", v => { v.Period = new(null, new(2026, 11, 1)); v.Lines[0].Period = new(null, new(2026, 12, 1)); }, P);
        Breaks("PEPPOL-EN16931-R040", v => v.Allowances.Add(new() { Amount = 6, BaseAmount = 100, Percent = 5, Reason = "x", VatRate = 19 }), P);
        Breaks("PEPPOL-EN16931-R041", v => v.Allowances.Add(new() { Amount = 5, Percent = 5, Reason = "x", VatRate = 19 }), P);
        Breaks("PEPPOL-EN16931-R042", v => v.Allowances.Add(new() { Amount = 5, BaseAmount = 100, Reason = "x", VatRate = 19 }), P);
        Breaks("PEPPOL-EN16931-R061", v => { Nordic(v); v.PaymentMeans = "59"; }, P);
        Breaks("PEPPOL-EN16931-CL008", v => { Nordic(v); v.Buyer.ElectronicAddress = new("x", "0037"); }, P);
        Breaks("PEPPOL-EN16931-P0108", v => { Nordic(v); (v.Lines[0].VatCategory, v.Lines[0].VatRate) = (VatCategory.ReverseCharge, 0); v.VatExemptions.Add(new(VatCategory.ReverseCharge, "Margin", "VATEX-EU-D")); }, P);
        Breaks("BR-DE-1", v => v.Accounts.Clear(), X);
        Breaks("DE-R-001", v => v.Accounts.Clear(), P);
        Breaks("BR-DE-3", v => v.Seller.Address.Town = null, X);
        Breaks("BR-DE-4", v => v.Seller.Address.PostCode = null, X);
        Breaks("BR-DE-5", v => v.Seller.Contact.Name = null, X);
        Breaks("BR-DE-6 warning BR-DE-27", v => v.Seller.Contact.Phone = null, X);
        Breaks("DE-R-007 warning DE-R-028", v => v.Seller.Contact.Email = null, P);
        Breaks("BR-DE-8", v => v.Buyer.Address.Town = null, X);
        Breaks("BR-DE-9", v => v.Buyer.Address.PostCode = null, X);
        Breaks("BR-DE-10", v => v.DeliveryAddress = new() { Country = "DE", PostCode = "1" }, X);
        Breaks("BR-DE-11", v => v.DeliveryAddress = new() { Country = "DE", Town = "Bonn" }, X);
        Breaks("BR-DE-15", v => { v.BuyerReference = null; v.OrderReference = "1"; }, X);
        Breaks("BR-DE-17", v => v.Type = InvoiceType.Prepayment, X, error: false);
        Breaks("BR-DE-18", v => v.PaymentTerms = "#SKONTO#TAGE=14#PROZENT=2,00#", X);
        Breaks("BR-DE-19", v => { v.PaymentMeans = "58"; v.Accounts[0] = new("12345678"); }, X, error: false);
        Breaks("BR-DE-22", v => v.Attachments.AddRange([new("a") { FileName = "a.pdf", MediaType = "application/pdf", Content = [1] }, new("b") { FileName = "A.PDF", MediaType = "application/pdf", Content = [1] }]), X);
        Breaks("BR-DE-26", v => v.Type = InvoiceType.Corrected, X, error: false);
        Breaks("BR-DE-27", v => v.Seller.Contact.Phone = "auf Anfrage", X, error: false);
        Breaks("BR-DE-28", v => v.Seller.Contact.Email = "erika", X, error: false);
        Invoice skonto = Invoices.German();
        skonto.PaymentTerms = "Bei Zahlung in 14 Tagen 2 % Skonto\n#SKONTO#TAGE=14#PROZENT=2.00#\n";
        Equal("a right cash discount", "", string.Join("; ", InvoiceXml.Check(skonto, X)));
    }
}
