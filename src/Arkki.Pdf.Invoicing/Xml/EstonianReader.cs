namespace Arkki.Pdf.Invoicing;

/// <summary>
/// Reads the Estonian e-invoice (e-arve, EVS 923) of versions 1.1 and 1.2, with the extensions of EN 16931 (1.2.EN) or without.
/// What an extension says goes before what the Estonian element says, for it says more; a file without extensions is read from
/// its own elements. A file may
/// hold many invoices: the first is read, and the others are told among what was not read.
/// </summary>
internal sealed class EstonianReader
{
    private readonly XmlIn _in;
    private readonly Invoice _invoice = new() { Currency = "" };
    // The amounts of a credit invoice are negative here and positive in the model. Some programs send them positive, so the total decides.
    private readonly int _sign = 1;

    private EstonianReader(XmlIn root)
    {
        _in = root["Invoice"] ?? throw new InvalidDataException("The Estonian e-invoice has no Invoice in it.");
        XmlIn information = _in["InvoiceInformation"] ?? throw new InvalidDataException("The Estonian e-invoice has no InvoiceInformation.");
        XmlIn? extra = En(information, "Extension", "InvoiceInformationEN");
        _invoice.Type = extra?.Text("InvoiceTypeCode") is { } code ? Reading.Type(code) : information["Type"]?.Attribute("type") == "CRE" ? InvoiceType.CreditNote : InvoiceType.Invoice;
        if (_invoice.Type == InvoiceType.CreditNote && (_in.Number("InvoiceSumGroup/TotalSum") ?? 0) < 0) _sign = -1;
        root.Skip("Header", "Footer");
        Parties();
        Information(information, extra);
        Lines();
        Sums();
        Payment();
    }

    public static (Invoice Invoice, string? Specification) Read(XmlIn root) => (new EstonianReader(root)._invoice, root.Text("Header/Version"));

    /// <summary>The block of an extension by its name, or null when the file has none: it is of version 1.2, or has nothing to add.</summary>
    private static XmlIn? En(XmlIn? parent, string element, string id) => All(parent, element, id).FirstOrDefault();

    private static IEnumerable<XmlIn> All(XmlIn? parent, string element, string id)
    {
        foreach (XmlIn extension in parent?.All(element).Where(e => e.Attribute("extensionId") == id) ?? [])
        {
            extension.Skip("InformationName", "InformationContent");
            foreach (XmlIn block in extension["CustomContent"]?.All(id) ?? []) yield return block;
        }
    }

    private decimal? Money(XmlIn? from, string name) => from?.Number(name) is { } amount ? amount * _sign : null;

    private void Parties()
    {
        XmlIn? parties = _in["InvoiceParties"];
        if (parties?["SellerParty"] is { } seller) Party(_invoice.Seller, seller, isSeller: true);
        if (parties?["BuyerParty"] is { } buyer) Party(_invoice.Buyer, buyer, isSeller: false);
        if (parties?["DeliveryParty"] is not { } delivery) return;
        _invoice.DeliveryName = delivery.Text("Name");
        if ((delivery["ContactData/MailAddress"] ?? delivery["ContactData/LegalAddress"]) is { } address) Address(_invoice.DeliveryAddress = new(), address);
        // A sender that has only one of the two writes the buyer's for the other; what is the buyer's was not said of the delivery.
        if (_invoice.DeliveryName == _invoice.Buyer.Name) _invoice.DeliveryName = null;
    }

    private void Party(InvoiceParty p, XmlIn party, bool isSeller)
    {
        XmlIn? extra = En(party, "Extension", "PartyEN");
        (p.Name, p.VatNumber, p.TradingName) = (party.Text("Name") ?? "", party.Text("VATRegNumber"), extra?.Text("TradingName"));
        // The list a registry code is from is told beside it, by the same code in the extension.
        string? list = extra?.All("PartyId").FirstOrDefault(i => i.Value == party.Text("RegNumber"))?.Attribute("schemeId");
        p.CompanyId = party.Text("RegNumber") is { } number ? new(number, list) : null;
        p.ElectronicAddress = Reading.Identifier(extra?["PartyElectronicAddress"], "schemeId");
        if (isSeller) (p.LegalInformation, p.TaxRegistration) = (extra?.Text("AdditionalLegalInfo"), extra?.Text("TaxRegId"));
        if (party["ContactData"] is not { } contact) return;
        (p.Contact.Name, p.Contact.Phone, p.Contact.Email) = (contact.Text("ContactName"), contact.Text("PhoneNumber"), contact.Text("E-mailAddress"));
        if ((contact["MailAddress"] ?? contact["LegalAddress"]) is { } address) Address(p.Address, address);
    }

    private static void Address(InvoiceAddress a, XmlIn from)
    {
        XmlIn? extra = En(from, "Extension", "MailAddressEN");
        (a.Street, a.Street2, a.Street3, a.Town, a.PostCode, a.Region) = (from.Text("PostalAddress1"), from.Text("PostalAddress2"), extra?.Text("PostalAddress3"), from.Text("City"), from.Text("PostalCode"), extra?.Text("CountrySubDivision"));
        // Without the extension the country is in words, which stay unread; two capital letters there are the code all the same.
        a.Country = extra?.Text("CountryCode") ?? (from.Peek("Country") is { Length: 2 } code && Codes.IsCountry(code) ? code : null);
        if (a.Country is not null) from.Skip("Country");
    }

    private void Information(XmlIn i, XmlIn? extra)
    {
        Invoice v = _invoice;
        i.Skip("DocumentName");
        (v.Number, v.IssueDate, v.DueDate, v.PaymentTerms) = (i.Text("InvoiceNumber") ?? _in.Attribute("invoiceId") ?? "", i.Date("InvoiceDate"), i.Date("DueDate"), i.Text("PaymentTerm"));
        (v.ContractReference, v.BuyerReference, v.PaymentReference) = (i.Text("ContractNumber"), i.Text("InvoiceContentCode"), i.Text("PaymentReferenceNumber"));
        if (i["Period"] is { } period && (period.Date("StartDate"), period.Date("EndDate")) is var (start, end) && (start ?? end) is not null) v.Period = new(start, end);
        (v.TaxPointDate, v.ProjectReference, v.OrderReference, v.SalesOrderReference, v.DeliveryDate) =
            (extra?.Date("VATPointDate/VATPointDate"), extra?.Text("ProjectRef"), extra?.Text("PurchaseOrderRef"), extra?.Text("SalesOrderRef"), extra?.Date("ActualDeliveryDate"));
        v.PrecedingInvoices.AddRange((extra?.All("PrecedingInvoice") ?? []).Select(p => new InvoiceReference(p.Text("Number") ?? "", p.Date("Date"))));
        // The invoice a credit invoice is for is told here too; it is added only when the extension did not name it.
        if (i.Text("Type/SourceInvoice") is { } source && v.PrecedingInvoices.All(p => p.Number != source)) v.PrecedingInvoices.Add(new(source));
        foreach (XmlIn d in extra?.All("AdditionalDocument") ?? [])
            v.Attachments.Add(new(d.Text("Number") ?? "", d.Text("Name"))
            {
                Link = d.Text("URL"), FileName = d.Text("File/Filename"), MediaType = d.Text("File/FileMimeCode"), Content = d.Text("File/BinaryObject") is { } data ? Reading.Base64(data) : null,
            });
        v.Notes.AddRange((extra?.All("InvoiceNote") ?? []).Select(n => n.Text("Note")).OfType<string>());
        extra?.Skip("ProcessControl");
    }

    private void Lines()
    {
        foreach (XmlIn e in (_in["InvoiceItem"]?.All("InvoiceItemGroup") ?? []).SelectMany(g => g.All("ItemEntry")))
        {
            XmlIn? extra = En(e, "ItemReserve", "ItemEntryEN"), detail = e["ItemDetailInfo"], vat = e["VAT"];
            (VatCategory category, decimal rate) = Tax(vat);
            string? unit = detail?.Text("ItemUnit");
            var line = new InvoiceLine
            {
                Id = e.Text("RowNo"), SellerItemId = e.Text("SellerProductId"), BuyerItemId = e.Text("BuyerProductId"), Name = e.Text("Description") ?? "", Note = extra?.Text("InfoText"), Description = extra?.Text("ItemDetailedDescription"),
                StandardItemId = Reading.Identifier(extra?["ItemAdditionalId"], "schemeId") ?? (e.Text("EAN") is { } gtin ? new(gtin, "0160") : null), OrderLine = extra?.Text("PurchaseOrderLineRef"),
                Quantity = (detail?.Number("ItemAmount") ?? _sign) * _sign, UnitPrice = detail?.Number("ItemPrice") ?? 0, PriceQuantity = extra?.Number("ItemPriceInfo/ItemPriceBaseQuantity") ?? 1,
                // The unit is a code of UN/ECE in an invoice of EN 16931, and what people write, such as tk, in an older one.
                Unit = unit is null ? "C62" : CodeLists.Units.Contains(unit) ? unit : Codes.Unit(unit), UnitText = unit is null || CodeLists.Units.Contains(unit) ? null : unit, VatCategory = category, VatRate = rate,
            };
            if (extra?["Period"] is { } period && (period.Date("StartDate"), period.Date("EndDate")) is var (start, end) && (start ?? end) is not null) line.Period = new(start, end);
            if (line.StandardItemId is not null) e.Skip("EAN");
            extra?.Skip("ItemPriceInfo/ItemPriceBaseQuantityUnit");
            List<InvoiceAllowance> additions = [.. All(e, "ItemReserve", "AdditionEN").Select(a => Addition(a, withTax: false))];
            if (additions.Count > 0) e.SkipAll("Addition");
            else additions.AddRange(e.All("Addition").Select(a => Addition(a, withTax: false)));
            line.Allowances.AddRange(additions);
            // The amount the tax is counted on is the row's own; a file without it has the row before its discounts and charges.
            line.NetAmount = Money(vat, "SumBeforeVAT") ?? (Money(e, "ItemSum") is { } before ? before + additions.Sum(a => a.Signed) : null);
            e.Skip("ItemSum", "ItemTotal", "VAT/VATSum", "VAT/SumAfterVAT", "VAT/Currency");
            _invoice.Lines.Add(line);
        }
    }

    /// <summary>The kind of tax: by the extension when it is there, and by the three kinds of version 1.2 otherwise.</summary>
    private static (VatCategory, decimal) Tax(XmlIn? vat)
    {
        decimal rate = vat?.Number("VATRate") ?? 0;
        if (All(vat, "Reference", "VATEN").FirstOrDefault()?.Text("CategoryCode") is { } code) return (Codes.Category(code), rate);
        return (vat?.Attribute("vatId") switch { "NOTTAX" => VatCategory.OutsideScope, "TAXEX" => VatCategory.Exempt, _ => rate > 0 ? VatCategory.Standard : VatCategory.ZeroRated }, rate);
    }

    private InvoiceAllowance Addition(XmlIn a, bool withTax)
    {
        // A discount is below zero as Estonian programs write it and above as EN 16931 does; the code says which of the two it is.
        var result = new InvoiceAllowance
        {
            IsCharge = a.Attribute("addCode") == "CHR", Amount = Math.Abs(a.Number("AddSum") ?? 0), BaseAmount = a.Number("AddBaseSum") is { } of ? Math.Abs(of) : null, Percent = a.Number("AddRate") is { } rate ? Math.Abs(rate) : null,
            Reason = a.Text("AddContent"), ReasonCode = a.Text("AddContentCode"),
        };
        if (withTax && a["VAT"] is { } vat)
        {
            (result.VatCategory, result.VatRate) = Tax(vat);
            vat.Skip("VATSum");
        }
        return result;
    }

    private void Sums()
    {
        Invoice v = _invoice;
        XmlIn? s = _in["InvoiceSumGroup"], extra = En(s, "Extension", "InvoiceSumGroupEN");
        v.Currency = s?.Text("Currency") ?? _in.Text("PaymentInfo/Currency") ?? "";
        v.AccountingReference = s?.Text("Accounting/JournalEntry/GeneralLedger");
        var vat = new List<VatSubtotal>();
        foreach (XmlIn t in s?.All("VAT") ?? [])
        {
            (VatCategory category, decimal rate) = Tax(t);
            XmlIn? why = All(t, "Reference", "VATEN").FirstOrDefault();
            vat.Add(new(category, rate, Money(t, "SumBeforeVAT") ?? 0, Money(t, "VATSum") ?? 0));
            Reading.Exemption(v, category, why?.Text("ExemptionReasonText"), why?.Text("ExemptionReasonCode"));
            t.Skip("Currency", "SumAfterVAT");
        }
        List<InvoiceAllowance> additions = [.. All(s, "Extension", "AdditionEN").Select(a => Addition(a, withTax: true))];
        if (additions.Count > 0) s?.SkipAll("Addition");
        else
            foreach (XmlIn a in s?.All("Addition") ?? [])
            {
                // Version 1.2 does not say how a discount is taxed. With one rate on the invoice it is that one.
                InvoiceAllowance addition = Addition(a, withTax: false);
                if (vat.Count == 1) (addition.VatCategory, addition.VatRate) = (vat[0].Category, vat[0].Rate);
                additions.Add(addition);
            }
        v.Allowances.AddRange(additions);
        (v.Prepaid, v.Rounding) = (Money(extra, "PrepaidAmount") ?? 0, Money(s, "Rounding") ?? 0);
        decimal gross = Money(s, "TotalSum") ?? 0, tax = Money(s, "TotalVATSum") ?? vat.Sum(t => t.Tax), net = Money(extra, "InvoiceTotalSumWithoutVAT") ?? gross - tax;
        decimal discounts = Money(extra, "AllowanceSum") ?? additions.Where(a => !a.IsCharge).Sum(a => a.Amount), charges = Money(extra, "ChargeSum") ?? additions.Where(a => a.IsCharge).Sum(a => a.Amount);
        v.Totals = new()
        {
            Lines = Money(s, "InvoiceSum") ?? net + discounts - charges, Allowances = discounts, Charges = charges, Net = net, Vat = tax, Gross = gross, VatBreakdown = vat,
            // A credit invoice says that there is nothing to pay, which is true of its receiver; what it gives back is the total.
            Payable = v.Type == InvoiceType.CreditNote ? gross - v.Prepaid + v.Rounding : s?.Number("TotalToPay") ?? gross - v.Prepaid + v.Rounding,
        };
        if (v.Type == InvoiceType.CreditNote) s?.Skip("TotalToPay");
    }

    private void Payment()
    {
        Invoice v = _invoice;
        foreach (XmlIn a in _in["InvoiceParties/SellerParty"]?.All("AccountInfo") ?? [])
        {
            if ((a.Text("IBAN") ?? a.Text("AccountNumber")) is { } number) Reading.Account(v, new(Iban.Compact(number), a.Text("BIC")));
            a.Skip("AccountNumber", "BankName");
        }
        XmlIn? extra = En(_in, "AdditionalInformation", "PaymentInfoEN") ?? En(_in["InvoiceInformation"], "Extension", "PaymentInfoEN");
        if (_in["PaymentInfo"] is { } p)
        {
            // The account of the payment order is the one to pay to; it is usually among the seller's own.
            if (p.Text("PayToAccount") is { } paid)
            {
                var account = v.Accounts.Find(a => a.Number == Iban.Compact(paid)) ?? new(Iban.Compact(paid), p.Text("PayToBIC"));
                string? holder = extra?.Text("PaymentAccountName") ?? (p.Text("PayToName") is { } name && name != v.Seller.Name ? name : null);
                v.Accounts.Remove(account);
                v.Accounts.Insert(0, account.Name is null && holder is not null ? account with { Name = holder } : account);
            }
            v.PaymentReference ??= p.Text("PaymentRefId");
            // Without a reference number the message of the payment is the reference, when it is one that banks read.
            if (v.PaymentReference is null && p.Text("PaymentDescription") is { } message && Iban.IsRf(message)) v.PaymentReference = message;
            v.DueDate ??= p.Date("PayDueDate");
            p.Skip("Currency", "PaymentRefId", "PaymentDescription", "Payable", "PayDueDate", "PaymentTotalSum", "PayerName", "PaymentId", "PayToName", "PayToBIC");
        }
        Reading.Means(v, extra?.Text("PaymentMethodCode"));
    }
}
