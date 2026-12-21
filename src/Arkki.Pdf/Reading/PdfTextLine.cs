namespace Arkki.Pdf.Reading;

/// <summary>
/// A line of text on a page: the runs that stand on one baseline, from left to right as the text reads. Made by
/// <see cref="PdfReader.GetTextLines"/>.
/// </summary>
public sealed class PdfTextLine
{
    internal PdfTextLine(string text, PdfBox box, IReadOnlyList<PdfTextRun> runs) { Text = text; Box = box; Runs = runs; }

    /// <summary>The text, with one space where two runs stand apart, however wide the gap between them is.</summary>
    public string Text { get; }

    /// <summary>The box around the whole line, in the page's canvas coordinates.</summary>
    public PdfBox Box { get; }

    /// <summary>The runs of the line, each with its own box: the cells of a table row, for example.</summary>
    public IReadOnlyList<PdfTextRun> Runs { get; }

    /// <summary>The text, for debugging.</summary>
    public override string ToString() => Text;
}
