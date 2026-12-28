namespace Arkki.Pdf.Reading;

/// <summary>
/// The reader's built-in limits, in one place so its parts cannot disagree. No real document comes near them; they
/// are what keeps a hostile file from costing more than it should. Those an application may tighten are properties of
/// <see cref="PdfReaderOptions"/>, which takes its defaults and maximums from here.
/// </summary>
internal static class ReaderLimits
{
    /// <summary>The most one stream may decode to; more is treated as a decompression bomb.</summary>
    public const int DecodedStreamBytes = 256 * 1024 * 1024;

    /// <summary>
    /// More objects than a file lists: 8 388 607 is the most ISO 32000-1 (annex C) says to count on. A compressed
    /// cross-reference can list a hundred million in a few kilobytes. An update keeps this much room above the highest
    /// object number it adds after.
    /// </summary>
    public const int Objects = 10_000_000;

    /// <summary>How deep arrays and dictionaries nest inside one another.</summary>
    public const int NestingDepth = 256;

    /// <summary>More characters than a page holds.</summary>
    public const int CharactersPerPage = 4_000_000;

    /// <summary>More characters and widths than the fonts of a page have between them: some sixty fonts of 65 536 glyphs.</summary>
    public const int FontEntries = 8_000_000;

    /// <summary>More entries than any real name tree or number tree has.</summary>
    public const int TreeEntries = 1_000_000;

    /// <summary>How deep a name tree or a number tree nests.</summary>
    public const int TreeDepth = 32;

    /// <summary>How deep the page tree nests.</summary>
    public const int PageTreeDepth = 64;

    /// <summary>More bookmarks than any real document has.</summary>
    public const int OutlineItems = 200_000;

    /// <summary>How deep bookmarks nest.</summary>
    public const int OutlineDepth = 64;

    /// <summary>Annotations listed for one page.</summary>
    public const int AnnotationsPerPage = 100_000;

    /// <summary>How deep form fields nest.</summary>
    public const int FieldDepth = 32;

    /// <summary>What the fields of a form may take over from one another: characters of names, widgets, and values.</summary>
    public const long FieldWork = 100_000_000;

    /// <summary>More options than any real choice field has.</summary>
    public const int FieldOptions = 100_000;

    /// <summary>How deep forms that paint forms are followed for their text.</summary>
    public const int FormDepth = 12;

    /// <summary>How many times forms are painted on one page when its text is read.</summary>
    public const int FormPaintings = 100_000;

    /// <summary>How many graphics states a page may have saved at once.</summary>
    public const int SavedStates = 256;
}

/// <summary>
/// The exception for a file that goes over a limit the application set in <see cref="PdfReaderOptions"/>. It is an
/// ordinary <see cref="InvalidDataException"/> with a mark on it (the type is sealed), which lets the reader tell it
/// from damage. Damage is worked around where it can be; a refusal must reach the application and not be read past.
/// </summary>
internal static class ReaderLimit
{
    private const string Mark = "Arkki.PdfReaderOptions";

    public static InvalidDataException Exceeded(string what, string option)
    {
        var e = new InvalidDataException($"{what}; it is refused ({nameof(PdfReaderOptions)}.{option}).");
        e.Data[Mark] = option;
        return e;
    }

    /// <summary>The exception for a page that asks for more than any real one: the page is refused, not a part of it left out.</summary>
    public static InvalidDataException Refused(string message)
    {
        var e = new InvalidDataException(message);
        e.Data[Mark] = true;
        return e;
    }

    public static bool IsLimit(Exception e) => e is InvalidDataException && e.Data.Contains(Mark);
}
