namespace Arkki.Pdf.Invoicing;

/// <content>The kinds of tax and the sums.</content>
internal sealed partial class InvoiceRules
{
    /// <summary>What the rules of each kind of tax are called: BR-S-02, BR-AE-05.</summary>
    private static string Family(VatCategory category) => category switch
    {
        VatCategory.IntraCommunity => "BR-IC", VatCategory.CanaryIslands => "BR-AF", VatCategory.CeutaMelilla => "BR-AG", _ => "BR-" + Codes.Of(category),
    };

    private void Categories()
    {
        InvoiceParty seller = _v.Seller, buyer = _v.Buyer;
        bool registered = !No(seller.VatNumber) || !No(seller.TaxRegistration);
        List<(VatCategory Category, decimal Rate)> used = [.. _v.Lines.Select(l => (l.VatCategory, l.VatRate)).Concat(_v.Allowances.Select(a => (a.VatCategory, a.VatRate))).Distinct()];
        foreach ((VatCategory category, decimal rate) in used)
            Must(category switch { VatCategory.Standard => rate > 0, VatCategory.CanaryIslands or VatCategory.CeutaMelilla => rate >= 0, _ => rate == 0 }, Family(category) + "-05",
                $"The rate of the VAT category {Codes.Of(category)} is {N(rate)} %; it must be {(category == VatCategory.Standard ? "more than zero" : "zero")}.");
        foreach (VatCategory category in used.Select(u => u.Category).Distinct())
        {
            string family = Family(category), code = Codes.Of(category);
            switch (category)
            {
                case VatCategory.OutsideScope:
                    Must(No(seller.VatNumber) && No(buyer.VatNumber), family + "-02", "An invoice outside the scope of tax has no VAT numbers.");
                    Must(used.All(u => u.Category == VatCategory.OutsideScope), family + "-11", "Lines outside the scope of tax cannot be on the same invoice with others.");
                    break;
                case VatCategory.IntraCommunity or VatCategory.Export:
                    Must(!No(seller.VatNumber), family + "-02", $"The VAT category {code} needs the VAT number of the seller.");
                    break;
                default:
                    Must(registered, family + "-02", $"The VAT category {code} needs the VAT number of the seller, or another number of its tax registration.");
                    break;
            }
            if (category == VatCategory.ReverseCharge) Must(!No(buyer.VatNumber) || !No(buyer.CompanyId?.Value), family + "-02", "Reverse charge needs the VAT number or the company number of the buyer.");
            if (category == VatCategory.IntraCommunity)
            {
                Must(!No(buyer.VatNumber), family + "-02", "A sale to another country of the EU needs the VAT number of the buyer.");
                Must(_v.DeliveryDate is not null || _v.Period is not null, family + "-11", "A sale to another country of the EU needs the day of delivery or the period.");
                Must(!No(_v.DeliveryAddress?.Country), family + "-12", "A sale to another country of the EU needs the country of delivery.");
            }
            Must(category != VatCategory.Exempt || Codes.Exemption(_v, category) is not null, family + "-10", "The invoice does not say why a line is exempt from tax. Tell it in VatExemptions.");
        }
        foreach (VatExemption exemption in _v.VatExemptions)
            Must(exemption.Code switch
            {
                null or "" => true, "VATEX-EU-AE" => exemption.Category == VatCategory.ReverseCharge, "VATEX-EU-IC" => exemption.Category == VatCategory.IntraCommunity, "VATEX-EU-G" => exemption.Category == VatCategory.Export,
                "VATEX-EU-O" => exemption.Category == VatCategory.OutsideScope, _ => CodeLists.VatExemptions.Contains(exemption.Code.Trim().ToUpperInvariant()),
            }, "BR-CL-22", $"The reason {exemption.Code} is not one of the VATEX list for the VAT category {Codes.Of(exemption.Category)}.");
    }

    private void Sums()
    {
        Must(Decimals(_v.Prepaid) && Decimals(_v.Rounding), "BR-DEC-16", "What is paid already or the rounding has more than two decimals.");
        if (_v.Totals is not { } sums || _v.Lines.Any(l => l.PriceQuantity <= 0)) return;
        if (Lineless && _v.Lines.Count == 0)
        {
            Same(sums.Gross, sums.Net + sums.Vat, "BR-CO-15", "The total with tax");
            // The smallest profile says what is to pay and not what was paid already, so the two cannot be held against each other.
            if (_format != InvoiceFormat.FacturXMinimum) Same(sums.Payable, sums.Gross - _v.Prepaid + _v.Rounding, "BR-CO-16", "The amount to pay");
            return;
        }
        InvoiceTotals right = _v.CalculateTotals();
        Same(sums.Lines, right.Lines, "BR-CO-10", "The sum of the lines");
        Same(sums.Allowances, right.Allowances, "BR-CO-11", "The sum of the discounts");
        Same(sums.Charges, right.Charges, "BR-CO-12", "The sum of the charges");
        Same(sums.Net, sums.Lines - sums.Allowances + sums.Charges, "BR-CO-13", "The total without tax");
        Same(sums.Vat, sums.VatBreakdown.Sum(t => t.Tax), "BR-CO-14", "The tax");
        Same(sums.Gross, sums.Net + sums.Vat, "BR-CO-15", "The total with tax");
        Same(sums.Payable, sums.Gross - _v.Prepaid + _v.Rounding, "BR-CO-16", "The amount to pay");
        Must(sums.VatBreakdown.Count > 0 || _v.Lines.Count == 0, "BR-CO-18", "The tax is not broken down by category and rate.");
        Must(sums.VatBreakdown.All(t => Decimals(t.Base) && Decimals(t.Tax)), "BR-DEC-19", "The breakdown of the tax has more than two decimals.");
        ILookup<(VatCategory, decimal), VatSubtotal> rows = sums.VatBreakdown.ToLookup(s => (s.Category, s.Rate));
        foreach (VatSubtotal t in right.VatBreakdown)
        {
            string what = $"the VAT category {Codes.Of(t.Category)} at {N(t.Rate)} %";
            List<VatSubtotal> stated = [.. rows[(t.Category, t.Rate)]];
            if (stated.Count != 1) Must(false, Family(t.Category) + "-01", $"The breakdown of the tax has {stated.Count} rows for {what}, not one.");
            else Must(Taxed(t.Category) ? Math.Abs(stated[0].Base - t.Base) < 1 : stated[0].Base == t.Base, Family(t.Category) + "-08", $"The base of {what} is {N(stated[0].Base)}, and the lines make {N(t.Base)}.");
        }
        foreach (VatSubtotal t in sums.VatBreakdown)
            if (!Taxed(t.Category)) Must(t.Tax == 0, Family(t.Category) + "-09", $"The VAT category {Codes.Of(t.Category)} has a tax of {N(t.Tax)}, and it has none.");
            else Must(Math.Abs(t.Tax - t.Base * t.Rate / 100) < 1, "BR-CO-17", $"The tax of {N(t.Base)} at {N(t.Rate)} % is told to be {N(t.Tax)}, and it is {N(Invoice.Round(t.Base * t.Rate / 100))}.");
    }

    private static bool Taxed(VatCategory category) => category is VatCategory.Standard or VatCategory.CanaryIslands or VatCategory.CeutaMelilla;

    private void Same(decimal stated, decimal right, string rule, string what)
    {
        Must(stated == right, rule, $"{what} is told to be {N(stated)}, and it is {N(right)}.");
        Must(Decimals(stated), "BR-DEC-12", $"{what} has more than two decimals.");
    }
}
