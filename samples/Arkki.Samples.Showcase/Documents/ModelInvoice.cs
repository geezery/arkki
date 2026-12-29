using System.Globalization;
using System.Text;
using Arkki.Pdf;
using Arkki.Pdf.Invoicing;

namespace Arkki.Samples.Showcase;

/// <summary>
/// An invoice and a credit note made with <c>Arkki.Pdf.Invoicing</c>: the program fills in one model of the invoice, and the
/// package writes the pages, the message inside them, and the same invoice in every other format.
/// </summary>
internal static class ModelInvoice
{
    private const string Logo = """
        <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 190 44">
          <path d="M4 40L22 4l18 36h-9l-9-19-9 19z" fill="#0F5C5C"/><circle cx="22" cy="33" r="5" fill="#E0A030"/>
          <text x="52" y="31" font-family="sans-serif" font-size="25" font-weight="bold" fill="#0F5C5C">Tunturi</text>
        </svg>
        """;

    /// <summary>The seller is the same on every invoice, so a program makes it once.</summary>
    private static InvoiceParty Seller() => new()
    {
        Name = "Tunturi Engineering Oy", TradingName = "Tunturi", VatNumber = "FI12345671", CompanyId = new("1234567-1", "0212"), TaxRegistration = "Prepayment register", LegalInformation = "Domicile Oulu, Finland",
        ElectronicAddress = new("003712345671", "0216"), Operator = "NDEAFIHH", Address = new() { Street = "Insinöörintie 3", PostCode = "90100", Town = "Oulu", Country = "FI" },
        Contact = new() { Name = "Aino Salmi", Phone = "+358 40 555 0101", Email = "billing@tunturi.example" },
    };

    /// <summary>A Finnish engineering office bills a German customer: the buyer pays the tax, so the invoice has none and says why.</summary>
    public static Invoice Invoice()
    {
        var invoice = new Invoice
        {
            Number = "2026-0318", IssueDate = new(2026, 11, 27), DueDate = new(2026, 12, 27), Currency = "EUR", Type = InvoiceType.Invoice,
            BuyerReference = "Nordhafen / K. Vogt", OrderReference = "NH-4471", SalesOrderReference = "SO-0092", ContractReference = "FA-2025-11", ProjectReference = "Nordhafen", AccountingReference = "6300",
            Period = new(new(2026, 11, 1), new(2026, 11, 30)), DeliveryDate = new(2026, 11, 26), TaxPointDate = new(2026, 11, 30),
            DeliveryName = "Site office", DeliveryAddress = new() { Street = "Kaistraße 7", Street2 = "Gate 3", Street3 = "Pier B", PostCode = "24159", Town = "Kiel", Region = "Schleswig-Holstein", Country = "DE" },
            PaymentReference = "RF18 5390 0754 7034", PaymentMeans = "58", PaymentTerms = "30 days net", LateInterestPercent = 9.5m, Prepaid = 1500m, Rounding = 0m,
        };
        invoice.Seller = Seller();
        invoice.Buyer = new InvoiceParty { Name = "Nordhafen Bau GmbH", VatNumber = "DE123456789", ElectronicAddress = new("DE123456789", "9930"), Address = new() { Street = "Hafenallee 21", PostCode = "24103", Town = "Kiel", Country = "DE" }, Contact = new InvoiceContact { Name = "Katrin Vogt" } };
        invoice.Accounts.Add(new("FI21 1234 5600 0007 85", "NDEAFIHH"));
        invoice.Notes.Add("Thank you for your order. The measurements are in the attached table.");
        invoice.VatExemptions.Add(new(VatCategory.ReverseCharge, "Reverse charge, Article 196 of Directive 2006/112/EC", "VATEX-EU-AE"));

        invoice.Lines.Add(new() { Id = "1", Name = "Structural design", Description = "Quay wall, sections 4 to 7", Quantity = 62.5m, Unit = "HUR", UnitText = "h", UnitPrice = 98, SellerItemId = "ENG-1", OrderLine = "10", VatCategory = VatCategory.ReverseCharge });
        invoice.Lines.Add(new() { Id = "2", Name = "Site survey", Note = "Two people", Quantity = 3, Unit = "DAY", UnitPrice = 1240, BuyerItemId = "VM-2", Period = new(new(2026, 11, 9), new(2026, 11, 11)), VatCategory = VatCategory.ReverseCharge });
        var anchors = new InvoiceLine { Id = "3", Name = "Survey markers", StandardItemId = new("6430001234569", "0160"), Quantity = 400, UnitPrice = 38.50m, PriceQuantity = 100, VatCategory = VatCategory.ReverseCharge, VatRate = 0 };
        anchors.Allowances.Add(new() { Reason = "Quantity discount", ReasonCode = "95", Percent = 10, BaseAmount = 154, Amount = 15.40m });
        invoice.Lines.Add(anchors);
        invoice.Allowances.Add(new() { IsCharge = true, Reason = "Travel", ReasonCode = "ABL", Amount = 420, VatCategory = VatCategory.ReverseCharge, VatRate = 0 });
        invoice.Attachments.Add(new("Survey", "Measurements of the quay") { FileName = "survey.csv", MediaType = "text/csv", Content = "point;x;y;z\nA1;12.40;3.15;-0.82\nA2;18.91;3.17;-0.79\n"u8.ToArray() });
        invoice.Attachments.Add(new("Drawings", "Drawings in the project bank") { Link = "https://tunturi.example/nordhafen" });
        return invoice;
    }

    public static byte[] BuildInvoice()
    {
        Invoice invoice = Invoice();
        // What a receiver would refuse is known before anything is sent.
        if (InvoiceXml.Check(invoice, InvoiceFormat.FacturX).FirstOrDefault(i => i.IsError) is { } error) throw new InvalidOperationException(error.ToString());
        PdfDocument document = InvoicePdf.Render(invoice, new InvoicePdfOptions
        {
            Font = Faces.Sans, BoldFont = Faces.SansBold, Language = InvoiceLanguage.English, Accent = Color.FromHex("#0F5C5C"), Accessible = true, PdfA = PdfAProfile.A3a, PaymentCodes = true,
            LogoGraphic = PdfGraphic.FromSvg(Logo, new SvgOptions().AddFont("sans-serif", Faces.Sans, Faces.SansBold)),
        });
        InvoicePdf.Embed(document, invoice);
        return document.ToArray();
    }

    /// <summary>
    /// A German firm bills a town: an authority in Germany takes XRechnung, and finds its own office by the Leitweg-ID that
    /// the invoice has as the buyer's reference. The message is inside the printed invoice, as in Factur-X.
    /// </summary>
    public static byte[] BuildXRechnung()
    {
        var invoice = new Invoice
        {
            Number = "RE-2026-0412", IssueDate = new(2026, 12, 1), DueDate = new(2026, 12, 31), BuyerReference = "04011000-12345-03", OrderReference = "B-2026-771",
            Period = new(new(2026, 11, 1), new(2026, 11, 30)), DeliveryDate = new(2026, 11, 28), PaymentReference = "RE-2026-0412", PaymentTerms = "Zahlbar innerhalb von 30 Tagen ohne Abzug",
        };
        invoice.Seller = new InvoiceParty
        {
            Name = "Lindenhof Garten- und Landschaftsbau GmbH", VatNumber = "DE123456789", CompanyId = new("HRB 20417"), LegalInformation = "Amtsgericht Bremen, Geschäftsführerin Jana Brandt",
            ElectronicAddress = new("rechnung@lindenhof.example", "EM"), Address = new() { Street = "Am Deich 14", PostCode = "28199", Town = "Bremen", Country = "DE" },
            Contact = new() { Name = "Jana Brandt", Phone = "+49 421 555 0140", Email = "rechnung@lindenhof.example" },
        };
        invoice.Buyer = new InvoiceParty
        {
            Name = "Freie Hansestadt Bremen, Umweltbetrieb", ElectronicAddress = new("04011000-12345-03", "0204"),
            Address = new() { Street = "Willy-Brandt-Platz 7", PostCode = "28215", Town = "Bremen", Country = "DE" }, Contact = new() { Name = "Referat 31, Grünflächen" },
        };
        invoice.Accounts.Add(new("DE89 3704 0044 0532 0130 00", "COBADEFFXXX", "Lindenhof GmbH"));
        invoice.Lines.Add(new() { Name = "Pflege der Parkanlage Bürgerpark", Description = "Rasen, Hecken und Wege, November 2026", Quantity = 86, Unit = "HUR", UnitPrice = 54, VatRate = 19 });
        invoice.Lines.Add(new() { Name = "Winterlinde, Hochstamm 16-18", Description = "Geliefert und gepflanzt", Quantity = 12, Unit = "H87", UnitPrice = 289, VatRate = 19 });
        invoice.Lines.Add(new() { Name = "Blumenzwiebeln, gemischt", Description = "Ermäßigter Steuersatz", Quantity = 40, Unit = "KGM", UnitPrice = 18.50m, VatRate = 7 });
        if (InvoiceXml.Check(invoice, InvoiceFormat.XRechnungCii).FirstOrDefault(i => i.IsError) is { } error) throw new InvalidOperationException(error.ToString());
        PdfDocument document = InvoicePdf.Render(invoice, new InvoicePdfOptions
        {
            Font = Faces.Sans, BoldFont = Faces.SansBold, Language = InvoiceLanguage.German, Accent = Color.FromHex("#3F6B2A"), Accessible = true, PdfA = PdfAProfile.A3a, PaymentCodes = true,
        });
        InvoicePdf.Embed(document, invoice, InvoiceFormat.XRechnungCii);
        return document.ToArray();
    }

    /// <summary>
    /// A French studio bills a French customer. The profile Extended of Factur-X has a place for the penalty for late payment,
    /// which a French invoice has to state, so the message says it as a number and not only in words.
    /// </summary>
    public static byte[] BuildFrench()
    {
        var invoice = new Invoice
        {
            Number = "FA-2026-0147", IssueDate = new(2026, 12, 3), DueDate = new(2027, 1, 2), BuyerReference = "Service achats", OrderReference = "BC-2026-388", DeliveryDate = new(2026, 11, 30),
            PaymentReference = "FA-2026-0147", PaymentTerms = "Paiement à 30 jours, sans escompte. Indemnité forfaitaire pour frais de recouvrement : 40 €.", LateInterestPercent = 10.15m,
        };
        invoice.Seller = new InvoiceParty
        {
            Name = "Atelier Lumière SARL", VatNumber = "FR11123456782", CompanyId = new("123456782", "0002"), LegalInformation = "SARL au capital de 20 000 €, RCS Lyon 123 456 782",
            ElectronicAddress = new("123456782", "0002"), Address = new() { Street = "14 rue des Tanneurs", PostCode = "69005", Town = "Lyon", Country = "FR" },
            Contact = new() { Name = "Claire Morel", Phone = "+33 4 55 55 01 47", Email = "facturation@atelier-lumiere.example" },
        };
        invoice.Buyer = new InvoiceParty
        {
            Name = "Musée des Arts du Verre", VatNumber = "FR14987654324", CompanyId = new("987654324", "0002"), ElectronicAddress = new("987654324", "0002"),
            Address = new() { Street = "2 place de la Verrerie", PostCode = "54000", Town = "Nancy", Country = "FR" }, Contact = new() { Name = "Hélène Petit" },
        };
        invoice.Accounts.Add(new("FR76 3000 6000 0112 3456 7890 189", "AGRIFRPP", "Atelier Lumière SARL"));
        invoice.Lines.Add(new() { Name = "Conception de l'éclairage", Description = "Salles 3 à 5, étude et plans", Quantity = 42, Unit = "HUR", UnitPrice = 85, VatRate = 20 });
        invoice.Lines.Add(new() { Name = "Projecteur à LED, 3000 K", Description = "Fourni et réglé", Quantity = 24, Unit = "H87", UnitPrice = 139.50m, VatRate = 20 });
        invoice.Lines.Add(new() { Name = "Catalogue de l'exposition", Description = "Taux réduit", Quantity = 60, Unit = "H87", UnitPrice = 12, VatRate = 5.5m });
        invoice.Allowances.Add(new() { Reason = "Remise partenaire", ReasonCode = "95", Percent = 5, BaseAmount = 3570, Amount = 178.50m, VatRate = 20 });
        if (InvoiceXml.Check(invoice, InvoiceFormat.FacturXExtended).FirstOrDefault(i => i.IsError) is { } error) throw new InvalidOperationException(error.ToString());
        PdfDocument document = InvoicePdf.Render(invoice, new InvoicePdfOptions
        {
            Font = Faces.Sans, BoldFont = Faces.SansBold, Language = InvoiceLanguage.French, Accent = Color.FromHex("#7A3B69"), Accessible = true, PdfA = PdfAProfile.A3a, PaymentCodes = true,
        });
        InvoicePdf.Embed(document, invoice, InvoiceFormat.FacturXExtended);
        return document.ToArray();
    }

    /// <summary>The name under which the Estonian message is inside the printed invoice.</summary>
    public const string EstonianFileName = "e-arve.xml";

    /// <summary>
    /// An Estonian sawmill bills an Estonian builder: printed in Estonian, and inside it the Estonian e-invoice (e-arve), which
    /// the operators and banks of Estonia carry. The reference number is the one the buyer's bank asks for.
    /// </summary>
    public static byte[] BuildEstonian()
    {
        var invoice = new Invoice
        {
            Number = "A-2026-0911", IssueDate = new(2026, 12, 4), DueDate = new(2026, 12, 18), BuyerReference = "Objekt Ranna 7", ContractReference = "L-2026-14", DeliveryDate = new(2026, 12, 2),
            PaymentReference = "1234561", PaymentTerms = "14 päeva",
        };
        invoice.Seller = new InvoiceParty
        {
            Name = "Tammiku Puit OÜ", VatNumber = "EE123456789", CompanyId = new("12345678", "0191"), ElectronicAddress = new("12345678", "0191"),
            Address = new() { Street = "Saeveski tee 5", PostCode = "80010", Town = "Pärnu", Country = "EE" }, Contact = new() { Name = "Mari Tamm", Phone = "+372 5555 0911", Email = "arved@tammikupuit.example" },
        };
        invoice.Buyer = new InvoiceParty
        {
            Name = "Rannaehitus AS", VatNumber = "EE987654321", CompanyId = new("87654321", "0191"), ElectronicAddress = new("87654321", "0191"),
            Address = new() { Street = "Ranna puiestee 7", PostCode = "10150", Town = "Tallinn", Country = "EE" }, Contact = new() { Name = "Jüri Õun" },
        };
        invoice.Accounts.Add(new("EE38 2200 2210 2014 5685", "HABAEE2X"));
        invoice.Lines.Add(new() { Name = "Höövelmaterjal, kuusk 45 × 95", Description = "C24, pikkus 4,2 m", Quantity = 6.5m, Unit = "MTQ", UnitPrice = 412, VatRate = 24 });
        invoice.Lines.Add(new() { Name = "Terrassilaud, lehis 28 × 120", Quantity = 180, Unit = "MTR", UnitPrice = 4.85m, VatRate = 24 });
        var delivery = new InvoiceLine { Name = "Vedu objektile", Quantity = 1, UnitPrice = 95, VatRate = 24 };
        delivery.Allowances.Add(new() { Reason = "Püsikliendi soodustus", ReasonCode = "95", Percent = 20, BaseAmount = 95, Amount = 19 });
        invoice.Lines.Add(delivery);
        if (InvoiceXml.Check(invoice, InvoiceFormat.EstonianEInvoice).FirstOrDefault(i => i.IsError) is { } error) throw new InvalidOperationException(error.ToString());
        PdfDocument document = InvoicePdf.Render(invoice, new InvoicePdfOptions
        {
            Font = Faces.Sans, BoldFont = Faces.SansBold, Language = InvoiceLanguage.Estonian, Accent = Color.FromHex("#1F4E79"), Accessible = true, PdfA = PdfAProfile.A3b, PaymentCodes = true,
        });
        PdfAttachment message = document.Attach(EstonianFileName, InvoiceXml.Write(invoice, InvoiceFormat.EstonianEInvoice), "text/xml", "Sama arve Eesti e-arvena");
        message.Relationship = PdfAttachmentRelationship.Alternative;
        return document.ToArray();
    }

    /// <summary>A Swedish credit note for a part of an earlier invoice, rounded to whole kronor.</summary>
    public static byte[] BuildCreditNote()
    {
        var credit = new Invoice { Type = InvoiceType.CreditNote, Number = "K-2051", IssueDate = new(2026, 12, 2), Currency = "SEK", BuyerReference = "Lars Ek", Rounding = 0.25m };
        credit.PrecedingInvoices.Add(new("F-20871", new(2026, 11, 14)));
        (credit.Seller.Name, credit.Seller.VatNumber, credit.Seller.CompanyId, credit.Seller.TaxRegistration) = ("Esimerkki Konepaja AB", "SE556000475501", new("5560004755", "0007"), "Godkänd för F-skatt");
        (credit.Seller.Address.Street, credit.Seller.Address.PostCode, credit.Seller.Address.Town, credit.Seller.Address.Country) = ("Lagergatan 8", "211 20", "Malmö", "SE");
        (credit.Seller.Contact.Email, credit.Seller.ElectronicAddress) = ("faktura@esimerkkikonepaja.example", new("5560004755", "0007"));
        (credit.Buyer.Name, credit.Buyer.CompanyId, credit.Buyer.ElectronicAddress) = ("Ek Byggkonsult AB", new("5560001553", "0007"), new("5560001553", "0007"));
        (credit.Buyer.Address.Street, credit.Buyer.Address.PostCode, credit.Buyer.Address.Town, credit.Buyer.Address.Country) = ("Storgatan 40", "582 23", "Linköping", "SE");
        credit.Lines.Add(new() { Name = "Lagerbussning 40 mm", Description = "Skadad i transporten", Quantity = 12, UnitText = "st", UnitPrice = 89.50m, VatRate = 25 });
        credit.Lines.Add(new() { Name = "Packningar, 100 st", Quantity = 1, UnitText = "fp", UnitPrice = 145, VatRate = 25 });
        credit.Notes.Add("Beloppet återbetalas till samma konto som fakturan betalades från.");
        PdfDocument document = InvoicePdf.Render(credit, new InvoicePdfOptions { Font = Faces.Sans, BoldFont = Faces.SansBold, Language = InvoiceLanguage.Swedish, Logo = PdfImage.Load(Faces.Bytes("logo.png")), PdfA = PdfAProfile.A3b });
        PdfAttachment message = document.Attach(PeppolInvoice.FileName, InvoiceXml.Write(credit, InvoiceFormat.PeppolBis), "text/xml", "The same credit note as Peppol BIS Billing 3.0");
        message.Relationship = PdfAttachmentRelationship.Alternative;
        return document.ToArray();
    }

    /// <summary>One invoice in every format, read back and checked: what a program that receives invoices does.</summary>
    public static string EveryFormat()
    {
        var o = new StringBuilder();
        Invoice invoice = Invoice();
        // Finvoice sends files in a message of their own, and its reminders of what it leaves out are warnings.
        foreach (InvoiceFormat format in Enum.GetValues<InvoiceFormat>())
        {
            byte[] message = InvoiceXml.Write(invoice, format);
            InvoiceMessage read = InvoiceXml.Read(message);
            InvoiceTotals sums = read.Invoice.Totals!;
            string tax = string.Join(", ", sums.VatBreakdown.Select(v => string.Create(CultureInfo.InvariantCulture, $"{v.Category} {v.Rate} % of {v.Base}: {v.Tax}")));
            o.Append(CultureInfo.InvariantCulture, $"{read.Format}, {read.Specification}: {read.Xml.Length} bytes, {read.NotRead.Count} elements not read\n");
            o.Append(CultureInfo.InvariantCulture, $"  lines {sums.Lines}, discounts {sums.Allowances}, charges {sums.Charges}, net {sums.Net}, VAT {sums.Vat} ({tax}), gross {sums.Gross}, to pay {sums.Payable}\n");
            foreach (InvoiceIssue issue in InvoiceXml.Check(invoice, format)) o.Append(CultureInfo.InvariantCulture, $"  {(issue.IsError ? "error" : "warning")} {issue.Rule}: {issue.Message}\n");
        }

        // The sums before anything is written, and what is said of a message whose sums are wrong.
        o.Append(CultureInfo.InvariantCulture, $"The first line is {invoice.Lines[0].CalculateNet()}, and the invoice {invoice.CalculateTotals().Payable}.\n");
        invoice.Lines[0].NetAmount = 6000;
        invoice.Totals = invoice.CalculateTotals() with { Gross = 1 };
        foreach (InvoiceIssue issue in InvoiceXml.Check(invoice, InvoiceFormat.PeppolBis)) o.Append(CultureInfo.InvariantCulture, $"  {issue}\n");
        return o.ToString();
    }
}
