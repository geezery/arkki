using System.Text.RegularExpressions;

namespace Arkki.Pdf.Invoicing;

/// <content>
/// What Peppol BIS Billing asks on top of the standard: its own rules, its narrower code lists, and the check digits of the
/// company numbers it knows. Each is under the name it has in Peppol's published checks.
/// </content>
internal sealed partial class InvoiceRules
{
    [GeneratedRegex(@"^NL[0-9]{9}B[0-9]{2}$")]
    private static partial Regex DutchVat();

    [GeneratedRegex(@"^BE[01][0-9]{9}$")]
    private static partial Regex BelgianVat();

    /// <summary>The reasons of the VATEX list that belong to one kind of tax, by the rule that says so.</summary>
    private static readonly (string Code, VatCategory Category, string Rule)[] ExemptionKinds =
    [
        ("VATEX-EU-D", VatCategory.Exempt, "PEPPOL-EN16931-P0108"), ("VATEX-EU-F", VatCategory.Exempt, "PEPPOL-EN16931-P0109"),
        ("VATEX-EU-I", VatCategory.Exempt, "PEPPOL-EN16931-P0110"), ("VATEX-EU-J", VatCategory.Exempt, "PEPPOL-EN16931-P0111"),
    ];

    /// <summary>The country of a party as Peppol's rules find it: by the VAT number when there is one, and by the address otherwise.</summary>
    private static string CountryOf(InvoiceParty p) =>
        p.VatNumber?.Trim() is { Length: >= 2 } vat ? vat[..2].ToUpperInvariant() : No(p.Address.Country) ? "XX" : p.Address.Country!.Trim().ToUpperInvariant();

    private static bool AllDigits(string text, int length) => text.Length == length && text.All(char.IsAsciiDigit);

    private void Peppol()
    {
        bool german = _v.Seller.Address.Country == "DE" && _v.Buyer.Address.Country == "DE";
        string from = CountryOf(_v.Seller), to = CountryOf(_v.Buyer);
        Addresses();
        Mandate();
        Must(_v.Notes.Count(n => !No(n)) <= 1 || german, "PEPPOL-EN16931-R002", "Peppol takes one note on an invoice. Put them together.");
        Must(!No(_v.BuyerReference) || !No(_v.OrderReference), "PEPPOL-EN16931-R003", "The invoice has neither the buyer's reference nor the number of the order.");
        Must(german || _v.Type is not (InvoiceType.Partial or InvoiceType.Corrected or InvoiceType.SelfBilled) || _v.Type == InvoiceType.Corrected && from == "SK" && to == "SK",
            "PEPPOL-EN16931-P0112", $"Peppol takes an invoice of the type {(int)_v.Type} only within Germany{(_v.Type == InvoiceType.Corrected ? " or Slovakia" : "")}.");
        foreach (InvoiceLine l in _v.Lines)
        {
            Must(l.Period?.Start is not { } start || (_v.Period?.Start is not { } from0 || start >= from0) && (_v.Period?.End is not { } to0 || start <= to0), "PEPPOL-EN16931-R110", $"The period of '{l.Name}' starts outside that of the invoice.");
            Must(l.Period?.End is not { } end || (_v.Period?.End is not { } last || end <= last) && (_v.Period?.Start is not { } first || end >= first), "PEPPOL-EN16931-R111", $"The period of '{l.Name}' ends outside that of the invoice.");
        }
        Lists();
        Numbers(_v.Seller, "seller");
        Numbers(_v.Buyer, "buyer");
        if (german)
        {
            German("DE-R-", "000", (number, part) => FormattableString.Invariant($"DE-R-{number:000}-{part}"));
            Links("DE-R-T02");
        }
        National(from, to);
    }

    /// <summary>The lists Peppol narrows. A code that is in none is told by the rule of the standard, and only one that the standard has and Peppol has not by Peppol's.</summary>
    private void Lists()
    {
        Must(!CodeLists.Currencies.Contains(_v.Currency) || CodeLists.PeppolCurrencies.Contains(_v.Currency), "PEPPOL-EN16931-CL007", $"Peppol does not take the currency {_v.Currency}.");
        foreach ((InvoiceParty p, string who) in new[] { (_v.Seller, "seller"), (_v.Buyer, "buyer") })
            Must(p.ElectronicAddress?.Scheme is not { } scheme || !CodeLists.ElectronicAddresses.Contains(scheme) || CodeLists.PeppolElectronicAddresses.Contains(scheme),
                "PEPPOL-EN16931-CL008", $"Peppol has no electronic addresses of the kind {p.ElectronicAddress?.Scheme}, which the {who} has.");
        foreach (InvoiceAllowance a in _v.Allowances.Concat(_v.Lines.SelectMany(l => l.Allowances)).Where(a => a.IsCharge && !No(a.ReasonCode)))
            Must(!CodeLists.ChargeReasons.Contains(a.ReasonCode!.Trim()) || CodeLists.PeppolChargeReasons.Contains(a.ReasonCode.Trim()), "PEPPOL-EN16931-CL003", $"Peppol does not take {a.ReasonCode} as the reason for a charge.");
        foreach (VatExemption exemption in _v.VatExemptions)
            foreach ((string code, VatCategory category, string rule) in ExemptionKinds)
                Must(!code.Equals(exemption.Code?.Trim(), StringComparison.OrdinalIgnoreCase) || exemption.Category == category, rule, $"The reason {code} is for the VAT category {Codes.Of(category)}, not for {Codes.Of(exemption.Category)}.");
    }

    /// <summary>The numbers of a party that Peppol knows how to check.</summary>
    private void Numbers(InvoiceParty p, string who)
    {
        Number(p.ElectronicAddress, $"electronic address of the {who}", address: true);
        Number(p.CompanyId, $"company number of the {who}", address: false);
        string vat = (p.VatNumber ?? "").Trim(), upper = vat.ToUpperInvariant();
        if (upper.StartsWith("BE", StringComparison.Ordinal))
            Must(BelgianVat().IsMatch(upper) && CheckDigits.Belgian(upper[2..]), "PEPPOL-COMMON-R062", $"The VAT number of the {who}, '{vat}', is not a Belgian one: BE, ten digits and the right check digits.", false);
        if (vat.StartsWith("NL", StringComparison.Ordinal))
            Must(DutchVat().IsMatch(vat), "PEPPOL-COMMON-R056-2", $"The VAT number of the {who}, '{vat}', is not in the Dutch form NL123456789B12.");
        if (upper.StartsWith("LU", StringComparison.Ordinal))
            Must(CheckDigits.LuxembourgVat(upper), "PEPPOL-COMMON-R058", $"The VAT number of the {who}, '{vat}', is not one of Luxembourg: LU, eight digits and the right check digits.", false);
    }

    private void Number(InvoiceIdentifier? id, string what, bool address)
    {
        if (id is null || No(id.Value)) return;
        string v = id.Value.Trim();
        (string Rule, bool Right, bool Error, string Form)? check = id.Scheme switch
        {
            "0088" => ("PEPPOL-COMMON-R040", CheckDigits.Gln(v), true, "a GLN: 13 digits with the right check digit"),
            "0192" => ("PEPPOL-COMMON-R041", CheckDigits.Norwegian(v), true, "a Norwegian organisation number: 9 digits with the right check digit"),
            "0184" => ("PEPPOL-COMMON-R042", AllDigits(v, 8) || v.StartsWith("DK", StringComparison.Ordinal) && AllDigits(v[2..], 8), true, "a Danish CVR number: 8 digits, with or without DK before them"),
            "0096" => ("PEPPOL-COMMON-R052", AllDigits(v, 10), true, "a Danish P number: 10 digits"),
            "0198" => ("PEPPOL-COMMON-R053", v.StartsWith("DK", StringComparison.Ordinal) && AllDigits(v[2..], 8), true, "a Danish SE number: DK and 8 digits"),
            "0208" => ("PEPPOL-COMMON-R043", CheckDigits.Belgian(v), true, "a Belgian enterprise number: 10 digits with the right check digits"),
            "0201" => ("PEPPOL-COMMON-R044", v.Length == 6 && v.All(char.IsAsciiLetterOrDigit), false, "an Italian IPA code: 6 letters or digits"),
            "0210" => ("PEPPOL-COMMON-R045", CheckDigits.ItalianTaxCode(v), false, "an Italian tax code: 11 digits or 16 characters"),
            "9907" when address => ("PEPPOL-COMMON-R046", CheckDigits.ItalianTaxCode(v), false, "an Italian tax code: 11 digits or 16 characters"),
            "0211" => ("PEPPOL-COMMON-R047", CheckDigits.ItalianVat(v), false, "an Italian VAT number: IT and 11 digits with the right check digit"),
            "0007" => ("PEPPOL-COMMON-R049", v.Length == 10 && CheckDigits.Swedish(v), true, "a Swedish organisation number: 10 digits with the right check digit"),
            "0151" => ("PEPPOL-COMMON-R050", CheckDigits.Australian(v), true, "an Australian business number: 11 digits with the right check digits"),
            "0106" => ("PEPPOL-COMMON-R054", AllDigits(v, 8), true, "a Dutch KVK number: 8 digits"),
            "0190" => ("PEPPOL-COMMON-R055", AllDigits(v, 20), true, "a Dutch OIN: 20 digits"),
            "9944" => ("PEPPOL-COMMON-R056-1", DutchVat().IsMatch(v), true, "a Dutch VAT number in the form NL123456789B12"),
            "0217" => ("PEPPOL-COMMON-R057", AllDigits(v, 12), true, "a Dutch establishment number: 12 digits"),
            "0240" => ("PEPPOL-COMMON-R059", CheckDigits.LuxembourgRegister(v), false, "a number of the register of Luxembourg: 11 digits with the right check digit"),
            _ => null,
        };
        if (check is { } c) Must(c.Right, c.Rule, $"The {what}, '{id.Value}', is not {c.Form}.", c.Error);
    }
}
