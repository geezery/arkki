using Arkki.Pdf.Internal;

namespace Arkki.Pdf;

/// <summary>The box of a form field created in this document.</summary>
internal abstract class FieldAnnotation(PdfPage page, string name, double x, double y, double width, double height)
    : PageAnnotation(page, x, y, width, height)
{
    /// <summary>The field's full name.</summary>
    public string Name { get; } = name;

    /// <summary>What a screen reader says for the field, and viewers in its tooltip; null for none.</summary>
    public virtual string? Description { get; set; }

    /// <summary>True for a field the form says must be filled: the second bit of its flags.</summary>
    public virtual bool Required { get; set; }

    /// <summary>The text the field's appearance draws, or null for a kind of field that draws none.</summary>
    public virtual IEnumerable<string>? ShownText => null;

    /// <summary>Writes the field's own part of its name, the node it hangs from, and its description.</summary>
    protected static void WriteName(ByteBuf b, string partial, int parent, string? description)
    {
        PdfSerializer.WriteString(b, PdfSerializer.TextBytes(partial), hex: true);
        if (parent != 0) b.Ascii(" /Parent ").Int(parent).Ascii(" 0 R");
        if (description is null) return;
        b.Ascii(" /TU ");
        PdfSerializer.WriteString(b, PdfSerializer.TextBytes(description), hex: true);
    }
}
