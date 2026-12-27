using System.Text;

namespace Arkki.Pdf;

/// <summary>What a tagged document, and one of the standard PDF/UA-1, must be like before it is written.</summary>
internal static class TaggingRules
{
    /// <summary>Refuses a tagged document that cannot be written as one, and with <see cref="PdfDocument.PdfUA1"/> what the standard does not allow.</summary>
    public static void Validate(PdfDocument doc, StructureView view)
    {
        Refuse(doc.PdfUA1 && doc.Pages.Any(p => p.IsImported), "PDF/UA-1 mode supports only new pages, not those of an opened file, whose tags cannot be vouched for. PdfDocument.Tagged keeps them without the claim.");
        for (int i = 0; i < doc.Pages.Count; i++)
            Refuse(doc.Pages[i].Source is { Structure: null }, $"Page {i + 1} comes from a file without tags, and Arkki does not tag the pages of another file: leave PdfDocument.Tagged false to save it as it is.");
        Refuse(doc.Pages.Any(p => p.Annotations.Any(a => a.IsFlattened)), "The new fields of a tagged document cannot be flattened: draw their values as tagged text instead.");
        for (int i = 0; i < doc.Pages.Count; i++)
            Refuse(doc.Pages[i].Canvas.OpenScopes > 0, $"Page {i + 1} has a tag or an artifact scope that was not ended: call EndTag or EndArtifact.");
        if (doc.PdfUA1) ValidateUA1(doc, view);
    }

    private static void ValidateUA1(PdfDocument doc, StructureView view)
    {
        Refuse(string.IsNullOrWhiteSpace(doc.Info.Title), "PDF/UA-1 needs a title: set PdfDocument.Info.Title.");
        Refuse(string.IsNullOrEmpty(doc.Language), "PDF/UA-1 needs the document's language: set PdfDocument.Language, such as \"en\".");
        Refuse(!LanguageTag.IsWellFormed(doc.Language!), $"PDF/UA-1 needs a language tag such as \"en\" or \"fi-FI\", and PdfDocument.Language is '{doc.Language}'.");
        Refuse(doc.Encryption is { } e && !e.Permissions.HasFlag(PdfPermissions.ExtractForAccessibility),
            "PDF/UA-1 needs the text to be readable by a screen reader: add PdfPermissions.ExtractForAccessibility to the encryption's permissions.");
        Refuse(doc.Graphics.Any(g => !g.IsMadeHere), "PDF/UA-1 does not go with page graphics (PdfGraphic) of another PDF: what another file's page holds, such as fonts that are not embedded, cannot be vouched for.");
        Refuse(doc.XmpSchemas.Any(s => s.NamespaceUri == Internal.PdfAWriter.UaNamespace || s.Prefix == "pdfuaid"),
            "PDF/UA-1 writes the metadata schema pdfuaid itself: leave it out of the custom XMP schemas.");
        foreach (PdfFont font in doc.AddedFonts)
        {
            Refuse(font.HasMissingGlyph, $"PDF/UA-1 needs a glyph for every drawn character, and {font.Face.PostScriptName} lacks some: {Names(font.MissingDrawn)}.");
            Refuse(font.DrawnCharacters.AsSpan().IndexOfAny('\0', '\uFEFF', '\uFFFE') >= 0,
                "PDF/UA-1 needs a character for every drawn glyph, and U+0000, U+FEFF and U+FFFE do not count as one.");
        }
        // What is meant to be read has a tag, and what is not says so: words and pictures drawn with neither are written
        // as decoration, which no reader says and no validator can find.
        for (int i = 0; i < doc.Pages.Count; i++)
            Refuse(doc.Pages[i].Canvas.Untagged is not null, $"PDF/UA-1 needs a tag for everything that is read, and on page {i + 1} {doc.Pages[i].Canvas.Untagged} is drawn with no tag open: " +
                "draw it inside a tag (PdfCanvas.Tag or BeginTag, such as P or Figure), or inside PdfCanvas.Artifact or BeginArtifact when it is decoration.");
        ValidateElements(view);
        ValidateFields(doc);
    }

    private static void ValidateElements(StructureView view)
    {
        int level = 0;
        foreach (StructureElement element in view.All())
        {
            string where = $"on page {view.IndexOf(element.Page!) + 1}";
            if (element.Type == "Formula") Refuse(element.Alt is null, $"PDF/UA-1 needs a description of every formula: give the Formula tag {where} an alt text that says it in words.");
            if (element.Type == "Figure")
                Refuse(element.Alt is null, element.Name is { } box
                    ? $"PDF/UA-1 needs a description of every picture: set Alt on the {box} {where}, or Decorative when it tells nothing."
                    : $"PDF/UA-1 needs a description of every picture: give BeginTag(PdfTag.Figure) {where} an alt text, or use BeginArtifact when it tells nothing.");
            if (element.Type is not ['H', >= '1' and <= '6']) continue;
            int next = element.Type[1] - '0';
            string which = element.Name is { } text ? $"\"{(text.Length <= 60 ? text : text[..60] + "…")}\" {where}" : where;
            Refuse(next > level + 1, level == 0
                ? $"PDF/UA-1 wants the first heading to be of level 1, and the heading {which} is of level {next}: set HeadingLevel to 1, or put a heading of level 1 before it."
                : $"PDF/UA-1 does not let heading levels skip, and the heading {which} is of level {next} after one of level {level}: set HeadingLevel to {level + 1} or less.");
            level = next;
        }
    }

    private static void ValidateFields(PdfDocument doc)
    {
        foreach (PdfPage page in doc.Pages)
        {
            foreach (FieldAnnotation field in page.Annotations.OfType<FieldAnnotation>())
            {
                Refuse(string.IsNullOrWhiteSpace(field.Description), $"PDF/UA-1 needs a description of every form field: set Description on the field '{field.Name}', or give a layout field a Label.");
                if (field.ShownText is not { } shown) continue;
                Refuse(doc.Form.FieldFont is null, $"PDF/UA-1 needs every font embedded, and the text of the field '{field.Name}' would be in Helvetica: set PdfForm.FieldFont.");
                IReadOnlyList<Rune> missing = doc.Form.FieldFont!.MissingCharacters(string.Concat(shown));
                Refuse(missing.Count > 0, $"PDF/UA-1 needs a glyph for every drawn character, and PdfForm.FieldFont lacks some that the field '{field.Name}' shows: {Names(missing)}.");
            }
        }
    }

    private static string Names(IReadOnlyList<Rune> characters) =>
        string.Join(", ", characters.Take(5).Select(r => $"U+{r.Value:X4}")) + (characters.Count > 5 ? " …" : "");

    private static void Refuse(bool wrong, string reason)
    {
        if (wrong) throw new InvalidOperationException(reason);
    }
}
