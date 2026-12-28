using System.Globalization;
using System.Reflection;
using Arkki.Pdf.Invoicing;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>The checks of an invoice: each rule with an invoice that breaks it and nothing else.</summary>
internal static class InvoiceRulesTests
{
    public static void Run()
    {
        Totals();
        // Finvoice names a link with one text, and the invoice of the tests has two for its link: that is told, and nothing else.
        foreach (InvoiceFormat format in Enum.GetValues<InvoiceFormat>())
            Equal($"a right invoice has no issues as {format}", format == InvoiceFormat.Finvoice ? "warning ARKKI-FINVOICE-ATTACHMENT Attachments[0].Id" : "", string.Join("; ", Issues(Invoices.Full(), format).Select(i => $"{(i.IsError ? "" : "warning ")}{i.Rule} {i.Path}")));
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
        Equal("an issue as text is the same with a place", "X-1: text", new InvoiceIssue("X-1", "text") { Term = "BT-1", Path = "Number" }.ToString());
        Places();
    }

    /// <summary>The findings of an invoice, each looked at for its place: a term of the standard, and a member the invoice really has.</summary>
    internal static IReadOnlyList<InvoiceIssue> Issues(Invoice invoice, InvoiceFormat format)
    {
        IReadOnlyList<InvoiceIssue> issues = InvoiceXml.Check(invoice, format);
        foreach (InvoiceIssue issue in issues)
            if (Misplaced(invoice, issue) is { } why) Check($"{issue.Rule} says where it is", false, $"{issue.Term} {issue.Path}: {why}");
        return issues;
    }

    /// <summary>
    /// What is wrong with the place of a finding, or null. The path is walked over the types of the model, so a name that the model
    /// does not have is found, and over the invoice, so an index that the invoice does not have is found too.
    /// </summary>
    internal static string? Misplaced(Invoice invoice, InvoiceIssue issue)
    {
        if (issue.Term is { } term && !(term.StartsWith("BT-", StringComparison.Ordinal) || term.StartsWith("BG-", StringComparison.Ordinal)) || issue.Term is { Length: < 4 } || issue.Term?[3..].All(char.IsAsciiDigit) == false)
            return "the term is not one of EN 16931";
        if (issue.Path is not { } path) return null;
        Type type = typeof(Invoice);
        object? value = invoice;
        foreach (string step in path.Split('.'))
        {
            int bracket = step.IndexOf('[');
            string name = bracket < 0 ? step : step[..bracket];
            if (type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance) is not { } property) return $"{type.Name} has no {name}";
            (type, value) = (Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType, value is null ? null : property.GetValue(value));
            if (bracket < 0) continue;
            if (!step.EndsWith(']') || !int.TryParse(step[(bracket + 1)..^1], NumberStyles.None, CultureInfo.InvariantCulture, out int index)) return $"'{step}' is no index";
            if (type.GetInterfaces().Append(type).FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IReadOnlyList<>)) is not { } list) return $"{name} is no list";
            if (value is System.Collections.IList items && index >= items.Count) return $"{name} has no item {index}";
            (type, value) = (list.GetGenericArguments()[0], value is System.Collections.IList { } all ? all[index] : null);
        }
        return null;
    }

    private static void Places()
    {
        Equal("a name the model does not have is caught", "Invoice has no Nummer", Misplaced(new Invoice(), new("X", "x") { Path = "Nummer" }));
        Equal("and one further in", "InvoiceLine has no Price", Misplaced(Invoices.German(), new("X", "x") { Path = "Lines[0].Price" }));
        Equal("and an index of nothing", "Lines has no item 1", Misplaced(Invoices.German(), new("X", "x") { Path = "Lines[1].Name" }));
        Equal("and an index of what is no list", "Number is no list", Misplaced(Invoices.German(), new("X", "x") { Path = "Number[0]" }));
        Equal("and a term that is none", "the term is not one of EN 16931", Misplaced(Invoices.German(), new("X", "x") { Term = "BR-02" }));
        Equal("a member of something that is not there is still a member", null, Misplaced(Invoices.German(), new("X", "x") { Term = "BT-80", Path = "DeliveryAddress.Country" }));
        // The sample of another sender has its own mistakes to tell of, and a broken invoice has most of the rules at once.
        Invoice broken = Invoices.Full();
        (broken.Number, broken.Seller.Name, broken.Buyer.Address.Country, broken.Lines[1].Unit, broken.Lines[2].NetAmount, broken.Accounts[1]) = ("", "", "Suomi", "kpl", 19.999m, new("FI79 4405 2020 0360 83", "ITEL"));
        broken.Lines[0].Allowances[1].Reason = broken.Lines[0].Allowances[1].ReasonCode = null;
        broken.Totals = broken.CalculateTotals() with { Gross = 1 };
        foreach (InvoiceFormat format in Enum.GetValues<InvoiceFormat>())
        {
            IReadOnlyList<InvoiceIssue> found = Issues(broken, format);
            string Where(string rule) => found.FirstOrDefault(i => i.Rule == rule) is { } issue ? $"{issue.Term} {issue.Path}" : "not found";
            Equal($"{format}: where the number is missing", "BT-1 Number", Where("BR-02"));
            Equal($"{format}: where the unit is wrong", "BT-130 Lines[1].Unit", Where("BR-CL-23"));
            Equal($"{format}: where a charge of a line has no reason", "BT-144 Lines[0].Allowances[1].Reason", Where("BR-44"));
            Equal($"{format}: where an amount has a third decimal", "BT-131 Lines[2].NetAmount", Where("BR-DEC-23"));
            Equal($"{format}: where the total is wrong", "BT-112 Totals.Gross", Where("BR-CO-15"));
            Equal($"{format}: where the account is wrong", "BT-84 Accounts[1].Number", Where("ARKKI-IBAN"));
            if (format == InvoiceFormat.Finvoice) Equal("Finvoice: where the BIC is too short", " Accounts[1].Bic", Where("ARKKI-FINVOICE-BIC"));
        }
        Invoice longs = Invoices.Full();
        (longs.Lines[1].Name, longs.Buyer.Address.Street2, longs.Lines[0].Allowances[0].Reason, longs.Notes[0]) = (new string('x', 101), new string('y', 36), new string('z', 36), "");
        longs.DeliveryAddress = null;
        longs.Buyer.Address.PostCode = null;
        Equal("Finvoice: where each text is too long, and where an address lacks a part", "Buyer.Address.PostCode Buyer.Address.PostCode Lines[0].Allowances[0].Reason Lines[1].Name",
            string.Join(' ', Issues(longs, InvoiceFormat.Finvoice).Where(i => i.IsError).Select(i => i.Path)));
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
    private static void Breaks(string rule, Action<Invoice> change, InvoiceFormat format = InvoiceFormat.FacturX, bool error = true, string? at = null)
    {
        Invoice invoice = Invoices.German();
        change(invoice);
        IReadOnlyList<InvoiceIssue> issues = Issues(invoice, format);
        Equal($"{rule} is found", (error ? "" : "warning ") + rule, string.Join(' ', issues.Select(i => (i.IsError ? "" : "warning ") + i.Rule).Distinct()));
        if (at is not null) Equal($"{rule} says where", at, string.Join(' ', issues.Select(i => $"{i.Term ?? "-"} {i.Path ?? "-"}").Distinct()));
    }

    private static void Standard()
    {
        Breaks("BR-02", v => v.Number = " ", at: "BT-1 Number");
        Breaks("BR-03", v => v.IssueDate = null, at: "BT-2 IssueDate");
        Breaks("BR-CL-04", v => { v.Currency = "eur"; v.PaymentMeans = "58"; }, at: "BT-5 Currency");
        Breaks("BR-06", v => v.Seller.Name = "", at: "BT-27 Seller.Name");
        Breaks("BR-07", v => v.Buyer.Name = "", at: "BT-44 Buyer.Name");
        Breaks("BR-09", v => v.Seller.Address.Country = null, at: "BT-40 Seller.Address.Country");
        Breaks("BR-CL-14", v => v.Buyer.Address.Country = "Germany", at: "BT-55 Buyer.Address.Country");
        Breaks("BR-23", v => v.Lines[0].Unit = null, at: "BT-130 Lines[0].Unit");
        Breaks("BR-CL-23", v => v.Lines[0].Unit = "Stück", at: "BT-130 Lines[0].Unit");
        Breaks("BR-25", v => v.Lines[0].Name = "", at: "BT-153 Lines[0].Name");
        Breaks("BR-27", v => v.Lines[0].UnitPrice = -1, at: "BT-146 Lines[0].UnitPrice");
        Breaks("BR-29", v => v.Period = new(new(2026, 2, 1), new(2026, 1, 1)), at: "BG-14 Period");
        Breaks("BR-30", v => v.Lines[0].Period = new(new(2026, 2, 1), new(2026, 1, 1)), at: "BG-26 Lines[0].Period");
        Breaks("BR-CO-19", v => v.Period = new(null, null), at: "BG-14 Period");
        Breaks("BR-CO-20", v => v.Lines[0].Period = new(null, null), at: "BG-26 Lines[0].Period");
        Breaks("BR-33", v => v.Allowances.Add(new() { Amount = 1, VatRate = 19 }), at: "BT-97 Allowances[0].Reason");
        Breaks("BR-38", v => v.Allowances.Add(new() { Amount = 1, IsCharge = true, VatRate = 19 }), at: "BT-104 Allowances[0].Reason");
        Breaks("BR-42", v => v.Lines[0].Allowances.Add(new() { Amount = 1 }), at: "BT-139 Lines[0].Allowances[0].Reason");
        Breaks("BR-44", v => v.Lines[0].Allowances.Add(new() { Amount = 1, IsCharge = true }), at: "BT-144 Lines[0].Allowances[0].Reason");
        Breaks("BR-52", v => v.Attachments.Add(new("") { Link = "https://a.example" }), at: "BT-122 Attachments[0].Id");
        Breaks("BR-CL-24", v => v.Attachments.Add(new("a") { FileName = "a.exe", MediaType = "application/x-msdownload", Content = [1] }), at: "BT-125 Attachments[0].MediaType");
        Breaks("ARKKI-ATTACHMENT", v => v.Attachments.Add(new("a") { Content = [1] }), at: "BT-125 Attachments[0]");
        Breaks("BR-55", v => v.PrecedingInvoices.Add(new("")), at: "BT-25 PrecedingInvoices[0].Number");
        Breaks("BR-57", v => v.DeliveryAddress = new() { Town = "Bonn" }, at: "BT-80 DeliveryAddress.Country");
        Breaks("BR-61", v => { v.Accounts.Clear(); v.PaymentMeans = "58"; }, at: "BT-84 Accounts");
        Breaks("BR-62", v => v.Seller.ElectronicAddress = new("x"), at: "BT-34 Seller.ElectronicAddress.Scheme");
        Breaks("BR-63", v => v.Buyer.ElectronicAddress = new("x"), at: "BT-49 Buyer.ElectronicAddress.Scheme");
        Breaks("BR-CL-25", v => v.Buyer.ElectronicAddress = new("x", "OVT"), at: "BT-49 Buyer.ElectronicAddress.Scheme");
        Breaks("BR-CL-11", v => v.Buyer.CompanyId = new("x", "Y-tunnus"), at: "BT-47 Buyer.CompanyId.Scheme");
        Breaks("BR-CL-16", v => v.PaymentMeans = "SEPA", at: "BT-81 PaymentMeans");
        Breaks("BR-64", v => v.Lines[0].StandardItemId = new("4006381333931"), at: "BT-157 Lines[0].StandardItemId.Scheme");
        Breaks("BR-CO-09", v => v.Buyer.VatNumber = "123456789", at: "BT-48 Buyer.VatNumber");
        Breaks("BR-CO-25", v => v.DueDate = null, error: false, at: "BT-9 DueDate");
        Breaks("BR-DEC-01", v => v.Allowances.Add(new() { Amount = 1.005m, Reason = "x", VatRate = 19 }), at: "BT-92 Allowances[0].Amount");
        Breaks("BR-DEC-16", v => v.Prepaid = 0.001m, at: "BT-113 Prepaid");
        Breaks("ARKKI-IBAN", v => v.Accounts[0] = new("DE89 3704 0044 0532 0130 01"), at: "BT-84 Accounts[0].Number");
        Breaks("ARKKI-REFERENCE", v => v.PaymentReference = "RF19 5390 0754 7034", error: false, at: "BT-83 PaymentReference");
        Breaks("ARKKI-LATE-INTEREST", v => v.LateInterestPercent = 8, error: false, at: "- LateInterestPercent");
        Breaks("ARKKI-CREDIT-SIGN", v => { v.Type = InvoiceType.CreditNote; v.Lines[0].Quantity = -1; }, error: false, at: "- -");
        Breaks("ARKKI-CHARACTERS", v => v.Notes.Add("a\u0001b"), at: "- -");
        Breaks("ARKKI-NUMBERS", v => v.Lines[0].Quantity = decimal.MaxValue, at: "- -");
        Breaks("PEPPOL-EN16931-R121", v => { v.Lines[0].PriceQuantity = 0; v.Lines[0].NetAmount = 100; }, at: "BT-149 Lines[0].PriceQuantity");
    }

    private static void Categories()
    {
        void Kind(string rule, VatCategory category, Action<Invoice>? change = null, decimal rate = 0, string? at = null) => Breaks(rule, v => { (v.Lines[0].VatCategory, v.Lines[0].VatRate) = (category, rate); change?.Invoke(v); }, at: at);
        Kind("BR-S-05", VatCategory.Standard, at: "BT-152 Lines[0].VatRate");
        Kind("BR-Z-05", VatCategory.ZeroRated, rate: 7, at: "BT-152 Lines[0].VatRate");
        Kind("BR-S-02", VatCategory.Standard, v => { v.Seller.VatNumber = null; v.Seller.CompanyId = new("1"); }, 19, at: "BT-31 Seller.VatNumber");
        Kind("BR-E-10", VatCategory.Exempt, at: "BT-120 VatExemptions");
        Kind("BR-AE-05", VatCategory.ReverseCharge, rate: 19, at: "BT-152 Lines[0].VatRate");
        Kind("BR-AE-02", VatCategory.ReverseCharge, v => v.Buyer.VatNumber = null, at: "BT-48 Buyer.VatNumber");
        Kind("BR-G-02", VatCategory.Export, v => { v.Seller.VatNumber = null; v.Seller.CompanyId = new("1"); }, at: "BT-31 Seller.VatNumber");
        Kind("BR-O-02", VatCategory.OutsideScope, at: "BT-31 Seller.VatNumber");
        Kind("BR-IC-11", VatCategory.IntraCommunity, v => v.DeliveryAddress = new() { Country = "FI" }, at: "BT-72 DeliveryDate");
        Kind("BR-IC-12", VatCategory.IntraCommunity, v => v.DeliveryDate = new(2026, 11, 1), at: "BT-80 DeliveryAddress.Country");
        Kind("BR-CL-22", VatCategory.Exempt, v => v.VatExemptions.Add(new(VatCategory.Exempt, null, "VATEX-EU-G")), at: "BT-121 VatExemptions[0].Code");
        Breaks("BR-O-11", v => { (v.Seller.VatNumber, v.Buyer.VatNumber, v.Seller.CompanyId, v.Seller.TaxRegistration) = (null, null, new("1"), "12/345"); v.Lines.Add(new() { Name = "x", VatCategory = VatCategory.OutsideScope }); }, at: "BG-23 -");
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
        Breaks("ARKKI-LINE-NET", v => v.Lines[0].NetAmount = 101, error: false, at: "BT-131 Lines[0].NetAmount");
        Breaks("PEPPOL-EN16931-R120", v => v.Lines[0].NetAmount = 101, InvoiceFormat.XRechnungCii, at: "BT-131 Lines[0].NetAmount");
        Breaks("BR-DEC-23", v => v.Lines[0].NetAmount = 100.001m, at: "BT-131 Lines[0].NetAmount");
    }

    private static void Formats()
    {
        const InvoiceFormat P = InvoiceFormat.PeppolBis, X = InvoiceFormat.XRechnungCii;
        void Nordic(Invoice v) => (v.Seller.Address.Country, v.Buyer.Address.Country) = ("FI", "EE");
        Breaks("PEPPOL-EN16931-R002", v => { Nordic(v); v.Notes.AddRange(["a", "b"]); }, P, at: "BT-22 Notes");
        Breaks("PEPPOL-EN16931-R003", v => { Nordic(v); v.BuyerReference = null; }, P, at: "BT-10 BuyerReference");
        Breaks("PEPPOL-EN16931-R010", v => v.Buyer.ElectronicAddress = null, P, at: "BT-49 Buyer.ElectronicAddress");
        Breaks("PEPPOL-EN16931-R020", v => v.Seller.ElectronicAddress = null, X, at: "BT-34 Seller.ElectronicAddress");
        Breaks("PEPPOL-EN16931-P0112", v => { Nordic(v); v.Type = InvoiceType.SelfBilled; }, P, at: "BT-3 Type");
        Breaks("PEPPOL-EN16931-R110", v => { v.Period = new(new(2026, 11, 1), null); v.Lines[0].Period = new(new(2026, 10, 1), null); }, P, at: "BT-134 Lines[0].Period");
        Breaks("PEPPOL-EN16931-R111", v => { v.Period = new(null, new(2026, 11, 1)); v.Lines[0].Period = new(null, new(2026, 12, 1)); }, P, at: "BT-135 Lines[0].Period");
        Breaks("PEPPOL-EN16931-R040", v => v.Allowances.Add(new() { Amount = 6, BaseAmount = 100, Percent = 5, Reason = "x", VatRate = 19 }), P, at: "BT-92 Allowances[0].Amount");
        Breaks("PEPPOL-EN16931-R041", v => v.Allowances.Add(new() { Amount = 5, Percent = 5, Reason = "x", VatRate = 19 }), P, at: "BT-93 Allowances[0].BaseAmount");
        Breaks("PEPPOL-EN16931-R042", v => v.Allowances.Add(new() { Amount = 5, BaseAmount = 100, Reason = "x", VatRate = 19 }), P, at: "BT-94 Allowances[0].Percent");
        Breaks("ARKKI-NATIONAL", v => (v.Seller.Address.Country, v.Buyer.Address.Country) = ("SE", "FI"), P, error: false, at: "- Seller.Address.Country");
        Breaks("BR-DE-1", v => v.Accounts.Clear(), X, at: "BG-16 PaymentMeans");
        Breaks("DE-R-001", v => v.Accounts.Clear(), P, at: "BG-16 PaymentMeans");
        Breaks("BR-DE-3", v => v.Seller.Address.Town = null, X, at: "BT-37 Seller.Address.Town");
        Breaks("BR-DE-4", v => v.Seller.Address.PostCode = null, X, at: "BT-38 Seller.Address.PostCode");
        Breaks("BR-DE-5", v => v.Seller.Contact.Name = null, X, at: "BT-41 Seller.Contact.Name");
        Breaks("BR-DE-6", v => v.Seller.Contact.Phone = null, X, at: "BT-42 Seller.Contact.Phone");
        Breaks("DE-R-007", v => v.Seller.Contact.Email = null, P, at: "BT-43 Seller.Contact.Email");
        Breaks("BR-DE-8", v => v.Buyer.Address.Town = null, X, at: "BT-52 Buyer.Address.Town");
        Breaks("BR-DE-9", v => v.Buyer.Address.PostCode = null, X, at: "BT-53 Buyer.Address.PostCode");
        Breaks("BR-DE-10", v => v.DeliveryAddress = new() { Country = "DE", PostCode = "1" }, X, at: "BT-77 DeliveryAddress.Town");
        Breaks("BR-DE-11", v => v.DeliveryAddress = new() { Country = "DE", Town = "Bonn" }, X, at: "BT-78 DeliveryAddress.PostCode");
        Breaks("BR-DE-15", v => { v.BuyerReference = null; v.OrderReference = "1"; }, X, at: "BT-10 BuyerReference");
        Breaks("BR-DE-17", v => v.Type = InvoiceType.Prepayment, X, error: false, at: "BT-3 Type");
        Breaks("BR-DE-18", v => v.PaymentTerms = "#SKONTO#TAGE=14#PROZENT=2,00#", X, at: "BT-20 PaymentTerms");
        Breaks("BR-DE-19", v => { v.PaymentMeans = "58"; v.Accounts[0] = new("12345678"); }, X, error: false, at: "BT-84 Accounts");
        Breaks("BR-DE-22", v => v.Attachments.AddRange([new("a") { FileName = "a.pdf", MediaType = "application/pdf", Content = [1] }, new("b") { FileName = "A.PDF", MediaType = "application/pdf", Content = [1] }]), X, at: "BT-125 Attachments");
        Breaks("BR-DE-26", v => v.Type = InvoiceType.Corrected, X, error: false, at: "BG-3 PrecedingInvoices");
        Breaks("BR-DE-27", v => v.Seller.Contact.Phone = "auf Anfrage", X, error: false, at: "BT-42 Seller.Contact.Phone");
        Breaks("BR-DE-28", v => v.Seller.Contact.Email = "erika", X, error: false, at: "BT-43 Seller.Contact.Email");
        Invoice skonto = Invoices.German();
        skonto.PaymentTerms = "Bei Zahlung in 14 Tagen 2 % Skonto\n#SKONTO#TAGE=14#PROZENT=2.00#\n";
        Equal("a right cash discount", "", string.Join("; ", InvoiceXml.Check(skonto, X)));
    }
}
