namespace Arkki.Pdf.Invoicing;

/// <summary>The codes the messages use, with what they stand for.</summary>
internal static class Codes
{
    private static readonly (string Code, string Finnish, string[] Names)[] Units =
    [
        ("C62", "kpl", ["kpl", "st", "stk", "pcs", "pc", "ea", "stück", "stuck", "tk"]), ("H87", "kpl", []), ("HUR", "h", ["h", "tunti", "tuntia", "hour", "tim", "std"]), ("DAY", "pv", ["pv", "pvä", "d", "day", "dag", "tag"]),
        ("MON", "kk", ["kk", "mon", "month", "mån", "monat"]), ("ANN", "v", ["v", "vuosi", "a", "year", "år", "jahr"]), ("WEE", "vko", ["vko", "vk", "week"]), ("MIN", "min", ["min"]), ("KGM", "kg", ["kg"]), ("GRM", "g", ["g"]), ("TNE", "t", ["tn", "tonni"]),
        ("MTR", "m", ["m", "jm"]), ("KMT", "km", ["km"]), ("CMT", "cm", ["cm"]), ("MMT", "mm", ["mm"]), ("MTK", "m²", ["m2", "m²", "neliö"]), ("MTQ", "m³", ["m3", "m³"]), ("LTR", "l", ["l", "ltr"]), ("KWH", "kWh", ["kwh"]), ("MWH", "MWh", ["mwh"]),
        ("SET", "sarja", ["sarja", "set", "srj"]), ("PR", "pari", ["pari", "pr", "par"]), ("XPK", "pkt", ["pkt", "pkg"]), ("XBX", "ltk", ["ltk", "box"]), ("LS", "erä", ["erä", "era"]), ("P1", "%", ["%"]),
    ];

    public static bool IsCountry(string code) => CodeLists.Countries.Contains(code);

    /// <summary>The unit code of a unit in words; null when it is not a common one.</summary>
    public static string? Unit(string text) => Units.FirstOrDefault(u => u.Names.Contains(text.Trim().TrimEnd('.').ToLowerInvariant())).Code;

    /// <summary>The unit as people write it.</summary>
    public static string UnitText(InvoiceLine line, bool finnish = true)
    {
        if (!string.IsNullOrWhiteSpace(line.UnitText)) return line.UnitText;
        if (line.Unit is not { } code) return "";
        if (Units.FirstOrDefault(u => u.Code == code) is not { Code: not null } unit) return code;
        // Symbols are the same everywhere; words are not, and outside Finnish the plainest is none.
        return finnish || unit.Code is not ("C62" or "H87" or "DAY" or "MON" or "ANN" or "WEE" or "SET" or "PR" or "XPK" or "XBX" or "LS") ? unit.Finnish
            : unit.Code switch { "DAY" => "d", "MON" => "mon", "ANN" => "a", "WEE" => "wk", _ => "" };
    }

    public static string Of(VatCategory category) => category switch
    {
        VatCategory.Standard => "S", VatCategory.ZeroRated => "Z", VatCategory.Exempt => "E", VatCategory.ReverseCharge => "AE", VatCategory.IntraCommunity => "K",
        VatCategory.Export => "G", VatCategory.OutsideScope => "O", VatCategory.CanaryIslands => "L", VatCategory.CeutaMelilla => "M",
        _ => throw new ArgumentOutOfRangeException(nameof(category), category, "Not a VAT category."),
    };

    public static VatCategory Category(string? code) => code switch
    {
        "S" => VatCategory.Standard, "Z" => VatCategory.ZeroRated, "E" => VatCategory.Exempt, "AE" => VatCategory.ReverseCharge, "K" => VatCategory.IntraCommunity,
        "G" => VatCategory.Export, "O" => VatCategory.OutsideScope, "L" => VatCategory.CanaryIslands, "M" => VatCategory.CeutaMelilla,
        _ => throw new NotSupportedException($"The invoice has the VAT category '{code}', which EN 16931 does not have."),
    };

    /// <summary>Why no tax is charged in a category, or null where tax is charged or no reason is known.</summary>
    public static VatExemption? Exemption(Invoice invoice, VatCategory category)
    {
        if (category is VatCategory.Standard or VatCategory.ZeroRated or VatCategory.CanaryIslands or VatCategory.CeutaMelilla) return null;
        // The code is written in capitals: the list has it so, and some checks do not take it otherwise.
        if (invoice.VatExemptions.FirstOrDefault(e => e.Category == category && (!string.IsNullOrWhiteSpace(e.Reason) || !string.IsNullOrWhiteSpace(e.Code))) is { } given) return given with { Code = given.Code?.Trim().ToUpperInvariant() };
        return category switch
        {
            VatCategory.ReverseCharge => new(category, "Reverse charge", "VATEX-EU-AE"),
            VatCategory.IntraCommunity => new(category, "Intra-community supply", "VATEX-EU-IC"),
            VatCategory.Export => new(category, "Export outside the EU", "VATEX-EU-G"),
            VatCategory.OutsideScope => new(category, "Not subject to VAT", "VATEX-EU-O"),
            _ => null,
        };
    }
}
