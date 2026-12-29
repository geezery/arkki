namespace Arkki.Pdf.Invoicing;

/// <summary>
/// An invoice or a credit note, apart from any message format: what EN 16931, the European standard, says an invoice holds.
/// Fill it in, check it with <see cref="InvoiceXml.Check"/>, and write it with <see cref="InvoiceXml.Write"/> or
/// <see cref="InvoicePdf.Render"/>.
/// </summary>
public sealed class Invoice
{
    /// <summary>What kind of invoice it is.</summary>
    public InvoiceType Type { get; set; } = InvoiceType.Invoice;
    /// <summary>The number of the invoice.</summary>
    public string Number { get; set; } = "";
    /// <summary>The date of the invoice.</summary>
    public DateOnly? IssueDate { get; set; }
    /// <summary>The day it is to be paid by.</summary>
    public DateOnly? DueDate { get; set; }
    /// <summary>The currency, as three letters of ISO 4217.</summary>
    public string Currency { get; set; } = "EUR";
    /// <summary>What the buyer asked to have on the invoice, so that it finds the right desk. For a German public buyer the Leitweg-ID.</summary>
    public string? BuyerReference { get; set; }
    /// <summary>The number of the buyer's order.</summary>
    public string? OrderReference { get; set; }
    /// <summary>The number of the seller's order.</summary>
    public string? SalesOrderReference { get; set; }
    /// <summary>The number of the contract.</summary>
    public string? ContractReference { get; set; }
    /// <summary>The number of the project.</summary>
    public string? ProjectReference { get; set; }
    /// <summary>Where the buyer books it.</summary>
    public string? AccountingReference { get; set; }
    /// <summary>Remarks on the invoice. Peppol takes one.</summary>
    public List<string> Notes { get; } = [];
    /// <summary>The invoices this one credits or corrects.</summary>
    public List<InvoiceReference> PrecedingInvoices { get; } = [];
    /// <summary>The day the tax falls due, when it is not the date of the invoice.</summary>
    public DateOnly? TaxPointDate { get; set; }
    /// <summary>The time the invoice is for.</summary>
    public InvoicePeriod? Period { get; set; }
    /// <summary>The day of delivery.</summary>
    public DateOnly? DeliveryDate { get; set; }
    /// <summary>Who it was delivered to, when not the buyer.</summary>
    public string? DeliveryName { get; set; }
    /// <summary>Where it was delivered to, when not to the buyer's address.</summary>
    public InvoiceAddress? DeliveryAddress { get; set; }
    /// <summary>Who sells. The same object may be on every invoice of a seller.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public InvoiceParty Seller { get => field; set => field = value ?? throw new ArgumentNullException(nameof(value)); } = new();
    /// <summary>Who buys.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public InvoiceParty Buyer { get => field; set => field = value ?? throw new ArgumentNullException(nameof(value)); } = new();
    /// <summary>How it is paid, as a code of UNTDID 4461: 58 SEPA credit transfer, 30 credit transfer. Null (the default) chooses between them by the account and the currency.</summary>
    public string? PaymentMeans { get; set; }
    /// <summary>What the payment is to say: a reference number, or an RF reference.</summary>
    public string? PaymentReference { get; set; }
    /// <summary>The accounts it can be paid to, the first one first.</summary>
    public List<InvoiceAccount> Accounts { get; } = [];
    /// <summary>The terms of payment in words.</summary>
    public string? PaymentTerms { get; set; }
    /// <summary>The interest on late payment, as a percentage. Printed, and sent in Finvoice, in TEAPPSXML and in the profile Extended of Factur-X; the other messages have it only in <see cref="PaymentTerms"/>.</summary>
    public decimal? LateInterestPercent { get; set; }
    /// <summary>The rows.</summary>
    public List<InvoiceLine> Lines { get; } = [];
    /// <summary>Discounts and charges on the whole invoice.</summary>
    public List<InvoiceAllowance> Allowances { get; } = [];
    /// <summary>Why no tax is charged, by category.</summary>
    public List<VatExemption> VatExemptions { get; } = [];
    /// <summary>What has been paid already.</summary>
    public decimal Prepaid { get; set; }
    /// <summary>What rounds the sum to pay, such as -0.35 to whole kronor.</summary>
    public decimal Rounding { get; set; }
    /// <summary>Documents that go with the invoice.</summary>
    public List<InvoiceAttachment> Attachments { get; } = [];
    /// <summary>The sums. Null (the default) calculates them; a message that was read has the ones it said, which <see cref="InvoiceXml.Check"/> compares with the rows.</summary>
    public InvoiceTotals? Totals { get; set; }

    /// <summary>Calculates the sums from the rows, as EN 16931 does: the tax is counted once for each category and rate, and rounded then.</summary>
    /// <exception cref="InvalidOperationException">The numbers are too large, or a price is for no units.</exception>
    public InvoiceTotals CalculateTotals()
    {
        try
        {
            var groups = Lines.Select(l => (l.VatCategory, l.VatRate, Net: l.Net)).Concat(Allowances.Select(a => (a.VatCategory, a.VatRate, Net: a.Signed)))
                .GroupBy(p => (p.VatCategory, p.VatRate)).OrderByDescending(g => g.Key.VatRate).ThenBy(g => g.Key.VatCategory)
                .Select(g => (g.Key, Base: g.Sum(p => p.Net)));
            List<VatSubtotal> vat = [.. groups.Select(g => new VatSubtotal(g.Key.VatCategory, g.Key.VatRate, g.Base, Round(g.Base * g.Key.VatRate / 100)))];
            decimal lines = Lines.Sum(l => l.Net), allowances = Allowances.Where(a => !a.IsCharge).Sum(a => a.Amount), charges = Allowances.Where(a => a.IsCharge).Sum(a => a.Amount);
            decimal net = lines - allowances + charges, tax = vat.Sum(v => v.Tax);
            return new InvoiceTotals { Lines = lines, Allowances = allowances, Charges = charges, Net = net, Vat = tax, Gross = net + tax, Payable = net + tax - Prepaid + Rounding, VatBreakdown = vat };
        }
        catch (OverflowException e) { throw new InvalidOperationException("The numbers of the invoice are too large to calculate with.", e); }
    }

    internal InvoiceTotals Sums => Totals ?? CalculateTotals();

    /// <summary>The code of the way to pay, chosen when it was not given; null without an account.</summary>
    internal string? MeansCode => PaymentMeans ?? (Accounts.Count == 0 ? null : Currency == "EUR" && Iban.IsValid(Accounts[0].Number) ? "58" : "30");

    internal static decimal Round(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);
}
