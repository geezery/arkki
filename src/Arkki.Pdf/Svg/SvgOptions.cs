using Arkki.Pdf.Fonts;

namespace Arkki.Pdf;

/// <summary>What <see cref="PdfGraphic.FromSvg(string, SvgOptions?)"/> needs besides the file: the fonts of its text, and the colour it leaves open.</summary>
public sealed class SvgOptions
{
    private readonly List<(string Family, TrueTypeFont[] Faces)> _fonts = [];

    /// <summary>
    /// Gives the font for text whose <c>font-family</c> names <paramref name="family"/>. The first font added also draws
    /// text in a family that was not added. A missing face falls back to the nearest one there is.
    /// </summary>
    /// <param name="family">The name in the file, such as "Inter" or "sans-serif"; upper and lower case are the same.</param>
    /// <param name="regular">The upright face of normal weight.</param>
    /// <param name="bold">The face for a weight of 600 or more.</param>
    /// <param name="italic">The italic face.</param>
    /// <param name="boldItalic">The bold italic face.</param>
    public SvgOptions AddFont(string family, TrueTypeFont regular, TrueTypeFont? bold = null, TrueTypeFont? italic = null, TrueTypeFont? boldItalic = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(family);
        ArgumentNullException.ThrowIfNull(regular);
        _fonts.Add((family.Trim(), [regular, bold ?? regular, italic ?? regular, boldItalic ?? bold ?? italic ?? regular]));
        return this;
    }

    /// <summary>The colour <c>currentColor</c> stands for where the file does not set one: an icon drawn in it takes this. Black by default.</summary>
    public Color CurrentColor { get; init; } = Color.Black;

    /// <summary>The faces to try for a text, best first.</summary>
    internal IEnumerable<TrueTypeFont> Faces(IReadOnlyList<string> families, bool bold, bool italic)
    {
        int face = (bold ? 1 : 0) + (italic ? 2 : 0);
        foreach (string family in families)
            foreach (var (name, faces) in _fonts)
                if (name.Equals(family, StringComparison.OrdinalIgnoreCase)) yield return faces[face];
        foreach (var (_, faces) in _fonts) yield return faces[face];
    }

    internal bool HasFonts => _fonts.Count > 0;
}
