namespace Arkki.Pdf.Layout;

/// <summary>How text looks: the font family, size in points, weight, slant, colour and line height (a multiple of the size).</summary>
/// <param name="Family">The fonts to draw with.</param>
/// <param name="Size">The font size in points.</param>
/// <param name="Bold">True to draw with the family's bold face.</param>
/// <param name="Ink">The colour of the text; null for black.</param>
/// <param name="LineHeight">The distance between baselines as a multiple of the size.</param>
/// <param name="Italic">True to draw with the family's italic face (its upright one when it has none).</param>
public sealed record TextStyle(FontFamily Family, double Size = 9, bool Bold = false, Color? Ink = null, double LineHeight = 1.25, bool Italic = false)
{
    private readonly FontFamily _family = Family ?? throw new ArgumentNullException(nameof(Family));
    private readonly double _size = CheckSize(Size);
    private readonly double _lineHeight = CheckLineHeight(LineHeight);

    /// <summary>The fonts to draw with.</summary>
    public FontFamily Family { get => _family; init => _family = value ?? throw new ArgumentNullException(nameof(Family)); }
    /// <summary>Font size in points.</summary>
    public double Size { get => _size; init => _size = CheckSize(value); }
    /// <summary>Line height as a multiple of the size.</summary>
    public double LineHeight { get => _lineHeight; init => _lineHeight = CheckLineHeight(value); }

    private static double CheckSize(double v) =>
        double.IsFinite(v) && v > 0 && v <= 10000 ? v : throw new ArgumentOutOfRangeException(nameof(Size), v, "The font size must be a positive number of points.");

    private static double CheckLineHeight(double v) =>
        double.IsFinite(v) && v > 0 && v <= 100 ? v : throw new ArgumentOutOfRangeException(nameof(LineHeight), v, "The line height must be a positive multiple of the size.");

    /// <summary>Draws a line under the text, placed and sized as the font says.</summary>
    public bool Underline { get; init; }
    /// <summary>Draws a line through the text, placed and sized as the font says.</summary>
    public bool Strikethrough { get; init; }

    /// <summary>
    /// Sets the text as a superscript ("m²", a footnote mark) or a subscript: smaller and moved off the baseline.
    /// The line keeps its height.
    /// </summary>
    public TextPosition Position
    {
        get => _position;
        init => _position = Enum.IsDefined(value) ? value : throw new ArgumentOutOfRangeException(nameof(Position), value, "Not a text position.");
    }
    private readonly TextPosition _position;

    /// <summary>
    /// Applies the font's pair kerning (its GPOS <c>kern</c> feature, or its <c>kern</c> table), so that pairs such
    /// as "AV" and "To" sit closer. Off by default: kerning changes the width of text, and with it where lines break.
    /// </summary>
    public bool Kerning { get; init; }

    /// <summary>
    /// Replaces letter groups such as "fi" and "fl" with the font's standard ligatures (its GSUB <c>liga</c>
    /// feature). The text still searches and copies as its letters. Off by default, like <see cref="Kerning"/>.
    /// </summary>
    public bool Ligatures { get; init; }

    /// <summary>True when text in this style is shaped (kerned or ligated) instead of drawn glyph by glyph.</summary>
    internal bool Shaped => Kerning || Ligatures;
    /// <summary>The size the glyphs are drawn at: smaller than <see cref="Size"/> for a superscript or subscript.</summary>
    internal double InkSize => _position == TextPosition.Normal ? _size : _size * 0.6;
    /// <summary>How far the baseline is raised, in points; negative for a subscript.</summary>
    internal double Rise => _position switch { TextPosition.Superscript => _size * 0.35, TextPosition.Subscript => _size * -0.15, _ => 0 };

    /// <summary>The face this style draws with. A character it lacks is drawn with a face of the family's <see cref="FontFamily.Fallbacks"/>.</summary>
    public PdfFont Font => Family.Select(Bold, Italic);
    /// <summary>The text colour (black when <see cref="Ink"/> is null).</summary>
    public Color InkColor => Ink ?? Color.Black;
    /// <summary>Distance from one baseline to the next, in points.</summary>
    public double LineAdvance => Size * LineHeight;
}
