using System.Globalization;
using Arkki.Pdf;
using Arkki.Pdf.Barcodes;
using Arkki.Pdf.Layout;
using Arkki.Samples.FacturX;
using Arkki.Samples.Finvoice;

namespace Arkki.Samples.Showcase;

/// <summary>
/// An invoice in the manner of each country: its language, its numbers and dates, its business identity, and the way it is paid.
/// Sweden pays by bankgiro and OCR number, Norway by KID, Denmark by an FIK code, Estonia by IBAN and an RF reference, and
/// the German one is a Factur-X (ZUGFeRD) hybrid that a program reads without a person. The others carry the same invoice as
/// the Peppol message their country uses. The Finnish invoice is <see cref="FinnishInvoice"/>.
/// </summary>
internal static class CountryInvoice
{
    private const char Space = '\u00A0';
    private static readonly DateOnly Issued = new(2027, 3, 1);

    private enum Look { Cover, Side, Plain }

    private sealed record Line(string Name, string Note, decimal Quantity, string Unit, decimal Price)
    {
        public decimal Net => Math.Round(Quantity * Price, 2, MidpointRounding.AwayFromZero);
    }

    private sealed record Words(string Invoice, string Number, string Date, string Due, string Customer, string YourRef, string Item, string Quantity, string Price, string Sum, string Net, string Vat, string Total, string Page, string Terms);

    private sealed record Party(string Name, string Street, string City, string Id);

    private sealed record Sheet(string Language, Look Look, Color Main, Color Accent, string Tagline, Party Seller, Party Buyer, string YourRef, string Contact, string Footer, string InvoiceNumber, DateOnly Due,
        string Currency, decimal VatRate, char Group, char Decimal, string DateFormat, Words Words, Line[] Lines, Func<Sheet, Typeset, Element> Pay, bool WholeCrowns = false)
    {
        public decimal Net => Lines.Sum(l => l.Net);
        public decimal Vat => Math.Round(Net * VatRate / 100, 2, MidpointRounding.AwayFromZero);
        public decimal Rounding => WholeCrowns ? Math.Round(Net + Vat, 0, MidpointRounding.AwayFromZero) - Net - Vat : 0;
        public decimal Total => Net + Vat + Rounding;

        // Written out and not taken from the system's cultures, which differ between computers.
        public string Amount(decimal v, int decimals = 2) => v.ToString("N" + decimals, new NumberFormatInfo { NumberGroupSeparator = Group.ToString(), NumberDecimalSeparator = Decimal.ToString() });
        public string Day(DateOnly d) => d.ToString(DateFormat, CultureInfo.InvariantCulture);
    }

    public static byte[] BuildSweden()
    {
        string ocr = WithLuhn("270318");
        return Render(new("SE", "0007", "Godkänd för F-skatt"), new("30", ocr, "99123458", "SE:BANKGIRO"), new("sv", Look.Cover, Color.FromHex("#1D3557"), Color.FromHex("#E9A23B"), "Möbler i björk och ull", new("Björkhaga Möbler AB", "Slöjdgatan 14", "553 16 Jönköping", WithLuhn("559900123").Insert(6, "-")), new("Hotell Tärnan AB", "Strandvägen 3", "621 55 Visby", "Org.nr " + WithLuhn("559900456").Insert(6, "-")),
            "Ingrid Åkesson", "order@bjorkhaga.example  \u00B7  036-555 01 40", "Godkänd för F-skatt  \u00B7  Momsreg.nr SE" + WithLuhn("559900123") + "01  \u00B7  Styrelsens säte: Jönköping", "270318", Issued.AddDays(30), "SEK", 25, Space, ',', "yyyy-MM-dd",
            new("Faktura", "Fakturanummer", "Fakturadatum", "Förfallodatum", "Faktureras", "Er referens", "Benämning", "Antal", "À-pris", "Belopp", "Netto", "Moms", "Att betala", "sida", "Betalningsvillkor 30 dagar netto. Vid försenad betalning debiteras dröjsmålsränta enligt räntelagen."),
            [new("Fåtölj Vinga", "Björk, ullklädsel sjögrön", 12, "st", 6450.00m), new("Bord Holme, runt 70 cm", "Massiv björk, oljad", 6, "st", 3895.50m), new("Pall Sälen", "Fårskinn, natur", 12, "st", 1290.00m), new("Leverans och montering", "Visby, två dagar", 1, "st", 8400.40m)],
            (s, type) => Slip(s, type, "Inbetalning / Girering", [("Till bankgiro", "9912-3458"), ("OCR-nummer", ocr), ("Belopp", $"{s.Amount(s.Total)} kr"), ("Betalas senast", s.Day(s.Due)), ("Betalningsmottagare", s.Seller.Name)],
                // The code of the UsingQR scheme, which Swedish banks read.
                $$"""{"uqr":1,"tp":1,"nme":"{{s.Seller.Name}}","cid":"{{s.Seller.Id}}","iref":"{{ocr}}","idt":"{{Issued:yyyyMMdd}}","ddt":"{{s.Due:yyyyMMdd}}","due":{{s.Total.ToString("0.00", CultureInfo.InvariantCulture)}},"vat":{{s.Vat.ToString("0.00", CultureInfo.InvariantCulture)}},"cur":"SEK","pt":"BG","acc":"9912-3458"}""", "Skanna och betala",
                $"#  {ocr} #  {s.Total:0} 00   {Luhn($"{s.Total:0}00")} >  99123458#41#"), WholeCrowns: true));
    }

    public static byte[] BuildNorway()
    {
        string kid = WithLuhn("00427031870"), id = WithMod11("92361845", [3, 2, 7, 6, 5, 4, 3, 2]), account = WithMod11("9710270318", [5, 4, 3, 2, 7, 6, 5, 4, 3, 2]);
        return Render(new("NO", "0192", "Foretaksregisteret"), new("30", kid, account), new("nb", Look.Side, Color.FromHex("#0E4749"), Color.FromHex("#E55934"), "Båtverksted siden 1974", new("Skarven Båtverksted AS", "Kaiveien 22", "5353 Straume", $"Org.nr {Spaced(id, 3)} MVA"), new("Lofoten Sjøtur AS", "Torget 5", "8300 Svolvær", "Org.nr " + Spaced(WithMod11("91847205", [3, 2, 7, 6, 5, 4, 3, 2]), 3)),
            "Sindre Mørk", "post@skarven.example  \u00B7  55 55 01 90", "Foretaksregisteret  \u00B7  skarven.example", "70318", Issued.AddDays(14), "NOK", 25, Space, ',', "dd.MM.yyyy",
            new("Faktura", "Fakturanr.", "Fakturadato", "Forfallsdato", "Kunde", "Deres ref.", "Beskrivelse", "Antall", "Pris", "Beløp", "Netto", "MVA", "Å betale", "side", "Betalingsfrist 14 dager. Ved for sen betaling beregnes forsinkelsesrente etter forsinkelsesrenteloven."),
            [new("Overhaling av motor", "Firesylindret diesel, 1 850 timer", 26, "t", 1190.00m), new("Impellersett", "Originaldel", 2, "stk", 1465.00m), new("Bunnsmøring, to strøk", "Skrog 11,3 m", 1, "stk", 9800.00m), new("Kranløft ut og inn", "", 2, "stk", 2650.00m), new("Vinterlagring inne", "Oktober til mars", 6, "mnd", 1875.00m)],
            (s, type) => Slip(s, type, "Betalingsinformasjon", [("Til konto", $"{account[..4]} {account[4..6]} {account[6..]}"), ("KID", kid), ("Beløp", $"kr {s.Amount(s.Total)}"), ("Forfallsdato", s.Day(s.Due)), ("Betales til", s.Seller.Name), ("IBAN", Iban.Format(WithIban("NO", account)))], null, null, null)));
    }

    public static byte[] BuildDenmark()
    {
        string cvr = WithMod11("3104827", [2, 7, 6, 5, 4, 3, 2]), payment = WithLuhn("00002703180042");
        return Render(new("DK", "0184", null), new("93", $"71#{payment}", "89270318"), new("da", Look.Cover, Color.FromHex("#B3262E"), Color.FromHex("#F3D9C9"), "Cykler til hele byen", new("Nørrevang Cykler ApS", "Fælledvej 9", "2200 København N", "CVR " + cvr), new("Aarhus Bycykler I/S", "Havnegade 41", "8000 Aarhus C", "CVR " + WithMod11("2765108", [2, 7, 6, 5, 4, 3, 2])),
            "Freja Lund", "hej@norrevang.example  \u00B7  35 55 01 20", $"CVR {cvr}  \u00B7  norrevang.example", "2027-0318", Issued.AddDays(8), "DKK", 25, '.', ',', "dd.MM.yyyy",
            new("Faktura", "Fakturanr.", "Fakturadato", "Forfaldsdato", "Kunde", "Deres ref.", "Varenavn", "Antal", "Stykpris", "Beløb", "Subtotal", "Moms", "I alt at betale", "side", "Netto 8 dage. Ved betaling efter forfald tilskrives renter efter renteloven."),
            [new("Ladcykel Oxford", "Olivengrøn, elmotor 250 W", 4, "stk", 21995.00m), new("Børnesæde til ladcykel", "", 8, "stk", 749.50m), new("Batteri 625 Wh", "Ekstra", 4, "stk", 4295.00m), new("Klargøring og levering", "Aarhus C", 1, "stk", 2400.00m)],
            (s, type) => Slip(s, type, "Betaling", [("Betalings-ID", payment), ("Kreditornummer", "89270318"), ("Beløb", $"{s.Amount(s.Total)} kr."), ("Betales senest", s.Day(s.Due)), ("Modtager", s.Seller.Name)], null, null, $"+71<{payment}+89270318<")));
    }

    public static byte[] BuildEstonia()
    {
        string iban = WithIban("EE", "7700771000270318"), reference = PaymentReference.ToRf(PaymentReference.CreateNational("270318"));
        return Render(new("EE", "0191", null), new("58", reference, iban), new("et", Look.Plain, Color.FromHex("#0A2540"), Color.FromHex("#00A7B5"), "Tarkvara sadamatele", new("Meretuul Tarkvara OÜ", "Telliskivi 60", "10412 Tallinn", "Reg-kood 12345678"), new("Saarte Praam AS", "Sadama 2", "93001 Kuressaare", "Reg-kood 87654321"),
            "Kadri Õunapuu", "arved@meretuul.example  \u00B7  +372 5550 1270", "KMKR EE123456789  \u00B7  meretuul.example", "27-0318", Issued.AddDays(14), "EUR", 24, Space, ',', "dd.MM.yyyy",
            new("Arve", "Arve number", "Kuupäev", "Maksetähtaeg", "Maksja", "Teie viide", "Nimetus", "Kogus", "Hind", "Summa", "Summa ilma käibemaksuta", "Käibemaks", "Tasuda", "lk", "Maksetähtaeg 14 päeva. Viivis 0,05 % päevas."),
            [new("Sadamakalender, kuutasu", "Märts 2027, 14 kasutajat", 14, "tk", 24.00m), new("Liidestus kaaluga", "Paigaldus ja testimine", 18, "h", 85.00m), new("Kasutajakoolitus", "Kuressaare, pool päeva", 1, "tk", 420.00m)],
            (s, type) => Slip(s, type, "Makseandmed", [("Saaja", s.Seller.Name), ("IBAN", Iban.Format(iban)), ("Viitenumber", PaymentReference.Format(reference)), ("Summa", $"{s.Amount(s.Total)} \u20AC"), ("Maksetähtaeg", s.Day(s.Due))],
                PaymentQr.TryBuild(iban, null, s.Seller.Name, s.Total, reference, null, null), "Skaneeri ja maksa", null)));
    }

    public static byte[] BuildGermany() => GermanDocument().ToArray();

    public static PdfDocument GermanDocument()
    {
        string iban = WithIban("DE", "100500000270318004"), reference = PaymentReference.ToRf(PaymentReference.CreateNational("270318"));
        Sheet sheet = new("de", Look.Side, Color.FromHex("#2B2D42"), Color.FromHex("#D90429"), "Ingenieure für Fördertechnik", new("Kessler & Brandt GmbH", "Werkstraße 18", "70435 Stuttgart", "USt-IdNr. DE123456789"), new("Hafen Lübeck Logistik GmbH", "Am Kai 7", "23552 Lübeck", "USt-IdNr. DE987654321"),
            "Jörg Süßmann", "rechnung@kessler-brandt.example  \u00B7  0711 555 0140", "Amtsgericht Stuttgart HRB 727031  \u00B7  Geschäftsführung: Anke Brandt", "RE-2027-0318", Issued.AddDays(30), "EUR", 19, '.', ',', "dd.MM.yyyy",
            new("Rechnung", "Rechnungsnr.", "Rechnungsdatum", "Fällig am", "Rechnung an", "Ihr Zeichen", "Leistung", "Menge", "Einzelpreis", "Betrag", "Nettobetrag", "USt", "Rechnungsbetrag", "Seite", "Zahlbar innerhalb von 30 Tagen ohne Abzug. Leistungszeitraum: Februar 2027."),
            [new("Konzept Containerbrücke 4", "Machbarkeit, Varianten, Kosten", 38, "h", 145.00m), new("Statische Berechnung", "Nachweis nach EN 13001", 52, "h", 155.00m), new("Abnahme vor Ort", "Lübeck, zwei Ingenieure", 16, "h", 145.00m), new("Reisekosten", "Bahn und Übernachtung", 1, "Psch", 486.20m)],
            (s, type) => Slip(s, type, "Zahlung per Überweisung", [("Empfänger", s.Seller.Name), ("IBAN", Iban.Format(iban)), ("Referenz", PaymentReference.Format(reference)), ("Betrag", $"{s.Amount(s.Total)} \u20AC"), ("Fällig am", s.Day(s.Due))],
                PaymentQr.TryBuild(iban, null, s.Seller.Name, s.Total, reference, null, null), "GiroCode", null));
        PdfDocument doc = Document(sheet);
        HybridInvoice.Embed(doc, CrossIndustryInvoiceWriter.Write(Message(sheet, iban, reference)), CrossIndustryInvoiceWriter.Profile);
        return doc;
    }

    /// <summary>The same figures as data.</summary>
    private static FinvoiceInvoice Message(Sheet s, string iban, string reference)
    {
        var inv = new FinvoiceInvoice
        {
            InvoiceTypeCode = "INV01", InvoiceNumber = s.InvoiceNumber, InvoiceDate = Issued, DueDate = s.Due, Currency = s.Currency, BuyerReference = s.YourRef, PaymentTermsText = s.Words.Terms,
            TotalVatExcluded = s.Net, TotalVat = s.Vat, TotalVatIncluded = s.Total, EpiAccountIban = iban, EpiReference = reference,
        };
        Fill(inv.Seller, s.Seller);
        Fill(inv.Buyer, s.Buyer);
        inv.VatSpecifications.Add(new FinvoiceVatSpecification(s.Net, s.VatRate, s.Vat, null));
        foreach (Line l in s.Lines)
        {
            var row = new FinvoiceRow { ArticleName = l.Name, Quantity = l.Quantity, Unit = l.Unit, UnitPrice = l.Price, VatRatePercent = s.VatRate, VatExcludedAmount = l.Net };
            row.FreeTexts.Add(l.Note);
            inv.Rows.Add(row);
        }
        return inv;

        static void Fill(FinvoiceParty to, Party from) =>
            (to.Name, to.Street, to.PostCode, to.Town, to.CountryCode, to.VatNumber) = (from.Name, from.Street, from.City[..5], from.City[6..], "DE", from.Id["USt-IdNr. ".Length..]);
    }

    /// <summary>What the message needs to know of a country besides what is printed.</summary>
    private sealed record Country(string Code, string Scheme, string? TaxNote);

    private static byte[] Render(Country country, PeppolInvoice.Payment payment, Sheet s)
    {
        PdfDocument doc = Document(s);
        doc.PdfA = PdfAProfile.A3b;
        // Peppol sends the message on its own; inside the PDF it goes along to whoever gets the invoice by email.
        doc.Attach(PeppolInvoice.FileName, PeppolInvoice.Write(s.InvoiceNumber, Issued, s.Due, s.Currency, s.YourRef, s.Words.Terms, Company(s.Seller, seller: true), Company(s.Buyer, seller: false), payment,
            [.. s.Lines.Select(l => new PeppolInvoice.Line(l.Name, l.Note, l.Quantity, l.Unit switch { "h" or "t" => "HUR", "mnd" => "MON", _ => "C62" }, l.Price, l.Net))], s.VatRate, s.Net, s.Vat, s.Rounding),
            "application/xml", "The invoice as Peppol BIS Billing 3.0").Relationship = PdfAttachmentRelationship.Alternative;
        return doc.ToArray();

        PeppolInvoice.Company Company(Party p, bool seller)
        {
            string number = string.Concat(p.Id.Where(char.IsAsciiDigit)), town = p.City[(p.City.LastIndexOfAny([.. "0123456789"]) + 2)..];
            string? vat = !seller ? null : country.Code switch { "SE" => $"SE{number}01", "NO" => $"NO{number}MVA", "EE" => "EE123456789", _ => country.Code + number };
            return new(p.Name, p.Street, p.City[..^(town.Length + 1)], town, country.Code, country.Scheme, number, vat, seller ? country.TaxNote : null);
        }
    }

    private static PdfDocument Document(Sheet s)
    {
        PdfDocument doc = Typeset.Document($"{s.Words.Invoice} {s.InvoiceNumber}", s.Seller.Name, s.Language);
        var type = new Typeset(doc);
        Color ink = Color.FromHex("#1C1F24"), muted = Color.FromHex("#666C75"), line = Color.FromHex("#DEE1E5");
        var body = new TextStyle(type.Sans, 9.5, Ink: ink, LineHeight: 1.4);
        var small = new TextStyle(type.Sans, 8, Ink: muted, LineHeight: 1.4);
        var label = small with { Bold = true, Ink = s.Main };
        bool cover = s.Look == Look.Cover, side = s.Look == Look.Side;
        double left = side ? 74 : 48;
        const double Slip = 196;

        Element Facts() => new Column([.. new[] { (s.Words.Number, s.InvoiceNumber), (s.Words.Date, s.Day(Issued)), (s.Words.Due, s.Day(s.Due)), (s.Words.YourRef, s.YourRef) }
            .Select(f => new Row { Spacing = 10 }.Add(Len.Pt(86), new TextBlock(f.Item1, small)).Add(Len.Star(), new TextBlock(f.Item2, body with { Bold = true, Size = 9 })))]) { Spacing = 1.5 };
        Element Buyer() => new Column(new TextBlock(s.Words.Customer, label), new TextBlock(s.Buyer.Name, body with { Bold = true }) { SpaceBefore = 2 }, new TextBlock($"{s.Buyer.Street}\n{s.Buyer.City}\n{s.Buyer.Id}", body));

        var table = new Table([new TableColumn(Len.Star()) { RowHeader = true }, new TableColumn(Len.Auto(46), HAlign.Right), new TableColumn(Len.Auto(34)), new TableColumn(Len.Auto(66), HAlign.Right), new TableColumn(Len.Auto(78), HAlign.Right)])
            { CellPaddingX = 6, CellPaddingY = 6, RowRule = line, HeaderRule = cover ? null : s.Main, HeaderBackground = cover ? s.Main : null };
        TextStyle head = label with { Ink = cover ? Color.White : s.Main };
        table.SetHeader(head, s.Words.Item, s.Words.Quantity, "", s.Words.Price, $"{s.Words.Sum}, {s.Currency}");
        foreach (Line l in s.Lines)
        {
            Element name = l.Note.Length == 0 ? new TextBlock(l.Name, body with { Bold = true }) : new Column(new TextBlock(l.Name, body with { Bold = true }), new TextBlock(l.Note, small));
            table.AddRow(name, new TextBlock(l.Quantity.ToString("0.##", CultureInfo.InvariantCulture), body, HAlign.Right), new TextBlock(l.Unit, body), new TextBlock(s.Amount(l.Price), body, HAlign.Right), new TextBlock(s.Amount(l.Net), body, HAlign.Right));
        }

        var sums = new Table([new TableColumn(Len.Star()) { RowHeader = true }, new TableColumn(Len.Auto(), HAlign.Right)]) { CellPaddingX = 8, CellPaddingY = 4 };
        sums.AddRow(body, s.Words.Net, s.Amount(s.Net)).AddRow(body, $"{s.Words.Vat} {s.VatRate:0} %", s.Amount(s.Vat));
        if (s.WholeCrowns) sums.AddRow(body, "Öresavrundning", s.Amount(s.Rounding));
        sums.AddRow(new RowStyle(Background: s.Main, PaddingTop: 8, PaddingBottom: 8) { VerticalAlign = VAlign.Middle }, new TextBlock(s.Words.Total, body with { Bold = true, Ink = Color.White }), new TextBlock($"{s.Amount(s.Total)} {s.Currency}", new TextStyle(type.Sans, 14, Bold: true, Ink: Color.White), HAlign.Right));

        Element heading = cover
            ? new Column(
                new Row().Add(Len.Star(), new Column(new TextBlock(s.Seller.Name, new TextStyle(type.Display, 23, Ink: Color.White)), new TextBlock(s.Tagline, new TextStyle(type.Serif, 11, Ink: Color.White, Italic: true)))).Add(Len.Auto(), new TextBlock(s.Words.Invoice, new TextStyle(type.Display, 33, Ink: s.Accent), HAlign.Right) { HeadingLevel = 1 }),
                new TextBlock($"{s.Seller.Street}, {s.Seller.City}  \u00B7  {s.Contact}", small with { Ink = Color.White }) { SpaceBefore = 20 }, new Spacer(38))
            : new Column(
                new Row().Add(Len.Star(), new Column(new TextBlock(s.Seller.Name, new TextStyle(side ? type.Sans : type.Display, side ? 17 : 22, Bold: side, Ink: s.Main)), new TextBlock(s.Tagline, small with { Ink = s.Accent, Size = 9.5 })))
                    .Add(Len.Star(), new TextBlock($"{s.Seller.Street}\n{s.Seller.City}\n{s.Seller.Id}\n{s.Contact}", small, HAlign.Right)),
                new TextBlock(s.Words.Invoice, new TextStyle(type.Display, side ? 40 : 52, Ink: side ? s.Main : s.Accent)) { HeadingLevel = 1, SpaceBefore = side ? 20 : 26, SpaceAfter = 14 });

        new FlowDocument
        {
            Margins = new Margins(left, 40, 48, 24), LastPageReserve = Slip, HeaderGap = 0, FooterGap = 12,
            PageBackground = (c, p) =>
            {
                double w = c.Page.Width, h = c.Page.Height;
                if (side)
                {
                    c.SetFillColor(s.Main);
                    c.FillRect(0, 0, 40, h);
                    c.SetFillColor(s.Accent);
                    c.FillRect(0, 0, 40, 86);
                    c.SetFillColor(Color.White);
                    c.TextRotated(type.Sans.Bold, 9, 24, h - 40, 90, $"{s.Seller.Name}  \u00B7  {s.Words.Invoice} {s.InvoiceNumber}");
                }
                else if (cover && p.IsFirst)
                {
                    c.Save();
                    c.ClipRect(0, 0, w, 138);
                    c.SetFillColor(s.Main);
                    c.FillRect(0, 0, w, 138);
                    c.SetOpacity(0.10);
                    for (int i = 0; i < 6; i++) Shapes.Ring(c, w - 70, 150, 190 - i * 30, 177 - i * 30, -0.25, 0.25, Color.White);
                    c.Restore();
                }
                else if (!cover)
                {
                    c.SetFillColor(s.Accent);
                    c.FillRect(left, 0, 54, 9);
                }
            },
            Footer = p => new TextBlock($"{s.Footer}  \u00B7  {s.Words.Page} {p.PageNumber}/{p.PageCount}", small, HAlign.Center),
            LastPageOverlay = (c, _) => s.Pay(s, type).DrawOn(c, left, c.Page.Height - Slip - 6, c.Page.Width - left - 48, Slip - 12),
            Content = new Column(
                heading,
                new Row { Spacing = 24 }.Add(Len.Star(), Buyer()).Add(Len.Pt(214), Facts()),
                new Spacer(20), table, new Spacer(12),
                new Row { Spacing = 26 }.Add(Len.Star(), new TextBlock(s.Words.Terms, small)).Add(Len.Pt(236), sums).KeepTogether()),
        }.RenderTo(doc);
        return doc;
    }

    /// <summary>What the customer needs in order to pay, at the foot of the last page.</summary>
    private static Element Slip(Sheet s, Typeset type, string title, (string Name, string Value)[] facts, string? code, string? under, string? machineLine)
    {
        Color ink = Color.FromHex("#1C1F24"), muted = Color.FromHex("#666C75");
        var small = new TextStyle(type.Sans, 7.5, Ink: muted);
        var grid = new Column { Spacing = 7 };
        for (int i = 0; i < facts.Length; i += 2)
        {
            var row = new Row { Spacing = 14 };
            foreach (var (name, value) in facts[i..Math.Min(i + 2, facts.Length)]) row.Add(Len.Star(), new Column(new TextBlock(name, small), new TextBlock(value, new TextStyle(type.Sans, 10.5, Bold: true, Ink: ink))));
            grid.Add(row);
        }
        Element left = new Column(new TextBlock(title, new TextStyle(type.Sans, 11, Bold: true, Ink: s.Main)) { HeadingLevel = 2 }, grid.Space(8));
        Element all = code is null ? left : new Row { Spacing = 20 }.Add(Len.Star(), left)
            .Add(Len.Pt(88), new Column(new BarcodeBox(new QrCode(QrErrorCorrection.M), code, 88, 88, HAlign.Center) { Alt = under }, new TextBlock(under ?? "", small, HAlign.Center) { SpaceBefore = 3 }));
        var slip = new Column(all.Padding(14, 12, 14, 12).Border(s.Main, 0.9, 7));
        // Banks read this line by machine from OCR-B type, which has to be licensed; here it only shows where the line goes.
        if (machineLine is not null) slip.Add(new TextBlock(machineLine, new TextStyle(type.Mono, 10.5, Ink: ink), HAlign.Right) { KeepSpaces = true, SpaceBefore = 8 });
        return slip;
    }

    private static string Spaced(string digits, int every) => string.Join(' ', digits.Chunk(every).Select(c => new string(c)));

    /// <summary>The check digit of Luhn (modulus 10), which OCR numbers, KID, FIK and Swedish business identities end in.</summary>
    private static int Luhn(string digits)
    {
        int sum = 0;
        for (int i = 0; i < digits.Length; i++)
        {
            int d = (digits[^(i + 1)] - '0') * (i % 2 == 0 ? 2 : 1);
            sum += d > 9 ? d - 9 : d;
        }
        return (10 - sum % 10) % 10;
    }

    private static string WithLuhn(string digits) => digits + Luhn(digits);

    private static string WithMod11(string digits, int[] weights)
    {
        int rest = digits.Select((c, i) => (c - '0') * weights[i]).Sum() % 11;
        return rest == 1 ? throw new ArgumentException($"{digits} has no check digit.", nameof(digits)) : digits + (rest == 0 ? 0 : 11 - rest);
    }

    private static string WithIban(string country, string account)
    {
        string number = string.Concat((account + country + "00").Select(c => char.IsAsciiDigit(c) ? c.ToString() : (c - 'A' + 10).ToString(CultureInfo.InvariantCulture)));
        return $"{country}{98 - (int)(System.Numerics.BigInteger.Parse(number, CultureInfo.InvariantCulture) % 97):00}{account}";
    }
}
