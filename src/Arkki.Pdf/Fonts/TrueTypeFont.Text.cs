namespace Arkki.Pdf.Fonts;

// What text layout asks of a font beyond glyphs and advances: where underlines go, kerning and ligatures.
public sealed partial class TrueTypeFont
{
    private Lazy<KerningData?> _kerning = null!;
    private Lazy<LigatureData?> _ligatures = null!;

    /// <summary>Top edge of an underline in design units, measured up from the baseline (negative: below it).</summary>
    public short UnderlinePosition { get; private set; }
    /// <summary>Thickness of an underline in design units.</summary>
    public short UnderlineThickness { get; private set; }
    /// <summary>Top edge of a strikethrough line in design units above the baseline.</summary>
    public short StrikeoutPosition { get; private set; }
    /// <summary>Thickness of a strikethrough line in design units.</summary>
    public short StrikeoutThickness { get; private set; }

    /// <summary>
    /// Pair kerning, read on first use; null when the font has none. A damaged table throws
    /// <see cref="InvalidDataException"/> here and not in <see cref="Load"/>: a font that loaded before kerning
    /// existed still loads, and fails only when kerning is asked of it.
    /// </summary>
    internal KerningData? Kerning => _kerning.Value;

    /// <summary>Standard ligatures, read on first use; null when the font has none. Fails like <see cref="Kerning"/>.</summary>
    internal LigatureData? Ligatures => _ligatures.Value;

    private TableReader? Reader(string tag) =>
        _tables.TryGetValue(tag, out var t) ? new TableReader(_d, t.Offset, t.Length, tag) : null;

    private void ReadLineMetrics()
    {
        _kerning = new(() => KerningData.Load(Reader("GPOS"), Reader("kern")));
        _ligatures = new(() => LigatureData.Load(Reader("GSUB")));

        // Fonts leave these zero or absurd often enough: a twentieth of the em is the usual line, set just
        // below the baseline and at about half the height of a lowercase letter.
        short thickness = (short)Math.Max(1, UnitsPerEm / 20);
        UnderlineThickness = StrikeoutThickness = thickness;
        UnderlinePosition = (short)(-UnitsPerEm * 3 / 40);
        StrikeoutPosition = (short)(UnitsPerEm * 3 / 10);

        if (_tables.TryGetValue("post", out var post) && post.Length >= 12)
        {
            short position = I16(post.Offset + 8), size = I16(post.Offset + 10);
            if (Sound(size)) UnderlineThickness = size;
            if (position < 0 && position > -UnitsPerEm) UnderlinePosition = position;
        }
        if (_tables.TryGetValue("OS/2", out var os2) && os2.Length >= 30)
        {
            short size = I16(os2.Offset + 26), position = I16(os2.Offset + 28);
            if (Sound(size)) StrikeoutThickness = size;
            if (position > 0 && position < UnitsPerEm) StrikeoutPosition = position;
        }
    }

    private bool Sound(short thickness) => thickness > 0 && thickness <= UnitsPerEm / 4;
}
