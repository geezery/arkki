using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Rendering;

/// <summary>How the text of a composite font is cut into codes, and the glyph number (CID) of each: a CMap inside the file.</summary>
internal sealed class CodeMap
{
    private const int MostRanges = 200_000;

    private readonly List<(int Length, uint From, uint To)> _spaces = [];
    private readonly List<(uint From, uint To, int Cid)> _ranges = [];
    private bool _sorted;

    public bool IsVertical { get; private set; }

    /// <summary>Reads the map; null when it is none.</summary>
    public static CodeMap? Read(byte[] data)
    {
        var map = new CodeMap();
        var p = new PdfParser(data);
        var operands = new List<PdfValue>();
        while (true)
        {
            p.SkipWhiteAndComments();
            if (p.Position >= data.Length) break;
            byte b = data[p.Position];
            if (b is (byte)'<' or (byte)'[' or (byte)'/' or (byte)'(' || (b >= '0' && b <= '9'))
            {
                operands.Add(p.ReadObject());
                continue;
            }
            string token = p.ReadToken();
            if (token.Length == 0) { p.Position++; continue; }
            switch (token)
            {
                case "endcodespacerange":
                    for (int i = 0; i + 1 < operands.Count; i += 2)
                        if (operands[i] is PdfString { Bytes.Length: >= 1 and <= 4 } from && operands[i + 1] is PdfString to && map._spaces.Count < 100)
                            map._spaces.Add((from.Bytes.Length, Code(from.Bytes), Code(to.Bytes)));
                    break;
                case "endcidchar":
                    for (int i = 0; i + 1 < operands.Count && map._ranges.Count < MostRanges; i += 2)
                        if (operands[i] is PdfString at && operands[i + 1] is PdfNumber cid) map._ranges.Add((Code(at.Bytes), Code(at.Bytes), cid.IntValue));
                    break;
                case "endcidrange":
                    for (int i = 0; i + 2 < operands.Count && map._ranges.Count < MostRanges; i += 3)
                        if (operands[i] is PdfString from && operands[i + 1] is PdfString to && operands[i + 2] is PdfNumber cid) map._ranges.Add((Code(from.Bytes), Code(to.Bytes), cid.IntValue));
                    break;
                case "def":
                    if (operands is [.., PdfName { Encoded: "WMode" }, PdfNumber mode]) map.IsVertical = mode.IntValue == 1;
                    break;
            }
            operands.Clear();
        }
        return map._spaces.Count > 0 ? map : null;
    }

    private static uint Code(byte[] bytes)
    {
        uint c = 0;
        foreach (byte x in bytes) c = c << 8 | x;
        return c;
    }

    /// <summary>The next code of a string, and how many bytes it takes.</summary>
    public (int Code, int Length) Next(ReadOnlySpan<byte> text)
    {
        uint code = 0;
        for (int n = 1; n <= 4 && n <= text.Length; n++)
        {
            code = code << 8 | text[n - 1];
            foreach (var (length, from, to) in _spaces)
            {
                if (length != n) continue;
                // Each byte has a range of its own.
                bool inside = true;
                for (int shift = 0; shift < 8 * n; shift += 8)
                    if ((code >> shift & 255) < (from >> shift & 255) || (code >> shift & 255) > (to >> shift & 255)) inside = false;
                if (inside) return ((int)code, n);
            }
        }
        return (0, Math.Min(text.Length, _spaces.Min(s => s.Length)));
    }

    public int CidOf(int code)
    {
        if (!_sorted)
        {
            _ranges.Sort((a, b) => a.From.CompareTo(b.From));
            _sorted = true;
        }
        int low = 0, high = _ranges.Count - 1;
        while (low <= high)
        {
            int middle = (low + high) / 2;
            var (from, to, cid) = _ranges[middle];
            if ((uint)code < from) high = middle - 1;
            else if ((uint)code > to) low = middle + 1;
            else return cid + (int)((uint)code - from);
        }
        return 0;
    }
}
