namespace Arkki.Pdf;

// The switches that make a document tagged, and its structure as it is drawn.
public sealed partial class PdfDocument
{
    private bool _tagged, _taggedAsked, _pdfUA1;
    private PdfAProfile _pdfA;
    private StructureTree? _structure;

    /// <summary>
    /// Writes a structure tree that says what everything on the pages is, so that a screen reader can read the document
    /// aloud: headings, paragraphs, lists, tables and pictures come from the layout, with
    /// <see cref="Layout.TextBlock.HeadingLevel"/>, <see cref="Layout.ImageBox.Alt"/> and the like for what the layout cannot
    /// know, and what is drawn by hand is tagged with <see cref="PdfCanvas.BeginTag(PdfTag, string?)"/>. False by default, and always true
    /// with <see cref="PdfUA1"/> or level A of <see cref="PdfA"/>. By itself it claims no conformance.
    /// <para>Set it before drawing: the tags are written with the drawing. New form fields of a tagged document cannot be
    /// flattened.</para>
    /// <para>The tags of an opened file are kept whether this is set or not. Setting it adds to them what is drawn here, and
    /// saving then refuses a page from a file without tags; without it, what is drawn on a tagged page is decoration.</para>
    /// </summary>
    /// <exception cref="InvalidOperationException">Something is drawn already, and this would change whether the document is tagged.</exception>
    public bool Tagged
    {
        get => _tagged;
        set => SetTagging(value, _pdfUA1, _pdfA);
    }

    /// <summary>
    /// Writes an accessible document of the standard PDF/UA-1 (ISO 14289-1): a tagged one (<see cref="Tagged"/>) that is
    /// checked when it is saved. Saving throws <see cref="InvalidOperationException"/>, saying what to set, when the
    /// document has no <see cref="PdfInfo.Title"/> or <see cref="Language"/>, a picture or barcode has neither a
    /// description nor the mark of a decoration, heading levels skip one, a form field has no
    /// <see cref="PdfFormField.Description"/>, field text has no embedded font (<see cref="PdfForm.FieldFont"/>), a font
    /// lacks a drawn character, the encryption forbids reading the text aloud, or a page or graphic comes from another
    /// file. It cannot know whether a description says what the picture shows: that is the author's part. Can be
    /// combined with <see cref="PdfA"/>. Set it before drawing.
    /// </summary>
    /// <exception cref="InvalidOperationException">Something is drawn already and the document is not tagged.</exception>
    public bool PdfUA1
    {
        get => _pdfUA1;
        set => SetTagging(_taggedAsked, value, _pdfA);
    }

    private void SetTagging(bool asked, bool pdfUA1, PdfAProfile pdfA)
    {
        bool tagged = asked || pdfUA1 || pdfA is PdfAProfile.A2a or PdfAProfile.A3a;
        if (tagged != _tagged && _pages.Any(p => !p.Canvas.IsEmpty || p.Annotations.Count > 0))
            throw new InvalidOperationException("The tags of a document are written as it is drawn: set Tagged, PdfUA1 or level A of PdfA before drawing on a page.");
        (_tagged, _taggedAsked, _pdfUA1, _pdfA) = (tagged, asked, pdfUA1, pdfA);
    }

    /// <summary>What the pages of a tagged document hold, in the order it was drawn.</summary>
    internal StructureTree Structure => _structure ??= new StructureTree();
}
