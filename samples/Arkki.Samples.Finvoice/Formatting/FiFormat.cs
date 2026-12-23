using Arkki.Pdf;

namespace Arkki.Samples.Finvoice;

/// <summary>Finnish numbers and dates, independent of the machine's culture settings.</summary>
public static class FiFormat
{
    /// <summary>1 234,56 with a non-breaking space as the thousands separator.</summary>
    public static string Money(decimal value) => NumberStyle.Finnish.Number(value);

    public static string Number(decimal value, int minDecimals, int maxDecimals) => NumberStyle.Finnish.Number(value, minDecimals, maxDecimals);

    /// <summary>Day, month and full year without leading zeros: 1.2.2026.</summary>
    public static string Date(DateOnly date) => $"{date.Day}.{date.Month}.{date.Year}";
}
