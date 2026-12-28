namespace Arkki.Pdf.Fonts;

// What is read from a font only when it is asked for, and where underlines go: kerning, ligatures and CFF outlines.
public sealed partial class TrueTypeFont
{
    private Lazy<KerningData?> _kerning = null!;
    private Lazy<LigatureData?> _ligatures = null!;
    private Lazy<CffTable?> _cff = null!;
    private Lazy<ShapingTables> _shaping = null!;
    private readonly Dictionary<uint, Dictionary<int, int>?> _localForms = [];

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

    /// <summary>The CFF outlines, read on first use; null for a font without them, and when they cannot be read.</summary>
    internal CffTable? Cff => _cff.Value;

    /// <summary>What shaping right-to-left text needs, read on first use. Fails like <see cref="Kerning"/>.</summary>
    internal ShapingTables Shaping => _shaping.Value;

    /// <summary>
    /// The glyphs the font draws for a language in place of its usual ones (<see cref="Arkki.Pdf.Fonts.LocalForms"/>), read once
    /// for each language; null when it has none. Never fails: a font whose tables cannot be read has none.
    /// </summary>
    internal IReadOnlyDictionary<int, int>? LocalForms(uint language)
    {
        lock (_localForms)
        {
            if (_localForms.TryGetValue(language, out Dictionary<int, int>? known)) return known;
            Dictionary<int, int>? forms;
            try { forms = Fonts.LocalForms.Read(Shaping, language); }
            catch (InvalidDataException) { forms = null; }
            return _localForms[language] = forms;
        }
    }

    private TableReader? Reader(string tag) =>
        _tables.TryGetValue(tag, out var t) ? new TableReader(_d, t.Offset, t.Length, tag) : null;

    private void ReadLineMetrics()
    {
        _kerning = new(() => KerningData.Load(Reader("GPOS"), Reader("kern")));
        _ligatures = new(() => LigatureData.Load(Reader("GSUB")));
        _shaping = new(() => new(new GlyphClasses(Reader("GDEF")), Reader("GSUB") is { } gsub ? new ShapingTable(gsub, 7) : null, Reader("GPOS") is { } gpos ? new ShapingTable(gpos, 9) : null));
        _cff = new(() => IsCff ? CffTable.TryRead(_d.AsMemory(_tables["CFF "].Offset, _tables["CFF "].Length)) : null);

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
