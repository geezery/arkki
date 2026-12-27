using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Rendering;

/// <summary>
/// The outlines of a Type 1 font (Adobe Type 1 Font Format). The font is a PostScript program whose second half is
/// scrambled; it is not run, but looked through for the parts every such font has.
/// </summary>
internal sealed partial class Type1Outlines : GlyphProgram
{
    private const int MostGlyphs = 65536;

    private readonly List<byte[]> _charstrings = [];
    private readonly List<string> _names = [];
    private readonly Dictionary<int, byte[]> _subrs = [];
    private readonly NamedGlyphs _named;
    private readonly string?[]? _codes; // names; null for the standard encoding

    private Type1Outlines(string head, byte[] body)
    {
        if (Matrix().Match(head) is { Success: true } m && m.Groups[1].Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) is { Length: 6 } parts)
        {
            double[] v = [.. parts.Select(p => double.TryParse(p, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) ? d : 0)];
            if (v[0] != 0 && v[3] != 0 && v.All(double.IsFinite)) Scale = new(v[0], v[1], v[2], v[3], v[4], v[5]);
        }
        int at = head.IndexOf("/Encoding", StringComparison.Ordinal);
        if (at >= 0 && !StandardEncoding().IsMatch(head, at))
        {
            _codes = new string?[256];
            foreach (Match e in EncodingEntry().Matches(head, at))
                if (int.TryParse(e.Groups[1].ValueSpan, out int code) && code < 256) _codes[code] = e.Groups[2].Value;
        }
        _names.Add(".notdef");
        _charstrings.Add([]);
        ReadBody(body);
        _named = new NamedGlyphs(_names);
    }

    /// <summary>Reads the font; null when it is not one.</summary>
    public static new Type1Outlines? TryRead(byte[] data)
    {
        data = WithoutSegments(data);
        int eexec = data.AsSpan().IndexOf("eexec"u8);
        if (eexec < 0) return null;
        string head = Encoding.Latin1.GetString(data, 0, eexec);
        int start = eexec + 5;
        while (start < data.Length && data[start] is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n') start++;
        byte[] body = data[start..];
        // The second half is in bytes, or in hexadecimal digits.
        if (body.Length >= 4 && body.Take(4).All(b => char.IsAsciiHexDigit((char)b)))
        {
            var bytes = new List<byte>(body.Length / 2);
            int high = -1;
            foreach (byte b in body)
            {
                if (!char.IsAsciiHexDigit((char)b)) { if (PdfParser.IsWhite(b)) continue; break; }
                int digit = Convert.ToInt32(((char)b).ToString(), 16);
                if (high < 0) high = digit; else { bytes.Add((byte)(high << 4 | digit)); high = -1; }
            }
            body = [.. bytes];
        }
        var font = new Type1Outlines(head, Decrypt(body, 55665, 4));
        return font._charstrings.Count > 1 ? font : null;
    }

    /// <summary>A font for Windows is cut in segments, each with a header of six bytes.</summary>
    private static byte[] WithoutSegments(byte[] data)
    {
        if (data.Length < 6 || data[0] != 0x80) return data;
        var whole = new List<byte>(data.Length);
        for (int at = 0; at + 6 <= data.Length && data[at] == 0x80 && data[at + 1] is 1 or 2;)
        {
            long length = System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(at + 2));
            at += 6;
            length = Math.Min(length, data.Length - at);
            whole.AddRange(data.AsSpan(at, (int)length));
            at += (int)length;
        }
        return [.. whole];
    }

    private static byte[] Decrypt(ReadOnlySpan<byte> data, ushort key, int skip)
    {
        var plain = new byte[Math.Max(0, data.Length - skip)];
        for (int i = 0; i < data.Length; i++)
        {
            byte c = data[i];
            if (i >= skip) plain[i - skip] = (byte)(c ^ key >> 8);
            key = (ushort)((c + key) * 52845 + 22719);
        }
        return plain;
    }

    /// <summary>Finds "dup 5 23 RD ..." among the subroutines and "/A 105 RD ..." among the glyphs: a length, a word, a space and that many bytes.</summary>
    private void ReadBody(byte[] body)
    {
        int random = 4;
        if (Find(body, "/lenIV"u8, 0) is >= 0 and int iv && Number(body, iv + 6) is var (skip, _) && skip is >= 0 and <= 16) random = skip;
        int glyphs = Find(body, "/CharStrings"u8, 0), at = Find(body, "/Subrs"u8, 0);
        if (glyphs < 0) return;
        if (at >= 0)
        {
            int end = at < glyphs ? glyphs : body.Length;
            while (_subrs.Count < MostGlyphs && Find(body, "dup"u8, at) is >= 0 and int dup && dup < end)
            {
                at = dup + 3;
                if (Number(body, at) is not var (number, next) || Bytes(body, next) is not var (code, after)) continue;
                _subrs.TryAdd(number, Decrypt(code, 4330, random));
                at = after;
            }
        }
        for (at = glyphs + 12; _names.Count < MostGlyphs;)
        {
            int slash = body.AsSpan(Math.Min(at, body.Length)).IndexOf((byte)'/');
            if (slash < 0) return;
            int name = at + slash + 1, stop = name;
            while (stop < body.Length && !PdfParser.IsWhite(body[stop]) && !PdfParser.IsDelimiter(body[stop])) stop++;
            at = stop;
            if (Bytes(body, stop) is not var (code, after)) continue;
            string own = Encoding.Latin1.GetString(body, name, stop - name);
            if (own == ".notdef") _charstrings[0] = Decrypt(code, 4330, random);
            else { _names.Add(own); _charstrings.Add(Decrypt(code, 4330, random)); }
            at = after;
        }
    }

    private static int Find(byte[] data, ReadOnlySpan<byte> what, int from) =>
        from >= data.Length ? -1 : data.AsSpan(from).IndexOf(what) is >= 0 and int at ? from + at : -1;

    private static (int Value, int Next)? Number(byte[] data, int at)
    {
        while (at < data.Length && PdfParser.IsWhite(data[at])) at++;
        int start = at, value = 0;
        while (at < data.Length && char.IsAsciiDigit((char)data[at]) && at - start < 8) value = value * 10 + data[at++] - '0';
        return at == start ? null : (value, at);
    }

    private static (byte[] Code, int Next)? Bytes(byte[] data, int at)
    {
        if (Number(data, at) is not var (length, next)) return null;
        while (next < data.Length && PdfParser.IsWhite(data[next])) next++;
        int word = next;
        while (next < data.Length && !PdfParser.IsWhite(data[next])) next++; // RD or -|
        if (next == word || next - word > 8 || next + 1 + length > data.Length) return null;
        return (data[(next + 1)..(next + 1 + length)], next + 1 + length);
    }

    public override int GlyphOfCode(int code) => (uint)code >= 256 ? 0
        : _codes is null ? SimpleEncodings.Standard[code] is { } text ? _named.OfText(text) : 0
        : _codes[code] is { } name ? _named.Of(name) : 0;

    public override int GlyphNamed(string name) => _named.Of(name);
    public override int GlyphOfText(string text) => _named.OfText(text);

    protected override Outline? Read(int glyph)
    {
        if ((uint)glyph >= (uint)_charstrings.Count) return null;
        var run = new Type1Charstring(_subrs);
        if (!run.Draw(_charstrings[glyph])) return null;
        if (run.Accent is not var (side, dx, dy, letter, accent)) return run.Outline;
        var whole = new Outline();
        foreach (var (code, isAccent) in new[] { (letter, false), (accent, true) })
        {
            int part = (uint)code < 256 && SimpleEncodings.Standard[code] is { } text ? _named.OfText(text) : 0;
            var other = new Type1Charstring(_subrs);
            if (part == 0 || !other.Draw(_charstrings[part])) return null;
            whole.Append(other.Outline, isAccent ? new Affine(1, 0, 0, 1, dx - side + run.SideBearing, dy) : Affine.Identity);
        }
        return whole;
    }

    [GeneratedRegex(@"/FontMatrix\s*\[([^\]]{1,200})\]")]
    private static partial Regex Matrix();

    [GeneratedRegex(@"\G/Encoding\s+StandardEncoding\b")]
    private static partial Regex StandardEncoding();

    [GeneratedRegex(@"\bdup\s+(\d{1,3})\s*/([^\s/]+)\s+put\b")]
    private static partial Regex EncodingEntry();
}

/// <summary>Runs one Type 1 charstring and keeps what it draws.</summary>
internal sealed class Type1Charstring(Dictionary<int, byte[]> subrs)
{
    private const int MaxDepth = 10, MaxStack = 64, MostSteps = 200_000;

    private readonly double[] _stack = new double[MaxStack];
    private readonly List<double> _handed = []; // what a call hands over to PostScript, and pop takes back
    private readonly List<(double X, double Y)> _flex = [];
    private int _count, _steps;
    private double _x, _y;
    private bool _open, _inFlex;

    public Outline Outline { get; } = new();
    public double SideBearing { get; private set; }

    /// <summary>For a letter with an accent: the accent's side bearing, its place, and the codes of the two.</summary>
    public (double Side, double Dx, double Dy, int Letter, int Accent)? Accent { get; private set; }

    public bool Draw(byte[] code)
    {
        bool sound = Run(code, 0) is not null;
        if (_open) Outline.Close();
        return sound;
    }

    private bool? Run(byte[] code, int depth)
    {
        if (depth > MaxDepth) return null;
        double[] s = _stack;
        for (int i = 0; i < code.Length;)
        {
            if (++_steps > MostSteps) return null;
            int b = code[i++];
            if (b >= 32)
            {
                int length = b switch { 255 => 4, >= 247 => 1, _ => 0 };
                if (i + length > code.Length || _count == MaxStack) return null;
                s[_count++] = b switch
                {
                    255 => code[i] << 24 | code[i + 1] << 16 | code[i + 2] << 8 | code[i + 3],
                    >= 251 => -(b - 251) * 256 - code[i] - 108,
                    >= 247 => (b - 247) * 256 + code[i] + 108,
                    _ => b - 139,
                };
                i += length;
                continue;
            }
            int needs = b switch { 4 or 6 or 7 or 22 or 10 => 1, 5 or 13 or 21 => 2, 30 or 31 => 4, 8 => 6, _ => 0 };
            if (_count < needs) return null;
            switch (b)
            {
                case 4: Move(0, s[_count - 1]); break;
                case 5: Line(s[0], s[1]); break;
                case 6: Line(s[0], 0); break;
                case 7: Line(0, s[0]); break;
                case 8: Curve(s[0], s[1], s[2], s[3], s[4], s[5]); break;
                case 9: if (_open) Outline.Close(); _open = false; break;
                case 10:
                    if (!subrs.TryGetValue((int)s[--_count], out byte[]? sub)) return null;
                    if (Run(sub, depth + 1) is not false and var outcome) return outcome;
                    continue;
                case 11: return false;
                case 13: SideBearing = _x = s[0]; _y = 0; break;
                case 14: return true;
                case 21: Move(s[_count - 2], s[_count - 1]); break;
                case 22: Move(s[_count - 1], 0); break;
                case 30: Curve(0, s[0], s[1], s[2], s[3], 0); break;
                case 31: Curve(s[0], 0, s[1], s[2], 0, s[3]); break;
                case 12:
                    if (i == code.Length) return null;
                    int op = code[i++];
                    if (op is 12 or 16 or 17)
                    {
                        if (!Hand(op)) return null;
                        continue; // these leave the rest of the stack
                    }
                    if (op == 6 && _count >= 5) { Accent = (s[0], s[1], s[2], (int)s[3], (int)s[4]); return true; }
                    if (op == 7 && _count >= 4) (SideBearing, _x, _y) = (s[0], s[0], s[1]);
                    if (op == 33 && _count >= 2) (_x, _y) = (s[0], s[1]);
                    break;
            }
            _count = 0;
        }
        return false;
    }

    /// <summary>div, callothersubr and pop. The four calls every font has are those for flex and for changing hints.</summary>
    private bool Hand(int op)
    {
        if (op == 12)
        {
            if (_count < 2) return false;
            double d = _stack[--_count];
            _stack[_count - 1] = d == 0 ? 0 : _stack[_count - 1] / d;
            return true;
        }
        if (op == 17)
        {
            if (_count == MaxStack) return false;
            _stack[_count++] = _handed.Count > 0 ? _handed[^1] : 0;
            if (_handed.Count > 0) _handed.RemoveAt(_handed.Count - 1);
            return true;
        }
        if (_count < 2) return false;
        int which = (int)_stack[--_count], n = (int)_stack[--_count];
        if (n < 0 || n > _count) return false;
        double[] given = _stack[(_count - n).._count];
        _count -= n;
        _handed.Clear();
        switch (which)
        {
            case 0 when _inFlex:
                _inFlex = false;
                if (_flex.Count < 7) return false;
                for (int k = 1; k <= 4; k += 3)
                    Outline.CurveTo(_flex[k].X, _flex[k].Y, _flex[k + 1].X, _flex[k + 1].Y, _flex[k + 2].X, _flex[k + 2].Y);
                (_x, _y) = _flex[6];
                _handed.AddRange([_y, _x]);
                break;
            case 1: _inFlex = true; _flex.Clear(); break;
            case 2: if (_inFlex && _flex.Count < 7) _flex.Add((_x, _y)); break;
            case 3: _handed.Add(3); break; // the subroutine that does nothing: hints are not followed
            default: for (int k = given.Length - 1; k >= 0; k--) _handed.Add(given[k]); break;
        }
        return true;
    }

    private void Move(double dx, double dy)
    {
        (_x, _y) = (_x + dx, _y + dy);
        if (_inFlex) return; // the moves inside are the points of the curve
        if (_open) Outline.Close();
        _open = true;
        Outline.MoveTo(_x, _y);
    }

    private void Line(double dx, double dy)
    {
        Begin();
        Outline.LineTo(_x += dx, _y += dy);
    }

    private void Curve(double dx1, double dy1, double dx2, double dy2, double dx3, double dy3)
    {
        Begin();
        double x1 = _x + dx1, y1 = _y + dy1, x2 = x1 + dx2, y2 = y1 + dy2;
        Outline.CurveTo(x1, y1, x2, y2, _x = x2 + dx3, _y = y2 + dy3);
    }

    private void Begin()
    {
        if (_open) return;
        Outline.MoveTo(_x, _y);
        _open = true;
    }
}
