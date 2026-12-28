using Arkki.Pdf.Reading;
using Arkki.Pdf.Rendering;

namespace Arkki.Pdf;

/// <summary>
/// Goes through the content of one page for what the tags are about: which marked sequences it has, and what it paints
/// outside every one of them. It follows a form that is painted with no sequence open, since such a form may carry marks
/// of its own, and no further than the reader's limits for forms.
/// </summary>
internal sealed class MarkScan(PdfReader reader, Func<int, bool> isHeld)
{
    private enum Scope { Other, Tagged, Artifact }

    private readonly List<Scope> _open = [];
    private readonly HashSet<PdfStream> _active = new(ReferenceEqualityComparer.Instance);
    private int _paintings;

    /// <summary>The marked sequences found, each as the form it is in (0 for the page itself) and its number.</summary>
    public HashSet<(int Form, int Mark)> Marks { get; } = [];

    /// <summary>The forms whose own content was gone through.</summary>
    public HashSet<int> Forms { get; } = [];

    /// <summary>What is painted with neither a tag nor an artifact around it: text, pictures and shapes.</summary>
    public int Text { get; private set; }
    public int Pictures { get; private set; }
    public int Shapes { get; private set; }

    /// <summary>Artifacts begun inside tagged content, and tagged content begun inside an artifact.</summary>
    public int Nested { get; private set; }

    /// <summary>Why content was left out, for each stream that could not be decoded.</summary>
    public List<string> Unreadable { get; } = [];

    public void Page(ReaderPage page)
    {
        PdfValue? contents = reader.Resolve(page.Dict.Get("Contents"));
        var resources = reader.Resolve(page.Resources) as PdfDict;
        // Sequences may not run from one stream of a page into the next, but a viewer reads the streams as one, so they are followed as one.
        foreach (PdfValue part in contents is PdfArray a ? a.Items : contents is null ? [] : [contents])
            if (reader.Resolve(part) is PdfStream stream && Decode(stream) is { } content) Run(content, resources, 0, 0, true);
        _open.Clear();
    }

    private byte[]? Decode(PdfStream stream)
    {
        try { return reader.Decode(stream); }
        catch (Exception e) when (e is NotSupportedException or InvalidDataException && !ReaderLimit.IsLimit(e))
        {
            Unreadable.Add(e.Message);
            return null;
        }
    }

    /// <summary>The innermost sequence that says what the content is.</summary>
    private Scope Around()
    {
        for (int i = _open.Count - 1; i >= 0; i--) if (_open[i] != Scope.Other) return _open[i];
        return Scope.Other;
    }

    // carries is false for a form that has no place in the parent tree: its marks lead nowhere, so what it paints is not tagged by them.
    private void Run(byte[] content, PdfDict? resources, int form, int depth, bool carries)
    {
        var operators = new ContentReader(content, reader.Options.MaxNestingDepth);
        // A form closes only what it opened itself; the streams of a page close what an earlier one opened.
        int floor = depth == 0 ? 0 : _open.Count;
        while (operators.Next(Components) is { } op)
        {
            List<PdfValue> o = operators.Operands;
            switch (op)
            {
                case "BMC" or "BDC":
                    Scope scope = Scope.Other;
                    if (o.Count > 0 && o[0] is PdfName { Decoded: "Artifact" }) scope = Scope.Artifact;
                    else if (carries && op == "BDC" && o.Count > 1 && Properties(o[1], resources)?.Get("MCID") is { } id && reader.Resolve(id) is PdfNumber mark)
                    {
                        scope = Scope.Tagged;
                        Marks.Add((form, mark.IntValue));
                    }
                    if (scope != Scope.Other && Around() is var around && around != Scope.Other && around != scope) Nested++;
                    // Deeper than any real page nests: the sequence is not kept, and what it holds counts as what is around it.
                    if (_open.Count - floor < ReaderLimits.NestingDepth) _open.Add(scope);
                    break;
                case "EMC":
                    if (_open.Count > floor) _open.RemoveAt(_open.Count - 1);
                    break;
                case "Tj" or "TJ" or "'" or "\"":
                    if (Around() == Scope.Other && Shows(o)) Text++;
                    break;
                case "BI" or "sh":
                    if (Around() == Scope.Other) Pictures++;
                    break;
                case "f" or "F" or "f*" or "B" or "B*" or "b" or "b*" or "S" or "s":
                    if (Around() == Scope.Other) Shapes++;
                    break;
                case "Do":
                    if (Around() != Scope.Other || o.Count == 0 || o[0] is not PdfName name) break;
                    PdfValue? painted = (reader.Resolve(resources?.Get("XObject")) as PdfDict)?.Get(name.Encoded);
                    // A picture or a form that an element holds as a whole is tagged by that.
                    if (painted is PdfRef held && isHeld(held.Number) || reader.Resolve(painted) is not PdfStream stream) break;
                    if (reader.Resolve(stream.Get("Subtype")) is not PdfName { Encoded: "Form" }) Pictures++;
                    else if (depth < ReaderLimits.FormDepth && _paintings++ < ReaderLimits.FormPaintings && _active.Add(stream))
                    {
                        int number = (painted as PdfRef)?.Number ?? 0;
                        Forms.Add(number);
                        if (Decode(stream) is { } inside)
                            Run(inside, reader.Resolve(stream.Get("Resources")) as PdfDict ?? resources, number, depth + 1, reader.Resolve(stream.Get("StructParents")) is PdfNumber);
                        _active.Remove(stream);
                    }
                    break;
            }
        }
        // What a form opened and did not close ends with it.
        if (depth > 0 && _open.Count > floor) _open.RemoveRange(floor, _open.Count - floor);
    }

    /// <summary>True when an operator shows a glyph. One that only moves on, as redaction leaves where words were, is no content.</summary>
    private static bool Shows(List<PdfValue> operands)
    {
        foreach (PdfValue operand in operands)
            if (operand is PdfString { Bytes.Length: > 0 } || operand is PdfArray parts && parts.Items.Any(p => p is PdfString { Bytes.Length: > 0 })) return true;
        return false;
    }

    private PdfDict? Properties(PdfValue value, PdfDict? resources)
    {
        if (value is PdfName name) value = (reader.Resolve(resources?.Get("Properties")) as PdfDict)?.Get(name.Encoded) ?? value;
        return reader.Resolve(value) as PdfDict;
    }

    /// <summary>The length of a picture inside the content, when its colours are of a kind that needs no looking up; otherwise its end is searched for.</summary>
    private static int Components(PdfValue? space) => (space as PdfName)?.Decoded switch
    {
        "DeviceGray" or "G" or "Indexed" or "I" => 1,
        "DeviceRGB" or "RGB" => 3,
        "DeviceCMYK" or "CMYK" => 4,
        _ => 0,
    };
}
