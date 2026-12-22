namespace Arkki.Pdf.Reading;

/// <summary>
/// What a document could make a viewer do beyond showing pages: scripts, programs to start, addresses to open, files
/// inside it. Made by <see cref="PdfReader.GetActiveContent"/>, which runs and opens nothing.
/// <para>An empty report is not a promise that a file is harmless: a file can also attack a viewer through damaged fonts
/// or images, which this does not look for.</para>
/// </summary>
public sealed class PdfActiveContent
{
    internal PdfActiveContent(IReadOnlyList<PdfActiveContentItem> items, bool isComplete) { Items = items; IsComplete = isComplete; }

    /// <summary>
    /// Everything found: first what belongs to the document, then its form, its pages in order, its bookmarks, and last
    /// what was found elsewhere in the file.
    /// </summary>
    public IReadOnlyList<PdfActiveContentItem> Items { get; }

    /// <summary>
    /// False when a part of the file could not be read, or held more than is listed (100 000 findings): there may then
    /// be more than <see cref="Items"/> tells. Treat such a file as if it had what you look for.
    /// </summary>
    public bool IsComplete { get; }

    /// <summary>True when the file holds a script outside an XFA form, a link to a <c>javascript:</c> address included.</summary>
    public bool HasJavaScript => Items.Any(i => i.Kind == PdfActiveContentKind.JavaScript || (i.Kind == PdfActiveContentKind.Uri && IsScript(i.Detail)));

    /// <summary>True when something starts a program or opens a file on the computer.</summary>
    public bool HasLaunchActions => Has(PdfActiveContentKind.Launch);

    /// <summary>True when something opens an address or another document.</summary>
    public bool HasExternalLinks => Has(PdfActiveContentKind.Uri) || Has(PdfActiveContentKind.RemoteDocument);

    /// <summary>True when there are files inside the document, attached to it, to a page or to a comment.</summary>
    public bool HasEmbeddedFiles => Has(PdfActiveContentKind.EmbeddedFile);

    /// <summary>True when something is set off by opening the document or one of its pages, without a click.</summary>
    public bool RunsOnOpen => Items.Any(i => i.RunsOnOpen);

    /// <summary>True when something of this kind was found.</summary>
    public bool Has(PdfActiveContentKind kind) => Items.Any(i => i.Kind == kind);

    /// <summary>Browsers pass over white space and control characters in and before the scheme, so this does too.</summary>
    private static bool IsScript(string? address)
    {
        const string scheme = "JAVASCRIPT:";
        int matched = 0;
        foreach (char c in address ?? "")
        {
            if (c <= ' ') continue;
            if (char.ToUpperInvariant(c) != scheme[matched]) return false;
            if (++matched == scheme.Length) return true;
        }
        return false;
    }
}
