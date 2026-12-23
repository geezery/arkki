using Arkki.Pdf.Fonts;

namespace Arkki.Samples.Showcase;

/// <summary>The font files, parsed once and shared by every document.</summary>
internal static class Faces
{
    public static readonly TrueTypeFont Sans = Load("IBMPlexSans-Regular.ttf"), SansBold = Load("IBMPlexSans-SemiBold.ttf"),
        SansItalic = Load("IBMPlexSans-Italic.ttf"), SansBoldItalic = Load("IBMPlexSans-SemiBoldItalic.ttf"),
        Serif = Load("Spectral-Regular.ttf"), SerifBold = Load("Spectral-SemiBold.ttf"),
        SerifItalic = Load("Spectral-Italic.ttf"), SerifBoldItalic = Load("Spectral-SemiBoldItalic.ttf"),
        Display = Load("DMSerifDisplay-Regular.ttf"), Mono = Load("IBMPlexMono-Regular.ttf"),
        // OpenType fonts with CFF outlines; the documents that use them set SubsetCffFonts.
        Condensed = Load("IBMPlexSansCondensed-Regular.otf"), CondensedBold = Load("IBMPlexSansCondensed-SemiBold.otf");

    public static byte[] Bytes(string file)
    {
        using Stream stream = typeof(Faces).Assembly.GetManifestResourceStream(file) ?? throw new InvalidOperationException($"{file} is missing from the assembly.");
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }

    private static TrueTypeFont Load(string file) => TrueTypeFont.Load(Bytes(file));
}
