using System.Text;
using Arkki.Pdf.Internal;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf;

/// <summary>
/// The tags of form fields that were flattened: the element that held a field's annotation holds the marked content the
/// field became, and says with an attribute what kind of field it was.
/// </summary>
internal sealed class FlattenedTags : TagPolicy
{
    private readonly Dictionary<(PdfReader, int, int), (int, string)> _marks = [];
    private readonly Dictionary<int, int> _added = [];

    /// <summary>The annotations that are not in the new file.</summary>
    public HashSet<(PdfReader, int)> Dropped { get; set; } = [];

    /// <summary>How many sequences flattening added to a page.</summary>
    public int AddedTo(int page) => _added.GetValueOrDefault(page);

    /// <summary>Gives a flattened field the next number for marked content on its page.</summary>
    public int Add(PdfReader reader, int widget, int pageIndex, PdfPage page, PdfFormField field)
    {
        int mark = page.OwnMarks + page.Canvas.Marks.Count + AddedTo(pageIndex);
        _added[pageIndex] = AddedTo(pageIndex) + 1;
        var b = new ByteBuf(48);
        b.Ascii("<< /O /PrintField /Role /").Ascii(field.Kind switch { PdfFieldKind.CheckBox => "cb", PdfFieldKind.RadioButton => "rb", PdfFieldKind.PushButton => "pb", _ => "tv" });
        if (field.Kind == PdfFieldKind.CheckBox) b.Ascii(field.IsChecked ? " /checked /on" : " /checked /off");
        if (field.Description is { Length: > 0 } description) PdfSerializer.WriteString(b.Ascii(" /Desc "), PdfSerializer.TextBytes(description), hex: true);
        b.Ascii(" >>");
        _marks[(reader, widget, pageIndex)] = (mark, Encoding.Latin1.GetString(b.Span));
        return mark;
    }

    public override bool IsDropped(PdfReader reader, int number) => Dropped.Contains((reader, number));

    public override (int Mark, string Attributes)? Flattened(PdfReader reader, int number, int page) =>
        _marks.TryGetValue((reader, number, page), out var mark) ? mark : null;
}
