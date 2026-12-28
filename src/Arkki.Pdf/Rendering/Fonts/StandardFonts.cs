using System.Buffers.Binary;
using System.IO.Compression;
using Arkki.Pdf.Fonts;
using Arkki.Pdf.Reading;

namespace Arkki.Pdf.Rendering;

/// <summary>
/// Letters for a font that is not in the file, such as Helvetica, which every viewer is expected to have; and the widths
/// of the fourteen fonts a file may use without giving them.
/// </summary>
/// <remarks>
/// standard-fonts.bin is zlib-compressed: a count and that many TrueType fonts, each after its length, then tables of
/// characters and their widths. The fonts are parts of Liberation Sans, Spectral and IBM Plex Mono, with the letters of
/// European languages and common signs, without instructions (THIRD-PARTY-NOTICES.md).
/// </remarks>
internal static class StandardFonts
{
    private static readonly Lazy<(TrueTypeOutlines[] Faces, Dictionary<int, int>[] Widths)> Data = new(Load);

    /// <summary>What a font's name and flags say of how it looks.</summary>
    public readonly record struct Look(bool Mono, bool Serif, bool Bold, bool Italic)
    {
        public static Look Of(string name, int flags)
        {
            bool Has(params string[] words) => words.Any(w => name.Contains(w, StringComparison.OrdinalIgnoreCase));
            bool mono = Has("Courier", "Mono", "Consol", "Typewriter", "Menlo") || (flags & 1) != 0;
            bool sans = Has("Sans", "Arial", "Helvetica", "Verdana", "Calibri", "Tahoma", "Gothic");
            bool serif = !sans && (Has("Times", "Serif", "Georgia", "Garamond", "Roman", "Cambria", "Palatino", "Bookman", "Century", "Minion", "Song", "Mincho") || (flags & 2) != 0);
            return new(mono, serif, Has("Bold", "Black", "Heavy", "Demi") || (flags & 1 << 18) != 0, Has("Italic", "Oblique") || (flags & 64) != 0);
        }
    }

    /// <summary>The letters that stand in for a font of this look.</summary>
    public static TrueTypeOutlines FaceFor(Look look) => Data.Value.Faces[look.Mono ? 4 : (look.Serif ? 2 : 0) + (look.Bold ? 1 : 0)];

    /// <summary>The width of a character in one of the fourteen fonts, in thousandths; null for another font or character.</summary>
    public static double? Width(string name, string text)
    {
        if (TableFor(name) is not { } table || text.Length == 0) return null;
        if (table < 0) return 600;
        return Data.Value.Widths[table].TryGetValue(text == "\u00A0" ? ' ' : text[0], out int width) ? width : table == 7 ? 788 : null;
    }

    /// <summary>The table of a font's widths: -1 for one whose letters are all as wide, null for a font that is not of the fourteen.</summary>
    private static int? TableFor(string name)
    {
        // Programs write these names in several ways: Arial,Bold and TimesNewRomanPS-BoldMT mean the same as the standard's.
        string family = name.Split(',', '-')[0];
        bool bold = name.Contains("Bold", StringComparison.Ordinal), italic = name.Contains("Italic", StringComparison.Ordinal) || name.Contains("Oblique", StringComparison.Ordinal);
        return family switch
        {
            "Helvetica" or "Helv" or "Arial" or "ArialMT" => bold ? 1 : 0,
            "Times" or "TimesNewRoman" or "TimesNewRomanPS" or "TimesNewRomanPSMT" => 2 + (bold ? 1 : 0) + (italic ? 2 : 0),
            "Courier" or "CourierNew" or "CourierNewPS" or "CourierNewPSMT" => -1,
            "Symbol" or "SymbolMT" => 6,
            "ZapfDingbats" or "ZaDb" => 7,
            _ => null,
        };
    }

    private static (TrueTypeOutlines[], Dictionary<int, int>[]) Load()
    {
        using Stream resource = typeof(StandardFonts).Assembly.GetManifestResourceStream("Arkki.Pdf.standard-fonts.bin")!;
        using var plain = new MemoryStream();
        using (var z = new ZLibStream(resource, CompressionMode.Decompress)) z.CopyTo(plain);
        byte[] data = plain.ToArray();
        int at = 0;
        int U16() { at += 2; return BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(at - 2)); }
        var faces = new TrueTypeOutlines[U16()];
        for (int i = 0; i < faces.Length; i++)
        {
            int length = (int)BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(at));
            faces[i] = TrueTypeOutlines.TryRead(EmbeddedTrueType.TryRead(data[(at + 4)..(at + 4 + length)], _ => true)!)!;
            at += 4 + length;
        }
        var widths = new List<Dictionary<int, int>>();
        while (at < data.Length)
        {
            var characters = new int[U16()];
            for (int i = 0; i < characters.Length; i++) characters[i] = U16();
            widths.Add(characters.ToDictionary(c => c, _ => U16()));
        }
        return (faces, [.. widths]);
    }

    /// <summary>Signs of ZapfDingbats that forms tick their boxes with, on a square of 1000; null for any other.</summary>
    public static Outline? Dingbat(string text)
    {
        double[]? corners = text switch
        {
            "\u2713" => [40, 330, 130, 390, 270, 190, 590, 700, 690, 680, 300, 10, 240, 10],
            "\u2714" => [35, 330, 175, 420, 300, 220, 640, 700, 800, 640, 370, 0, 230, 0],
            "\u2715" => [60, 80, 330, 350, 60, 620, 130, 690, 400, 420, 670, 690, 740, 620, 470, 350, 740, 80, 670, 10, 400, 280, 130, 10],
            "\u2716" => [50, 150, 250, 350, 50, 550, 190, 690, 390, 490, 590, 690, 730, 550, 530, 350, 730, 150, 590, 10, 390, 210, 190, 10],
            "\u2717" => [40, 30, 230, 350, 90, 640, 170, 690, 290, 450, 470, 700, 540, 670, 340, 360, 520, 60, 420, 10, 280, 260, 110, 0],
            "\u2718" => [30, 80, 240, 350, 70, 610, 210, 690, 330, 480, 520, 700, 650, 620, 440, 360, 640, 90, 480, 0, 340, 210, 160, 0],
            "\u2605" => [408, 720, 500, 440, 790, 440, 555, 270, 645, 0, 408, 165, 170, 0, 262, 270, 26, 440, 316, 440],
            "\u25A0" => [35, 0, 726, 0, 726, 692, 35, 692],
            "\u25C6" => [394, -10, 750, 346, 394, 702, 38, 346],
            _ => null,
        };
        var outline = new Outline();
        if (text == "\u25CF")
        {
            const double c = 396, r = 356, k = r * 0.5523;
            outline.MoveTo(c + r, 346);
            outline.CurveTo(c + r, 346 + k, c + k, 346 + r, c, 346 + r);
            outline.CurveTo(c - k, 346 + r, c - r, 346 + k, c - r, 346);
            outline.CurveTo(c - r, 346 - k, c - k, 346 - r, c, 346 - r);
            outline.CurveTo(c + k, 346 - r, c + r, 346 - k, c + r, 346);
            outline.Close();
            return outline;
        }
        if (corners is null) return null;
        outline.MoveTo(corners[0], corners[1]);
        for (int i = 2; i < corners.Length; i += 2) outline.LineTo(corners[i], corners[i + 1]);
        outline.Close();
        return outline;
    }
}
