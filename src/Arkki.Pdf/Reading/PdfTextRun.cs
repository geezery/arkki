namespace Arkki.Pdf.Reading;

/// <summary>
/// A piece of text on a page and the box it covers: letters drawn one after another on one line, in one size. The
/// box is in the coordinates the page's canvas draws in: the origin at the top-left corner of the visible page (its
/// crop box), y down, in points, before the page's rotation. So a box can be handed straight to
/// <see cref="PdfCanvas"/> or to a method such as <see cref="PdfPage.AddSignatureField"/> on the same page.
/// </summary>
public sealed class PdfTextRun
{
    // Four numbers for each character: where its part of the baseline starts and ends.
    private readonly double[] _points;
    private readonly double _ascentX, _ascentY, _descentX, _descentY;

    // The direction it stands in, when its letters are not in the order of their places: text that runs from right to left.
    private readonly (double X, double Y)? _along;

    internal PdfTextRun(string text, double[] points, double ascentX, double ascentY, double descentX, double descentY, double fontSize, (double X, double Y)? along = null)
    {
        _along = along;
        Text = text; _points = points; FontSize = fontSize;
        (_ascentX, _ascentY, _descentX, _descentY) = (ascentX, ascentY, descentX, descentY);
        double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
        for (int i = 0; i + 1 < points.Length; i += 2)
        {
            // Each baseline point, raised to the top of the letters and lowered to their bottom.
            x0 = Math.Min(x0, Math.Min(points[i] + ascentX, points[i] + descentX));
            x1 = Math.Max(x1, Math.Max(points[i] + ascentX, points[i] + descentX));
            y0 = Math.Min(y0, Math.Min(points[i + 1] + ascentY, points[i + 1] + descentY));
            y1 = Math.Max(y1, Math.Max(points[i + 1] + ascentY, points[i + 1] + descentY));
        }
        if (points.Length == 0) x0 = y0 = x1 = y1 = 0;
        X = x0; Y = y0; Width = x1 - x0; Height = y1 - y0;
    }

    /// <summary>The text.</summary>
    public string Text { get; }
    /// <summary>The left edge of the box.</summary>
    public double X { get; }
    /// <summary>The top edge of the box.</summary>
    public double Y { get; }
    /// <summary>The width of the box.</summary>
    public double Width { get; }
    /// <summary>The height of the box: from the top of the font's tall letters to the bottom of its descenders.</summary>
    public double Height { get; }
    /// <summary>The size the text shows at, in points, after any scaling the page applies.</summary>
    public double FontSize { get; }

    /// <summary>A part of the run, with the box of just those characters.</summary>
    internal PdfTextRun Slice(int start, int length) =>
        new(Text.Substring(start, length), _points[(start * 4)..((start + length) * 4)], _ascentX, _ascentY, _descentX, _descentY, FontSize, _along);

    /// <summary>
    /// Text that was seen from left to right, as it is read from right to left. <paramref name="starts"/> says where each of
    /// its glyphs starts, and then where the last one ends; the letters of one glyph are in order already.
    /// </summary>
    internal PdfTextRun Reversed(int[] starts)
    {
        var text = new System.Text.StringBuilder();
        var points = new List<double>();
        for (int g = starts.Length - 2; g >= 0; g--)
        {
            text.Append(ReadingOrder.Unmirrored(Text[starts[g]..starts[g + 1]]));
            for (int c = starts[g + 1] - 1; c >= starts[g]; c--) points.AddRange(_points.AsSpan(c * 4, 4));
        }
        return new(text.ToString(), [.. points], _ascentX, _ascentY, _descentX, _descentY, FontSize, Direction);
    }

    /// <summary>True for a run that <see cref="Reversed"/> made: its text is in the order it is read, and its brackets are those that were written.</summary>
    internal bool Turned => _along is not null;

    internal PdfBox Box => new(X, Y, Width, Height);

    /// <summary>
    /// The direction the text is written in, as a unit vector in canvas coordinates: (1, 0) for ordinary text. A run
    /// too short to tell is taken to read across the direction its letters stand in.
    /// </summary>
    internal (double X, double Y) Direction
    {
        get
        {
            if (_along is { } known) return known;
            double dx = _points[^2] - _points[0], dy = _points[^1] - _points[1], length = Math.Sqrt(dx * dx + dy * dy);
            if (length > 1e-6) return (dx / length, dy / length);
            double up = Math.Sqrt(_ascentX * _ascentX + _ascentY * _ascentY);
            return up > 0 ? (-_ascentY / up, _ascentX / up) : (1, 0);
        }
    }

    /// <summary>Where the baseline starts and ends.</summary>
    internal (double X0, double Y0, double X1, double Y1) Baseline
    {
        get
        {
            if (_along is not { } along) return (_points[0], _points[1], _points[^2], _points[^1]);
            int first = 0, last = 0;
            double Place(int i) => _points[i] * along.X + _points[i + 1] * along.Y;
            for (int i = 2; i < _points.Length; i += 2)
            {
                if (Place(i) < Place(first)) first = i;
                if (Place(i) > Place(last)) last = i;
            }
            return (_points[first], _points[first + 1], _points[last], _points[last + 1]);
        }
    }

    /// <summary>
    /// The four corners of one character's box as the text stands, which in slanted text is a smaller place than the
    /// upright <see cref="Box"/> around them.
    /// </summary>
    internal (double X, double Y)[] CornersOf(int index)
    {
        int p = index * 4;
        double x0 = _points[p], y0 = _points[p + 1], x1 = _points[p + 2], y1 = _points[p + 3];
        return [(x0 + _descentX, y0 + _descentY), (x1 + _descentX, y1 + _descentY), (x1 + _ascentX, y1 + _ascentY), (x0 + _ascentX, y0 + _ascentY)];
    }

    /// <summary>The centre of one character's box.</summary>
    internal (double X, double Y) CenterOf(int index)
    {
        int p = index * 4;
        return ((_points[p] + _points[p + 2] + _ascentX + _descentX) / 2, (_points[p + 1] + _points[p + 3] + _ascentY + _descentY) / 2);
    }
}
