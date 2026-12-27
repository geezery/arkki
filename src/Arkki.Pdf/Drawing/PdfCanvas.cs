using Arkki.Pdf.Internal;

namespace Arkki.Pdf;

/// <summary>
/// Immediate-mode drawing surface for one page. The origin is the top-left corner of the page and
/// y grows downwards; units are points. Every call appends PDF operators directly to the page's
/// content stream, so there is no intermediate object model to allocate.
/// </summary>
public sealed partial class PdfCanvas
{
    private readonly ByteBuf _b = new(4096);
    private Color _fill = Color.Black, _stroke = Color.Black;
    private double _lineWidth = 1;
    private PdfFont? _font;
    private double _fontSize;
    private int _depth;

    private readonly PdfDocument _document;

    internal PdfCanvas(PdfDocument document, PdfPage page, double originX, double originY, double pageHeight)
    {
        _document = document;
        _page = page;
        // Flip the coordinate system once: top-left origin, y down.
        _b.Ascii("1 0 0 -1 ").Num(originX).Sp().Num(originY + pageHeight).Ascii(" cm\n");
        _initialLength = _b.Length;
    }

    private readonly PdfPage _page;

    /// <summary>Makes the rectangle a link to a web address; see <see cref="PdfPage.AddLink(double, double, double, double, Uri)"/>.</summary>
    public void Link(double x, double y, double width, double height, Uri target) => _page.AddLink(x, y, width, height, target);

    /// <summary>Makes the rectangle a link to a place in the document.</summary>
    public void Link(double x, double y, double width, double height, PdfPage target, double top = 0) => _page.AddLink(x, y, width, height, target, top);

    /// <summary>The page this canvas draws on.</summary>
    public PdfPage Page => _page;

    private readonly int _initialLength;

    /// <summary>True until something is drawn.</summary>
    internal bool IsEmpty => _b.Length == _initialLength;

    /// <summary>What is drawn so far, with no marked-content sequence left open.</summary>
    internal ReadOnlySpan<byte> Content
    {
        get
        {
            EndMark();
            return _b.Span;
        }
    }

    private static double F(double v, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(v))] string? name = null) =>
        double.IsFinite(v) ? v : throw new ArgumentOutOfRangeException(name, v, "Coordinates and sizes must be finite numbers.");

    private static Color Valid(Color c, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(c))] string? name = null) =>
        double.IsNaN(c.R) || double.IsNaN(c.G) || double.IsNaN(c.B) ? throw new ArgumentOutOfRangeException(name, "A color component is NaN.")
        : new Color(Math.Clamp(c.R, 0, 1), Math.Clamp(c.G, 0, 1), Math.Clamp(c.B, 0, 1));

    private static double FontSize(double size) =>
        double.IsFinite(size) && size > 0 ? size : throw new ArgumentOutOfRangeException(nameof(size), size, "The font size must be a positive number.");

    /// <summary>Sets the colour that text and filled shapes are drawn in. Components are clamped to 0..1.</summary>
    public void SetFillColor(Color c)
    {
        c = Valid(c);
        if (c == _fill) return;
        _fill = c;
        _b.Num(c.R).Sp().Num(c.G).Sp().Num(c.B).Ascii(" rg\n");
    }

    /// <summary>Sets the colour of lines and outlines. Components are clamped to 0..1.</summary>
    public void SetStrokeColor(Color c)
    {
        c = Valid(c);
        if (c == _stroke) return;
        _stroke = c;
        _b.Num(c.R).Sp().Num(c.G).Sp().Num(c.B).Ascii(" RG\n");
    }

    /// <summary>Sets the width of lines and outlines in points; 0 is the thinnest line the device can draw.</summary>
    public void SetLineWidth(double width)
    {
        if (!double.IsFinite(width) || width < 0) throw new ArgumentOutOfRangeException(nameof(width), width, "The line width must be zero or more.");
        if (width == _lineWidth) return;
        _lineWidth = width;
        _b.Num(width).Ascii(" w\n");
    }

    /// <summary>Draws a straight line in the stroke colour.</summary>
    public void Line(double x1, double y1, double x2, double y2)
    {
        Mark(F(x1), F(y1), F(x2) - x1, F(y2) - y1);
        _b.Num(F(x1)).Sp().Num(F(y1)).Ascii(" m ").Num(F(x2)).Sp().Num(F(y2)).Ascii(" l S\n");
    }

    /// <summary>Fills a rectangle (top-left corner, width, height) in the fill colour.</summary>
    public void FillRect(double x, double y, double width, double height)
    {
        Mark(F(x), F(y), F(width), F(height));
        _b.Num(F(x)).Sp().Num(F(y)).Sp().Num(F(width)).Sp().Num(F(height)).Ascii(" re f\n");
    }

    /// <summary>Outlines a rectangle in the stroke colour.</summary>
    public void StrokeRect(double x, double y, double width, double height)
    {
        Mark(F(x), F(y), F(width), F(height));
        _b.Num(F(x)).Sp().Num(F(y)).Sp().Num(F(width)).Sp().Num(F(height)).Ascii(" re S\n");
    }

    /// <summary>Draws text with its baseline starting at (x, y).</summary>
    public void Text(PdfFont font, double size, double x, double y, ReadOnlySpan<char> text)
    {
        ArgumentNullException.ThrowIfNull(font);
        FontSize(size); F(x); F(y);
        if (text.IsEmpty) return;
        font.Require(text);
        Mark(font, size, x, y, text);
        BeginText(font, size);
        _b.Ascii("1 0 0 -1 ").Num(x).Sp().Num(y).Ascii(" Tm ");
        font.Show(text, size, kerning: false, ligatures: false, _b);
        _b.Ascii(" ET\n");
    }

    /// <summary>Draws text aligned so that it ends at <paramref name="xRight"/>, with its baseline at <paramref name="y"/>.</summary>
    public void TextRight(PdfFont font, double size, double xRight, double y, ReadOnlySpan<char> text) =>
        Text(font, size, xRight - font.Width(text, size), y, text);

    /// <summary>Draws text centred on <paramref name="xCenter"/>, with its baseline at <paramref name="y"/>.</summary>
    public void TextCentered(PdfFont font, double size, double xCenter, double y, ReadOnlySpan<char> text) =>
        Text(font, size, xCenter - font.Width(text, size) / 2, y, text);

    /// <summary>Draws text starting at <paramref name="x"/>, with the line <paramref name="anchor"/> names at <paramref name="y"/>.</summary>
    public void Text(PdfFont font, double size, double x, double y, ReadOnlySpan<char> text, TextAnchor anchor) =>
        Text(font, size, x, Baseline(font, size, y, anchor), text);

    /// <summary>Draws text ending at <paramref name="xRight"/>, with the line <paramref name="anchor"/> names at <paramref name="y"/>.</summary>
    public void TextRight(PdfFont font, double size, double xRight, double y, ReadOnlySpan<char> text, TextAnchor anchor) =>
        TextRight(font, size, xRight, Baseline(font, size, y, anchor), text);

    /// <summary>Draws text centred on <paramref name="xCenter"/>, with the line <paramref name="anchor"/> names at <paramref name="y"/>.</summary>
    public void TextCentered(PdfFont font, double size, double xCenter, double y, ReadOnlySpan<char> text, TextAnchor anchor) =>
        TextCentered(font, size, xCenter, Baseline(font, size, y, anchor), text);

    private static double Baseline(PdfFont font, double size, double y, TextAnchor anchor)
    {
        ArgumentNullException.ThrowIfNull(font);
        return anchor switch
        {
            TextAnchor.Baseline => y,
            // y grows downwards, so the baseline is the ascent below the top.
            TextAnchor.Top => y + font.Ascent * size,
            _ => throw new ArgumentOutOfRangeException(nameof(anchor), anchor, "Not a text anchor."),
        };
    }

    /// <summary>Draws text rotated counter-clockwise by <paramref name="degrees"/> around its baseline origin.</summary>
    public void TextRotated(PdfFont font, double size, double x, double y, double degrees, ReadOnlySpan<char> text)
    {
        ArgumentNullException.ThrowIfNull(font);
        FontSize(size); F(x); F(y); F(degrees);
        if (text.IsEmpty) return;
        font.Require(text);
        double rad = degrees * Math.PI / 180, cos = Math.Cos(rad), sin = Math.Sin(rad);
        Mark(font, size, x, y, text, cos, sin);
        BeginText(font, size);
        _b.Num(cos).Sp().Num(-sin).Sp().Num(-sin).Sp().Num(-cos).Sp().Num(x).Sp().Num(y).Ascii(" Tm ");
        font.Show(text, size, kerning: false, ligatures: false, _b);
        _b.Ascii(" ET\n");
    }

    private void BeginText(PdfFont font, double size)
    {
        _b.Ascii("BT ");
        if (!ReferenceEquals(font, _font) || size != _fontSize)
        {
            _font = font; _fontSize = size;
            _b.Byte((byte)'/').Ascii(font.ResourceName).Sp().Num(size).Ascii(" Tf ");
        }
    }

    /// <summary>Draws an image into the given rectangle.</summary>
    public void Image(PdfImage image, double x, double y, double width, double height)
    {
        ArgumentNullException.ThrowIfNull(image);
        F(x); F(y); F(width); F(height);
        Picture("an image");
        Mark(x, y, width, height);
        if (image.Orientation == 1)
        {
            _b.Ascii("q ").Num(width).Ascii(" 0 0 ").Num(-height).Sp().Num(x).Sp().Num(y + height)
                .Ascii(" cm /").Ascii(_document.ImageName(image)).Ascii(" Do Q\n");
            return;
        }
        (int a, int b, int c, int d, int e, int f) = Upright(image.Orientation);
        _b.Ascii("q ").Num(a * width).Sp().Num(b * height).Sp().Num(c * width).Sp().Num(d * height).Sp()
            .Num(x + e * width).Sp().Num(y + f * height)
            .Ascii(" cm /").Ascii(_document.ImageName(image)).Ascii(" Do Q\n");
    }

    /// <summary>
    /// A photo stored turned or mirrored (EXIF orientation 2 to 8): the matrix that places the image also turns it upright.
    /// Each row says where the image's unit square goes inside the rectangle, as multiples of its sides.
    /// </summary>
    internal static (int A, int B, int C, int D, int E, int F) Upright(int orientation) => orientation switch
    {
        1 => (1, 0, 0, -1, 0, 1),
        2 => (-1, 0, 0, -1, 1, 1),  // mirrored left to right
        3 => (-1, 0, 0, 1, 1, 0),   // upside down
        4 => (1, 0, 0, 1, 0, 0),    // mirrored top to bottom
        5 => (0, 1, -1, 0, 1, 0),   // mirrored along the diagonal from the top left
        6 => (0, 1, 1, 0, 0, 0),    // a quarter turn clockwise brings it upright
        7 => (0, -1, 1, 0, 0, 1),   // mirrored along the other diagonal
        _ => (0, -1, -1, 0, 1, 1),  // 8: a quarter turn counter-clockwise brings it upright
    };

    /// <summary>
    /// Draws a page of another PDF into the given rectangle, as a viewer shows that page. The rectangle is filled
    /// exactly: give it the proportions of <see cref="PdfGraphic.Width"/> and <see cref="PdfGraphic.Height"/> to keep the shape.
    /// </summary>
    public void Graphic(PdfGraphic graphic, double x, double y, double width, double height)
    {
        ArgumentNullException.ThrowIfNull(graphic);
        F(x); F(y); F(width); F(height);
        Picture("a graphic");
        Mark(x, y, width, height);
        var (a, b, c, d, e, f) = graphic.Placement(x, y, width, height);
        _b.Ascii("q ").Num(a).Sp().Num(b).Sp().Num(c).Sp().Num(d).Sp().Num(e).Sp().Num(f)
            .Ascii(" cm /").Ascii(_document.GraphicName(graphic)).Ascii(" Do Q\n");
    }

    /// <summary>
    /// Fills a run of bars. <paramref name="modules"/> holds alternating bar/space widths in
    /// modules, starting with a bar. All bars are emitted as one path and filled once.
    /// </summary>
    public void Bars(ReadOnlySpan<byte> modules, double x, double y, double moduleWidth, double height)
    {
        F(x); F(y); F(moduleWidth); F(height);
        double cx = x;
        double total = 0;
        foreach (byte module in modules) total += module;
        Picture("a bar code");
        Mark(x, y, total * moduleWidth, height);
        for (int i = 0; i < modules.Length; i++)
        {
            double w = modules[i] * moduleWidth;
            if ((i & 1) == 0) _b.Num(cx).Sp().Num(y).Sp().Num(w).Sp().Num(height).Ascii(" re ");
            cx += w;
        }
        _b.Ascii("f\n");
    }

    /// <summary>
    /// Draws a barcode's dark modules into the given rectangle, without its quiet zone. Each row's
    /// runs of dark modules become one rectangle; all of them are filled once.
    /// </summary>
    public void Barcode(Barcodes.BarcodeMatrix matrix, double x, double y, double width, double height)
    {
        ArgumentNullException.ThrowIfNull(matrix);
        F(x); F(y); F(width); F(height);
        Picture("a bar code");
        Mark(x, y, width, height);
        double mw = width / matrix.Columns, mh = height / matrix.Rows;
        for (int row = 0; row < matrix.Rows; row++)
        {
            for (int col = 0; col < matrix.Columns;)
            {
                if (!matrix[col, row]) { col++; continue; }
                int start = col;
                while (col < matrix.Columns && matrix[col, row]) col++;
                _b.Num(x + start * mw).Sp().Num(y + row * mh).Sp().Num((col - start) * mw).Sp().Num(mh).Ascii(" re ");
            }
        }
        _b.Ascii("f\n");
    }

    /// <summary>
    /// Sets the opacity (0 transparent to 1 opaque) of everything drawn after it, until
    /// <see cref="Restore"/> or the next call. A watermark under <see cref="Save"/>/<see cref="Restore"/> is the typical use.
    /// </summary>
    public void SetOpacity(double opacity)
    {
        if (double.IsNaN(opacity)) throw new ArgumentOutOfRangeException(nameof(opacity), "The opacity is NaN.");
        opacity = Math.Clamp(opacity, 0, 1);
        _b.Ascii("/").Ascii(_document.OpacityName(opacity)).Ascii(" gs\n");
    }

    /// <summary>Saves the graphics state (colours, line width, opacity, clipping) until the matching <see cref="Restore"/>.</summary>
    public void Save()
    {
        _depth++;
        EndMark();
        _b.Ascii("q\n");
    }

    /// <summary>Restores the state saved by the last <see cref="Save"/>; does nothing without one.</summary>
    public void Restore()
    {
        if (_depth == 0) return;
        _depth--;
        EndMark();
        _b.Ascii("Q\n");
        // Graphics state is restored by the viewer; forget our cached copy so the next call re-emits it.
        _fill = _stroke = new Color(-1, -1, -1);
        _lineWidth = -1;
        _font = null;
    }

    /// <summary>Limits drawing to the rectangle until the next <see cref="Restore"/>.</summary>
    public void ClipRect(double x, double y, double width, double height)
    {
        _b.Num(F(x)).Sp().Num(F(y)).Sp().Num(F(width)).Sp().Num(F(height)).Ascii(" re W n\n");
    }
}
