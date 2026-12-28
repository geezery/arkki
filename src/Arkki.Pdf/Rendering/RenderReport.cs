using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Rendering;

/// <summary>Gathers what was not drawn as the file has it: the same finding once, with how many times it was met.</summary>
internal sealed class RenderReport
{
    private readonly SortedDictionary<(PdfRenderIssueKind Kind, string Text), int> _found = new(Comparer<(PdfRenderIssueKind Kind, string Text)>.Create(
        (a, b) => a.Kind != b.Kind ? a.Kind.CompareTo(b.Kind) : string.CompareOrdinal(a.Text, b.Text)));

    /// <param name="kind">What happened.</param>
    /// <param name="text">The font's name, or the reason.</param>
    public void Add(PdfRenderIssueKind kind, string text) => _found[(kind, text)] = _found.GetValueOrDefault((kind, text)) + 1;

    public List<PdfRenderIssue> Finish() =>
    [
        .. _found.Select(f => f.Key.Kind is PdfRenderIssueKind.FontReplaced or PdfRenderIssueKind.CharacterNotDrawn
            ? new PdfRenderIssue { Kind = f.Key.Kind, Count = f.Value, FontName = f.Key.Text.Length == 0 ? null : f.Key.Text }
            : new PdfRenderIssue { Kind = f.Key.Kind, Count = f.Value, Detail = f.Key.Text }),
    ];
}
