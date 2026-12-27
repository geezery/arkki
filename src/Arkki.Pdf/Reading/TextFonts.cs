using System.Text;

namespace Arkki.Pdf.Reading;

/// <summary>
/// What the text extractor needs to know of each font of a page: how many bytes make a character code, what text a
/// code stands for (the font's /ToUnicode map, and <see cref="CodeText"/> where that does not say), how wide its glyph
/// is, and how far the font's letters reach above and below the baseline.
/// </summary>
internal sealed class TextFonts(PdfReader reader)
{
    private readonly Dictionary<PdfDict, FontInfo> _fonts = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<PdfStream, (Dictionary<int, string>? Map, int CodeBytes)> _maps = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<PdfStream, FontProgram?> _programs = new(ReferenceEqualityComparer.Instance);

    // A few bytes can name a range of 65 536 codes, and thousands of fonts one map: this many characters and widths are
    // read for a page's fonts, and the rest are left out.
    private int _left = ReaderLimits.FontEntries;

    /// <summary>Counts what is about to be kept; false when there is too much.</summary>
    private bool Keep(int size) => _left > 0 && (_left -= size) >= 0;

    public FontInfo Get(PdfDict dict)
    {
        if (_fonts.TryGetValue(dict, out FontInfo? cached)) return cached;
        bool composite = dict.Get("Subtype") is PdfName { Encoded: "Type0" };
        Dictionary<int, string>? map = null;
        var codes = new CodeText(reader, dict, _programs, Keep);
        int codeBytes = codes.CodeBytes > 0 ? codes.CodeBytes : 2;
        if (reader.Resolve(dict.Get("ToUnicode")) is PdfStream cmap)
        {
            // The map's codespace range counts only where nothing better says how long a code is: programs write a
            // two-byte range for simple fonts too, whose codes are always one byte.
            if (!_maps.TryGetValue(cmap, out var read))
            {
                try { read = ParseCMap(reader.Decode(cmap)); }
                catch (Exception e) when (e is NotSupportedException or InvalidDataException && !ReaderLimit.IsLimit(e)) { }
                _maps[cmap] = read;
            }
            map = read.Map;
            if (read.CodeBytes > 0 && codes.CodeBytes == 0) codeBytes = read.CodeBytes;
        }

        var widths = new Dictionary<int, double>();
        double defaultWidth = 500;
        if (composite)
        {
            if (reader.Resolve(dict.Get("DescendantFonts")) is PdfArray df && df.Items.Count > 0 && reader.Resolve(df.Items[0]) is PdfDict cid)
            {
                defaultWidth = reader.Resolve(cid.Get("DW")) is PdfNumber dw ? dw.Value : 1000;
                if (reader.Resolve(cid.Get("W")) is PdfArray w) ReadCidWidths(w, widths);
            }
        }
        else if (reader.Resolve(dict.Get("Widths")) is PdfArray ws)
        {
            int first = reader.Resolve(dict.Get("FirstChar")) is PdfNumber fc ? fc.IntValue : 0;
            for (int i = 0; i < ws.Items.Count && Keep(1); i++)
                if (reader.Resolve(ws.Items[i]) is PdfNumber n) widths[first + i] = n.Value;
        }

        // The letters' reach comes from the font descriptor, in thousandths of the font size; a font that does not
        // say, or says something no font has, gets the reach of a common text face.
        PdfDict? descriptorOwner = composite && reader.Resolve(dict.Get("DescendantFonts")) is PdfArray { Items.Count: > 0 } descendants
            ? reader.Resolve(descendants.Items[0]) as PdfDict : dict;
        var descriptor = reader.Resolve(descriptorOwner?.Get("FontDescriptor")) as PdfDict;
        double ascent = reader.Resolve(descriptor?.Get("Ascent")) is PdfNumber up ? up.Value : 0;
        double descent = reader.Resolve(descriptor?.Get("Descent")) is PdfNumber down ? -Math.Abs(down.Value) : 0;
        if (!(ascent > 0 && ascent <= 2000)) ascent = 800;
        if (!(descent < 0 && descent >= -2000)) descent = -200;

        var font = new FontInfo(CodeText.NameOf(reader, dict), codeBytes, map, codes, widths, defaultWidth, ascent / 1000, descent / 1000);
        _fonts[dict] = font;
        return font;
    }

    private void ReadCidWidths(PdfArray w, Dictionary<int, double> widths)
    {
        if (!Keep(w.Items.Count)) return;
        var items = w.Items.Select(reader.Resolve).ToList();
        for (int i = 0; i < items.Count;)
        {
            if (items[i] is not PdfNumber start) { i++; continue; }
            if (i + 1 < items.Count && items[i + 1] is PdfArray list)
            {
                for (int k = 0; k < list.Items.Count && Keep(1); k++)
                    if (reader.Resolve(list.Items[k]) is PdfNumber n) widths[start.IntValue + k] = n.Value;
                i += 2;
            }
            else if (i + 2 < items.Count && items[i + 1] is PdfNumber end && items[i + 2] is PdfNumber value)
            {
                for (int c = start.IntValue; c <= end.IntValue && c - start.IntValue < 65536 && Keep(1); c++) widths[c] = value.Value;
                i += 3;
            }
            else i++;
        }
    }

    /// <summary>Reads bfchar and bfrange mappings, and the code length from the codespace range.</summary>
    private (Dictionary<int, string> Map, int CodeBytes) ParseCMap(byte[] data)
    {
        var map = new Dictionary<int, string>();
        var p = new PdfParser(data);
        int codeBytes = 0;
        var operands = new List<PdfValue>();
        string? section = null;
        while (true)
        {
            p.SkipWhiteAndComments();
            if (p.Position >= data.Length) break;
            byte b = data[p.Position];
            if (b is (byte)'<' or (byte)'[' or (byte)'/' or (byte)'(' || (b >= '0' && b <= '9'))
            {
                if (b == '<' && p.Position + 1 < data.Length && data[p.Position + 1] == '<') { p.ReadObject(); continue; }
                operands.Add(p.ReadObject());
                continue;
            }
            string token = p.ReadToken();
            if (token.Length == 0) { p.Position++; continue; }
            switch (token)
            {
                case "begincodespacerange" or "beginbfchar" or "beginbfrange": section = token; operands.Clear(); break;
                case "endcodespacerange":
                    if (operands.Count > 0 && operands[0] is PdfString cs) codeBytes = cs.Bytes.Length;
                    section = null; break;
                case "endbfchar":
                    for (int i = 0; i + 1 < operands.Count; i += 2)
                        if (operands[i] is PdfString src && operands[i + 1] is PdfString dst && Keep(1 + dst.Bytes.Length / 2)) map[Code(src.Bytes)] = Utf16(dst.Bytes);
                    section = null; break;
                case "endbfrange":
                    for (int i = 0; i + 2 < operands.Count; i += 3)
                    {
                        if (operands[i] is not PdfString lo || operands[i + 1] is not PdfString hi) continue;
                        int from = Code(lo.Bytes);
                        long count = (long)Code(hi.Bytes) - from + 1; // as a number of codes: the last one may be the last there is
                        if (count > 65536) continue;
                        if (operands[i + 2] is PdfString first)
                        {
                            byte[] dst = (byte[])first.Bytes.Clone();
                            for (int k = 0; k < count && Keep(1 + dst.Length / 2); k++)
                            {
                                map[from + k] = Utf16(dst);
                                // The last character counts up through the range. Its last byte alone should, but programs
                                // write ranges longer than 256 too.
                                if (dst.Length > 0 && ++dst[^1] == 0 && dst.Length > 1) dst[^2]++;
                            }
                        }
                        else if (operands[i + 2] is PdfArray list)
                        {
                            for (int k = 0; k < count && k < list.Items.Count; k++)
                                if (list.Items[k] is PdfString d && Keep(1 + d.Bytes.Length / 2)) map[from + k] = Utf16(d.Bytes);
                        }
                    }
                    section = null; break;
                default:
                    if (section is null) operands.Clear();
                    break;
            }
        }
        return (map, codeBytes);
    }

    private static int Code(byte[] bytes)
    {
        int c = 0;
        foreach (byte x in bytes) c = c << 8 | x;
        return c;
    }

    private static string Utf16(byte[] bytes) => Encoding.BigEndianUnicode.GetString(bytes);

    internal sealed class FontInfo(string name, int codeBytes, Dictionary<int, string>? map, CodeText? codes, Dictionary<int, double> widths, double defaultWidth, double ascent, double descent)
    {
        /// <summary>What stands for a character the file does not identify: U+FFFD, the replacement character.</summary>
        public const string Unknown = "\uFFFD";

        /// <summary>For text in a font the page does not have: a viewer shows it in a font of its own, with the usual letters.</summary>
        public static readonly FontInfo Fallback = new("", 1, null, null, [], 500, 0.8, -0.2);

        /// <summary>The font's name, without the mark of a subset.</summary>
        public string Name { get; } = name;

        /// <summary>How far the letters reach above the baseline, as a part of the font size.</summary>
        public double Ascent { get; } = ascent;
        /// <summary>How far they reach below it: a negative part of the font size.</summary>
        public double Descent { get; } = descent;

        public int CodeBytes { get; } = codeBytes;

        /// <summary>True when the file gives the width of a code.</summary>
        public bool HasWidth(int code) => widths.ContainsKey(code);

        public double Width(int code) => widths.TryGetValue(code, out double w) ? w : StandardWidth(code) ?? defaultWidth;

        /// <summary>The fonts every viewer has can be used without giving their widths.</summary>
        private double? StandardWidth(int code) => widths.Count == 0 && CodeBytes == 1 && codes is not null ? Rendering.StandardFonts.Width(Name, ToText(code)) : null;

        /// <summary>The text of a code: empty when it draws no character, <see cref="Unknown"/> when the file does not tell which.</summary>
        public string ToText(int code)
        {
            // Some programs map what they do not know to U+0000, which says no more than leaving it out.
            if (map is not null && map.TryGetValue(code, out string? s) && (s.Length == 0 || s[0] != '\0')) return s;
            return (codes is null ? SimpleEncodings.WinAnsi[code & 0xFF] : codes.ToText(code)) ?? Unknown;
        }
    }
}
