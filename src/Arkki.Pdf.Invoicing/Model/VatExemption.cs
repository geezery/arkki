namespace Arkki.Pdf.Invoicing;

/// <summary>Why no tax is charged in a category. For every category but <see cref="VatCategory.Exempt"/> Arkki knows the code, so only that one has to be given.</summary>
/// <param name="Category">The category it is for.</param>
/// <param name="Reason">The reason in words, such as a section of the law.</param>
/// <param name="Code">The code of the reason in the VATEX list, such as VATEX-EU-132.</param>
public sealed record VatExemption(VatCategory Category, string? Reason, string? Code = null);
