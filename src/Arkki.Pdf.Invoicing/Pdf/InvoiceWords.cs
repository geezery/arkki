using System.Globalization;

namespace Arkki.Pdf.Invoicing;

/// <summary>The words and the ways of writing numbers of each language. The cultures of the machine are not asked, for they differ between machines.</summary>
internal sealed class InvoiceWords
{
    public required string Tag, Invoice, CreditNote, Page, Number, Date, DueDate, Reference, OrderNumber, Contract, Project, BuyerReference, Credits, Period, DeliveryDate, DeliveredTo, Contact, CompanyId, VatNumber;
    public required string Description, Quantity, Unit, Price, VatRate, Amount, Discount, Charge, Lines, Net, Vat, Gross, Prepaid, Rounding, Payable, VatBase, VatCategory;
    public required string Payment, Recipient, Account, Terms, LateInterest, QrCode, BankBarcode;
    public required string Group, Decimal, DateFormat;

    public static InvoiceWords Of(InvoiceLanguage language) => language switch
    {
        InvoiceLanguage.Finnish => Finnish, InvoiceLanguage.Swedish => Swedish, InvoiceLanguage.German => German, InvoiceLanguage.Estonian => Estonian, InvoiceLanguage.French => French, _ => English,
    };

    private static readonly InvoiceWords Finnish = new()
    {
        Tag = "fi", Invoice = "Lasku", CreditNote = "Hyvityslasku", Page = "Sivu", Number = "Laskun numero", Date = "Laskun päivä", DueDate = "Eräpäivä", Reference = "Viitenumero", OrderNumber = "Tilausnumero", Contract = "Sopimus",
        Project = "Projekti", BuyerReference = "Viitteenne", Credits = "Koskee laskua", Period = "Laskutuskausi", DeliveryDate = "Toimituspäivä", DeliveredTo = "Toimitettu", Contact = "Yhteyshenkilö", CompanyId = "Y-tunnus", VatNumber = "ALV-numero",
        Description = "Kuvaus", Quantity = "Määrä", Unit = "Yks.", Price = "À-hinta", VatRate = "ALV %", Amount = "Veroton", Discount = "Alennus", Charge = "Lisä", Lines = "Rivit yhteensä", Net = "Veroton yhteensä", Vat = "Arvonlisävero",
        Gross = "Verollinen yhteensä", Prepaid = "Maksettu ennakkoon", Rounding = "Pyöristys", Payable = "Maksettavaa", VatBase = "Veron peruste", VatCategory = "Vero", Payment = "Maksutiedot", Recipient = "Saaja", Account = "Tilinumero",
        Terms = "Maksuehto", LateInterest = "Viivästyskorko", QrCode = "QR-koodi, jolla laskun voi maksaa pankin sovelluksessa", BankBarcode = "Pankkiviivakoodi", Group = "\u00A0", Decimal = ",", DateFormat = "d.M.yyyy",
    };

    private static readonly InvoiceWords Swedish = new()
    {
        Tag = "sv", Invoice = "Faktura", CreditNote = "Kreditfaktura", Page = "Sida", Number = "Fakturanummer", Date = "Fakturadatum", DueDate = "Förfallodag", Reference = "Referensnummer", OrderNumber = "Ordernummer", Contract = "Avtal",
        Project = "Projekt", BuyerReference = "Er referens", Credits = "Avser faktura", Period = "Faktureringsperiod", DeliveryDate = "Leveransdatum", DeliveredTo = "Levererat till", Contact = "Kontaktperson", CompanyId = "Organisationsnummer", VatNumber = "Momsnummer",
        Description = "Beskrivning", Quantity = "Antal", Unit = "Enhet", Price = "À-pris", VatRate = "Moms %", Amount = "Exkl. moms", Discount = "Rabatt", Charge = "Tillägg", Lines = "Summa rader", Net = "Summa exkl. moms", Vat = "Moms",
        Gross = "Summa inkl. moms", Prepaid = "Redan betalt", Rounding = "Öresavrundning", Payable = "Att betala", VatBase = "Underlag", VatCategory = "Moms", Payment = "Betalning", Recipient = "Mottagare", Account = "Konto",
        Terms = "Betalningsvillkor", LateInterest = "Dröjsmålsränta", QrCode = "QR-kod för att betala fakturan i bankens app", BankBarcode = "Bankstreckkod", Group = "\u00A0", Decimal = ",", DateFormat = "yyyy-MM-dd",
    };

    private static readonly InvoiceWords English = new()
    {
        Tag = "en", Invoice = "Invoice", CreditNote = "Credit note", Page = "Page", Number = "Invoice number", Date = "Invoice date", DueDate = "Due date", Reference = "Payment reference", OrderNumber = "Order", Contract = "Contract",
        Project = "Project", BuyerReference = "Your reference", Credits = "For invoice", Period = "Invoicing period", DeliveryDate = "Delivery date", DeliveredTo = "Delivered to", Contact = "Contact", CompanyId = "Company number", VatNumber = "VAT number",
        Description = "Description", Quantity = "Quantity", Unit = "Unit", Price = "Price", VatRate = "VAT %", Amount = "Net amount", Discount = "Discount", Charge = "Charge", Lines = "Lines in total", Net = "Total without VAT", Vat = "VAT",
        Gross = "Total with VAT", Prepaid = "Paid already", Rounding = "Rounding", Payable = "To pay", VatBase = "Taxable amount", VatCategory = "VAT", Payment = "Payment", Recipient = "Pay to", Account = "Account",
        Terms = "Terms of payment", LateInterest = "Interest on late payment", QrCode = "QR code to pay the invoice in a bank's app", BankBarcode = "Bank barcode", Group = ",", Decimal = ".", DateFormat = "d MMM yyyy",
    };

    private static readonly InvoiceWords German = new()
    {
        Tag = "de", Invoice = "Rechnung", CreditNote = "Rechnungskorrektur", Page = "Seite", Number = "Rechnungsnummer", Date = "Rechnungsdatum", DueDate = "Fällig am", Reference = "Verwendungszweck", OrderNumber = "Bestellnummer", Contract = "Vertrag",
        Project = "Projekt", BuyerReference = "Ihre Referenz", Credits = "Zu Rechnung", Period = "Leistungszeitraum", DeliveryDate = "Lieferdatum", DeliveredTo = "Geliefert an", Contact = "Ansprechpartner", CompanyId = "Registernummer", VatNumber = "USt-IdNr.",
        Description = "Beschreibung", Quantity = "Menge", Unit = "Einheit", Price = "Einzelpreis", VatRate = "USt. %", Amount = "Netto", Discount = "Rabatt", Charge = "Zuschlag", Lines = "Summe der Positionen", Net = "Summe netto", Vat = "Umsatzsteuer",
        Gross = "Summe brutto", Prepaid = "Bereits gezahlt", Rounding = "Rundung", Payable = "Zahlbetrag", VatBase = "Bemessungsgrundlage", VatCategory = "USt.", Payment = "Zahlung", Recipient = "Empfänger", Account = "Konto",
        Terms = "Zahlungsbedingungen", LateInterest = "Verzugszinsen", QrCode = "QR-Code zum Bezahlen in der Banking-App", BankBarcode = "Finnischer Bankstrichcode", Group = ".", Decimal = ",", DateFormat = "dd.MM.yyyy",
    };

    private static readonly InvoiceWords Estonian = new()
    {
        Tag = "et", Invoice = "Arve", CreditNote = "Kreeditarve", Page = "Lk", Number = "Arve number", Date = "Arve kuupäev", DueDate = "Maksetähtaeg", Reference = "Viitenumber", OrderNumber = "Tellimuse number", Contract = "Leping",
        Project = "Projekt", BuyerReference = "Teie viide", Credits = "Krediteeritav arve", Period = "Arveldusperiood", DeliveryDate = "Tarnekuupäev", DeliveredTo = "Tarnekoht", Contact = "Kontaktisik", CompanyId = "Registrikood", VatNumber = "KMKR nr",
        Description = "Kirjeldus", Quantity = "Kogus", Unit = "Ühik", Price = "Ühiku hind", VatRate = "KM %", Amount = "Summa km-ta", Discount = "Allahindlus", Charge = "Lisatasu", Lines = "Read kokku", Net = "Summa käibemaksuta", Vat = "Käibemaks",
        Gross = "Summa käibemaksuga", Prepaid = "Ettemaks", Rounding = "Ümardamine", Payable = "Tasuda", VatBase = "Maksustatav summa", VatCategory = "Käibemaks", Payment = "Makseandmed", Recipient = "Saaja", Account = "Arvelduskonto",
        Terms = "Maksetingimus", LateInterest = "Viivis", QrCode = "QR-kood arve maksmiseks panga rakenduses", BankBarcode = "Soome pangavöötkood", Group = "\u00A0", Decimal = ",", DateFormat = "dd.MM.yyyy",
    };

    private static readonly InvoiceWords French = new()
    {
        Tag = "fr", Invoice = "Facture", CreditNote = "Avoir", Page = "Page", Number = "Numéro de facture", Date = "Date de facture", DueDate = "Date d'échéance", Reference = "Référence de paiement", OrderNumber = "Numéro de commande", Contract = "Contrat",
        Project = "Projet", BuyerReference = "Votre référence", Credits = "Facture d'origine", Period = "Période de facturation", DeliveryDate = "Date de livraison", DeliveredTo = "Livré à", Contact = "Contact", CompanyId = "N° d'immatriculation", VatNumber = "N° de TVA",
        Description = "Désignation", Quantity = "Quantité", Unit = "Unité", Price = "Prix unitaire HT", VatRate = "TVA %", Amount = "Montant HT", Discount = "Remise", Charge = "Frais", Lines = "Total des lignes", Net = "Total HT", Vat = "TVA",
        Gross = "Total TTC", Prepaid = "Déjà payé", Rounding = "Arrondi", Payable = "Net à payer", VatBase = "Base HT", VatCategory = "TVA", Payment = "Paiement", Recipient = "Bénéficiaire", Account = "Compte",
        Terms = "Conditions de paiement", LateInterest = "Pénalités de retard", QrCode = "Code QR pour payer la facture dans l'application de la banque", BankBarcode = "Code-barres bancaire finlandais", Group = "\u00A0", Decimal = ",", DateFormat = "dd/MM/yyyy",
    };

    public string Day(DateOnly date) => date.ToString(DateFormat, CultureInfo.InvariantCulture);

    public string Money(decimal amount) => Localized(amount.ToString("#,##0.00", CultureInfo.InvariantCulture));

    /// <summary>A quantity or a price: at least the decimals asked for, and all it has.</summary>
    public string Figure(decimal value, int least) => Localized(value.ToString("#,##0." + new string('0', least) + new string('#', 28 - least), CultureInfo.InvariantCulture));

    public string Dates(InvoicePeriod period) => $"{(period.Start is { } start ? Day(start) : "")} – {(period.End is { } end ? Day(end) : "")}".Trim();

    private string Localized(string number) => string.Concat(number.Select(c => c switch { ',' => Group, '.' => Decimal, _ => c.ToString() }));
}
