namespace Arkki.Pdf.Invoicing;

/// <summary>Reads an invoice or a credit note in UBL 2.1.</summary>
internal static class UblReader
{
    public static (Invoice Invoice, string? Specification) Read(XmlIn root)
    {
        bool credit = root.Name == "CreditNote";
        var v = new Invoice
        {
            Type = Reading.Type(root.Text(credit ? "CreditNoteTypeCode" : "InvoiceTypeCode") ?? (credit ? "381" : null)), Number = root.Text("ID") ?? "", IssueDate = root.Date("IssueDate"),
            DueDate = root.Date("DueDate"), TaxPointDate = root.Date("TaxPointDate"), Currency = root.Text("DocumentCurrencyCode") ?? "", AccountingReference = root.Text("AccountingCost"),
            BuyerReference = root.Text("BuyerReference"), Period = Period(root["InvoicePeriod"]), OrderReference = root.Text("OrderReference/ID"), SalesOrderReference = root.Text("OrderReference/SalesOrderID"),
            ContractReference = root.Text("ContractDocumentReference/ID"), ProjectReference = root.Text("ProjectReference/ID"), PaymentTerms = root.Text("PaymentTerms/Note"),
        };
        if (v.SalesOrderReference is not null && v.OrderReference == "NA") v.OrderReference = null;
        string? specification = root.Text("CustomizationID");
        root.Skip("ProfileID", "UBLVersionID");
        v.Notes.AddRange(root.All("Note").Select(n => n.Value).OfType<string>());
        foreach (XmlIn reference in root.All("BillingReference"))
            if (reference.Text("InvoiceDocumentReference/ID") is { } number)
                v.PrecedingInvoices.Add(new(number, reference.Date("InvoiceDocumentReference/IssueDate")));
        foreach (XmlIn document in root.All("AdditionalDocumentReference")) Attachment(v, document);
        if (root["AccountingSupplierParty/Party"] is { } seller) Party(v.Seller, seller, isSeller: true);
        if (root["AccountingCustomerParty/Party"] is { } buyer) Party(v.Buyer, buyer, isSeller: false);
        if (root["Delivery"] is { } delivery)
        {
            v.DeliveryDate = delivery.Date("ActualDeliveryDate");
            v.DeliveryName = delivery.Text("DeliveryParty/PartyName/Name");
            if (delivery["DeliveryLocation/Address"] is { } address) Address(v.DeliveryAddress = new(), address);
        }
        Payment(v, root);
        v.Allowances.AddRange(root.All("AllowanceCharge").Select(a => Allowance(a, withTax: true)));
        v.Lines.AddRange(root.All(credit ? "CreditNoteLine" : "InvoiceLine").Select(l => Line(l, credit)));
        Totals(v, root);
        return (v, specification);
    }

    private static InvoicePeriod? Period(XmlIn? period) =>
        period is not null && (period.Date("StartDate"), period.Date("EndDate")) is var (start, end) && (start ?? end) is not null ? new(start, end) : null;

    private static void Attachment(Invoice v, XmlIn document)
    {
        string? kind = document.Text("DocumentTypeCode");
        if (kind == UblWriter.ProjectCode && v.Type == InvoiceType.CreditNote) { v.ProjectReference ??= document.Text("ID"); return; }
        // A reference with a type is no attachment: 130 is the object that was invoiced, a meter or a subscription. It is left unread, and told so.
        if (kind is not null) return;
        XmlIn? embedded = document["Attachment/EmbeddedDocumentBinaryObject"];
        v.Attachments.Add(new(document.Text("ID") ?? "", document.Text("DocumentDescription"))
        {
            FileName = embedded?.Attribute("filename"), MediaType = embedded?.Attribute("mimeCode"), Content = embedded?.Value is { } data ? Reading.Base64(data) : null,
            Link = document.Text("Attachment/ExternalReference/URI"),
        });
    }

    private static void Party(InvoiceParty p, XmlIn party, bool isSeller)
    {
        p.ElectronicAddress = Reading.Identifier(party["EndpointID"]);
        p.TradingName = party.Text("PartyName/Name");
        if (party["PostalAddress"] is { } address) Address(p.Address, address);
        foreach (XmlIn tax in party.All("PartyTaxScheme"))
            if (tax["TaxScheme/ID"] is not { Value: { } scheme } || scheme.Equals("VAT", StringComparison.OrdinalIgnoreCase)) p.VatNumber ??= tax.Text("CompanyID");
            else if (isSeller) p.TaxRegistration ??= tax.Text("CompanyID");
        p.Name = party.Text("PartyLegalEntity/RegistrationName") ?? p.TradingName ?? "";
        p.CompanyId = Reading.Identifier(party["PartyLegalEntity/CompanyID"]);
        if (isSeller) p.LegalInformation = party.Text("PartyLegalEntity/CompanyLegalForm");
        (p.Contact.Name, p.Contact.Phone, p.Contact.Email) = (party.Text("Contact/Name"), party.Text("Contact/Telephone"), party.Text("Contact/ElectronicMail"));
    }

    private static void Address(InvoiceAddress a, XmlIn from) =>
        (a.Street, a.Street2, a.Street3, a.Town, a.PostCode, a.Region, a.Country) = (from.Text("StreetName"), from.Text("AdditionalStreetName"), from.Text("AddressLine/Line"),
            from.Text("CityName"), from.Text("PostalZone"), from.Text("CountrySubentity"), from.Text("Country/IdentificationCode"));

    private static void Payment(Invoice v, XmlIn root)
    {
        string? code = null;
        foreach (XmlIn means in root.All("PaymentMeans"))
        {
            code ??= means.Text("PaymentMeansCode");
            means.Skip("PaymentMeansCode"); // the same in each of them
            if (means.Text("PaymentID") is { } reference && v.PaymentReference is null) v.PaymentReference = reference;
            v.DueDate ??= means.Date("PaymentDueDate");
            means.Skip("PaymentDueDate");
            if (means["PayeeFinancialAccount"] is { } account && account.Text("ID") is { } number)
                Reading.Account(v, new(number, account.Text("FinancialInstitutionBranch/ID"), account.Text("Name")));
        }
        Reading.Means(v, code);
    }

    private static InvoiceAllowance Allowance(XmlIn a, bool withTax)
    {
        var result = new InvoiceAllowance
        {
            IsCharge = a.Text("ChargeIndicator") is "true" or "1", Amount = a.Number("Amount") ?? 0, BaseAmount = a.Number("BaseAmount"), Percent = a.Number("MultiplierFactorNumeric"),
            Reason = a.Text("AllowanceChargeReason"), ReasonCode = a.Text("AllowanceChargeReasonCode"),
        };
        if (withTax) (result.VatCategory, result.VatRate) = Tax(a["TaxCategory"]);
        return result;
    }

    private static (VatCategory, decimal) Tax(XmlIn? category)
    {
        category?.Skip("TaxScheme");
        return (Codes.Category(category?.Text("ID")), category?.Number("Percent") ?? 0);
    }

    private static InvoiceLine Line(XmlIn l, bool credit)
    {
        XmlIn? quantity = l[credit ? "CreditedQuantity" : "InvoicedQuantity"];
        var line = new InvoiceLine
        {
            Id = l.Text("ID"), Note = l.Text("Note"), Quantity = quantity?.Decimal ?? 0, Unit = quantity?.Attribute("unitCode"), NetAmount = l.Number("LineExtensionAmount"), Period = Period(l["InvoicePeriod"]),
            OrderLine = l.Text("OrderLineReference/LineID"), Name = l.Text("Item/Name") ?? "", Description = l.Text("Item/Description"), BuyerItemId = l.Text("Item/BuyersItemIdentification/ID"),
            SellerItemId = l.Text("Item/SellersItemIdentification/ID"), StandardItemId = Reading.Identifier(l["Item/StandardItemIdentification/ID"]), UnitPrice = l.Number("Price/PriceAmount") ?? 0, PriceQuantity = l.Number("Price/BaseQuantity") ?? 1,
        };
        (line.VatCategory, line.VatRate) = Tax(l["Item/ClassifiedTaxCategory"]);
        line.Allowances.AddRange(l.All("AllowanceCharge").Select(a => Allowance(a, withTax: false)));
        return line;
    }

    private static void Totals(Invoice v, XmlIn root)
    {
        // With tax in a second currency there is a second total, which has no breakdown and is told among what was not read.
        XmlIn? tax = root.All("TaxTotal").FirstOrDefault(t => t["TaxSubtotal"] is not null) ?? root["TaxTotal"], sums = root["LegalMonetaryTotal"];
        v.Prepaid = sums?.Number("PrepaidAmount") ?? 0;
        v.Rounding = sums?.Number("PayableRoundingAmount") ?? 0;
        var vat = new List<VatSubtotal>();
        foreach (XmlIn subtotal in tax?.All("TaxSubtotal") ?? [])
        {
            (VatCategory category, decimal rate) = Tax(subtotal["TaxCategory"]);
            vat.Add(new(category, rate, subtotal.Number("TaxableAmount") ?? 0, subtotal.Number("TaxAmount") ?? 0));
            Reading.Exemption(v, category, subtotal.Text("TaxCategory/TaxExemptionReason"), subtotal.Text("TaxCategory/TaxExemptionReasonCode"));
        }
        v.Totals = new()
        {
            Lines = sums?.Number("LineExtensionAmount") ?? 0, Allowances = sums?.Number("AllowanceTotalAmount") ?? 0, Charges = sums?.Number("ChargeTotalAmount") ?? 0, Net = sums?.Number("TaxExclusiveAmount") ?? 0,
            Vat = tax?.Number("TaxAmount") ?? 0, Gross = sums?.Number("TaxInclusiveAmount") ?? 0, Payable = sums?.Number("PayableAmount") ?? 0, VatBreakdown = vat,
        };
    }
}
