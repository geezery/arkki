namespace Arkki.Pdf.Invoicing;

/// <summary>How value added tax applies to a line, by the codes of UNTDID 5305 that EN 16931 uses.</summary>
public enum VatCategory
{
    /// <summary>S: a rate of tax above zero, whichever it is.</summary>
    Standard,
    /// <summary>Z: goods taxed at a rate of zero.</summary>
    ZeroRated,
    /// <summary>E: exempt from tax. The invoice says why, in <see cref="Invoice.VatExemptions"/>.</summary>
    Exempt,
    /// <summary>AE: reverse charge, the buyer pays the tax; for example construction work in Finland.</summary>
    ReverseCharge,
    /// <summary>K: goods or services to a buyer in another country of the EU.</summary>
    IntraCommunity,
    /// <summary>G: export outside the EU.</summary>
    Export,
    /// <summary>O: outside the scope of tax. Every line of the invoice is then outside it, and no VAT number is given.</summary>
    OutsideScope,
    /// <summary>L: the tax of the Canary Islands, IGIC.</summary>
    CanaryIslands,
    /// <summary>M: the tax of Ceuta and Melilla, IPSI.</summary>
    CeutaMelilla,
}
