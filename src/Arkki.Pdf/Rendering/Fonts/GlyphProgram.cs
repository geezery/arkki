using System.Collections.Concurrent;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Rendering;

/// <summary>A font program that is drawn from: its glyphs by number, by name and by character.</summary>
internal abstract class GlyphProgram
{
    // The letters that stand in for missing fonts are shared by all pages, which can be drawn at the same time.
    private readonly ConcurrentDictionary<int, Outline?> _outlines = [];

    /// <summary>Takes the units of the outlines to parts of the font size.</summary>
    public virtual Affine Matrix(int glyph) => Scale;

    protected Affine Scale { get; set; } = new(0.001, 0, 0, 0.001, 0, 0);

    /// <summary>The glyph of a one-byte code by the font's own encoding; 0 when it does not say.</summary>
    public abstract int GlyphOfCode(int code);

    /// <summary>The glyph with a name; 0 when there is none.</summary>
    public abstract int GlyphNamed(string name);

    /// <summary>The glyph that shows a character; 0 when there is none.</summary>
    public abstract int GlyphOfText(string text);

    /// <summary>The glyph of a CID in a font whose glyphs are numbered so.</summary>
    public virtual int GlyphOfCid(int cid) => cid;

    /// <summary>How far a glyph moves the text on, in parts of the font size; null when the program does not tell.</summary>
    public virtual double? Advance(int glyph) => null;

    /// <summary>How many bytes the program was read from.</summary>
    public long Size { get; private set; }

    protected abstract Outline? Read(int glyph);

    /// <summary>The outline of a glyph, empty for a space; null when the font has no such glyph or it is damaged.</summary>
    public Outline? Glyph(int glyph)
    {
        if (_outlines.TryGetValue(glyph, out Outline? known)) return known;
        Outline? outline;
        try { outline = Read(glyph); }
        catch (Exception e) when (e is InvalidDataException or ArgumentOutOfRangeException or IndexOutOfRangeException or OverflowException) { outline = null; }
        return _outlines[glyph] = outline;
    }

    /// <summary>The stream of the program a font descriptor has in the file; null when it has none.</summary>
    public static PdfStream? FileOf(PdfReader reader, PdfDict? descriptor)
    {
        foreach (string key in (string[])["FontFile", "FontFile2", "FontFile3"])
            if (reader.Resolve(descriptor?.Get(key)) is PdfStream stream) return stream;
        return null;
    }

    /// <summary>Reads a program from its stream in the file; null when it cannot be drawn from.</summary>
    public static GlyphProgram? Read(PdfReader reader, PdfStream file)
    {
        try { return TryRead(reader.Decode(file)); }
        catch (Exception e) when (e is NotSupportedException or InvalidDataException && !ReaderLimit.IsLimit(e)) { return null; }
    }

    /// <summary>Reads a font file by what it holds, for files are not always what their key says; null when it cannot be drawn from.</summary>
    public static GlyphProgram? TryRead(byte[] data)
    {
        try
        {
            GlyphProgram? program = OfKind(data);
            if (program is not null) program.Size = data.Length;
            return program;
        }
        catch (Exception e) when (e is InvalidDataException or IndexOutOfRangeException or ArgumentOutOfRangeException or OverflowException) { return null; }
    }

    private static GlyphProgram? OfKind(byte[] data)
    {
        int left = ReaderLimits.FontEntries;
        if (data.Length > 4 && (data[0] == '%' || data[0] == 0x80)) return Type1Outlines.TryRead(data);
        if (EmbeddedTrueType.TryRead(data, n => (left -= n) >= 0) is { } font)
            return font.Bytes("CFF ") is { Length: > 0 } cff ? CffOutlines.TryRead(cff, font) : TrueTypeOutlines.TryRead(font);
        return CffOutlines.TryRead(data, null) ?? (GlyphProgram?)Type1Outlines.TryRead(data);
    }
}
