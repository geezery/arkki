using Arkki.Pdf.Invoicing;

namespace Arkki.Tests;

/// <summary>The invoices of the invoicing tests. Every company and number is made up.</summary>
internal static class Invoices
{
    /// <summary>A Finnish invoice with everything the model has that every format can carry.</summary>
    public static Invoice Full(InvoiceType type = InvoiceType.Invoice)
    {
        var v = new Invoice
        {
            Type = type, Number = "2026-1042", IssueDate = new(2026, 11, 23), DueDate = new(2026, 12, 23), BuyerReference = "Kust. 4711", OrderReference = "PO-88", SalesOrderReference = "SO-12", ContractReference = "SOP-7",
            ProjectReference = "P-300", AccountingReference = "4000", TaxPointDate = new(2026, 11, 20), Period = new(new(2026, 11, 1), new(2026, 11, 30)), DeliveryDate = new(2026, 11, 19), DeliveryName = "Mallitilaaja Oy, varasto",
            DeliveryAddress = new() { Street = "Varastotie 1", PostCode = "40320", Town = "Jyväskylä", Country = "FI" }, PaymentReference = "RF18 5390 0754 7034", PaymentTerms = "30 päivää netto", Prepaid = 100, Rounding = 0.02m,
            Seller = { Name = "Esimerkki Konepaja Oy", TradingName = "Konepaja", CompanyId = new("1234567-1", "0212"), VatNumber = "FI12345671", TaxRegistration = "Ennakkoperintärekisterissä", LegalInformation = "Kotipaikka Tampere",
                ElectronicAddress = new("003712345671", "0216"), Operator = "NDEAFIHH", Address = { Street = "Teollisuuskatu 12", Street2 = "2. krs", Street3 = "PL 5", PostCode = "33100", Town = "Tampere", Region = "Pirkanmaa", Country = "FI" },
                Contact = { Name = "Maija Mallikas", Phone = "+358 40 123 4567", Email = "laskutus@konepaja.example" } },
            Buyer = { Name = "Mallitilaaja Oy Ab", TradingName = "Mallitilaaja", CompanyId = new("7654321-3", "0212"), VatNumber = "FI76543213", ElectronicAddress = new("003776543213", "0216"), Operator = "OKOYFIHH",
                Address = { Street = "Satamakatu 4 B 17", PostCode = "40100", Town = "Jyväskylä", Country = "FI" }, Contact = { Name = "Åke Öhman", Phone = "+358 50 765 4321", Email = "ostot@mallitilaaja.example" } },
        };
        v.Notes.Add("Kiitos tilauksestanne & tervetuloa <uudelleen>.");
        v.PrecedingInvoices.Add(new("2026-1001", new(2026, 10, 1)));
        v.PrecedingInvoices.Add(new("2026-1002"));
        v.Accounts.Add(new("FI21 1234 5600 0007 85", "NDEAFIHH", "Esimerkki Konepaja Oy"));
        v.Accounts.Add(new("FI79 4405 2020 0360 82", "ITELFIHH"));
        v.Allowances.Add(new() { Amount = 10, BaseAmount = 200, Percent = 5, Reason = "Kausialennus", ReasonCode = "95", VatRate = 25.5m });
        v.Allowances.Add(new() { IsCharge = true, Amount = 15.50m, Reason = "Rahti", ReasonCode = "FC", VatRate = 25.5m });
        v.Lines.Add(new() { Id = "10", Name = "Koneistus", Description = "CNC-sorvaus", Note = "Työ tehty 19.11.", SellerItemId = "KP-1", BuyerItemId = "M-9", StandardItemId = new("6430001234569", "0160"), OrderLine = "3",
            Period = new(new(2026, 11, 2), new(2026, 11, 19)), Quantity = 3.5m, Unit = "HUR", UnitText = "h", UnitPrice = 86.1234m, VatRate = 25.5m,
            Allowances = { new() { Amount = 30, BaseAmount = 300, Percent = 10, Reason = "Alennus", ReasonCode = "95" }, new() { IsCharge = true, Amount = 5, Reason = "Pientarvikkeet", ReasonCode = "ABL" } } });
        v.Lines.Add(new() { Id = "20", Name = "Ruuvi M8", Quantity = 2500, UnitText = "kpl", UnitPrice = 12.40m, PriceQuantity = 1000, VatRate = 25.5m });
        v.Lines.Add(new() { Id = "30", Name = "Käsikirja", Quantity = 1, UnitText = "kpl", UnitPrice = 20, VatRate = 13.5m });
        v.Attachments.Add(new("Ohjeet", "Käyttöohjeet") { Link = "https://konepaja.example/ohjeet" });
        return v;
    }

    /// <summary>The least an invoice between two German companies needs, with one line of 100 euros.</summary>
    public static Invoice German(VatCategory category = VatCategory.Standard, decimal rate = 19)
    {
        var v = new Invoice
        {
            Number = "R-1", IssueDate = new(2026, 11, 23), DueDate = new(2026, 12, 23), BuyerReference = "04011000-12345-03",
            Seller = { Name = "Muster GmbH", VatNumber = "DE123456789", ElectronicAddress = new("rechnung@muster.example", "EM"), Address = { Street = "Musterweg 1", PostCode = "10115", Town = "Berlin", Country = "DE" }, Contact = { Name = "Erika Muster", Phone = "+49 30 123456", Email = "erika@muster.example" } },
            Buyer = { Name = "Beispiel AG", VatNumber = "DE987654321", ElectronicAddress = new("eingang@beispiel.example", "EM"), Address = { Street = "Beispielplatz 2", PostCode = "20095", Town = "Hamburg", Country = "DE" } },
        };
        v.Accounts.Add(new("DE89 3704 0044 0532 0130 00"));
        v.Lines.Add(new() { Name = "Beratung", UnitPrice = 100, VatCategory = category, VatRate = rate });
        return v;
    }
}
