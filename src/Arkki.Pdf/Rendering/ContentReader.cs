using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Rendering;

/// <summary>
/// Reads the operators of a content stream one by one. It is as lenient as a viewer: what it does not understand it
/// skips and goes on, unlike the tokenizer of redaction, which refuses what could be read in two ways.
/// </summary>
internal sealed class ContentReader(byte[] content, int maxDepth)
{
    private const int MostOperands = 4096;

    private readonly PdfParser _p = new(content) { MaxDepth = maxDepth };

    /// <summary>The operands of the operator last read.</summary>
    public List<PdfValue> Operands { get; } = [];

    /// <summary>The picture after BI, with its keys written out.</summary>
    public PdfStream? Inline { get; private set; }

    /// <summary>The next operator; null at the end.</summary>
    /// <param name="components">How many numbers a colour of a named colour space has, which tells where a picture in the stream ends.</param>
    public string? Next(Func<PdfValue?, int> components)
    {
        Operands.Clear();
        Inline = null;
        while (true)
        {
            _p.SkipWhiteAndComments();
            if (_p.Position >= content.Length) return null;
            byte b = content[_p.Position];
            if (b is (byte)'/' or (byte)'(' or (byte)'<' or (byte)'[' or (byte)'+' or (byte)'-' or (byte)'.' || (b >= '0' && b <= '9'))
            {
                PdfValue operand = _p.ReadObject();
                if (Operands.Count < MostOperands) Operands.Add(operand);
                continue;
            }
            string token = _p.ReadToken();
            switch (token)
            {
                case "": _p.Position++; Operands.Clear(); continue; // a stray delimiter
                case "true": Operands.Add(PdfBool.True); continue;
                case "false": Operands.Add(PdfBool.False); continue;
                case "null": Operands.Add(PdfNull.Instance); continue;
                case "BI": Inline = Picture(components); return token;
                default: return token;
            }
        }
    }

    private PdfStream? Picture(Func<PdfValue?, int> components)
    {
        var entries = new List<KeyValuePair<string, PdfValue>>();
        while (true)
        {
            _p.SkipWhiteAndComments();
            if (_p.Position >= content.Length) return null;
            if (content[_p.Position] != '/')
            {
                if (_p.ReadToken() == "ID") break;
                return null;
            }
            if (_p.ReadObject() is not PdfName key) return null;
            _p.SkipWhiteAndComments();
            PdfValue value = _p.Position < content.Length && content[_p.Position] is (byte)'t' or (byte)'f' ? _p.ReadToken() == "true" ? PdfBool.True : PdfBool.False : _p.ReadObject();
            if (entries.Count < 64) entries.Add(new(WrittenOut(key.Decoded), value));
        }
        int start = Math.Min(_p.Position + 1, content.Length);
        var dict = new PdfDict(entries);
        int end = EndByLength(dict, start, components) ?? EndBySearch(start);
        _p.Position = end;
        _p.SkipWhiteAndComments();
        if (_p.Position + 2 <= content.Length && content[_p.Position] == 'E' && content[_p.Position + 1] == 'I') _p.Position += 2;
        return new PdfStream(entries, content.AsMemory(start, end - start));
    }

    /// <summary>Data without a filter is as long as its rows.</summary>
    private static int? Length(PdfDict d, Func<PdfValue?, int> components)
    {
        if (d.Get("Filter") is not (null or PdfNull or PdfArray { Items.Count: 0 })) return null;
        long N(string key) => d.Get(key) is PdfNumber n ? n.IntValue : 0;
        bool stencil = d.Get("ImageMask") is PdfBool { Value: true };
        long row = (N("Width") * (stencil ? 1 : N("BitsPerComponent") * components(d.Get("ColorSpace"))) + 7) / 8;
        return row is > 0 and < 1 << 28 && N("Height") is > 0 and < 1 << 20 and long rows && row * rows < int.MaxValue ? (int)(row * rows) : null;
    }

    private int? EndByLength(PdfDict d, int start, Func<PdfValue?, int> components)
    {
        if (Length(d, components) is not { } length || (long)start + length > content.Length) return null;
        int i = start + length;
        while (i < content.Length && PdfParser.IsWhite(content[i])) i++;
        return i + 1 < content.Length && content[i] == 'E' && content[i + 1] == 'I' ? start + length : null;
    }

    /// <summary>The first EI between white space with text after it, not more of the picture.</summary>
    private int EndBySearch(int start)
    {
        for (int i = start + 1; i + 1 < content.Length; i++)
        {
            if (content[i] != 'E' || content[i + 1] != 'I' || !PdfParser.IsWhite(content[i - 1]) || i + 2 < content.Length && !PdfParser.IsWhite(content[i + 2])) continue;
            bool text = true;
            for (int k = i + 2; k < content.Length && k < i + 12 && text; k++) text = content[k] is >= 32 and < 127 || PdfParser.IsWhite(content[k]) && content[k] != 0;
            if (text) return i - 1;
        }
        return content.Length;
    }

    private static string WrittenOut(string key) => key switch
    {
        "BPC" => "BitsPerComponent", "CS" => "ColorSpace", "D" => "Decode", "DP" => "DecodeParms", "F" => "Filter",
        "H" => "Height", "IM" => "ImageMask", "I" => "Interpolate", "W" => "Width", _ => key,
    };
}
