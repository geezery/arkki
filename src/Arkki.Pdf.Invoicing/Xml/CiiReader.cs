namespace Arkki.Pdf.Invoicing;

/// <summary>Reads a Cross Industry Invoice of UN/CEFACT: the XML of Factur-X, ZUGFeRD 2 and XRechnung.</summary>
internal static class CiiReader
{
    private const string Day = "/DateTimeString";

    public static (Invoice Invoice, string? Specification) Read(XmlIn root)
    {
        XmlIn? document = root["ExchangedDocument"], trade = root["SupplyChainTradeTransaction"];
        if (document is null || trade is null) throw new InvalidDataException("The Cross Industry Invoice has no invoice in it.");
        string? specification = root.Text("ExchangedDocumentContext/GuidelineSpecifiedDocumentContextParameter/ID");
        root.Skip("ExchangedDocumentContext/BusinessProcessSpecifiedDocumentContextParameter");
        var v = new Invoice { Type = Reading.Type(document.Text("TypeCode")), Number = document.Text("ID") ?? "", IssueDate = document.Date("IssueDateTime" + Day), Currency = "" };
        v.Notes.AddRange(document.All("IncludedNote").Select(n => n.Text("Content")).OfType<string>());
        if (trade["ApplicableHeaderTradeAgreement"] is { } agreement) Agreement(v, agreement);
        if (trade["ApplicableHeaderTradeDelivery"] is { } delivery)
        {
            v.DeliveryDate = delivery.Date("ActualDeliverySupplyChainEvent/OccurrenceDateTime" + Day);
            v.DeliveryName = delivery.Text("ShipToTradeParty/Name");
            if (delivery["ShipToTradeParty/PostalTradeAddress"] is { } address) Address(v.DeliveryAddress = new(), address);
        }
        if (trade["ApplicableHeaderTradeSettlement"] is { } settlement) Settlement(v, settlement);
        v.Lines.AddRange(trade.All("IncludedSupplyChainTradeLineItem").Select(Line));
        return (v, specification);
    }

    private static void Agreement(Invoice v, XmlIn agreement)
    {
        v.BuyerReference = agreement.Text("BuyerReference");
        if (agreement["SellerTradeParty"] is { } seller) Party(v.Seller, seller, isSeller: true);
        if (agreement["BuyerTradeParty"] is { } buyer) Party(v.Buyer, buyer, isSeller: false);
        v.SalesOrderReference = agreement.Text("SellerOrderReferencedDocument/IssuerAssignedID");
        v.OrderReference = agreement.Text("BuyerOrderReferencedDocument/IssuerAssignedID");
        v.ContractReference = agreement.Text("ContractReferencedDocument/IssuerAssignedID");
        v.ProjectReference = agreement.Text("SpecifiedProcuringProject/ID");
        agreement.Skip("SpecifiedProcuringProject/Name");
        foreach (XmlIn d in agreement.All("AdditionalReferencedDocument").Where(d => d.Text("TypeCode") is null or "916"))
            v.Attachments.Add(new(d.Text("IssuerAssignedID") ?? "", d.Text("Name"))
            {
                Link = d.Text("URIID"), FileName = d["AttachmentBinaryObject"]?.Attribute("filename"), MediaType = d["AttachmentBinaryObject"]?.Attribute("mimeCode"),
                Content = d.Text("AttachmentBinaryObject") is { } data ? Reading.Base64(data) : null,
            });
    }

    private static void Party(InvoiceParty p, XmlIn party, bool isSeller)
    {
        p.Name = party.Text("Name") ?? "";
        if (isSeller) p.LegalInformation = party.Text("Description");
        p.CompanyId = Reading.Identifier(party["SpecifiedLegalOrganization/ID"]);
        p.TradingName = party.Text("SpecifiedLegalOrganization/TradingBusinessName");
        (p.Contact.Name, p.Contact.Phone, p.Contact.Email) = (party.Text("DefinedTradeContact/PersonName"), party.Text("DefinedTradeContact/TelephoneUniversalCommunication/CompleteNumber"), party.Text("DefinedTradeContact/EmailURIUniversalCommunication/URIID"));
        if (party["PostalTradeAddress"] is { } address) Address(p.Address, address);
        p.ElectronicAddress = Reading.Identifier(party["URIUniversalCommunication/URIID"]);
        foreach (XmlIn id in party.All("SpecifiedTaxRegistration").Select(t => t["ID"]).OfType<XmlIn>())
            if (id.Attribute("schemeID") is null or "VA") p.VatNumber ??= id.Value;
            else if (isSeller) p.TaxRegistration ??= id.Value;
    }

    private static void Address(InvoiceAddress a, XmlIn from) =>
        (a.PostCode, a.Street, a.Street2, a.Street3, a.Town, a.Country, a.Region) = (from.Text("PostcodeCode"), from.Text("LineOne"), from.Text("LineTwo"), from.Text("LineThree"),
            from.Text("CityName"), from.Text("CountryID"), from.Text("CountrySubDivisionName"));

    private static InvoicePeriod? Period(XmlIn? period) =>
        period is not null && (period.Date("StartDateTime" + Day), period.Date("EndDateTime" + Day)) is var (start, end) && (start ?? end) is not null ? new(start, end) : null;

    private static void Settlement(Invoice v, XmlIn s)
    {
        (v.PaymentReference, v.Currency, v.Period) = (s.Text("PaymentReference"), s.Text("InvoiceCurrencyCode") ?? "", Period(s["BillingSpecifiedPeriod"]));
        string? code = null;
        foreach (XmlIn means in s.All("SpecifiedTradeSettlementPaymentMeans"))
        {
            code ??= means.Text("TypeCode");
            means.Skip("TypeCode");
            if ((means.Text("PayeePartyCreditorFinancialAccount/IBANID") ?? means.Text("PayeePartyCreditorFinancialAccount/ProprietaryID")) is { } number)
                Reading.Account(v, new(number, means.Text("PayeeSpecifiedCreditorFinancialInstitution/BICID"), means.Text("PayeePartyCreditorFinancialAccount/AccountName")));
        }
        Reading.Means(v, code);
        (v.PaymentTerms, v.DueDate) = (s.Text("SpecifiedTradePaymentTerms/Description"), s.Date("SpecifiedTradePaymentTerms/DueDateDateTime" + Day));
        // Only the profile Extended has the interest on late payment.
        v.LateInterestPercent = s.Number("SpecifiedTradePaymentTerms/ApplicableTradePaymentPenaltyTerms/CalculationPercent");
        v.PrecedingInvoices.AddRange(s.All("InvoiceReferencedDocument").Select(d => new InvoiceReference(d.Text("IssuerAssignedID") ?? "", d.Date("FormattedIssueDateTime" + Day))));
        v.AccountingReference = s.Text("ReceivableSpecifiedTradeAccountingAccount/ID");
        v.Allowances.AddRange(s.All("SpecifiedTradeAllowanceCharge").Select(a => Allowance(a, withTax: true)));

        var vat = new List<VatSubtotal>();
        foreach (XmlIn tax in s.All("ApplicableTradeTax"))
        {
            (VatCategory category, decimal rate) = Tax(tax);
            vat.Add(new(category, rate, tax.Number("BasisAmount") ?? 0, tax.Number("CalculatedAmount") ?? 0));
            Reading.Exemption(v, category, tax.Text("ExemptionReason"), tax.Text("ExemptionReasonCode"));
            v.TaxPointDate = tax.Date("TaxPointDate/DateString") ?? v.TaxPointDate;
        }
        XmlIn? sums = s["SpecifiedTradeSettlementHeaderMonetarySummation"];
        (v.Prepaid, v.Rounding) = (sums?.Number("TotalPrepaidAmount") ?? 0, sums?.Number("RoundingAmount") ?? 0);
        v.Totals = new()
        {
            Lines = sums?.Number("LineTotalAmount") ?? 0, Allowances = sums?.Number("AllowanceTotalAmount") ?? 0, Charges = sums?.Number("ChargeTotalAmount") ?? 0, Net = sums?.Number("TaxBasisTotalAmount") ?? 0,
            Vat = sums?.All("TaxTotalAmount").FirstOrDefault(t => t.Attribute("currencyID") is not { } c || c == v.Currency)?.Decimal ?? 0, Gross = sums?.Number("GrandTotalAmount") ?? 0, Payable = sums?.Number("DuePayableAmount") ?? 0, VatBreakdown = vat,
        };
    }

    private static (VatCategory, decimal) Tax(XmlIn? tax)
    {
        // The profile Extended says the reason for no tax again on a line and a discount; it is read where the tax is broken down.
        tax?.Skip("TypeCode", "ExemptionReason", "ExemptionReasonCode");
        return (Codes.Category(tax?.Text("CategoryCode")), tax?.Number("RateApplicablePercent") ?? 0);
    }

    private static InvoiceAllowance Allowance(XmlIn a, bool withTax)
    {
        var result = new InvoiceAllowance
        {
            IsCharge = a.Text("ChargeIndicator/Indicator") is "true" or "1", Amount = a.Number("ActualAmount") ?? 0, BaseAmount = a.Number("BasisAmount"), Percent = a.Number("CalculationPercent"),
            Reason = a.Text("Reason"), ReasonCode = a.Text("ReasonCode"),
        };
        if (withTax) (result.VatCategory, result.VatRate) = Tax(a["CategoryTradeTax"]);
        return result;
    }

    private static InvoiceLine Line(XmlIn l)
    {
        XmlIn? quantity = l["SpecifiedLineTradeDelivery/BilledQuantity"], product = l["SpecifiedTradeProduct"], settlement = l["SpecifiedLineTradeSettlement"];
        const string price = "SpecifiedLineTradeAgreement/NetPriceProductTradePrice/";
        var line = new InvoiceLine
        {
            Id = l.Text("AssociatedDocumentLineDocument/LineID"), Note = l.Text("AssociatedDocumentLineDocument/IncludedNote/Content"), Name = product?.Text("Name") ?? "", Description = product?.Text("Description"),
            SellerItemId = product?.Text("SellerAssignedID"), BuyerItemId = product?.Text("BuyerAssignedID"), StandardItemId = Reading.Identifier(product?["GlobalID"]), OrderLine = l.Text("SpecifiedLineTradeAgreement/BuyerOrderReferencedDocument/LineID"),
            Quantity = quantity?.Decimal ?? 0, Unit = quantity?.Attribute("unitCode"), UnitPrice = l.Number(price + "ChargeAmount") ?? 0, PriceQuantity = l.Number(price + "BasisQuantity") ?? 1,
            Period = Period(settlement?["BillingSpecifiedPeriod"]), NetAmount = settlement?.Number("SpecifiedTradeSettlementLineMonetarySummation/LineTotalAmount"),
        };
        (line.VatCategory, line.VatRate) = Tax(settlement?["ApplicableTradeTax"]);
        line.Allowances.AddRange((settlement?.All("SpecifiedTradeAllowanceCharge") ?? []).Select(a => Allowance(a, withTax: false)));
        return line;
    }
}
