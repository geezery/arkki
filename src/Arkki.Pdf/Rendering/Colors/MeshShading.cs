using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Rendering;

/// <summary>
/// Colours given at the corners of triangles or of curved patches (shading types 4 to 7). The mesh is drawn to a surface as
/// triangles, a patch as a grid of them, and the surface is what is painted with.
/// </summary>
internal sealed class MeshShading
{
    private const int Grid = 12, MostCorners = 2_000_000;

    private readonly record struct Corner(double X, double Y, double[] Color);

    private readonly byte[] _data;
    private readonly double[] _decode;
    private readonly int _coordinateBits, _componentBits, _flagBits, _components;
    private readonly Affine _toPixels;
    private readonly Func<double[], (byte R, byte G, byte B)> _color;
    private readonly Surface _surface;
    private readonly Action<long> _charge;
    private readonly long _forPixel;
    private long _bit;
    private int _corners;

    private MeshShading(byte[] data, double[] decode, int coordinateBits, int componentBits, int flagBits, Affine toPixels, Func<double[], (byte, byte, byte)> color, long forPixel, PixelBox box, Action<long> charge)
    {
        _forPixel = forPixel;
        (_data, _decode, _coordinateBits, _componentBits, _flagBits, _components) = (data, decode, coordinateBits, componentBits, flagBits, decode.Length / 2 - 2);
        (_toPixels, _color, _surface, _charge) = (toPixels, color, new Surface(box), charge);
    }

    /// <summary>Draws the mesh to a surface; null when it cannot be read.</summary>
    /// <param name="reader">The file.</param>
    /// <param name="stream">The shading.</param>
    /// <param name="type">Its type, 4 to 7.</param>
    /// <param name="space">Its colour space.</param>
    /// <param name="toPixels">Takes the shading's space to pixels.</param>
    /// <param name="box">The pixels that are needed.</param>
    /// <param name="charge">Counts the pixels looked at.</param>
    public static Surface? Draw(PdfReader reader, PdfStream stream, int type, ColorSpace space, Affine toPixels, PixelBox box, Action<long> charge)
    {
        int Int(string key) => reader.Resolve(stream.Get(key)) is PdfNumber n ? n.IntValue : 0;
        int coordinates = Int("BitsPerCoordinate"), components = Int("BitsPerComponent"), flags = type == 5 ? 0 : Int("BitsPerFlag");
        if (coordinates is not (1 or 2 or 4 or 8 or 12 or 16 or 24 or 32) || components is not (1 or 2 or 4 or 8 or 12 or 16) || type != 5 && flags is not (2 or 4 or 8)) return null;
        PdfFunction? function = stream.Get("Function") is null ? null : PdfFunction.Read(reader, stream.Get("Function"), charge);
        if (function is null && stream.Get("Function") is not null || function is { Inputs: not 1 }) return null;
        if (PdfFunction.Numbers(reader, stream.Get("Decode")) is not { } decode || decode.Length != 4 + 2 * (function is null ? space.Components : 1)) return null;
        Func<double[], (byte, byte, byte)> color = c => space.ToRgb(c);
        if (function is not null)
        {
            double low = decode[4], high = decode[5];
            var table = ShadingPaint.Table(space, function, [low, high], charge);
            color = c => table[(int)(Math.Clamp(high > low ? (c[0] - low) / (high - low) : 0, 0, 1) * (table.Length - 1) + 0.5)];
        }
        byte[] data;
        try { data = reader.Decode(stream); }
        catch (Exception e) when (e is NotSupportedException or InvalidDataException && !ReaderLimit.IsLimit(e)) { return null; }
        var mesh = new MeshShading(data, decode, coordinates, components, flags, toPixels, color, function is null ? space.Cost : 1, box, charge);
        if (type == 4) mesh.Free();
        else if (type == 5) mesh.Rows(Int("VerticesPerRow"));
        else mesh.Patches(type == 7);
        return mesh._surface;
    }

    private bool HasMore(int bits) => _bit + bits <= _data.Length * 8L && ++_corners <= MostCorners;

    private double Read(int bits, double low, double high)
    {
        ulong v = 0;
        for (int left = bits; left > 0;)
        {
            int free = 8 - (int)(_bit & 7), take = Math.Min(free, left);
            int b = _bit >> 3 < _data.Length ? _data[_bit >> 3] : 0;
            v = v << take | (uint)(b >> free - take & (1 << take) - 1);
            _bit += take; left -= take;
        }
        return low + v * (high - low) / ((1UL << bits) - 1);
    }

    private (double X, double Y) Place()
    {
        double x = Read(_coordinateBits, _decode[0], _decode[1]), y = Read(_coordinateBits, _decode[2], _decode[3]);
        return (_toPixels.A * x + _toPixels.C * y + _toPixels.E, _toPixels.B * x + _toPixels.D * y + _toPixels.F);
    }

    private double[] Color()
    {
        var c = new double[_components];
        for (int i = 0; i < c.Length; i++) c[i] = Read(_componentBits, _decode[4 + 2 * i], _decode[5 + 2 * i]);
        return c;
    }

    private Corner Vertex()
    {
        var (x, y) = Place();
        var corner = new Corner(x, y, Color());
        _bit = (_bit + 7) & ~7L;
        return corner;
    }

    private int VertexBits => 2 * _coordinateBits + _components * _componentBits;

    private void Free()
    {
        Corner a = default, b = default, c = default;
        int have = 0;
        while (HasMore(_flagBits + VertexBits))
        {
            int flag = (int)Read(_flagBits, 0, (1 << _flagBits) - 1) & 3;
            Corner next = Vertex();
            if (have < 3)
            {
                (a, b, c) = (b, c, next);
                if (++have == 3) Triangle(a, b, c);
                continue;
            }
            if (flag == 0) { (c, have) = (next, 1); continue; }
            (a, b, c) = (flag == 1 ? b : a, c, next);
            Triangle(a, b, c);
        }
    }

    private void Rows(int width)
    {
        if (width is < 2 or > 1 << 16) return;
        Corner[]? above = null;
        while (HasMore(VertexBits))
        {
            var row = new Corner[width];
            for (int i = 0; i < width; i++)
            {
                if (!HasMore(VertexBits)) return;
                row[i] = Vertex();
            }
            for (int i = 1; above is not null && i < width; i++)
            {
                Triangle(above[i - 1], above[i], row[i - 1]);
                Triangle(above[i], row[i], row[i - 1]);
            }
            above = row;
        }
    }

    // Where each point of the stream lies in the 4 by 4 net of a patch: around the edge, then the four inside.
    private static readonly (int Row, int Column)[] Order = [(0, 0), (0, 1), (0, 2), (0, 3), (1, 3), (2, 3), (3, 3), (3, 2), (3, 1), (3, 0), (2, 0), (1, 0), (1, 1), (1, 2), (2, 2), (2, 1)];

    private void Patches(bool tensor)
    {
        var net = new (double X, double Y)[4, 4];
        var colors = new double[4][];
        bool first = true;
        int all = tensor ? 16 : 12;
        while (HasMore(_flagBits))
        {
            int flag = (int)Read(_flagBits, 0, (1 << _flagBits) - 1) & 3, from = 0;
            if (flag != 0)
            {
                if (first) return;
                // One edge of the patch before is an edge of this one.
                var edge = new (double X, double Y)[4];
                for (int i = 0; i < 4; i++) { var (r, c) = Order[(3 * flag + i) % 12]; edge[i] = net[r, c]; }
                (double[] p, double[] q) = (colors[flag], colors[(flag + 1) % 4]);
                for (int i = 0; i < 4; i++) net[0, i] = edge[i];
                (colors[0], colors[1]) = (p, q);
                from = 4;
            }
            if (_bit + (all - from) * 2L * _coordinateBits > _data.Length * 8L) return;
            for (int i = from; i < all; i++) { var (r, c) = Order[i]; net[r, c] = Place(); }
            for (int i = flag == 0 ? 0 : 2; i < 4; i++) colors[i] = Color();
            _bit = (_bit + 7) & ~7L;
            first = false;
            if (!tensor) Inside(net);
            Patch(net, colors);
        }
    }

    /// <summary>The four inner points of a patch that gives only its edge (ISO 32000-1, 8.7.4.5.8).</summary>
    private static void Inside((double X, double Y)[,] p)
    {
        double Of(Func<(double X, double Y), double> f, int r, int c)
        {
            int r0 = r == 1 ? 0 : 3, r3 = 3 - r0, c0 = c == 1 ? 0 : 3, c3 = 3 - c0;
            return (-4 * f(p[r0, c0]) + 6 * (f(p[r0, c]) + f(p[r, c0])) - 2 * (f(p[r0, c3]) + f(p[r3, c0])) + 3 * (f(p[r3, c]) + f(p[r, c3])) - f(p[r3, c3])) / 9;
        }
        foreach (var (r, c) in new[] { (1, 1), (1, 2), (2, 1), (2, 2) }) p[r, c] = (Of(v => v.X, r, c), Of(v => v.Y, r, c));
    }

    private void Patch((double X, double Y)[,] net, double[][] colors)
    {
        var grid = new Corner[Grid + 1, Grid + 1];
        Span<double> u = stackalloc double[4], v = stackalloc double[4];
        for (int i = 0; i <= Grid; i++)
        {
            double s = (double)i / Grid;
            Weights(s, u);
            for (int k = 0; k <= Grid; k++)
            {
                double t = (double)k / Grid, x = 0, y = 0;
                Weights(t, v);
                for (int r = 0; r < 4; r++)
                    for (int c = 0; c < 4; c++) { x += u[r] * v[c] * net[r, c].X; y += u[r] * v[c] * net[r, c].Y; }
                var color = new double[_components];
                // The colours stand at the corners in the order of the edge.
                for (int n = 0; n < color.Length; n++) color[n] = (1 - s) * ((1 - t) * colors[0][n] + t * colors[1][n]) + s * ((1 - t) * colors[3][n] + t * colors[2][n]);
                grid[i, k] = new(x, y, color);
            }
        }
        for (int i = 0; i < Grid; i++)
            for (int k = 0; k < Grid; k++)
            {
                Triangle(grid[i, k], grid[i, k + 1], grid[i + 1, k]);
                Triangle(grid[i, k + 1], grid[i + 1, k + 1], grid[i + 1, k]);
            }

        static void Weights(double t, Span<double> w)
        {
            double s = 1 - t;
            (w[0], w[1], w[2], w[3]) = (s * s * s, 3 * s * s * t, 3 * s * t * t, t * t * t);
        }
    }

    private void Triangle(Corner a, Corner b, Corner c)
    {
        PixelBox box = PixelBox.Around([(a.X, a.Y), (b.X, b.Y), (c.X, c.Y)]).Intersect(_surface.Box);
        _charge(box.Area * _forPixel + 16);
        double area = (b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y);
        if (box.IsEmpty || !(Math.Abs(area) > 1e-9) || !double.IsFinite(area)) return;
        var color = new double[_components];
        const double Edge = -1e-6; // a pixel on the line between two triangles belongs to both
        for (int y = box.Y0; y < box.Y1; y++)
            for (int x = box.X0; x < box.X1; x++)
            {
                double px = x + 0.5, py = y + 0.5;
                double wb = ((px - a.X) * (c.Y - a.Y) - (c.X - a.X) * (py - a.Y)) / area, wc = ((b.X - a.X) * (py - a.Y) - (px - a.X) * (b.Y - a.Y)) / area, wa = 1 - wb - wc;
                if (wa < Edge || wb < Edge || wc < Edge) continue;
                for (int n = 0; n < color.Length; n++) color[n] = wa * a.Color[n] + wb * b.Color[n] + wc * c.Color[n];
                var (r, g, bl) = _color(color);
                Span<byte> p = _surface.Row(x, y, 1);
                (p[0], p[1], p[2], p[3]) = (r, g, bl, 255);
            }
    }
}
