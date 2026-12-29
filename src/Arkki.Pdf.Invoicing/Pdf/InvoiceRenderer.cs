using Arkki.Pdf.Barcodes;
using Arkki.Pdf.Layout;

namespace Arkki.Pdf.Invoicing;

/// <summary>
/// Lays an invoice out. Everything it says is in the text of the pages and not in their headers, for a screen reader passes over
/// those; the header of the later pages only repeats which invoice it is.
/// </summary>
internal sealed class InvoiceRenderer
{
    private static readonly Color Muted = Color.Gray(0.36), Line = Color.Gray(0.80);
    private readonly Invoice _v;
    private readonly InvoicePdfOptions _options;
    private readonly InvoiceWords _w;
    private readonly InvoiceTotals _sums;
    private readonly PdfDocument _document;
    private readonly TextStyle _body, _bold, _small, _head, _title, _heading, _total;

    public InvoiceRenderer(Invoice invoice, InvoicePdfOptions options)
    {
        (_v, _options, _w, _sums) = (invoice, options, InvoiceWords.Of(options.Language), invoice.Sums);
        // The objects are packed: an invoice with tags is a third smaller for it, and it is sent and kept in thousands.
        _document = new PdfDocument { Language = _w.Tag, PdfUA1 = options.Accessible, PdfA = options.PdfA, CompressObjects = true };
        _document.Info.Title = $"{Title} {invoice.Number}".Trim();
        _document.Info.Author = invoice.Seller.Name;
        _document.Info.CreationDate = invoice.IssueDate is { Year: > 1 } day ? new DateTimeOffset(day.ToDateTime(default), TimeSpan.Zero) : new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var fonts = new FontFamily(_document.AddFont(options.Font), _document.AddFont(options.BoldFont));
        _body = new TextStyle(fonts, 9);
        _bold = _body with { Bold = true };
        _small = new TextStyle(fonts, 7.5, Ink: Muted);
        _head = new TextStyle(fonts, 7.5, Bold: true, Ink: options.Accent);
        _title = new TextStyle(fonts, 18, Bold: true, Ink: options.Accent, LineHeight: 1.1);
        _heading = new TextStyle(fonts, 10.5, Bold: true, Ink: options.Accent);
        _total = new TextStyle(fonts, 11, Bold: true, Ink: options.Accent);
    }

    private string Title => _v.Type == InvoiceType.CreditNote ? _w.CreditNote : _w.Invoice;

    public PdfDocument Render()
    {
        var content = new Column(Top(), Lines(), Sums());
        foreach (string note in _v.Notes.Where(n => !string.IsNullOrWhiteSpace(n))) content.Add(new TextBlock(note, _body) { SpaceBefore = Unit.Mm(4) });
        if (Payment() is { } payment) content.Add(payment);
        content.Add(Seller());
        new FlowDocument
        {
            Margins = Margins.Mm(20, 12, 15, 10),
            Header = page => page.IsFirst ? null : new Column(
                new Row().Add(Len.Star(), new TextBlock(_v.Seller.Name, _small)).Add(Len.Auto(), new TextBlock($"{Title} {_v.Number}", _small, HAlign.Right)), new Spacer(Unit.Mm(1)), new Rule(Line)),
            Footer = page => new TextBlock($"{_w.Page} {page.PageNumber}{(page.PageCount > 0 ? "/" + page.PageCount : "")}", _small, HAlign.Right),
            Content = content,
        }.RenderTo(_document);
        return _document;
    }

    /// <summary>The lines of an address. The country is there only when the invoice goes over a border.</summary>
    private IEnumerable<string> Address(InvoiceAddress a) =>
        new[] { a.Street, a.Street2, a.Street3, $"{a.PostCode} {a.Town}".Trim(), a.Region, _v.Seller.Address.Country == _v.Buyer.Address.Country && a.Country == _v.Seller.Address.Country ? null : a.Country }.OfType<string>().Where(l => !string.IsNullOrWhiteSpace(l));

    /// <summary>Two columns, a name and its value; the rows without a value are left out.</summary>
    private Table Facts(double names, params ReadOnlySpan<(string Name, string? Value, bool Strong)> facts)
    {
        var table = new Table([new TableColumn(Len.Mm(names)) { RowHeader = true }, new TableColumn(Len.Star())]) { CellPaddingX = 0, CellPaddingY = 1.1 };
        foreach ((string name, string? value, bool strong) in facts)
            if (!string.IsNullOrWhiteSpace(value))
                table.AddRow(new TextBlock(name, _small), new TextBlock(value.Trim(), strong ? _bold : _body));
        return table;
    }

    private Column Top()
    {
        Element seller = _options.LogoGraphic is { } graphic ? new ImageBox(graphic, Unit.Mm(62), Unit.Mm(18)) { Alt = _v.Seller.Name }
            : _options.Logo is { } logo ? new ImageBox(logo, Unit.Mm(62), Unit.Mm(18)) { Alt = _v.Seller.Name }
            : new TextBlock(_v.Seller.Name, new TextStyle(_body.Family, 13, Bold: true, Ink: _options.Accent));
        // One paragraph, as the name and the address are one thing: read line by line it would stop after each.
        var lines = new List<string>(Address(_v.Buyer.Address));
        if (!string.IsNullOrWhiteSpace(_v.Buyer.Contact.Name)) lines.Add(_v.Buyer.Contact.Name);
        var buyer = new TextBlock([new TextSpan(_v.Buyer.Name, _bold with { Size = 10 }), .. lines.Select(line => new TextSpan("\n" + line, _body with { Size = 10 }))]);
        string delivered = string.Join(", ", new[] { _v.DeliveryName }.Concat(_v.DeliveryAddress is { } to ? Address(to) : []).Where(t => !string.IsNullOrWhiteSpace(t)));
        Table facts = Facts(34,
            (_w.Number, _v.Number, true), (_w.Date, _v.IssueDate is { } day ? _w.Day(day) : null, false), (_w.DueDate, _v.DueDate is { } due ? _w.Day(due) : null, true),
            (_w.Credits, string.Join(", ", _v.PrecedingInvoices.Select(p => p.Number)), false), (_w.BuyerReference, _v.BuyerReference, false), (_w.OrderNumber, _v.OrderReference, false), (_w.Contract, _v.ContractReference, false),
            (_w.Project, _v.ProjectReference, false), (_w.Period, _v.Period is { } period ? _w.Dates(period) : null, false), (_w.DeliveryDate, _v.DeliveryDate is { } sent ? _w.Day(sent) : null, false), (_w.DeliveredTo, delivered, false),
            (_w.CompanyId, _v.Buyer.CompanyId?.Value, false), (_w.VatNumber, _v.Buyer.VatNumber, false));
        Row below = new Row { Spacing = Unit.Mm(6) }.Add(Len.Star(), buyer);
        if (facts.RowCount > 0) below.Add(Len.Mm(88), facts);
        return new Column(new Row().Add(Len.Mm(95), seller).Add(Len.Star(), new TextBlock(Title, _title, HAlign.Right) { HeadingLevel = 1 }), new Spacer(Unit.Mm(8)), below, new Spacer(Unit.Mm(5)));
    }

    private Table Lines()
    {
        // What was sold heads its row: an amount is then read with its product, and not by itself.
        var table = new Table([new TableColumn(Len.Star()) { RowHeader = true }, new TableColumn(Len.Mm(18), HAlign.Right), new TableColumn(Len.Mm(13)), new TableColumn(Len.Mm(24), HAlign.Right), new TableColumn(Len.Mm(14), HAlign.Right), new TableColumn(Len.Mm(27), HAlign.Right)])
        { HeaderRule = _options.Accent, RowRule = Line, CellPaddingY = 2.6 };
        table.SetHeader(_head, _w.Description, _w.Quantity, _w.Unit, _w.Price, _w.VatRate, $"{_w.Amount} {_v.Currency}");
        foreach (InvoiceLine l in _v.Lines)
        {
            var details = new List<string?> { l.SellerItemId, l.Description, l.Note, l.Period is { } period ? _w.Dates(period) : null };
            details.AddRange(l.Allowances.Select(a => $"{Name(a)}: {_w.Money(a.Signed)}"));
            string more = string.Join('\n', details.Where(d => !string.IsNullOrWhiteSpace(d)));
            Element name = new TextBlock(l.Name, _body);
            string per = l.PriceQuantity == 1 ? "" : $" / {_w.Figure(l.PriceQuantity, 0)}";
            table.AddRow(more.Length == 0 ? name : new Column(name, new TextBlock(more, _small)), new TextBlock(_w.Figure(l.Quantity, 0), _body, HAlign.Right), new TextBlock(Codes.UnitText(l, _options.Language == InvoiceLanguage.Finnish), _body),
                new TextBlock(_w.Figure(l.UnitPrice, 2) + per, _body, HAlign.Right), new TextBlock(Rate(l.VatCategory, l.VatRate), _body, HAlign.Right), new TextBlock(_w.Money(l.Net), _body, HAlign.Right));
        }
        return table;
    }

    /// <summary>The rate; where there is none, the code of the reason, which the breakdown explains.</summary>
    private string Rate(VatCategory category, decimal rate) => category is VatCategory.Standard or VatCategory.ZeroRated or VatCategory.CanaryIslands or VatCategory.CeutaMelilla ? _w.Figure(rate, 0) : Codes.Of(category);

    private string Name(InvoiceAllowance a) =>
        (string.IsNullOrWhiteSpace(a.Reason) ? a.IsCharge ? _w.Charge : _w.Discount : a.Reason) + (a.Percent is { } percent ? $" {_w.Figure(percent, 0)} %" : "");

    private Element Sums()
    {
        var vat = new Table([new TableColumn(Len.Star()), new TableColumn(Len.Mm(36), HAlign.Right), new TableColumn(Len.Mm(22), HAlign.Right)]) { HeaderRule = Line, CellPaddingY = 1.6 };
        vat.SetHeader(_head, _w.VatCategory, _w.VatBase, _w.Vat);
        foreach (VatSubtotal t in _sums.VatBreakdown)
        {
            string rate = Rate(t.Category, t.Rate);
            string name = Codes.Exemption(_v, t.Category) is { } why ? $"{rate}: {why.Reason ?? why.Code}" : rate + " %";
            vat.AddRow(_body, name, _w.Money(t.Base), _w.Money(t.Tax));
        }
        var totals = new Table([new TableColumn(Len.Star()) { RowHeader = true }, new TableColumn(Len.Mm(30), HAlign.Right)]) { CellPaddingY = 1.6 };
        void Sum(string name, decimal amount) => totals.AddRow(_body, name, _w.Money(amount));
        if (_v.Allowances.Count > 0) Sum(_w.Lines, _sums.Lines);
        foreach (InvoiceAllowance a in _v.Allowances) Sum(Name(a), a.Signed);
        Sum(_w.Net, _sums.Net);
        Sum(_w.Vat, _sums.Vat);
        if (_v.Prepaid != 0 || _v.Rounding != 0) Sum(_w.Gross, _sums.Gross);
        if (_v.Prepaid != 0) Sum(_w.Prepaid, -_v.Prepaid);
        if (_v.Rounding != 0) Sum(_w.Rounding, _v.Rounding);
        totals.AddRow(new TextBlock($"{(_v.Type == InvoiceType.CreditNote ? _w.CreditNote : _w.Payable)} {_v.Currency}", _total), new TextBlock(_w.Money(_sums.Payable), _total, HAlign.Right));
        return new Row { Spacing = Unit.Mm(8) }.Add(Len.Star(), vat).Add(Len.Mm(78), totals).Space(before: Unit.Mm(5)).KeepTogether();
    }

    /// <summary>How to pay, with the codes that do the typing. A credit note is not paid by the one who gets it.</summary>
    private Element? Payment()
    {
        string? interest = _v.LateInterestPercent is { } percent ? _w.Figure(percent, 0) + " %" : null;
        bool pays = _v.Type != InvoiceType.CreditNote && _sums.Payable > 0;
        if (!pays && string.IsNullOrWhiteSpace(_v.PaymentTerms)) return null;
        string accounts = string.Join('\n', _v.Accounts.Select(a => Iban.Grouped(a.Number) + (string.IsNullOrWhiteSpace(a.Bic) ? "" : $" ({a.Bic})")));
        Table facts = Facts(34, (_w.Recipient, pays && _v.Accounts.Count > 0 ? _v.Accounts[0].Name ?? _v.Seller.Name : null, false), (_w.Account, pays ? accounts : null, true),
            (_w.Reference, pays && _v.PaymentReference is { } reference ? Iban.Grouped(reference, _v.Seller.Address.Country is null or "FI") : null, true), (_w.DueDate, pays && _v.DueDate is { } due ? _w.Day(due) : null, true),
            (_w.Payable, pays ? $"{_w.Money(_sums.Payable)} {_v.Currency}" : null, true), (_w.Terms, _v.PaymentTerms, false), (_w.LateInterest, interest, false));
        if (facts.RowCount == 0) return null;
        var row = new Row { Spacing = Unit.Mm(6) }.Add(Len.Star(), new Column(new TextBlock(_w.Payment, _heading) { HeadingLevel = 2, SpaceAfter = 3 }, facts));
        if (pays && _options.PaymentCodes && PaymentCodes.Qr(_v) is { } qr) row.Add(Len.Mm(30), new BarcodeBox(new QrCode(), qr, Unit.Mm(30), Unit.Mm(30), HAlign.Right) { Alt = _w.QrCode });
        var all = new Column(row);
        if (pays && _options.PaymentCodes && PaymentCodes.BankBarcode(_v) is { } digits)
            all.Add(new Spacer(Unit.Mm(3))).Add(new BarcodeBox(new Code128(), digits, Unit.Mm(105), Unit.Mm(11)) { Alt = _w.BankBarcode }).Add(new TextBlock($"{_w.BankBarcode}: {digits}", _small));
        return all.Padding(Unit.Mm(3.5)).Border(Line).Space(before: Unit.Mm(5)).KeepTogether();
    }

    private Element Seller()
    {
        InvoiceParty s = _v.Seller;
        static string Join(params ReadOnlySpan<string?> parts) => string.Join('\n', parts.ToArray().Where(p => !string.IsNullOrWhiteSpace(p)));
        string? With(string name, string? value) => string.IsNullOrWhiteSpace(value) ? null : $"{name}: {value}";
        string numbers = Join(With(_w.CompanyId, s.CompanyId?.Value), With(_w.VatNumber, s.VatNumber), s.TaxRegistration, s.LegalInformation), contact = Join(s.Contact.Name, s.Contact.Phone, s.Contact.Email);
        var row = new Row { Spacing = Unit.Mm(4) }.Add(Len.Star(), new TextBlock(Join([s.Name, .. Address(s.Address)]), _small));
        if (numbers.Length > 0) row.Add(Len.Star(1.2), new TextBlock(numbers, _small));
        if (contact.Length > 0) row.Add(Len.Star(1.1), new TextBlock(contact, _small));
        return new Column(new Rule(Line), new Spacer(Unit.Mm(2)), row).Space(before: Unit.Mm(5)).KeepTogether();
    }
}
