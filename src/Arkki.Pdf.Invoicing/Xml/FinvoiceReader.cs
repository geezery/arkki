namespace Arkki.Pdf.Invoicing;

/// <summary>Reads Finvoice, from version 2.0 to 3.0. Its elements are optional almost without exception, so what one sender leaves out is looked for where another puts it.</summary>
internal sealed class FinvoiceReader
{
    private readonly XmlIn _root;
    private readonly Invoice _invoice = new() { Currency = "" };
    // The amounts of a credit note are negative in Finvoice and positive in the model. Some programs send them positive, so the total decides.
    private readonly int _sign = 1;

    private FinvoiceReader(XmlIn root)
    {
        _root = root;
        XmlIn details = root["InvoiceDetails"] ?? throw new InvalidDataException("The Finvoice has no InvoiceDetails.");
        _invoice.Type = Type(details);
        if (_invoice.Type == InvoiceType.CreditNote)
        {
            // A credit note has its amounts below zero. One whose total is zero shows it in its rows.
            decimal total = details.Number("InvoiceTotalVatIncludedAmount") ?? 0;
            if (total == 0) total = root.All("InvoiceRow").Select(r => r.Number("RowVatExcludedAmount") ?? r.Number("RowAmount") ?? 0).FirstOrDefault(a => a != 0);
            if (total < 0) _sign = -1;
        }
        _invoice.Currency = details["InvoiceTotalVatIncludedAmount"]?.Attribute("AmountCurrencyIdentifier") ?? "";
        Parties();
        Lines();
        Header(details);
        Payment(details);
    }

    public static (Invoice Invoice, string? Specification) Read(XmlIn root) => (new FinvoiceReader(root)._invoice, root.Attribute("Version"));

    private static InvoiceType Type(XmlIn details)
    {
        string? code = details.Text("InvoiceTypeCode"), un = details.Text("InvoiceTypeCodeUN");
        details.Skip("InvoiceTypeText");
        if (details["OriginCode"] is { } origin && origin.Value is "Cancel") throw new NotSupportedException("The Finvoice cancels an earlier message, and is not an invoice.");
        if (un is not null) return Reading.Type(un);
        return code switch
        {
            "INV01" or "SEI01" => InvoiceType.Invoice, "INV02" => InvoiceType.CreditNote, "INV07" => InvoiceType.SelfBilled,
            _ => throw new NotSupportedException($"The Finvoice is of the type {code}, which is not among the invoices Arkki reads (INV01, INV02, INV07 and SEI01)."),
        };
    }

    private void Parties()
    {
        Party(_invoice.Seller, "Seller");
        Party(_invoice.Buyer, "Buyer");
        XmlIn? message = _root["MessageTransmissionDetails"];
        message?.Skip("MessageDetails");
        _invoice.Seller.ElectronicAddress = Reading.Identifier(message?["MessageSenderDetails/FromIdentifier"], "SchemeID");
        _invoice.Seller.Operator = message?.Text("MessageSenderDetails/FromIntermediator");
        _invoice.Buyer.ElectronicAddress = Reading.Identifier(message?["MessageReceiverDetails/ToIdentifier"], "SchemeID");
        _invoice.Buyer.Operator = message?.Text("MessageReceiverDetails/ToIntermediator");
        if (_root["SellerInformationDetails"] is { } information)
        {
            _invoice.Seller.TaxRegistration = information.Text("SellerTaxRegistrationText");
            _invoice.Seller.LegalInformation = information.Text("SellerAdditionalLegalInfo");
            _invoice.Seller.Contact.Phone ??= information.Text("SellerPhoneNumber");
            _invoice.Seller.Contact.Email ??= information.Text("SellerCommonEmailaddressIdentifier");
        }
        if (_root["DeliveryPartyDetails"] is { } delivery)
        {
            // A long name goes over several elements.
            _invoice.DeliveryName = string.Join(' ', delivery.All("DeliveryOrganisationName").Select(n => n.Value).OfType<string>()) is { Length: > 0 } name ? name : null;
            if (delivery["DeliveryPostalAddressDetails"] is { } address) Address(_invoice.DeliveryAddress = new(), address, "Delivery");
            // The schema wants both a name and an address, so a sender that has one writes the buyer's for the other.
            // What is the buyer's was not said of the delivery, and would be said of it in every other format.
            if (_invoice.DeliveryName == _invoice.Buyer.Name) _invoice.DeliveryName = null;
            if (_invoice.DeliveryAddress is { } to && Same(to, _invoice.Buyer.Address)) _invoice.DeliveryAddress = null;
        }
        _invoice.DeliveryDate = _root.Date("DeliveryDetails/DeliveryDate");
    }

    private static bool Same(InvoiceAddress a, InvoiceAddress b) =>
        (a.Street, a.Street2, a.Street3, a.PostCode, a.Town, a.Region, a.Country) == (b.Street, b.Street2, b.Street3, b.PostCode, b.Town, b.Region, b.Country);

    private void Party(InvoiceParty p, string who)
    {
        if (_root[who + "PartyDetails"] is { } party)
        {
            p.CompanyId = Reading.Identifier(party[who + "PartyIdentifier"], "SchemeID");
            p.Name = party.Text(who + "OrganisationName") ?? "";
            p.TradingName = party.Text(who + "OrganisationTradingName");
            p.VatNumber = party.Text(who + "OrganisationTaxCode");
            if (party[who + "PostalAddressDetails"] is { } address) Address(p.Address, address, who);
        }
        (p.Contact.Name, p.Contact.Phone, p.Contact.Email) = (_root.Text(who + "ContactPersonName"), _root.Text(who + "CommunicationDetails/" + who + "PhoneNumberIdentifier"), _root.Text(who + "CommunicationDetails/" + who + "EmailaddressIdentifier"));
    }

    private static void Address(InvoiceAddress a, XmlIn from, string who)
    {
        string?[] streets = [.. from.All(who + "StreetName").Select(s => s.Value), null, null, null];
        (a.Street, a.Street2, a.Street3) = (streets[0], streets[1], streets[2]);
        (a.Town, a.PostCode, a.Region, a.Country) = (from.Text(who + "TownName"), from.Text(who + "PostCodeIdentifier"), from.Text(who + "CountrySubdivision"), from.Text("CountryCode"));
        if (a.Country is not null) from.Skip("CountryName");
    }

    private void Header(XmlIn d)
    {
        Invoice v = _invoice;
        (v.Number, v.IssueDate, v.Period) = (d.Text("InvoiceNumber") ?? "", d.Date("InvoiceDate"), Period(d, "InvoicingPeriodStartDate", "InvoicingPeriodEndDate"));
        if (d.Text("OriginalInvoiceNumber") is { } original) v.PrecedingInvoices.Add(new(original, d.Date("OriginalInvoiceDate")));
        v.PrecedingInvoices.AddRange(d.All("OriginalInvoiceReference").Select(r => new InvoiceReference(r.Text("InvoiceNumber") ?? "", r.Date("InvoiceDate"))));
        (v.OrderReference, v.SalesOrderReference, v.ContractReference) = (d.Text("OrderIdentifier"), d.Text("OrderConfirmationIdentifier"), d.Text("AgreementIdentifier"));
        (v.BuyerReference, v.ProjectReference, v.AccountingReference, v.TaxPointDate) = (d.Text("BuyerReferenceIdentifier"), d.Text("ProjectReferenceIdentifier"), d.Text("AccountDimensionText"), d.Date("VatPoint/VatPointDate"));
        v.Notes.AddRange(d.All("InvoiceFreeText").Select(n => n.Value).OfType<string>());
        foreach (XmlIn a in d.All("DiscountDetails")) v.Allowances.Add(Allowance(a, "FreeText", false, Tax(a, "VatCategoryCode", "VatRatePercent")));
        foreach (XmlIn a in d.All("ChargeDetails")) v.Allowances.Add(Allowance(a, "ReasonText", true, Tax(a, "VatCategoryCode", "VatRatePercent")));
        (v.Prepaid, v.Rounding) = (Money(d, "InvoicePaidAmount") ?? 0, Money(d, "InvoiceTotalRoundoffAmount") ?? 0);

        var vat = new List<VatSubtotal>();
        // The lines of each category and rate summed once, for the rows that do not tell their base.
        Dictionary<(VatCategory, decimal), decimal>? ofLines = null;
        foreach (XmlIn s in d.All("VatSpecificationDetails"))
        {
            (VatCategory category, decimal rate) = Tax(s, "VatCode", "VatRatePercent");
            decimal? stated = Money(s, "VatBaseAmount");
            if (stated is null) ofLines ??= v.Lines.GroupBy(l => (l.VatCategory, l.VatRate)).ToDictionary(g => g.Key, g => g.Sum(l => l.NetAmount ?? 0));
            vat.Add(new(category, rate, stated ?? ofLines!.GetValueOrDefault((category, rate)), Money(s, "VatRateAmount") ?? 0));
            string reason = string.Join(' ', s.All("VatFreeText").Select(t => t.Value).OfType<string>());
            Reading.Exemption(v, category, reason.Length == 0 ? null : reason, s.Text("VatExemptionReasonCode"));
        }
        decimal gross = Money(d, "InvoiceTotalVatIncludedAmount") ?? 0, tax = Money(d, "InvoiceTotalVatAmount") ?? vat.Sum(t => t.Tax), net = Money(d, "InvoiceTotalVatExcludedAmount") ?? gross - tax;
        decimal discounts = Money(d, "DiscountsTotalVatExcludedAmount") ?? 0, charges = Money(d, "ChargesTotalVatExcludedAmount") ?? 0;
        v.Totals = new()
        {
            Lines = Money(d, "RowsTotalVatExcludedAmount") ?? net + discounts - charges, Allowances = discounts, Charges = charges, Net = net, Vat = tax, Gross = gross,
            Payable = Money(_root["EpiDetails/EpiPaymentInstructionDetails"], "EpiInstructedAmount") ?? gross - v.Prepaid + v.Rounding, VatBreakdown = vat,
        };
        string[] names = [.. _root.All("InvoiceUrlNameText").Select(n => n.Value ?? "")];
        foreach ((int i, string? link) in _root.All("InvoiceUrlText").Select(u => u.Value).Index())
            if (link is not null)
                v.Attachments.Add(new(i < names.Length && names[i].Length > 0 ? names[i] : link) { Link = link });
    }

    private void Payment(XmlIn d)
    {
        Invoice v = _invoice;
        if (d["PaymentTermsDetails"] is { } terms)
        {
            string text = string.Join(' ', terms.All("PaymentTermsFreeText").Select(t => t.Value).OfType<string>());
            v.PaymentTerms = text.Length == 0 ? null : text;
            v.DueDate = terms.Date("InvoiceDueDate");
            v.LateInterestPercent = terms.Number("PaymentOverDueFineDetails/PaymentOverDueFinePercent");
        }
        foreach (XmlIn a in _root["SellerInformationDetails"]?.All("SellerAccountDetails") ?? [])
            if (a.Text("SellerAccountID") is { } number) v.Accounts.Add(new(Iban.Compact(number), a.Text("SellerBic"), a.Text("SellerAccountName")));
        if (_root["EpiDetails"] is not { } epi) return;
        // The account of the payment order is the one to pay to; it is usually among the seller's own.
        if (epi.Text("EpiPartyDetails/EpiBeneficiaryPartyDetails/EpiAccountID") is { } paid)
        {
            var account = v.Accounts.Find(a => a.Number == Iban.Compact(paid)) ?? new(Iban.Compact(paid), epi.Text("EpiPartyDetails/EpiBfiPartyDetails/EpiBfiIdentifier"));
            // Who is paid, when it is another than the seller: a company that has bought the invoice.
            if (account.Name is null && epi.Text("EpiPartyDetails/EpiBeneficiaryPartyDetails/EpiNameAddressDetails") is { } payee && !v.Seller.Name.Trim().StartsWith(payee, StringComparison.Ordinal))
            {
                int at = v.Accounts.IndexOf(account);
                account = account with { Name = payee };
                if (at >= 0) v.Accounts[at] = account;
            }
            v.Accounts.Remove(account);
            v.Accounts.Insert(0, account);
        }
        v.PaymentReference = epi.Text("EpiPaymentInstructionDetails/EpiRemittanceInfoIdentifier");
        v.DueDate ??= epi.Date("EpiPaymentInstructionDetails/EpiDateOptionDate") is { } day && day != v.IssueDate ? day : null;
        Reading.Means(v, epi.Text("EpiPaymentInstructionDetails/EpiPaymentMeansCode"));
        epi.Skip("EpiIdentificationDetails", "EpiPartyDetails", "EpiPaymentInstructionDetails/EpiCharge", "EpiPaymentInstructionDetails/EpiDateOptionDate");
        _root.Skip("VirtualBankBarcode"); // the account, the amount, the reference and the due date once more
    }

    private void Lines()
    {
        foreach (XmlIn r in _root.All("InvoiceRow"))
        {
            // The price after a discount in the price itself is the one an invoice counts with; the one before it is told beside it.
            decimal? price = r.Number("UnitPriceNetAmount") ?? r.Number("UnitPriceAmount"), net = Money(r, "RowVatExcludedAmount");
            XmlIn? quantity = r["InvoicedQuantity"] ?? r["DeliveredQuantity"] ?? r["OrderedQuantity"];
            decimal? gross = Money(r, "RowAmount"), tax = Money(r, "RowVatAmount");
            string note = string.Join('\n', r.All("RowFreeText").Select(t => t.Value).OfType<string>());
            if (price is null && net is null && gross is null && quantity is null) { TextRow(r, note); continue; }
            decimal count = (quantity?.Decimal ?? _sign) * _sign, each = price ?? 0;
            if (each < 0) (each, count) = (-each, -count); // a credit may be told in the price as well as in the quantity
            (VatCategory category, decimal rate) = Tax(r, "RowVatCode", "RowVatRatePercent");
            // A row that tells only its amount with tax: the tax is taken off, by its amount or by its rate.
            if (net is null && gross is { } withTax) net = tax is { } t ? withTax - t : Invoice.Round(withTax / (1 + rate / 100));
            var line = new InvoiceLine
            {
                Id = r.Text("RowPositionIdentifier"), OrderLine = r.Text("RowOrderPositionIdentifier"), Name = r.Text("ArticleName") ?? "", Description = r.Text("ArticleDescription"), Note = note.Length == 0 ? null : note,
                SellerItemId = r.Text("ArticleIdentifier"), BuyerItemId = r.Text("BuyerArticleIdentifier"), StandardItemId = Reading.Identifier(r["EanCode"], "SchemeID"), Period = Period(r, "StartDate", "EndDate"),
                Quantity = count, UnitText = quantity?.Attribute("QuantityUnitCode"), UnitPrice = each, PriceQuantity = r.Number("UnitPriceBaseQuantity") ?? 1, VatCategory = category, VatRate = rate, NetAmount = net,
            };
            line.Unit = quantity?.Attribute("QuantityUnitCodeUN") ?? (line.UnitText is null ? "C62" : Codes.Unit(line.UnitText));
            if (r["RowDiscountAmount"] is not null) line.Allowances.Add(Discount(r));
            else if (r.Number("RowDiscountPercent") is { } percent and not 0)
            {
                // A discount told only as a percentage: its amount is that part of the row's price.
                decimal before = Invoice.Round(count * each / (line.PriceQuantity == 0 ? 1 : line.PriceQuantity));
                line.Allowances.Add(new() { Percent = percent, BaseAmount = before, Amount = Invoice.Round(before * percent / 100), Reason = r.Text("RowDiscountTypeText"), ReasonCode = r.Text("RowDiscountTypeCode") });
            }
            line.Allowances.AddRange(r.All("RowProgressiveDiscountDetails").Select(Discount));
            line.Allowances.AddRange(r.All("RowChargeDetails").Select(c => Allowance(c, "ReasonText", true, default)));
            _invoice.Lines.Add(line);
        }
    }

    /// <summary>A row without a price is a remark on the row before it, or on the invoice when it is the first.</summary>
    private void TextRow(XmlIn r, string note)
    {
        string text = string.Join('\n', new[] { r.Text("ArticleName"), r.Text("ArticleDescription"), note }.Where(t => !string.IsNullOrEmpty(t)));
        if (text.Length == 0) return;
        if (_invoice.Lines.LastOrDefault() is { } line) line.Note = line.Note is null ? text : line.Note + "\n" + text;
        else _invoice.Notes.Add(text);
    }

    private decimal? Money(XmlIn? from, string name) => from?.Number(name) is { } amount ? amount * _sign : null;

    private static InvoicePeriod? Period(XmlIn from, string start, string end) => (from.Date(start), from.Date(end)) is var (first, last) && (first ?? last) is not null ? new(first, last) : null;

    /// <summary>The kind of tax. Before version 3.0 it was not always told: with a rate it is the standard one, and without one the nearest is a rate of zero.</summary>
    private static (VatCategory, decimal) Tax(XmlIn from, string code, string percent)
    {
        decimal rate = from.Number(percent) ?? 0;
        return (from.Text(code) is { } category ? Codes.Category(category) : rate > 0 ? VatCategory.Standard : VatCategory.ZeroRated, rate);
    }

    private InvoiceAllowance Allowance(XmlIn a, string text, bool charge, (VatCategory Category, decimal Rate) tax) => new()
    {
        IsCharge = charge, Amount = Money(a, "Amount") ?? 0, BaseAmount = Money(a, "BaseAmount"), Percent = a.Number("Percent"), Reason = a.Text(text), ReasonCode = a.Text("ReasonCode"), VatCategory = tax.Category, VatRate = tax.Rate,
    };

    private InvoiceAllowance Discount(XmlIn a) => new()
    {
        Amount = Money(a, "RowDiscountAmount") ?? 0, BaseAmount = Money(a, "RowDiscountBaseAmount"), Percent = a.Number("RowDiscountPercent"), Reason = a.Text("RowDiscountTypeText"), ReasonCode = a.Text("RowDiscountTypeCode"),
    };
}
