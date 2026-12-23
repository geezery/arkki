using Arkki.Pdf;
using Arkki.Pdf.Fonts;
using Arkki.Pdf.Layout;

namespace Arkki.Samples.Report;

/// <summary>
/// A company that sends statements: its name and address for the letterhead, its logo, its theme and its number format.
/// Each company is one brand; the template is the same for all of them.
/// </summary>
public sealed class StatementBrand
{
    /// <summary>The company's name.</summary>
    public required string Company { get; init; }

    /// <summary>The company's address, on one line.</summary>
    public required string Address { get; init; }

    /// <summary>The logo for the letterhead.</summary>
    public required PdfImage Logo { get; init; }

    /// <summary>The regular face of the text font.</summary>
    public required TrueTypeFont Regular { get; init; }

    /// <summary>The bold face of the text font.</summary>
    public required TrueTypeFont Bold { get; init; }

    /// <summary>
    /// The company's look: colours, sizes and font roles that take the place of the template's own theme, or null for the
    /// template's. Kept as JSON beside the company's other settings, the way a system stores a tenant's theme.
    /// </summary>
    public TemplateTheme? Theme { get; init; }

    /// <summary>How amounts are written: its decimal separator is also the one the amount column lines up on.</summary>
    public NumberStyle Numbers { get; init; } = NumberStyle.English;

    /// <summary>How dates are written, as a .NET format.</summary>
    public string DateFormat { get; init; } = "MM/dd/yyyy";
}
