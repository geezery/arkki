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

    /// <summary>The full invoice as a format can carry it: the profiles Basic and Basic WL of Factur-X have no place for a rounding.</summary>
    public static Invoice For(InvoiceFormat format, InvoiceType type = InvoiceType.Invoice)
    {
        Invoice v = Full(type);
        if (format is InvoiceFormat.FacturXBasic or InvoiceFormat.FacturXBasicWl) v.Rounding = 0;
        return v;
    }

    /// <summary>True for the profiles of Factur-X that carry less than EN 16931 has, so that an invoice does not come back whole from them.</summary>
    public static bool IsSmaller(InvoiceFormat format) => format is InvoiceFormat.FacturXMinimum or InvoiceFormat.FacturXBasicWl or InvoiceFormat.FacturXBasic;

    /// <summary>The least an invoice between two German companies needs, with one line of 100 euros.</summary>
    public static Invoice German(VatCategory category = VatCategory.Standard, decimal rate = 19)
    {
        var v = new Invoice
        {
            Number = "R-1", IssueDate = new(2026, 11, 23), DueDate = new(2026, 12, 23), DeliveryDate = new(2026, 11, 20), BuyerReference = "04011000-12345-03",
            Seller = { Name = "Muster GmbH", VatNumber = "DE123456789", ElectronicAddress = new("DE123456789", "9930"), Address = { Street = "Musterweg 1", PostCode = "10115", Town = "Berlin", Country = "DE" }, Contact = { Name = "Erika Muster", Phone = "+49 30 123456", Email = "erika@muster.example" } },
            Buyer = { Name = "Beispiel AG", VatNumber = "DE987654321", ElectronicAddress = new("DE987654321", "9930"), Address = { Street = "Beispielplatz 2", PostCode = "20095", Town = "Hamburg", Country = "DE" } },
        };
        v.Accounts.Add(new("DE89 3704 0044 0532 0130 00"));
        v.Lines.Add(new() { Name = "Beratung", UnitPrice = 100, VatCategory = category, VatRate = rate });
        return v;
    }

    /// <summary>A right invoice within one country, as Peppol's rules for that country want it: SE, NO, DK, NL, IT, GR, IS or SK.</summary>
    public static Invoice Domestic(string country)
    {
        var v = new Invoice { Number = "1042", IssueDate = new(2026, 11, 23), DueDate = new(2026, 12, 23), BuyerReference = "REF-1" };
        (string currency, decimal rate) = country switch { "SE" => ("SEK", 25m), "NO" => ("NOK", 25m), "DK" => ("DKK", 25m), "IS" => ("ISK", 24m), "NL" => ("EUR", 21m), "IT" => ("EUR", 22m), "GR" => ("EUR", 24m), _ => ("EUR", 23m) };
        v.Currency = currency;
        v.Lines.Add(new() { Name = "Service", UnitPrice = 100, VatRate = rate });
        InvoiceParty s = v.Seller, b = v.Buyer;
        void Party(InvoiceParty p, string name, string street, string postCode, string town, string? number, string? scheme, string? vat)
        {
            (p.Name, p.VatNumber) = (name, vat);
            (p.Address.Street, p.Address.PostCode, p.Address.Town, p.Address.Country) = (street, postCode, town, country);
            if (number is not null) (p.CompanyId, p.ElectronicAddress) = (new(number, scheme), new(number, scheme));
        }
        switch (country)
        {
            case "SE":
                Party(s, "Exempel Verkstad AB", "Storgatan 1", "111 22", "Stockholm", "5566778899", "0007", "SE556677889901");
                Party(b, "Mönster Handel AB", "Hamngatan 2", "411 14", "Göteborg", "2120000142", "0007", "SE212000014201");
                s.TaxRegistration = "Godkänd för F-skatt";
                v.Accounts.Add(new("1234567", "SE:BANKGIRO"));
                break;
            case "NO":
                Party(s, "Eksempel Verksted AS", "Storgata 1", "0155", "Oslo", "923609016", "0192", "NO923609016MVA");
                Party(b, "Mønster Handel AS", "Havnegata 2", "5003", "Bergen", "987654325", "0192", "NO987654325MVA");
                s.TaxRegistration = "Foretaksregisteret";
                v.Accounts.Add(new("NO93 8601 1117 947"));
                break;
            case "DK":
                Party(s, "Eksempel Værksted ApS", "Hovedgaden 1", "1050", "København", "12345678", "0184", "DK12345678");
                Party(b, "Mønster Handel A/S", "Havnegade 2", "8000", "Aarhus", "87654321", "0184", "DK87654321");
                v.PaymentMeans = "42";
                v.Accounts.Add(new("1234567890", "1234"));
                break;
            case "NL":
                Party(s, "Voorbeeld Garage B.V.", "Hoofdstraat 1", "1011 AB", "Amsterdam", "12345678", "0106", "NL123456789B01");
                Party(b, "Model Handel B.V.", "Havenstraat 2", "3011 AB", "Rotterdam", "87654321", "0106", "NL987654321B02");
                v.Accounts.Add(new("NL91 ABNA 0417 1643 00"));
                break;
            case "IT":
                Party(s, "Officina Esempio S.r.l.", "Via Roma 1", "00100", "Roma", null, null, "IT01234567897");
                Party(b, "Cliente Esempio S.p.A.", "Via Milano 2", "20100", "Milano", null, null, null);
                (s.ElectronicAddress, s.TaxRegistration, b.ElectronicAddress) = (new("IT01234567897", "0211"), "01234567897", new("ABC123", "0201"));
                v.Accounts.Add(new("IT60 X054 2811 1010 0000 0123 456"));
                break;
            case "GR":
                Party(s, "Paradeigma Synergeio A.E.", "Odos Stadiou 1", "105 62", "Athina", null, null, "EL090253583");
                Party(b, "Ypodeigma Emporiki A.E.", "Odos Egnatia 2", "546 26", "Thessaloniki", null, null, "EL123456783");
                (s.TradingName, s.ElectronicAddress, b.TradingName, b.ElectronicAddress) = (s.Name, new("090253583", "9933"), b.Name, new("123456783", "9933"));
                v.Number = "090253583|23/11/2026|0|1.1|A|1042";
                v.Attachments.Add(new("400001234567890", "##M.AR.K##"));
                v.Attachments.Add(new("Invoice", "##INVOICE|URL##") { Link = "https://synergeio.example/1042" });
                v.Accounts.Add(new("GR16 0110 1250 0000 0001 2300 695"));
                break;
            case "IS":
                Party(s, "Dæmi Verkstæði ehf.", "Borgartún 1", "105", "Reykjavík", "5501692829", "0196", "IS123456");
                Party(b, "Fyrirmynd Verslun hf.", "Hafnarstræti 2", "600", "Akureyri", "4703012230", "0196", null);
                v.PaymentMeans = "42";
                v.Accounts.Add(new("011126001234"));
                v.Attachments.Add(new("2026-12-30", "EINDAGI"));
                break;
            default:
                Party(s, "Príklad Servis s.r.o.", "Hlavná 1", "811 01", "Bratislava", "2021234567", "0245", "SK2021234567");
                Party(b, "Vzor Obchod a.s.", "Prístavná 2", "040 01", "Košice", "2027654321", "0245", "SK2027654321");
                v.Accounts.Add(new("SK31 1200 0000 1987 4263 7541"));
                break;
        }
        return v;
    }
}
