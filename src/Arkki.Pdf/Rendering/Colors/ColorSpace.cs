using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Rendering;

/// <summary>
/// A colour space (ISO 32000-1, 8.6), as far as a screen needs: how many numbers make a colour, and what colour they are in
/// sRGB. An ICC profile is taken for the space its number of components suggests, which for the profiles of ordinary
/// files is what it describes; the inks of print are mixed as they look on coated paper.
/// </summary>
internal abstract class ColorSpace
{
    private const int MostDepth = 6;

    /// <summary>About how many steps finding one colour takes: who does it for every pixel counts them as work.</summary>
    public virtual long Cost => 1;

    public static readonly ColorSpace Gray = new GraySpace(), Rgb = new RgbSpace(), Cmyk = new CmykSpace();

    public abstract int Components { get; }
    public abstract (byte R, byte G, byte B) ToRgb(ReadOnlySpan<double> c);

    /// <summary>The colour a space starts with.</summary>
    public virtual double[] Initial => new double[Components];

    /// <summary>The numbers that the samples 0 and the largest of an image stand for, for each component.</summary>
    public virtual double[] Decode(int bits) => [.. Enumerable.Range(0, Components).SelectMany(_ => (double[])[0, 1])];

    /// <summary>The space under a pattern without colours of its own; null for a space that is no pattern's.</summary>
    public virtual ColorSpace? Under => null;

    /// <summary>Reads a space by its name or array; null when it is not one that is known.</summary>
    /// <param name="spaces">The spaces of the page read so far, with its file.</param>
    /// <param name="value">The space.</param>
    /// <param name="resources">The resources of the content, where names are looked up.</param>
    /// <param name="depth">How many spaces this one is inside.</param>
    public static ColorSpace? Read(ColorSpaces spaces, PdfValue? value, PdfDict? resources, int depth = 0)
    {
        PdfReader reader = spaces.Reader;
        value = reader.Resolve(value);
        if (depth > MostDepth) return null;
        if (value is PdfName name)
        {
            switch (name.Decoded)
            {
                case "DeviceGray" or "CalGray" or "G": return Gray;
                case "DeviceRGB" or "CalRGB" or "RGB": return Rgb;
                case "DeviceCMYK" or "CMYK": return Cmyk;
                case "Pattern": return new PatternSpace(null);
            }
            spaces.Named++;
            return (reader.Resolve(resources?.Get("ColorSpace")) as PdfDict)?.Get(name.Encoded) is { } named ? Read(spaces, named, null, depth + 1) : null;
        }
        if (value is not PdfArray { Items.Count: > 0 } a || reader.Resolve(a.Items[0]) is not PdfName kind) return null;
        if (spaces.Known.TryGetValue(a, out ColorSpace? known)) return known;
        int namesBefore = spaces.Named;
        ColorSpace? space = Read(spaces, a, kind.Decoded, resources, depth);
        // Not kept: a space that was too deep inside others here, which can be read where it stands alone, and one with a
        // name inside it, which another form's resources can give another meaning.
        if ((space is not null || depth == 0) && namesBefore == spaces.Named) spaces.Known[a] = space;
        return space;
    }

    private static ColorSpace? Read(ColorSpaces spaces, PdfArray a, string kind, PdfDict? resources, int depth)
    {
        PdfReader reader = spaces.Reader;
        PdfValue? Item(int i) => i < a.Items.Count ? reader.Resolve(a.Items[i]) : null;
        switch (kind)
        {
            case "ICCBased":
                if (Item(1) is not PdfDict icc) return null;
                return reader.Resolve(icc.Get("N")) is PdfNumber n && n.IntValue is 1 or 3 or 4
                    ? reader.Resolve(icc.Get("Alternate")) is PdfArray lab && Read(spaces, lab, resources, depth + 1) is LabSpace space ? space
                        : ((PdfNumber)reader.Resolve(icc.Get("N"))!).IntValue switch { 1 => Gray, 3 => Rgb, _ => Cmyk }
                    : null;
            case "Lab":
                var dict = Item(1) as PdfDict;
                return new LabSpace(PdfFunction.Numbers(reader, dict?.Get("WhitePoint")) is { Length: 3 } white ? white : [0.9642, 1, 0.8249],
                    PdfFunction.Numbers(reader, dict?.Get("Range")) is { Length: 4 } range ? range : [-100, 100, -100, 100]);
            case "Indexed" or "I":
                if (Read(spaces, Item(1), resources, depth + 1) is not { Under: null } @base || Item(2) is not PdfNumber most) return null;
                byte[]? table = Item(3) switch { PdfString s => s.Bytes, PdfStream s => Table(reader, s), _ => null };
                if (table is null || most.IntValue is < 0 or > 255) return null;
                spaces.Charge((most.IntValue + 1) * @base.Cost);
                return new IndexedSpace(@base, table, most.IntValue);
            case "Separation" or "DeviceN":
                int count = kind == "Separation" ? 1 : (Item(1) as PdfArray)?.Items.Count ?? 0;
                if (count is < 1 or > 32 || Read(spaces, Item(2), resources, depth + 1) is not { Under: null } alternate || PdfFunction.Read(reader, Item(3), spaces.Charge) is not { } tint) return null;
                bool none = kind == "Separation" && Item(1) is PdfName { Decoded: "None" };
                return new TintSpace(count, alternate, tint) { IsNone = none };
            case "Pattern": return new PatternSpace(a.Items.Count > 1 ? Read(spaces, Item(1), resources, depth + 1) : null);
            default: return a.Items.Count is 1 or 2 ? Read(spaces, a.Items[0], resources, depth + 1) : null; // [/DeviceRGB], [/CalRGB <<...>>]
        }
    }

    private static byte[]? Table(PdfReader reader, PdfStream s)
    {
        try { return reader.Decode(s); }
        catch (Exception e) when (e is NotSupportedException or InvalidDataException && !ReaderLimit.IsLimit(e)) { return null; }
    }

    private sealed class GraySpace : ColorSpace
    {
        public override int Components => 1;
        public override (byte R, byte G, byte B) ToRgb(ReadOnlySpan<double> c) => Pixels.FromUnit(c[0]) is var v ? (v, v, v) : default;
    }

    private sealed class RgbSpace : ColorSpace
    {
        public override int Components => 3;
        public override (byte R, byte G, byte B) ToRgb(ReadOnlySpan<double> c) => (Pixels.FromUnit(c[0]), Pixels.FromUnit(c[1]), Pixels.FromUnit(c[2]));
    }

    private sealed class CmykSpace : ColorSpace
    {
        // What paper shows where each of the sixteen meetings of four full inks is printed, in the order of the bits
        // cyan, magenta, yellow, black; a part of an ink shows as that part of each.
        private static readonly double[] Inks =
        [
            255, 255, 255, 0, 174, 239, 236, 0, 140, 46, 49, 146, 255, 242, 0, 0, 166, 81, 237, 28, 36, 54, 53, 52,
            35, 31, 32, 0, 15, 25, 34, 0, 8, 0, 0, 8, 30, 27, 0, 0, 16, 4, 33, 0, 0, 0, 0, 0,
        ];

        public override int Components => 4;
        public override double[] Initial => [0, 0, 0, 1];

        public override (byte R, byte G, byte B) ToRgb(ReadOnlySpan<double> c)
        {
            static double Unit(double v) => !(v > 0) ? 0 : v > 1 ? 1 : v;
            double cyan = Unit(c[0]), magenta = Unit(c[1]), yellow = Unit(c[2]), black = Unit(c[3]), r = 0, g = 0, b = 0;
            for (int i = 0; i < 16; i++)
            {
                double w = ((i & 1) != 0 ? cyan : 1 - cyan) * ((i & 2) != 0 ? magenta : 1 - magenta) * ((i & 4) != 0 ? yellow : 1 - yellow) * ((i & 8) != 0 ? black : 1 - black);
                if (w == 0) continue;
                r += w * Inks[3 * i]; g += w * Inks[3 * i + 1]; b += w * Inks[3 * i + 2];
            }
            return ((byte)(r + 0.5), (byte)(g + 0.5), (byte)(b + 0.5));
        }
    }

    private sealed class LabSpace(double[] white, double[] range) : ColorSpace
    {
        public override int Components => 3;
        public override double[] Decode(int bits) => [0, 100, .. range];

        public override (byte R, byte G, byte B) ToRgb(ReadOnlySpan<double> c)
        {
            double m = (c[0] + 16) / 116, l = m + c[1] / 500, n = m - c[2] / 200;
            static double G(double t) => t >= 6.0 / 29 ? t * t * t : 108.0 / 841 * (t - 4.0 / 29);
            // From the white of the space to that of sRGB, by scaling each of the three.
            double x = G(l) * (white[0] > 0 ? 0.9505 : 0), y = G(m), z = G(n) * (white[2] > 0 ? 1.089 : 0);
            static byte Byte(double v) => Pixels.FromUnit(v <= 0.0031308 ? 12.92 * v : (float)(1.055 * Math.Pow(v, 1 / 2.4) - 0.055));
            return (Byte(3.2406 * x - 1.5372 * y - 0.4986 * z), Byte(-0.9689 * x + 1.8758 * y + 0.0415 * z), Byte(0.0557 * x - 0.2040 * y + 1.0570 * z));
        }
    }

    private sealed class IndexedSpace : ColorSpace
    {
        private readonly (byte, byte, byte)[] _colors;

        public IndexedSpace(ColorSpace under, byte[] table, int most)
        {
            _colors = new (byte, byte, byte)[most + 1];
            int n = under.Components;
            double[] decode = under.Decode(8), c = new double[n];
            for (int i = 0; i <= most; i++)
            {
                for (int k = 0; k < n; k++)
                    c[k] = decode[2 * k] + (i * n + k < table.Length ? table[i * n + k] / 255.0 : 0) * (decode[2 * k + 1] - decode[2 * k]);
                _colors[i] = under.ToRgb(c);
            }
        }

        public override int Components => 1;
        public override double[] Decode(int bits) => [0, (1 << bits) - 1];
        public override (byte R, byte G, byte B) ToRgb(ReadOnlySpan<double> c) => _colors[(int)Math.Clamp(c[0], 0, _colors.Length - 1)];
    }

    internal sealed class TintSpace(int count, ColorSpace alternate, PdfFunction tint) : ColorSpace
    {
        /// <summary>The ink named None leaves no mark.</summary>
        public bool IsNone { get; init; }

        public override int Components => count;
        public override long Cost => tint.Cost + alternate.Cost;
        public override double[] Initial => [.. Enumerable.Repeat(1.0, count)];

        public override (byte R, byte G, byte B) ToRgb(ReadOnlySpan<double> c)
        {
            Span<double> other = stackalloc double[Math.Max(alternate.Components, 1)];
            tint.Evaluate(c, other);
            return alternate.ToRgb(other);
        }
    }

    private sealed class PatternSpace(ColorSpace? under) : ColorSpace
    {
        public override int Components => under?.Components ?? 0;
        public override long Cost => under?.Cost ?? 1;
        public override ColorSpace? Under => under ?? Gray;
        public override (byte R, byte G, byte B) ToRgb(ReadOnlySpan<double> c) => under?.ToRgb(c) ?? default;
    }
}

/// <summary>
/// The colour spaces of one page: each is read once, however often the page names it, and the work of reading is counted.
/// </summary>
/// <param name="reader">The file.</param>
/// <param name="charge">Counts work.</param>
internal sealed class ColorSpaces(PdfReader reader, Action<long> charge)
{
    public PdfReader Reader => reader;
    public Action<long> Charge => charge;

    /// <summary>The spaces read, by the array that describes them; null for one that is not known.</summary>
    public Dictionary<PdfArray, ColorSpace?> Known { get; } = new(ReferenceEqualityComparer.Instance);

    /// <summary>How many times a name was looked up in resources.</summary>
    public int Named { get; set; }

    /// <summary>Reads a space by its name or array; null when it is not one that is known.</summary>
    public ColorSpace? Read(PdfValue? value, PdfDict? resources) => ColorSpace.Read(this, value, resources);
}
