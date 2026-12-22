using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Redaction;

/// <summary>
/// What the redactor knows of a font: how many bytes make a code and, only where the file states it, each glyph's
/// exact width. A width the file does not state is never guessed: a string that needs one cannot be placed, and is
/// handled by its line (decision 15). The letters' reach above and below the baseline is the text extractor's, so a
/// glyph's box is the box that text search and the read-back check see.
/// </summary>
internal sealed class RedactionFonts(PdfReader reader)
{
    private readonly Dictionary<PdfDict, RedactionFont> _fonts = new(ReferenceEqualityComparer.Instance);
    private int _entries = ReaderLimits.FontEntries;

    public RedactionFont Get(PdfDict dict)
    {
        if (_fonts.TryGetValue(dict, out RedactionFont? cached)) return cached;
        var font = Read(dict);
        _fonts[dict] = font;
        return font;
    }

    private RedactionFont Read(PdfDict dict)
    {
        string subtype = reader.Resolve(dict.Get("Subtype")) is PdfName s ? s.Encoded : "";
        PdfDict? descriptorOwner = dict;
        var widths = new Dictionary<int, double>();
        double? fallback = null; // the width of a code the table leaves out, when the file defines one
        bool composite = subtype == "Type0", vertical = false, placeable = true;
        int codeBytes = 1;

        if (composite)
        {
            codeBytes = 2;
            PdfValue? encoding = reader.Resolve(dict.Get("Encoding"));
            // Only the identity encodings give each two bytes their CID; another CMap maps codes of mixed lengths, which
            // cannot be split without reading the CMap.
            if (encoding is PdfName { Encoded: "Identity-H" }) { }
            else if (encoding is PdfName { Encoded: "Identity-V" }) vertical = true;
            else placeable = false;
            if (reader.Resolve(dict.Get("DescendantFonts")) is PdfArray { Items.Count: > 0 } df && reader.Resolve(df.Items[0]) is PdfDict cid)
            {
                descriptorOwner = cid;
                fallback = reader.Resolve(cid.Get("DW")) is PdfNumber dw && double.IsFinite(dw.Value) ? dw.Value : 1000;
                if (reader.Resolve(cid.Get("W")) is PdfArray w) ReadCidWidths(w, widths);
            }
            else placeable = false;
        }
        else if (subtype == "Type3") placeable = false;
        else if (reader.Resolve(dict.Get("Widths")) is PdfArray ws && reader.Resolve(dict.Get("FirstChar")) is PdfNumber fc)
        {
            // Codes outside the table take /MissingWidth by the standard, but the text extractor takes another width for
            // them; such a code is left unplaced so that the redactor and the read-back check never disagree.
            int first = fc.IntValue;
            for (int i = 0; i < ws.Items.Count && Keep(); i++)
                if (reader.Resolve(ws.Items[i]) is PdfNumber n && double.IsFinite(n.Value)) widths[first + i] = n.Value;
        }
        else placeable = false; // a standard font without a width table: its widths are the viewer's

        var descriptor = reader.Resolve(descriptorOwner?.Get("FontDescriptor")) as PdfDict;
        double ascent = reader.Resolve(descriptor?.Get("Ascent")) is PdfNumber up ? up.Value : 0;
        double descent = reader.Resolve(descriptor?.Get("Descent")) is PdfNumber down ? -Math.Abs(down.Value) : 0;
        if (!(ascent > 0 && ascent <= 2000)) ascent = 800;
        if (!(descent < 0 && descent >= -2000)) descent = -200;

        (double Low, double High)? type3Reach = subtype == "Type3" ? Type3Reach(dict) : null;
        return new RedactionFont(codeBytes, placeable, vertical, subtype == "Type3", widths, fallback, ascent / 1000, descent / 1000, type3Reach);
    }

    private bool Keep() => _entries-- > 0;

    private void ReadCidWidths(PdfArray w, Dictionary<int, double> widths)
    {
        var items = w.Items.Select(reader.Resolve).ToList();
        for (int i = 0; i < items.Count;)
        {
            if (items[i] is not PdfNumber start) { i++; continue; }
            if (i + 1 < items.Count && items[i + 1] is PdfArray list)
            {
                for (int k = 0; k < list.Items.Count && Keep(); k++)
                    if (reader.Resolve(list.Items[k]) is PdfNumber n && double.IsFinite(n.Value)) widths[start.IntValue + k] = n.Value;
                i += 2;
            }
            else if (i + 2 < items.Count && items[i + 1] is PdfNumber end && items[i + 2] is PdfNumber value)
            {
                for (int c = start.IntValue; c <= end.IntValue && c - start.IntValue < 65536 && Keep(); c++) widths[c] = value.Value;
                i += 3;
            }
            else i++;
        }
    }

    /// <summary>How far a Type 3 font's glyphs reach above and below the baseline, in text space for a size of 1; null when it does not say.</summary>
    private (double, double)? Type3Reach(PdfDict dict)
    {
        if (reader.Resolve(dict.Get("FontBBox")) is not PdfArray { Items.Count: 4 } box) return null;
        if (reader.Resolve(dict.Get("FontMatrix")) is not PdfArray { Items.Count: 6 } fm) return null;
        double B(PdfArray a, int i) => reader.Resolve(a.Items[i]) is PdfNumber n && double.IsFinite(n.Value) ? n.Value : double.NaN;
        var m = new Affine(B(fm, 0), B(fm, 1), B(fm, 2), B(fm, 3), B(fm, 4), B(fm, 5));
        double x0 = B(box, 0), y0 = B(box, 1), x1 = B(box, 2), y1 = B(box, 3);
        double low = double.PositiveInfinity, high = double.NegativeInfinity;
        foreach ((double x, double y) in new[] { (x0, y0), (x1, y0), (x1, y1), (x0, y1) })
        {
            double ty = m.B * x + m.D * y + m.F;
            low = Math.Min(low, ty); high = Math.Max(high, ty);
        }
        if (!double.IsFinite(low) || !double.IsFinite(high) || high - low <= 0) return null;
        return (low, high);
    }
}

/// <param name="CodeBytes">Bytes in one character code.</param>
/// <param name="Placeable">False when no glyph of the font can be placed exactly: no width table, a Type 3 font, a CMap that is not an identity.</param>
/// <param name="Vertical">True for vertical writing.</param>
/// <param name="Type3">True for a Type 3 font, whose glyphs are drawn by procedures.</param>
/// <param name="Widths">Widths the file states, in thousandths of the size, by code (simple fonts) or CID (identity CMaps).</param>
/// <param name="Fallback">The width of a CID the table leaves out (/DW); null for a simple font.</param>
/// <param name="Ascent">The letters' reach above the baseline, as a part of the size.</param>
/// <param name="Descent">Their reach below it: a negative part of the size.</param>
/// <param name="Type3Reach">A Type 3 font's glyphs' reach in text space for a size of 1, from its box and matrix.</param>
internal sealed record RedactionFont(int CodeBytes, bool Placeable, bool Vertical, bool Type3, Dictionary<int, double> Widths, double? Fallback,
    double Ascent, double Descent, (double Low, double High)? Type3Reach)
{
    /// <summary>A font that is not there: nothing of it can be placed.</summary>
    public static readonly RedactionFont Missing = new(1, false, false, false, [], null, 0.8, -0.2, null);

    /// <summary>The exact width of a code, in thousandths of the size; null when the file does not state it.</summary>
    public double? Width(int code) => !Placeable ? null : Widths.TryGetValue(code, out double w) ? w : Fallback;

    /// <summary>A width to move on by when the exact one is not known: the position after it is not certain.</summary>
    public double Estimate(int code) => Widths.TryGetValue(code, out double w) ? w : Fallback ?? 500;
}
