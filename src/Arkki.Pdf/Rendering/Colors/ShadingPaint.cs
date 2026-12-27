using Arkki.Pdf.Reading;
using Arkki.Pdf.Redaction;

namespace Arkki.Pdf.Rendering;

/// <summary>Colours that change over the page along a line, between two circles or by a function of the place (shading types 1 to 3).</summary>
internal sealed class ShadingPaint : Paint
{
    private const int Steps = 1024;

    private readonly Affine _toShading;
    private readonly int _type;
    private readonly double[] _at = [], _domain = [0, 1];
    private readonly bool _before, _after;
    private readonly (byte R, byte G, byte B)[] _colors = [];
    private readonly (byte R, byte G, byte B)? _background;
    private readonly Func<double, double, (byte R, byte G, byte B)>? _function;
    private readonly Action<long> _charge;
    private readonly long _forPixel; // what the function of a pixel's place takes

    private ShadingPaint(PdfReader reader, PdfDict dict, int type, ColorSpace space, PdfFunction function, double[] at, Affine toShading, (byte, byte, byte)? background, Action<long> charge)
    {
        (_type, _toShading, _background, _at, _charge) = (type, toShading, background, at, charge);
        double[]? domain = PdfFunction.Numbers(reader, dict.Get("Domain"));
        if (type == 1)
        {
            _domain = domain is { Length: 4 } ? domain : [0, 1, 0, 1];
            _forPixel = function.Cost + space.Cost;
            _function = (x, y) =>
            {
                Span<double> c = stackalloc double[Math.Max(space.Components, 1)];
                function.Evaluate([x, y], c);
                return space.ToRgb(c);
            };
            return;
        }
        if (domain is { Length: 2 }) _domain = domain;
        if (reader.Resolve(dict.Get("Extend")) is PdfArray { Items.Count: 2 } extend)
            (_before, _after) = (reader.Resolve(extend.Items[0]) is PdfBool { Value: true }, reader.Resolve(extend.Items[1]) is PdfBool { Value: true });
        _colors = Table(space, function, _domain, charge);
    }

    /// <summary>The colours of a function's values from one end of its domain to the other.</summary>
    public static (byte R, byte G, byte B)[] Table(ColorSpace space, PdfFunction function, double[] domain, Action<long> charge)
    {
        charge((Steps + 1) * (function.Cost + space.Cost));
        var colors = new (byte, byte, byte)[Steps + 1];
        Span<double> c = stackalloc double[Math.Max(space.Components, 1)];
        for (int i = 0; i <= Steps; i++)
        {
            function.Evaluate([domain[0] + (domain[1] - domain[0]) * i / Steps], c);
            colors[i] = space.ToRgb(c);
        }
        return colors;
    }

    /// <summary>Reads a shading of these types; null when it cannot be read.</summary>
    /// <param name="reader">The file.</param>
    /// <param name="dict">The shading.</param>
    /// <param name="type">Its type, 1 to 3.</param>
    /// <param name="space">Its colour space.</param>
    /// <param name="toPixels">Takes the shading's space to pixels.</param>
    /// <param name="background">The colour where the shading has none.</param>
    /// <param name="charge">Counts the work of the shading's function.</param>
    public static ShadingPaint? Read(PdfReader reader, PdfDict dict, int type, ColorSpace space, Affine toPixels, (byte, byte, byte)? background, Action<long> charge)
    {
        if (PdfFunction.Read(reader, dict.Get("Function"), charge) is not { } function || function.Inputs != (type == 1 ? 2 : 1)) return null;
        if (type == 1 && PdfFunction.Numbers(reader, dict.Get("Matrix")) is { Length: 6 } m) toPixels = new Affine(m[0], m[1], m[2], m[3], m[4], m[5]).Then(toPixels);
        double[] at = PdfFunction.Numbers(reader, dict.Get("Coords")) ?? [];
        if (type == 2 && at.Length != 4 || type == 3 && (at.Length != 6 || at[2] < 0 || at[5] < 0)) return null;
        return Geom.TryInvert(toPixels, out Affine back) ? new(reader, dict, type, space, function, at, back, background, charge) : null;
    }

    public override void Row(int x, int y, Span<byte> pixels)
    {
        if (_forPixel > 0) _charge(pixels.Length / 4 * _forPixel);
        for (int i = 0; i < pixels.Length / 4; i++)
        {
            Pt p = _toShading.Apply(x + i + 0.5, y + 0.5);
            var color = At(p.X, p.Y) ?? _background;
            Span<byte> to = pixels.Slice(i * 4, 4);
            if (color is var (r, g, b)) (to[0], to[1], to[2], to[3]) = (r, g, b, 255);
            else to.Clear();
        }
    }

    private (byte R, byte G, byte B)? At(double x, double y)
    {
        if (_type == 1) return x >= _domain[0] && x <= _domain[1] && y >= _domain[2] && y <= _domain[3] ? _function!(x, y) : null;
        double? place = _type == 2 ? Along(x, y) : Between(x, y);
        return place is not { } t || (t < 0 && !_before) || (t > 1 && !_after) ? null : _colors[(int)(Math.Clamp(t, 0, 1) * Steps + 0.5)];
    }

    private double? Along(double x, double y)
    {
        double dx = _at[2] - _at[0], dy = _at[3] - _at[1], length = dx * dx + dy * dy;
        return length > 0 ? ((x - _at[0]) * dx + (y - _at[1]) * dy) / length : null;
    }

    /// <summary>The last of the circles between the two, and beyond them where they go on, that passes the point.</summary>
    private double? Between(double x, double y)
    {
        double r0 = _at[2], cx = _at[3] - _at[0], cy = _at[4] - _at[1], dr = _at[5] - r0, px = x - _at[0], py = y - _at[1];
        double a = cx * cx + cy * cy - dr * dr, b = px * cx + py * cy + r0 * dr, c = px * px + py * py - r0 * r0;
        bool Shows(double t) => r0 + t * dr >= 0 && (t >= 0 || _before) && (t <= 1 || _after);
        if (Math.Abs(a) < 1e-12)
        {
            if (b == 0) return null;
            double only = c / (2 * b);
            return Shows(only) ? only : null;
        }
        double root = b * b - a * c;
        if (root < 0) return null;
        root = Math.Sqrt(root);
        double t0 = (b + root) / a, t1 = (b - root) / a;
        if (t0 < t1) (t0, t1) = (t1, t0);
        return Shows(t0) ? t0 : Shows(t1) ? t1 : null;
    }
}
