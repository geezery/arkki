namespace Arkki.Pdf.Invoicing;

/// <summary>The tax of one category and rate.</summary>
/// <param name="Category">The kind of tax.</param>
/// <param name="Rate">The rate as a percentage.</param>
/// <param name="Base">What the tax is counted on.</param>
/// <param name="Tax">The tax.</param>
public sealed record VatSubtotal(VatCategory Category, decimal Rate, decimal Base, decimal Tax);
