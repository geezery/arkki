using Arkki.Pdf.Barcodes;

namespace Arkki.Pdf.Layout;

/// <summary>
/// A barcode of a fixed size. The size includes the symbology's quiet zone on the left and right
/// (and above and below for a 2D code), so the light margin scanners need is always kept.
/// </summary>
public sealed class BarcodeBox(BarcodeMatrix matrix, double width, double height, HAlign align = HAlign.Left) : Element
{
    /// <summary>A box that encodes <paramref name="text"/> with <paramref name="symbology"/> and fits it, quiet zone included, into width × height points.</summary>
    public BarcodeBox(IBarcodeSymbology symbology, string text, double width, double height, HAlign align = HAlign.Left)
        : this(symbology.Encode(text), width, height, align)
    {
        Symbology = symbology;
        Text = text;
    }

    /// <summary>The symbology the box was made with; null when it was given a finished matrix.</summary>
    internal IBarcodeSymbology? Symbology { get; }
    /// <summary>The text the box encodes; null when it was given a finished matrix.</summary>
    internal string? Text { get; }
    /// <summary>The box's width in points, quiet zone included.</summary>
    internal double BoxWidth => width;

    internal override double NaturalWidth => width;
    /// <summary>The box's height in points.</summary>
    internal double BoxHeight => height;
    /// <summary>Where the barcode sits in the width offered.</summary>
    internal HAlign Align => align;

    /// <summary>
    /// What a screen reader says for the barcode in a tagged document (<see cref="PdfDocument.Tagged"/>): what it holds, such as "Payment barcode". The numbers a reader needs belong in the text too. Null (the default) for none.
    /// </summary>
    /// <exception cref="ArgumentException">The box is marked <see cref="Decorative"/>, or the description is blank.</exception>
    public string? Alt
    {
        get => _alt;
        init
        {
            if (value is not null && string.IsNullOrWhiteSpace(value)) throw new ArgumentException("A description says something; null leaves it out.", nameof(Alt));
            if (value is not null && _decorative) throw new ArgumentException("A decoration has no description: set either Alt or Decorative.", nameof(Alt));
            _alt = value;
        }
    }
    private readonly string? _alt;

    /// <summary>
    /// True when the barcode tells nothing that the text does not, so that a screen reader passes over it in a tagged
    /// document; false by default.
    /// </summary>
    /// <exception cref="ArgumentException">The box has a description, <see cref="Alt"/>.</exception>
    public bool Decorative
    {
        get => _decorative;
        init
        {
            if (value && _alt is not null) throw new ArgumentException("A decoration has no description: set either Alt or Decorative.", nameof(Decorative));
            _decorative = value;
        }
    }
    private readonly bool _decorative;

    /// <inheritdoc />
    public override LayoutResult Layout(double available, double availableHeight) =>
        height > availableHeight + 0.001 ? LayoutResult.None(this) : LayoutResult.Full(new BarcodeFragment(this, matrix, width, height, available, align));

    private sealed class BarcodeFragment : Fragment
    {
        private readonly BarcodeBox _box;
        private readonly BarcodeMatrix _m;
        private readonly double _w;
        private readonly HAlign _align;

        public BarcodeFragment(BarcodeBox box, BarcodeMatrix m, double w, double h, double width, HAlign align)
        {
            _box = box; _m = m; _w = Math.Min(w, width); _align = align; Width = width; Height = h;
        }

        private double Dx(TextDirection direction) => _align.Before(Width, _w, direction);

        internal override void Walk(LayoutWalk walk, double x, double y) => walk.Add(this, x + Dx(walk.Direction), y, _w, Height);

        public override void Draw(PdfCanvas canvas, double x, double y)
        {
            double dx = Dx(canvas.Direction);
            canvas.OpenFigure(nameof(BarcodeBox), _box.Alt, _box.Decorative, x + dx, y, _w, Height);
            DrawModules(canvas, x, y, dx);
            canvas.CloseFigure();
        }

        private void DrawModules(PdfCanvas canvas, double x, double y, double dx)
        {
            int q = _m.QuietZone;
            double mw = _w / (_m.Columns + 2 * q);
            if (_m.Rows == 1)
            {
                canvas.Barcode(_m, x + dx + q * mw, y, _m.Columns * mw, Height);
                return;
            }
            double mh = Height / (_m.Rows + 2 * q);
            canvas.Barcode(_m, x + dx + q * mw, y + q * mh, _m.Columns * mw, _m.Rows * mh);
        }
    }
}
