using System.Text;
using System.Xml.Linq;
using Arkki.Pdf.Invoicing;
using static Arkki.Tests.Assert;

namespace Arkki.Tests;

/// <summary>
/// The arithmetic of an invoice where it is easy to get wrong: halves of a cent, the tax of several rates, discounts and charges on
/// both levels, rows that take back, credit notes, what is paid already and the rounding of the sum, and numbers of many decimals.
/// Each invoice is counted by hand here, written in every format and read back.
/// </summary>
internal static class InvoiceSumsTests
{
    private static readonly InvoiceFormat[] Formats = Enum.GetValues<InvoiceFormat>();

    public static void Run()
    {
        Halves();
        Rates();
        Negative();
        Credit();
        PaidAndRounded();
        Kinds();
        Decimals();
        SecondCurrency();
        Named();
    }

    /// <summary>A German invoice without its line, to put others on.</summary>
    private static Invoice Empty(InvoiceType type = InvoiceType.Invoice)
    {
        Invoice v = Invoices.German();
        v.Type = type;
        v.Lines.Clear();
        return v;
    }

    private static InvoiceLine Line(decimal quantity, decimal price, decimal rate, decimal per = 1, VatCategory category = VatCategory.Standard) =>
        new() { Name = "Ware", Quantity = quantity, UnitPrice = price, PriceQuantity = per, VatCategory = category, VatRate = rate };

    private static string Money(decimal amount) => amount.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
    private static string Number(decimal amount) => amount.ToString("0.############", System.Globalization.CultureInfo.InvariantCulture);
    private static string Tax(InvoiceTotals t) => string.Join(' ', t.VatBreakdown.Select(v => $"{v.Category}/{Number(v.Rate)}:{Money(v.Base)}:{Money(v.Tax)}"));
    private static string Sums(InvoiceTotals t) => $"{Money(t.Lines)} -{Money(t.Allowances)} +{Money(t.Charges)} ={Money(t.Net)} +{Money(t.Vat)} ={Money(t.Gross)} pay {Money(t.Payable)}";
    private static XElement Xml(Invoice invoice, InvoiceFormat format) => XElement.Parse(Encoding.UTF8.GetString(InvoiceXml.Write(invoice, format)));
    private static string[] All(XElement root, string name) => [.. root.Descendants().Where(e => e.Name.LocalName == name).Select(e => e.Value)];

    /// <summary>
    /// The invoice is right for every format, and each message says the sums that were counted by hand and gives them back.
    /// Only errors count: a German invoice has no operators, and Finvoice says so.
    /// </summary>
    private static void Everywhere(string name, Func<Invoice> make, string sums, string tax, string nets)
    {
        Equal($"{name}: the sums", sums, Sums(make().CalculateTotals()));
        Equal($"{name}: the tax", tax, Tax(make().CalculateTotals()));
        Equal($"{name}: the rows", nets, string.Join(' ', make().Lines.Select(l => Money(l.CalculateNet()))));
        foreach (InvoiceFormat format in Formats)
        {
            Invoice sent = make();
            Equal($"{name}, {format}: nothing wrong", "", string.Join("; ", InvoiceRulesTests.Issues(sent, format).Where(i => i.IsError)));
            Invoice back = InvoiceXml.Read(InvoiceXml.Write(sent, format)).Invoice;
            Equal($"{name}, {format}: the sums come back", sums + " | " + tax, Sums(back.Totals!) + " | " + Tax(back.Totals!));
            Equal($"{name}, {format}: and the rows", nets, string.Join(' ', back.Lines.Select(l => Money(l.NetAmount ?? -1))));
            Equal($"{name}, {format}: with their quantities and prices", string.Join(' ', sent.Lines.Select(l => $"{Number(l.Quantity)}x{Number(l.UnitPrice)}/{Number(l.PriceQuantity)}")),
                string.Join(' ', back.Lines.Select(l => $"{Number(l.Quantity)}x{Number(l.UnitPrice)}/{Number(l.PriceQuantity)}")));
            Equal($"{name}, {format}: what was read is right too", "", string.Join("; ", InvoiceRulesTests.Issues(back, format).Where(i => i.IsError)));
        }
    }

    private static void Halves()
    {
        // A half goes away from zero, each row by itself, and a row is rounded before it is added to the others.
        Everywhere("halves of a cent on the rows", () =>
        {
            Invoice v = Empty();
            v.Lines.AddRange([Line(3, 0.335m, 24), Line(-3, 0.335m, 24), Line(7, 10, 24, per: 3), Line(1, 2, 24, per: 3), Line(0.5m, 0.01m, 24), Line(1, 0.004m, 24)]);
            return v;
        }, "24.01 -0.00 +0.00 =24.01 +5.76 =29.77 pay 29.77", "Standard/24:24.01:5.76", "1.01 -1.01 23.33 0.67 0.01 0.00");

        // The tax is counted once on the sum of a rate, and rounded then: three rows of ten cents make seven cents of tax, not six.
        Everywhere("halves of a cent in the tax", () =>
        {
            Invoice v = Empty();
            v.Lines.AddRange([Line(1, 0.10m, 24), Line(1, 0.10m, 24), Line(1, 0.10m, 24), Line(1, 0.50m, 25), Line(1, 12.50m, 25.5m)]);
            return v;
        }, "13.30 -0.00 +0.00 =13.30 +3.39 =16.69 pay 16.69", "Standard/25.5:12.50:3.19 Standard/25:0.50:0.13 Standard/24:0.30:0.07", "0.10 0.10 0.10 0.50 12.50");
        Equal("a half of a cent of tax below zero goes away from zero too", -0.13m, new Func<Invoice>(() => { Invoice v = Empty(); v.Lines.Add(Line(-1, 0.50m, 25)); return v; })().CalculateTotals().Vat);
    }

    /// <summary>Three rates, with a discount and a charge on a row and three on the invoice, each counted into the tax of its own rate.</summary>
    internal static Invoice Mixed()
    {
        Invoice v = Empty();
        InvoiceLine first = Line(10, 12.345m, 25.5m);
        first.Allowances.Add(new() { Amount = 12.35m, BaseAmount = 123.45m, Percent = 10, Reason = "Rabatt" });
        first.Allowances.Add(new() { IsCharge = true, Amount = 2.50m, Reason = "Verpackung" });
        v.Lines.AddRange([first, Line(4, 25, 14), Line(1, 20, 0, category: VatCategory.ZeroRated)]);
        v.Allowances.Add(new() { Amount = 10, BaseAmount = 200, Percent = 5, Reason = "Treuerabatt", VatRate = 25.5m });
        v.Allowances.Add(new() { IsCharge = true, Amount = 5, Reason = "Fracht", ReasonCode = "FC", VatRate = 14 });
        v.Allowances.Add(new() { IsCharge = true, Amount = 1, Reason = "Pfand", VatCategory = VatCategory.ZeroRated });
        return v;
    }

    private static void Rates()
    {
        Everywhere("three rates with discounts and charges", Mixed, "233.60 -10.00 +6.00 =229.60 +41.12 =270.72 pay 270.72", "Standard/25.5:103.60:26.42 Standard/14:105.00:14.70 ZeroRated/0:21.00:0.00", "113.60 100.00 20.00");
        foreach (InvoiceFormat format in Formats)
        {
            Invoice back = InvoiceXml.Read(InvoiceXml.Write(Mixed(), format)).Invoice;
            Equal($"{format}: the discounts and charges of a row come back", "-12.35(10% of 123.45) +2.50", string.Join(' ', back.Lines[0].Allowances.Select(a => (a.IsCharge ? "+" : "-") + Money(a.Amount) + (a.Percent is { } p ? $"({Number(p)}% of {Money(a.BaseAmount ?? 0)})" : ""))));
            // Finvoice has its discounts before its charges, so the three of the invoice are told apart by what they are.
            Equal($"{format}: and those of the invoice, each with its tax", "+1.00 ZeroRated/0, +5.00 Standard/14, -10.00 Standard/25.5",
                string.Join(", ", back.Allowances.Select(a => $"{(a.IsCharge ? "+" : "-")}{Money(a.Amount)} {a.VatCategory}/{Number(a.VatRate)}").Order(StringComparer.Ordinal)));
        }
        // A discount that is all a rate has, and one that takes a rate to nothing.
        Everywhere("a discount in a rate of its own, and one that takes all", () =>
        {
            Invoice v = Empty();
            v.Lines.AddRange([Line(1, 100, 19), Line(1, 40, 7)]);
            v.Allowances.Add(new() { Amount = 40, Reason = "Gutschein", VatRate = 7 });
            v.Allowances.Add(new() { Amount = 5, Reason = "Kulanz", VatCategory = VatCategory.ZeroRated });
            return v;
        }, "140.00 -45.00 +0.00 =95.00 +19.00 =114.00 pay 114.00", "Standard/19:100.00:19.00 Standard/7:0.00:0.00 ZeroRated/0:-5.00:0.00", "100.00 40.00");
    }

    private static void Negative()
    {
        // Something taken back on an ordinary invoice: the quantity is negative, and so may the whole of one rate be.
        Everywhere("rows that take back", () =>
        {
            Invoice v = Empty();
            v.Lines.AddRange([Line(1, 100, 25.5m), Line(-1, 30, 25.5m), Line(-1, 14, 14)]);
            return v;
        }, "56.00 -0.00 +0.00 =56.00 +15.89 =71.89 pay 71.89", "Standard/25.5:70.00:17.85 Standard/14:-14.00:-1.96", "100.00 -30.00 -14.00");
        Invoice price = Empty();
        price.Lines.Add(Line(1, -30, 19));
        Equal("a negative price is refused, and the way out is told", "BR-27 BT-146 Lines[0].UnitPrice", string.Join(' ', InvoiceRulesTests.Issues(price, InvoiceFormat.FacturX).Select(i => $"{i.Rule} {i.Term} {i.Path}")));
    }

    private static void Credit()
    {
        // A credit note is positive in the model and in the European formats, and a row of it that gives back is negative there.
        static Invoice Note()
        {
            Invoice v = Empty(InvoiceType.CreditNote);
            v.PrecedingInvoices.Add(new("R-0", new(2026, 10, 1)));
            v.Lines.AddRange([Line(1, 100, 25.5m), Line(-1, 20, 25.5m)]);
            (v.Prepaid, v.Rounding) = (0.40m, 0.02m);
            v.Allowances.Add(new() { Amount = 10, Reason = "Rabatt", VatRate = 25.5m });
            return v;
        }
        Everywhere("a credit note with a row the other way", Note, "80.00 -10.00 +0.00 =70.00 +17.85 =87.85 pay 87.47", "Standard/25.5:70.00:17.85", "100.00 -20.00");
        XElement fin = Xml(Note(), InvoiceFormat.Finvoice);
        Equal("Finvoice turns every sign of a credit note, and no price",
            "-1 1|100,00 20,00|-100,00 20,00|-80,00|-10,00|-70,00|-17,85|-87,85|-0,02|-0,40|-87,47",
            string.Join('|', new[] { "InvoicedQuantity", "UnitPriceAmount", "RowVatExcludedAmount", "RowsTotalVatExcludedAmount", "DiscountsTotalVatExcludedAmount", "InvoiceTotalVatExcludedAmount", "InvoiceTotalVatAmount", "InvoiceTotalVatIncludedAmount",
                "InvoiceTotalRoundoffAmount", "InvoicePaidAmount", "EpiInstructedAmount" }.Select(n => string.Join(' ', All(fin, n)))));
        foreach (InvoiceFormat format in Formats.Where(f => f != InvoiceFormat.Finvoice))
            Check($"{format}: a credit note has no negative sum", !Xml(Note(), format).Descendants().Any(e => e.Name.LocalName.EndsWith("Amount", StringComparison.Ordinal) && e.Value.StartsWith('-') && e.Name.LocalName is not ("LineExtensionAmount" or "LineTotalAmount")));
        foreach (InvoiceFormat format in Formats)
        {
            Invoice back = InvoiceXml.Read(InvoiceXml.Write(Note(), format)).Invoice;
            Equal($"{format}: a credit note comes back as it was", (InvoiceType.CreditNote, 0.40m, 0.02m, 10m, "R-0"), (back.Type, back.Prepaid, back.Rounding, back.Allowances.Single().Amount, back.PrecedingInvoices.Single().Number));
        }
    }

    private static void PaidAndRounded()
    {
        // What is left to pay is the total less what is paid, and then rounded as the invoice says: 124.88 - 24.00 + 0.12.
        static Invoice Rounded(decimal prepaid, decimal rounding)
        {
            Invoice v = Empty();
            v.Lines.Add(Line(1, 99.90m, 25));
            (v.Prepaid, v.Rounding) = (prepaid, rounding);
            return v;
        }
        Everywhere("paid in part, and rounded up", () => Rounded(24, 0.12m), "99.90 -0.00 +0.00 =99.90 +24.98 =124.88 pay 101.00", "Standard/25:99.90:24.98", "99.90");
        Everywhere("rounded down", () => Rounded(0, -0.88m), "99.90 -0.00 +0.00 =99.90 +24.98 =124.88 pay 124.00", "Standard/25:99.90:24.98", "99.90");
        Everywhere("paid in full", () => { Invoice v = Rounded(124.88m, 0); v.DueDate = null; return v; }, "99.90 -0.00 +0.00 =99.90 +24.98 =124.88 pay 0.00", "Standard/25:99.90:24.98", "99.90");
        foreach (InvoiceFormat format in Formats)
        {
            Invoice back = InvoiceXml.Read(InvoiceXml.Write(Rounded(24, 0.12m), format)).Invoice;
            Equal($"{format}: what is paid and the rounding come back", (24m, 0.12m), (back.Prepaid, back.Rounding));
            Equal($"{format}: nothing is asked of an invoice that is paid", "", string.Join(' ', InvoiceRulesTests.Issues(Rounded(124.88m, 0), format).Where(i => i.Rule == "BR-CO-25").Select(i => i.Rule)));
        }
        Equal("where the amounts are in each message", "24.00 0.12 101.00|24.00 0.12 101.00|24,00 0,12 101,00",
            string.Join('|', new[] { (InvoiceFormat.PeppolBis, "PrepaidAmount PayableRoundingAmount PayableAmount"), (InvoiceFormat.FacturX, "TotalPrepaidAmount RoundingAmount DuePayableAmount"), (InvoiceFormat.Finvoice, "InvoicePaidAmount InvoiceTotalRoundoffAmount EpiInstructedAmount") }
                .Select(f => string.Join(' ', f.Item2.Split(' ').Select(n => All(Xml(Rounded(24, 0.12m), f.Item1), n).Single())))));
        // A message of another sender whose amount to pay forgets the rounding.
        Invoice stated = Rounded(24, 0.12m);
        stated.Totals = stated.CalculateTotals() with { Payable = 100.88m };
        Equal("an amount to pay without its rounding is found", "BR-CO-16 BT-115 Totals.Payable", string.Join(' ', InvoiceRulesTests.Issues(stated, InvoiceFormat.FacturX).Select(i => $"{i.Rule} {i.Term} {i.Path}")));
    }

    private static void Kinds()
    {
        // Tax at a rate, reverse charge and an exemption on one invoice: each has its row in the breakdown, and only the first has tax.
        static Invoice Three()
        {
            Invoice v = Empty();
            v.Lines.AddRange([Line(1, 100, 19), Line(1, 50, 0, category: VatCategory.ReverseCharge), Line(1, 30, 0, category: VatCategory.Exempt)]);
            v.VatExemptions.Add(new(VatCategory.Exempt, "Steuerfrei nach § 4 Nr. 21 UStG", "VATEX-EU-132"));
            v.Allowances.Add(new() { Amount = 5, Reason = "Rabatt", VatCategory = VatCategory.ReverseCharge });
            return v;
        }
        Everywhere("three kinds of tax", Three, "180.00 -5.00 +0.00 =175.00 +19.00 =194.00 pay 194.00", "Standard/19:100.00:19.00 Exempt/0:30.00:0.00 ReverseCharge/0:45.00:0.00", "100.00 50.00 30.00");
        foreach (InvoiceFormat format in Formats)
        {
            Invoice back = InvoiceXml.Read(InvoiceXml.Write(Three(), format)).Invoice;
            Equal($"{format}: the reason that was given comes back, and the one Arkki knows is not made a given one", "Exempt:Steuerfrei nach § 4 Nr. 21 UStG:VATEX-EU-132", string.Join(' ', back.VatExemptions.Select(e => $"{e.Category}:{e.Reason}:{e.Code}")));
        }

        // The rules of a kind of tax are numbered apart for a row, for a discount and for a charge.
        static string Found(Action<Invoice> change)
        {
            Invoice v = Invoices.German();
            change(v);
            return string.Join(", ", InvoiceRulesTests.Issues(v, InvoiceFormat.FacturX).Select(i => $"{i.Rule} {i.Term} {i.Path}"));
        }
        Equal("a rate of zero on a discount", "BR-S-06 BT-96 Allowances[0].VatRate", Found(v => v.Allowances.Add(new() { Amount = 1, Reason = "x" })));
        Equal("and on a charge", "BR-S-07 BT-103 Allowances[0].VatRate", Found(v => v.Allowances.Add(new() { IsCharge = true, Amount = 1, Reason = "x" })));
        Equal("a rate on a discount that is exempt", "BR-E-06 BT-96 Allowances[0].VatRate", Found(v => { v.Allowances.Add(new() { Amount = 1, Reason = "x", VatCategory = VatCategory.Exempt, VatRate = 19 }); v.VatExemptions.Add(new(VatCategory.Exempt, "§ 4")); }));
        Equal("a rate is told once for the rows and once for the charges it is on", "BR-AE-05 BT-152 Lines[0].VatRate, BR-AE-07 BT-103 Allowances[1].VatRate", Found(v =>
        {
            (v.Lines[0].VatCategory, v.Lines[0].VatRate) = (VatCategory.ReverseCharge, 5);
            v.Lines.Add(new() { Name = "y", VatCategory = VatCategory.ReverseCharge, VatRate = 5 });
            v.Allowances.Add(new() { Amount = 1, Reason = "x", VatCategory = VatCategory.ReverseCharge });
            v.Allowances.Add(new() { IsCharge = true, Amount = 1, Reason = "x", VatCategory = VatCategory.ReverseCharge, VatRate = 5 });
            v.Allowances.Add(new() { IsCharge = true, Amount = 2, Reason = "x", VatCategory = VatCategory.ReverseCharge, VatRate = 5 });
        }));
        Equal("a seller without a tax number: by the row for the rows' kind, by the discount for a kind only a discount has", "BR-S-02 BT-31 Seller.VatNumber, BR-Z-03 BT-31 Seller.VatNumber", Found(v =>
        {
            (v.Seller.VatNumber, v.Seller.CompanyId) = (null, new("HRB 1"));
            v.Allowances.Add(new() { Amount = 1, Reason = "x", VatCategory = VatCategory.ZeroRated });
        }));
        Equal("outside the scope of tax with a VAT number of the buyer only", "BR-O-02 BT-48 Buyer.VatNumber", Found(v => { (v.Lines[0].VatCategory, v.Lines[0].VatRate, v.Seller.VatNumber, v.Seller.CompanyId) = (VatCategory.OutsideScope, 0, null, new("HRB 1")); }));
    }

    private static void Decimals()
    {
        // Quantities and prices have as many decimals as they have; only the amounts are in cents.
        static Invoice Fine()
        {
            Invoice v = Empty();
            v.Lines.AddRange([Line(0.333333m, 3.000003m, 19), Line(1234.5678m, 0.00012345m, 19), Line(250, 12.3456789m, 19, per: 1000)]);
            return v;
        }
        foreach (InvoiceFormat format in Formats.Where(f => f != InvoiceFormat.Finvoice))
        {
            Invoice back = InvoiceXml.Read(InvoiceXml.Write(Fine(), format)).Invoice;
            Equal($"{format}: every decimal of a quantity and a price comes back", "0.333333x3.000003/1=1.00 1234.5678x0.00012345/1=0.15 250x12.3456789/1000=3.09",
                string.Join(' ', back.Lines.Select(l => $"{Number(l.Quantity)}x{Number(l.UnitPrice)}/{Number(l.PriceQuantity)}={Money(l.NetAmount ?? -1)}")));
            Equal($"{format}: and the sums are right", "", string.Join("; ", InvoiceRulesTests.Issues(back, format)));
        }
        Equal("Finvoice has five decimals in a price, and says which rows have more", "ARKKI-FINVOICE-PRICE Lines[0].UnitPrice, ARKKI-FINVOICE-PRICE Lines[1].UnitPrice, ARKKI-FINVOICE-PRICE Lines[2].UnitPrice",
            string.Join(", ", InvoiceRulesTests.Issues(Fine(), InvoiceFormat.Finvoice).Where(i => i.IsError).Select(i => $"{i.Rule} {i.Path}")));

        // An amount with a third decimal is told by the rule of that very amount.
        static string Found(Action<Invoice> change, InvoiceFormat format = InvoiceFormat.FacturX)
        {
            Invoice v = Invoices.German();
            change(v);
            return string.Join(", ", InvoiceRulesTests.Issues(v, format).Where(i => i.Rule.StartsWith("BR-DEC", StringComparison.Ordinal)).Select(i => $"{i.Rule} {i.Term} {i.Path}"));
        }
        Equal("a discount", "BR-DEC-01 BT-92 Allowances[0].Amount", Found(v => v.Allowances.Add(new() { Amount = 1.005m, Reason = "x", VatRate = 19 })));
        Equal("what a discount is taken of", "BR-DEC-02 BT-93 Allowances[0].BaseAmount", Found(v => v.Allowances.Add(new() { Amount = 1, BaseAmount = 10.001m, Percent = 10, Reason = "x", VatRate = 19 })));
        Equal("a charge", "BR-DEC-05 BT-99 Allowances[0].Amount", Found(v => v.Allowances.Add(new() { IsCharge = true, Amount = 1.005m, Reason = "x", VatRate = 19 })));
        Equal("what a charge is taken of", "BR-DEC-06 BT-100 Allowances[0].BaseAmount", Found(v => v.Allowances.Add(new() { IsCharge = true, Amount = 1, BaseAmount = 10.001m, Percent = 10, Reason = "x", VatRate = 19 })));
        Equal("a discount of a row", "BR-DEC-24 BT-136 Lines[0].Allowances[0].Amount", Found(v => v.Lines[0].Allowances.Add(new() { Amount = 1.005m, Reason = "x" })));
        Equal("what it is taken of", "BR-DEC-25 BT-137 Lines[0].Allowances[0].BaseAmount", Found(v => v.Lines[0].Allowances.Add(new() { Amount = 1, BaseAmount = 10.001m, Percent = 10, Reason = "x" })));
        Equal("a charge of a row", "BR-DEC-27 BT-141 Lines[0].Allowances[0].Amount", Found(v => v.Lines[0].Allowances.Add(new() { IsCharge = true, Amount = 1.005m, Reason = "x" })));
        Equal("what that is taken of", "BR-DEC-28 BT-142 Lines[0].Allowances[0].BaseAmount", Found(v => v.Lines[0].Allowances.Add(new() { IsCharge = true, Amount = 1, BaseAmount = 10.001m, Percent = 10, Reason = "x" })));
        Equal("what is paid, and the rounding", "BR-DEC-16 BT-113 Prepaid, BR-DEC-17 BT-114 Rounding", Found(v => (v.Prepaid, v.Rounding) = (0.001m, 0.001m)));
        Equal("each sum that a message tells", "BR-DEC-09 BT-106 Totals.Lines, BR-DEC-10 BT-107 Totals.Allowances, BR-DEC-11 BT-108 Totals.Charges, BR-DEC-12 BT-109 Totals.Net, BR-DEC-13 BT-110 Totals.Vat, BR-DEC-14 BT-112 Totals.Gross, BR-DEC-18 BT-115 Totals.Payable, "
            + "BR-DEC-19 BT-116 Totals.VatBreakdown[0].Base, BR-DEC-20 BT-117 Totals.VatBreakdown[0].Tax",
            Found(v => v.Totals = new() { Lines = 100.001m, Allowances = 0.001m, Charges = 0.001m, Net = 100.001m, Vat = 19.001m, Gross = 119.002m, Payable = 119.002m, VatBreakdown = [new(VatCategory.Standard, 19, 100.001m, 19.001m)] }));

        // The amount of a row may be two cents from what its quantity and price make, counted from before any rounding.
        static string Stated(decimal amount, InvoiceFormat format)
        {
            Invoice v = Empty();
            InvoiceLine line = Line(1, 1.025m, 19);
            line.NetAmount = amount;
            v.Lines.Add(line);
            return string.Join(' ', InvoiceRulesTests.Issues(v, format).Select(i => (i.IsError ? "" : "warning ") + i.Rule));
        }
        Equal("a row's amount within two cents", "", Stated(1.04m, InvoiceFormat.PeppolBis) + Stated(1.01m, InvoiceFormat.XRechnungCii));
        Equal("and beyond them, also when the nearest cent is within", "PEPPOL-EN16931-R120|PEPPOL-EN16931-R120|warning ARKKI-LINE-NET", Stated(1.05m, InvoiceFormat.PeppolBis) + "|" + Stated(1.00m, InvoiceFormat.XRechnungUbl) + "|" + Stated(1.05m, InvoiceFormat.FacturX));
    }

    /// <summary>The model has the tax in the currency of the invoice only. A message that tells it in a second one is read, and what was left is told.</summary>
    private static void SecondCurrency()
    {
        string ubl = Encoding.UTF8.GetString(InvoiceXml.Write(Invoices.German(), InvoiceFormat.PeppolBis));
        Check("the test finds its places in UBL", ubl.Contains("<cbc:DocumentCurrencyCode>EUR</cbc:DocumentCurrencyCode>") && ubl.Contains("<cac:TaxTotal>"));
        InvoiceMessage two = InvoiceXml.Read(Encoding.UTF8.GetBytes(ubl.Replace("<cbc:DocumentCurrencyCode>EUR</cbc:DocumentCurrencyCode>", "<cbc:DocumentCurrencyCode>EUR</cbc:DocumentCurrencyCode><cbc:TaxCurrencyCode>SEK</cbc:TaxCurrencyCode>")
            .Replace("<cac:TaxTotal>", "<cac:TaxTotal><cbc:TaxAmount currencyID=\"SEK\">216.00</cbc:TaxAmount></cac:TaxTotal><cac:TaxTotal>")));
        Equal("UBL: the tax is the one in the currency of the invoice", 19m, two.Invoice.Totals!.Vat);
        Equal("UBL: and the other one is told as not read", "Invoice/TaxCurrencyCode, Invoice/TaxTotal/TaxAmount", string.Join(", ", two.NotRead));
        Equal("UBL: the invoice is right without it", "", string.Join("; ", InvoiceRulesTests.Issues(two.Invoice, InvoiceFormat.PeppolBis)));

        string cii = Encoding.UTF8.GetString(InvoiceXml.Write(Invoices.German(), InvoiceFormat.FacturX));
        Check("the test finds its places in CII", cii.Contains("<ram:InvoiceCurrencyCode>EUR</ram:InvoiceCurrencyCode>") && cii.Contains("<ram:TaxTotalAmount currencyID=\"EUR\">19.00</ram:TaxTotalAmount>"));
        InvoiceMessage other = InvoiceXml.Read(Encoding.UTF8.GetBytes(cii.Replace("<ram:InvoiceCurrencyCode>EUR</ram:InvoiceCurrencyCode>", "<ram:TaxCurrencyCode>SEK</ram:TaxCurrencyCode><ram:InvoiceCurrencyCode>EUR</ram:InvoiceCurrencyCode>")
            .Replace("<ram:TaxTotalAmount currencyID=\"EUR\">19.00</ram:TaxTotalAmount>", "<ram:TaxTotalAmount currencyID=\"SEK\">216.00</ram:TaxTotalAmount><ram:TaxTotalAmount currencyID=\"EUR\">19.00</ram:TaxTotalAmount>")));
        Equal("CII: the tax is the one in the currency of the invoice, wherever it stands", 19m, other.Invoice.Totals!.Vat);
        Check("CII: and the other one is told as not read", other.NotRead.Any(p => p.EndsWith("/TaxCurrencyCode", StringComparison.Ordinal)) && other.NotRead.Any(p => p.EndsWith("/TaxTotalAmount", StringComparison.Ordinal)), string.Join(", ", other.NotRead));
    }

    /// <summary>What only one format has a place for is said when the invoice goes to another.</summary>
    private static void Named()
    {
        static string Found(Action<Invoice> change, InvoiceFormat format)
        {
            Invoice v = Invoices.German();
            (v.Seller.Address.Country, v.Buyer.Address.Country) = ("FI", "EE");
            change(v);
            return string.Join(", ", InvoiceRulesTests.Issues(v, format).Select(i => $"{(i.IsError ? "" : "warning ")}{i.Rule} {i.Term} {i.Path}"));
        }
        Equal("interest on late payment that the terms do not say", "warning ARKKI-LATE-INTEREST  LateInterestPercent", Found(v => (v.LateInterestPercent, v.PaymentTerms) = (10.5m, "14 päivää netto"), InvoiceFormat.PeppolBis));
        Equal("and that they say, with a comma or a point", "", Found(v => (v.LateInterestPercent, v.PaymentTerms) = (10.5m, "14 pv netto, viivästyskorko 10,5 %"), InvoiceFormat.PeppolBis)
            + Found(v => (v.LateInterestPercent, v.PaymentTerms) = (10.5m, "14 days net, interest 10.5 %"), InvoiceFormat.FacturX) + Found(v => (v.LateInterestPercent, v.PaymentTerms) = (10.5m, "14 pv netto"), InvoiceFormat.Finvoice).Replace("warning ARKKI-FINVOICE-ADDRESS  Seller.Operator", ""));
        Equal("a direct debit in Peppol, whose mandate the model has no place for", "PEPPOL-EN16931-R061 BT-89 PaymentMeans", Found(v => v.PaymentMeans = "59", InvoiceFormat.PeppolBis));
        Equal("and in a format that does not ask for the mandate", "", Found(v => v.PaymentMeans = "59", InvoiceFormat.FacturX));
        Equal("an attachment whose identifier Finvoice has no place for", "warning ARKKI-FINVOICE-ATTACHMENT  Attachments[0].Id",
            Found(v => v.Attachments.Add(new("T-1", "Tuntilista") { Link = "https://example.com/t1" }), InvoiceFormat.Finvoice).Replace(", warning ARKKI-FINVOICE-ADDRESS  Seller.Operator", ""));
        Equal("a reason for no tax that no message would carry: for a rate, for a kind that is not there, and a second one",
            "warning ARKKI-EXEMPTION BT-120 VatExemptions[0], warning ARKKI-EXEMPTION BT-120 VatExemptions[1], warning ARKKI-EXEMPTION BT-120 VatExemptions[3]", Found(v =>
            {
                v.Lines.Add(new() { Name = "y", VatCategory = VatCategory.Exempt });
                v.VatExemptions.AddRange([new(VatCategory.Standard, "Outo"), new(VatCategory.Export, "Vienti"), new(VatCategory.Exempt, "AVL 37 §"), new(VatCategory.Exempt, null, "VATEX-EU-132"), new(VatCategory.Exempt, " ")]);
            }, InvoiceFormat.FacturX));
        Equal("and one that has only an identifier", "", Found(v => v.Attachments.Add(new("T-1") { Link = "https://example.com/t1" }), InvoiceFormat.Finvoice).Replace("warning ARKKI-FINVOICE-ADDRESS  Seller.Operator", ""));
    }
}
