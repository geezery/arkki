using Arkki.Pdf.Internal;

namespace Arkki.Pdf;

// Page graphics: each PdfGraphic drawn in this document is written once and shared by the pages that draw it.
public sealed partial class PdfDocument
{
    private readonly List<PdfGraphic> _graphics = [];

    internal IReadOnlyList<PdfGraphic> Graphics => _graphics;

    /// <summary>Resource name of a page graphic in this document; registers the graphic on first use.</summary>
    internal string GraphicName(PdfGraphic graphic)
    {
        int index = _graphics.IndexOf(graphic);
        if (index < 0) { _graphics.Add(graphic); index = _graphics.Count - 1; }
        return "AkX" + (index + 1);
    }

    /// <summary>Writes the graphics and adds them to the XObject resources of the document's own pages.</summary>
    internal void WriteGraphics(PdfWriter w, ByteBuf xobjects)
    {
        for (int i = 0; i < _graphics.Count; i++)
            xobjects.Ascii(" /AkX").Int(i + 1).Sp().Int(_graphics[i].Write(w)).Ascii(" 0 R");
    }
}
