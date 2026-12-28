using Arkki.Pdf.Fonts;

namespace Arkki.Pdf;

public sealed partial class PdfForm
{
    /// <summary>
    /// The font that text fields, combo boxes and list boxes draw their values in, or null (the default) for Helvetica,
    /// which every viewer has but which writes only Western European characters (others show as "?").
    /// <para>Set a TrueType font when values may hold other letters: Czech, Polish, Baltic, Greek or Cyrillic names, the
    /// Sámi alphabets, or symbols such as "≤". The font is embedded once, as a subset of the glyphs the values use, so
    /// the appearance looks the same in every viewer and in print. A character the font does not have shows as its
    /// empty box; check with <see cref="TrueTypeFont.HasGlyph"/> or <see cref="TrueTypeFont.MissingCharacters"/>.</para>
    /// <para>It applies to the appearances written when the document is saved (fields created with
    /// <see cref="PdfPage.AddTextField"/> and the like, and fields of an opened file that were filled) and to the
    /// appearances <see cref="Fill"/> appends; set it inside the fill action for that. Fields created in this document
    /// also name the font as the one a viewer types in (their /DA). A viewer that lets a person type a letter the subset
    /// lacks draws that letter with a font of its own choosing until the file is filled again. Fields of an existing file
    /// keep the typing font they had, so a fill changes nothing but the values and their appearances: what a
    /// certification that allows form filling permits. Check boxes and radio buttons are not affected.</para>
    /// <para>Setting a font is opt-in: a form that does not set one is written exactly as before.</para>
    /// </summary>
    public TrueTypeFont? FieldFont { get; set; }

    /// <summary>
    /// Lets <see cref="Fill"/> fill a PDF/A file in a way that ends its conformance. False by default: such a fill is
    /// refused, and the message says what the standard does not allow, most often text in Helvetica, which is not
    /// embedded; <see cref="FieldFont"/> mends that. When it is allowed the file still says it is PDF/A, and is not. Set
    /// it inside the fill action. It means nothing for a file that is not PDF/A, or for a form being created.
    /// </summary>
    public bool AllowBreakingPdfA { get; set; }
}
