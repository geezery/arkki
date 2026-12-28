namespace Arkki.Pdf;

/// <summary>What a header cell of a table heads.</summary>
public enum PdfHeaderScope
{
    /// <summary>The cells below it.</summary>
    Column,
    /// <summary>The cells of its row.</summary>
    Row,
    /// <summary>Both: the corner cell of a table with headers along the top and down the side.</summary>
    Both,
}
