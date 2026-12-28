using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Rendering;

/// <summary>
/// A picture of a page: its decoded samples, made into colours row by row. A picture can have a mask of its own size
/// inside it; one of another size comes apart, in <see cref="Mask"/>.
/// </summary>
internal sealed class RenderImage : PixelSource
{
    private const int MostSide = 1 << 20;

    private readonly byte[] _data;
    private readonly int _width, _height, _bits, _components, _stride;
    private readonly ColorSpace _space;
    private readonly double[] _decode;
    private readonly bool _plainRgb;
    private readonly (byte R, byte G, byte B)[]? _table; // the colours of a picture of one component
    private readonly Dictionary<uint, (byte R, byte G, byte B)> _seen = [];
    private readonly int[]? _hidden;
    private readonly byte[] _samples;
    private readonly Action<long> _charge;
    private long _owed; // the work of colours found since it was last counted
    private RenderImage? _own; // a mask of the same size
    private (byte R, byte G, byte B)? _matte;

    public override int Width => _width;
    public override int Height => _height;

    /// <summary>True for a stencil: the page's colour is painted where the picture is opaque.</summary>
    public bool IsStencil { get; }

    /// <summary>What hides parts of the picture, when it has another number of pixels.</summary>
    public RenderImage? Mask { get; private set; }

    /// <summary>True when the data ends before the picture's last row, as that of a damaged scan does.</summary>
    public bool IsCut => (long)(_height - 1) * _stride >= _data.Length || (Mask?.IsCut ?? false);

    /// <summary>What the decoded samples take in memory.</summary>
    public long Size => _data.Length + (_own?._data.Length ?? 0) + (Mask?._data.Length ?? 0);

    private bool IsMask { get; init; }

    private RenderImage(byte[] data, int width, int height, int bits, ColorSpace space, double[] decode, bool stencil, int[]? hidden, Action<long> charge)
    {
        (_data, _width, _height, _bits, _space, _decode, IsStencil, _hidden, _charge) = (data, width, height, bits, space, decode, stencil, hidden, charge);
        _components = space.Components;
        _stride = checked((int)(((long)width * bits * _components + 7) / 8));
        _samples = new byte[width * _components];
        _plainRgb = space == ColorSpace.Rgb && decode is [0, 1, 0, 1, 0, 1];
        if (_components != 1) return;
        int most = (1 << Math.Min(bits, 8)) - 1;
        _table = new (byte, byte, byte)[most + 1];
        charge((most + 1) * space.Cost);
        for (int i = 0; i <= most; i++) _table[i] = space.ToRgb([decode[0] + (decode[1] - decode[0]) * i / most]);
    }

    /// <summary>Reads a picture. Throws <see cref="NotSupportedException"/> or <see cref="InvalidDataException"/> with the reason when it cannot be drawn.</summary>
    /// <param name="spaces">The colour spaces of the page, with its file.</param>
    /// <param name="image">The picture; an inline one with its keys written out.</param>
    /// <param name="resources">Where the names of colour spaces are looked up.</param>
    public static RenderImage Read(ColorSpaces spaces, PdfStream image, PdfDict? resources) => Read(spaces, image, resources, false);

    private static RenderImage Read(ColorSpaces spaces, PdfStream image, PdfDict? resources, bool isMask)
    {
        PdfReader reader = spaces.Reader;
        int Int(string key) => reader.Resolve(image.Get(key)) is PdfNumber n ? n.IntValue : 0;
        int width = Int("Width"), height = Int("Height"), bits = Int("BitsPerComponent");
        if (width is < 1 or > MostSide || height is < 1 or > MostSide) throw new InvalidDataException("A picture does not give its size.");
        bool stencil = reader.Resolve(image.Get("ImageMask")) is PdfBool { Value: true };
        ColorSpace? space = stencil ? ColorSpace.Gray : spaces.Read(image.Get("ColorSpace"), resources);
        byte[] data = reader.Decode(image);
        if (stencil) bits = 1;
        else if (bits == 0 || IsJpeg(reader, image)) bits = 8;
        if (bits is not (1 or 2 or 4 or 8 or 16)) throw new InvalidDataException("A picture gives a number of bits that no picture has.");
        long pixels = (long)width * height;
        // A JPEG knows its own number of colours, which some files give wrong.
        if (bits == 8 && (space is null || space.Components * pixels != data.Length))
            space = data.Length == pixels ? space is { Components: 1 } ? space : ColorSpace.Gray : data.Length == 3 * pixels ? ColorSpace.Rgb : data.Length == 4 * pixels ? ColorSpace.Cmyk : space;
        if (space is null or { Under: not null }) throw new NotSupportedException("A picture's colour space is not known.");
        double[] usual = space.Decode(bits);
        double[] decode = PdfFunction.Numbers(reader, image.Get("Decode")) is { } own && own.Length == usual.Length ? own : usual;
        int[]? hidden = !stencil && PdfFunction.Numbers(reader, image.Get("Mask")) is { } range && range.Length == 2 * space.Components ? [.. range.Select(v => (int)v)] : null;
        var result = new RenderImage(data, width, height, bits, space, decode, stencil, hidden, spaces.Charge) { IsMask = isMask };
        if (!stencil && !isMask) result.ReadMask(spaces, image);
        return result;
    }

    private void ReadMask(ColorSpaces spaces, PdfStream image)
    {
        PdfReader reader = spaces.Reader;
        RenderImage? mask = null;
        if (reader.Resolve(image.Get("SMask")) is PdfStream soft)
        {
            mask = Read(spaces, soft, null, true);
            if (PdfFunction.Numbers(reader, soft.Get("Matte")) is { } matte && matte.Length == _components) _matte = _space.ToRgb(matte);
        }
        else if (reader.Resolve(image.Get("Mask")) is PdfStream stencil) mask = Read(spaces, stencil, null, true);
        if (mask is null) return;
        if (mask._width == _width && mask._height == _height) _own = mask;
        else Mask = mask;
    }

    private static bool IsJpeg(PdfReader reader, PdfStream image) =>
        reader.Resolve(image.Get("Filter")) switch { PdfArray { Items.Count: > 0 } a => reader.Resolve(a.Items[^1]), var one => one } is PdfName { Decoded: "DCTDecode" or "DCT" };

    /// <summary>The samples of a row, one byte each: the first eight bits of larger ones.</summary>
    private void Samples(int y)
    {
        long start = (long)y * _stride;
        int have = (int)Math.Clamp(_data.Length - start, 0, _stride);
        // Rows a damaged file lacks are as if their samples were zero.
        ReadOnlySpan<byte> row = have > 0 ? _data.AsSpan((int)start, have) : default;
        Array.Clear(_samples);
        if (_bits == 8) { row.CopyTo(_samples); return; }
        if (_bits == 16)
        {
            for (int i = 0; 2 * i < row.Length; i++) _samples[i] = row[2 * i];
            return;
        }
        int mask = (1 << _bits) - 1;
        for (int i = 0; i < _samples.Length; i++)
        {
            int bit = i * _bits;
            if (bit >> 3 >= row.Length) break;
            _samples[i] = (byte)(row[bit >> 3] >> 8 - _bits - (bit & 7) & mask);
        }
    }

    public override void Row(int y, Span<byte> pixels)
    {
        // A row the data does not have is left empty: zeros would be black, a bar across a fax that lost its end.
        if ((long)y * _stride >= _data.Length)
        {
            pixels[..(_width * 4)].Clear();
            return;
        }
        Samples(y);
        if (IsStencil || IsMask)
        {
            for (int x = 0, p = 0; x < _width; x++, p += 4)
            {
                int share = _table is not null ? _table[_samples[x]].R : Color(x * _components).R;
                if (IsStencil) share = 255 - share; // a stencil paints where its samples are black
                pixels[p] = pixels[p + 1] = pixels[p + 2] = pixels[p + 3] = (byte)share;
            }
            return;
        }
        for (int x = 0, p = 0, s = 0; x < _width; x++, p += 4, s += _components)
        {
            var (r, g, b) = _table is not null ? _table[_samples[s]] : _plainRgb ? (_samples[s], _samples[s + 1], _samples[s + 2]) : Color(s);
            (pixels[p], pixels[p + 1], pixels[p + 2], pixels[p + 3]) = (r, g, b, 255);
        }
        if (_hidden is not null)
            for (int x = 0; x < _width; x++)
            {
                bool all = true;
                for (int k = 0; k < _components && all; k++)
                {
                    int v = _samples[x * _components + k], shift = _bits == 16 ? 8 : 0;
                    all = v >= _hidden[2 * k] >> shift && v <= _hidden[2 * k + 1] >> shift;
                }
                if (all) pixels.Slice(4 * x, 4).Clear();
            }
        if (_own is not null) Hide(y, pixels);
        if (_owed == 0) return;
        _charge(_owed);
        _owed = 0;
    }

    /// <summary>Multiplies a row by its mask.</summary>
    private void Hide(int y, Span<byte> pixels)
    {
        var shares = new byte[_width * 4];
        _own!.Row(y, shares);
        for (int p = 0; p < shares.Length; p += 4)
        {
            int a = shares[p + 3];
            if (_matte is var (r, g, b))
            {
                // The colours are mixed with the matte already, which is taken out: what is left is multiplied by the opacity.
                pixels[p] = (byte)Math.Clamp(pixels[p] - Pixels.Times(r, 255 - a), 0, a);
                pixels[p + 1] = (byte)Math.Clamp(pixels[p + 1] - Pixels.Times(g, 255 - a), 0, a);
                pixels[p + 2] = (byte)Math.Clamp(pixels[p + 2] - Pixels.Times(b, 255 - a), 0, a);
            }
            else for (int k = 0; k < 3; k++) pixels[p + k] = (byte)Pixels.Times(pixels[p + k], a);
            pixels[p + 3] = (byte)Pixels.Times(pixels[p + 3], a);
        }
    }

    private (byte R, byte G, byte B) Color(int at)
    {
        uint key = 0;
        if (_components <= 4)
        {
            for (int k = 0; k < _components; k++) key = key << 8 | _samples[at + k];
            if (_seen.TryGetValue(key, out var known)) return known;
        }
        Span<double> c = stackalloc double[_components];
        double most = (1 << Math.Min(_bits, 8)) - 1;
        for (int k = 0; k < _components; k++) c[k] = _decode[2 * k] + (_decode[2 * k + 1] - _decode[2 * k]) * _samples[at + k] / most;
        _owed += _space.Cost;
        var color = _space.ToRgb(c);
        if (_components <= 4 && _seen.Count < 1 << 18) _seen[key] = color;
        return color;
    }
}
