using Arkki.Pdf.Internal;
using Arkki.Pdf.Reading;
using Arkki.Pdf.Rendering;

namespace Arkki.Pdf.Redaction;

/// <summary>
/// Looks for a marked text where content keeps words that it does not draw: in the properties of marked content that
/// are written inside the content itself, such as <c>/Figure &lt;&lt; /Alt (...) &gt;&gt; BDC</c>. Properties that
/// stand in the resources are objects, and those the copy cleans.
/// </summary>
internal static class MarkedContentTexts
{
    /// <summary>True when a value, or anything inside it, is a string that holds a marked text.</summary>
    public static bool Holds(PdfValue? value, TextMatcher texts, int depth = 0) => depth < 8 && value switch
    {
        PdfString s => texts.Holds(PdfSerializer.DecodeText(s.Bytes)),
        PdfArray a => a.Items.Any(i => Holds(i, texts, depth + 1)),
        PdfDict d => d.Entries.Any(e => Holds(e.Value, texts, depth + 1)),
        _ => false,
    };

    /// <summary>True when the content of a page, or of a form it paints, has such properties. Content that cannot be read tells nothing.</summary>
    public static bool InPage(PdfReader reader, ReaderPage page, TextMatcher texts)
    {
        var seen = new HashSet<PdfStream>(ReferenceEqualityComparer.Instance);
        try
        {
            var content = new MemoryStream();
            PdfValue? contents = reader.Resolve(page.Dict.Get("Contents"));
            foreach (PdfValue? part in contents is PdfArray list ? list.Items : [contents!])
            {
                if (reader.Resolve(part) is not PdfStream stream) continue;
                content.Write(reader.Decode(stream));
                content.WriteByte((byte)'\n');
            }
            return InContent(reader, content.ToArray(), reader.Resolve(page.Resources) as PdfDict, texts, seen, 0);
        }
        catch (Exception e) when (e is NotSupportedException or InvalidDataException && !ReaderLimit.IsLimit(e)) { return false; }
    }

    private static bool InContent(PdfReader reader, byte[] content, PdfDict? resources, TextMatcher texts, HashSet<PdfStream> seen, int depth)
    {
        var operators = new ContentReader(content, reader.Options.MaxNestingDepth);
        while (operators.Next(_ => 0) is { } op)
        {
            List<PdfValue> o = operators.Operands;
            if (op is "BDC" or "DP" && o is [_, PdfDict properties, ..] && Holds(properties, texts)) return true;
            // Each form once, however often and from wherever it is painted.
            if (op != "Do" || depth >= ReaderLimits.FormDepth || o is not [PdfName name, ..]) continue;
            if (reader.Resolve((reader.Resolve(resources?.Get("XObject")) as PdfDict)?.Get(name.Encoded)) is not PdfStream form || !seen.Add(form)) continue;
            if (reader.Resolve(form.Get("Subtype")) is not PdfName { Decoded: "Form" }) continue;
            if (InContent(reader, reader.Decode(form), reader.Resolve(form.Get("Resources")) as PdfDict ?? resources, texts, seen, depth + 1)) return true;
        }
        return false;
    }
}
