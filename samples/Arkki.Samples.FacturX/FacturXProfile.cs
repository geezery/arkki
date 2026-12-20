namespace Arkki.Samples.FacturX;

/// <summary>
/// How much of an invoice the embedded XML carries. A Factur-X file names its profile twice: in the XML and in the
/// PDF's metadata.
/// </summary>
public enum FacturXProfile
{
    /// <summary>Totals and parties only: enough to book the invoice, not to check it.</summary>
    Minimum,
    /// <summary>Header data without invoice lines.</summary>
    BasicWl,
    /// <summary>Header data and simple lines.</summary>
    Basic,
    /// <summary>Everything the European standard EN 16931 asks for.</summary>
    En16931,
    /// <summary>EN 16931 and more.</summary>
    Extended,
}
