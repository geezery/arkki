using Arkki.Pdf.Internal;

namespace Arkki.Pdf;

// Paths, the shapes built on them and the stroke style.
public sealed partial class PdfCanvas
{
    // How far a Bezier control point lies from its end point to make a quarter circle of radius 1.
    private const double Kappa = 0.5522847498307936;

    // The path being built. It is held back until it is painted, so colours set and text drawn
    // between MoveTo and Fill cannot land inside the path, which a PDF does not allow.
    private readonly ByteBuf _path = new(128);
    private bool _hasPoint;
    private (double X0, double Y0, double X1, double Y1) _reach;   // the box of the path's points, for a figure it is a part of

    /// <summary>
    /// Starts a part of the path at (x, y). A path is built with <see cref="MoveTo"/>, <see cref="LineTo"/>,
    /// <see cref="CurveTo"/> and <see cref="ClosePath"/> and drawn by <see cref="Fill"/>, <see cref="Stroke"/> or
    /// <see cref="FillAndStroke"/>, in the colours and stroke style set when it is drawn.
    /// </summary>
    public void MoveTo(double x, double y)
    {
        _path.Num(F(x)).Sp().Num(F(y)).Ascii(" m ");
        Reach(x, y);
        _hasPoint = true;
    }

    /// <summary>Adds a straight line from the current point to (x, y).</summary>
    /// <exception cref="InvalidOperationException">The path has no starting point: <see cref="MoveTo"/> was not called.</exception>
    public void LineTo(double x, double y)
    {
        F(x); F(y);
        NeedPoint();
        _path.Num(x).Sp().Num(y).Ascii(" l ");
        Reach(x, y);
    }

    private void Reach(double x, double y) => _reach = !_hasPoint ? (x, y, x, y)
        : (Math.Min(_reach.X0, x), Math.Min(_reach.Y0, y), Math.Max(_reach.X1, x), Math.Max(_reach.Y1, y));

    /// <summary>
    /// Adds a cubic Bezier curve from the current point to (x, y). The curve leaves towards the first control point
    /// (x1, y1) and arrives from the second (x2, y2).
    /// </summary>
    /// <exception cref="InvalidOperationException">The path has no starting point: <see cref="MoveTo"/> was not called.</exception>
    public void CurveTo(double x1, double y1, double x2, double y2, double x, double y)
    {
        F(x1); F(y1); F(x2); F(y2); F(x); F(y);
        NeedPoint();
        _path.Num(x1).Sp().Num(y1).Sp().Num(x2).Sp().Num(y2).Sp().Num(x).Sp().Num(y).Ascii(" c ");
        // A curve stays inside the box of its end points and control points.
        Reach(x1, y1);
        Reach(x2, y2);
        Reach(x, y);
    }

    /// <summary>Closes the current part of the path with a straight line back to where it started.</summary>
    /// <exception cref="InvalidOperationException">The path has no starting point: <see cref="MoveTo"/> was not called.</exception>
    public void ClosePath()
    {
        NeedPoint();
        _path.Ascii("h ");
    }

    /// <summary>Fills the path in the fill colour. Open parts are closed first. The path is then used up.</summary>
    /// <exception cref="InvalidOperationException">The path has no starting point: <see cref="MoveTo"/> was not called.</exception>
    public void Fill() => Paint("f\n");

    /// <summary>Draws the outline of the path in the stroke colour, line width and stroke style. The path is then used up.</summary>
    /// <exception cref="InvalidOperationException">The path has no starting point: <see cref="MoveTo"/> was not called.</exception>
    public void Stroke() => Paint("S\n");

    /// <summary>Fills the path and then draws its outline on top. The path is then used up.</summary>
    /// <exception cref="InvalidOperationException">The path has no starting point: <see cref="MoveTo"/> was not called.</exception>
    public void FillAndStroke() => Paint("B\n");

    private void NeedPoint()
    {
        if (!_hasPoint) throw new InvalidOperationException("The path has no starting point: call MoveTo first.");
    }

    private void Paint(string op)
    {
        NeedPoint();
        Mark(_reach.X0, _reach.Y0, _reach.X1 - _reach.X0, _reach.Y1 - _reach.Y0);
        _b.Bytes(_path.Span).Ascii(op);
        _path.Reset();
        _hasPoint = false;
    }

    /// <summary>Fills an ellipse that touches the four sides of the rectangle; a square gives a circle.</summary>
    public void FillEllipse(double x, double y, double width, double height) => Ellipse(x, y, width, height, "f\n");

    /// <summary>Outlines an ellipse that touches the four sides of the rectangle; a square gives a circle.</summary>
    public void StrokeEllipse(double x, double y, double width, double height) => Ellipse(x, y, width, height, "S\n");

    /// <summary>Fills a rectangle whose corners are rounded with the given radius; the radius is at most half the shorter side.</summary>
    public void FillRoundedRect(double x, double y, double width, double height, double radius) => RoundedRect(x, y, width, height, radius, "f\n");

    /// <summary>Outlines a rectangle whose corners are rounded with the given radius; the radius is at most half the shorter side.</summary>
    public void StrokeRoundedRect(double x, double y, double width, double height, double radius) => RoundedRect(x, y, width, height, radius, "S\n");

    /// <summary>Fills the closed shape whose corners are <paramref name="points"/>, in order; at least three.</summary>
    public void FillPolygon(params ReadOnlySpan<(double X, double Y)> points) => Polygon(points, "f\n");

    /// <summary>Outlines the closed shape whose corners are <paramref name="points"/>, in order; at least three.</summary>
    public void StrokePolygon(params ReadOnlySpan<(double X, double Y)> points) => Polygon(points, "S\n");

    private void Ellipse(double x, double y, double width, double height, string op)
    {
        F(x); F(y); F(width); F(height);
        Mark(x, y, width, height);
        double rx = width / 2, ry = height / 2, cx = x + rx, cy = y + ry, kx = rx * Kappa, ky = ry * Kappa;
        _b.Num(cx + rx).Sp().Num(cy).Ascii(" m ");
        Curve(cx + rx, cy + ky, cx + kx, cy + ry, cx, cy + ry);
        Curve(cx - kx, cy + ry, cx - rx, cy + ky, cx - rx, cy);
        Curve(cx - rx, cy - ky, cx - kx, cy - ry, cx, cy - ry);
        Curve(cx + kx, cy - ry, cx + rx, cy - ky, cx + rx, cy);
        _b.Ascii("h ").Ascii(op);
    }

    private void RoundedRect(double x, double y, double width, double height, double radius, string op)
    {
        F(x); F(y); F(width); F(height);
        if (!double.IsFinite(radius) || radius < 0) throw new ArgumentOutOfRangeException(nameof(radius), radius, "The corner radius must be zero or more.");
        Mark(x, y, width, height);
        double r = Math.Min(radius, Math.Min(Math.Abs(width), Math.Abs(height)) / 2);
        if (r == 0)
        {
            _b.Num(x).Sp().Num(y).Sp().Num(width).Sp().Num(height).Ascii(" re ").Ascii(op);
            return;
        }
        // A negative width or height draws the same rectangle from its other corner.
        double x0 = Math.Min(x, x + width), x1 = Math.Max(x, x + width), y0 = Math.Min(y, y + height), y1 = Math.Max(y, y + height);
        double k = r * (1 - Kappa);
        _b.Num(x0 + r).Sp().Num(y0).Ascii(" m ");
        _b.Num(x1 - r).Sp().Num(y0).Ascii(" l ");
        Curve(x1 - k, y0, x1, y0 + k, x1, y0 + r);
        _b.Num(x1).Sp().Num(y1 - r).Ascii(" l ");
        Curve(x1, y1 - k, x1 - k, y1, x1 - r, y1);
        _b.Num(x0 + r).Sp().Num(y1).Ascii(" l ");
        Curve(x0 + k, y1, x0, y1 - k, x0, y1 - r);
        _b.Num(x0).Sp().Num(y0 + r).Ascii(" l ");
        Curve(x0, y0 + k, x0 + k, y0, x0 + r, y0);
        _b.Ascii("h ").Ascii(op);
    }

    private void Curve(double x1, double y1, double x2, double y2, double x, double y) =>
        _b.Num(x1).Sp().Num(y1).Sp().Num(x2).Sp().Num(y2).Sp().Num(x).Sp().Num(y).Ascii(" c ");

    private void Polygon(ReadOnlySpan<(double X, double Y)> points, string op)
    {
        if (points.Length < 3) throw new ArgumentException("A polygon needs at least three points.", nameof(points));
        foreach (var (px, py) in points)
            if (!double.IsFinite(px) || !double.IsFinite(py)) throw new ArgumentOutOfRangeException(nameof(points), "Coordinates must be finite numbers.");
        foreach (var (px, py) in points) Mark(px, py, 0, 0);
        for (int i = 0; i < points.Length; i++)
            _b.Num(points[i].X).Sp().Num(points[i].Y).Ascii(i == 0 ? " m " : " l ");
        _b.Ascii("h ").Ascii(op);
    }

    /// <summary>
    /// Makes lines and outlines dashed: the lengths, in points, of a dash, the gap after it, the next dash and so on,
    /// repeated along the line. One length gives dashes and gaps of that length. Call it with no lengths for a solid
    /// line again.
    /// </summary>
    public void SetDash(params ReadOnlySpan<double> pattern)
    {
        double sum = 0;
        foreach (double d in pattern)
        {
            if (!double.IsFinite(d) || d < 0) throw new ArgumentOutOfRangeException(nameof(pattern), d, "Dash and gap lengths must be zero or more.");
            // Lengths are written with four decimals; what rounds to nothing counts as nothing.
            sum += Math.Round(d, 4);
        }
        if (pattern.Length > 0 && sum == 0) throw new ArgumentException("A dash pattern needs a length above zero; pass no lengths for a solid line.", nameof(pattern));
        _b.Byte((byte)'[');
        for (int i = 0; i < pattern.Length; i++)
        {
            if (i > 0) _b.Sp();
            _b.Num(pattern[i]);
        }
        _b.Ascii("] 0 d\n");
    }

    /// <summary>Sets how the ends of lines and dashes are drawn.</summary>
    public void SetLineCap(LineCap cap)
    {
        if (cap is < LineCap.Butt or > LineCap.Square) throw new ArgumentOutOfRangeException(nameof(cap), cap, "Not a line cap.");
        _b.Int((int)cap).Ascii(" J\n");
    }

    /// <summary>Sets how the corners of outlines and paths are drawn.</summary>
    public void SetLineJoin(LineJoin join)
    {
        if (join is < LineJoin.Miter or > LineJoin.Bevel) throw new ArgumentOutOfRangeException(nameof(join), join, "Not a line join.");
        _b.Int((int)join).Ascii(" j\n");
    }
}
