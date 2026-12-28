namespace Arkki.Pdf.Invoicing;

/// <content>The kinds of tax and the sums.</content>
internal sealed partial class InvoiceRules
{
    /// <summary>What the rules of each kind of tax are called: BR-S-02, BR-AE-05.</summary>
    private static string Family(VatCategory category) => category switch
    {
        VatCategory.IntraCommunity => "BR-IC", VatCategory.CanaryIslands => "BR-AF", VatCategory.CeutaMelilla => "BR-AG", _ => "BR-" + Codes.Of(category),
    };

    /// <summary>
    /// The rules of a kind of tax come in threes: one for where it is on a line, the next for a discount on the invoice and the third
    /// for a charge on it. This says which of them a use is, as 0, 1 or 2, with the place of the use.
    /// </summary>
    private IEnumerable<(VatCategory Category, decimal Rate, int Kind, string Path)> Uses() =>
        _v.Lines.Select((l, i) => (l.VatCategory, l.VatRate, 0, $"Lines[{Index(i)}]")).Concat(_v.Allowances.Select((a, i) => (a.VatCategory, a.VatRate, a.IsCharge ? 2 : 1, $"Allowances[{Index(i)}]")));

    private void Categories()
    {
        InvoiceParty seller = _v.Seller, buyer = _v.Buyer;
        bool registered = !No(seller.VatNumber) || !No(seller.TaxRegistration);
        List<(VatCategory Category, decimal Rate, int Kind, string Path)> uses = [.. Uses()];
        // Each rate is told once for a line and once for a discount or a charge, at the first place it is used.
        foreach ((VatCategory category, decimal rate, int kind, string path) in uses.DistinctBy(u => (u.Category, u.Rate, u.Kind)))
            Must(category switch { VatCategory.Standard => rate > 0, VatCategory.CanaryIslands or VatCategory.CeutaMelilla => rate >= 0, _ => rate == 0 }, $"{Family(category)}-0{Index(5 + kind)}",
                kind switch { 0 => "BT-152", 1 => "BT-96", _ => "BT-103" }, path + ".VatRate",
                $"The rate of the VAT category {Codes.Of(category)} is {N(rate)} %; it must be {(category == VatCategory.Standard ? "more than zero" : "zero")}.");
        foreach ((VatCategory category, _, int kind, _) in uses.DistinctBy(u => u.Category))
        {
            // The rule of who must be registered is numbered 02 for a line, 03 for a discount and 04 for a charge.
            string family = Family(category), code = Codes.Of(category), parties = $"{family}-0{Index(2 + kind)}";
            switch (category)
            {
                case VatCategory.OutsideScope:
                    Must(No(seller.VatNumber) && No(buyer.VatNumber), parties, No(seller.VatNumber) ? "BT-48" : "BT-31", No(seller.VatNumber) ? "Buyer.VatNumber" : "Seller.VatNumber", "An invoice outside the scope of tax has no VAT numbers.");
                    Must(uses.All(u => u.Category == VatCategory.OutsideScope), family + "-11", "BG-23", null, "Lines outside the scope of tax cannot be on the same invoice with others.");
                    break;
                case VatCategory.IntraCommunity or VatCategory.Export:
                    Must(!No(seller.VatNumber), parties, "BT-31", "Seller.VatNumber", $"The VAT category {code} needs the VAT number of the seller.");
                    break;
                default:
                    Must(registered, parties, "BT-31", "Seller.VatNumber", $"The VAT category {code} needs the VAT number of the seller, or another number of its tax registration.");
                    break;
            }
            if (category == VatCategory.ReverseCharge) Must(!No(buyer.VatNumber) || !No(buyer.CompanyId?.Value), parties, "BT-48", "Buyer.VatNumber", "Reverse charge needs the VAT number or the company number of the buyer.");
            if (category == VatCategory.IntraCommunity)
            {
                Must(!No(buyer.VatNumber), parties, "BT-48", "Buyer.VatNumber", "A sale to another country of the EU needs the VAT number of the buyer.");
                Must(_v.DeliveryDate is not null || _v.Period is not null, family + "-11", "BT-72", "DeliveryDate", "A sale to another country of the EU needs the day of delivery or the period.");
                Must(!No(_v.DeliveryAddress?.Country), family + "-12", "BT-80", "DeliveryAddress.Country", "A sale to another country of the EU needs the country of delivery.");
            }
            Must(category != VatCategory.Exempt || Codes.Exemption(_v, category) is not null, family + "-10", "BT-120", "VatExemptions", "The invoice does not say why a line is exempt from tax. Tell it in VatExemptions.");
        }
        for (int i = 0; i < _v.VatExemptions.Count; i++)
        {
            VatExemption exemption = _v.VatExemptions[i];
            Must(exemption.Code switch
            {
                null or "" => true, "VATEX-EU-AE" => exemption.Category == VatCategory.ReverseCharge, "VATEX-EU-IC" => exemption.Category == VatCategory.IntraCommunity, "VATEX-EU-G" => exemption.Category == VatCategory.Export,
                "VATEX-EU-O" => exemption.Category == VatCategory.OutsideScope, _ => exemption.Code.StartsWith("VATEX-", StringComparison.Ordinal),
            }, "BR-CL-22", "BT-121", $"VatExemptions[{Index(i)}].Code", $"The reason {exemption.Code} is not one for the VAT category {Codes.Of(exemption.Category)}.");
            if (No(exemption.Reason) && No(exemption.Code)) continue;
            // A message has one reason for each kind of tax that is on the invoice and has no rate. Another is not written, which is told, for it is easy to take it for sent.
            string code = Codes.Of(exemption.Category), path = $"VatExemptions[{Index(i)}]";
            if (Taxed(exemption.Category) || exemption.Category == VatCategory.ZeroRated) Must(false, "ARKKI-EXEMPTION", "BT-120", path, $"The VAT category {code} has a rate, and no message has a reason for it, so the reason is left out.", false);
            else if (!uses.Any(u => u.Category == exemption.Category)) Must(false, "ARKKI-EXEMPTION", "BT-120", path, $"Nothing on the invoice is in the VAT category {code}, so the reason for it is left out.", false);
            else Must(_v.VatExemptions.FindIndex(e => e.Category == exemption.Category && (!No(e.Reason) || !No(e.Code))) == i, "ARKKI-EXEMPTION", "BT-120", path, $"The VAT category {code} has a reason before this one, and a message has one, so this one is left out.", false);
        }
    }

    private void Sums()
    {
        Must(Decimals(_v.Prepaid), "BR-DEC-16", "BT-113", "Prepaid", "What is paid already has more than two decimals.");
        Must(Decimals(_v.Rounding), "BR-DEC-17", "BT-114", "Rounding", "The rounding has more than two decimals.");
        if (_v.Totals is not { } sums || _v.Lines.Any(l => l.PriceQuantity <= 0)) return;
        InvoiceTotals right = _v.CalculateTotals();
        Same(sums.Lines, right.Lines, "BR-CO-10", "BR-DEC-09", "BT-106", "Totals.Lines", "The sum of the lines");
        Same(sums.Allowances, right.Allowances, "BR-CO-11", "BR-DEC-10", "BT-107", "Totals.Allowances", "The sum of the discounts");
        Same(sums.Charges, right.Charges, "BR-CO-12", "BR-DEC-11", "BT-108", "Totals.Charges", "The sum of the charges");
        Same(sums.Net, sums.Lines - sums.Allowances + sums.Charges, "BR-CO-13", "BR-DEC-12", "BT-109", "Totals.Net", "The total without tax");
        Same(sums.Vat, sums.VatBreakdown.Sum(t => t.Tax), "BR-CO-14", "BR-DEC-13", "BT-110", "Totals.Vat", "The tax");
        Same(sums.Gross, sums.Net + sums.Vat, "BR-CO-15", "BR-DEC-14", "BT-112", "Totals.Gross", "The total with tax");
        Same(sums.Payable, sums.Gross - _v.Prepaid + _v.Rounding, "BR-CO-16", "BR-DEC-18", "BT-115", "Totals.Payable", "The amount to pay");
        Must(sums.VatBreakdown.Count > 0 || _v.Lines.Count == 0, "BR-CO-18", "BG-23", "Totals.VatBreakdown", "The tax is not broken down by category and rate.");
        foreach (VatSubtotal t in right.VatBreakdown)
        {
            string what = $"the VAT category {Codes.Of(t.Category)} at {N(t.Rate)} %";
            List<int> stated = [.. Enumerable.Range(0, sums.VatBreakdown.Count).Where(i => sums.VatBreakdown[i].Category == t.Category && sums.VatBreakdown[i].Rate == t.Rate)];
            if (stated.Count != 1) Must(false, Family(t.Category) + "-01", "BG-23", "Totals.VatBreakdown", $"The breakdown of the tax has {Index(stated.Count)} rows for {what}, not one.");
            else Must(Taxed(t.Category) ? Math.Abs(sums.VatBreakdown[stated[0]].Base - t.Base) < 1 : sums.VatBreakdown[stated[0]].Base == t.Base, Family(t.Category) + "-08", "BT-116", $"Totals.VatBreakdown[{Index(stated[0])}].Base",
                $"The base of {what} is {N(sums.VatBreakdown[stated[0]].Base)}, and the lines make {N(t.Base)}.");
        }
        for (int i = 0; i < sums.VatBreakdown.Count; i++)
        {
            VatSubtotal t = sums.VatBreakdown[i];
            string row = $"Totals.VatBreakdown[{Index(i)}]";
            Must(Decimals(t.Base), "BR-DEC-19", "BT-116", row + ".Base", $"The base of the VAT category {Codes.Of(t.Category)} at {N(t.Rate)} % has more than two decimals.");
            Must(Decimals(t.Tax), "BR-DEC-20", "BT-117", row + ".Tax", $"The tax of the VAT category {Codes.Of(t.Category)} at {N(t.Rate)} % has more than two decimals.");
            if (!Taxed(t.Category)) Must(t.Tax == 0, Family(t.Category) + "-09", "BT-117", row + ".Tax", $"The VAT category {Codes.Of(t.Category)} has a tax of {N(t.Tax)}, and it has none.");
            else Must(Math.Abs(t.Tax - t.Base * t.Rate / 100) < 1, "BR-CO-17", "BT-117", row + ".Tax", $"The tax of {N(t.Base)} at {N(t.Rate)} % is told to be {N(t.Tax)}, and it is {N(Invoice.Round(t.Base * t.Rate / 100))}.");
        }
    }

    private static bool Taxed(VatCategory category) => category is VatCategory.Standard or VatCategory.CanaryIslands or VatCategory.CeutaMelilla;

    /// <summary>A sum that the message tells and the invoice makes: the two agree, and the told one has cents and no less.</summary>
    private void Same(decimal stated, decimal right, string rule, string decimals, string term, string path, string what)
    {
        Must(stated == right, rule, term, path, $"{what} is told to be {N(stated)}, and it is {N(right)}.");
        Must(Decimals(stated), decimals, term, path, $"{what} has more than two decimals.");
    }
}
