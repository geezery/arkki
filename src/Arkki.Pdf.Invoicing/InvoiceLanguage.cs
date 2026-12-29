namespace Arkki.Pdf.Invoicing;

/// <summary>The language of the words Arkki prints on an invoice, and with it how dates and amounts are written.</summary>
public enum InvoiceLanguage
{
    /// <summary>Finnish: 27.12.2026, 1 234,50.</summary>
    Finnish,
    /// <summary>Swedish: 2026-12-27, 1 234,50.</summary>
    Swedish,
    /// <summary>English: 27 Dec 2026, 1,234.50.</summary>
    English,
    /// <summary>German: 27.12.2026, 1.234,50.</summary>
    German,
    /// <summary>Estonian: 27.12.2026, 1 234,50.</summary>
    Estonian,
    /// <summary>French: 27/12/2026, 1 234,50.</summary>
    French,
}
